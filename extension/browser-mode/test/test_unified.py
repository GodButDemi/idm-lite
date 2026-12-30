"""Exercise both bridges in a temporary profile without invoking Windows or Chrome."""
from contextlib import chdir, nullcontext
import hashlib
import json
from pathlib import Path
import shutil
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "yerel"))
import kaydet
import kur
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
        # Some sandbox TEMP names contain "!", which is deliberately rejected
        # by the native .cmd launcher. Use a known, safe fixture path instead.
        self.enterContext(chdir(self.enterContext(tempfile.TemporaryDirectory(dir=Path(__file__).resolve().parent))))
        self.local = Path("Local") / kur.PRODUCT
        self.local.mkdir(parents=True)
        self.native = self.local / "native"
        self.host = self.native / masaustu.HOST
        self.config = self.native / "app.json"
        self.bundle = Path("Örnek ZIP").absolute()
        (self.bundle / "native-host").mkdir(parents=True)
        pins = {}
        for name in masaustu.REQUIRED:
            data = ("fixture " + name).encode()
            (self.bundle / name).write_bytes(data)
            pins[name] = hashlib.sha256(data).hexdigest()
        self.src = self.bundle / "Video"
        self.src.mkdir()
        self.pins = pins
        self.write_manifest()

    def write_manifest(self):
        (self.src / "desktop.json").write_text(
            json.dumps({"version": masaustu.DESKTOP_VERSION, "sha256": self.pins}), encoding="utf-8")

    def test_fresh_bridge_pins_desktop_and_never_installs_the_legacy_host(self):
        app = masaustu.prepare(self.bundle, self.local)
        self.assertEqual(app, self.bundle / "idmLite.exe")
        self.assertEqual(set(self.native.iterdir()), {self.config})
        self.assertEqual(json.loads(self.config.read_text(encoding="utf-8")), {"appPath": str(app)})
        record = json.loads((self.local / "bridge.json").read_text())
        self.assertEqual(record, {"appPath":str(app), "helper":"dosya", "sha256": self.pins["idmLite.exe"]})

    def test_existing_verified_application_is_reused_without_rewriting_config(self):
        app = masaustu.prepare(self.bundle, self.local)
        data = json.dumps({"appPath": str(app)}, indent=2).encode("utf-8-sig")
        self.config.write_bytes(data)
        self.assertEqual(masaustu.prepare(self.bundle, self.local), app)
        self.assertEqual(self.config.read_bytes(), data)

    def test_owned_bridge_repairs_move_missing_config_and_upgrade(self):
        masaustu.prepare(self.bundle, self.local)
        other = self.bundle.rename(self.bundle.with_name("Taşınan klasör"))
        for attempt in range(2):
            if attempt:
                self.config.unlink()
            masaustu.prepare(other, self.local)
            self.assertEqual(json.loads(self.config.read_text())["appPath"], str(other / "idmLite.exe"))
        self.src = other / "Video"
        (other / "idmLite.exe").write_bytes(b"new")
        self.pins["idmLite.exe"] = hashlib.sha256(b"new").hexdigest()
        self.write_manifest()
        masaustu.prepare(other, self.local)
        self.assertEqual(json.loads((self.local / "bridge.json").read_text())["sha256"], self.pins["idmLite.exe"])

    def test_foreign_config_is_preserved_during_repair_and_removal(self):
        masaustu.prepare(self.bundle, self.local)
        self.config.write_text('{"appPath":"unrelated"}', encoding="utf-8")
        for operation in (lambda: masaustu.prepare(self.bundle, self.local), lambda: masaustu.remove(self.local)):
            with self.assertRaises(ValueError):
                operation()
        self.assertEqual(self.config.read_text(), '{"appPath":"unrelated"}')

    def legacy_install(self):
        masaustu.prepare(self.bundle, self.local)
        self.host.write_bytes(b"old host")
        (self.local / "bridge.json").write_text(json.dumps({
            "appPath":str(self.bundle / "idmLite.exe"), "sha256":hashlib.sha256(b"old host").hexdigest()}))

    def test_owned_legacy_install_upgrades_but_modified_host_is_preserved(self):
        self.legacy_install()
        self.host.write_bytes(b"foreign")
        with self.assertRaises(ValueError):
            masaustu.prepare(self.bundle, self.local)
        self.assertEqual(self.host.read_bytes(), b"foreign")
        self.host.write_bytes(b"old host")
        masaustu.prepare(self.bundle, self.local)
        self.assertFalse(self.host.exists())
        self.assertTrue(self.config.is_file())

    def test_host_update_failure_restores_original_config(self):
        self.legacy_install()
        other = self.bundle.rename(self.bundle.with_name("Moved"))
        original = self.config.read_bytes()
        with patch.object(masaustu, "stop_host", side_effect=PermissionError):
            with self.assertRaises(PermissionError):
                masaustu.prepare(other, self.local)
        self.assertEqual(self.config.read_bytes(), original)

    def setup_source(self):
        files = {
            "chrome/manifest.json": json.dumps({"manifest_version": 3, "version": masaustu.VERSION,
                                                 "name": "idmLite", "permissions": ["nativeMessaging"]}).encode(),
            "runtime/python.exe": b"test runtime",
            "yerel/baslat.cmd": b"test launcher",
            "yerel/dosya.cmd": b"file launcher",
            "yerel/dosya.py": b"file helper",
            "yerel/masaustu.py": b"integrity",
            "yerel/social.py": b"allowed sites",
            "yerel/video_job.py": b"test helper"
        }
        for key, data in files.items():
            target = (self.bundle / "extension" if key.startswith("chrome/") else self.src) / key
            target.parent.mkdir(exist_ok=True, parents=True)
            target.write_bytes(data)
        (self.src / "files.json").write_text(json.dumps(
            {k: hashlib.sha256(v).hexdigest() for k, v in files.items()}), encoding="utf-8")
        self.local.rmdir()
        self.enterContext(patch.object(kur, "SRC", self.src))

    def test_setup_rejects_modified_or_unlisted_reels_module_before_registration(self):
        self.setup_source()
        reg = DualRegistry()
        (self.src / "yerel/social.py").write_bytes(b"modified")
        with self.assertRaisesRegex(ValueError, r"social\.py"):
            kur.install(reg, self.local)
        manifest = self.src / "files.json"
        files = json.loads(manifest.read_text(encoding="utf-8"))
        del files["yerel/social.py"]
        manifest.write_text(json.dumps(files), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "Paket eksik"):
            kur.install(reg, self.local)
        self.assertFalse(reg.views)
        self.assertFalse(self.local.exists())

    def test_offline_setup_registers_file_bridge_without_video_and_repairs_both(self):
        self.setup_source()
        reg = DualRegistry()
        with patch.object(kur, "fetch_tools", side_effect=OSError("offline")):
            chrome = kur.install(reg, self.local)
        self.assertEqual(chrome, self.local / "chrome")
        self.assertEqual({k[1] for k in reg.views}, {kaydet.FILES_KEY})
        state = json.loads((self.local / "setup.json").read_text())
        self.assertTrue(state["filesReady"])
        self.assertFalse(state["videoReady"])
        self.assertFalse(self.host.exists())
        # Simulate an update where the files manifest still points to the legacy application.
        old = self.local.parent / "idmLite" / "native" / masaustu.HOST
        old.parent.mkdir(parents=True)
        old.write_bytes(b"legacy")
        manifest = self.local / "yerel" / (kaydet.FILES + ".json")
        data = json.loads(manifest.read_text(encoding="utf-8"))
        data["path"] = str(old)
        manifest.write_text(json.dumps(data), encoding="utf-8")
        with patch.object(kur, "TOOLS", {}), patch.object(kur, "check_tools"):
            kur.install(reg, self.local)
            self.assertEqual({k[1] for k in reg.views}, {kaydet.FILES_KEY, kaydet.KEY})
            self.assertEqual(json.loads(manifest.read_text(encoding="utf-8"))["path"], str(self.local / "yerel" / "dosya.cmd"))
            data["path"] = str(self.host)
            manifest.write_text(json.dumps(data), encoding="utf-8")
            kur.install(reg, self.local)
            self.assertEqual(json.loads(manifest.read_text(encoding="utf-8"))["path"], str(self.local / "yerel" / "dosya.cmd"))
            receipt = json.loads((self.local / "setup.json").read_text())
            self.assertTrue(receipt["videoReady"])
            self.assertEqual(receipt["version"], masaustu.DESKTOP_VERSION)
            self.assertEqual(receipt["extensionVersion"], masaustu.VERSION)
            with patch.object(kur, "fetch_tools", side_effect=kur.http.client.IncompleteRead(b"")):
                kur.install(reg, self.local)
            self.assertEqual({k[1] for k in reg.views}, {kaydet.FILES_KEY})
            self.assertFalse(json.loads((self.local / "setup.json").read_text())["videoReady"])
            mine = self.local / "chrome" / "my notes.txt"
            mine.write_bytes(b"safe")
            kur.remove(reg, self.local)
        self.assertEqual(mine.read_bytes(), b"safe")
        self.assertEqual(old.read_bytes(), b"legacy")
        self.assertFalse(self.native.exists())
        self.assertFalse(reg.views)

    def test_external_chrome_copy_must_match_and_is_never_deleted(self):
        self.setup_source()
        reg = DualRegistry()
        external = Path("developer")
        shutil.copytree(self.bundle / "extension" / "chrome", external)
        manifest = external / "manifest.json"
        raw = manifest.read_bytes()
        manifest.write_bytes(b"other")
        with self.assertRaises(ValueError):
            kur.install(reg, self.local, external)
        self.assertFalse(reg.views)
        manifest.write_bytes(raw)
        with patch.object(kur, "fetch_tools", side_effect=OSError("offline")):
            kur.install(reg, self.local, external)
        self.assertEqual(json.loads((self.local / "setup.json").read_text())["chromePath"], str(external))
        kur.remove(reg, self.local)
        self.assertFalse(self.local.exists())
        self.assertEqual(manifest.read_bytes(), raw)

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
        root = self.local / "yerel"
        root.mkdir(parents=True)
        launcher = root / "baslat.cmd"
        launcher.touch()
        files_launcher = root / "dosya.cmd"
        files_launcher.touch()
        (root / "dosya.py").touch()
        chrome = root.parent / "chrome"
        chrome.mkdir()
        (chrome / "manifest.json").write_text(json.dumps({
            "manifest_version": 3, "name": "idmLite", "permissions": ["nativeMessaging"]
        }), encoding="utf-8")
        for override in (None, "p" * 32):
            origin = f"chrome-extension://{override or kaydet.unpacked_id(chrome)}/"
            for desktop, name, path in ((False, "com.idmlite.video.portable", launcher),
                                        (True, "com.idmlite.files.portable", files_launcher)):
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
        self.assertFalse(self.host.exists())
        self.assertTrue(self.config.is_file())
