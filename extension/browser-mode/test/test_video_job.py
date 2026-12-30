import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "yerel"))
import indir
import video_job


class VideoJobTests(unittest.TestCase):
    def test_counts_audio_and_video_and_ignores_unknown_total(self):
        p = indir.Progress()
        p.metadata('{"format_id":"22+33","filesize_approx":1200}')
        self.assertEqual(p.read('{"id":"22","done":600,"speed":200,"size":1000}'),
                         {"bytes":600,"total":1200,"speed":200,"eta":3})
        p.read('{"id":"22","done":1000,"status":"finished"}')
        self.assertEqual(p.read('{"id":"33","done":100,"size":200,"speed":50}'),
                         {"bytes":1100, "speed":50,"total":1200,"eta":2})
        self.assertEqual(indir.Progress().read('{"id":2,"done":40,"size":"NA"}'), {"bytes":40,"speed":0})

    def test_accept_canonical_public_url_only_in_own_working_directory(self):
        here = Path.cwd()
        req = dict(directory=str(here), height=2160, limitKBps=512, url="https://www.youtube.com/watch?v=abcdefg1234")
        self.assertEqual(video_job.parse(req, here), ("abcdefg1234",2160,512))
        for extra in [dict(url="file:///etc"),dict(url=req["url"]+"&t=5"),dict(directory=str(here.parent)),
                      dict(cookie="example"),dict(limitKBps=-4),dict(limitKBps=True)]:
            with self.assertRaises(ValueError):
                video_job.parse(req | extra, here)

    def test_second_error_is_not_misreported_as_403(self):
        from subprocess import CompletedProcess
        attempts = [CompletedProcess([],1,"","HTTP Error 403 requested format is not available"),
                    CompletedProcess([],1,"","No space left on device")]
        with tempfile.TemporaryDirectory() as root, patch.object(indir,"run", side_effect=attempts):
            with self.assertRaisesRegex(indir.Problem,"Disk alanı"):
                indir.transfer("abcdefg1234",1080,Path(root),lambda text:None)

    def test_stream_protocol_separates_warnings_from_results(self):
        code = ('import sys\nprint("warning")\nprint(\'META:{"format_id":"1","filesize":100}\')\n'
                'missing=sys.argv[sys.argv.index("--output-na-placeholder")+1]\n'
                'print(\'IDM:{"id":"1","done":25,"size":100,"speed":5,"estimate":\'+missing+"}")')
        events = []
        with tempfile.TemporaryDirectory() as root:
            run = indir.stream_transfer([sys.executable, "-c",code, "--print","{}", "--","url"],root,events.append,0)
        self.assertEqual(run.returncode, 0)
        self.assertEqual(json.loads(run.stdout)["format_id"],"1")
        self.assertEqual(events,[dict(bytes=25,total=100,speed=5,eta=15)])
        self.assertIn("warning",run.stderr)
