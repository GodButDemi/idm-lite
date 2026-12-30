"""Opt-in, copy-only migration of a previous local idmLite installation."""
from contextlib import closing, contextmanager, ExitStack
import hashlib
import json
import os
from pathlib import Path
import shutil
import sqlite3
import tempfile

import masaustu

DEFAULT = r"%USERPROFILE%\Downloads\idmLite"
BACKUP = "Onceki-surum-yedegi"


@contextmanager
def exclusive():
    """Take the same local mutex as the desktop, without ever terminating the application."""
    import ctypes
    from ctypes import wintypes
    kernel = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel.CreateMutexW.argtypes = (wintypes.LPVOID, wintypes.BOOL, wintypes.LPCWSTR)
    kernel.CreateMutexW.restype = wintypes.HANDLE
    kernel.ReleaseMutex.argtypes = kernel.CloseHandle.argtypes = (wintypes.HANDLE,)
    ctypes.set_last_error(0)
    handle = kernel.CreateMutexW(None, True, r"Local\idmLite-v1")
    existing = ctypes.get_last_error() == 183
    if not handle or existing:
        if handle:
            kernel.CloseHandle(handle)
        raise ValueError("Önce saatin yanındaki idmLite simgesinden Çıkış’ı seçin.")
    try:
        yield
    finally:
        kernel.ReleaseMutex(handle)
        kernel.CloseHandle(handle)


def pick_folder():
    """Use the built-in Windows file picker. Never run a selected executable."""
    import ctypes
    from ctypes import wintypes as w

    class OpenFileName(ctypes.Structure):
        _fields_ = [
            ("size", w.DWORD), ("owner", w.HWND), ("instance", w.HINSTANCE),
            ("filter", w.LPCWSTR), ("custom", w.LPWSTR), ("capacity", w.DWORD), ("index", w.DWORD),
            ("file", w.LPWSTR), ("maxfile", w.DWORD), ("titleFile", w.LPWSTR), ("maxtitle", w.DWORD),
            ("directory", w.LPCWSTR), ("title", w.LPCWSTR), ("flags", w.DWORD),
            ("offset", w.WORD), ("extension", w.WORD), ("default", w.LPCWSTR),
            ("data", w.LPARAM), ("hook", w.LPVOID), ("template", w.LPCWSTR),
            ("reserved", w.LPVOID), ("padding", w.DWORD), ("flagsEx", w.DWORD),
        ]

    buf = ctypes.create_unicode_buffer(32768)
    opts = OpenFileName()
    opts.size = ctypes.sizeof(opts)
    opts.title = "Önceki klasördeki idmLite.exe dosyasını seçin"
    opts.filter = "idmLite uygulaması\0idmLite.exe\0\0"
    opts.file, opts.maxfile = ctypes.cast(buf, w.LPWSTR), len(buf)
    opts.flags = 0x80000 | 0x1000 | 0x800 | 0x8 | 0x4  # Explorer, existing file/path, no chdir
    if not ctypes.windll.comdlg32.GetOpenFileNameW(ctypes.byref(opts)):
        return None
    app = Path(buf.value)
    if app.name.casefold() != "idmlite.exe":
        raise ValueError("Eski sürümün idmLite.exe dosyasını seçin.")
    return app.parent


def local(path):
    if not path.is_absolute() or str(path).startswith(("\\", "//")) or ".." in path.parts:
        raise ValueError("Yerel bir klasör gerekli.")
    for parent in (*path.parents, path):
        masaustu.check_path(parent)
    return path


def previous(home, bundle):
    if not (home / "bridge.json").is_file():
        return None
    prior = masaustu.owned(home)
    if not prior:
        return None
    app = local(Path(prior["appPath"]))
    if app.parent == bundle or not app.is_file() or not (app.parent / "state.db").is_file():
        return None
    return app.parent


def copy_verified(source, target):
    if not local(source).is_file() or target.exists():
        raise ValueError("Dosya güvenle kopyalanamadı. Eski dosyalar korundu.")
    shutil.copy2(source, target)
    # Depending on Python and Windows versions copy2 may omit alternate data streams.
    if os.name == "nt":
        try:
            marker = Path(str(source) + ":Zone.Identifier").read_bytes()
        except FileNotFoundError:
            pass
        else:
            Path(str(target) + ":Zone.Identifier").write_bytes(marker)
    with source.open("rb") as before, target.open("rb") as after:
        if hashlib.file_digest(before, "sha256").digest() != hashlib.file_digest(after, "sha256").digest():
            raise ValueError("Kopya doğrulanamadı. Eski dosyalar korundu.")


def snapshot(source, target):
    # Only our app's two tables may be migrated. No triggers, virtual tables or attached schemas.
    with closing(sqlite3.connect(source.as_uri() + "?mode=ro", uri=True, timeout=3)) as old:
        old.execute("PRAGMA trusted_schema=OFF")
        old.execute("PRAGMA query_only=ON")
        tables = old.execute("SELECT name,type FROM pragma_table_list WHERE schema='main' AND name NOT LIKE 'sqlite_%'").fetchall()
        if (set(tables) != {("downloads", "table"), ("segments", "table")}
                or old.execute("SELECT 1 FROM sqlite_schema WHERE type='trigger'").fetchone()
                or old.execute("PRAGMA quick_check").fetchall() != [("ok",)]
                or old.execute("PRAGMA foreign_key_check").fetchone()):
            raise ValueError("Önceki indirme geçmişi doğrulanamadı.")
        with closing(sqlite3.connect(target)) as backup:
            old.backup(backup)
            backup.execute("PRAGMA journal_mode=DELETE")
            if backup.execute("PRAGMA quick_check").fetchall() != [("ok",)]:
                raise ValueError("Geçmiş yedeği doğrulanamadı.")


def remap(value, source, target):
    if value in (None, ""):
        return value
    if not isinstance(value, str):
        raise ValueError("Önceki dosya yolu geçersiz.")
    path = Path(value)
    if ".." in path.parts or not path.is_absolute():
        raise ValueError("Önceki kayıt için tam dosya yolu gerekli.")
    if path.is_relative_to(source):
        return str(target / path.relative_to(source))
    return value


def update_records(database, source, target):
    with closing(sqlite3.connect(database)) as db, db:
        db.execute("PRAGMA trusted_schema=OFF")
        rows = db.execute("SELECT id,metadata FROM downloads").fetchall()
        for key, raw in rows:
            job = json.loads(raw)
            if not isinstance(job, dict) or not job.get("Root"):
                raise ValueError("Önceki indirme kaydı geçersiz.")
            for name in ("Root", "TargetPath"):
                if job.get(name):
                    job[name] = remap(job[name], source, target)
            # Do not silently start queued URLs from an imported database.
            if job.get("Status") in (0, 1, 2, 3):
                job["Status"] = 5
            db.execute("UPDATE downloads SET metadata=? WHERE id=?", (json.dumps(job, ensure_ascii=False), key))
        return len(rows)


def copy_downloads(source, scratch):
    """Include completed files no longer in history and nested .idmLite byte checkpoints."""
    scratch.mkdir()
    def fail(exc):
        raise exc
    for base, folders, files in os.walk(source, onerror=fail, followlinks=False):
        root = Path(base)
        destination = scratch / root.relative_to(source)
        for name in folders:
            local(root / name)
            (destination / name).mkdir()
        for name in files:
            copy_verified(root / name, destination / name)


def migrate(old, new, personal):
    """Called with exclusive() held. No updates to the source installation or existing user files."""
    for folder in (old, new, personal):
        local(folder)
    if old == new or not local(old / "idmLite.exe").is_file() or not local(new / "idmLite.exe").is_file():
        raise ValueError("Önceki sürümün ayrı bir klasörde olması gerekir.")
    source = local(old / "Downloads")
    if new.is_relative_to(source) or personal.is_relative_to(old) or personal.is_relative_to(new):
        raise ValueError("Yeni ZIP’i eski indirmeler ve varsayılan hedef dışında bir klasöre ayıklayın.")
    config = local(new / "config.json")
    db = local(old / "state.db")
    if not db.is_file() or not local(old / "config.json").is_file():
        raise ValueError("Bu klasörde taşınabilir idmLite ayarları ve indirme geçmişi bulunamadı.")
    for suffix in ("-wal", "-shm", "-journal"):
        local(old / (db.name + suffix))
    for name in ("state.db", "state.db-wal", "state.db-shm", "state.db-journal", BACKUP):
        if local(new / name).exists():
            raise ValueError("Yeni klasörde yerel veriler var. Temiz bir ZIP klasörü kullanın.")
    if json.loads(config.read_text(encoding="utf-8-sig")) != {"DownloadDirectory": DEFAULT}:
        raise ValueError("Yeni klasörde değiştirilmiş ayarlar var. Temiz bir ZIP klasörü kullanın.")
    settings = json.loads(local(old / "config.json").read_text(encoding="utf-8-sig"))
    if not isinstance(settings, dict):
        raise ValueError("Önceki ayarlar okunamadı.")
    dest = personal
    if dest.exists():
        i = 1
        while local(personal / f"Önceki indirmeler {i}").exists():
            i += 1
        dest = personal / f"Önceki indirmeler {i}"
    # Only the bundled Downloads tree is copied. Existing external folders keep their paths.
    key = next((k for k in settings if k.casefold() == "downloaddirectory"), "DownloadDirectory")
    folder = settings.get(key, "Downloads")
    if not isinstance(folder, str) or not folder:
        raise ValueError("Önceki indirme klasörü okunamadı.")
    previous_folder = old / Path(os.path.expandvars(folder))
    settings[key] = DEFAULT if previous_folder == source else remap(str(previous_folder), source, dest)
    with tempfile.TemporaryDirectory(prefix="aktar-", dir=new) as temp, ExitStack() as cleanup:
        stage = Path(temp)
        backup = stage / BACKUP
        backup.mkdir()
        copy_verified(old / "config.json", backup / "config.json")
        snapshot(db, backup / "state.db")
        copy_verified(backup / "state.db", stage / "state.db")
        count = update_records(stage / "state.db", source, dest)
        copy_verified(config, stage / "default.json")
        (stage / "config.json").write_text(json.dumps(settings, indent=2, ensure_ascii=False), encoding="utf-8")
        scratch = None
        if source.exists():
            if not source.is_dir():
                raise ValueError("Önceki Downloads bir klasör değil.")
            print("Dosyalar ve yarım indirmeler kopyalanıp doğrulanıyor…", flush=True)
            dest.parent.mkdir(parents=True, exist_ok=True)
            files = cleanup.enter_context(tempfile.TemporaryDirectory(prefix="idmLite-", dir=dest.parent))
            scratch = Path(files) / "dosyalar"
            copy_downloads(source, scratch)
        # Rename staged files on the same volumes. Roll back partial publication on errors.
        installed = []
        try:
            for name in (BACKUP, "state.db"):
                (stage / name).rename(new / name)
                installed.append(name)
            (stage / "config.json").replace(config)
            if scratch is not None:
                try:
                    scratch.rename(dest)
                except OSError:
                    (stage / "default.json").replace(config)
                    raise
        except OSError:
            for name in reversed(installed):
                (new / name).rename(stage / name)
            raise
    return count
