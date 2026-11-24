"""Read Windows PE icon resources as data and compare with the approved PNG.

Does not execute the game or automate any Windows UI.
Usage: python Tools/verify_windows_icon.py EXE PNG OUTPUT_DIRECTORY
"""
import ctypes
from ctypes import wintypes
import io
import json
from pathlib import Path
import struct
import sys
from PIL import Image, ImageChops, ImageStat

exe, source, output = map(Path, sys.argv[1:4])
output.mkdir(parents=True, exist_ok=True)
kernel = ctypes.WinDLL('kernel32', use_last_error=True)
kernel.LoadLibraryExW.argtypes = [wintypes.LPCWSTR, ctypes.c_void_p, wintypes.DWORD]
kernel.LoadLibraryExW.restype = ctypes.c_void_p
kernel.FreeLibrary.argtypes = [ctypes.c_void_p]
kernel.FindResourceW.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p]
kernel.FindResourceW.restype = ctypes.c_void_p
kernel.SizeofResource.argtypes = [ctypes.c_void_p, ctypes.c_void_p]
kernel.SizeofResource.restype = wintypes.DWORD
kernel.LoadResource.argtypes = [ctypes.c_void_p, ctypes.c_void_p]
kernel.LoadResource.restype = ctypes.c_void_p
kernel.LockResource.argtypes = [ctypes.c_void_p]
kernel.LockResource.restype = ctypes.c_void_p
callback_type = ctypes.WINFUNCTYPE(wintypes.BOOL, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_ssize_t)
kernel.EnumResourceNamesW.argtypes = [ctypes.c_void_p, ctypes.c_void_p, callback_type, ctypes.c_ssize_t]
kernel.EnumResourceNamesW.restype = wintypes.BOOL

# LOAD_LIBRARY_AS_DATAFILE | LOAD_LIBRARY_AS_IMAGE_RESOURCE: never run entry points.
module = kernel.LoadLibraryExW(str(exe.resolve()), None, 0x22)
if not module:
    raise ctypes.WinError(ctypes.get_last_error())

def resource(name, kind):
    value = ctypes.c_wchar_p(name) if isinstance(name, str) else ctypes.c_void_p(name)
    handle = kernel.FindResourceW(module, ctypes.cast(value, ctypes.c_void_p), ctypes.c_void_p(kind))
    if not handle:
        raise ctypes.WinError(ctypes.get_last_error())
    size = kernel.SizeofResource(module, handle)
    data = kernel.LockResource(kernel.LoadResource(module, handle))
    return ctypes.string_at(data, size)

names = []
@callback_type
def collect(_module, _kind, name, _parameter):
    names.append(name if name <= 0xffff else ctypes.wstring_at(name))
    return True

try:
    if not kernel.EnumResourceNamesW(module, ctypes.c_void_p(14), collect, 0):
        raise ctypes.WinError(ctypes.get_last_error())
    expected = Image.open(source).convert('RGBA')
    results = []
    for index, name in enumerate(names):
        group = resource(name, 14)
        reserved, kind, count = struct.unpack_from('<HHH', group)
        assert reserved == 0 and kind == 1 and count > 0
        chunks, entries = [], []
        offset = 6 + count * 16
        for i in range(count):
            width, height, colors, zero, planes, bits, size, image_id = struct.unpack_from('<BBBBHHIH', group, 6 + i * 14)
            data = resource(image_id, 3)
            assert len(data) == size
            entries.append(struct.pack('<BBBBHHII', width, height, colors, zero, planes, bits, size, offset))
            chunks.append(data)
            offset += size
        ico = struct.pack('<HHH', 0, 1, count) + b''.join(entries) + b''.join(chunks)
        (output / f'EmbeddedIcon-{index}.ico').write_bytes(ico)
        image = Image.open(io.BytesIO(ico))
        sizes = sorted(image.info['sizes'])
        largest = image.ico.getimage(max(sizes, key=lambda s: s[0] * s[1])).convert('RGBA')
        largest.save(output / f'EmbeddedIcon-{index}.png')
        reference = expected.resize(largest.size, Image.Resampling.LANCZOS)
        # Ignore arbitrary RGB values in fully transparent pixels.
        black = Image.new('RGBA', largest.size, (0, 0, 0, 255))
        visible = Image.alpha_composite(black, largest).convert('RGB')
        expected_visible = Image.alpha_composite(black, reference).convert('RGB')
        error = sum(ImageStat.Stat(ImageChops.difference(visible, expected_visible)).mean) / 3
        results.append({'group': name, 'sizes': [list(s) for s in sizes], 'mean_rgb_error_to_approved_icon': round(error, 4)})
    passed = any(r['mean_rgb_error_to_approved_icon'] < 12 for r in results)
    report = {'exe': str(exe.resolve()), 'approved_png': str(source.resolve()), 'approved_horror_icon_embedded': passed, 'groups': results}
    (output / 'icon-verification.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(json.dumps(report, indent=2))
    if not passed:
        raise SystemExit('Embedded executable icon does not match the approved horror icon.')
finally:
    kernel.FreeLibrary(module)
