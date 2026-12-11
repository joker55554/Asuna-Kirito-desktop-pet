"""Rebuild the executable and create an offline, editable Windows release."""
import os
import subprocess
import tempfile
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
APP = "桐人和亚丝娜.exe"
DIRECTORIES = ("src", "角色素材", "角色语音", "语音引擎", "runtime", "换装确认画册")
FILES = ("使用与修改说明.txt", "重新打包.cmd", "2.5D换装预览.png")


def main():
    required = (
        "runtime/python.exe", "语音引擎/dialogue.gguf", "语音引擎/bin/llama-completion.exe",
        "语音引擎/voice.py", "语音引擎/converter.onnx", "语音引擎/ref_encoder.onnx",
        "语音引擎/asuna.npy", "语音引擎/kirito.npy", "语音引擎/dialogue-ja.gbnf", "语音引擎/japanese.gbnf",
    )
    for name in required + FILES:
        if not (ROOT / name).is_file():
            raise FileNotFoundError("工程缺少文件：" + name)
    release = ROOT / "发布"
    release.mkdir(exist_ok=True)
    output = release / "桐人和亚丝娜-Windows-x64.zip"
    with tempfile.TemporaryDirectory(prefix="build-", dir=release) as folder:
        build = Path(folder)
        exe = build / APP
        subprocess.run(["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
                        str(ROOT / "src" / "build.ps1"), "-OutputPath", str(exe)], check=True)
        temporary = build / output.name
        print("正在打包程序、语音模型和可编辑工程…", flush=True)
        with zipfile.ZipFile(temporary, "w", zipfile.ZIP_DEFLATED, compresslevel=1) as archive:
            archive.write(exe, APP)
            for filename in FILES:
                archive.write(ROOT / filename, filename)
            for name in DIRECTORIES:
                for path in sorted((ROOT / name).rglob("*")):
                    if (path.is_file() and "__pycache__" not in path.parts
                            and path.suffix not in (".pyc", ".tmp") and path.name != "本机画册连接.js"):
                        archive.write(path, path.relative_to(ROOT))
        with zipfile.ZipFile(temporary) as archive:
            bad = archive.testzip()
            if bad:
                raise ValueError("压缩包校验失败：" + bad)
        os.replace(temporary, output)
    print("已生成 " + str(output), flush=True)


if __name__ == "__main__":
    main()
