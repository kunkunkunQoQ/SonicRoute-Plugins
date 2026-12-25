from pathlib import Path
import json, struct, sys, zipfile

arch = sys.argv[1] if len(sys.argv) > 1 else 'x64'
if arch not in ('x64', 'arm64'):
    raise SystemExit('Usage: python pack.py [x64|arm64]')

root = Path(__file__).resolve().parent
b = root / 'build'
entry = b / 'EndpointMirror.exe'
expected_machine = b'PE\0\0\x64\xaa' if arch == 'arm64' else b'PE\0\0\x64\x86'
with entry.open('rb') as f:
    assert f.read(2) == b'MZ'
    f.seek(60)
    offset = struct.unpack('<I', f.read(4))[0]
    f.seek(offset)
    assert f.read(6) == expected_machine

manifest = json.loads((root / 'plugin.json').read_text(encoding='utf-8'))
assert manifest['entry'] == entry.name
manifest['arch'] = arch
pkg = root / f"EndpointMirror-{manifest['version']}-win-{arch}.srplugin"
with zipfile.ZipFile(pkg, 'w', zipfile.ZIP_DEFLATED) as z:
    z.writestr('plugin.json', json.dumps(manifest, ensure_ascii=False, indent=2) + '\n')
    z.write(root / 'README.md', 'README.md')
    z.write(entry, entry.name)
    for p in sorted((root / 'licenses').glob('*')):
        z.write(p, 'licenses/' + p.name)
with zipfile.ZipFile(pkg) as z:
    assert z.testzip() is None
    assert sum(i.file_size for i in z.infolist()) < 128 * 1024 * 1024
print(pkg)
