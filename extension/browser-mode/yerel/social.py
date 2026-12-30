"""Validate public social posts and measure progressive Instagram MP4s before ranking."""
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
from http.client import HTTPException, HTTPSConnection
import json
import re
import subprocess
import sys
from urllib.parse import urlsplit

SITES = {
    "x": ("X", "Twitter", re.compile(r"https://x\.com/[A-Za-z0-9_]{1,15}/status/([0-9]{1,20})")),
    "instagram": ("Instagram", "Instagram", re.compile(r"https://www\.instagram\.com/reel/([A-Za-z0-9_-]{1,32})/")),
    "tiktok": ("TikTok", "TikTok", re.compile(r"https://www\.tiktok\.com/@[A-Za-z0-9_][A-Za-z0-9_.]{0,23}/video/([0-9]{1,20})")),
}


@dataclass(frozen=True)
class Post:
    platform: str
    url: str

    def __post_init__(self):
        if (not isinstance(self.platform, str) or self.platform not in SITES
                or not isinstance(self.url, str) or not SITES[self.platform][2].fullmatch(self.url)):
            raise ValueError("Unsupported post URL")

    @property
    def label(self):
        return SITES[self.platform][0]

    @property
    def extractor(self):
        return SITES[self.platform][1]

    @property
    def code(self):
        return SITES[self.platform][2].fullmatch(self.url)[1]

    def matches(self, info):
        # X reports its own media ID and puts the original post ID in display_id.
        field = "display_id" if self.platform == "x" else "id"
        return (info.get("extractor_key") == self.extractor
                and info.get(field) == self.code
                and info.get("availability") in (None, "public")
                and info.get("live_status") in (None, "not_live", "was_live")
                and not info.get("is_live") and not info.get("is_drm"))


PREFIX = 256 * 1024
# Limit public CDN reads per post, including failed probes. DASH dimensions
# come from individual representations and do not use this budget.
MAX_PROBES = 12


def read_prefix(url):
    """Request just a bounded prefix from a public media CDN. No cookies or redirects."""
    parts = urlsplit(url)
    host = parts.hostname or ""
    if (parts.scheme != "https" or parts.netloc.lower() != host or parts.fragment
            or not re.fullmatch(r"(?:[a-z0-9-]+\.)+(?:cdninstagram\.com|fbcdn\.net)", host)):
        return None
    conn = HTTPSConnection(host, timeout=4)
    try:
        target = parts.path + ("?" + parts.query if parts.query else "")
        conn.request("GET", target, headers={"Range": f"bytes=0-{PREFIX - 1}",
                                            "Accept-Encoding": "identity"})
        with conn.getresponse() as response:
            if response.status == 206:
                if not response.getheader("Content-Range", "").startswith("bytes 0-"):
                    return None
            elif response.status != 200:
                return None
            return response.read(PREFIX)
    finally:
        conn.close()


def measure(url):
    raw = read_prefix(url)
    if not raw or raw[4:8] != b"ftyp":
        return None
    # Probe bytes on stdin only. The post URL and CDN query never enter argv or logs.
    result = subprocess.run(
        ["ffprobe", "-v", "error", "-protocol_whitelist", "pipe", "-f", "mov",
         "-probesize", "32", "-analyzeduration", "1", "-show_entries",
         "stream=codec_type,codec_name,width,height,channels", "-of", "json", "pipe:0"],
        input=raw, capture_output=True, timeout=5,
        creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    if result.returncode:
        return None
    streams = json.loads(result.stdout)["streams"]
    videos = [s for s in streams if s["codec_type"] == "video"]
    audio = [s for s in streams if s["codec_type"] == "audio" and s.get("channels")]
    if len(videos) != 1 or len(audio) > 1:
        return None
    v = videos[0]
    if not all(type(v.get(k)) is int and 0 < v[k] <= 16384 for k in ("width", "height")):
        return None
    return dict(width=v["width"], height=v["height"], vcodec=v["codec_name"],
                acodec=audio[0]["codec_name"] if audio else "none")


def try_measure(url):
    try:
        return measure(url)
    except (HTTPException, OSError, subprocess.TimeoutExpired, KeyError, ValueError, TypeError):
        return None


def enrich(post, info):
    if post.platform != "instagram" or not post.matches(info):
        return
    candidates = {}
    for fmt in info.get("formats") or []:
        url = fmt.get("url")
        if (not isinstance(url, str) or fmt.get("vcodec") == "none" or fmt.get("has_drm")
                or fmt.get("fragments") or fmt.get("protocol") not in (None, "https")
                or fmt.get("ext") not in (None, "mp4")
                or (str(fmt.get("format_id", "")).startswith("dash-")
                    and fmt.get("width") and fmt.get("height"))):
            continue
        candidates.setdefault(url, []).append(fmt)
    if not candidates:
        return
    # Examine unlabelled URLs first. A progressive MP4's label may also be
    # wrong in either direction. Only override it after measuring the stream.
    def labelled(url):
        return all(f.get("width") and f.get("height") for f in candidates[url])

    urls = sorted(candidates, key=labelled)[:MAX_PROBES]
    with ThreadPoolExecutor(max_workers=3) as pool:
        for url, measured in zip(urls, pool.map(try_measure, urls)):
            if measured:
                for fmt in candidates[url]:
                    fmt.update(measured)


class BlockAccounting:
    """One grant per downloaded block. The 'finished' event repeats the last count."""
    def __init__(self, charge):
        self.previous = {}
        self.charge = charge

    def __call__(self, event):
        if event.get("status") not in ("downloading", "finished"):
            return
        size = event.get("downloaded_bytes")
        if type(size) is not int or not 0 < size <= 2**53:
            return
        track = event.get("filename")
        before = self.previous.get(track, 0)
        self.previous[track] = size
        delta = size - before if size >= before else size
        while delta > 0:
            block = min(delta, 1024 * 1024)
            self.charge(block)
            delta -= block


def debit(size):
    print(f"BLOCK:{size}", flush=True)
    if sys.stdin.buffer.readline(8).strip() != b"ok":
        raise RuntimeError("Transfer budget unavailable")


def main():
    from yt_dlp import YoutubeDL, parse_options
    from yt_dlp.globals import plugin_dirs

    managed = sys.argv[1:2] == ["--desktop-budget"]
    if managed:
        del sys.argv[1]
    parsed = parse_options()
    plugin_dirs.value = []
    url, = parsed.urls
    post = Post("instagram", url) if SITES["instagram"][2].fullmatch(url) else None
    if not managed and post is None:
        raise ValueError("Not a Reels link")

    class ReelsDL(YoutubeDL):
        def process_video_result(self, info_dict, download=True):
            if post:
                enrich(post, info_dict)
            return super().process_video_result(info_dict, download)

    with ReelsDL(parsed.ydl_opts) as ydl:
        if managed:
            ydl.add_progress_hook(BlockAccounting(debit))
        return ydl.download([url])


if __name__ == "__main__":
    sys.exit(main())
