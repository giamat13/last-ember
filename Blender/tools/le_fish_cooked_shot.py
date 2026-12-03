import os, bpy
T = r"c:\Users\furst\code\last-ember\Blender\tools"
for f in ("le_blend.py", "le_plants.py", "le_items.py", "le_props.py", "le_fish.py"):
    exec(open(os.path.join(T, f), encoding="utf-8-sig").read(), globals())
bpy.ops.wm.open_mainfile(filepath=os.path.join(BLEND_DIR, "SM_Fish.blend"))
for o in bpy.data.objects:
    if o.name.startswith("HI_"): o.hide_render = True
obs = [bpy.data.objects["SM_Fish_" + k] for k in SPECIES]
for o in obs:
    base = "Fish_%s_Cooked" % o.name[8:]
    col = bpy.data.images.load(os.path.join(TEX_DIR, "T_%s_BaseColor.png" % base))
    nor = bpy.data.images.load(os.path.join(TEX_DIR, "T_%s_Normal.png" % base))
    o.data.materials[0] = baked_material("M_" + base, col, nor)
preview(obs, "Fish_All_Cooked.png")
