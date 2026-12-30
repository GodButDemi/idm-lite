"""Exercise packing and validating the same desktop files on any OS, without a network."""
import json
from pathlib import Path
import sys
import tempfile
import unittest
import zipfile

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
sys.path.insert(0, str(ROOT / "yerel"))
import masaustu
import package


class PackageTests(unittest.TestCase):
    def setUp(self):
        self.root = Path(self.enterContext(tempfile.TemporaryDirectory()))
        self.archive = self.root / "desktop.zip"
        self.files = {key: ("fixture " + key).encode() for key in masaustu.REQUIRED}
        self.files.update({
            "idmLite.deps.json": json.dumps({"libraries": {"idmLite/" + package.DESKTOP_VERSION: {}}}).encode(),
            "extension/chrome/manifest.json": b"old",
            "extension/chrome/legacy.js": b"old",
            "extension/firefox/manifest.json": json.dumps({"version": package.DESKTOP_VERSION}).encode(),
            "config.json": b"{}",
        })
        self.chrome = {"extension/chrome/manifest.json": b"new"}

    def write(self, valid_sums=True):
        with zipfile.ZipFile(self.archive, "w") as z:
            for key, value in self.files.items():
                z.writestr(key, value)
            z.writestr("SHA256SUMS.txt", "".join(
                package.sha(v) + "  " + k + "\n" for k, v in self.files.items()) if valid_sums else "bad")
        return package.sha(self.archive.read_bytes())

    def test_one_chrome_and_pins_for_this_desktop_build(self):
        contents = package.windows(self.archive, self.chrome, self.write().upper())
        self.assertEqual(contents["extension/chrome/manifest.json"], b"new")
        self.assertIn("00-BASLA.cmd", contents)
        self.assertEqual(json.loads(contents["config.json"])["DownloadDirectory"], r"%USERPROFILE%\Downloads\idmLite")
        self.assertNotIn("extension/chrome/legacy.js", contents)
        self.assertNotIn("config.json", json.loads(contents["Video/desktop.json"])["sha256"])
        dest = self.root / "desktop"
        for key, value in contents.items():
            target = dest / key
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(value)
        (dest / "config.json").write_text('{"setting":"user"}')
        self.assertEqual(masaustu.validate(dest), package.sha(contents["idmLite.exe"]))
        (dest / "IdmLite.Core.dll").write_bytes(b"changed")
        with self.assertRaises(ValueError):
            masaustu.validate(dest)

    def test_rejects_wrong_build_archive_hash_and_bad_internal_checksums(self):
        self.write()
        with self.assertRaisesRegex(ValueError, "Unknown desktop"):
            package.windows(self.archive, self.chrome, "0" * 64)
        with self.assertRaisesRegex(ValueError, "checksums"):
            package.windows(self.archive, self.chrome, self.write(False))
        self.files["idmLite.deps.json"] = b'{"libraries":{"idmLite/0.11.0":{}}}'
        with self.assertRaisesRegex(ValueError, "version mismatch"):
            package.windows(self.archive, self.chrome, self.write())

    def test_rejects_duplicate_native_host_and_invalid_paths(self):
        for key in ("native-host/extra.dll", "../not-in-zip", "IDMLITE.EXE", "info.txt:hidden"):
            self.files[key] = b"unexpected"
            with self.assertRaises(ValueError):
                package.windows(self.archive, self.chrome, self.write())
            del self.files[key]
