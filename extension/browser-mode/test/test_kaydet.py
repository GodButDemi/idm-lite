"""Exercise the portable registrar against a simulated HKCU. No Windows settings are touched."""
from contextlib import chdir, nullcontext
import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "yerel"))
import kaydet


class Registry:
    HKEY_CURRENT_USER = "HKCU"
    KEY_READ, KEY_SET_VALUE, KEY_WOW64_32KEY, KEY_WOW64_64KEY, REG_SZ = 1, 2, 4, 8, 1

    def __init__(self):
        self.views = {}

    def OpenKey(self, hive, name, reserved, rights):
        assert (hive, name) == ("HKCU", kaydet.KEY)
        view = rights & ~self.KEY_READ
        if view not in self.views:
            raise FileNotFoundError()
        return nullcontext(view)

    def QueryInfoKey(self, handle):
        return 0, 1, 0

    def QueryValueEx(self, handle, name):
        return self.views[handle.enter_result], self.REG_SZ

    def CreateKeyEx(self, hive, name, reserved, rights):
        assert (hive, name) == ("HKCU", kaydet.KEY)
        return nullcontext(rights & ~self.KEY_SET_VALUE)

    def SetValueEx(self, view, name, reserved, kind, value):
        assert (name, kind) == ("", self.REG_SZ)
        self.views[view] = value

    def DeleteKeyEx(self, hive, name, view, reserved):
        assert (hive, name) == ("HKCU", kaydet.KEY)
        del self.views[view]


class RegistrationTests(unittest.TestCase):
    def setUp(self):
        # The sandbox's system temp directory can include a literal "!".
        self.enterContext(chdir(self.enterContext(tempfile.TemporaryDirectory())))
        self.root = Path("video tools") / "yerel"
        self.root.mkdir(parents=True)
        self.chrome = self.root.parent / "chrome"
        self.chrome.mkdir()
        self.extension = self.chrome / "manifest.json"
        self.extension.write_text(json.dumps({"manifest_version": 3, "name": "idmLite · Tarayıcı modu",
                                              "permissions": ["nativeMessaging"]}), encoding="utf-8")
        (self.root / "baslat.cmd").touch()
        self.manifest = self.root / (kaydet.NAME + ".json")
        self.reg = Registry()

    def test_unpacked_id_normalizes_drive_only(self):
        path = r"c:\Video Tools\chrome"
        self.assertEqual(kaydet.unpacked_id(path), "aeocdhpjdcdeojaomibbeeoddjjdkpgn")
        self.assertNotEqual(kaydet.unpacked_id(path), kaydet.unpacked_id(path.lower()))

    def test_dry_run_and_revocable_user_registration(self):
        kaydet.configure(self.reg, self.root, dry_run=True)
        self.assertFalse(self.manifest.exists())
        self.assertFalse(self.reg.views)
        for _ in range(2):
            kaydet.configure(self.reg, self.root)
        self.assertEqual(self.reg.views, {self.reg.KEY_WOW64_32KEY: str(self.manifest)})
        data = json.loads(self.manifest.read_text(encoding="utf-8"))
        self.assertEqual(data["path"], str(self.root / "baslat.cmd"))
        self.assertEqual(data["allowed_origins"], ["chrome-extension://" + kaydet.unpacked_id(self.chrome) + "/"])
        self.reg.views[self.reg.KEY_WOW64_64KEY] = str(self.manifest)
        kaydet.configure(self.reg, self.root, remove=True, dry_run=True)
        self.assertTrue(self.manifest.exists())
        self.assertEqual(len(self.reg.views), 2)
        kaydet.configure(self.reg, self.root, remove=True)
        self.assertFalse(self.manifest.exists())
        self.assertFalse(self.reg.views)
        self.assertTrue(self.extension.is_file())

    def test_other_registration_in_either_view_is_never_replaced_or_removed(self):
        for view in (self.reg.KEY_WOW64_32KEY, self.reg.KEY_WOW64_64KEY):
            self.reg.views = {view: "other.json"}
            for remove in (True, False):
                with self.assertRaises(ValueError):
                    kaydet.configure(self.reg, self.root, remove=remove)
                self.assertEqual(self.reg.views, {view: "other.json"})
                self.assertFalse(self.manifest.exists())

    def test_id_override_is_single_origin_only(self):
        for invalid in ("", "*", "a" * 31, "q" * 32, "a" * 32 + "/"):
            with self.assertRaises(ValueError):
                kaydet.host_manifest(self.root, invalid)
        self.assertEqual(kaydet.host_manifest(self.root, "p" * 32)["allowed_origins"],
                         ["chrome-extension://" + "p" * 32 + "/"])

    def test_shell_paths_foreign_manifests_and_incomplete_bundles_rejected(self):
        for path in ("a&b", "%PATH%", "delayed!", "a^b"):
            with self.assertRaises(ValueError):
                kaydet.host_manifest(self.root / path)
        self.manifest.write_text('{"name":"another.app"}', encoding="utf-8")
        with self.assertRaises(ValueError):
            kaydet.configure(self.reg, self.root, remove=True)
        self.assertTrue(self.manifest.is_file())
        self.extension.write_text('{"name":"other"}', encoding="utf-8")
        with self.assertRaises(ValueError):
            kaydet.host_manifest(self.root)


if __name__ == "__main__":
    unittest.main()
