from pathlib import Path
import sys,hashlib,xml.etree.ElementTree as ET,collections,re,json

folder=Path(sys.argv[1]) if len(sys.argv)>1 else Path('Release')
files={q.relative_to(folder).as_posix():q for q in (folder/'Mods').rglob('*') if q.is_file()}
manifest=dict(line.split('  ',1)[::-1] for line in (folder/'SHA256SUMS').read_text('utf8').splitlines())
assert len(manifest)==len(files)==994 and manifest.keys()==files.keys()
for f,q in files.items():
    assert q.suffix.lower() in ('.png','.xml','.txt','.wav','.mp3') and 'Probe' not in f
    assert hashlib.sha256(q.read_bytes()).hexdigest()==manifest[f],f
    if q.suffix.lower()=='.xml':ET.parse(q)
    if q.suffix.lower()=='.png':assert q.read_bytes()[:8]==b'\x89PNG\r\n\x1a\n',f
    if q.suffix.lower() in ('.wav','.mp3'):assert 'Sounds/Things/RB' in f
defs=[x for f,q in files.items() if '/Defs/' in f and f.endswith('.xml') for x in ET.parse(q).getroot()]
things={x.findtext('defName'):x for x in defs if x.tag=='ThingDef' and x.findtext('defName')}
guns={n:x for n,x in things.items() if x.find('verbs/li') is not None}
assert len(guns)==13
for n,x in guns.items():
    assert x.findtext('verbs/li/verbClass')=='CombatExtended.Verb_ShootCE'
    assert x.find('comps/li[@Class="CombatExtended.CompProperties_AmmoUser"]/ammoSet') is not None
    assert len(x.findall('comps/li[compClass="CompEquippable"]'))==1
    assert 'Mods/HSK_RabbieBridge/Textures/'+x.findtext('graphicData/texPath')+'.png' in files
    assert x.findtext('recipeMaker/recipeUsers/li')=='RB_MoonTableMachining'
    assert not x.findall('recipeMaker/researchPrerequisite')
assert len([n for n in files if n.startswith('Mods/HSK_RabbieBridge/Textures/')])==102
assert len([x for x in defs if x.tag=='ResearchProjectDef'])==23
assert len([x for x in defs if x.tag=='AlienRace.AlienBackstoryDef' and x.findtext('defName')])==120
print('SHA256, XML, PNG, CE OK',len(files),'files',len(guns),'guns')
if len(sys.argv)>2:
    for arg in sys.argv[2:]:
        test=Path(arg)
        lines=(test/'proof.txt').read_text('utf8').splitlines()
        assert 'DONE' in lines and not [l for l in lines if l.startswith(('FAIL','TRANS '))],arg
        assert 'lang Russian (Русский) 0' in lines
        assert not (test/'rabbie-orphans.txt').read_bytes() and not (test/'rabbie-duplicates.txt').read_bytes()
        assert not (test/'rabbie-missing.txt').read_bytes() and not (test/'rabbie-not-applied.txt').read_bytes()
        errors=[l[:120] for l in (test/'Run.txt').read_text('utf8',errors='replace').splitlines() if re.search(r'^\d+:\d+:\d+\s+(ERROR|EXCEPTION|FATAL)\b',l)]
        assert not errors,errors[:5]
        before=ET.parse(test/'ModsConfig.xml').findall('activeMods/li')
        after=ET.parse(test/'AfterConfig.xml').findall('activeMods/li')
        mods=[q.text for q in before];assert mods==[q.text for q in after]
        assert mods.index('skyarkhangel.hsk')<mods.index('runnelatki.rabbieracemod')<mods.index('skyarkhangel.hsk.core')
        assert mods[-2:]==['hsk.local.rabbiebridge','hsk.local.ratkinbridge']
        print(arg,len(mods),'mods',sum(l.startswith('OK ') for l in lines),'assertions',sum(l.startswith('OK shot ') for l in lines),'shots',sum(l.startswith('OK recipe ') for l in lines),'recipes')

