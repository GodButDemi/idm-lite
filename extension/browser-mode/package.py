"""Build the Windows bundle with a single Chrome extension from pinned inputs."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import urllib.request
import zipfile

ROOT = Path(__file__).resolve().parent
WIN_SHA = "51a443795f0a495f2d592a9ace964ef8824b8419972b2d08e34082e101e4b637"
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


def video(cache):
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


def windows(path, additions):
    if sha(path.read_bytes()) != WIN_SHA:
        raise ValueError("Unknown desktop archive")
    with zipfile.ZipFile(path) as z:
        base = {i.filename:z.read(i) for i in z.infolist() if not i.is_dir()}
    del base["SHA256SUMS.txt"]
    # Ship one Chrome extension. Keep the verified binaries and the separate Firefox platform intact.
    base = {k:v for k,v in base.items() if not k.startswith("extension/chrome/")}
    original = b"async function capture(item, firefox) {\r\n"
    guard = b'  if (item.byExtensionId && address(item.url)?.hostname === "127.0.0.1") return;\r\n'
    for browser in ("firefox",):
        key = "extension/"+browser+"/background.js"
        if base[key].count(original) != 1:
            raise ValueError(key)
        base[key] = base[key].replace(original,original+guard)
    base.update({k:v for k,v in additions.items() if k!="LICENSE"})
    if [key for key in base if key.endswith("/chrome/manifest.json")] != ["extension/chrome/manifest.json"]:
        raise ValueError("Expected a single Chrome extension")
    base["Beni Oku.txt"] = b"\xef\xbb\xbf"+text("PAKET.txt")+b"\r\n\r\n"+text("BENI-OKU.txt")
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


def build(desktop, cache, output):
    cache.mkdir(parents=True,exist_ok=True)
    output.mkdir(parents=True,exist_ok=True)
    files = video(cache)
    combined = windows(desktop,files)
    checksums = save(output,"idmLite.zip",combined)
    (output/"SHA256SUMS.txt").write_bytes(checksums.encode())
    print(checksums,end="")


if __name__ == "__main__":
    p = argparse.ArgumentParser()
    for arg in ("desktop","cache","output"):
        p.add_argument("--"+arg, required=True, type=Path)
    args = p.parse_args()
    build(args.desktop,args.cache,args.output)
