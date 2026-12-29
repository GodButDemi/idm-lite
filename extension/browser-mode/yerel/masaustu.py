"""Use the verified 0.11.0 bridge in the exact location trusted by the desktop pipe."""
import hashlib
import json
from pathlib import Path
import shutil
import tempfile

HOST = "IdmLite.NativeHost.exe"
HOST_HASH = "6936fd4f6846646ea11ec1515ebd0e2e4d87f24bbc9c07ebb5d9ef620ed357c1"
REQUIRED = {
    "idmLite.exe": "0dc0d8a57d778767ffaae7f6e9bd231ccf40fbacb83338d9eb712ebb07f8b5a7",
    "idmLite.dll": "3d4ed37b9d76a10d59109662898bb1fa32ea1901c6d3711d65fd5973a1575f23",
    "IdmLite.Core.dll": "0a4c6ebf30c386334b2d3a0166985946be46d5b88387bd38ab9b8aedda13eef8",
    "IdmLite.Browser.dll": "f0353888db9ecc9fdbd2f765e35a34f44310c74c8b91452490d9dd4c8fca11af",
    "native-host/" + HOST: HOST_HASH,
}


def check_path(path):
    if path.is_symlink() or getattr(path, "is_junction", lambda: False)():
        raise ValueError("Beklenmeyen bağlantı. Mevcut dosyalar korunuyor.")


def verify(path, expected):
    check_path(path)
    with path.open("rb") as f:
        if hashlib.file_digest(f,"sha256").hexdigest() != expected:
            raise ValueError(f"{path.name} bu masaüstü sürümüyle eşleşmiyor.")


def validate(folder):
    if not folder.is_absolute() or str(folder).startswith(("\\\\","//")):
        raise ValueError("Yerel bir uygulama klasörü gerekli.")
    check_path(folder)
    check_path(folder/"native-host")
    for file, sha in REQUIRED.items():
        verify(folder / file, sha)


def prepare(bundle, local):
    folder = local / "idmLite" / "native"
    host = folder / HOST
    config = folder / "app.json"
    for path in (folder.parent, folder, config, host):
        check_path(path)
    if config.is_file():
        data = json.loads(config.read_text(encoding="utf-8-sig"))
        value = data.get("appPath") if isinstance(data,dict) else None
        if not isinstance(value,str) or Path(value).name.lower()!="idmlite.exe":
            raise ValueError("Mevcut uygulama kaydı tanınmadı.")
        app = Path(value)
        if app.is_absolute() and not str(app).startswith(("\\\\","//")) and app.is_file():
            validate(app.parent)
            verify(host, HOST_HASH)
            return app
        raise ValueError("Önceden kayıtlı idmLite konumunu kontrol edin.")
    if not (bundle/"idmLite.exe").is_file():
        return None
    validate(bundle)
    if folder.exists() and any(folder.iterdir()):
        raise ValueError("Başka bir kurulumun bağlantı dizini korunuyor.")
    folder.parent.mkdir(exist_ok=True)
    app = bundle / "idmLite.exe"
    # Stage only the two files needed by the official host. Do not occupy the
    # app's standard browser keys or change the desktop URL protocol.
    with tempfile.TemporaryDirectory(dir=folder.parent) as tmp:
        stage = Path(tmp) / "bridge"
        stage.mkdir()
        shutil.copyfile(bundle/"native-host"/HOST, stage/HOST)
        verify(stage/HOST, HOST_HASH)
        (stage/"app.json").write_text(json.dumps({"appPath":str(app)}), encoding="utf-8")
        if folder.exists():
            folder.rmdir()  # Only an empty directory can be replaced.
        stage.rename(folder)
    return app
