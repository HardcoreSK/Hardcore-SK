from pathlib import Path
from collections import Counter
import xml.etree.ElementTree as ET
import sys, re

src = Path(__file__).resolve().parents[1]
def validate(unified):
    values = {}
    needed = {"CelebrationPartyDanceDrum", "RitualSpotOrCampfireParty", "CampfireSkylanterns", "LightBall", "CelebrationPartyDanceTech"}
    for _, node in ET.iterparse(unified):
        if node.tag in ("RitualObligationTargetFilterDef","RitualBehaviorDef","RitualOutcomeEffectDef") and node.findtext("defName") in needed:
            values[node.tag, node.findtext("defName")] = node
        if node.tag in ("ThingDef","TerrainDef","RecipeDef"):
            node.clear()
    def targets(name):
        return values["RitualObligationTargetFilterDef", name]
    def factor(name):
        comps = values["RitualOutcomeEffectDef", name].findall("comps/li[@Class='RitualOutcomeComp_RitualTargetDefs']")
        assert len(comps) == 1, name
        return comps[0]

    drum = "CelebrationPartyDanceDrum"
    venue = targets("RitualSpotOrCampfireParty")
    assert Counter(n.text for n in venue.findall("thingDefs/li")) == Counter(["LightBall","RitualSpot","Campfire"])
    assert venue.findtext("maxDrumDistance") == "12"
    assert Counter(n.text for n in factor(drum).findall("defs/li")) == Counter(["Campfire","LightBall"])
    assert float(factor(drum).findtext("qualityOffset")) == 0.2
    assert factor(drum).findtext("autoPoweredNeedsToBeOn").lower() == "true"
    failures = values["RitualBehaviorDef",drum].findall("stages/li/failTriggers/li")
    assert [n.findtext("onlyIfTargetIsOfDef") for n in failures] == ["Campfire"]*3+["LightBall"]*3
    assert [n.get("Class") for n in failures[3:]] == ["StageFailTrigger_TargetThingMissing", "StageFailTrigger_TargetUnpowered", "StageFailTrigger_NoThingPresent"]
    assert failures[4].findtext("allowanceTicks") == "1000" and failures[5].findtext("thingDef") == "Drum"
    assert [n.text for n in factor("CelebrationPartyDanceTech").findall("defs/li")] == ["LightBall"]
    sky = targets("CampfireSkylanterns")
    assert [sky.findtext(f) for f in ("minUnroofedCells","unroofedCellSearchRadius","woodPerParticipant")] == ["25","12","4"]
    def language(lang):
        xml = ET.parse(src / "Ideology/Languages" / lang / "Keyed/RitualVenues.xml")
        return {n.tag: sorted(re.findall(r"\{\d+\}",n.text)) for n in xml.getroot()}
    assert language("Russian") == language("English")
    print("Ritual venues, stage triggers, quality and language keys OK")

if __name__ == "__main__":
    validate(sys.argv[1])
