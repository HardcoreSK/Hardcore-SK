from pathlib import Path
import xml.etree.ElementTree as ET
import hashlib, re, json,sys
ROOT=Path(__file__).resolve().parents[1]
manifests={'2326430787':'8408331065568712450','3739757055':'4500002424555336159','2011655761':'751949266136564192'}
def verify(root=ROOT/'Sources'):
 records=[]
 for app,manifest in manifests.items():
  p=root/app
  mf=p/f'manifest_294100_{manifest}.txt'
  lines=mf.read_text('utf-8-sig')
  n=0
  checks=[]
  for size,sha,flags,name in re.findall(r'^\s*(\d+) +\d+ +([a-f0-9]{40}) +(\d+) (.+)$',lines,re.M):
   if flags=='40':continue
   f=p/name
   assert f.resolve().is_relative_to(p.resolve())
   b=f.read_bytes()
   assert len(b)==int(size) and ((not b and sha=="0"*40) or hashlib.sha1(b).hexdigest()==sha),f
   n+=len(b)
   checks.append(hashlib.sha256(b).hexdigest()+'  '+name.replace('\\','/'))
  assert n==int(re.search('Total bytes on disk *: (\\d+)',lines)[1])
  xml=ET.parse(p/'About/About.xml')
  assert '1.7' in [item.text for item in xml.findall('supportedVersions/li')]
  sums='\n'.join(sorted(checks))+'\n'
  (root/(app+'.sha256')).write_bytes(sums.encode())
  records.append(dict(workshop=app,manifest=manifest,packageId=xml.findtext('packageId'),files=len(checks),bytes=n,sha256=hashlib.sha256(sums.encode()).hexdigest()))
 (root/'verified.json').write_text(json.dumps(records,indent=2))
 print(records)
if __name__=='__main__':verify()


