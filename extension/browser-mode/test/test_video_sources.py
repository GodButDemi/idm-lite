"""Offline fixtures for the Chrome host. No browser profile, cookies or site access."""
import io
import json
import struct
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "yerel"))
import indir
import native

YT = "A1s_B2t-C3u"
POSTS = [
    ("x", "https://x.com/Example/status/123", "Twitter", "123"),
    ("instagram", "https://www.instagram.com/reel/abc_E-f/", "Instagram", "abc_E-f"),
    ("tiktok", "https://www.tiktok.com/@example.me/video/999", "TikTok", "999")
]


def message(data):
    raw = json.dumps(data).encode("utf-8")
    return native.receive(io.BytesIO(struct.pack("<I", len(raw)) + raw))


def youtube(**kwargs):
    return dict(dict(id=YT, extractor_key="Youtube", availability="public", live_status="not_live",
                     protocol="https+https"), **kwargs)


def response(info, error=""):
    return subprocess.CompletedProcess([], int(bool(error)), json.dumps(info) if info else "", error)


class SourceTests(unittest.TestCase):
    def setUp(self):
        self.root = Path(self.enterContext(tempfile.TemporaryDirectory()))

    def test_validated_social_input_restricts_extraction_to_one_platform_and_post(self):
        for name, url, ie, code in POSTS:
            post, height = message(dict(platform=name, url=url))
            self.assertIsNone(height)
            flags = indir.command(post, height)
            self.assertEqual(flags[-2:], ["--", url])
            self.assertEqual(flags[flags.index("--use-extractors")+1], "^"+ie+"$")
            self.assertEqual(flags[flags.index("-f")+1], "bv*+ba/b")
            self.assertNotIn("--cookies-from-browser", flags)
            self.assertIn("--no-playlist", flags)
            data = dict(extractor_key=ie, id="media" if name=="x" else code, display_id=code)
            self.assertTrue(indir.accepted(post, data))
            for bad in [dict(id="other", display_id="other"), dict(is_live=True), dict(is_drm=True),
                        dict(availability="private"), dict(extractor_key="Generic")]:
                self.assertFalse(indir.accepted(post, {**data, **bad}))

    def test_reject_arbitrary_urls_auth_data_and_shared_tracking_parameters(self):
        for site, url, _, _ in POSTS:
            for target in [url+"?session=x", url+"#post", url+"/../a", url+"\n", url.replace("https:", "http:"),
                           url.replace("://", "://attacker@"), "https://127.0.0.1/video/999", "file:///path", None]:
                with self.assertRaises(ValueError):
                    message(dict(platform=site,url=target))
            for bad in [dict(platform="youtube"), dict(cookieHeader="secret"), dict(height=720), dict(platform=[])]:
                with self.assertRaises(ValueError):
                    message({**dict(platform=site,url=url),**bad})

    def test_archived_vod_allowed_while_upcoming_processing_and_private_are_rejected(self):
        self.assertTrue(indir.accepted(YT, youtube(live_status="was_live")))
        for bad in ("is_live", "is_upcoming", "post_live", None):
            self.assertFalse(indir.accepted(YT, youtube(live_status=bad)))
        self.assertFalse(indir.accepted(YT, youtube(availability="subscriber_only")))
        self.assertFalse(indir.accepted(YT, youtube(is_drm=True)))
        self.assertIn("was_live", indir.command(YT, 720)[indir.command(YT, 720).index("--match-filter")+1])

    def test_direct_and_mixed_403_refresh_as_hls_at_original_height_in_new_directory(self):
        for first in ("https+https","m3u8_native+https"):
            with self.subTest(protocol=first), tempfile.TemporaryDirectory(dir=self.root) as temp:
                seen = []
                def fake(argv, cwd, timeout):
                    seen.append(argv[argv.index("-f")+1])
                    self.assertEqual(argv[-1], "https://www.youtube.com/watch?v="+YT)
                    self.assertFalse((cwd/"media.mp4").exists())
                    (cwd/"media.mp4").write_bytes(b"fixture")
                    if len(seen) == 1:
                        return response(youtube(protocol=first),"HTTP Error 403: Forbidden")
                    return response(youtube(protocol="m3u8_native+m3u8_native"))
                messages = []
                with patch.object(indir, "run", fake):
                    target, info = indir.transfer(YT,1080,Path(temp),messages.append)
                self.assertEqual(target.name,"transfer-1")
                self.assertEqual(len(seen),2)
                self.assertIn("m3u8",seen[1])
                self.assertTrue(all("height>=1080" in option for option in seen[1].split("/")))
                self.assertEqual(len(messages),1)
                self.assertEqual(info["protocol"],"m3u8_native+m3u8_native")

    def test_full_hls_403_has_at_most_one_direct_retry(self):
        denied = response(youtube(protocol="m3u8_native+m3u8_native"),"HTTP Error 403")
        with patch.object(indir,"run",return_value=denied) as run, self.assertRaisesRegex(indir.Problem,"403"):
            indir.transfer(YT,720,self.root,lambda _: None)
        self.assertEqual(run.call_count,2)
        self.assertIn("[protocol=https]",run.call_args.args[0][run.call_args.args[0].index("-f")+1])

    def test_denied_page_or_wrong_content_never_requests_another_format(self):
        for reply in [response(None,"HTTP Error 403"),response(youtube(availability="private"),"HTTP Error 403"),
                      response(youtube(id="other"),"HTTP Error 403"),response(None,"login required")]:
            with tempfile.TemporaryDirectory(dir=self.root) as temp, patch.object(indir,"run",return_value=reply) as run:
                with self.assertRaises(indir.Problem):
                    indir.transfer(YT,720,Path(temp),lambda _: None)
                self.assertEqual(run.call_count,1)

    def test_reel_without_reported_duration_needs_two_synchronized_tracks_and_decoding(self):
        tracks = [dict(codec_type="video",height=1280,width=720,codec_name="h264",duration="27"),
                  dict(codec_type="audio",channels=2,codec_name="aac",duration="27")]
        media = self.root/"media.mp4"
        media.write_bytes(b"fixture")
        def probe():
            return response(dict(streams=tracks,format=dict(duration="27")))
        info = dict(width=720,height=1280)
        with patch.object(indir,"run",side_effect=[probe(),response(None)]) as run:
            self.assertEqual(indir.check_media(media,info,None)["duration"],27)
            self.assertIn("-xerror",run.call_args.args[0])
        for audio in ["25",None]:
            if audio is None:
                del tracks[1]["duration"]
            else:
                tracks[1]["duration"] = audio
            with patch.object(indir,"run",return_value=probe()), self.assertRaises(indir.Problem):
                indir.check_media(media,info,None)
