"""Validate, install and repair the portable desktop bridge without touching the legacy app."""
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import shutil
import tempfile
import time

VERSION = "0.13.0"
HOST = "IdmLite.NativeHost.exe"
HOST_FILE = "native-host/" + HOST
REQUIRED = {"idmLite.exe", "idmLite.dll", "IdmLite.Core.dll", "IdmLite.Browser.dll",
            "IdmLite.Video.dll", "idmLite.deps.json", "idmLite.runtimeconfig.json", HOST_FILE}


def check_path(path):
    if path.is_symlink() or getattr(path, "is_junction", lambda: False)():
        raise ValueError("Beklenmeyen bağlantı. Mevcut dosyalar korunuyor.")


def verify(path, expected):
    check_path(path)
    with path.open("rb") as f:
        if hashlib.file_digest(f, "sha256").hexdigest() != expected:
            raise ValueError(f"{path.name} bu masaüstü sürümüyle eşleşmiyor.")


def validate(folder):
    if not folder.is_absolute() or str(folder).startswith(("\\", "//")):
        raise ValueError("Yerel bir uygulama klasörü gerekli.")
    check_path(folder)
    check_path(folder / "Video")
    manifest = folder / "Video" / "desktop.json"
    check_path(manifest)
    data = json.loads(manifest.read_text(encoding="utf-8"))
    if (not isinstance(data, dict) or data.get("version") != VERSION
            or not isinstance(data.get("sha256"), dict) or not REQUIRED.issubset(data["sha256"])):
        raise ValueError("Masaüstü paketi eksik veya eski. Yeni ZIP’i ayrı bir klasöre ayıklayın.")
    pins = data["sha256"]
    for name, sha in pins.items():
        rel = PurePosixPath(name)
        if (rel.is_absolute() or ".." in rel.parts or "\\" in name or ":" in name
                or not isinstance(sha, str) or not re.fullmatch("[0-9a-f]{64}", sha)):
            raise ValueError("Masaüstü paket listesi geçersiz.")
        target = folder
        for part in rel.parts:
            target = target / part
            check_path(target)
        verify(target, sha)
    return pins[HOST_FILE]


def owned(root):
    """Only service a bridge with our own receipt, verified binary and no foreign metadata."""
    native = root / "native"
    receipt = root / "bridge.json"
    host, config = native / HOST, native / "app.json"
    for path in (root, native, receipt, config, host):
        check_path(path)
    if not receipt.exists():
        if native.exists() and any(native.iterdir()):
            raise ValueError("Başka bir kurulumun bağlantı dizini korunuyor.")
        return None
    data = json.loads(receipt.read_text(encoding="utf-8"))
    if (not isinstance(data, dict) or not isinstance(data.get("appPath"), str)
            or Path(data["appPath"]).name.lower() != "idmlite.exe"
            or not isinstance(data.get("sha256"), str)
            or not re.fullmatch("[0-9a-f]{64}", data["sha256"])
            or native.exists() and any(p not in (host, config) for p in native.iterdir())):
        raise ValueError("Mevcut masaüstü bağlantısı tanınmadı.")
    if config.exists():
        current = json.loads(config.read_text(encoding="utf-8-sig"))
        if current != {"appPath": data["appPath"]}:
            raise ValueError("Başka bir uygulamanın kaydı korunuyor.")
    if host.exists():
        verify(host, data["sha256"])
    return data


def stop_host(host, destination):
    # The native process exits when its app.json is withdrawn.
    for attempt in range(31):
        try:
            host.rename(destination)
            return
        except PermissionError:
            if attempt == 30:
                raise
            time.sleep(.1)


def replace(root, app=None, digest=None, source=None):
    native = root / "native"
    host, config = native / HOST, native / "app.json"
    receipt = root / "bridge.json"
    native.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=root) as tmp:
        stage = Path(tmp)
        if source is not None:
            # Python's Windows copy2 uses CopyFile2, including the source's zone data.
            shutil.copy2(source, stage / HOST)
            verify(stage / HOST, digest)
            record = {"appPath": str(app)}
            (stage / "app.json").write_text(json.dumps(record), encoding="utf-8")
            (stage / receipt.name).write_text(json.dumps({**record, "sha256": digest}), encoding="utf-8")
        # Keep working files available for rollback until all replacements succeed.
        moved, installed = [], []
        try:
            for part in (config, host, receipt):
                if part.exists():
                    backup = stage / ("old-" + part.name)
                    if part == host:
                        stop_host(part, backup)
                    else:
                        part.rename(backup)
                    moved.append((part, backup))
            if source is not None:
                for part in (host, receipt, config):
                    (stage / part.name).rename(part)
                    installed.append(part)
        except OSError:
            for part in reversed(installed):
                part.unlink(missing_ok=True)
            for part, backup in reversed(moved):
                backup.rename(part)
            raise
    if source is None and not any(native.iterdir()):
        native.rmdir()


def prepare(bundle, root):
    if not (bundle / "idmLite.exe").is_file():
        return None
    digest = validate(bundle)
    prior = owned(root)
    app = bundle / "idmLite.exe"
    if (prior == {"appPath": str(app), "sha256": digest}
            and (root / "native" / HOST).is_file() and (root / "native" / "app.json").is_file()):
        return app
    replace(root, app, digest, bundle / HOST_FILE)
    return app


def remove(root):
    if owned(root):
        replace(root)
