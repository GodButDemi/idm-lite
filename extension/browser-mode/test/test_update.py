"""Exercise migration against real SQLite and temporary profile folders only."""
from contextlib import closing
import json
from pathlib import Path
import sqlite3
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "yerel"))
import guncelle
import kur


class MigrationTests(unittest.TestCase):
    def setUp(self):
        root = Path(self.enterContext(tempfile.TemporaryDirectory())).absolute()
        self.old, self.new = root / "Önceki kurulum", root / "New"
        self.personal = root / "Downloads" / "idmLite"
        self.history = self.old / "Downloads"
        for folder in [self.old, self.new]:
            folder.mkdir()
            (folder / "idmLite.exe").write_bytes(b"fixture")
        self.settings = {"DownloadDirectory": "Downloads", "LightTheme": True, "Connections": 6}
        self.configure()
        (self.new / "config.json").write_text(json.dumps({"DownloadDirectory": guncelle.DEFAULT}))
        done = self.history / "Video" / "örnek.mp4"
        done.parent.mkdir(parents=True)
        done.write_bytes(b"complete")
        self.part = Path(".idmLite") / ("a" * 32) / "download.part"
        (self.history / self.part).parent.mkdir(parents=True)
        (self.history / self.part).write_bytes(b"part")
        with closing(sqlite3.connect(self.old / "state.db")) as db, db:
            db.executescript("""
                CREATE TABLE downloads(id TEXT PRIMARY KEY,metadata TEXT NOT NULL);
                CREATE TABLE segments(download TEXT REFERENCES downloads(id),idx INTEGER,
                    first_byte INTEGER,last_byte INTEGER,offset INTEGER, PRIMARY KEY(download,idx));
            """)
            for key, status, file in (("a",5,"next.zip"), ("b",6,done.name), ("c",0,"")):
                data={"Root":str(self.history),"Status":status,"TargetPath":str(done.with_name(file)) if file else ""}
                db.execute("INSERT INTO downloads VALUES(?,?)",(key*32,json.dumps(data)))
            db.execute("INSERT INTO segments VALUES(?,0,0,99,4)",("a"*32,))

    def configure(self):
        (self.old / "config.json").write_text(json.dumps(self.settings), encoding="utf-8-sig")

    def migrate(self):
        return guncelle.migrate(self.old,self.new,self.personal)

    @staticmethod
    def records(folder):
        with closing(sqlite3.connect(folder / "state.db")) as db:
            return [json.loads(row[0]) for row in db.execute("SELECT metadata FROM downloads ORDER BY id")]

    def test_copy_local_history_completed_files_and_exact_partial_offsets(self):
        source = self.records(self.old)
        self.assertEqual(self.migrate(),3)
        self.assertEqual(source,self.records(self.new / guncelle.BACKUP))
        self.assertEqual(source,self.records(self.old))
        self.assertEqual(json.loads((self.new/guncelle.BACKUP/"config.json").read_text(encoding="utf-8-sig")),self.settings)
        copied=self.records(self.new)
        self.assertEqual([j["Status"] for j in copied],[5,6,5])
        self.assertEqual(Path(copied[1]["TargetPath"]).read_bytes(),b"complete")
        self.assertEqual(Path(copied[0]["Root"]),self.personal)
        self.assertEqual((self.personal/self.part).read_bytes(),b"part")
        self.assertEqual((self.history/self.part).read_bytes(),b"part")
        with closing(sqlite3.connect(self.new / "state.db")) as db:
            self.assertEqual(db.execute("SELECT offset FROM segments").fetchone(),(4,))
        config = json.loads((self.new/"config.json").read_text(encoding="utf-8"))
        self.assertEqual(config,{**self.settings,"DownloadDirectory":guncelle.DEFAULT})

    def test_existing_personal_folder_and_custom_settings_survive(self):
        self.settings["DownloadDirectory"]=str(self.old.parent / "Başka" / "A")
        self.configure()
        self.personal.mkdir(parents=True)
        (self.personal/"mine").write_text("keep")
        self.migrate()
        self.assertEqual((self.personal/"mine").read_text(),"keep")
        copied=Path(self.records(self.new)[0]["Root"])
        self.assertEqual(copied.parent,self.personal)
        self.assertEqual((copied/self.part).read_bytes(),b"part")
        self.assertEqual(json.loads((self.new/"config.json").read_text(encoding="utf-8")),self.settings)

    def test_absolute_legacy_root_and_wal_rows(self):
        self.settings["DownloadDirectory"]=str(self.history)
        self.configure()
        with closing(sqlite3.connect(self.old / "state.db")) as db:
            db.execute("PRAGMA journal_mode=WAL")
            db.execute("UPDATE segments SET offset=3")
            db.commit()
            self.migrate()
        with closing(sqlite3.connect(self.new / "state.db")) as db:
            self.assertEqual(db.execute("SELECT offset FROM segments").fetchone(),(3,))
        self.assertEqual(json.loads((self.new/"config.json").read_text(encoding="utf-8"))["DownloadDirectory"],guncelle.DEFAULT)

    def test_existing_state_is_never_replaced(self):
        (self.new/"state.db").write_bytes(b"my history")
        with self.assertRaisesRegex(ValueError,"Temiz"):
            self.migrate()
        self.assertEqual((self.new/"state.db").read_bytes(),b"my history")
        self.assertFalse(self.personal.exists())

    def test_no_source_write_or_target_publication_on_copy_error(self):
        with patch.object(guncelle,"copy_downloads",side_effect=OSError("full")):
            with self.assertRaises(OSError):
                self.migrate()
        self.assertFalse((self.new/"state.db").exists())
        self.assertFalse((self.new/guncelle.BACKUP).exists())
        self.assertFalse(self.personal.exists())
        self.assertEqual((self.history/self.part).read_bytes(),b"part")

    def test_reject_unknown_schema_and_nested_targets(self):
        with self.assertRaisesRegex(ValueError,"ayrı|dışında"):
            guncelle.migrate(self.old,self.new,self.history/"bad")
        with closing(sqlite3.connect(self.old / "state.db")) as db:
            db.execute("CREATE TRIGGER extra AFTER UPDATE ON downloads BEGIN SELECT 1; END;")
        with self.assertRaisesRegex(ValueError,"doğrulanamadı"):
            self.migrate()
        self.assertFalse((self.new/"state.db").exists())

    def test_last_rename_failure_rolls_back_database_settings_and_downloads(self):
        rename = Path.rename
        original = (self.new / "config.json").read_bytes()
        def blocked(path, target):
            if target == self.personal:
                raise PermissionError("busy")
            return rename(path, target)
        with patch.object(Path, "rename", blocked), self.assertRaises(PermissionError):
            self.migrate()
        self.assertEqual((self.new / "config.json").read_bytes(), original)
        self.assertFalse((self.new / "state.db").exists())
        self.assertFalse((self.new / guncelle.BACKUP).exists())
        self.assertFalse(self.personal.exists())
        self.assertEqual((self.history / self.part).read_bytes(), b"part")

    def test_absent_previous_database_does_not_create_source_or_destination_database(self):
        self.old = self.old.parent / "empty"
        self.old.mkdir()
        (self.old / "idmLite.exe").write_bytes(b"fixture")
        with self.assertRaisesRegex(ValueError,"bulunamadı"):
            self.migrate()
        self.assertFalse((self.old / "state.db").exists())
        self.assertFalse((self.new / "state.db").exists())

    def test_decline_import_and_choose_manual_use_without_any_registration(self):
        with patch.object(guncelle,"previous",return_value=self.old), patch.object(guncelle,"migrate") as transfer, \
                patch("builtins.input",side_effect=["3","1","H"]):
            self.assertFalse(kur.welcome(self.new,self.new))
            transfer.assert_not_called()
        with patch("builtins.input",return_value="1"), patch.object(kur,"launch") as start:
            self.assertFalse(kur.welcome(self.new,self.new))
            start.assert_called_once_with(self.new)

    def test_unattended_setup_does_not_import_prompt_launch_or_open(self):
        dst=self.old.parent/"mockLocal"
        with patch.dict("os.environ",{"LOCALAPPDATA":str(dst)}), patch.dict(sys.modules,{"winreg":object()}), \
                patch.object(sys,"argv",["kur.py","--no-open"]), patch.object(kur,"install") as install, \
                patch.object(kur,"overview"), patch.object(guncelle,"previous") as data, \
                patch("builtins.input") as prompt, patch.object(kur,"launch") as launch:
            kur.main()
            data.assert_not_called()
            prompt.assert_not_called()
            launch.assert_not_called()
            install.assert_called_once()
