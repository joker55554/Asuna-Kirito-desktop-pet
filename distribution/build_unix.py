"""Assemble native Electron distributions without changing the vendor-signed macOS runtime.
Requires Python 3.10+ and the official Electron zips listed below.
"""
import argparse
import hashlib
import io
from pathlib import Path
import plistlib
import shutil
import stat
import tarfile
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[1]
VERSION = "1.0.0"
RUNTIME = "45.7.0"
DIGESTS = {
    "mac-arm": "6ccded869a1211225ae94258a0988429fe02aedbdafd979e09fb91c9445a01b3",
    "mac-intel": "1c1610dd4f2176690ad8b89a4db62f1beef155c05db372bd5c5c4493f5bc3091",
    "linux": "12d485d751fd7b301898d7186704f8826e639d9d246be12edc7f3bb0090e768d",
}
PREFIX = "Aincrad-Desktop-Pets-"
def appfiles():
    base = ROOT / "desktop"
    for path in [*(base.glob("*.js")), base/"package.json", base/"pet.html", *sorted((base/"assets").glob("*.png"))]:
        yield path.relative_to(base).as_posix(),path.read_bytes()

def zip_entry(out,name,data,mode=0o100644):
    info=zipfile.ZipInfo(name)
    info.create_system=3
    info.external_attr=mode<<16
    info.compress_type=zipfile.ZIP_DEFLATED
    out.writestr(info,data)

def mac(src,dest,arch):
    root="Aincrad Desktop Pets.app/Contents/"
    directory=root+"Resources/"
    with zipfile.ZipFile(src) as runtime, zipfile.ZipFile(dest/(PREFIX+"macOS-"+arch+".zip"),"w") as out:
        for item in runtime.infolist():
            zip_entry(out,directory+item.filename,runtime.read(item),item.external_attr>>16 or 0o100644)
        for name,data in appfiles():
            zip_entry(out,directory+"desktop/"+name,data)
        zip_entry(out,root+"Info.plist",plistlib.dumps(dict(
            CFBundleExecutable="Aincrad", CFBundleIdentifier="io.github.joker55554.aincrad", CFBundleName="Aincrad Desktop Pets",
            CFBundlePackageType="APPL",CFBundleVersion="1",CFBundleShortVersionString=VERSION,LSUIElement=True)))
        zip_entry(out,root+"MacOS/Aincrad",b'#!/bin/sh\nbase="$(cd "$(dirname "$0")/../Resources" && pwd)"\nexec "$base/Electron.app/Contents/MacOS/Electron" "$base/desktop" "$@"\n',0o100755)

def tar_entry(out,name,data,mode=0o644,link=False):
    info=tarfile.TarInfo(name)
    info.mode=mode
    if link:
        info.type=tarfile.SYMTYPE;info.linkname=data.decode();out.addfile(info)
    else:
        info.size=len(data);out.addfile(info,io.BytesIO(data))

LAUNCH=b'#!/bin/sh\nbase="$(cd "$(dirname "$(readlink -f "$0")")" && pwd)"\nexec "$base/electron" "$base/desktop" "$@"\n'
DESKTOP=b'[Desktop Entry]\nName=Aincrad Desktop Pets\nExec=/opt/aincrad-pets/aincrad-pets\nType=Application\nCategories=Game;\nTerminal=false\n'
CONTROL=("Package: aincrad-desktop-pets\nVersion: "+VERSION+"\nArchitecture: amd64\nMaintainer: joker55554\n"
         "Description: Kirito and Asuna taskbar companions\nDepends: libgtk-3-0 | libgtk-3-0t64, libnss3, libasound2 | libasound2t64, libgbm1, libxss1, libatk-bridge2.0-0 | libatk-bridge2.0-0t64, libxkbcommon0, libx11-6\nRecommends: espeak-ng\n").encode()

def ar_file(out,name,src):
    size=src.stat().st_size
    out.write(f"{name+'/':<16}{0:<12}{0:<6}{0:<6}{'100644':<8}{size:<10}`\n".encode())
    with src.open("rb") as reader:shutil.copyfileobj(reader,out)
    if size%2:out.write(b"\n")

def linux(src,dest):
    with tempfile.TemporaryDirectory(dir=dest) as tmp:
        tmp=Path(tmp)
        with zipfile.ZipFile(src) as runtime:
            for deb in (False,True):
                target=tmp/"data.tar.gz" if deb else dest/(PREFIX+"Linux-x86_64.tar.gz")
                prefix="./opt/aincrad-pets/" if deb else "aincrad-pets/"
                with tarfile.open(target,"w:gz",compresslevel=3) as out:
                    if deb:
                        # dpkg expects explicit directory entries before unpacking their children.
                        names=[prefix+item.filename for item in runtime.infolist() if not item.is_dir()]
                        names += [prefix+"desktop/"+name for name,_ in appfiles()]
                        names.append("./usr/share/applications/aincrad-pets.desktop")
                        parents=set()
                        for name in names:
                            parts=name.split("/")
                            parents.update("/".join(parts[:i]) for i in range(2,len(parts)))
                        for parent in sorted(parents,key=lambda name:(name.count("/"),name)):
                            entry=tarfile.TarInfo(parent)
                            entry.type=tarfile.DIRTYPE
                            entry.mode=0o755
                            out.addfile(entry)
                    for item in runtime.infolist():
                        if item.is_dir():continue
                        mode=item.external_attr>>16
                        permissions=0o4755 if deb and item.filename=="chrome-sandbox" else (mode&0o777) or 0o644
                        tar_entry(out,prefix+item.filename,runtime.read(item),permissions,stat.S_ISLNK(mode))
                    for name,data in appfiles():tar_entry(out,prefix+"desktop/"+name,data)
                    tar_entry(out,prefix+"aincrad-pets",LAUNCH,0o755)
                    if deb:tar_entry(out,"./usr/share/applications/aincrad-pets.desktop",DESKTOP)
        with tarfile.open(tmp/"control.tar.gz","w:gz") as control:tar_entry(control,"./control",CONTROL)
        (tmp/"debian-binary").write_bytes(b"2.0\n")
        with (dest/(PREFIX+"Linux-amd64.deb")).open("wb") as out:
            out.write(b"!<arch>\n")
            for name in ("debian-binary","control.tar.gz","data.tar.gz"):ar_file(out,name,tmp/name)

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("platform",choices=DIGESTS)
    parser.add_argument("runtime",type=Path)
    parser.add_argument("output",type=Path)
    args=parser.parse_args()
    if hashlib.sha256(args.runtime.read_bytes()).hexdigest()!=DIGESTS[args.platform]:
        raise SystemExit("Unexpected Electron archive checksum")
    args.output.mkdir(parents=True,exist_ok=True)
    if args.platform=="linux":linux(args.runtime,args.output)
    else:mac(args.runtime,args.output,"arm64" if args.platform=="mac-arm" else "x64")
