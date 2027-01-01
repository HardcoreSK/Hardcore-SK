"""Verify original selective downloads, the packaged and (optionally) tested release."""
import hashlib, json, os, re, sys, zipfile, xml.etree.ElementTree as ET
from pathlib import Path
base=Path(__file__).resolve().parents[1]
src=base/'Sources'
release=base/'Release'
def digest(path):
 return hashlib.sha256(path.read_bytes()).hexdigest()
for id,manifest in [('2297729625','6551082407076934105'),('3159809496','4038499171250826888'),('3766345327','6222476087149220638')]:
 root=src/id
 selected=(src/('files.txt' if id=='2297729625' else id+'.files')).read_text(encoding='utf-8-sig').splitlines()
 source=(root/('manifest_294100_'+manifest+'.txt')).read_text(encoding='utf-8-sig')
 records={n:(int(size),sha) for size,sha,n in re.findall(r'^[ \t]*(\d+)\s+\d+\s+([0-9a-f]{40})\s+0 (.+)$',source,re.MULTILINE)}
 assert selected
 for key in selected:
  size,sha=records[key]
  raw=(root/key).read_bytes()
  assert len(raw)==size and hashlib.sha1(raw).hexdigest()==sha,key
 print(f'Workshop {id} manifest {manifest} files {len(selected)} OK')
tree=json.loads((src/'CE.json').read_text(encoding='utf-8-sig'))
for entry in tree:
 b=(src/'CE'/entry['path'].split('/',2)[-1]).read_bytes()
 assert hashlib.sha1(f'blob {len(b)}\0'.encode()+b).hexdigest()==entry['sha'],entry['path']
print('CE blobs',len(tree),'OK')
if '--inputs' in sys.argv:sys.exit(0)
checksums=(release/'SHA256SUMS').read_text(encoding='utf-8-sig')
manifest={n:sha for sha,n in re.findall(r'^([0-9a-f]{64})  (.+)$',checksums,re.MULTILINE)}
def check(root):
 actual=set()
 for p in (root/'Mods'/'Anty17').rglob('*'):
  assert not p.is_symlink() and not p.is_junction(),p
  if not p.is_file():continue
  name=p.relative_to(root).as_posix()
  assert 'probe' not in name.lower() and p.suffix.lower() not in ('.ps1','.pdb','.cs','.py','.rws'),name
  assert digest(p)==manifest[name],name
  if p.suffix.lower()=='.xml':ET.parse(p)
  if p.suffix.lower()=='.zip':
   with zipfile.ZipFile(p) as z:assert not z.testzip()
  actual.add(name)
 assert actual and actual==set(manifest),set(manifest)^actual
 print(root.name,len(actual),'SHA256, XML, ZIP, no links or probe OK')
check(release)
if '--lab' in sys.argv:check(base/'lab')
print('SHA256SUMS digest',digest(release/'SHA256SUMS'))
