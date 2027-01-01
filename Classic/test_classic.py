import io
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
from zipfile import ZipFile

from build import CLASSIC, ROOT, build_archive, profile_files, verify_profile
from localize import RussianProfile


class ClassicTests(unittest.TestCase):
    def test_development_dependencies(self):
        full = [node.text for node in ET.parse(ROOT / "ModsConfig.xml").findall("activeMods/li")]
        self.assertIn("hsk.module.medical", full)
        self.assertLess(full.index("ludeon.rimworld.biotech"), full.index("hsk.module.medical"))
        for ideology in (False, True):
            with self.subTest(ideology=ideology):
                folders = verify_profile(ideology)
                self.assertNotIn(ROOT / "Mods/Core_SK_MedicalModule", folders)
                self.assertIn(ROOT / "Mods/Popup Framework", folders)
                self.assertEqual(folders.count(ROOT / "Mods/Rimefeller"), 1)

    def test_rimefeller_russian_paths(self):
        profile = RussianProfile()
        xml = b"""<LanguageData>
            <OilPipelineHidden.label>pipe</OilPipelineHidden.label>
            <OilPipelineHidden_Frame.label>frame</OilPipelineHidden_Frame.label>
            <OilPipelineHidden_Blueprint.label>blueprint</OilPipelineHidden_Blueprint.label>
            </LanguageData>"""
        for folder in ("Definjected", "DefInjected"):
            path = Path("Mods/Rimefeller/Languages/Russian") / folder / "ThingDef/BuildingsA_Pipes.xml"
            result = ET.fromstring(profile.compile(path, io.BytesIO(xml)))
            self.assertEqual([node.tag for node in result], ["OilPipelineHidden.label"])

    def test_ideology_profile(self):
        base = set(verify_profile())
        expanded = set(verify_profile(ideology=True))
        skynet = ROOT / "Mods" / "Skynet_SK"
        self.assertIn(skynet, base)
        self.assertEqual(expanded, (base - {skynet}) | {ROOT / "Mods" / "Cybranian - Ideology Virtues"})
        profile = profile_files(ideology=True)
        config = profile[Path("Config/ModsConfig.xml")]
        active = [li.text for li in ET.parse(config).findall("activeMods/li")]
        self.assertEqual([name for name in active if name.startswith("ludeon.")],
                         ["ludeon.rimworld", "ludeon.rimworld.ideology"])
        self.assertEqual(set(profile), set(profile_files()))
        with tempfile.TemporaryDirectory(prefix="HSK Идеология ") as tmp:
            target = Path(tmp)
            build_archive(target / "test.zip", [], profile, ideology=True)
            with ZipFile(target / "test.zip") as archive:
                self.assertFalse(any(name.startswith(("Classic", "Data/")) for name in archive.namelist()))
                for directory in ("IdeologyData", "IdeologyDefaults"):
                    self.assertEqual(archive.read(f"{directory}/Config/ModsConfig.xml"), config.read_bytes())
                for name in archive.namelist():
                    if not name.startswith("IdeologyData/"):
                        archive.extract(name, target)
            if sys.platform != "win32":
                return
            (target / "RimWorld.exe").touch()
            launch = [str(target / "Start-Ideology.cmd"), "--prepare-only"]
            self.assertNotEqual(subprocess.run(launch, capture_output=True).returncode, 0)
            dlc = target / "Data/Ideology"
            (dlc / "About").mkdir(parents=True)
            (dlc / "About/About.xml").touch()
            (dlc / "Assets.zip").touch()
            subprocess.run(launch, check=True)
            for path, source in profile.items():
                self.assertEqual((target / "IdeologyData" / path).read_bytes(), source.read_bytes())
            self.assertFalse((target / "ClassicData").exists())

    def test_ideology_translation(self):
        source = Path("Mods/AlienRaces/Languages/Russian/DefInjected/MemeDef/Memes.xml")
        xml = b"<LanguageData><HAR_Xenophilia.label>example</HAR_Xenophilia.label></LanguageData>"
        self.assertEqual(RussianProfile().compile(source, io.BytesIO(xml)), b"")
        self.assertIsNone(RussianProfile(ideology=True).compile(source, io.BytesIO(xml)))

    def test_dating_thought_is_ideology_only(self):
        module = ROOT / "Mods/Core_SK_ModsModule/Classic"
        translation = module / "Languages/Russian/DefInjected/ThoughtDef/IdeologyDating.xml"
        name = "HSK_AlienDating_Partner"
        patch = ET.parse(module / "Patches/IdeologyDating.xml")
        self.assertEqual(patch.findtext(".//ThoughtDef/defName"), name)
        self.assertEqual(patch.findtext(".//li[@Class='HskClassic.PartnerOpinion']/thought"), name)
        self.assertTrue(ET.parse(translation).findtext(f"{name}.stages.0.label"))
        relative = translation.relative_to(ROOT)
        self.assertEqual(RussianProfile().compile(relative, translation), b"")
        self.assertIsNone(RussianProfile(ideology=True).compile(relative, translation))

    def test_own_race_meat_witness(self):
        module = ROOT / "Mods/Core_SK_ModsModule/Classic"
        translation = module / "Languages/Russian/DefInjected/ThoughtDef/IdeologyMeatWitness.xml"
        patch = ET.parse(module / "Patches/IdeologyMeatWitness.xml")
        localized = ET.parse(translation)
        expected = {"Abhorrent": (-10, -40), "Horrible": (-5, -25), "Disapproved": (-2, -10)}
        changes = patch.findall(".//li[@Class='PatchOperationReplace']")
        self.assertEqual(len(changes), len(expected))
        for level, offsets in expected.items():
            name = f"HSK_AteHumanMeat_Know_{level}"
            change = next(c for c in changes if c.findtext("value/thought") == name)
            xpath = change.findtext("xpath")
            self.assertIn(f'defName="Cannibalism_{level}"', xpath)
            self.assertIn('@Class="PreceptComp_KnowsMemoryThought"', xpath)
            self.assertIn('eventDef="AteHumanMeat"', xpath)
            stage = patch.find(f".//ThoughtDef[defName='{name}']/stages/li")
            self.assertEqual(tuple(int(stage.findtext(k)) for k in ("baseMoodEffect", "baseOpinionOffset")), offsets)
            for key in ("label", "labelSocial", "description"):
                self.assertTrue(localized.findtext(f"{name}.stages.0.{key}"))
        relative = translation.relative_to(ROOT)
        self.assertEqual(RussianProfile().compile(relative, translation), b"")
        self.assertIsNone(RussianProfile(ideology=True).compile(relative, translation))

    def test_profile(self):
        self.assertIn(ROOT / "Mods" / "HSK Last Stand", verify_profile())
        profile = profile_files()
        self.assertEqual(profile[Path("Config/ModsConfig.xml")], CLASSIC / "ModsConfig.xml")
        for path in (ROOT / "Config").glob("Mod_*.xml"):
            self.assertIn(path, profile.values())
        self.assertNotIn(Path("Config/Prefs.xml"), profile)
        settings = ET.parse(profile[Path("Config/Mod_Bubbles_Mod.xml")])
        self.assertEqual(settings.findtext("ModSettings/Version"), "4.2")
        self.assertEqual(settings.findtext("ModSettings/DoNonPlayer"), "False")

    def test_localization(self):
        source = Path("Mods/Core_SK/Languages/Russian/DefInjected/ThingDef/RangedIndustrial.xml")
        xml = b"""<LanguageData>
            <Gun_Autopistol.verbs.Verb_Shoot.label>example</Gun_Autopistol.verbs.Verb_Shoot.label>
            <Unknown.newKey>keep this visible to translation checks</Unknown.newKey>
            </LanguageData>"""
        profile = RussianProfile()
        migrated = ET.fromstring(profile.compile(source, io.BytesIO(xml)))
        self.assertEqual(migrated.findtext("Gun_Autopistol.verbs.Verb_ShootCE.label"), "example")
        self.assertEqual(migrated[1].tag, "Unknown.newKey")
        other = Path(str(source).replace("Russian", "English"))
        self.assertIsNone(profile.compile(other, io.BytesIO(xml)))
        scenario = source.parent.parent / "ScenarioDef" / "Scenarios_LostTribe.xml"
        field = "LostTribe.scenario.parts.ConfigurePawnsXenotypes.customSummary"
        variant = f"<LanguageData><{field}>Biotech</{field}></LanguageData>"
        self.assertEqual(profile.compile(scenario, io.BytesIO(variant.encode())), b"")

    def test_packaged_presets(self):
        with tempfile.TemporaryDirectory(prefix="HSK Тест ") as tmp:
            target = Path(tmp)
            profile = profile_files()
            build_archive(target / "test.zip", [], profile)
            with ZipFile(target / "test.zip") as archive:
                for path, source in profile.items():
                    for directory in ("ClassicData", "ClassicDefaults"):
                        self.assertEqual(archive.read(f"{directory}/{path.as_posix()}"), source.read_bytes())
                for name in archive.namelist():
                    if not name.startswith("ClassicData/"):
                        archive.extract(name, target)
            if sys.platform != "win32":
                return
            (target / "RimWorld.exe").touch()
            launch = [str(target / "Start-Classic.cmd"), "--prepare-only"]
            subprocess.run(launch, check=True)
            for path, source in profile.items():
                self.assertEqual((target / "ClassicData" / path).read_bytes(), source.read_bytes())
            config = target / "ClassicData/Config"
            custom = config / "Mod_CombatExtended_Controller.xml"
            custom.write_bytes(b"<Custom/>")
            missing = config / "Mod_Bubbles_Mod.xml"
            missing.unlink()
            subprocess.run(launch, check=True)
            self.assertEqual(custom.read_bytes(), b"<Custom/>")
            self.assertEqual(missing.read_bytes(), (ROOT / "Config" / missing.name).read_bytes())
