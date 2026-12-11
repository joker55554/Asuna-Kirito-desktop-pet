"""Fit a speaker vector from recordings grouped by source."""
import argparse
import json
import subprocess
import sys
import wave
import numpy as np
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
from voice import RATE, ROOT, session, spectrum, embedding

IDS = ["BV1PQ1szyE7w", "BV1EA1xzKEJH", "BV1oK1xzPEoP", "BV1ZK1xzPE4L", "BV1kV1izuEor"]


def examples(path, rng):
    pcm = subprocess.check_output(["ffmpeg", "-v", "error", "-i", str(path), "-vn",
                                  "-ac", "1", "-ar", str(RATE), "-f", "s16le", "-"])
    audio = np.frombuffer(pcm, "<i2")
    width = RATE * 4
    candidates = []
    for start in range(RATE, len(audio) - width, width):
        x = audio[start:start + width].astype(np.float32) / 32768
        rms = np.sqrt((x.reshape(-1, 441) ** 2).mean(axis=1))
        if (rms > max(.009, np.max(rms) * .09)).mean() >= .50 and (abs(x) >= .995).mean() < .006:
            candidates.append(start)
    if len(candidates) < 12:
        raise ValueError("Too few speech-rich windows: " + path.name)
    for start in rng.choice(candidates, min(64, len(candidates)), replace=False):
        yield audio[start:start + width].astype(np.float32) / 32768


def kirito_examples(directory, source):
    for clip in source["clips"]:
        with wave.open(str(directory / clip["file"]), "rb") as f:
            if (f.getframerate(), f.getnchannels(), f.getsampwidth()) != (RATE, 1, 2):
                raise ValueError(clip["file"])
            yield clip, np.frombuffer(f.readframes(f.getnframes()), "<i2").astype(np.float32) / 32768


def fit(directory, speaker="asuna"):
    encoder = session("ref_encoder")
    train, holdout, report = [], [], {}
    rng = np.random.default_rng(20261205)
    sources = json.loads((directory / "index.json").read_text(encoding="utf-8")) if speaker == "kirito" else dict.fromkeys(IDS)
    for key, source in sources.items():
        if speaker == "kirito":
            samples = list(kirito_examples(directory, source))
            rows = np.stack([embedding(encoder, spectrum(x)).ravel() for _, x in samples])
            # Hold out whole passages, so adjoining pieces of a line stay together.
            groups = np.array([clip["passage"] for clip, _ in samples])
            passages = np.unique(groups)
            if len(passages) < 2:
                raise ValueError("Need independent passages in " + key)
            reserved = rng.choice(passages, max(1, round(len(passages) * .15)), replace=False)
            mask = np.isin(groups, reserved)
            validation, rows = rows[mask], rows[~mask]
        else:
            rows = np.stack([embedding(encoder, spectrum(x)).ravel() for x in examples(directory / (key + ".m4a"), rng)])
            validation, rows = rows[:8], rows[8:]
        distances = np.linalg.norm(rows - np.median(rows, axis=0), axis=1)
        inliers = distances <= np.quantile(distances, .85)
        if speaker == "kirito" and len(rows) < 4:
            inliers[:] = True
        keep = rows[inliers]
        holdout.append(validation)
        train.append(keep)
        report[key] = {"fit_windows": len(keep), "held_out_windows": len(validation)}
        if speaker == "kirito":
            selected = np.flatnonzero(~mask)[inliers]
            report[key].update(source=source["url"], fit_seconds=round(sum(len(samples[i][1])/RATE for i in selected), 2),
                               holdout_seconds=round(sum(len(samples[i][1])/RATE for i in np.flatnonzero(mask)), 2),
                               fit_files=[samples[i][0]["file"] for i in selected],
                               holdout_files=[samples[i][0]["file"] for i in np.flatnonzero(mask)])
        print(key, len(keep), "training clips,", len(validation), "held out", flush=True)
    # Iteratively reweighted spatial median; minimize distance to inlier voices
    # Limit the influence of collections represented by very few examples.
    source_weights = [min(1, len(group)/4) if speaker == "kirito" else 1 for group in train]
    center = np.average([group.mean(axis=0) for group in train], axis=0, weights=source_weights)
    for _ in range(30):
        weighted = []
        weights = []
        for group, weight in zip(train, source_weights):
            w = weight / np.maximum(.001, np.linalg.norm(group - center, axis=1))
            weighted.append((group * w[:, None]).mean(axis=0))
            weights.append(w.mean())
        center = np.sum(weighted, axis=0) / sum(weights)
    for key, group in zip(sources, holdout):
        angles = (group @ center) / (np.linalg.norm(group, axis=1) * np.linalg.norm(center))
        report[key]["validation_cosine_median"] = round(float(np.median(angles)), 4)
    np.save(ROOT / (speaker + ".npy"), center.astype(np.float32).reshape(1, 256, 1))
    report_name = "桐人训练记录.json" if speaker == "kirito" else "训练记录.json"
    (ROOT / report_name).write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("media_directory", type=Path)
    parser.add_argument("--speaker", choices=("asuna", "kirito"), default="asuna")
    args = parser.parse_args()
    fit(args.media_directory, args.speaker)
