"""Verify ownership of the optional HSK robotics branch before packaging."""
from pathlib import Path
import unittest
import xml.etree.ElementTree as ET


MODS = Path(__file__).resolve().parents[1] / "Mods"
CORE = MODS / "Core_SK"
ANDROID = MODS / "Androids"
COMMON = "Droids_D1"
PARENTS = {
    "Droids_D2": COMMON,
    "Droids_D3": "Droids_D2",
    "Droids_E1": "Droids_D3",
    "Droids_E2": "Droids_E1",
    **{f"Droids_E{i}": "Droids_E2" for i in range(3, 8)},
}


def projects(folder):
    return [node for path in folder.glob("*.xml")
            for node in ET.parse(path).findall("ResearchProjectDef")
            if node.findtext("defName", "").startswith("Droids_")]


def translations(mod, language):
    folder = mod / "Languages" / language / "DefInjected/ResearchProjectDef"
    return [node.tag for path in folder.glob("*.xml")
            for node in ET.parse(path).getroot() if node.tag.startswith("Droids_")]


class AndroidResearchTests(unittest.TestCase):
    def test_only_shared_project_in_core(self):
        common = projects(CORE / "Defs/ResearchProjectDefs")
        self.assertEqual([p.findtext("defName") for p in common], [COMMON])
        branch = projects(ANDROID / "Defs/ResearchDefs")
        self.assertCountEqual([p.findtext("defName") for p in branch], PARENTS.keys())
        for project in branch:
            name = project.findtext("defName")
            self.assertEqual([n.text for n in project.findall("prerequisites/li")],
                             [PARENTS[name]], name)

    def test_translations_follow_owners(self):
        fields = ("label", "description")
        for language in ("Korean", "PortugueseBrazilian", "Russian", "Spanish", "Ukrainian"):
            with self.subTest(language=language):
                self.assertCountEqual(translations(CORE, language),
                                      [f"{COMMON}.{field}" for field in fields])
                self.assertCountEqual(translations(ANDROID, language),
                                      [f"{name}.{field}" for name in PARENTS for field in fields])

    def test_repairs_without_androids(self):
        # The integration patch changes parts to Droids_E1 only with Androids.
        items = ET.parse(MODS / "Skynet_SK/Defs/ThingDefs/Items_Repairs.xml")
        for name in ("AndroidRepairKit", "AndroidRepairParts"):
            self.assertEqual(items.findtext(
                f"ThingDef[defName='{name}']/recipeMaker/researchPrerequisite"), COMMON)

    def test_removed_upgrade_translations(self):
        removal = ET.parse(MODS / "Core_SK_ModsModule/Patches/ResearchTree/ResearchRemove/Androids.xml")
        xpaths = " ".join(removal.getroot().itertext())
        for path in ANDROID.glob("Languages/*/DefInjected/ResearchProjectDef/*.xml"):
            for entry in ET.parse(path).getroot():
                project = entry.tag.split(".", 1)[0]
                self.assertNotIn(f'defName="{project}"', xpaths, str(path))
