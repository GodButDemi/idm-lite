"""One Chrome Native Messaging request. No permanent server or startup task."""
import hmac
import json
import os
from pathlib import Path
import re
import secrets
import shutil
import struct
import sys
import tempfile
from http.server import BaseHTTPRequestHandler, HTTPServer
from time import monotonic

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT))
import indir

NAME = "com.idmlite.video.portable"


def allowed(origin, manifest):
    return (bool(re.fullmatch(r"chrome-extension://[a-p]{32}/", origin))
            and manifest.get("name") == NAME
            and manifest.get("allowed_origins") == [origin])


def receive(source):
    header = source.read(4)
    if len(header) != 4:
        raise ValueError()
    size, = struct.unpack("<I", header)
    if not 0 < size <= indir.MAX_BODY:
        raise ValueError()
    data = source.read(size)
    if len(data) != size:
        raise ValueError()
    return indir.native_request(json.loads(data.decode("utf-8")))


def send(**fields):
    data = json.dumps(fields, ensure_ascii=False, allow_nan=False).encode("utf-8")
    sys.stdout.buffer.write(struct.pack("<I", len(data)) + data)
    sys.stdout.buffer.flush()


class FileHandler(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def setup(self):
        super().setup()
        self.connection.settimeout(10)

    def do_GET(self):
        srv = self.server
        if (self.headers.get_all("Host") != [srv.address]
                or not hmac.compare_digest(self.path.encode(), srv.route.encode())
                or srv.used or self.headers.get("Origin") not in (None, srv.origin)):
            self.send_error(404)
            return
        srv.used = True
        self.send_response(200)
        self.send_header("Content-Type", "application/octet-stream")
        self.send_header("Content-Length", str(srv.path.stat().st_size))
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Disposition", "attachment")
        self.send_header("X-Content-Type-Options", "nosniff")
        self.end_headers()
        with srv.path.open("rb") as source:
            shutil.copyfileobj(source, self.wfile, 256 * 1024)
        srv.sent = True


class Delivery(HTTPServer):
    # A private, one-use capability. Only the worker sees this URL.
    allow_reuse_address = False

    def __init__(self, path, origin):
        super().__init__(("127.0.0.1", 0), FileHandler)
        self.address = f"127.0.0.1:{self.server_port}"
        self.origin = origin.rstrip("/")
        self.route = "/" + secrets.token_hex(32)
        self.path = path
        self.timeout = 1
        self.used = self.sent = False

    def deliver(self, seconds=120):
        end = monotonic() + seconds
        while not self.used and monotonic() < end:
            self.handle_request()
        if not self.sent:
            raise indir.Problem("Chrome dosyayı alamadı. Tekrar deneyin.")


def main():
    if os.name == "nt":
        import msvcrt
        for stream in [sys.stdin, sys.stdout]:
            msvcrt.setmode(stream.fileno(), os.O_BINARY)
    try:
        manifest = json.loads((ROOT / (NAME + ".json")).read_text(encoding="utf-8-sig"))
        if len(sys.argv) != 2 or not allowed(sys.argv[1], manifest):
            return 1
        key, height = receive(sys.stdin.buffer)
        if not all(shutil.which(cmd) for cmd in ("ffprobe", "ffmpeg")):
            raise indir.Problem("FFmpeg veya FFprobe bulunamadı. Kurulumu ve Chrome’u yeniden başlatmayı deneyin.")
        label = key.label if isinstance(key, indir.Post) else "YouTube"
        send(state="running", message=f"{label} · En yüksek kalitede ses ve görüntü indiriliyor.")
        started = monotonic()
        with tempfile.TemporaryDirectory(prefix="idmLite-video-") as folder:
            path, facts = indir.download(key, height, Path(folder), lambda text: send(state="running", message=text),
                                         lambda event: send(state="running", type="progress", **event))
            with Delivery(path, sys.argv[1]) as server:
                send(state="ready", port=server.server_port, token=server.route[1:], ext=path.suffix[1:],
                     seconds=round(monotonic() - started, 2), **facts)
                server.deliver()
        send(state="sent")
        return 0
    except (BrokenPipeError, ConnectionResetError):
        return 1
    except Exception as exc:
        send(state="error", message=str(exc) if isinstance(exc, indir.Problem)
             else "Yardımcı aktarımı tamamlayamadı. Kurulumu ve disk alanını kontrol edin.")
        return 1


if __name__ == "__main__":
    sys.exit(main())
