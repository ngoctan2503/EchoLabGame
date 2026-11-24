"""Package a successful, verified release without touching older build folders."""
from pathlib import Path
import hashlib
import json
import shutil
import sys
import zipfile

root = Path(__file__).resolve().parents[1]
plan = json.loads((root/'Library/EchoLab/release-plan.json').read_text(encoding='utf-8'))
summary = json.loads((root/'Library/EchoLab/release-summary.json').read_text(encoding='utf-8'))
assert summary['result'] == 'Succeeded'
output = (root/plan['outputDirectory']).resolve()
assert output.parent == (root/'Builds').resolve()
assert (output/'EchoLab.exe').is_file() and (output/'EchoLab_Data').is_dir()
notices = output/'ThirdPartyNotices'
for source in (root/'Assets').rglob('*.txt'):
    if any(token in source.name.upper() for token in ('LICENSE', 'NOTICE', 'CREDITS', 'ASSET_SOURCES')):
        target = notices/source.relative_to(root/'Assets')
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(source, target)
shutil.copy2(root/'Documentation/AppIcon_EchoLab_v2/ECHO_LAB.ico', output/'ECHO_LAB.ico')
(output/'HUONG_DAN_MO_GAME.txt').write_text(
    'ECHO LAB — Windows 64-bit\n\n'
    'Mở EchoLab.exe để chơi. Bản này gồm menu và '+str(len(plan['scenes'])-1)+' level.\n'
    'Trong menu chọn Bắt đầu hoặc Chọn màn. Đọc hướng dẫn giới thiệu từng màn.\n\n'
    'WASD: di chuyển; chuột: nhìn; Shift: chạy; E: tương tác; F: đèn pin.\n'
    'Giữ R: lưu Echo và lặp lại; H: sổ tay; M: sơ đồ; Esc: tạm dừng.\n\n'
    'Giữ nguyên toàn bộ thư mục này, gồm EchoLab_Data, UnityPlayer.dll và các file đi kèm.\n'
    'Để có icon trên Desktop, tạo shortcut từ EchoLab.exe; không chuyển riêng file exe ra ngoài.\n'
    'ECHO_LAB.ico là bản icon dự phòng cho shortcut. Biểu tượng kinh dị v2 đã được gán khi build.\n'
    'Ghi công và giấy phép nguồn được giữ trong ThirdPartyNotices.\n', encoding='utf-8')
exe = output/'EchoLab.exe'
digest = hashlib.sha256(exe.read_bytes()).hexdigest()
files = sorted(p for p in output.rglob('*') if p.is_file())
release = {'directory': str(output), 'exe': str(exe), 'exe_sha256': digest,
           'file_count_before_manifest': len(files), 'total_bytes_before_manifest': sum(p.stat().st_size for p in files),
           'scene_count': len(plan['scenes']), 'build_result': summary['result']}
(output/'RELEASE-MANIFEST.json').write_text(json.dumps(release, indent=2), encoding='utf-8')
archive = output.with_suffix('.zip')
if archive.exists():
    raise FileExistsError('Refusing to overwrite '+str(archive))
with zipfile.ZipFile(archive, 'x', compression=zipfile.ZIP_DEFLATED, compresslevel=5, allowZip64=True) as z:
    for path in sorted(output.rglob('*')):
        if path.is_file(): z.write(path, path.relative_to(output.parent))
with zipfile.ZipFile(archive) as z:
    assert z.testzip() is None
release['zip'] = str(archive)
release['zip_bytes'] = archive.stat().st_size
(root/'Library/EchoLab/release-package.json').write_text(json.dumps(release,indent=2),encoding='utf-8')
print(json.dumps(release,indent=2))
