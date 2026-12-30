"""Optional, short-lived local helper for the browser-mode extension. Python 3.11+."""
import argparse
import hashlib
import hmac
import json
import math
from pathlib import Path
import re
import secrets
import shutil
import subprocess
import sys
import tempfile
from threading import Event, Lock, Thread
from time import monotonic
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, quote
from social import Post

ROOT = Path(__file__).resolve().parent
HOST = "127.0.0.1"
PORT = 48721
MAX_BODY = 512
IDLE = 900
LOCAL_PYTHON = ROOT.parent / "runtime" / "python.exe"
if not LOCAL_PYTHON.is_file():
    LOCAL_PYTHON = ROOT.parent / ".venv" / "Scripts" / "python.exe"
PYTHON = str(LOCAL_PYTHON) if LOCAL_PYTHON.is_file() else sys.executable
OPTIONS = ["--ignore-config", "--no-plugin-dirs", "--no-cache-dir", "--no-js-runtimes",
         "--no-remote-components", "--no-playlist", "--no-progress", "--no-update",
         "--socket-timeout", "20", "--retries", "1", "--extractor-retries", "0"]


class Problem(Exception):
    pass


def video_request(data):
    if not isinstance(data, dict) or set(data) != {"id", "height"}:
        raise ValueError()
    key, height = data["id"], data["height"]
    if not isinstance(key, str) or not re.fullmatch(r"[A-Za-z0-9_-]{11}", key):
        raise ValueError()
    if type(height) is not int or not 1 <= height <= 16384:
        raise ValueError()
    return key, height


def native_request(data):
    if isinstance(data, dict) and set(data) == {"platform", "url"}:
        return Post(data["platform"], data["url"]), None
    return video_request(data)


def selection(height, route):
    # The second attempt may switch delivery only, never the advertised resolution.
    quality = f"[height>={height}]"
    if route == "hls":
        video = quality + "[protocol^=m3u8]"
        return f"bv{video}+ba[protocol^=m3u8]/b{video}/bv{video}+ba"
    if route == "direct":
        video = quality + "[protocol=https]"
        return f"bv{video}+ba[protocol=https]/b{video}/bv{video}+ba"
    return f"bv{quality}+ba/b{quality}"


def command(key, height, route=None):
    if isinstance(key, Post):
        if height is not None or route is not None:
            raise ValueError()
        url, extractor = key.url, key.extractor
        # Some public social posts omit availability, live_status or duration.
        # No user session is forwarded. Never follow an embedded external link.
        filters = "availability=?public & live_status~=?^(not_live|was_live)$ & !is_live & !is_drm"
        formats = "bv*+ba/b"
    else:
        video_request({"id": key, "height": height})
        url, extractor = "https://www.youtube.com/watch?v=" + key, "Youtube"
        filters = "availability=public & live_status~=^(not_live|was_live)$ & !is_live & !is_drm"
        formats = selection(height, route)
    # No browser data, externally supplied flags, scripts or arbitrary output paths.
    launcher = [PYTHON, "-E", "-P", "-X", "utf8", "-m", "yt_dlp"]
    if isinstance(key, Post) and key.platform == "instagram":
        # Keep one extraction: enrich incomplete MP4 metadata before yt-dlp sorts it.
        launcher = [PYTHON, "-I", "-B", "-X", "utf8", str(ROOT / "social.py")]
    return launcher + OPTIONS + [
        "--use-extractors", "^" + extractor + "$", "--playlist-items", "1",
        "--no-simulate", "--no-overwrites", "--check-formats", "--abort-on-unavailable-fragments",
        "--fragment-retries", "2", "--match-filter", filters,
        "-S", "res,fps,vbr,abr,acodec:aac,vcodec:h264", "-f", formats,
        "--merge-output-format", "mp4/webm/mkv", "-o", "media.%(ext)s",
        "--print", "%(.{id,display_id,extractor_key,title,duration,width,height,availability,live_status,is_live,is_drm,format_id,protocol,filesize,filesize_approx})j",
        "--", url]


def run(argv, folder, timeout):
    if timeout is None:
        return stream_transfer(argv, folder, lambda _: None, 0)
    return subprocess.run(argv, cwd=folder, stdin=subprocess.DEVNULL, capture_output=True,
                          text=True, encoding="utf-8", errors="replace", timeout=timeout,
                          creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))


def aligned_audio(video, audio):
    # A container may report the same duration for two tracks even if one is corrupt.
    # Timing only shortlists candidates. The chosen output must also decode in full.
    try:
        duration = float(video["duration"])
        length = float(audio["duration"])
        offset = float(audio.get("start_time", 0)) - float(video.get("start_time", 0))
        return (audio.get("channels", 0) > 0 and duration > 0 and length > 0
                and abs(offset) <= 0.5 and abs(duration - length) <= 0.5
                and abs(offset + length - duration) <= 0.5)
    except (KeyError, TypeError, ValueError):
        return False


def select_tiktok_audio(path, info, height, video, audios):
    candidates = [i for i, audio in enumerate(audios) if aligned_audio(video, audio)]
    candidates.sort(key=lambda i: not audios[i].get("disposition", {}).get("default"))
    selected = path.with_name("selected" + path.suffix)
    if selected.exists() or selected.is_symlink():
        raise Problem("Geçici ses seçimi dosyası zaten var.")
    # Bound retries on untrusted input. Preserve video packets and original timestamps.
    for index in candidates[:3]:
        try:
            copy = run(["ffmpeg", "-v", "error", "-nostdin", "-xerror", "-protocol_whitelist", "file",
                        "-i", path.name, "-map", "0:v:0", "-map", f"0:a:{index}", "-c", "copy",
                        "-map_metadata", "-1", "-map_chapters", "-1", "-n", selected.name], path.parent, 3600)
            if copy.returncode:
                continue
            try:
                facts = check_media(selected, info, height, allow_selection=False)
            except Problem:
                continue
            selected.replace(path)
            return facts
        finally:
            selected.unlink(missing_ok=True)
    raise Problem("TikTok videosuyla uyumlu, okunabilir bir ses izi bulunamadı.")


def track_seconds(stream, use_mkv_tags):
    if "duration" in stream:
        return float(stream["duration"])
    if not use_mkv_tags:
        return None
    # FFmpeg's Matroska muxer stores the track end timestamp as HH:MM:SS.nnnnnnnnn.
    stamp = stream.get("tags", {}).get("DURATION")
    if not isinstance(stamp, str) or not re.fullmatch(r"[0-9]{2,6}:[0-5][0-9]:[0-5][0-9](?:\.[0-9]{1,9})?", stamp):
        return None
    hours, minutes, seconds = stamp.split(":")
    return int(hours) * 3600 + int(minutes) * 60 + float(seconds) - float(stream.get("start_time", 0))


def check_media(path, info, height, *, allow_selection=True):
    probe = run(["ffprobe", "-v", "error", "-protocol_whitelist", "file",
                 "-show_entries", "stream=codec_type,codec_name,width,height,channels,duration,start_time:"
                                  "stream_disposition=default:stream_tags=DURATION:format=duration",
                 "-of", "json", path.name], path.parent, 60)
    if probe.returncode:
        raise Problem("FFprobe dosyayı okuyamadı.")
    result = json.loads(probe.stdout)
    streams = result["streams"]
    videos = [s for s in streams if s["codec_type"] == "video"]
    audios = [s for s in streams if s["codec_type"] == "audio"]
    if allow_selection and info.get("extractor_key") == "TikTok" and len(videos) == 1 and len(audios) > 1:
        return select_tiktok_audio(path, info, height, videos[0], audios)
    if len(videos) != 1 or len(audios) != 1 or not audios[0].get("channels"):
        raise Problem("Dosyada tek görüntü ve ses izi doğrulanamadı.")
    v, a = videos[0], audios[0]
    if (not 1 <= v["height"] <= 16384 or not 1 <= v["width"] <= 16384
            or v["height"] < (height or 1) or v["height"] != info.get("height")
            or v["width"] != info.get("width")):
        raise Problem("Görüntü kalitesi istenen düzeyde değil.")
    duration = float(result["format"]["duration"])
    # Reels may omit duration. In that case require both stream durations and full decode.
    expected = info.get("duration")
    use_tags = path.suffix.lower() == ".mkv" and info.get("extractor_key") == "Instagram"
    lengths = [track_seconds(s, use_tags) for s in (v, a)]
    if expected is None and height is None and all(t is not None for t in lengths):
        expected = duration
    expected = float(expected or 0)
    if not math.isfinite(duration) or duration <= 0 or not math.isfinite(expected) or expected <= 0 or abs(duration-expected) > 1.1:
        raise Problem("Dosya süresi kaynakla uyuşmuyor.")
    for length in lengths:
        if length is not None and not (length > 0 and abs(length - duration) <= 0.5):
            raise Problem("Ses ve görüntü süreleri uyuşmuyor.")
    decoded = run(["ffmpeg", "-v", "error", "-nostdin", "-xerror", "-protocol_whitelist", "file",
                   "-i", path.name, "-map", "0:v:0", "-map", "0:a:0", "-f", "null", "-"],path.parent,3600)
    if decoded.returncode:
        raise Problem("Dosya baştan sona okunamadı.")
    return dict(width=v["width"], height=v["height"], audio=a["codec_name"], video=v["codec_name"],
                duration=duration, channels=a["channels"], bytes=path.stat().st_size)


def accepted(key, info):
    if isinstance(key, Post):
        return key.matches(info)
    return (info.get("id") == key and info.get("extractor_key") == "Youtube"
            and info.get("availability") == "public" and not info.get("is_live")
            and not info.get("is_drm") and info.get("live_status") in ("not_live", "was_live"))


class Progress:
    """Combine per-track counters. Never estimate completion from just one track."""
    def __init__(self):
        self.tracks = {}
        self.last = -1
        self.expected = 0
        self.count = 1

    def metadata(self, line):
        record = json.loads(line)
        self.count = len(str(record.get("format_id")).split("+"))
        size = record.get("filesize") or record.get("filesize_approx")
        if isinstance(size, (int, float)) and 0 < size <= 2**53:
            self.expected = int(size)

    def read(self, line):
        data = json.loads(line)
        def number(value):
            return int(value) if type(value) in (float, int) and math.isfinite(value) and 0 <= value <= 2**53 else 0
        key = str(data["id"])
        current = number(data.get("done"))
        total = number(data.get("size")) or number(data.get("estimate"))
        if data.get("status") == "finished":
            total = current
        self.tracks[key] = (current, max(total, current) if total else 0)
        done = sum(pair[0] for pair in self.tracks.values())
        sizes = [pair[1] for pair in self.tracks.values()]
        size = sum(sizes) if all(sizes) and len(sizes) == self.count else self.expected
        if done > size:
            size = 0
        speed = number(data.get("speed"))
        if self.last == done and data.get("status") != "finished":
            return None
        self.last = done
        result = dict(bytes=done, speed=speed)
        if size:
            result["total"] = size
            if speed:
                result["eta"] = math.ceil((size - done) / speed)
        return result


class IdleWatch:
    """Only stall time counts, not time spent transferring or waiting for the rate limiter."""
    def __init__(self, process, folder, timeout=600):
        self.process, self.folder, self.timeout = process, Path(folder), timeout
        self.stopped = Event()
        self.expired = False
        self.changed = monotonic()
        self.sizes = {}

    def check(self):
        try:
            sizes = {p.name: p.stat().st_size for p in self.folder.iterdir() if p.is_file()}
        except OSError:
            sizes = self.sizes
        if sizes != self.sizes:
            self.sizes = sizes
            if self.changed is not None:
                self.changed = monotonic()
        last = self.changed
        if last is not None and monotonic() - last >= self.timeout and self.process.poll() is None:
            self.expired = True
            self.process.kill()

    def monitor(self):
        while not self.stopped.wait(5):
            self.check()
            if self.expired:
                break


def stream_transfer(argv, folder, progress, limit, budget=None):
    template = ('download:IDM:{"id":%(info.format_id)j,"status":%(progress.status)j,'
                '"done":%(progress.downloaded_bytes)j,'
                '"size":%(progress.total_bytes)j,"estimate":%(progress.total_bytes_estimate)j,'
                '"speed":%(progress.speed)j}')
    # Missing fields are otherwise rendered as bare NA, which is invalid JSON.
    flags = ["--progress", "--newline", "--progress-delta", "0.4", "--output-na-placeholder", "null",
             "--progress-template", template]
    if budget:
        # A fixed buffer bounds the amount in flight while the shared ceiling
        # changes. The progress hook is invoked even between UI updates.
        argv = [PYTHON, "-I", "-B", "-X", "utf8", str(ROOT / "social.py"), "--desktop-budget",
                *argv[argv.index("--ignore-config"):]]
        flags += ["--no-resize-buffer", "--buffer-size", "64K"]
    elif limit:
        flags += ["--limit-rate", str(limit * 1024)]
    args = argv[:-2] + flags + argv[-2:]
    counters = Progress()
    # yt-dlp writes progress to stderr when --print is enabled. Use one pipe
    # and mark metadata, so a full second pipe cannot stall the download.
    index = args.index("--print") + 1
    args[index] = "META:" + args[index]
    with subprocess.Popen(args, cwd=folder, stdin=subprocess.PIPE if budget else subprocess.DEVNULL, stdout=subprocess.PIPE,
                          stderr=subprocess.STDOUT, text=True, encoding="utf-8", errors="replace",
                          creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0)) as proc:
        watch = IdleWatch(proc, folder)
        monitor = Thread(target=watch.monitor, daemon=True)
        monitor.start()
        messages, records = "", []
        try:
            for line in proc.stdout:
                if budget and re.fullmatch(r"BLOCK:[0-9]{1,7}", line.strip()):
                    size = int(line[6:])
                    if not 0 < size <= 1048576:
                        raise Problem("Geçersiz video blok boyutu.")
                    watch.changed = None
                    budget(size)
                    proc.stdin.write("ok\n")
                    proc.stdin.flush()
                    watch.changed = monotonic()
                elif line.startswith("META:"):
                    records.append(line[5:])
                    counters.metadata(line[5:])
                elif line.startswith("IDM:"):
                    try:
                        event = counters.read(line[4:])
                    except (ValueError, AttributeError, TypeError, KeyError):
                        continue
                    if event:
                        watch.changed = monotonic()
                        progress(event)
                else:
                    messages = (messages + line)[-32768:]
            code = proc.wait()
            if watch.expired:
                raise Problem("Video aktarımı 10 dakikadır ilerlemiyor. Bağlantınızı kontrol edin.")
            return subprocess.CompletedProcess(args, code, "".join(records), messages)
        finally:
            watch.stopped.set()
            monitor.join()
            if proc.poll() is None:
                proc.kill()


def transfer(key, height, folder, update, progress=None, limit=0, budget=None):
    social = isinstance(key, Post)
    label = key.label if social else "YouTube"
    route = None
    for attempt in range(2):
        # Keep partial tracks from a denied transfer out of the new merge.
        target = folder / f"transfer-{attempt}"
        target.mkdir()
        args = command(key, height, route)
        result = stream_transfer(args, target, progress, limit, budget) if progress else run(args, target, None)
        if re.search(r"no space left|disk full|winerror 112", result.stderr, re.I):
            raise Problem("Disk alanı yetersiz. Yer açıp yeniden deneyin.")
        if result.returncode and re.search(r"permission denied|access is denied|winerror 5\b", result.stderr, re.I):
            raise Problem("Klasöre yazılamadı. Kayıt konumunu ve Windows izinlerini kontrol edin.")
        if result.returncode and re.search(r"HTTP (?:Error )?429\b", result.stderr, re.I):
            raise Problem(f"{label} istekleri geçici olarak sınırladı. Bir süre bekleyip tekrar deneyin.")
        if result.returncode and re.search(r"timed out|name resolution|connection reset|getaddrinfo failed", result.stderr, re.I):
            raise Problem(f"{label} bağlantısı kesildi. İnternet bağlantınızı kontrol edip tekrar deneyin.")
        if "No module named yt_dlp" in result.stderr:
            raise Problem("Bu Python kurulumunda yt-dlp bulunamadı.")
        if re.search(r"login required|sign in to|members.only|requires? authentication|private video|DRM protected",
                     result.stderr, re.I) and (result.returncode or not result.stdout.strip()):
            raise Problem(f"{label} herkese açık bir kayıt sunmadı. Özel veya korumalı içerik desteklenmiyor.")
        try:
            info = json.loads(result.stdout) if result.stdout.strip() else None
        except ValueError as exc:
            raise Problem(f"{label} tek bir video kaydı döndürmedi.") from exc
        if info is not None and (not isinstance(info, dict) or not accepted(key, info)):
            raise Problem("Herkese açık kaynak doğrulanamadı.")
        if result.returncode == 0 and info:
            return target, info
        denied = re.search(r"\bHTTP (?:Error )?403\b|\b403 Forbidden\b", result.stderr, re.I)
        if not social and attempt == 0 and denied and (info or "requested format is not available" in result.stderr.lower()):
            # Mixed HLS + HTTPS may have failed on the direct audio request.
            protocols = str((info or {}).get("protocol") or "").split("+")
            route = "direct" if all(p.startswith("m3u8") for p in protocols) else "hls"
            update(f"YouTube ilk aktarımı reddetti. Aynı kalitede başka bir {height}p kaynağı deneniyor.")
            continue
        if denied:
            raise Problem(f"{label} erişimi reddetti (HTTP 403). İstenen kalitede sesli aktarım tamamlanamadı.")
        if "requested format is not available" in result.stderr.lower():
            raise Problem(f"{label} istenen çözünürlükte sesli video sunmadı. Sekmeyi yenileyip yeniden deneyin.")
        raise Problem(f"{label} üzerinden indirilebilir bir sesli video bulunamadı. Herkese açık tek bir video bağlantısı seçin.")


def download(key, height, folder, update, progress=None, limit=0, budget=None):
    started = monotonic()
    folder, info = transfer(key, height, folder, update, progress, limit, budget)
    transfer_seconds = round(monotonic()-started,2)
    paths = [folder / ("media."+ext) for ext in ("mp4", "webm", "mkv")]
    files = [p for p in paths if p.is_file() and not p.is_symlink()]
    if len(files) != 1:
        raise Problem("Birleştirilmiş tek bir medya dosyası bulunamadı.")
    path = files[0]
    update("Ses ve görüntü baştan sona kontrol ediliyor.")
    facts = check_media(path, info, height)
    with path.open("rb") as src:
        digest = hashlib.file_digest(src,"sha256").hexdigest()
    fallback = key.code if isinstance(key, Post) else key
    title = re.sub(r'[<>:"/\\|?*\x00-\x1f\u202a-\u202e\u2066-\u2069]', "_", info.get("title") or fallback)[:100].strip(". ") or fallback
    facts.update(title=title, formats=info["format_id"], protocol=info["protocol"],
                 transferSeconds=transfer_seconds, sha256=digest)
    return path, facts


class Service(ThreadingHTTPServer):
    allow_reuse_address = False
    daemon_threads = False

    def __init__(self, port=PORT, once=False):
        super().__init__((HOST,port), Handler)
        self.host = f"{HOST}:{self.server_port}"
        self.origin = "http://" + self.host
        self.lock = Lock()
        self.started = monotonic()
        self.deadline = self.started + IDLE
        self.once = once
        self.state = {"state":"idle"}
        self.owner = None
        self.secret = secrets.token_bytes(32)
        self.folder = None

    def issue(self):
        nonce = secrets.token_hex(16)
        return nonce + "." + hmac.digest(self.secret, nonce.encode(), "sha256").hex()

    def valid(self, token):
        if not re.fullmatch(r"[0-9a-f]{32}\.[0-9a-f]{64}",token):
            return False
        return hmac.compare_digest(hmac.digest(self.secret,token[:32].encode(),"sha256").hex(),token[33:])

    def work(self, key, height):
        def update(message):
            with self.lock:
                self.state["message"] = message
        try:
            self.folder = tempfile.TemporaryDirectory(prefix="idmLite-video-")
            path, facts = download(key,height,Path(self.folder.name),update)
            elapsed = round(monotonic()-self.started,2)
            print(json.dumps(dict(id=key,seconds=elapsed,**{k:v for k,v in facts.items() if k!="title"})),flush=True)
            with self.lock:
                self.file = path
                self.state = dict(state="ready", message="Ses ve görüntü doğrulandı.", seconds=elapsed, **facts)
                self.deadline = monotonic()+IDLE
        except Exception as e:
            message = str(e) if isinstance(e,Problem) else "Yerel aktarım tamamlanamadı. Python, FFmpeg ve FFprobe kurulumunu kontrol edin."
            self.cleanup()
            print("Transfer failed", type(e).__name__, message, flush=True)
            with self.lock:
                self.state = dict(state="error",message=message,seconds=round(monotonic()-self.started,2))
                self.deadline = monotonic()+IDLE

    def cleanup(self):
        if self.folder:
            self.folder.cleanup()
            self.folder = None

    def service_actions(self):
        with self.lock:
            expired = self.state["state"] not in ("running","sending") and monotonic()>self.deadline
        if expired:
            Thread(target=self.shutdown,daemon=True).start()


class Handler(BaseHTTPRequestHandler):
    def log_message(self,*args):
        pass

    def setup(self):
        super().setup()
        self.connection.settimeout(15)

    def send(self, code, body, mime="application/json; charset=utf-8"):
        raw = body if isinstance(body,bytes) else json.dumps(body,ensure_ascii=False).encode()
        self.send_response(code)
        self.send_header("Content-Type",mime)
        self.send_header("Cache-Control","no-store")
        self.send_header("X-Content-Type-Options","nosniff")
        self.send_header("Referrer-Policy","same-origin")
        self.send_header("Content-Security-Policy","default-src 'none'; style-src 'unsafe-inline'; script-src 'self'; connect-src 'self'; frame-ancestors 'none'; form-action 'self'; base-uri 'none'")
        self.send_header("Cross-Origin-Resource-Policy","same-origin")
        self.send_header("Content-Length",str(len(raw)))
        self.end_headers()
        self.wfile.write(raw)

    def fail(self,code=403):
        self.send(code,{"error":"İstek doğrulanamadı. Eklentiden tekrar açın."})

    def do_GET(self):
        s=self.server
        if self.headers.get_all("Host")!=[s.host]:
            return self.fail()
        if self.path=="/":
            html=(ROOT/"ui.html").read_bytes().replace(b"@@CSRF@@",s.issue().encode())
            return self.send(200,html,"text/html; charset=utf-8")
        if self.path=="/ui.js":
            return self.send(200,(ROOT/"ui.js").read_bytes(),"text/javascript; charset=utf-8")
        if self.path!="/status":
            return self.fail(404)
        with s.lock:
            if not s.owner or self.headers.get("X-idmLite-CSRF")!=s.owner:
                return self.fail()
            data=s.state.copy()
            if data["state"]=="running":
                data["seconds"]=round(monotonic()-s.started,1)
            if data["state"]=="sending":
                data.update(state="running",message="Dosya Chrome’a aktarılıyor.")
        self.send(200,data)

    def do_POST(self):
        s=self.server
        if "Transfer-Encoding" in self.headers or len(self.headers.get_all("Content-Length",[]))!=1:
            return self.fail()
        try:
            size=int(self.headers["Content-Length"])
            if size<=0:
                return self.fail(413)
            # Drain a bounded body before replying, otherwise Windows can reset the connection.
            payload=self.rfile.read(min(size,MAX_BODY+1))
            if size>MAX_BODY or len(payload)!=size:
                return self.fail(413)
            if (self.headers.get_all("Host")!=[s.host] or self.headers.get_all("Origin")!=[s.origin] or
                    self.headers.get("Sec-Fetch-Site","same-origin")!="same-origin"):
                return self.fail()
            raw=payload.decode("utf-8")
            if self.path=="/start" and self.headers.get_content_type()=="application/json":
                token=self.headers.get("X-idmLite-CSRF","")
                if not s.valid(token):
                    return self.fail()
                key,height=video_request(json.loads(raw))
                with s.lock:
                    if s.state["state"] in ("running","ready","sending") or token==s.owner or (s.once and s.state["state"]=="sent"):
                        return self.send(409,{"error":"Yerel yardımcı meşgul. Önce açık indirmeyi tamamlayın."})
                    s.owner=token
                    s.started=monotonic()
                    s.state=dict(state="running",message="YouTube’dan ses ve görüntü alınıyor.")
                    Thread(target=s.work,args=(key,height)).start()
                return self.send(202,{"ok":True})
            if self.path=="/file" and self.headers.get_content_type()=="application/x-www-form-urlencoded":
                token=parse_qs(raw,strict_parsing=True).get("csrf",[""])[0]
                with s.lock:
                    if not token or token!=s.owner or s.state["state"]!="ready":
                        return self.fail()
                    s.state["state"]="sending"
                return self.attachment(s)
        except (ValueError,TypeError,RecursionError):
            return self.fail(400)
        self.fail(404)

    def attachment(self,s):
        success=False
        try:
            filename="idmLite - "+s.state["title"]+s.file.suffix
            self.send_response(200)
            self.send_header("Content-Type","application/octet-stream")
            self.send_header("Content-Disposition","attachment; filename*=UTF-8''"+quote(filename,safe=""))
            self.send_header("Content-Length",str(s.state["bytes"]))
            self.send_header("Cache-Control","no-store")
            self.send_header("X-Content-Type-Options","nosniff")
            self.end_headers()
            with s.file.open("rb") as src:
                shutil.copyfileobj(src,self.wfile,1024*256)
            success=True
        finally:
            s.cleanup()
            with s.lock:
                s.state.update(state="sent" if success else "error",
                               message="Chrome’a aktarıldı." if success else "Chrome’a aktarım kesildi.")
                s.deadline=monotonic()+(12 if s.once else IDLE)
            print("Chrome transfer",success,flush=True)


if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--once",action="store_true",help="Exit after the first transfer.")
    args=parser.parse_args()
    if not shutil.which("ffmpeg") or not shutil.which("ffprobe"):
        sys.exit("FFmpeg ve FFprobe gerekiyor.")
    try:
        app=Service(once=args.once)
    except OSError:
        sys.exit("Yerel port kullanılamıyor. Başka bir yardımcı açıksa onu kontrol edin.")
    print("idmLite 0.14.1",app.origin,"ready",flush=True)
    try:
        with app:
            app.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        app.cleanup()
