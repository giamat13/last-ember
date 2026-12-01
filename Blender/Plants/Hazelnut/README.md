# Hazelnut model conversion

`build_hazelnut_assets.py` imports the user-supplied plant GLBs and shell OBJ from the ZIP files in the repository root, removes the standalone leaf-vein mesh, creates three decimated FBX LODs for the fruiting and non-fruiting shrubs, and scales the shell for inventory use. The source archives stay at the project root and are not duplicated in this folder.

Run from the repository root with Blender 5.3:

```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' -b -noaudio --python Blender/Plants/Hazelnut/build_hazelnut_assets.py
```

The script writes FBX files under `Assets/_Game/Art/Models/Plants/Hazelnut` and `Assets/_Game/Art/Models/Items`, plus a Blender render check at `Screenshots/Hazelnut_Plant_Check.png`.
