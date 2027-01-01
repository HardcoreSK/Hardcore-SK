from pathlib import Path
import shutil
import tempfile
import unittest
from unittest.mock import patch
import xml.etree.ElementTree as ET

from build import CLASSIC, ROOT
import update


class InPlaceUpdateTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        base = Path(temp.name).resolve()
        self.root = base / "checkout"
        self.game = base / "HSK"
        self.path = Path("Mods/Core_SK/Languages/Russian/DefInjected/ThingDef/RangedIndustrial.xml")
        about = Path("Mods/Core_SK/About/About.xml")
        for folder in (self.game, self.root):
            (folder / about).parent.mkdir(parents=True)
            shutil.copyfile(ROOT / about, folder / about)
            (folder / self.path).parent.mkdir(parents=True)
        (self.game / "RimWorld.exe").touch()
        (self.game / "Version.txt").write_text("1.7.5041")
        (self.game / "Data/Ideology").mkdir(parents=True)
        (self.game / "Data/Ideology/Assets.zip").touch()
        self.config = self.game / "IdeologyData/Config/ModsConfig.xml"
        self.config.parent.mkdir(parents=True)
        shutil.copyfile(CLASSIC / "Ideology/ModsConfig.xml", self.config)
        (self.root / self.path).write_text(
            "<LanguageData><Gun_Autopistol.verbs.Verb_Shoot.label>выстрел"
            "</Gun_Autopistol.verbs.Verb_Shoot.label></LanguageData>", encoding="utf-8"
        )
        self.target = self.game / self.path
        self.target.write_bytes(b"<LanguageData/>")
        root = patch.object(update, "ROOT", self.root)
        root.start()
        self.addCleanup(root.stop)

    def test_only_selected_files_are_updated(self):
        old = self.target.read_bytes()
        config = self.config.read_bytes()
        save = self.game / "IdeologyData/Saves/Colony.rws"
        save.parent.mkdir()
        save.write_bytes(b"colony")
        changes = update.plan(self.game, [self.path])
        self.assertEqual(self.target.read_bytes(), old)
        update.apply(self.game, changes)
        self.assertEqual(ET.parse(self.target).findtext("Gun_Autopistol.verbs.Verb_ShootCE.label"), "выстрел")
        self.assertEqual(save.read_bytes(), b"colony")
        self.assertEqual(self.config.read_bytes(), config)
        self.assertEqual([p.read_bytes() for p in self.game.parent.rglob("*.bak")], [old])
        self.assertEqual(update.plan(self.game, [self.path]), {})

    def test_rejects_profile_paths_and_changed_target(self):
        for path in ("IdeologyData/Config/ModsConfig.xml", "Mods/Core_SK/../../Version.txt"):
            with self.assertRaises(ValueError):
                update.plan(self.game, [self.path, Path(path)])
        changes = update.plan(self.game, [self.path])
        self.target.write_bytes(b"<OtherEdit/>")
        with self.assertRaises(OSError):
            update.apply(self.game, changes)
        self.assertEqual(self.target.read_bytes(), b"<OtherEdit/>")

    def test_rejects_profile_without_ideology(self):
        shutil.copyfile(CLASSIC / "ModsConfig.xml", self.config)
        with self.assertRaises(ValueError):
            update.plan(self.game, [self.path])
