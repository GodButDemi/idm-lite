"""Build the Windows bundle with a single Chrome extension from pinned inputs."""
import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import shutil
import urllib.request
import zipfile

ROOT = Path(__file__).resolve().parent
VERSION = "0.14.1"
DESKTOP_VERSION = "0.14.0"
COMPAT_VERSION = "0.13.1"
# This exact Windows archive supplied the desktop binaries in the 0.13.4 package.
COMPAT_SHA256 = "3362eabdf810e4a2390abe1bfa0918167f0c0ea85bc34c704a0cb410257f7da4"
PINS = [
    {
        "name": "python-3.14.11-embed-amd64.zip",
        "url": "https://www.python.org/ftp/python/3.14.11/python-3.14.11-embed-amd64.zip",
        "sha": "52b9775fe08eb7344068fb2ea161482cd78fdccbbe921603271cd60aaaec5964"
    },
    {
        "name": "yt_dlp-2026.12.12-py3-none-any.whl",
        "url": "https://files.pythonhosted.org/packages/c8/b0/648ddb4e9c0a03af66f85e363f8034def1ca281c48e73118238e00676299/yt_dlp-2026.12.12-py3-none-any.whl",
        "sha": "76b13e5485f34841bf10807be1103bb9d8e0551c0aef9aedbfd0e8eb69d9d974"
    }
]


def sha(data):
    return hashlib.sha256(data).hexdigest()


def dependency(cache, pin):
    path = cache / pin["name"]
    if not path.exists():
        with urllib.request.urlopen(pin["url"], timeout=90) as response, path.open("xb") as out:
            shutil.copyfileobj(response, out)
    if sha(path.read_bytes()) != pin["sha"]:
        raise ValueError("Unexpected SHA-256 for " + path.name)
    return path


def text(path):
    return (ROOT / path).read_text(encoding="utf-8-sig").replace("\n","\r\n").encode()


def video(cache, *, compat_desktop=False):
    files = {}
    for sub, types in (("chrome", {".css",".js",".html",".png",".json",".mjs",".txt"}),
                       ("yerel", {".py",".js",".html",".cmd"})):
        for f in sorted((ROOT / sub).iterdir()):
            if f.suffix not in types or not f.is_file() or f.is_symlink():
                continue
            if f.suffix == ".json" and f.name != "manifest.json":
                continue
            raw = f.read_bytes()
            if f.suffix not in (".png",) and f.name not in ("googlevideo.mjs","mediabunny.min.mjs"):
                raw = raw.replace(b"\r\n",b"\n")
                if f.suffix == ".cmd":
                    raw = raw.replace(b"\n",b"\r\n")
            files[sub+"/"+f.name] = raw
    for required in ("chrome/popup.html", "chrome/version.mjs", "chrome/video-queue.mjs",
                     "yerel/video_job.py", "yerel/social.py", "chrome/worker.mjs", "yerel/kur.py",
                     "yerel/dosya.cmd", "yerel/dosya.py", "yerel/masaustu.py", "yerel/guncelle.py"):
        if not files.get(required):
            raise ValueError("Missing bundle file " + required)
    if json.loads(files["chrome/manifest.json"])["version"] != VERSION:
        raise ValueError("Wrong extension version")
    if compat_desktop:
        source = files["yerel/masaustu.py"]
        pin = f'DESKTOP_VERSION = "{DESKTOP_VERSION}"'.encode()
        if source.count(pin) != 1:
            raise ValueError("Missing desktop version in helper")
        files["yerel/masaustu.py"] = source.replace(pin, f'DESKTOP_VERSION = "{COMPAT_VERSION}"'.encode())
    with zipfile.ZipFile(dependency(cache, PINS[0])) as runtime:
        for name in runtime.namelist():
            if Path(name).name != name or "\\" in name:
                raise ValueError(name)
            files["runtime/"+name] = runtime.read(name)
    wheel = dependency(cache, PINS[1])
    files["runtime/"+wheel.name] = wheel.read_bytes()
    files["runtime/python314._pth"] += ("\r\n"+wheel.name+"\r\n").encode()
    with zipfile.ZipFile(wheel) as archive:
        license_path = next(n for n in archive.namelist() if n.endswith("/licenses/LICENSE"))
        files["runtime/yt-dlp-LICENSE.txt"] = archive.read(license_path)
    result = {("extension/" if k.startswith("chrome/") else "Video/")+k:v for k,v in files.items()}
    result["Video/files.json"] = json.dumps({k:sha(v) for k,v in files.items()},sort_keys=True,indent=2).encode()
    for name in ("KUR.cmd","KALDIR.cmd"):
        result[name] = text("VIDEO-"+name)
    result["Beni Oku.txt"] = b"\xef\xbb\xbf"+text("BENI-OKU.txt")
    result["LICENSE"] = (ROOT.parents[1]/"LICENSE").read_bytes().replace(b"\r\n",b"\n")
    return result


def windows(path, additions, desktop_sha256, *, compat_desktop=False):
    version = COMPAT_VERSION if compat_desktop else DESKTOP_VERSION
    if compat_desktop and desktop_sha256.lower() != COMPAT_SHA256:
        raise ValueError("Unknown compatibility archive")
    if sha(path.read_bytes()) != desktop_sha256.lower():
        raise ValueError("Unknown desktop archive")
    base = {}
    seen = set()
    with zipfile.ZipFile(path) as z:
        for entry in z.infolist():
            name = entry.filename
            rel = PurePosixPath(name)
            if (entry.is_dir() or rel.is_absolute() or ".." in rel.parts or str(rel) != name
                    or ":" in name or "\\" in name or name.casefold() in seen):
                raise ValueError("Unexpected desktop archive path " + name)
            seen.add(name.casefold())
            base[name] = z.read(entry)
    sums = base.pop("SHA256SUMS.txt").decode("utf-8-sig").splitlines()
    if sorted(sums) != sorted(sha(data) + "  " + key for key, data in base.items()):
        raise ValueError("Invalid desktop file checksums")
    if ("idmLite/" + version not in json.loads(base["idmLite.deps.json"])["libraries"]
            or json.loads(base["extension/firefox/manifest.json"])["version"] != version):
        raise ValueError("Desktop version mismatch")
    # Pin this build's loadable files, excluding editable settings and user data.
    pins = {k: sha(v) for k, v in base.items() if k.lower().endswith((".exe", ".dll",
                                                                     ".deps.json", ".runtimeconfig.json"))}
    required = {"idmLite.exe", "idmLite.dll", "IdmLite.Core.dll", "IdmLite.Video.dll",
                "IdmLite.Browser.dll", "idmLite.deps.json", "idmLite.runtimeconfig.json",
                "native-host/IdmLite.NativeHost.exe"}
    if not required.issubset(pins) or sum(k.startswith("native-host/") for k in base) != 1:
        raise ValueError("Expected a complete desktop build and a single native host")
    base["Video/desktop.json"] = json.dumps({"version": version, "sha256": pins}, sort_keys=True).encode()
    # Only one unpacked Chrome extension. Keep independent Firefox support.
    base = {k:v for k,v in base.items() if not k.startswith("extension/chrome/")}
    base.update({k:v for k,v in additions.items() if k!="LICENSE"})
    # Keep state portable, but put new personal downloads outside the disposable ZIP directory.
    base["config.json"] = json.dumps({"DownloadDirectory": r"%USERPROFILE%\Downloads\idmLite"}).encode()
    base["00-BASLA.cmd"] = text("00-BASLA.cmd")
    if [key for key in base if key.endswith("/chrome/manifest.json")] != ["extension/chrome/manifest.json"]:
        raise ValueError("Expected a single Chrome extension")
    intro = text("UYUMLU.txt") + b"\r\n\r\n" if compat_desktop else b""
    base["Beni Oku.txt"] = b"\xef\xbb\xbf"+intro+text("PAKET.txt")+b"\r\n\r\n"+text("BENI-OKU.txt")
    base["ARKADASLAR-ICIN.txt"] = base["Beni Oku.txt"]
    return base


def save(folder, filename, files):
    path = folder / filename
    hashes = "".join(sha(data)+"  "+key+"\n" for key,data in sorted(files.items())).encode()
    with zipfile.ZipFile(path, "w") as out:
        for name, data in sorted({**files,"SHA256SUMS.txt":hashes}.items()):
            entry = zipfile.ZipInfo(name,(2026,12,30,0,0,0))
            entry.create_system = 0
            entry.external_attr = 32
            out.writestr(entry,data,compress_type=zipfile.ZIP_DEFLATED,compresslevel=6)
    with zipfile.ZipFile(path) as z:
        if z.testzip() or len(z.namelist()) != len(files)+1:
            raise ValueError("Invalid archive")
    print(filename, len(files)+1, "files",path.stat().st_size,"bytes. Content manifest",sha(hashes))
    return sha(path.read_bytes())+"  "+filename+"\n"


def build(desktop, cache, output, desktop_sha256, *, compat_desktop=False):
    cache.mkdir(parents=True,exist_ok=True)
    output.mkdir(parents=True,exist_ok=True)
    files = video(cache, compat_desktop=compat_desktop)
    combined = windows(desktop,files,desktop_sha256, compat_desktop=compat_desktop)
    checksums = save(output,"idmLite.zip",combined)
    (output/"SHA256SUMS.txt").write_bytes(checksums.encode())
    print(checksums,end="")


if __name__ == "__main__":
    p = argparse.ArgumentParser()
    for arg in ("desktop","cache","output"):
        p.add_argument("--"+arg, required=True, type=Path)
    p.add_argument("--desktop-sha256", required=True)
    p.add_argument("--compat-desktop", action="store_true", help="Use the verified, unchanged Windows 0.13.1 build")
    args = p.parse_args()
    build(args.desktop,args.cache,args.output,args.desktop_sha256,compat_desktop=args.compat_desktop)
