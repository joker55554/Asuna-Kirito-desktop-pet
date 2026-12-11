"""OpenVoice V2 inference; 22.05 kHz mono throughout."""
from pathlib import Path
import wave
import numpy as np
import onnxruntime as ort

ROOT = Path(__file__).resolve().parent
RATE = 22050


def session(name):
    options = ort.SessionOptions()
    options.intra_op_num_threads = 3
    options.inter_op_num_threads = 1
    options.log_severity_level = 3
    return ort.InferenceSession(str(ROOT / (name + ".onnx")), options,
                                providers=["CPUExecutionProvider"])


def spectrum(audio):
    padded = np.pad(audio, 384, mode="reflect")
    frames = np.lib.stride_tricks.sliding_window_view(padded, 1024)[::256]
    window = np.hanning(1025)[:-1]
    power = np.abs(np.fft.rfft(frames * window, axis=1)) ** 2
    return np.ascontiguousarray(np.sqrt(power + 1e-6).T[None], dtype=np.float32)


def embedding(encoder, spec):
    return encoder.run(None, {"spec": np.ascontiguousarray(spec.transpose(0, 2, 1))})[0]


def convert(source, output, speaker="asuna"):
    if speaker not in ("asuna", "kirito"):
        raise ValueError("Unknown speaker")
    with wave.open(str(source), "rb") as f:
        if (f.getframerate(), f.getnchannels(), f.getsampwidth()) != (RATE, 1, 2):
            raise ValueError("Unexpected speech format")
        audio = np.frombuffer(f.readframes(f.getnframes()), "<i2").astype(np.float32) / 32768
    if len(audio) < 1024 or np.max(np.abs(audio)) < .001:
        raise ValueError("Empty speech")
    spec = spectrum(audio)
    inputs = {"spec": spec, "src_se": embedding(session("ref_encoder"), spec)[..., None],
              "tgt_se": np.load(ROOT / (speaker + ".npy"), allow_pickle=False),
              "noise": np.random.default_rng(71).standard_normal((1, 192, spec.shape[2]), dtype=np.float32)}
    samples = session("converter").run(None, inputs)[0].ravel()
    if not np.isfinite(samples).all() or np.max(np.abs(samples)) < .001:
        raise ValueError("Voice conversion produced no audio")
    gain = min(.94 / np.max(np.abs(samples)), .10 / np.sqrt(np.mean(samples ** 2)))
    with wave.open(str(output), "wb") as f:
        f.setparams((1, 2, RATE, 0, "NONE", ""))
        f.writeframes((samples * gain * 32767).astype("<i2").tobytes())


if __name__ == "__main__":
    import sys
    convert(Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3] if len(sys.argv) > 3 else "asuna")
