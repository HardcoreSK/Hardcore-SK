"""Compare the two lab exports and the game's resolved style list, including modded defs."""
from pathlib import Path
import sys
import xml.etree.ElementTree as ET


def read(folder, stem):
    return [s.split("\t") for s in (folder / (stem+".txt")).read_text(encoding="utf-8-sig").splitlines()]


def key(node):
    return node.tag, (node.text or "").strip(), sorted(node.attrib.items()), [key(c) for c in node]


def compare_xml(stock, changed):
    a=ET.parse(stock / "Unified.xml").getroot()
    b=ET.parse(changed / "Unified.xml").getroot()
    def collect(root):
        return {(d.tag,d.findtext("defName")):d for d in root if d.findtext("defName")}
    prev, now = collect(a),collect(b)
    # Only the explicitly selected visual fields can differ in these defs.
    touched=[]
    for k,node in now.items():
        if k not in prev:
            continue
        if k[0] not in {"ThingStyleDef","StyleCategoryDef","TerrainDef","TerrainTemplateDef","ThingDef"}:
            continue
        orig=prev[k]
        # UXE may omit the parent attribute after XML inheritance has been resolved.
        for item in (orig,node): item.attrib.pop("ParentName",None)
        if key(orig)==key(node):
            continue
        visual=False
        for path in ("graphicData/texPath","uiIconPath","texturePath"):
            n=node.find(path)
            if n is not None and (n.text or "").startswith("HSK/Interiors/"):
                visual=True
                n.text=orig.findtext(path)
        if k[1] in SHADERS and k[0]=="ThingStyleDef":
            gd=node.find("graphicData")
            assert gd.findtext("shaderType")=="CutoutComplex" and orig.find("graphicData/shaderType") is None
            gd.remove(gd.find("shaderType"))
        if visual:
            assert key(node)==key(orig), k
            touched.append(k)
        elif k[0] in {"ThingStyleDef","StyleCategoryDef"} or k[1] in TARGETS:
            raise ValueError(f"unrelated edit to {k}")
    print("XML graphics only:",len(touched))
    assert len(touched)==92+10+18+2, len(touched)


SHADERS={"Totemic_DiningChair","Totemic_Stool","Morbid_Stool","Techist_Autodoor","Techist_PlantPot"}


def check(a,b):
    styles=read(a,"inventory")
    other=read(b,"inventory")
    assert len(styles)==len(other)==109
    objects=[s for s in styles if not s[1].startswith("Apparel_")]
    assert len(objects)==92
    for old,new in zip(styles,other):
        if old not in objects:
            assert old==new
            continue
        assert old[:7]==new[:7] and old[8]==new[8] and old[10]==new[10], (old,new)
        assert new[7]=="HSK/Interiors/"+old[5],new
        assert new[9]==("CutoutComplex" if old[5] in SHADERS else old[9]),new
        assert new[11]==(new[7]+"_MenuIcon" if old[11] else ""),new
    floors=read(a,"terrain")
    after=read(b,"terrain")
    assert len(floors)==len(after)==144
    for old,new in zip(sorted(floors),sorted(after)):
        assert old[:2]==new[:2] and old[3:]==new[3:]
        assert new[2]=="HSK/Interiors/Floor/"+old[2].rsplit("/",1)[1]
    frames,rendered=read(a,"graphics"),read(b,"graphics")
    assert len(frames)==len(rendered)==708,(len(frames),len(rendered))
    for old,new in zip(frames,rendered):
        assert old[:4]==new[:4] and old[6:]==new[6:],(old,new)
        assert new[5]==("CutoutComplex" if old[0] in SHADERS else old[5]),new
        if int(old[1])>1:
            assert old[4]==new[4],(old,new)
    print(b.name, "92 interiors, 17 apparel unchanged, 144 floors and 708 graphic cases OK")
    proof=(b/"proof.txt").read_text(encoding="utf-8-sig")
    assert "colonists=6" in proof and "FAIL" not in proof and "DONE" in proof


if __name__=="__main__":
    stock=Path(sys.argv[1])
    TARGETS={r[1] for r in read(stock,"inventory")}
    for arg in sys.argv[2:]:
        data=Path(arg)
        check(stock,data)
        if (data/"Unified.xml").is_file():
            compare_xml(stock,data)
