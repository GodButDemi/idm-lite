"""Reels regression: known DASH 720p and unlabelled progressive 1080p."""
import json
from pathlib import Path
import subprocess
import sys
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'yerel'))
import indir
import social as reels
from social import Post

POST = Post("instagram", "https://www.instagram.com/reel/abc_E-f/")
URL = "https://media.cdninstagram.com/video.mp4?variant=1"


def video(*formats, **changes):
    return {"id": POST.code, "extractor_key": "Instagram", "formats": list(formats), **changes}


def probe(width=1080, with_audio=True):
    streams = [dict(codec_type="video", width=width, height=1920, codec_name="h264")]
    if with_audio:
        streams.append(dict(codec_type="audio", codec_name="aac", channels=2))
    return subprocess.CompletedProcess([], 0, json.dumps(dict(streams=streams)).encode())


class ReelsTests(unittest.TestCase):
    def test_instagram_only_uses_the_new_runner_with_original_restrictions(self):
        cmd = indir.command(POST, None)
        self.assertIn(str(indir.ROOT / "social.py"), cmd)
        self.assertIn("--check-formats", cmd)
        self.assertIn("--no-plugin-dirs", cmd)
        self.assertEqual(cmd[-2:], ["--", POST.url])
        self.assertIn("yt_dlp", indir.command(Post("x", "https://x.com/example/status/123"), None))
        self.assertIn("yt_dlp", indir.command("A1s_B2t-C3u", 1080))

    def test_incomplete_reel_is_measured_before_sorting_and_duplicates_share_probe(self):
        known = dict(url=URL+"0", width=720, height=1280, acodec="none")
        reel = video(known, dict(url=URL), dict(url=URL), dict(url=URL+"a", vcodec="none"))
        with patch.object(reels, "read_prefix", return_value=b"1234ftyp") as read, \
                patch.object(subprocess, "run", return_value=probe()) as ff:
            reels.enrich(POST, reel)
        read.assert_called_once_with(URL)
        args = ff.call_args.args[0]
        self.assertEqual(args[args.index("-protocol_whitelist")+1], "pipe")
        self.assertNotIn(URL, args)
        self.assertEqual(known["height"], 1280)
        for f in reel["formats"][1:3]:
            self.assertEqual((f["width"], f["height"], f["acodec"]), (1080, 1920, "aac"))
        self.assertNotIn("width", reel["formats"][-1])

    def test_missing_audio_is_not_advertised_as_muxed(self):
        with patch.object(reels, "read_prefix", return_value=b"1234ftyp"), \
                patch.object(subprocess, "run", return_value=probe(with_audio=False)):
            self.assertEqual(reels.measure(URL)["acodec"], "none")

    def test_private_live_drm_and_wrong_post_not_probed(self):
        with patch.object(reels, "measure") as measure:
            for change in (dict(availability="private"), dict(id="other"), dict(is_live=True),
                           dict(is_drm=True), dict(extractor_key="Generic")):
                reels.enrich(POST, video(dict(url=URL), **change))
            reels.enrich(POST, video(dict(url=URL, has_drm=True)))
        measure.assert_not_called()

    def test_reject_foreign_hosts_credentials_and_redirects_and_limit_input(self):
        with patch.object(reels, "HTTPSConnection") as connect:
            for bad in ("http://x.fbcdn.net/v", "https://127.0.0.1/v", "https://a.fbcdn.net.other.org/v",
                        "https://user@media.cdninstagram.com/v", "https://x.fbcdn.net:443/v"):
                self.assertIsNone(reels.read_prefix(bad))
            connect.assert_not_called()
            response = connect.return_value.getresponse.return_value.__enter__.return_value
            response.status = 302
            self.assertIsNone(reels.read_prefix(URL))
            response.read.assert_not_called()
            response.status = 206
            response.getheader.return_value = "bytes 0-100/1024"
            reels.read_prefix(URL)
            response.read.assert_called_once_with(reels.PREFIX)
            headers = connect.return_value.request.call_args.kwargs["headers"]
            self.assertEqual(headers["Range"], f"bytes=0-{reels.PREFIX - 1}")
            self.assertNotIn("Cookie", headers)

    def test_errors_and_invalid_dimensions_leave_known_formats_usable(self):
        known = dict(url=URL, width=720, height=1280)
        item = video(known, *(dict(url=URL+str(i)) for i in range(9)))
        with patch.object(reels, "read_prefix", side_effect=[TimeoutError(), b"bad", b"1234ftyp", OSError()]) as read, \
                patch.object(subprocess, "run", return_value=probe(width=20000)):
            reels.enrich(POST, item)
        self.assertEqual(read.call_count, reels.MAX_PROBES)
        self.assertEqual([x.get("width") for x in item["formats"]], [720]+[None]*9)
