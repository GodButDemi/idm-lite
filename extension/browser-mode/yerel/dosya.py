"""Portable Chrome host for desktop requests. No network listener or media dependencies."""
import json
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
from time import monotonic, sleep
from urllib.parse import urlsplit
from uuid import UUID

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT))
import masaustu
from social import SITES

NAME = "com.idmlite.files.portable"
PIPE = r"\\.\pipe\idmLite"
LIMIT = 8192
COMMON = {"type", "protocolVersion", "requestId"}
TEXT = {"suggestedFilename": 512, "cookieHeader": 8000, "userAgent": 1024, "contentType": 256}
ROW = {"id", "filename", "state", "progress", "speed", "totalBytes", "downloadedBytes",
       "elapsedSeconds", "etaSeconds", "error", "sha256", "width", "height", "audio",
       "video", "duration", "channels", "isVideo"}


def unique(pairs):
    result = dict(pairs)
    if len(result) != len(pairs):
        raise ValueError()
    return result


def invalid(_):
    raise ValueError()


def parse(data):
    obj = json.loads(data.decode("utf-8"), object_pairs_hook=unique, parse_constant=invalid)
    if not isinstance(obj, dict):
        raise ValueError()
    return obj


def config(path):
    masaustu.check_path(path.parent)
    masaustu.check_path(path)
    with path.open("rb") as source:
        data = source.read(65537)
    if len(data) > 65536:
        raise ValueError()
    return parse(data.removeprefix(b"\xef\xbb\xbf"))


def allowed(origin, manifest):
    return (re.fullmatch(r"chrome-extension://[a-p]{32}/", origin)
            and manifest.get("name") == NAME and manifest.get("type") == "stdio"
            and manifest.get("allowed_origins") == [origin])


def registered_app():
    path = config(ROOT.parent / "native" / "app.json").get("appPath")
    if (not isinstance(path, str) or path.startswith(("\\", "//")) or ".." in Path(path).parts
            or not Path(path).is_absolute() or Path(path).name.lower() != "idmlite.exe"
            or not Path(path).is_file()):
        raise ValueError()
    app = Path(path)
    masaustu.check_path(app.parent)
    receipt = masaustu.owned(ROOT.parent)
    if not receipt or receipt.get("helper") != "dosya" or receipt["appPath"] != path:
        raise ValueError()
    masaustu.verify(app, receipt["sha256"])
    return app


def text(value, limit):
    return (isinstance(value, str) and not re.search(r"[\x00-\x1f\x7f-\x9f]", value)
            and len(value.encode("utf-16-le")) <= 2 * limit)


def guid(value):
    return (isinstance(value, str) and re.fullmatch(r"[a-fA-F0-9]{8}(?:-[a-fA-F0-9]{4}){3}-[a-fA-F0-9]{12}", value)
            and UUID(value).int != 0)


def address(value):
    if not text(value, LIMIT) or "\\" in value or value.strip() != value:
        raise ValueError()
    u = urlsplit(value)
    if (u.scheme not in ("http", "https") or not u.hostname or u.username is not None
            or re.search(r"\s", u.hostname)):
        raise ValueError()
    return u.scheme, u.hostname, u.port


def valid(m):
    if (type(m.get("protocolVersion")) is not int or m["protocolVersion"] != 2
            or not m.get("requestId") or not text(m["requestId"], 128)):
        return False
    kind, keys = m.get("type"), m.keys() - COMMON
    if kind == "list":
        return not keys or (keys == {"id"} and guid(m["id"]))
    if kind == "ping":
        return not keys
    if kind == "action":
        return (keys == {"id", "action"} and guid(m["id"])
                and m["action"] in ("pause", "resume", "cancel", "remove"))
    if not all(text(m.get(k, ""), n) for k, n in TEXT.items()):
        return False
    url = m.get("url")
    if kind == "queueVideo":
        if not keys <= {"url", "suggestedFilename", "height"} or not text(url, 128):
            return False
        if re.fullmatch(r"https://www\.youtube\.com/watch\?v=[A-Za-z0-9_-]{11}", url):
            height = m.get("height", 1)
            return type(height) is int and 1 <= height <= 16384
        return "height" not in keys and any(pattern.fullmatch(url) for _, _, pattern in SITES.values())
    if kind != "addDownload" or keys - TEXT.keys() - {"url", "finalUrl", "referrer", "totalBytes", "cookieTruncated"}:
        return False
    initial = address(url)
    target = address(m["finalUrl"]) if m.get("finalUrl", "") != "" else initial
    if m.get("referrer", "") != "":
        address(m["referrer"])
    if m.get("cookieHeader") and (initial != target or initial[0] != "https"):
        return False
    if "cookieTruncated" in keys and ("cookieHeader" not in keys or type(m["cookieTruncated"]) is not bool):
        return False
    total = m.get("totalBytes", -1)
    return type(total) is int and -1 <= total < 2**63


def server_matches(handle, app):
    # Resolve the connected server through Windows before sending *any* browser data.
    import ctypes as c
    import _winapi as win
    kernel = c.WinDLL("kernel32")
    pid = c.c_ulong()
    if not kernel.GetNamedPipeServerProcessId(c.c_void_p(handle), c.byref(pid)) or not pid.value:
        return False
    process = win.OpenProcess(0x1000 | win.SYNCHRONIZE, False, pid.value)  # query limited information
    try:
        name = c.create_unicode_buffer(32768)
        size = c.c_ulong(len(name))
        return (kernel.QueryFullProcessImageNameW(c.c_void_p(process), 0, name, c.byref(size))
                and Path(name.value) == app and win.WaitForSingleObject(process, 0) == win.WAIT_TIMEOUT)
    finally:
        win.CloseHandle(process)


def connect(end):
    import _winapi as win
    while monotonic() < end:
        try:
            # SECURITY_SQOS_PRESENT | SECURITY_IDENTIFICATION: no impersonation by server.
            return win.CreateFile(PIPE, win.GENERIC_READ | win.GENERIC_WRITE, 0, 0, win.OPEN_EXISTING,
                                  win.FILE_FLAG_OVERLAPPED | 0x110000, 0)
        except OSError as exc:
            if exc.winerror not in (2, win.ERROR_PIPE_BUSY):
                raise
            sleep(0.04)
    return None


def complete(io, end):
    import _winapi as win
    operation, status = io
    if status == win.ERROR_IO_PENDING:
        remaining = max(0, int(1000 * (end - monotonic())))
        if win.WaitForSingleObject(operation.event, remaining) != win.WAIT_OBJECT_0:
            operation.cancel()
            operation.GetOverlappedResult(True)
            raise TimeoutError()
    size, error = operation.GetOverlappedResult(True)
    if error or not size:
        raise OSError()
    return size


def exchange(handle, payload, end, limit):
    import _winapi as win
    # Preserve the original UTF-8 byte budget, with no line breaks inside the frame.
    frame = payload.replace(b"\n", b"").replace(b"\r", b"") + b"\n"
    if monotonic() >= end or complete(win.WriteFile(handle, frame, True), end) != len(frame):
        raise OSError()
    data = bytearray()
    while len(data) <= limit and monotonic() < end:
        io = win.ReadFile(handle, min(limit + 1 - len(data), 16384), True)
        complete(io, end)
        data.extend(io[0].getbuffer())
        if b"\n" in data:
            if not data.endswith(b"\n") or data.count(b"\n") != 1:
                raise ValueError()
            return parse(data[:-1])
    raise ValueError()


def reply(key, ok=False, running=False, **extra):
    return dict(requestId=key, protocolVersion=2, ok=ok, appRunning=running, **extra)


def checked_response(m, response):
    key, kind = m["requestId"], m["type"]
    if (response.get("protocolVersion") != 2 or response.get("requestId") != key
            or response.get("appRunning") is not True):
        raise ValueError()
    if response.get("ok") is not True:
        if (kind == "queueVideo" and response.get("ok") is False and response.get("id") is None
                and response.get("error") == "unsupported"):
            return reply(key, running=True, error="unsupported")
        return reply(key, running=True)
    if "error" in response or ("id" in response) != (kind == "queueVideo") or (
            "downloads" in response) != (kind == "list"):
        raise ValueError()
    if kind == "queueVideo":
        if not guid(response["id"]):
            raise ValueError()
        return reply(key, True, True, id=response["id"])
    if kind == "list":
        rows = response["downloads"]
        if (not isinstance(rows, list) or len(rows) > 50 or
                any(not isinstance(r, dict) or r.keys() - ROW or not guid(r.get("id")) for r in rows)):
            raise ValueError()
        if "id" in m and (len(rows) > 1 or (rows and rows[0]["id"].lower() != m["id"].lower())):
            raise ValueError()
        return reply(key, True, True, downloads=rows)
    return reply(key, True, True)


def close(handle):
    import _winapi as win
    win.CloseHandle(handle)


def forward(m, payload):
    key, kind = m["requestId"], m["type"]
    submitted = False
    end = monotonic() + 5
    try:
        app = registered_app()
        handle = connect(min(end, monotonic() + 0.2))
        if handle is None:
            if kind == "ping":
                return reply(key, True)
            if kind == "list":
                return reply(key, True, downloads=[])
            if kind == "action":
                return reply(key)
            masaustu.validate(app.parent)
            if monotonic() >= end:
                raise TimeoutError()
            # No request fields in command-line arguments, environment or temporary files.
            subprocess.Popen([str(app)], cwd=app.parent, stdin=subprocess.DEVNULL,
                             stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, close_fds=True)
            handle = connect(end)
            if handle is None:
                raise TimeoutError()
        try:
            if not server_matches(handle, app):
                raise ValueError()
            submitted = True
            response = exchange(handle, payload, end, 256 * 1024 if kind == "list" else LIMIT)
            return checked_response(m, response)
        finally:
            close(handle)
    except (OSError, ValueError, RecursionError):
        # After a write, Chrome must never start another video job on a lost acknowledgement.
        return reply(key, **({"error": "unsupported"} if kind == "queueVideo" and not submitted else {}))


def serve(source, target):
    while True:
        header = source.read(4)
        if not header:
            return
        length = int.from_bytes(header, "little")
        payload = source.read(length) if len(header) == 4 and 0 < length <= LIMIT else b""
        damaged = not payload or len(payload) != length
        key = None
        try:
            m = parse(payload)
            if text(m.get("requestId"), 128):
                key = m["requestId"]
            result = forward(m, payload) if not damaged and valid(m) else reply(key)
        except (ValueError, RecursionError):
            result = reply(key)
        data = json.dumps(result, ensure_ascii=True, allow_nan=False, separators=(",", ":")).encode()
        target.write(struct.pack("<I", len(data)) + data)
        target.flush()
        if damaged:
            return


def main():
    import msvcrt
    for stream in (sys.stdin, sys.stdout):
        msvcrt.setmode(stream.fileno(), os.O_BINARY)
    try:
        if len(sys.argv) != 2 or not allowed(sys.argv[1], config(ROOT / (NAME + ".json"))):
            return 1
        serve(sys.stdin.buffer, sys.stdout.buffer)
        return 0
    except (OSError, ValueError, RecursionError):
        return 1


if __name__ == "__main__":
    sys.exit(main())
