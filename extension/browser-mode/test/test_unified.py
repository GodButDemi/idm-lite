"""Exercise both bridges in a temporary profile without invoking Windows or Chrome."""
from contextlib import chdir, nullcontext
import hashlib
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "yerel"))
import kaydet
import masaustu
from test_kaydet import Registry


class DualRegistry(Registry):
    """Index the existing in-memory registry by native host name as well as view."""

    def OpenKey(self, hive, name, reserved, rights):
        key = (hive, name, rights & ~self.KEY_READ)
        if key not in self.views:
            raise FileNotFoundError()
        return nullcontext(key)

    def CreateKeyEx(self, hive, name, reserved, rights):
        return nullcontext((hive, name, rights & ~self.KEY_SET_VALUE))

    def DeleteKeyEx(self, hive, name, view, reserved):
        del self.views[hive, name, view]


class UnifiedTests(unittest.TestCase):
    def setUp(self):
        self.enterContext(chdir(self.enterContext(tempfile.TemporaryDirectory())))
        self.local = Path("Local")
        self.local.mkdir()
        self.native = self.local / "idmLite" / "native"
        self.host = self.native / masaustu.HOST
        self.config = self.native / "app.json"
        self.bundle = Path("Örnek ZIP").absolute()
        (self.bundle / "native-host").mkdir(parents=True)
        pins = {}
        for name in masaustu.REQUIRED:
            data = ("fixture " + name).encode()
            (self.bundle / name).write_bytes(data)
            pins[name] = hashlib.sha256(data).hexdigest()
        self.enterContext(patch.dict(masaustu.REQUIRED, pins))
        self.enterContext(patch.object(masaustu, "HOST_HASH", pins["native-host/" + masaustu.HOST]))

    def test_fresh_bridge_uses_packaged_executable_and_verified_host_only(self):
        app = masaustu.prepare(self.bundle, self.local)
        self.assertEqual(app, self.bundle / "idmLite.exe")
        self.assertEqual(set(self.native.iterdir()), {self.host, self.config})
        self.assertEqual(json.loads(self.config.read_text(encoding="utf-8")), {"appPath": str(app)})
        self.assertEqual(self.host.read_bytes(), (self.bundle / "native-host" / masaustu.HOST).read_bytes())

    def test_existing_verified_application_is_reused_without_rewriting_config(self):
        app = masaustu.prepare(self.bundle, self.local)
        data = json.dumps({"appPath": str(app), "extra": True}).encode("utf-8-sig")
        self.config.write_bytes(data)
        self.assertEqual(masaustu.prepare(Path("another bundle").absolute(), self.local), app)
        self.assertEqual(self.config.read_bytes(), data)

    def test_conflicting_bridge_is_never_overwritten(self):
        self.native.mkdir(parents=True)
        self.host.write_bytes(b"unrelated")
        with self.assertRaises(ValueError):
            masaustu.prepare(self.bundle, self.local)
        self.assertFalse(self.config.exists())
        self.config.write_text(json.dumps({"appPath": str(self.bundle / "idmLite.exe")}), encoding="utf-8")
        with self.assertRaises(ValueError):
            masaustu.prepare(self.bundle, self.local)
        self.assertEqual(self.host.read_bytes(), b"unrelated")

    def test_modified_bundle_fails_before_creating_a_bridge(self):
        (self.bundle / "IdmLite.Browser.dll").write_bytes(b"modified")
        with self.assertRaises(ValueError):
            masaustu.prepare(self.bundle, self.local)
        self.assertFalse(self.native.exists())

    def test_both_hosts_authorize_only_the_same_extension_and_unregister_independently(self):
        masaustu.prepare(self.bundle, self.local)
        reg = DualRegistry()
        root = self.local / "idmLiteVideo" / "yerel"
        root.mkdir(parents=True)
        launcher = root / "baslat.cmd"
        launcher.touch()
        chrome = root.parent / "chrome"
        chrome.mkdir()
        (chrome / "manifest.json").write_text(json.dumps({
            "manifest_version": 3, "name": "idmLite", "permissions": ["nativeMessaging"]
        }), encoding="utf-8")
        for override in (None, "p" * 32):
            origin = f"chrome-extension://{override or kaydet.unpacked_id(chrome)}/"
            for desktop, name, path in ((False, "com.idmlite.video.portable", launcher),
                                        (True, "com.idmlite.files.portable", self.host)):
                kaydet.configure(reg, root, override=override, desktop=desktop)
                key = ("HKCU", rf"Software\Google\Chrome\NativeMessagingHosts\{name}", reg.KEY_WOW64_32KEY)
                manifest = root / (name + ".json")
                self.assertEqual(reg.views[key], str(manifest))
                data = json.loads(manifest.read_text(encoding="utf-8"))
                self.assertEqual(data["name"], name)
                self.assertEqual(data["path"], str(path))
                self.assertEqual(data["allowed_origins"], [origin])
        self.assertEqual(len(reg.views), 2)
        kaydet.configure(reg, root, desktop=True, remove=True)
        self.assertEqual(len(reg.views), 1)
        self.assertTrue((root / (kaydet.NAME + ".json")).exists())
        kaydet.configure(reg, root, remove=True)
        self.assertFalse(reg.views)
        self.assertTrue(self.host.is_file())
        self.assertTrue(self.config.is_file())
