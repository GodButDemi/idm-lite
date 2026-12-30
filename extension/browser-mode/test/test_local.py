import http.client
import json
import re
from subprocess import CompletedProcess
import sys
import tempfile
import threading
import time
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"yerel"))
import indir

KEY="A1s_B2t-C3u"


class LocalTests(unittest.TestCase):
    def test_request(self):
        for bad in [KEY+"&foo",KEY+"/","https://example.org/",None,["x"]]:
            with self.assertRaises(ValueError):
                indir.video_request(dict(id=bad,height=720))
        for h in [False,0,"720",0.5,100000]:
            with self.assertRaises(ValueError):
                indir.video_request(dict(id=KEY,height=h))
        with self.assertRaises(ValueError):
            indir.video_request(dict(id=KEY,height=720,url="https://example.org"))
        c=indir.command(KEY,720)
        self.assertEqual(c[-1],"https://www.youtube.com/watch?v="+KEY)
        self.assertNotIn("--cookies-from-browser",c)
        self.assertIn("--ignore-config",c)
        self.assertIn("--no-js-runtimes",c)
        self.assertIn("--no-plugin-dirs",c)
        self.assertIn("--no-remote-components",c)
        self.assertIn("height>=720",c[c.index("-f")+1])
        self.assertNotIn("protocol=https",c[c.index("-f")+1])
        self.assertIn("--abort-on-unavailable-fragments",c)

    def setUp(self):
        self.server=indir.Service(port=0)
        self.thread=threading.Thread(target=self.server.serve_forever, args=(0.02,), daemon=True)
        self.thread.start()

    def tearDown(self):
        self.server.shutdown()
        self.thread.join()
        self.server.server_close()
        self.server.cleanup()

    def call(self,path,body=None,headers=None):
        c=http.client.HTTPConnection(self.server.host,timeout=3)
        try:
            c.request("GET" if body is None else "POST",path,body,headers or {})
            r=c.getresponse()
            return r.status,r.read()
        finally:
            c.close()

    def test_origin_and_session(self):
        s=self.server
        self.assertEqual(self.call("/",headers={"Host":"example.org"})[0],403)
        body=json.dumps(dict(id=KEY,height=720))
        h={"Content-Type":"application/json","Origin":s.origin}
        self.assertEqual(self.call("/start",body,h)[0],403)
        h["X-idmLite-CSRF"]=s.issue()
        self.assertEqual(self.call("/start",body,{**h,"Origin":"https://example.org"})[0],403)
        self.assertEqual(self.call("/start",body,{**h,"Sec-Fetch-Site":"cross-site"})[0],403)
        self.assertEqual(self.call("/start","x"*513,h)[0],413)
        self.assertEqual(self.call("/start","{}",h)[0],400)
        self.assertEqual(self.call("/status",headers=h)[0],403)

    def test_attachment(self):
        def fake(key,height,folder,update):
            p=folder/"media.mp4"
            p.write_bytes(b"fixture")
            return p,dict(title="Video",bytes=7,height=height)
        code,page=self.call("/")
        self.assertEqual(code,200)
        token=re.search(rb'csrf-token" content="([^"]+)',page)[1].decode()
        body=json.dumps(dict(id=KEY,height=720))
        h={"Content-Type":"application/json","Origin":self.server.origin,"X-idmLite-CSRF":token}
        with patch.object(indir,"download",fake):
            self.assertEqual(self.call("/start",body,h)[0],202)
            for _ in range(80):
                status=json.loads(self.call("/status",headers=h)[1])
                if status["state"]=="ready":break
                time.sleep(.02)
            self.assertEqual(status["state"],"ready")
            self.assertEqual(self.call("/start",body,h)[0],409)
            f={"Content-Type":"application/x-www-form-urlencoded","Origin":self.server.origin}
            self.assertEqual(self.call("/file","csrf=wrong",f)[0],403)
            self.assertEqual(self.call("/file","csrf="+token,f),(200,b"fixture"))
            self.assertEqual(self.call("/file","csrf="+token,f)[0],403)

    def test_duration_and_resolution(self):
        streams=[dict(codec_type="video",width=640,height=360,codec_name="h264",duration="60"),
                 dict(codec_type="audio",channels=2,codec_name="aac",duration="60")]
        info=dict(width=640,height=360,duration=60)
        with tempfile.TemporaryDirectory() as folder,patch.object(indir,"run") as run:
            f=Path(folder)/"test.mp4"
            f.write_bytes(b"test")
            def verify(h=360):
                run.return_value.stdout=json.dumps(dict(streams=streams,format=dict(duration="60")))
                run.return_value.returncode=0
                return indir.check_media(f,info,h)
            self.assertEqual(verify()["channels"],2)
            with self.assertRaises(indir.Problem):verify(720)
            streams[1]["duration"]="42"
            with self.assertRaises(indir.Problem):verify()
            streams.pop()
            with self.assertRaises(indir.Problem):verify()


class TikTokAudioTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.source = Path(directory.name) / "media.mp4"
        self.source.write_bytes(b"original")
        self.info = dict(width=2160, height=3840, duration=8, extractor_key="TikTok")
        self.video = dict(codec_type="video", codec_name="hevc", width=2160, height=3840,
                          duration="8.05", start_time="0.20")
        self.audio = [dict(codec_type="audio", codec_name="aac", channels=2, duration="8.01",
                           start_time="0", disposition={"default": 1}) for _ in range(2)]
        self.bad = set()
        self.decoded = []
        self.remuxed = []
        mock = patch.object(indir, "run", side_effect=self.media_tool)
        mock.start()
        self.addCleanup(mock.stop)

    def media_tool(self, args, folder, timeout):
        folder = Path(folder)
        if args[0] == "ffprobe":
            path = folder / args[-1]
            audio = self.audio if path == self.source else [self.audio[int(path.read_bytes())]]
            result = dict(streams=[self.video, *audio], format=dict(duration="8.25"))
            return CompletedProcess(args, 0, json.dumps(result), "")
        self.assertEqual(args[0], "ffmpeg")
        source = folder / args[args.index("-i") + 1]
        if args[-1] == "-":
            self.assertEqual(args[-3:], ["-f", "null", "-"])
            self.assertIn("-xerror", args)
            index = int(source.read_bytes())
            self.decoded.append(index)
            return CompletedProcess(args, int(index in self.bad), "", "")
        self.assertEqual(source.read_bytes(), b"original")
        self.assertEqual(args[args.index("-c") + 1], "copy")
        self.assertIn("-n", args)
        tracks = [args[i + 1] for i, arg in enumerate(args) if arg == "-map"]
        self.assertEqual(tracks[0], "0:v:0")
        self.assertRegex(tracks[1], r"^0:a:[0-9]+$")
        index = int(tracks[1].split(":")[-1])
        self.remuxed.append(index)
        with (folder / args[-1]).open("xb") as output:
            output.write(str(index).encode())
        return CompletedProcess(args, 0, "", "")

    def test_first_valid_audio_keeps_original_4k(self):
        facts = indir.check_media(self.source, self.info, None)
        self.assertEqual((facts["width"], facts["height"], facts["audio"]), (2160, 3840, "aac"))
        self.assertEqual(self.source.read_bytes(), b"0")
        self.assertEqual(self.decoded, [0])
        self.assertEqual(facts["bytes"], self.source.stat().st_size)

    def test_prefer_default_track_then_retry_on_decode_failure(self):
        self.audio[0]["disposition"]["default"] = 0
        self.bad.add(1)
        indir.check_media(self.source, self.info, None)
        self.assertEqual(self.decoded, [1, 0])
        self.assertEqual(self.source.read_bytes(), b"0")

    def test_all_audio_corrupt_keeps_original(self):
        self.bad.update([0, 1])
        with self.assertRaises(indir.Problem):
            indir.check_media(self.source, self.info, None)
        self.assertEqual(self.decoded, [0, 1])
        self.assertEqual(self.source.read_bytes(), b"original")

    def test_misaligned_or_missing_audio_is_not_used(self):
        self.audio.append(dict(self.audio[0], channels=0))
        self.audio[0]["duration"] = "80.1"
        self.audio[1]["start_time"] = "2"
        with self.assertRaises(indir.Problem):
            indir.check_media(self.source, self.info, None)
        self.assertEqual(self.remuxed, [])
        self.assertEqual(self.source.read_bytes(), b"original")

    def test_multiple_tracks_still_rejected_outside_tiktok(self):
        self.info["extractor_key"] = "Instagram"
        with self.assertRaises(indir.Problem):
            indir.check_media(self.source, self.info, None)
        self.assertEqual(self.remuxed, [])


if __name__=="__main__":
    unittest.main()
