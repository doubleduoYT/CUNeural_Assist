"""Build private, allowlisted Windows kits from two local Release builds."""
from hashlib import sha256
from pathlib import Path
from subprocess import check_output
import json
import sys
import zipfile

here = Path(__file__).resolve().parent
assist = here.parents[1]
navigator, out = map(Path, sys.argv[1:])
host = assist / 'optional/OfficialPC/bin/Release/netstandard2.1'
out.mkdir(exist_ok=True, parents=True)
version = '0.1.0-alpha'
prefix = 'BepInEx/plugins/CUNeural/'


def revision(repo):
    return check_output(['git', 'rev-parse', 'HEAD'], cwd=repo, text=True).strip()


archives = []
for kit in ['Assist', 'Navigator', 'Accessibility-Bundle']:
    files = {name: (here / name).read_bytes() for name in
             ['Install.ps1', 'Install.cmd', 'Validate.html', 'README.txt']}
    for name in ['CUNeural.Runtime.dll', 'CUNeural.Assist.Core.dll', 'CUNeural.Assist.OfficialPC.dll']:
        files[prefix + name] = (host / name).read_bytes()
    if kit != 'Navigator':
        files[prefix + 'Assist.enabled'] = b'0.1.0-alpha\n'
        files['examples/CUNeural_Assist.ini'] = (assist / 'config/assist.example.ini').read_bytes()
    if kit != 'Assist':
        files[prefix + 'CUNeuralNavigator.dll'] = (navigator / 'build/CUNeuralNavigator.dll').read_bytes()
        files['examples/org.cuneural.navigator.cfg'] = (navigator / 'docs/alpha.example.cfg').read_bytes()
    files['version.json'] = json.dumps(dict(kit=kit, version=version, game='1.0.1',
        platform='Windows x64', loader='BepInEx 5.4.23.6', host=revision(assist),
        navigator=revision(navigator) if kit != 'Assist' else None), indent=2).encode()
    files['SHA256SUMS.txt'] = ''.join(f'{sha256(data).hexdigest()}  {name}\n'
        for name, data in sorted(files.items())).encode()
    path = out / f'CUNeural-{kit}-v{version}.zip'
    with zipfile.ZipFile(path, 'w') as archive:
        for name, data in sorted(files.items()):
            archive.writestr(zipfile.ZipInfo(name), data, compress_type=zipfile.ZIP_DEFLATED)
    with zipfile.ZipFile(path) as archive:
        assert archive.testzip() is None
        assert archive.namelist().count(prefix + 'CUNeural.Runtime.dll') == 1
        assert all(archive.read(name) == data for name, data in files.items())
    archives.append(f'{sha256(path.read_bytes()).hexdigest()}  {path.name}\n')
(out / 'SHA256SUMS.txt').write_text(''.join(archives))
