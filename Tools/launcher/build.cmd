@echo off
rem Makes "Last Ember.exe" here from Main.cpp. Needs the Visual Studio C++ build tools and Python with Pillow.
setlocal
cd /d "%~dp0"
set "SRC=C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Data\PlaybackEngines\windowsstandalonesupport\Source\WindowsPlayer\WindowsPlayer"
set "OUT=%TEMP%\last-ember-launcher"
if not exist "%OUT%" mkdir "%OUT%"
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
python -c "from PIL import Image; import sys; Image.open('../../Assets/_Game/Art/Icon/T_AppIcon.png').convert('RGBA').save(sys.argv[1], sizes=[(s, s) for s in (16, 24, 32, 48, 64, 128, 256)])" "%OUT%\LastEmber.ico" || exit /b 1
copy /y "%SRC%\WindowsPlayer.manifest" "%OUT%" >nul || exit /b 1
(echo 103 ICON "LastEmber.ico"& echo 1 24 "WindowsPlayer.manifest"& echo #include "WindowsPlayerVersion.rc")> "%OUT%\LastEmber.rc"
(echo LIBRARY UnityPlayer.dll& echo EXPORTS& echo UnityMain2)> "%OUT%\UnityPlayer.def"
rc /nologo /I "%SRC%" /fo "%OUT%\LastEmber.res" "%OUT%\LastEmber.rc" || exit /b 1
lib /nologo /machine:x64 /def:"%OUT%\UnityPlayer.def" /out:"%OUT%\UnityPlayer.lib" || exit /b 1
cl /nologo /O2 /MT /W4 /utf-8 /DUNICODE Main.cpp "%OUT%\LastEmber.res" "%OUT%\UnityPlayer.lib" user32.lib /Fo"%OUT%\\" /Fe"Last Ember.exe" /link /SUBSYSTEM:WINDOWS /IMPLIB:"%OUT%\launcher.lib" /MANIFEST:NO || exit /b 1
