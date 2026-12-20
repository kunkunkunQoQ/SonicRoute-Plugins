from pathlib import Path
import json, zipfile, struct
root=Path(__file__).resolve().parent
b=root/'build'
entry=b/'EndpointMirror.exe'
with entry.open('rb') as f:
    assert f.read(2)==b'MZ'
    f.seek(60); offset=struct.unpack('<I',f.read(4))[0]
    f.seek(offset); assert f.read(6)==b'PE\0\0\x64\x86'
assert json.loads((root/'plugin.json').read_text())['entry']==entry.name
pkg=root/'EndpointMirror-1.2.2-win-x64.srplugin'
with zipfile.ZipFile(pkg,'w',zipfile.ZIP_DEFLATED) as z:
    z.write(root/'plugin.json','plugin.json')
    z.write(root/'README.md','README.md')
    for p in sorted(b.iterdir()):
        if p.is_file() and p.suffix.lower()!='.pdb': z.write(p,p.name)
    for p in sorted((root/'licenses').glob('*')):
        z.write(p,'licenses/'+p.name)
with zipfile.ZipFile(pkg) as z:
    assert z.testzip() is None
    assert sum(i.file_size for i in z.infolist())<128*1024*1024
print(pkg)
