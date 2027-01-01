from pathlib import Path
import hashlib,sys
here=Path(__file__).resolve().parent
src=Path(sys.argv[1]) if len(sys.argv)>1 else here.parent/'Sources'
for sid,manifest,sha in [
    ('1837246563','806856452937588719','8bb8ea4941974e0f73083e0329ece98344ff7e67d96a44d2e8dad6125ffc0eba'),
    ('3614461220','3135471093263611716','e22f95f6208880e2a0583e588ce12084278b7d745967432a2e69a81de2103fd8')]:
    folder=src/sid
    assert hashlib.sha256((folder/'.DepotDownloader'/('294100_'+manifest+'.manifest')).read_bytes()).hexdigest()==sha
    rows=(folder/('manifest_294100_'+manifest+'.txt')).read_text('utf-8-sig').splitlines()[10:]
    inventory={l[69:].replace('\\','/'):l.split()[2] for l in rows if l.strip()}
    files=(here/(sid+'.sha256')).read_text('utf-8-sig').splitlines()
    for line in files:
        h,f=line.split('  ',1)
        data=(folder/f).read_bytes()
        assert hashlib.sha1(data).hexdigest()==inventory[f],f
        assert hashlib.sha256(data).hexdigest()==h,f
    print(sid,manifest,len(files),'Workshop SHA-1 and local SHA-256 verified')
