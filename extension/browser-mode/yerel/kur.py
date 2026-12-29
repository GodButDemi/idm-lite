"""One Chrome extension and two single-purpose native hosts."""
import argparse
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import shutil
import subprocess
import sys
import tempfile
from urllib.parse import urlparse
import urllib.request
import zipfile

SRC = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(SRC / "yerel"))
import kaydet
import masaustu

PRODUCT = "idmLiteVideo"
ARCHIVE = "ffmpeg-8.1.1-essentials_build"
URL = "https://github.com/GyanD/codexffmpeg/releases/download/8.1.1/" + ARCHIVE + ".zip"
ARCHIVE_SHA = "6f58ce889f59c311410f7d2b18895b33c03456463486f3b1ebc93d97a0f54541"
MAX_BYTES = 109282242
TOOLS = {
    "bin/ffmpeg.exe": "228d7a8556258de907fdb55f36850078ebc7680b84ec30d84ea02e99bec1d1eb",
    "bin/ffprobe.exe": "0fde260f5abd35c9cafd96f594cc76365a780c1b73a90e35b6a3409ea1db1bf0",
    "LICENSE": "8ceb4b9ee5adedde47b31e975c1d90c73ad27b6b165a1dcd80c7c545eb65b903"
}


def digest(path):
    with path.open("rb") as file:
        return hashlib.file_digest(file, "sha256").hexdigest()


def verified(path, expected):
    if not path.is_file() or path.is_symlink() or digest(path) != expected:
        raise ValueError(f"{path.name} doğrulanamadı. ZIP’i yeniden indirin.")


def safe_rel(name):
    path = PurePosixPath(name)
    if (path.is_absolute() or ".." in path.parts or ":" in name or "\\" in name
            or len(path.parts) != 2 or path.parts[0] not in ("chrome", "yerel", "runtime")):
        raise ValueError("Beklenmeyen paket yolu.")
    return Path(*path.parts)


class DownloadRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        u = urlparse(newurl)
        if u.scheme != "https" or u.hostname not in ("github.com", "release-assets.githubusercontent.com",
                                                      "objects.githubusercontent.com"):
            raise ValueError("Beklenmeyen indirme adresi.")
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def fetch_tools(stage, old):
    folder = stage / "tools"
    folder.mkdir()
    if all((old / "tools" / Path(name).name).is_file()
           and digest(old / "tools" / Path(name).name) == sha for name,sha in TOOLS.items()):
        for name, sha in TOOLS.items():
            dest = folder / Path(name).name
            shutil.copyfile(old / "tools" / dest.name, dest)
            verified(dest, sha)
        return
    print("Video araçları indiriliyor. İlk kurulumda yaklaşık 109 MB gerekir.", flush=True)
    opener = urllib.request.build_opener(DownloadRedirect)
    archive = stage / "ffmpeg.zip"
    with opener.open(URL, timeout=70) as incoming, archive.open("xb") as out:
        while block := incoming.read(1024 * 1024):
            if out.tell() + len(block) > MAX_BYTES:
                raise ValueError("Beklenmeyen indirme boyutu.")
            out.write(block)
            if out.tell() % (10 * 1024 * 1024) == 0:
                print(f"  %{100 * out.tell() // MAX_BYTES}", flush=True)
    verified(archive, ARCHIVE_SHA)
    with zipfile.ZipFile(archive) as z:
        for member, sha in TOOLS.items():
            dest = folder / Path(member).name
            with z.open(ARCHIVE + "/" + member) as src, dest.open("xb") as out:
                shutil.copyfileobj(src, out, length=1024*1024)
            verified(dest, sha)
    archive.unlink()


def check_tools(stage):
    py = stage / "runtime" / "python.exe"
    tools = stage / "tools"
    commands = [[py, "-I", "-B", "-m", "yt_dlp", "--ignore-config", "--version"],
                [tools / "ffmpeg.exe", "-version"], [tools / "ffprobe.exe", "-version"]]
    for cmd, expected in zip(commands, ("2026.12.12", "8.1.1", "8.1.1")):
        test = subprocess.run(cmd, capture_output=True, timeout=45, cwd=stage, stdin=subprocess.DEVNULL)
        if test.returncode or expected.encode() not in test.stdout.split(b"\n", 1)[0]:
            raise ValueError(f"{cmd[0].name} çalıştırılamadı. Güvenlik ayarlarını kapatmayın.")
        print("  " + test.stdout.decode("utf-8", "replace").splitlines()[0][:65], flush=True)


def install(reg, dst, existing_chrome=None):
    marker = dst / ".idmlite-video"
    if dst.is_symlink() or (hasattr(dst,"is_junction") and dst.is_junction()):
        raise ValueError("Kurulum yolu bir bağlantı. İşlem iptal edildi.")
    if dst.exists() and (not marker.is_file() or marker.read_text(encoding="ascii") != kaydet.NAME):
        raise ValueError("Hedef klasörde başka dosyalar var. Mevcut klasör korundu.")
    kaydet.registered_views(reg, dst / "yerel" / (kaydet.NAME + ".json"))
    files = json.loads((SRC / "files.json").read_text(encoding="utf-8"))
    print("1/3   Paket denetleniyor…", flush=True)
    with tempfile.TemporaryDirectory(prefix="idmLite-hazirlik-", dir=dst.parent) as tmp:
        root = Path(tmp)
        stage = root / "yeni"
        stage.mkdir()
        for key, sha in files.items():
            rel = safe_rel(key)
            target = stage / rel
            target.parent.mkdir(exist_ok=True)
            source = (SRC.parent / "extension" / rel) if rel.parts[0]=="chrome" else SRC / rel
            shutil.copyfile(source, target)
            verified(target, sha)
            if existing_chrome is not None and rel.parts[0]=="chrome":
                # In-place upgrade for an unpacked developer copy. Never authorize
                # another extension just because its directory has a familiar name.
                verified(existing_chrome / rel.name, sha)
        kaydet.host_manifest(stage / "yerel")
        print("2/3   Video araçları hazırlanıyor…", flush=True)
        fetch_tools(stage, dst)
        check_tools(stage)
        print("3/3   Chrome bağlantısı kuruluyor…", flush=True)
        (stage / marker.name).write_text(kaydet.NAME, encoding="ascii")
        # Only replace known files. Keep any user-created or unrelated content.
        if not dst.exists():
            stage.rename(dst)
        else:
            for folder in ("chrome", "runtime", "tools", "yerel"):
                sub = dst / folder
                if sub.is_symlink() or (hasattr(sub,"is_junction") and sub.is_junction()):
                    raise ValueError("Beklenmeyen kurulum dizini.")
            for path in stage.glob("*/*"):
                target = dst / path.relative_to(stage)
                target.parent.mkdir(exist_ok=True)
                if not target.is_file() or digest(path) != digest(target):
                    path.replace(target)
        chrome = existing_chrome or dst / "chrome"
        extension_id = kaydet.unpacked_id(chrome)
        kaydet.configure(reg, dst / "yerel", override=extension_id)
        try:
            app = masaustu.prepare(SRC.parent, dst.parent)
            if app:
                kaydet.configure(reg,dst/"yerel",override=extension_id,desktop=True)
                print("Masaüstü bağlantısı hazır.", flush=True)
            else:
                print("Dosya aktarımı için tam Windows paketindeki KUR.cmd dosyasını açın.")
        except (OSError,ValueError) as exc:
            print("Masaüstü bağlantısı kurulamadı.", str(exc)[:240])
            print("Normal indirmeler Chrome’da devam eder. Video özelliği kullanılabilir.")
    return chrome


def main():
    import winreg
    dst = Path(os.environ["LOCALAPPDATA"]) / PRODUCT
    parser=argparse.ArgumentParser()
    parser.add_argument("--remove",action="store_true")
    parser.add_argument("--no-open",action="store_true")
    parser.add_argument("--existing-chrome",type=Path)
    args=parser.parse_args()
    if args.remove:
        kaydet.configure(winreg, dst / "yerel", remove=True, desktop=True)
        kaydet.configure(winreg, dst / "yerel", remove=True)
        print("Chrome bağlantısı kaldırıldı. Eklentiyi Chrome’dan kaldırın.")
        print("Videolarınız korunur. Aşağıdaki yardımcı klasörünü silebilirsiniz.")
        print(dst)
        return
    chrome = install(winreg, dst, args.existing_chrome.resolve(strict=True) if args.existing_chrome else None)
    print("\nHazır! Chrome’da bir kez yapmanız gerekenler\n")
    print("1. Adres çubuğuna chrome://extensions yazın.")
    print("2. Geliştirici modu ve Paketlenmemiş öğe yükle seçeneklerini kullanın.")
    print("3. Aşağıdaki chrome klasörünü seçin. Önceden yüklediyseniz Yenile’ye basın.")
    print(str(chrome), flush=True)
    print("\nDosya yakalama ve YouTube indirme aynı simgeden çalışır.")
    print("Paketin idmLite.exe dosyasını ve yanındaki dosyaları taşımayın.")
    if not args.no_open:
        os.startfile(str(chrome.parent))


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, zipfile.BadZipFile, KeyError, subprocess.SubprocessError) as err:
        print("Kurulum tamamlanamadı.", str(err).split("?")[0][:240])
        print("İnternet bağlantınızı kontrol edin. Güvenlik ayarlarını kapatmayın.")
        sys.exit(1)
