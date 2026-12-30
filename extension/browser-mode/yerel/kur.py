"""One Chrome extension and two single-purpose native hosts."""
import argparse
import hashlib
import http.client
import json
import os
import re
from pathlib import Path, PurePosixPath
import shutil
import sqlite3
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
import guncelle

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
    if (path.is_absolute() or ".." in path.parts or ":" in name or "\\" in name or str(path) != name
            or not re.fullmatch(r"[a-zA-Z0-9_.+-]+", path.name)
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
           and not (old / "tools" / Path(name).name).is_symlink()
           and digest(old / "tools" / Path(name).name) == sha for name,sha in TOOLS.items()):
        for name, sha in TOOLS.items():
            dest = folder / Path(name).name
            shutil.copy2(old / "tools" / dest.name, dest)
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
            if os.name == "nt" and dest.suffix.lower() == ".exe":
                # Preserve the same Internet zone as downloads made by the desktop application.
                try:
                    Path(str(dest) + ":Zone.Identifier").write_bytes(b"[ZoneTransfer]\r\nZoneId=3\r\n")
                except OSError:
                    print(f"{dest.name} için Windows internet işareti kaydedilemedi.", flush=True)
    archive.unlink()


def check_tools(stage, runtime=None):
    py = (runtime or stage / "runtime") / "python.exe"
    tools = stage / "tools"
    commands = [[py, "-I", "-B", "-m", "yt_dlp", "--ignore-config", "--version"],
                [tools / "ffmpeg.exe", "-version"], [tools / "ffprobe.exe", "-version"]]
    for cmd, expected in zip(commands, ("2026.12.12", "8.1.1", "8.1.1")):
        test = subprocess.run(cmd, capture_output=True, timeout=45, cwd=stage, stdin=subprocess.DEVNULL)
        if test.returncode or expected.encode() not in test.stdout.split(b"\n", 1)[0]:
            raise ValueError(f"{cmd[0].name} çalıştırılamadı. Güvenlik ayarlarını kapatmayın.")
        print("  " + test.stdout.decode("utf-8", "replace").splitlines()[0][:65], flush=True)


MARKER = ".idmlite-video"
SETUP_ERRORS = (OSError, ValueError, http.client.HTTPException, zipfile.BadZipFile, KeyError, subprocess.SubprocessError)


def check_destination(dst):
    marker = dst / MARKER
    for child in (dst, marker, *[dst / name for name in
                                ("chrome", "runtime", "tools", "yerel", "files.json", "setup.json")]):
        masaustu.check_path(child)
    if dst.exists() and (not marker.is_file() or marker.read_text(encoding="ascii") != kaydet.NAME):
        raise ValueError("Hedef klasörde başka dosyalar var. Mevcut klasör korundu.")


def apply_files(stage, dst, files):
    # Commit only verified package files. Roll back a partial update if a running app locks a file.
    with tempfile.TemporaryDirectory(dir=stage.parent) as tmp:
        backup = Path(tmp)
        replaced = []
        try:
            for rel in files:
                src = stage / rel
                target = dst / rel
                masaustu.check_path(target)
                target.parent.mkdir(exist_ok=True)
                if target.is_file() and digest(target) == digest(src):
                    continue
                if target.exists():
                    if not target.is_file():
                        raise ValueError("Bu konumdaki dosya ve klasörler korunuyor.")
                    saved = backup / rel
                    saved.parent.mkdir(exist_ok=True)
                    shutil.copy2(target, saved)
                src.replace(target)
                replaced.append(rel)
        except (OSError, ValueError):
            for rel in reversed(replaced):
                if (backup / rel).is_file():
                    (backup / rel).replace(dst / rel)
                else:
                    (dst / rel).unlink(missing_ok=True)
            raise


def stage_files(stage, existing_chrome):
    files = json.loads((SRC / "files.json").read_text(encoding="utf-8"))
    if (not isinstance(files, dict) or not {"chrome/manifest.json", "yerel/baslat.cmd", "yerel/video_job.py",
                                            "yerel/dosya.cmd", "yerel/dosya.py", "yerel/masaustu.py",
                                            "yerel/social.py", "runtime/python.exe"}.issubset(files)):
        raise ValueError("Paket eksik. ZIP’in tamamını yeniden ayıklayın.")
    if existing_chrome is not None:
        masaustu.check_path(existing_chrome)
    paths = []
    for key, sha in files.items():
        rel = safe_rel(key)
        target = stage / rel
        target.parent.mkdir(exist_ok=True)
        source = (SRC.parent / "extension" / rel) if rel.parts[0] == "chrome" else SRC / rel
        masaustu.check_path(source.parent)
        masaustu.check_path(source)
        shutil.copy2(source, target)
        verified(target, sha)
        if existing_chrome is not None and rel.parts[0] == "chrome":
            # A developer copy must already match this exact package before it can be authorized.
            verified(existing_chrome / rel.name, sha)
        paths.append(rel)
    kaydet.host_manifest(stage / "yerel")
    if json.loads((stage / "chrome" / "manifest.json").read_text(encoding="utf-8"))["version"] != masaustu.VERSION:
        raise ValueError("Chrome eklentisi ve kurulum sürümleri farklı. Yeni ZIP’i ayrı klasöre ayıklayın.")
    (stage / MARKER).write_text(kaydet.NAME, encoding="ascii")
    (stage / "files.json").write_text(json.dumps(files, sort_keys=True), encoding="utf-8")
    return [MARKER, *paths, "files.json"]


def install(reg, dst, existing_chrome=None):
    check_destination(dst)
    helpers = dst / "yerel"
    chrome = existing_chrome or dst / "chrome"
    extension_id = kaydet.unpacked_id(chrome)
    # Validate existing registry keys before changing installed files.
    for desktop in (False, True):
        kaydet.configure(reg, helpers, desktop=desktop, remove=True, dry_run=True)
    print("1/3   idmLite " + masaustu.VERSION + " paketi denetleniyor…", flush=True)
    with tempfile.TemporaryDirectory(prefix="idmLite-hazirlik-", dir=dst.parent) as tmp:
        stage = Path(tmp) / "yeni"
        stage.mkdir()
        files = stage_files(stage, existing_chrome)
        dst.mkdir(exist_ok=True)
        apply_files(stage, dst, files)

        print("2/3   Dosya aktarımı bağlanıyor…", flush=True)
        # The WPF bridge binds "version" to its assembly. Track the extension independently.
        ready = {"version": masaustu.DESKTOP_VERSION, "extensionVersion": masaustu.VERSION,
                 "chromePath": str(chrome), "filesReady": False, "videoReady": False}
        try:
            if not masaustu.prepare(SRC.parent, dst):
                raise ValueError("Tam Windows ZIP’ini ayıklayıp KUR.cmd’yi açın.")
            kaydet.configure(reg, helpers, override=extension_id, desktop=True)
            ready["filesReady"] = True
            print("Dosya aktarımı hazır.", flush=True)
        except SETUP_ERRORS as exc:
            print("Masaüstü bağlantısı kurulamadı.", str(exc).split("?")[0][:240])
            print("Açık indirmeleri bitirip idmLite’tan çıkın ve KUR.cmd’yi yeniden açın.")
            print("Bu sırada dosyaları Chrome’dan indirebilirsiniz.")

        print("3/3   Video araçları hazırlanıyor…", flush=True)
        try:
            fetch_tools(stage, dst)
            check_tools(stage, runtime=dst / "runtime")
            apply_files(stage, dst, [Path("tools") / Path(name).name for name in TOOLS])
            kaydet.configure(reg, helpers, override=extension_id)
            ready["videoReady"] = True
            print("Video araçları hazır.", flush=True)
        except SETUP_ERRORS as exc:
            print("Video araçları kurulamadı.", str(exc).split("?")[0][:240])
            # Do not leave a previously registered video launcher pointing at rejected tools.
            kaydet.configure(reg, helpers, remove=True)
            if ready["filesReady"]:
                print("Dosya aktarımı hazır. İnternet bağlantınızı kontrol edip KUR.cmd’yi yeniden açın.")
            print("Güvenlik ayarlarınızı kapatmayın.")
        (stage / "setup.json").write_text(json.dumps(ready), encoding="utf-8")
        apply_files(stage, dst, ["setup.json"])
        if not (ready["filesReady"] or ready["videoReady"]):
            raise ValueError("İki bağlantı da kurulamadı. Manuel indirmek için idmLite.exe’yi açın.")
    return chrome


def remove(reg, dst):
    check_destination(dst)
    helpers = dst / "yerel"
    for desktop in (True, False):
        kaydet.configure(reg, helpers, desktop=desktop, remove=True, dry_run=True)
    for desktop in (True, False):
        kaydet.configure(reg, helpers, desktop=desktop, remove=True)
    if not dst.exists():
        return
    masaustu.remove(dst)
    # Never recurse into a profile or a user-selected developer folder. Preserve modified files.
    index = dst / "files.json"
    if index.is_file():
        files = json.loads(index.read_text(encoding="utf-8"))
        items = [(safe_rel(key), sha) for key, sha in files.items()]
        items.extend((Path("tools") / Path(name).name, sha) for name, sha in TOOLS.items())
        for rel, sha in items:
            target = dst / rel
            masaustu.check_path(target)
            if target.is_file() and digest(target) == sha:
                target.unlink()
        index.unlink()
        (dst / "setup.json").unlink(missing_ok=True)
    for name in ("chrome", "runtime", "tools", "yerel"):
        path = dst / name
        if path.is_dir() and not any(path.iterdir()):
            path.rmdir()
    if set(dst.iterdir()) == {dst / MARKER}:
        (dst / MARKER).unlink()
        dst.rmdir()


def choose(prompt, choices):
    while True:
        value = input(prompt).strip().lower()
        if value in choices:
            return value
        print("Seçeneklerden birini yazıp Enter’a basın.")


def launch(bundle):
    masaustu.validate(bundle)
    subprocess.Popen([str(bundle / "idmLite.exe")], cwd=bundle, close_fds=True)


def guided_update(home, bundle):
    previous = guncelle.previous(home, bundle)
    if previous:
        print("\nÖnceki idmLite klasörü", previous)
        how = choose("1 Bu klasörü kullan   2 Başka klasör seç   0 Vazgeç  > ", {"0", "1", "2"})
        if how == "0":
            return False
        if how == "2":
            previous = None
    if not previous:
        previous = guncelle.pick_folder()
    if previous is None:
        return False
    target = Path(os.environ["USERPROFILE"]) / "Downloads" / "idmLite"
    print("\nÖnceki klasör", previous)
    print("Yeni uygulama", bundle)
    print("Önceki ayarlar ve geçmiş bu klasöre aktarılır. Yerel yedek de oluşturulur.")
    print("Eski Downloads içindeki tüm dosyaların ve yarım işlerin kopyalanacağı yer")
    print(target)
    print("Özel klasörler yerinde kalır. Sıradaki işler kendiliğinden başlamaz.")
    print("Eski klasörü silmeyin. İşlem bitince yeni uygulamayı kullanın.")
    print("Önce eski uygulamada, saatin yanındaki idmLite simgesinden Çıkış’ı seçin.")
    if choose("Kendi güvendiğiniz kurulumdan kopyalansın mı? E / H  > ", {"e", "h"}) != "e":
        return False
    with guncelle.exclusive():
        masaustu.validate(bundle)
        count = guncelle.migrate(previous, bundle, target)
    print(f"{count} kayıt ve ayarlar doğrulandı. Yedek klasörü", bundle / guncelle.BACKUP)
    print("Yedekler ve geçmiş özel bilgiler içerebilir. Başkalarıyla yalnız temiz ZIP’i paylaşın.")
    return True


def welcome(home, bundle):
    print("\nidmLite  " + masaustu.VERSION + "  •  Başlangıç\n")
    print("1   Dosya indir     Uygulamayı aç ve URL ekle’yi kullan.")
    print("2   Chrome’u bağla  Dosya ve video desteği kur veya onar.")
    print("3   Güncelle        Önceki sürümün ayar ve geçmişini aktar.")
    print("0   Çık")
    if not (bundle / "state.db").exists() and (home / "bridge.json").exists():
        print("\nÖnceden Chrome bağlantısı kurulmuş. Eski kayıtlarınız için önce 3’ü seçin.")
    print("\nWindows engellerse güvenliği kapatmayın.")
    option = choose("Seçiminiz  > ", {"0", "1", "2", "3"})
    if option == "3":
        if not guided_update(home, bundle):
            return False
        option = choose("1 Uygulamayı aç   2 Chrome bağlantısını güncelle   0 Çık  > ", {"0", "1", "2"})
    if option == "1":
        launch(bundle)
    return option == "2"


def overview(home, chrome):
    state = json.loads((home / "setup.json").read_text(encoding="utf-8"))
    print("\nDosya aktarımı    ", "Hazır" if state["filesReady"] else "Kurulamadı. Chrome indirmeye devam eder.")
    print("Video araçları    ", "Hazır" if state["videoReady"] else "Eksik. İnternet varken 00-BASLA → 2 ile onarın.")
    print("Chrome eklentisi   Tarayıcıda yükleyin veya yenileyin.\n")
    print("1. Chrome adres çubuğuna chrome://extensions yazıp Enter’a basın.")
    print("2. Geliştirici modu’nu açın. Paketlenmemiş öğe yükle’yi seçin.")
    print("3. Açılan klasörde chrome’u seçin. Zaten yüklüyse kartındaki Yenile’ye basın.")
    print(str(chrome), flush=True)
    print("4. idmLite simgesini sabitleyin. İlk dosyada URL ekle’yi onaylayın.")
    print("Son durumu uygulamada Araçlar → Eklenti kurulumu bölümünden kontrol edin.")


def main():
    import winreg
    dst = Path(os.environ["LOCALAPPDATA"]) / PRODUCT
    parser = argparse.ArgumentParser()
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--remove", action="store_true")
    mode.add_argument("--guided", action="store_true")
    parser.add_argument("--no-open", action="store_true")
    parser.add_argument("--existing-chrome", type=Path)
    args = parser.parse_args()
    if args.remove:
        remove(winreg, dst)
        print("Chrome bağlantısı kaldırıldı. Eklentiyi chrome://extensions sayfasından kaldırın.")
        print("İndirmeleriniz korundu.")
        if dst.exists():
            print("Değiştirilmiş veya eski dosyalar korundu:", dst)
        return
    if args.guided:
        if args.no_open or args.existing_chrome:
            parser.error("Etkileşimli başlangıç ayrı kullanılmalıdır.")
        if not welcome(dst, SRC.parent):
            return
    elif not args.no_open and not args.existing_chrome and not (SRC.parent / "state.db").exists():
        if guncelle.previous(dst, SRC.parent):
            print("Önceki sürüm bulundu. Aktarım yalnız temiz bir klasöre yapılabilir.")
            answer = choose("1 Geçmişi aktar   2 Yalnızca Chrome’u kur   0 Çık  > ", {"0", "1", "2"})
            if answer == "0" or (answer == "1" and not guided_update(dst, SRC.parent)):
                return
    chrome = install(winreg, dst, args.existing_chrome.resolve(strict=True) if args.existing_chrome else None)
    overview(dst, chrome)
    if not args.no_open:
        os.startfile(str(chrome.parent))
        if args.guided and choose("1 Uygulamayı aç   0 Çık  > ", {"0", "1"}) == "1":
            launch(SRC.parent)


if __name__ == "__main__":
    try:
        main()
    except (*SETUP_ERRORS, sqlite3.Error, EOFError) as err:
        print("Kurulum tamamlanamadı.", str(err).split("?")[0][:240])
        print("ZIP’i ayrı bir klasöre ayıklayıp tekrar deneyin. Güvenlik ayarlarını kapatmayın.")
        sys.exit(1)
