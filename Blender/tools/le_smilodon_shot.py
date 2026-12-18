"""blender -b Blender/SM_Smilodon.blend --python Blender/tools/le_smilodon_shot.py : two stills of the saved model."""
import os, math, traceback
T = r"c:\Users\furst\code\last-ember\Blender\tools"
for f in ("le_blend.py", "le_rocks.py", "le_plants.py", "le_props.py", "le_items.py", "le_camp.py", "le_creatures.py", "le_arms.py"):
    exec(open(os.path.join(T, f), encoding="utf-8-sig").read(), globals())
try:
    piv = dict((pn, pv) for pn, (pv, *_) in smilodon_parts().items())
    for ob in bpy.data.objects:
        if ob.name in piv:
            ob.location = U2B(piv[ob.name])
            ob.hide_render = False
            ob.hide_set(False)
    stage(ground=True)
    sc = bpy.context.scene
    cam = link(bpy.data.objects.new("LE_SmilodonCam", bpy.data.cameras.new("LE_SmilodonCam")))
    cam.data.lens = 50
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 1000, 650
    sc.cycles.samples = 48
    for name, loc, rot in (("Smilodon_Side", (3.4, -2.4, 1.0), (82, 0, 56)), ("Smilodon_Front", (-1.3, -3.2, 0.9), (84, 0, -22))):
        cam.location = loc
        cam.rotation_euler = tuple(math.radians(a) for a in rot)
        sc.render.filepath = os.path.join(r"c:\Users\furst\code\last-ember\Screenshots\Models", name + ".png")
        bpy.ops.render.render(write_still=True)
except Exception:
    traceback.print_exc()
