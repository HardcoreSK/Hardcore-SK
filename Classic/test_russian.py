"""Check the shared Russian localization without requiring a RimWorld installation."""

import unittest
import xml.etree.ElementTree as ET

from build import ROOT


# Mods reuse these vanilla keys. RimWorld supplies their Russian values in Core.
CORE_KEYS = {
    "AdvancedSettings",
    "DesignatorHarvestDesc",
    "LetterLabelManhunterPackArrived",
    "ManhunterPackArrived",
}


def content_roots(mod):
    config = mod / "LoadFolders.xml"
    if config.is_file():
        folders = ET.parse(config)
        for version in ("v1.7", "default", "v1.6", "v1.5", "v1.4"):
            group = folders.find(version)
            if group is not None:
                # Include optional integrations, even without the corresponding DLC.
                return [mod / item.text.strip("/") for item in group if item.text]
    roots = [mod, mod / "Common"]
    for version in ("1.7", "1.6", "1.5", "1.4", "1.3"):
        if (mod / version).is_dir():
            roots.append(mod / version)
            break
    return roots


def keyed_strings(root, language):
    for folder in (root / "Languages").glob(language + "*"):
        for path in (folder / "Keyed").rglob("*.xml"):
            for node in ET.parse(path).getroot():
                value = (node.text or "").strip()
                if value and value != "TODO":
                    yield node.tag, path.relative_to(ROOT)


class RussianLocalizationTests(unittest.TestCase):
    def test_key_coverage(self):
        english = {}
        russian = set()
        for about in (ROOT / "Mods").glob("*/About/About.xml"):
            for base in content_roots(about.parent.parent):
                english.update(keyed_strings(base, "English"))
                russian.update(key for key, _ in keyed_strings(base, "Russian"))
        self.assertTrue(english)
        missing = english.keys() - russian - CORE_KEYS
        self.assertFalse(missing, "\n".join(f"{english[key]}  {key}" for key in sorted(missing)))

    def test_generated_descriptions(self):
        module = ROOT / "Mods/Core_SK_ModsModule/Classic"
        strings = ET.parse(module / "Languages/Russian/Keyed/GeneratedRussian.xml")
        for group in ("Meal", "RawFood", "Medicine", "Drugs", "Ammo"):
            self.assertTrue(strings.findtext("HSK_RU_Generic" + group))
        self.assertEqual(strings.findtext("HSK_RU_GenericAmmo").count("{0}"), 1)
        self.assertTrue((module / "Assemblies/HskGeneratedRussian.dll").is_file())
