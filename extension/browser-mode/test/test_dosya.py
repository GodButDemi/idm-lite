import hashlib
import io
import json
from pathlib import Path
import struct
import sys
import tempfile
import threading
from time import monotonic
import unittest
from unittest.mock import patch
from uuid import uuid4

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "yerel"))
import dosya

ORIGIN = "chrome-extension://" + "b" * 32 + "/"
BASE = dict(protocolVersion=2, requestId=str(uuid4()))
FILE = dict(BASE, type="addDownload", url="https://example.invalid/a", finalUrl="https://example.invalid/a.zip",
            suggestedFilename="Örnek.zip", contentType="application/zip", cookieHeader="session=fixture",
            userAgent="example", referrer="", totalBytes=2048)
VIDEO = dict(BASE, type="queueVideo", url="https://www.youtube.com/watch?v=ABCDEFGHIJK", height=2160)


def data(m):
    return json.dumps(m, ensure_ascii=False).encode()


def stdio(*messages):
    source, out = io.BytesIO(), io.BytesIO()
    for message in messages:
        body = message if isinstance(message, bytes) else data(message)
        source.write(struct.pack("<I", len(body)) + body)
    source.seek(0)
    dosya.serve(source, out)
    out.seek(0)
    replies = []
    while header := out.read(4):
        size, = struct.unpack("<I", header)
        replies.append(json.loads(out.read(size)))
    return replies


class DesktopHostTests(unittest.TestCase):
    def test_indexed_listing_rejects_other_jobs_and_preserves_video_flag(self):
        job = str(uuid4())
        query = dict(BASE, type="list", id=job)
        self.assertTrue(dosya.valid(query))
        self.assertFalse(dosya.valid(dict(query, id="bad")))
        self.assertFalse(dosya.valid(dict(query, url=FILE["url"])))
        row = dict(id=job, isVideo=True)
        answer = dict(BASE, ok=True, appRunning=True, downloads=[row])
        self.assertEqual(dosya.checked_response(query, answer)["downloads"], [row])
        self.assertEqual(dosya.checked_response(query, dict(answer, downloads=[]))["downloads"], [])
        with self.assertRaises(ValueError):
            dosya.checked_response(query, dict(answer, downloads=[dict(row,id=str(uuid4()))]))

    def test_reject_wrong_origin_and_manifest(self):
        manifest = dict(name=dosya.NAME, type="stdio", allowed_origins=[ORIGIN])
        self.assertTrue(dosya.allowed(ORIGIN, manifest))
        self.assertFalse(dosya.allowed(ORIGIN.replace("b", "a"), manifest))
        self.assertFalse(dosya.allowed(ORIGIN, dict(manifest, allowed_origins=[ORIGIN, "*"])))
        self.assertFalse(dosya.allowed(ORIGIN, dict(manifest, name="com.idmlite.video.portable")))

    def test_reject_untrusted_registration_and_changed_file(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "native").mkdir()
            app = root / "idmLite.exe"
            app.write_bytes(b"desktop test")
            record = dict(appPath=str(app))
            config = root / "native" / "app.json"
            receipt = root / "bridge.json"
            with patch.object(dosya, "ROOT", root / "yerel"):
                with self.assertRaises(FileNotFoundError):
                    dosya.registered_app()
                config.write_bytes(data(record))
                receipt.write_bytes(data(dict(record, helper="dosya", sha256=hashlib.sha256(app.read_bytes()).hexdigest())))
                self.assertEqual(dosya.registered_app(), app)
                app.write_bytes(b"changed")
                with self.assertRaises(ValueError):
                    dosya.registered_app()
                for path in ("idmLite.exe", "//remote/share/idmLite.exe", str(receipt)):
                    config.write_bytes(data(dict(appPath=path)))
                    with self.assertRaises(ValueError):
                        dosya.registered_app()

    def test_bad_messages_do_not_connect_or_break_next_frame(self):
        invalid = [dict(FILE, protocolVersion=1), dict(FILE, type="unknown"), dict(FILE, url="file:///x"),
                   dict(FILE, url="http://me@localhost/x"), dict(FILE, url="https://different.invalid/a"),
                   dict(FILE, url="http://example.invalid/a", finalUrl=""), dict(FILE, cookieHeader="a\r\nb"),
                   dict(FILE, totalBytes=True), dict(FILE, suggestedFilename="z" * 513),
                   dict(VIDEO, height=0), dict(VIDEO, cookieHeader=""), dict(VIDEO, url="https://example.invalid/"),
                   dict(BASE, type="action", id=str(uuid4()), action="exec"),
                   b'{"type":"list","type":"ping"}', b"\xff"]
        with patch.object(dosya, "forward", return_value=dosya.reply(BASE["requestId"], True, True)) as send:
            replies = stdio(*invalid, FILE)
            self.assertEqual(len(replies), len(invalid) + 1)
            self.assertFalse(any(r["ok"] for r in replies[:-1]))
            self.assertEqual(replies[2]["requestId"], BASE["requestId"])
            self.assertTrue(replies[-1]["ok"])
            send.assert_called_once_with(FILE, data(FILE))

    def test_broken_frames_are_fatal(self):
        with patch.object(dosya, "forward") as send:
            for body in (b"", b" " * 8193):
                self.assertEqual(stdio(body, FILE), [dosya.reply(None)])
            for body in (b"\x02", b"\x09\0\0\0{}"):
                out = io.BytesIO()
                dosya.serve(io.BytesIO(body), out)
                self.assertFalse(json.loads(out.getvalue()[4:])["ok"])
            send.assert_not_called()

    def test_passive_requests_do_not_launch(self):
        with patch.object(dosya, "registered_app"), patch.object(dosya, "connect", return_value=None), \
                patch.object(dosya.subprocess, "Popen") as launch:
            ping, listing = stdio(dict(BASE, type="ping"), dict(BASE, type="list", requestId="second"))
            launch.assert_not_called()
            self.assertEqual(ping, dosya.reply(BASE["requestId"], True))
            self.assertEqual(listing, dosya.reply("second", True, downloads=[]))

    def test_launch_once_validate_first_and_acknowledge_displayed_dialog(self):
        app = Path.cwd() / "idmLite.exe"
        key = BASE["requestId"]
        with patch.object(dosya, "registered_app", return_value=app), \
                patch.object(dosya, "connect", side_effect=[None, 123]), patch.object(dosya, "close"), \
                patch.object(dosya.masaustu, "validate") as check, patch.object(dosya.subprocess, "Popen") as start, \
                patch.object(dosya, "server_matches", return_value=True), \
                patch.object(dosya, "exchange", return_value=dosya.reply(key, True, True)) as send:
            self.assertEqual(stdio(FILE), [dosya.reply(key, True, True)])
            check.assert_called_once_with(app.parent)
            self.assertEqual(start.call_args.args, ([str(app)],))
            self.assertEqual(start.call_args.kwargs["stdout"], dosya.subprocess.DEVNULL)
            self.assertEqual(json.loads(send.call_args.args[1]), FILE)

    def test_never_forward_to_wrong_server_and_no_duplicate_after_lost_ack(self):
        with patch.object(dosya, "registered_app"), patch.object(dosya, "connect", return_value=123), \
                patch.object(dosya, "close"), patch.object(dosya, "server_matches", side_effect=[False,False,True]), \
                patch.object(dosya, "exchange", side_effect=TimeoutError) as send:
            refused, unavailable, submitted = stdio(FILE, VIDEO, VIDEO)
            self.assertFalse(refused["ok"])
            self.assertEqual(unavailable["error"], "unsupported")
            self.assertNotIn("error", submitted)
            self.assertFalse(submitted["ok"])
            self.assertEqual(send.call_count, 1)

    def test_reply_id_and_list_allowlist(self):
        msg = dict(BASE, type="list")
        key = BASE["requestId"]
        row = dict(id=str(uuid4()), filename="z.zip", state="completed", progress=100)
        response = dosya.reply(key, True, True, downloads=[row])
        self.assertEqual(dosya.checked_response(msg, response), response)
        for r in (dict(response, requestId="wrong"), dict(response, downloads=[dict(row,url="ignored")]),
                  dict(response, downloads=[row]*51), dict(response, appRunning=False)):
            with self.assertRaises(ValueError):
                dosya.checked_response(msg, r)

    @unittest.skipUnless(sys.platform == "win32", "Windows named pipes")
    def test_windows_pipe_image_and_utf8_line(self):
        import _winapi as win
        name = dosya.PIPE + "-test-" + uuid4().hex
        server = win.CreateNamedPipe(name, win.PIPE_ACCESS_DUPLEX, 0, 1, 4096, 4096, 0, 0)
        key = BASE["requestId"]
        received = []
        expected = dosya.reply(key, True, True)

        def serve():
            try:
                win.ConnectNamedPipe(server)
            except OSError as exc:
                if exc.winerror != win.ERROR_PIPE_CONNECTED:
                    raise
            received.append(win.ReadFile(server, 8193)[0])
            win.WriteFile(server, data(expected) + b"\n")

        thread = threading.Thread(target=serve, daemon=True)
        try:
            thread.start()
            with patch.object(dosya, "PIPE", name):
                handle = dosya.connect(monotonic() + 2)
            try:
                self.assertFalse(dosya.server_matches(handle, Path("other.exe")))
                self.assertTrue(dosya.server_matches(handle, Path(sys.executable)))
                self.assertEqual(dosya.exchange(handle, data(FILE), monotonic() + 2, 8192), expected)
            finally:
                dosya.close(handle)
            thread.join(timeout=2)
            self.assertEqual(received, [data(FILE) + b"\n"])
        finally:
            win.CloseHandle(server)


if __name__ == "__main__":
    unittest.main()
