"""Pack 1.7 job snapshots, sharing keys only for identical exported trees."""
import argparse
import base64
from collections import defaultdict
from pathlib import Path
import struct

def snapshot(folder, size, same_trees=()):
    ids=(folder/'mods.txt').read_text(encoding='utf-8-sig').splitlines()
    if len(ids)!=size or len(set(ids))!=size or 'solaris.ratkinracemod' in ids or 'hsk.local.ratkinbridge' in ids:
        raise ValueError(f'Unexpected mod list for profile {size}')
    trees=defaultdict(list)
    for line in (folder/'trees.txt').read_text(encoding='utf-8-sig').splitlines():
        tree,key,name=line.split('\t')
        trees[tree].append((int(key),name))
    names=sorted({name for nodes in trees.values() for _,name in nodes})
    index={name:i for i,name in enumerate(names)}
    yield '\t'.join(['mods',*ids])
    for other in same_trees:
        order=(other/'mods.txt').read_text(encoding='utf-8-sig').splitlines()
        if not order or len(order)!=len(set(order)) or {'solaris.ratkinracemod','hsk.local.ratkinbridge'} & set(order):
            raise ValueError(f'Unexpected Ratkin control profile: {other}')
        if (folder/'trees.txt').read_bytes() != (other/'trees.txt').read_bytes():
            raise ValueError(f'Different job trees: {other} needs its own snapshot')
        yield '\t'.join(['sameTrees',*order])
    yield '\t'.join(['types',*names])
    for tree,nodes in sorted(trees.items()):
        if len(set(key for key,_ in nodes))!=len(nodes):
            raise ValueError('Duplicate old key for '+tree)
        raw=b''.join(struct.pack('<iH',key,index[name]) for key,name in nodes)
        yield tree+'\t'+base64.b64encode(raw).decode('ascii')

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('biotech',type=Path)
    p.add_argument('anomaly',type=Path)
    p.add_argument('output',type=Path)
    p.add_argument('--same-anomaly',type=Path,nargs='+',default=[])
    args=p.parse_args()
    rows=[*snapshot(args.biotech,227),*snapshot(args.anomaly,230,args.same_anomaly)]
    args.output.write_text('\n'.join(rows)+'\n',encoding='utf-8')
