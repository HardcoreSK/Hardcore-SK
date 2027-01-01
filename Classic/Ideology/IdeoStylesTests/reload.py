"""Audit the staged buildings before/after reloading, with the control for self-orienting doors."""
from pathlib import Path
import re
import sys

lab=Path(sys.argv[1])
def read(tag):
    out={}
    path=lab/tag/"proof.txt"
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        if line.startswith("obj "):
            key,rest=line[4:].split(") ",1)
            assert key not in out
            out[key]=rest
    assert len(out)==97,len(out)
    return out
a,b,c,d=map(read,("Stock","ControlCheck/StockReload","Release","ReleaseReload"))
assert a.keys()==b.keys()==c.keys()==d.keys()
doors=0
for cell in a:
    first=a[cell]
    last=b[cell]
    def fields(item):
        # Exclude texture name and shader. Compare style, position, rot, stuff and paint.
        return re.sub(r"( \d )\S+ \S+ (RGBA)",r"\1\2",item)
    assert fields(first)==fields(c[cell]),(cell,first,c[cell])
    assert fields(last)==fields(d[cell]),(cell,last,d[cell])
    if first!=last:
        assert first.startswith("Autodoor ") and c[cell].startswith("Autodoor ")
        doors+=1
    else:
        assert c[cell]==d[cell],(cell,c[cell],d[cell])
print(f"Identical control and release results for {len(a)} buildings. Doors reoriented in both tests: {doors}.")
