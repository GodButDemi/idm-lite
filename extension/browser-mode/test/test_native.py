import io
import json
from pathlib import Path
import struct
import sys
import tempfile
from threading import Thread
import unittest
from http.client import HTTPConnection

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "yerel"))
import native

origin = "chrome-extension://" + "b"*32 + "/"


class NativeTests(unittest.TestCase):
    def test_only_registered_origin(self):
        manifest = {"name": native.NAME, "allowed_origins": [origin]}
        self.assertTrue(native.allowed(origin, manifest))
        for value in ("", "https://example.org/", origin[:-1], origin.replace("b", "c")):
            self.assertFalse(native.allowed(value, manifest))
        self.assertFalse(native.allowed(origin, dict(manifest, allowed_origins=[origin, "*"])))

    def test_framing(self):
        data = json.dumps({"id":"HY_utC-hrjI", "height":720}).encode()
        self.assertEqual(native.receive(io.BytesIO(struct.pack("<I",len(data))+data)), ("HY_utC-hrjI",720))
        for size in (0,2,len(data)+1,513):
            with self.assertRaises(ValueError):
                native.receive(io.BytesIO(struct.pack("<I", size)+data))

    def test_no_options_or_urls(self):
        for extra in ({"id":"../test"}, {"height":True}, {"file":"bad"}, {"url":"https://example.org/"}):
            data=json.dumps(dict({"id":"HY_utC-hrjI","height":720},**extra)).encode()
            with self.assertRaises(ValueError):
                native.receive(io.BytesIO(struct.pack("<I", len(data))+data))

    def test_chrome_delivery_one_file(self):
        with tempfile.TemporaryDirectory() as tmp:
            path=Path(tmp) / "media.mp4"
            path.write_bytes(b"video-test-123")
            with native.Delivery(path, origin) as server:
                def get(route, **headers):
                    conn = HTTPConnection(server.address, timeout=3)
                    try:
                        conn.request("GET",route,headers=headers)
                        reply=conn.getresponse()
                        return reply.status, reply.read()
                    finally:
                        conn.close()
                thread=Thread(target=server.deliver, args=(5,))
                thread.start()
                self.assertEqual(get("/")[0],404)
                self.assertEqual(get(server.route,Origin="https://example.org")[0],404)
                self.assertEqual(get(server.route,Host="example.org")[0],404)
                self.assertEqual(get(server.route,Origin=origin.rstrip("/")),(200,path.read_bytes()))
                thread.join(3)
                self.assertFalse(thread.is_alive())
                self.assertTrue(server.used and server.sent)
