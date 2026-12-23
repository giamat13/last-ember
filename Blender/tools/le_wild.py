"""Plants one can gather, with the photographed leaves of Tools/make_leaf_textures.py and Tools/make_twig_textures.py.

blender -b -Y --python Blender/tools/le_wild.py -- hazel | trees | grass | nettle [check]
hazel  -> Plants/Fruit/SM_Shrub_Hazel.fbx (3 LODs + _Fruit) and T_Fruit_Hazel        trees -> the fruit trees again, for their far pictures
grass  -> Plants/SM_TallGrass.fbx (3 LODs + _Stubble)                                nettle -> Plants/SM_Nettle.fbx (3 LODs) and T_Nettle_*
"""
import bpy, sys, os, math, json
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import le_blend as L
import le_trees as T
import le_meadow as M

PLANTS = T.ROOT + "/Assets/_Game/Art/Textures/Plants"
WHAT = sys.argv[sys.argv.index("--") + 1:]


def old_tools():
    """le_fruit.py and what it needs, in one namespace as they expect."""
    g = {"__name__": "le_old", "__file__": HERE + "/le_all.py"}
    for f in ("le_blend.py", "le_rocks.py", "le_plants.py", "le_props.py", "le_items.py", "le_fruit.py"):
        exec(compile(open(f"{HERE}/{f}", encoding="utf-8-sig").read(), f, "exec"), g)
    return g


def leaves(g, kind):
    """The new twig picture as the foliage material of le_fruit."""
    m = T.show_material(f"{PLANTS}/T_Foliage_{kind}_Color.png", True)
    # no light in the vertex colours here
    p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    img = next(n for n in m.node_tree.nodes if n.type == "TEX_IMAGE")
    m.node_tree.links.new(img.outputs[0], p.inputs["Base Color"])
    m.name = "M_Foliage_" + kind


def hazel(g):
    leaves(g, "Hazel")
    g["BARKS"]["Hazel"] = lambda n: g["_bark_smooth"](n, [(0.3, (0.10, 0.075, 0.055)), (0.6, (0.15, 0.12, 0.09)), (0.85, (0.21, 0.175, 0.135))], (0.30, 0.24, 0.17), 30.0, 0.5)
    #                 stems height spread arch     branches sub_len     card  step  fruits radius           stalk          seg/rings
    g["SHRUB_KINDS"]["Hazel"] = g["ShrubKind"](13, 2.9, 0.5, (86, 58), (5, 8), (0.45, 0.9), 3.1, 0.13, 34, (0.0085, 0.0095), (0.01, 0.02), (8, 6), stem_r=0.017, lods=3)
    g["SHAPES"]["Hazel"] = lambda x, y, z: g["Vector"]((x, y, z * (1.0 if z < 0 else 1.15)))
    size = 256
    rng = np.random.default_rng(6)
    u, v = (np.arange(size)[None, :] + 0.5) / size * np.ones((size, 1)), (np.arange(size)[:, None] + 0.5) / size * np.ones((1, size))
    streak, n = g["_smooth"](rng, size, 3.0, (4.0, 0.25)), g["_smooth"](rng, size, 2.0)
    shell = np.array((0.50, 0.31, 0.15)) * (0.7 + 0.6 * streak)[..., None]
    husk = np.array((0.45, 0.50, 0.24)) * (0.75 + 0.5 * n)[..., None]
    edge = 0.42 + 0.10 * np.sin(u * math.tau * 5) + 0.06 * np.sin(u * math.tau * 11 + 1)           # the ragged leafy cup around the nut
    colour = np.where((v > edge)[..., None], husk, shell * np.where(np.abs(v - edge) < 0.03, 0.6, 1.0)[..., None])
    img = g["new_image"]("T_Fruit_Hazel_BaseColor", size, alpha=True)
    img.pixels.foreach_set(np.dstack((colour, np.full((size, size), 0.35))).astype(np.float32).ravel())
    g["save_png"](img, img.name); g["baked_material"]("M_Fruit_Hazel", img)
    print("hazel", g["build_fruit_shrub"]("Hazel"))


def trees(g):
    for kind in g["TREE_LIST"]:
        leaves(g, kind)
        print(kind, g["build_fruit_tree"](kind))


def tall_grass():
    """A tuft one cannot miss: knee-high steppe grass, and short stubble that stays after cutting."""
    at = json.load(open(f"{M.WORK}/sheet.json"))["at"]
    mat = T.show_material(M.TEX + "/T_Meadow_Color.png", True)
    objs = []
    for lod, count in enumerate((12, 7, 4)):
        rng, mesh = np.random.default_rng(90), T.Mesh()
        for i, (x, y, a) in enumerate(M.ring(rng, 12, 0.34)):
            size, lean, bow, turn = rng.uniform(1.05, 1.6) * (1 - 0.25 * (i / 12)), rng.uniform(0.1, 0.45), rng.uniform(-0.06, 0.1), rng.uniform(-0.7, 0.7)
            if i % 12 < count:
                M.card(mesh, "steppe", at, rng, x, y, a - math.pi / 2 + turn, size * (1, 1.1, 1.25)[lod], lean, 0.95, bow, 2)
        objs.append(mesh.object(f"SM_TallGrass_LOD{lod}", [mat]))
    rng, mesh = np.random.default_rng(91), T.Mesh()
    for i, (x, y, a) in enumerate(M.ring(rng, 7, 0.30)):
        M.card(mesh, M.TURF[i % 4], at, rng, x, y, a - math.pi / 2 + rng.uniform(-0.8, 0.8), rng.uniform(0.75, 1.0), rng.uniform(0.0, 0.4), 0.95, 0.05, 1)
    objs.append(mesh.object("SM_TallGrass_Stubble", [mat]))
    for o in objs:
        print(o.name, len(o.data.polygons), tuple(round(d, 2) for d in o.dimensions))
    L.export_fbx(objs, "Plants/SM_TallGrass.fbx", "LINEAR")
    return objs


def nettle():
    """The scan, light enough to stand in patches."""
    got = M.load_scan("nettle_plant")
    print({n: len(o.data.polygons) for n, o in got.items()}, {n: tuple(round(d, 2) for d in o.dimensions) for n, o in got.items()})
    d = f"{T.SCANS}/nettle_plant/textures/"
    img = bpy.data.images.load(d + "nettle_plant_nor_gl_1k.exr"); img.colorspace_settings.name = "Non-Color"
    n = img.size[0]; px = np.empty(n * n * 4, "f"); img.pixels.foreach_get(px); normal = px.reshape(n, n, 4)[..., :3]
    def read(f, raw):
        i = bpy.data.images.load(d + f)
        if raw: i.colorspace_settings.name = "Non-Color"
        q = np.empty(n * n * 4, "f"); i.pixels.foreach_get(q); return q.reshape(n, n, 4)
    alpha = read("nettle_plant_alpha_1k.png", True)[..., 0]
    colour = read("nettle_plant_diff_1k.jpg", True)[..., :3]
    for name, c, a in (("Color", colour, alpha), ("Shape", np.dstack((normal[..., :2], np.full((n, n), 0.0))), np.ones((n, n)))):
        out = bpy.data.images.new("o" + name, n, n, alpha=True); out.colorspace_settings.name = "Non-Color"
        out.alpha_mode = "CHANNEL_PACKED"
        out.pixels.foreach_set(np.dstack((c, a)).astype("f").ravel()); out.filepath_raw = f"{PLANTS}/T_Nettle_{name}.png"; out.file_format = "PNG"; out.save()
    mat = T.show_material(PLANTS + "/T_Nettle_Color.png", True)
    pool = sorted((n for n in got if "tall" in n and "LOD0" in n), key=str) or sorted(got)
    objs = []
    for lod, faces in enumerate((800, 260, 80)):
        rng, mesh = np.random.default_rng(95), T.Mesh()
        for i, (x, y, a) in enumerate(M.ring(rng, 6, 0.36)):
            M.light_scan(mesh, got[pool[i % len(pool)]], None, faces, (x, y), rng.uniform(0, 6.28), rng.uniform(2.9, 4.2))    # the scan is a 0.2 m seedling; grown ones look the same
        objs.append(mesh.object(f"SM_Nettle_LOD{lod}", [mat]))
        print(objs[-1].name, len(objs[-1].data.polygons), tuple(round(d, 2) for d in objs[-1].dimensions))
    L.export_fbx(objs, "Plants/SM_Nettle.fbx", "LINEAR")
    return objs


def look(objs, file):
    """The models side by side in daylight."""
    sc = bpy.context.scene
    T.engine(sc); sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[0].default_value = (0.42, 0.55, 0.75, 1); bg.inputs[1].default_value = 0.9
    sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); sun.data.energy = 3.5; sun.rotation_euler = (0.9, 0.2, 0.7); sc.collection.objects.link(sun)
    for o in sc.objects:
        if o.type == "MESH": o.hide_render = o not in objs
    x = 0.0
    for o in objs:
        o.hide_set(False); o.location.x = x + o.dimensions.x / 2; x += o.dimensions.x * 1.1
    tall = max(o.dimensions.z for o in objs)
    cam = T.camera(sc, fov=40); far = max(x * 0.75, tall * 1.6)
    cam.location, cam.rotation_euler = (x / 2, -far * 1.05, tall * 0.8), (math.radians(82), 0, 0)
    sc.render.resolution_x, sc.render.resolution_y = 1200, 700
    sc.render.filepath = f"{T.WORK}/shots/{file}.png"; bpy.ops.render.render(write_still=True)


L.reset_scene()
if "hazel" in WHAT or "trees" in WHAT:
    g = old_tools()
    (hazel if "hazel" in WHAT else trees)(g)
    if "check" in WHAT:
        names = ["SM_Shrub_Hazel_LOD0", "SM_Shrub_Hazel_LOD2", "SM_Shrub_Hazel_Fruit"] if "hazel" in WHAT else [f"SM_FruitTree_{k}_LOD0" for k in g["TREE_LIST"]]
        look([bpy.data.objects[n] for n in names], WHAT[0])
elif WHAT:
    objs = (tall_grass if "grass" in WHAT else nettle)()
    if "check" in WHAT:
        look(objs, WHAT[0])
