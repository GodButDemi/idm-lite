"""One local, isolated job. Only the desktop app chooses the working directory."""
import json
from pathlib import Path
import re
import shutil
import sys

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT))
import indir
from social import SITES, Post


def parse(data, folder):
    if (not isinstance(data, dict) or set(data) - {"url", "height", "directory", "limitKBps", "sharedBandwidth"}
            or type(data.get("sharedBandwidth", False)) is not bool):
        raise ValueError()
    if not Path(data["directory"]).is_absolute() or not Path(data["directory"]).samefile(folder):
        raise ValueError()
    url = data["url"]
    limit = data.get("limitKBps") or 0
    if type(limit) is not int or not 0 <= limit <= 2147483647 or not isinstance(url, str):
        raise ValueError()
    youtube = re.fullmatch(r"https://www\.youtube\.com/watch\?v=([A-Za-z0-9_-]{11})", url)
    if youtube:
        key, height = indir.video_request({"id": youtube[1], "height": data.get("height") or 1})
        return key, height, limit
    for site, (_, _, pattern) in SITES.items():
        if pattern.fullmatch(url) and not data.get("height"):
            return Post(site, url), None, limit
    raise ValueError()


def emit(data):
    print(json.dumps(data, allow_nan=False), flush=True)


def charge(size):
    print(f"debit:{size}", flush=True)
    if sys.stdin.buffer.readline(8).strip() != b"ok":
        raise indir.Problem("Masaüstü ile hız denetimi kesildi. İndirmeyi yeniden deneyin.")


def execute(data, folder):
    key, height, limit = parse(data, folder)
    if not all(shutil.which(cmd) for cmd in ("ffprobe", "ffmpeg")):
        raise indir.Problem("Video araçları eksik. ZIP klasöründen KUR.cmd ile onarın. Dosya indirme kullanılabilir.")
    if any(folder.iterdir()):
        raise indir.Problem("Geçici video klasörü boş değil. İndirmeyi yeniden başlatın.")
    try:
        budget = charge if data.get("sharedBandwidth") else None
        path, facts = indir.download(key, height, folder, lambda _: None, emit, limit, budget)
        path.rename(folder / path.name)
        emit(dict(fileName=path.name, **{name: facts[name] for name in
             ("title", "width", "height", "video", "audio", "duration", "channels")}))
    finally:
        for name in ("transfer-0", "transfer-1"):
            part = folder / name
            if part.is_dir() and not part.is_symlink() and not getattr(part, "is_junction", lambda: False)():
                shutil.rmtree(part, ignore_errors=True)


if __name__ == "__main__":
    try:
        raw = sys.stdin.buffer.readline(8193)
        if len(raw) > 8192:
            raise ValueError()
        execute(json.loads(raw.decode("utf-8-sig")), Path.cwd().resolve())
    except Exception as exc:
        if isinstance(exc, indir.Problem):
            message = str(exc)
        elif isinstance(exc, (ValueError, KeyError, TypeError)):
            message = "Video adresi veya görev bilgisi geçersiz. Eklentiyi ve uygulamayı birlikte güncelleyin."
        else:
            message = "Video hazırlanamadı. Disk alanını ve KUR.cmd ile video kurulumunu kontrol edin."
        emit({"error": message})
        sys.exit(1)
