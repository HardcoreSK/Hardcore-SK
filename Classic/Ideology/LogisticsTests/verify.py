"""Check the local package. Optional run directory verifies load logs and original short IDs."""
from collections import Counter
import csv
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

base = Path(__file__).resolve().parent
mod = base.parent / 'HSK_Logistics'
files = list(mod.rglob('*.xml'))
for f in files:
    ET.parse(f)
    assert not any(line.rstrip() != line for line in f.read_text(encoding="utf-8-sig").splitlines()), f
assert ET.parse(mod/'About/About.xml').findtext('packageId') == 'hsk.logistics'

def keys(language):
    data = {}
    for f in (mod/'Languages'/language/'Keyed').glob('*.xml'):
        for node in ET.parse(f).getroot():
            assert node.text and node.text.strip() and node.tag not in data, node.tag
            data[node.tag] = Counter(re.findall(r'\{\d+\}', node.text))
    return data

en, ru = keys("English"), keys("Russian")
assert en == ru
cs = '\n'.join(f.read_text(encoding='utf-8-sig') for f in (mod/'Source').glob('*.cs'))
used = set(re.findall(r'"(HSKL(?:A)?_\w+)"', cs))
used.update('HSKL_' + s for s in re.findall(r'\bT\("(\w+)"\)', cs))
assert not (used - ru.keys()), used - ru.keys()
assert (mod/'Assemblies/HSKLogistics.dll').is_file()
assert not list(mod.rglob('*Probe*'))
print(len(files), 'XML,', len(ru), 'paired localization keys')

if len(sys.argv)>1:
    path = Path(sys.argv[1])
    proof = (path/'proof.txt').read_text(encoding='utf-8-sig')
    assert '\nDONE ' in proof and '\nFAIL' not in proof
    log = (path/'Run.txt').read_text(encoding='utf-8-sig',errors='replace')
    errors = re.findall(r'^\d\d:\d\d:\d\d +(?:ERROR|EXCEPTION|FATAL)\b.*$',log,re.M)
    assert not errors, errors[:4]
    assert not re.findall(r' WARN .*HSK Logistics',log)
    print(path.name, proof.count('\nOK '), 'checks, clean log for errors')
    if (path/'ids.tsv').exists():
        def ids(f):
            with f.open(encoding='utf-8-sig') as file:
                return {(r['type'], r['id']):r['hash'] for r in csv.DictReader(file,delimiter='\t')}
        before = ids(path.parent.parent/'CoherenceAudit/installed/Hashes.tsv')
        after = ids(path/'ids.tsv')
        assert all(after.get(d)==h for d,h in before.items())
        assert len(after)-len(before)==4 and all('HSKLab_SeedBox' in d[1] for d in after.keys()-before.keys())
        print(len(before),'existing ThingDef and TerrainDef short IDs preserved, four additions')
