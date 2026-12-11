"""Make the public Windows runtime from the editable local distribution."""
import argparse
from pathlib import Path
import shutil
import zipfile

def include(name):
    if name.startswith(("runtime/","语音引擎/bin/","语音引擎/licenses/")):return True
    return name in ("桐人和亚丝娜.exe","2.5D换装预览.png") or name.startswith("语音引擎/") and name.count("/")==1 and Path(name).suffix in (".npy",".onnx",".gguf",".gbnf") or name=="语音引擎/voice.py"

def build(archive,stage,dest):
    stage.mkdir(parents=True,exist_ok=True);dest.mkdir(parents=True,exist_ok=True)
    if any(stage.iterdir()):raise SystemExit("Use an empty staging directory.")
    with zipfile.ZipFile(archive) as src:
        for item in src.infolist():
            if include(item.filename):src.extract(item,stage)
    shutil.copyfile(Path(__file__).resolve().parents[1]/"README.md",stage/"README.md")
    for name in ("桐人和亚丝娜.exe","runtime/python.exe","语音引擎/dialogue.gguf"):
        if not (stage/name).is_file():raise ValueError(name)
    with zipfile.ZipFile(dest/"Aincrad-Desktop-Pets-Windows-x64-Portable.zip","w",zipfile.ZIP_DEFLATED,compresslevel=1) as out:
        for file in sorted(stage.rglob("*")):
            if file.is_file():out.write(file,file.relative_to(stage))

if __name__=="__main__":
    p=argparse.ArgumentParser()
    for name in ("archive","stage","dest"):p.add_argument(name,type=Path)
    args=p.parse_args();build(args.archive,args.stage,args.dest)
