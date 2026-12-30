"""Exercise packing and validating the same desktop files on any OS, without a network."""
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch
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

    def test_explicit_compat_pack_preserves_desktop_and_rehashes_only_changed_helper(self):
        # Resolve only the two external runtime inputs to local fixtures. Package real source files.
        runtime, wheel = self.root / "python.zip", self.root / "sample.whl"
        with zipfile.ZipFile(runtime, "w") as archive:
            archive.writestr("python314._pth", "python314.zip")
        with zipfile.ZipFile(wheel, "w") as archive:
            archive.writestr("fixture/licenses/LICENSE", "test")
        with patch.object(package, "dependency", side_effect=[runtime, wheel, runtime, wheel]):
            primary = package.video(self.root)
            compat = package.video(self.root, compat_desktop=True)
        self.assertEqual({k for k in primary if primary[k] != compat[k]},
                         {"Video/files.json", "Video/yerel/masaustu.py"})
        helper = compat["Video/yerel/masaustu.py"]
        self.assertIn(b'DESKTOP_VERSION = "0.13.1"', helper)
        self.assertIn(f'VERSION = "{package.VERSION}"'.encode(), helper)
        self.assertEqual(json.loads(compat["Video/files.json"])["yerel/masaustu.py"], package.sha(helper))
        self.files["idmLite.deps.json"] = b'{"libraries":{"idmLite/0.13.1":{}}}'
        self.files["extension/firefox/manifest.json"] = b'{"version":"0.13.1"}'
        digest = self.write()
        with self.assertRaisesRegex(ValueError, "Unknown compatibility"):
            package.windows(self.archive, compat, digest, compat_desktop=True)
        with self.assertRaisesRegex(ValueError, "version mismatch"):
            package.windows(self.archive, primary, digest)
        with patch.object(package, "COMPAT_SHA256", digest):
            combined = package.windows(self.archive, compat, digest, compat_desktop=True)
        self.assertIn("UYUMLULUK PAKETİ", combined["Beni Oku.txt"].decode("utf-8-sig").splitlines()[0])
        self.assertEqual(json.loads(combined["Video/desktop.json"])["version"], "0.13.1")
        for name in masaustu.REQUIRED:
            self.assertEqual(self.files[name], combined[name])
