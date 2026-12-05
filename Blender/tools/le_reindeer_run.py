import os, math, traceback
T = r"c:\Users\furst\code\last-ember\Blender\tools"
exec(open(os.path.join(T, "le_all.py"), encoding="utf-8-sig").read(), globals())
try:
    if os.environ.get("LE_SKIP_ITEMS") != "1":
      print("ITEMS", build_items(["antler", "bone_awl", "bone_needle", "antler_pick"]))
      item_sheet([("SM_Item_Antler", None, 1.6, 30), ("SM_Item_BoneAwl", None, 1.8, 30), ("SM_Item_BoneNeedle", None, 2.2, 30),
                ("SM_Item_AntlerPick", None, 1.5, 30)], os.path.join(r"c:\Users\furst\code\last-ember\Screenshots\Models", "AntlerTools.png"), cols=2)
    parts, path, n = make_animal("reindeer")
    print("REINDEERRESULT", path, n)
    piv = dict((pn, pv) for pn, (pv, *_) in reindeer_parts().items())
    for ob in parts:
        ob.location = U2B(piv[ob.name])
        ob.hide_render = False
    stage(ground=True, size=8.0)
    sc = bpy.context.scene
    cam = link(bpy.data.objects.new("LE_ReindeerCam", bpy.data.cameras.new("LE_ReindeerCam")))
    cam.data.lens = 50
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 1400, 900
    sc.cycles.samples = 48
    for name, loc, rot in (("Reindeer_Side", (5.0, -3.1, 1.5), (82, 0, 58)), ("Reindeer_Front", (-1.6, -3.8, 1.4), (82, 0, -24))):
        cam.location = loc
        cam.rotation_euler = tuple(math.radians(a) for a in rot)
        sc.render.filepath = os.path.join(r"c:\Users\furst\code\last-ember\Screenshots\Models", name + ".png")
        bpy.ops.render.render(write_still=True)
except Exception:
    traceback.print_exc()
