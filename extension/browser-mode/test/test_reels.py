"""Reels regression: known DASH 720p and unlabelled progressive 1080p."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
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
    def verify_mkv(self, audio_tag, decode_code=0):
        streams = [
            dict(codec_type="video", codec_name="vp9", width=1080, height=1920,
                 start_time="0.115000", tags={"DURATION": "00:01:29.181000000"}),
            dict(codec_type="audio", codec_name="aac", channels=2, start_time="0.000000",
                 tags={"DURATION": audio_tag} if audio_tag else {}),
        ]
        result = json.dumps(dict(streams=streams, format=dict(duration="89.181")))
        with tempfile.TemporaryDirectory() as folder, patch.object(indir, "run") as run:
            path = Path(folder) / "media.mkv"
            path.write_bytes(b"test")
            run.side_effect = [subprocess.CompletedProcess([], 0, result),
                               subprocess.CompletedProcess([], decode_code)]
            facts = indir.check_media(path, video(width=1080, height=1920), None)
            self.assertIn("stream_tags=DURATION", " ".join(run.call_args_list[0].args[0]))
            self.assertIn("-xerror", run.call_args_list[1].args[0])
            return facts

    def test_reel_without_source_duration_uses_both_mkv_tags(self):
        facts = self.verify_mkv("00:01:29.162000000")
        self.assertEqual((facts["duration"], facts["channels"]), (89.181, 2))

    def test_mkv_missing_invalid_or_short_audio_fails(self):
        for tag in (None, "00:00:89.162", "00:01:00.000", "nan"):
            with self.subTest(tag=tag), self.assertRaises(indir.Problem):
                self.verify_mkv(tag)

    def test_mkv_duration_tags_do_not_replace_decode_check(self):
        with self.assertRaises(indir.Problem):
            self.verify_mkv("00:01:29.162000000", decode_code=1)

    def test_instagram_only_uses_the_new_runner_with_original_restrictions(self):
        cmd = indir.command(POST, None)
        self.assertIn(str(indir.ROOT / "social.py"), cmd)
        self.assertIn("--check-formats", cmd)
        self.assertIn("--no-plugin-dirs", cmd)
        self.assertEqual(cmd[-2:], ["--", POST.url])
        self.assertIn("yt_dlp", indir.command(Post("x", "https://x.com/example/status/123"), None))
        self.assertIn("yt_dlp", indir.command("A1s_B2t-C3u", 1080))

    def test_incomplete_reel_is_measured_before_sorting_and_duplicates_share_probe(self):
        known = dict(url=URL+"0", width=720, height=1280, acodec="none", format_id="dash-123v")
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
        count = reels.MAX_PROBES + 2
        item = video(known, *(dict(url=URL+str(i)) for i in range(count)))
        failures = [TimeoutError(), b"bad", b"1234ftyp", OSError()] * reels.MAX_PROBES
        with patch.object(reels, "read_prefix", side_effect=failures) as read, \
                patch.object(subprocess, "run", return_value=probe(width=20000)):
            reels.enrich(POST, item)
        self.assertEqual(read.call_count, reels.MAX_PROBES)
        self.assertEqual([x.get("width") for x in item["formats"]], [720]+[None]*count)

    def test_fifth_distinct_mp4_can_be_the_only_4k_option(self):
        def measure(url):
            if url == URL+"4":
                return dict(width=2160, height=3840, vcodec="hevc", acodec="aac")
            return dict(width=720, height=1280, vcodec="h264", acodec="aac")
        item = video(*(dict(url=URL+str(i)) for i in range(5)))
        with patch.object(reels, "measure", side_effect=measure) as check:
            reels.enrich(POST, item)
        self.assertEqual(check.call_count, 5)
        self.assertEqual(item["formats"][4], dict(url=URL+"4", **measure(URL+"4")))

    def test_read_header_instead_of_relying_on_progressive_label(self):
        for label, actual in [(720, 2160), (2160, 720)]:
            with self.subTest(label=label):
                fmt = dict(url=URL, width=label, height=label*16//9)
                with patch.object(reels, "measure", return_value=dict(width=actual, height=actual*16//9)):
                    reels.enrich(POST, video(fmt))
                self.assertEqual((fmt["width"], fmt["height"]), (actual, actual*16//9))

    def test_failed_mp4_probe_does_not_replace_metadata_or_affect_other_urls(self):
        original = dict(url=URL, width=1080, height=1920, acodec="aac")
        other = dict(url=URL+"2")
        def measure(url):
            if url == URL:
                raise TimeoutError()
            return dict(width=2160, height=3840)
        item = video(original.copy(), other, dict(url=URL+"2", width=720, height=1280))
        with patch.object(reels, "measure", side_effect=measure) as check:
            reels.enrich(POST, item)
        self.assertEqual(check.call_count, 2)
        self.assertEqual(item["formats"][0], original)
        self.assertEqual([f["width"] for f in item["formats"]], [1080,2160,2160])

    def test_dash_representations_do_not_consume_mp4_budget(self):
        formats = [dict(url=URL+str(i), format_id=f"dash-{i}v", width=720, height=1280)
                   for i in range(reels.MAX_PROBES)]
        item = video(*formats, dict(url=URL, width=720, height=1280))
        with patch.object(reels, "measure", return_value=dict(width=2160, height=3840)) as check:
            reels.enrich(POST, item)
        check.assert_called_once_with(URL)
        self.assertEqual(item["formats"][-1]["width"], 2160)
