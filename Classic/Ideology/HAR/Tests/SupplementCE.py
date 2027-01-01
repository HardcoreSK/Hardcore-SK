"""Build only race-level CE additions missing in a resolved HSK 1.7 UnionC export.

python -B SupplementCE.py Combined/UnionC Supplement
python -B SupplementCE.py Combined/Retest --verify

Use the second command on the retest only. The first requires a clean export
with individual race adaptations loaded, before the supplement.
"""
import argparse
from collections import Counter
from copy import deepcopy
from pathlib import Path
import xml.etree.ElementTree as ET

args=argparse.ArgumentParser(description=__doc__)
args.add_argument('trial',type=Path)
args.add_argument('out',type=Path,nargs='?')
args.add_argument('--verify',action='store_true')
args=args.parse_args()
if not args.verify and not args.out: raise SystemExit('Specify an output folder.')
root=ET.parse(args.trial/'Unified.xml').getroot()
things={e.findtext('defName'):e for e in root if e.tag=='ThingDef' and e.findtext('defName') and e.get('Abstract','false').lower()!='true'}
def comp_id(e):
    return e.get('Class',e.findtext('compClass',''))
def ce_comps(e):
    return {comp_id(i):i for i in e.findall('comps/li') if comp_id(i).startswith('CombatExtended.')}
human=ce_comps(things['Human'])
animal=ce_comps(things['Anty_prototype'])
assert len(human)==6 and len(animal)==2
shape_cls='CombatExtended.RacePropertiesExtensionCE'
profiles={
   'HalfOgre':('Humanoid',('Human',)),
   'FP_OgreRace':('Humanoid',('Human',)),
   'Rabbie':('Humanoid',('RB_PawnBase','BasePawn')),
   'Kurin_Race':('Humanoid',('BasePawn',)),
   'Anty':('Humanoid',('AT_PawnBase','BasePawn')),
   'AT_TriJaw':('Serpentine',('AT_PawnBase','BasePawn')),
   'AT_dreadnought':('Serpentine',('AT_PawnBase','BasePawn')),
   'AT_Hiveguard':('Vehicle',('AT_PawnBase','BasePawn')),
   'AT_Lacerator':('Serpentine',('AT_PawnBase','BasePawn')),
   'AT_Oppressor':('Serpentine',('AT_PawnBase','BasePawn')),
   'Anty_prototype':('QuadrupedLow',('ProtyBase','AnimalThingBase','BasePawn')),
   'Anty_prototype_Wild':('QuadrupedLow',('ProtyBase','AnimalThingBase','BasePawn')),
   'Anty_swarmy':('QuadrupedLow',('ProtyBase','AnimalThingBase','BasePawn'))}
patch=ET.Element('Patch')
def conditional(xpath,op,value):
    gate=ET.SubElement(patch,'Operation',Class='PatchOperationConditional')
    ET.SubElement(gate,'xpath').text=xpath
    action=ET.SubElement(gate,'match',Class='PatchOperation'+op)
    ET.SubElement(action,'xpath').text=xpath
    ET.SubElement(action,'value').append(deepcopy(value))
def guard(parents,field,selector):
    # XML patching runs before inheritance. Check known ancestors as well
    # as the leaf, except when the source explicitly clears the list.
    parent_filter=' or '.join('@Name="'+x+'"' for x in parents)
    return (f'not({field}/li[{selector}]) and ({field}[translate(@Inherit,"FALSE","false")="false"]'
            f' or not(../*[{parent_filter}]/{field}/li[{selector}]))')
errors=[]
for k,(shape,parents) in profiles.items():
    e=things[k]
    assert e.get('ParentName')==parents[0],(k,e.get('ParentName'))
    shapes=e.findall(f'modExtensions/li[@Class="{shape_cls}"]/bodyShape')
    counts=Counter(comp_id(i) for i in e.findall('comps/li') if comp_id(i).startswith('CombatExtended.'))
    templates=animal if parents[0]=='ProtyBase' else human
    missing=[key for key in templates if key not in counts]
    repeats=[key for key,n in counts.items() if n>1]
    if repeats or len(shapes)>1 or (shapes and shapes[0].text!=shape):
        raise SystemExit(f'Unexpected profile in {k}: {repeats}, {[n.text for n in shapes]}')
    print(k,'shape='+str(shapes[0].text if shapes else '-'),'components='+str(len(counts)),','.join(missing))
    tag='ThingDef' if parents[0]=='ProtyBase' else 'AlienRace.ThingDef_AlienRace'
    xp=f'Defs/{tag}[defName="{k}" and @ParentName="{parents[0]}"]'
    if not shapes:
        check=guard(parents,'modExtensions',f'@Class="{shape_cls}"')
        ext=ET.Element('li',Class=shape_cls)
        ET.SubElement(ext,'bodyShape').text=shape
        conditional(xp+'['+check+']','AddModExtension',ext)
        errors.append((k,'bodyShape'))
    if missing:
        conditional(xp+'[not(comps)]','Add',ET.Element('comps'))
    for cls in missing:
        assert cls!='CombatExtended.CompPawnGizmo',k
        check=guard(parents,'comps',f'@Class="{cls}" or compClass="{cls}"')
        conditional(xp+'['+check+']/comps','Add',templates[cls])
        errors.append((k,cls))
print('missing',len(errors),'operations',len(patch))
if args.verify:
    raise SystemExit(int(bool(errors)))
for n in patch.iter():
    if n.tail is not None and not n.tail.strip(): n.tail=None
    if n.text is not None and not n.text.strip(): n.text=None
ET.indent(patch,space='  ')
out=args.out/'Patches'/'90_HAR_CE_RaceSupplement.xml'
out.parent.mkdir(parents=True,exist_ok=True)
ET.ElementTree(patch).write(out,encoding='utf-8',xml_declaration=True)
