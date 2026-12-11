"""Assemble the portable runtime from a Windows x64 Python 3.13 installation."""
import importlib.metadata
import os
import shutil
import struct
import sys
import tempfile
from pathlib import Path


def main():
    if sys.platform != "win32" or sys.version_info[:2] != (3, 13) or struct.calcsize("P") != 8:
        raise SystemExit("Use Windows x64 Python 3.13 to prepare the runtime.")
    root = Path(__file__).resolve().parents[1]
    target = root / "runtime"
    if target.exists():
        raise SystemExit("The runtime directory already exists.")
    base = Path(sys.base_prefix)
    with tempfile.TemporaryDirectory(dir=root) as workspace:
        dest = Path(workspace) / "runtime"
        dest.mkdir()
        for name in ("python.exe", "python313.dll", "python3.dll", "LICENSE.txt"):
            shutil.copy2(base / name, dest / name)
        redist = Path(os.environ["SystemRoot"]) / "System32"
        for name in ("msvcp140.dll", "msvcp140_1.dll", "vcruntime140.dll", "vcruntime140_1.dll"):
            shutil.copy2(redist / name, dest / name)
        shutil.copytree(base / "DLLs", dest / "DLLs")
        shutil.copytree(base / "Lib", dest / "Lib", ignore=shutil.ignore_patterns(
            "__pycache__", "*.pyc", "site-packages", "test", "tests", "idlelib", "tkinter",
            "turtledemo", "ensurepip", "venv"))
        libraries = dest / "Lib" / "site-packages"
        for name in ("numpy", "onnxruntime", "packaging", "protobuf", "flatbuffers"):
            distribution = importlib.metadata.distribution(name)
            for rel in distribution.files:
                if ".." in rel.parts or "__pycache__" in rel.parts or rel.suffix == ".pyc":
                    continue
                source = distribution.locate_file(rel)
                if source.is_file():
                    path = libraries / rel
                    path.parent.mkdir(parents=True, exist_ok=True)
                    shutil.copy2(source, path)
        (dest / "python313._pth").write_text(".\nLib\nDLLs\nLib/site-packages\n", encoding="ascii")
        dest.rename(target)


if __name__ == "__main__":
    main()
