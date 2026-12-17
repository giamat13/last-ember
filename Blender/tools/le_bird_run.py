import os, math, traceback
T = r"c:\Users\furst\code\last-ember\Blender\tools"
for f in ("le_blend.py", "le_arms.py", "le_bird.py"):
    exec(open(os.path.join(T, f), encoding="utf-8-sig").read(), globals())
try:
    parts, path, n = make_bird()
    print("BIRDRESULT", path, n)
    piv = {"SK_Bird_Body": (0, 0, 0), "Wing_L": (-SHOULDER[0], SHOULDER[1], SHOULDER[2]), "Wing_R": SHOULDER}
    for ob in parts:
        ob.location = U2B(piv[ob.name])
    stage(ground=True)
    sc = bpy.context.scene
    cam = link(bpy.data.objects.new("LE_BirdCam", bpy.data.cameras.new("LE_BirdCam")))
    cam.data.lens = 60
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 1000, 700
    for name, loc, rot in (("Bird_Side", (0.75, -0.2, 0.2), (84, 0, 75)), ("Bird_Front", (-0.35, -0.7, 0.35), (78, 0, -26))):
        cam.location = loc
        cam.rotation_euler = tuple(math.radians(a) for a in rot)
        sc.render.filepath = os.path.join(r"c:\Users\furst\code\last-ember\Screenshots\Models", name + ".png")
        bpy.ops.render.render(write_still=True)
    # flap test: wings up
    for ob in parts:
        if ob.name == "Wing_L": ob.rotation_euler = (0, math.radians(-35), 0)
        if ob.name == "Wing_R": ob.rotation_euler = (0, math.radians(35), 0)
    cam.location, cam.rotation_euler = (-0.1, -0.9, 0.3), tuple(math.radians(a) for a in (82, 0, -6))
    sc.render.filepath = os.path.join(r"c:\Users\furst\code\last-ember\Screenshots\Models", "Bird_Wings.png")
    bpy.ops.render.render(write_still=True)
except Exception:
    traceback.print_exc()
