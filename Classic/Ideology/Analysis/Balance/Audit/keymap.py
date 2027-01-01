"""Build a verified map for existing jobs when removing the two Skynet duties."""
from collections import defaultdict
from difflib import SequenceMatcher
from pathlib import Path
import sys
import csv

def table(root, n):
    with (Path(root) / (n + '.tsv')).open(encoding='utf-8-sig') as f:
        yield from csv.DictReader(f, delimiter='\t')

def trees(root):
    result = defaultdict(list)
    for r in table(root, 'Keys'):
        result[r['tree']].append((r['key'], r['type']))
    return result

old, new, out = sys.argv[1:]
before, after = trees(old), trees(new)
assert before.keys()-after.keys() == {'Terminator','MainColonistBehaviorCoreSkynet','SkynetLordDuty'}
lines = []
for name, nodes in sorted(after.items()):
    origin = before[name]
    if origin == nodes:
        continue
    seq = SequenceMatcher(None,[n[1] for n in origin],[n[1] for n in nodes],autojunk=False)
    for op, i, j, k, l in seq.get_opcodes():
        if op == 'delete':
            assert j-i == 15 and any(t.startswith('Skynet.') for _,t in origin[i:j]), (name,op,i,j)
            continue
        assert op == 'equal', (name, op)
        for (src,t),(dest,t2) in zip(origin[i:j],nodes[k:l],strict=True):
            assert t == t2
            if src != dest:
                lines.append('\t'.join([name,src,dest,t]))
def hashes(root):
    return {(r['type'],r['id']): r['hash'] for r in table(root, 'Hashes')}
a,b = hashes(old),hashes(new)
assert all(a[i]==b[i] for i in a.keys() & b.keys())
print('Preserved shared hashes',len(a.keys()&b.keys()),'Remapped jobs',len(lines))
Path(out).write_text('\n'.join(lines)+'\n',encoding='utf-8')
