import http.client
import json
import re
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


if __name__=="__main__":
    unittest.main()
