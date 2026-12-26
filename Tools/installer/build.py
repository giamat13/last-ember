"""Make the Windows installer from a release build folder.

usage: python Tools/installer/build.py v0.4.1.3   -> Builds/LastEmber-v0.4.1.3-windows-setup.exe
"""
import os, pathlib, subprocess, sys, tempfile
from PIL import Image

tag = sys.argv[1]
root = pathlib.Path(__file__).resolve().parents[2]
win = root / 'Builds/Release' / tag / 'win'
assert (win / 'Last Ember.exe').exists(), win
iscc = pathlib.Path(os.environ['LOCALAPPDATA']) / 'Programs/Inno Setup 6/ISCC.exe'
with tempfile.TemporaryDirectory() as art:
    icon = Image.open(root / 'Assets/_Game/Art/Icon/T_AppIcon.png').convert('RGBA')
    icon.save(f'{art}/LastEmber.ico', sizes=[(s, s) for s in (16, 24, 32, 48, 64, 128, 256)])
    icon.resize((256, 256), Image.LANCZOS).save(f'{art}/LastEmber.png')
    # Below normal priority: the compression takes minutes and must not slow the computer down.
    subprocess.run([iscc, '/Qp', f'/DTag={tag}', f'/DWin={win}', f'/DArt={art}', f'/O{root / "Builds"}',
                    root / 'Tools/installer/LastEmber.iss'], check=True, creationflags=subprocess.BELOW_NORMAL_PRIORITY_CLASS)
out = root / f'Builds/LastEmber-{tag}-windows-setup.exe'
print(out, out.stat().st_size // 1048576, 'MB')
