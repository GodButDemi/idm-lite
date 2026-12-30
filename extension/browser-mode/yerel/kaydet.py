"""One-time, per-user Chrome Native Messaging registration for the portable bundle."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import sys
import tempfile

ROOT = Path(__file__).resolve().parent
NAME = "com.idmlite.video.portable"
KEY = rf"Software\Google\Chrome\NativeMessagingHosts\{NAME}"
FILES = "com.idmlite.files.portable"
FILES_KEY = rf"Software\Google\Chrome\NativeMessagingHosts\{FILES}"


def unpacked_id(folder):
    """Chromium hashes the native absolute path, normalizing only the drive letter."""
    path = str(folder)
    if re.match(r"^[a-zA-Z]:\\", path):
        path = path[0].upper() + path[1:]
    digest = hashlib.sha256(path.encode("utf-16-le")).hexdigest()[:32]
    return digest.translate(str.maketrans("0123456789abcdef", "abcdefghijklmnop"))


def host_manifest(root, override=None):
    chrome = root.parent / "chrome"
    launcher = root / "baslat.cmd"
    if re.search(r'[&|<>^%!"()\x00-\x1f]', str(launcher)) or str(launcher).startswith("\\\\"):
        raise ValueError("Paketi özel kabuk karakterleri içermeyen yerel bir klasöre taşıyın.")
    extension = json.loads((chrome / "manifest.json").read_text(encoding="utf-8-sig"))
    if (not isinstance(extension, dict) or extension.get("manifest_version") != 3
            or extension.get("name") not in ("idmLite","idmLite · Tarayıcı modu")
            or not isinstance(extension.get("permissions"), list)
            or "nativeMessaging" not in extension["permissions"]):
        raise ValueError("chrome klasöründe uyumlu idmLite eklentisi bulunamadı.")
    if not launcher.is_file() or launcher.is_symlink():
        raise ValueError("yerel klasöründe baslat.cmd bulunamadı.")
    if "key" in extension and override is None:
        raise ValueError("Bu paket için chrome://extensions sayfasındaki kimliği --id ile belirtin.")
    extension_id = unpacked_id(chrome) if override is None else override
    if not re.fullmatch(r"[a-p]{32}", extension_id):
        raise ValueError("Chrome eklenti kimliği a-p aralığında 32 küçük harften oluşmalı.")
    return {"name": NAME, "description": "idmLite video", "type": "stdio",
            "path": str(launcher), "allowed_origins": [f"chrome-extension://{extension_id}/"]}


def registered_views(reg, path, key=KEY):
    # Chrome looks in the 32-bit view first. HKCU\Software may share both views.
    views = []
    for view in (reg.KEY_WOW64_32KEY, reg.KEY_WOW64_64KEY):
        try:
            handle = reg.OpenKey(reg.HKEY_CURRENT_USER, key, 0, reg.KEY_READ | view)
        except FileNotFoundError:
            continue
        with handle:
            count, values, _ = reg.QueryInfoKey(handle)
            if count or values != 1:
                raise ValueError("Beklenmeyen Chrome kaydı korunuyor.")
            try:
                existing, kind = reg.QueryValueEx(handle, "")
            except FileNotFoundError:
                raise ValueError("Chrome kaydının varsayılan değeri yok.") from None
            if kind != reg.REG_SZ or Path(existing) != path:
                raise ValueError("Başka bir Chrome kaydı var. Önce eski pakette KALDIR.cmd’yi açın.")
            views.append(view)
    return views


def configure(reg, root, *, override=None, remove=False, dry_run=False, desktop=False):
    name,key = (FILES,FILES_KEY) if desktop else (NAME,KEY)
    launcher = root / ("dosya.cmd" if desktop else "baslat.cmd")
    path = root / (name + ".json")
    views = registered_views(reg, path, key)
    if any(p.is_symlink() or getattr(p, "is_junction", lambda: False)() for p in (path, root, root.parent)):
        raise ValueError("Simgesel bağlantı olan kayıt dosyasına dokunulmadı.")
    if path.exists():
        old = json.loads(path.read_text(encoding="utf-8-sig"))
        # The previous portable manifest pointed at the desktop's shared host.
        # Rebind the portable entry only. Leave the old app's host and keys untouched.
        known = {str(launcher)}
        if desktop:
            known.add(str(root.parents[1] / "idmLite" / "native" / "IdmLite.NativeHost.exe"))
            known.add(str(root.parent / "native" / "IdmLite.NativeHost.exe"))
        if (not isinstance(old, dict) or old.get("name") != name or old.get("type") != "stdio"
                or not isinstance(old.get("path"), str) or old["path"] not in known):
            raise ValueError("Kayıt dosyası bu pakete ait görünmüyor.")
    if remove:
        if not dry_run:
            for view in views:
                try:
                    reg.DeleteKeyEx(reg.HKEY_CURRENT_USER, key, view, 0)
                except FileNotFoundError:
                    pass  # Removing a shared HKCU key already removed the second view.
            path.unlink(missing_ok=True)
        return f"HKCU\\{key} ve {path} " + ("kaldırılacak." if dry_run else "kaldırıldı.")

    manifest = host_manifest(root, override)
    if desktop:
        script = root / "dosya.py"
        if not launcher.is_file() or launcher.is_symlink() or not script.is_file() or script.is_symlink():
            raise ValueError("Masaüstü bağlantısı bulunamadı.")
        manifest.update(name=name, path=str(launcher), description="idmLite desktop")
    if not dry_run:
        with tempfile.NamedTemporaryFile(dir=root, delete=False, mode="w", encoding="utf-8") as f:
            tmp = Path(f.name)
            json.dump(manifest, f, ensure_ascii=False, indent=2)
        try:
            tmp.replace(path)
        finally:
            tmp.unlink(missing_ok=True)
        if not views:
            with reg.CreateKeyEx(reg.HKEY_CURRENT_USER, key, 0, reg.KEY_SET_VALUE | reg.KEY_WOW64_32KEY) as handle:
                reg.SetValueEx(handle, "", 0, reg.REG_SZ, str(path))
    note = "Önizleme" if dry_run else "Chrome bağlantısı hazır"
    return f"{note}\nHKCU\\{key}\n{path}\n{manifest['allowed_origins'][0]}"


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    options = parser.add_mutually_exclusive_group()
    options.add_argument("--id", help="chrome://extensions sayfasındaki eklenti kimliği")
    options.add_argument("--remove", action="store_true", help="Yalnızca bu paketin bağlantısını kaldır")
    parser.add_argument("--dry-run", action="store_true", help="Değişiklik yapmadan denetle")
    args = parser.parse_args()
    if sys.platform != "win32":
        sys.exit("Chrome kayıt işlemi Windows gerektirir.")
    import winreg
    try:
        print(configure(winreg, ROOT, override=args.id, remove=args.remove, dry_run=args.dry_run))
    except (OSError, ValueError) as error:
        sys.exit(f"İşlem yapılamadı. {error}")
