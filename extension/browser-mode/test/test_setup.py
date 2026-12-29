import io
from pathlib import Path
import sys
import tempfile
from unittest.mock import patch
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"yerel"))
import kur


class SetupTests(unittest.TestCase):
    def setUp(self):
        self.root=Path(self.enterContext(tempfile.TemporaryDirectory()))
        self.stage=self.root/"stage"
        self.stage.mkdir()

    def test_package_paths_are_scoped(self):
        for name in ("../evil", "tools/foo","chrome/../other", "yerel/C:evil", "runtime/file:stream",
                     "/runtime/x",r"chrome\..\x"):
            with self.assertRaises(ValueError):
                kur.safe_rel(name)
        self.assertEqual(kur.safe_rel("chrome/manifest.json"),Path("chrome/manifest.json"))

    def test_changed_archive_fails_before_extraction(self):
        with patch.object(kur.urllib.request,"build_opener") as opener:
            opener.return_value.open.return_value=io.BytesIO(b"modified archive")
            with self.assertRaisesRegex(ValueError,"doğrulanamadı"):
                kur.fetch_tools(self.stage,self.root)
        self.assertFalse(list((self.stage/"tools").iterdir()))

    def test_reuse_only_verified_tools(self):
        import hashlib
        (self.root/"tools").mkdir()
        (self.root/"tools"/"sample").write_bytes(b"verified")
        pins={"bin/sample":hashlib.sha256(b"verified").hexdigest()}
        with patch.object(kur,"TOOLS",pins), patch.object(kur.urllib.request,"build_opener") as opener:
            kur.fetch_tools(self.stage,self.root)
            opener.assert_not_called()
        self.assertEqual((self.stage/"tools"/"sample").read_bytes(),b"verified")

    def test_foreign_folder_is_not_overwritten(self):
        with self.assertRaisesRegex(ValueError,"korundu"):
            kur.install(None,self.stage)

    def test_no_other_redirects(self):
        for url in ["http://github.com/file","https://github.com.example.org/file",
                    "https://github.com@other.invalid/file","file:///test"]:
            with self.assertRaises(ValueError):
                kur.DownloadRedirect().redirect_request(None,None,302,"",{},url)
