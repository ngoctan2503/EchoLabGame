from pathlib import Path
import hashlib
import json
import re
import urllib.request
import zipfile

ROOT = Path(__file__).resolve().parents[2]
DEST = ROOT / 'Library/Tooling'
DEST.mkdir(parents=True, exist_ok=True)
BASE = 'https://download.blender.org/release/Blender4.5/'
with urllib.request.urlopen(BASE, timeout=30) as response:
    listing = response.read().decode()
archives = set(re.findall(r'blender-4\.5\.[0-9]+-windows-x64\.zip', listing))
name = max(archives, key=lambda n: tuple(map(int, re.search(r'(\d+\.\d+\.\d+)', n).group(1).split('.'))))
version = re.search(r'(\d+\.\d+\.\d+)', name).group(1)
checksum_name = 'blender-' + version + '.sha256'
with urllib.request.urlopen(BASE + checksum_name, timeout=30) as response:
    manifest = response.read().decode()
entry = next(line for line in manifest.splitlines() if name in line)
expected = entry.split()[0].lower()
archive = DEST / name
if not archive.exists() or hashlib.sha256(archive.read_bytes()).hexdigest() != expected:
    print('Downloading official Blender ' + version, flush=True)
    with urllib.request.urlopen(BASE + name, timeout=60) as response, archive.open('wb') as output:
        total = 0
        while chunk := response.read(1024 * 1024):
            output.write(chunk); total += len(chunk)
            if total % (64 * 1024 * 1024) == 0: print(str(total // (1024*1024)) + ' MiB', flush=True)
assert hashlib.sha256(archive.read_bytes()).hexdigest() == expected, 'Blender SHA256 mismatch'
destination = DEST / 'Blender'
destination.mkdir(exist_ok=True)
with zipfile.ZipFile(archive) as package:
    for info in package.infolist():
        target = (destination / info.filename).resolve()
        assert target.is_relative_to(destination.resolve()), 'Unexpected archive path'
    if not (destination / name.removesuffix('.zip') / 'blender.exe').exists():
        package.extractall(destination)
exe = destination / name.removesuffix('.zip') / 'blender.exe'
assert exe.is_file()
(DEST/'blender-install.json').write_text(json.dumps({'version':version,'url':BASE+name,'sha256':expected,'executable':str(exe)},indent=2))
print('Verified and extracted: ' + str(exe), flush=True)
