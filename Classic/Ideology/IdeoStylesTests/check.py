from pathlib import Path
import re
import struct
import sys
import xml.etree.ElementTree as ET

# No Pillow or game process needed. The catalog is the observed baseline from 1.7.5041.
here=Path(__file__).resolve().parent
mod=here.parent/"HSK_IdeoStyles"
source=Path(sys.argv[1]) if len(sys.argv)>1 else here.parents[2]/"Mods"
textures=mod/"Textures"/"HSK"/"Interiors"
styles=[r.split("\t") for r in (here/"Stock.tsv").read_text(encoding="utf-8-sig").splitlines()]
expected={r[5] for r in styles if not r[1].startswith("Apparel_")}
assert len(styles)==109 and len(expected)==92
ops=ET.parse(mod/"Patches"/"Styles.xml").getroot()
prefix="HSK/Interiors/"
seen=set()
terrains=set()
shaders=set()
menus=set()
for op in ops:
    node=op.find("match") if op.find("match") is not None else op
    path=node.findtext("xpath")
    value=node.find("value")[0]
    assert node.get("Class") in {"PatchOperationAdd","PatchOperationReplace"}
    if value.tag=="texturePath":
        assert re.fullmatch(r'Defs/Terrain(?:Template)?Def\[dominantStyleCategory\]/texturePath\[text\(\)="Terrain/Surfaces/\w+"\]',path)
        assert value.text==prefix+"Floor/"+path.split("/")[-1].split('"')[0]
        terrains.add(value.text)
    else:
        match=re.fullmatch(r'Defs/(ThingStyleDef|ThingDef)\[defName="(\w+)"\](/.*)',path)
        assert match,path
        kind,name,field=match.groups()
        if value.tag=="texPath":
            assert field=="/graphicData/texPath" and value.text==prefix+name
            assert name not in seen
            if kind=="ThingDef":
                assert re.fullmatch(r'(?:TotemicSlab|MorbidSlab|RusticRug|SpikecoreFloorStar|AnimalistSlab)_(?:Medium|Broad)',name)
            else: assert name in expected
            seen.add(name)
        elif value.tag=="shaderType":
            assert field=="/graphicData" and value.text=="CutoutComplex"
            shaders.add(name)
        else:
            assert field=="/uiIconPath" and value.tag=="uiIconPath" and value.text==prefix+name+"_MenuIcon"
            menus.add(name)
assert len(seen)==102 and expected<=seen and len(terrains)==8
assert shaders=={"Totemic_DiningChair","Totemic_Stool","Morbid_Stool","Techist_PlantPot","Techist_Autodoor"}
assert menus=={r[5] for r in styles if r[5] in expected and len(r)>11 and r[11]}

def size(f):
    b=f.read_bytes()[:24]
    assert b[:8]==b"\x89PNG\r\n\x1a\n" and b[12:16]==b"IHDR",f
    return struct.unpack(">II",b[16:24])

files=list(textures.rglob("*.png"))
assert len(files)==378,len(files)
for f in files:
    assert min(size(f))>=64,f
    if f.stem.endswith(("_m","northm","eastm","westm","southm")):
        stem=f.stem[:-1].removesuffix("_")
        assert size(f)==size(f.with_name(stem+".png")),f
for name in seen:
    assert any(textures.glob(name+"*")),name
for name in shaders:
    for face in (["_north","_east","_south"] if name.endswith(("Chair","Stool")) else [""]):
        assert (textures/(name+face+("m" if face else "_m")+".png")).is_file()
for path in terrains:
    assert size(mod/"Textures"/(path+".png"))==(1024,1024)
for name in menus:
    assert (textures/(name+"_MenuIcon.png")).is_file()
for name in expected:
    if "_Sculpture" in name:
        assert len(list((textures/name).glob("*.png")))==3,name
    if "Painting" not in name:
        continue
    style,kind=name.split("_")
    folder=source/"Roos Painting Expansion"/"Common"/"Textures"/"Things"/"Buildings"
    masks=folder/("RBPEasel" if kind=="EaselPainting" else "RBPPaintings/"+kind[8:])/style
    for original in masks.glob("*m.png"):
        target=textures/(name+"_m.png") if kind=="EaselPainting" else textures/name/original.name
        assert target.read_bytes()==original.read_bytes(),original
print("OK: 92 linked styles, 10 floor decorations, 8 surfaces, 5 material shader changes, 5 menu icons, 378 PNGs.")
