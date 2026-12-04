import os, math, traceback
T = r"c:\Users\furst\code\last-ember\Blender\tools"
for f in ("le_blend.py", "le_rocks.py", "le_plants.py", "le_props.py", "le_items.py", "le_camp.py", "le_creatures.py", "le_arms.py"):
    exec(open(os.path.join(T, f), encoding="utf-8-sig").read(), globals())
try:
    parts, path, n = make_animal("mammoth")
    print("BEARRESULT", path, n)
    piv = dict((pn, pv) for pn, (pv, *_) in mammoth_parts().items())
    for ob in parts:
        ob.location = U2B(piv[ob.name])
        ob.hide_render = False
    stage(ground=True, size=16.0)
    sc = bpy.context.scene
    cam = link(bpy.data.objects.new("LE_MammothCam", bpy.data.cameras.new("LE_MammothCam")))
    cam.data.lens = 50
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 1400, 900
    sc.cycles.samples = 64
    for name, loc, rot in (("Mammoth_Side", (9.5, -6.5, 2.6), (82, 0, 56)), ("Mammoth_Front", (-4.0, -8.5, 2.2), (82, 0, -24))):
        cam.location = loc
        cam.rotation_euler = tuple(math.radians(a) for a in rot)
        sc.render.filepath = os.path.join(r"c:\Users\furst\code\last-ember\Screenshots\Models", name + ".png")
        bpy.ops.render.render(write_still=True)
except Exception:
    traceback.print_exc()
