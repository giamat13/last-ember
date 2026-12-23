"""Grass and wild plants out of scanned ones (Poly Haven, CC0).

blender -b -Y --python Blender/tools/le_meadow.py -- shots [names]      photographs strips of real tufts standing close together
python -I Tools/make_twig_textures.py Tools/dev/gfx Assets/_Game/Art/Textures/Plants plants     packs the pictures
blender -b -Y --python Blender/tools/le_meadow.py -- models check     patches of bent cards with those pictures, and the light
                                                                versions of the scans -> Art/Models/Plants/SM_*.fbx, and a check picture
Vertex colour: r = sky light that gets in, g = how far up (the wind moves the top), b = a number that differs per card.
"""
import bpy, sys, os, math, json
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import le_trees as T

WORK = T.WORK + "/tex/plants"
TEX = T.ROOT + "/Assets/_Game/Art/Textures/Plants"
SIZE = 2048

# strips: width and height in metres, pixels per metre, then what stands in them: scan, how many, smallest and biggest size, share of dry ones
G1, G2 = "grass_medium_01_", "grass_medium_02_"
STRIPS = {
    "meadow_a": (0.64, 0.34, 1590, [(G1 + "mid_a_LOD0", 5, 0.9, 1.25, 0.1), (G1 + "mid_b_LOD0", 5, 0.9, 1.3, 0.1), (G2 + "e", 3, 0.6, 0.8, 0.2),
                                    (G2 + "d", 4, 0.7, 1.0, 0.3), (G1 + "large_b_LOD0", 4, 0.8, 1.1, 0.0), (G1 + "tall_c_LOD0", 2, 0.8, 1.1, 0.4)]),
    "meadow_b": (0.64, 0.34, 1590, [(G1 + "mid_c_LOD0", 7, 1.0, 1.4, 0.1), (G2 + "c", 5, 0.8, 1.2, 0.2), (G2 + "e", 2, 0.6, 0.8, 0.0),
                                    (G1 + "large_a_LOD0", 3, 0.9, 1.1, 0.0), (G1 + "large_c_LOD0", 3, 0.8, 1.1, 0.0), (G1 + "tall_b_LOD0", 3, 0.7, 1.05, 0.5)]),
    "turf_a": (0.32, 0.195, 1580, [(G1 + "large_a_LOD0", 2, 0.75, 0.85, 0.0), (G1 + "small_a_LOD0", 4, 0.8, 1.2, 0.3), (G2 + "a", 4, 0.8, 1.1, 0.4), (G1 + "mid_a_LOD0", 1, 0.7, 0.8, 0.0)]),
    "turf_b": (0.32, 0.195, 1580, [(G1 + "large_b_LOD0", 2, 0.8, 0.95, 0.0), (G1 + "small_b_LOD0", 4, 0.9, 1.3, 0.2), (G2 + "b", 3, 0.7, 0.9, 0.4), (G1 + "mid_b_LOD0", 1, 0.7, 0.8, 0.0)]),
    "turf_c": (0.32, 0.195, 1580, [(G1 + "large_c_LOD0", 2, 0.8, 0.95, 0.0), (G2 + "a", 4, 0.9, 1.2, 0.5), (G1 + "mid_c_LOD0", 3, 0.7, 0.9, 0.0)]),
    "turf_d": (0.32, 0.195, 1580, [(G2 + "d", 2, 0.65, 0.75, 0.2), (G1 + "small_a_LOD0", 5, 0.8, 1.1, 0.0), (G2 + "b", 4, 0.6, 0.9, 0.3)]),
    "steppe": (0.64, 0.60, 1590, [(G1 + "tall_a_LOD0", 6, 1.1, 1.8, 0.5), (G1 + "tall_b_LOD0", 6, 1.1, 1.9, 0.5), (G1 + "tall_c_LOD0", 5, 1.1, 2.0, 0.5),
                                  (G1 + "mid_a_LOD0", 5, 1.2, 1.5, 0.3), (G1 + "mid_b_LOD0", 5, 1.2, 1.6, 0.3), (G2 + "e", 4, 0.9, 1.2, 0.4)]),
    "sedge": (0.38, 0.50, 1200, [(G2 + "e", 5, 0.95, 1.2, 0.25), (G2 + "c", 3, 1.2, 1.6, 0.3), (G1 + "tall_b_LOD0", 2, 1.2, 1.6, 0.6)]),
    "shrub_a": (0.29, 0.33, 950, [("shrub_04_d_LOD0", 1, 1.12, 1.12, 0), ("shrub_04_b_LOD0", 1, 1.0, 1.0, 0)]),
    "shrub_b": (0.29, 0.33, 950, [("shrub_04_c_LOD0", 1, 1.1, 1.1, 0), ("shrub_04_a_LOD0", 2, 1.0, 1.2, 0)]),
}
# plants kept as models; the pictures of their four scans share one sheet
SCANS = ["fern_02", "weed_plant_02", "dandelion_01", "celandine_01"]


def load_scan(folder):
    path = f"{T.SCANS}/{folder}/{folder}.blend"
    with bpy.data.libraries.load(path, link=False) as (src, dst):
        dst.objects = [n for n in src.objects if "geonodes" not in n and "geometry" not in n and not n.endswith("_geo")]
    return {o.name: o for o in dst.objects if o is not None and o.type == "MESH"}


def plain(folder, dry=False):
    """A material with nothing but the scan's colour and coverage, ready for le_trees.glow."""
    m = bpy.data.materials.new(folder + ("_dry" if dry else ""))
    m.use_nodes = True
    d = f"{T.SCANS}/{folder}/textures/"
    diff = next(f for f in os.listdir(d) if (f"{folder}_dry_diff" if dry else f"{folder}_diff") in f)
    for file, kind in ((diff, "diff"), (f"{folder}_alpha_1k.png", "alpha")):
        n = m.node_tree.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(d + file, check_existing=True)
        if kind == "alpha":
            n.image.colorspace_settings.name = "Non-Color"
    return m


def lay_out():
    """Corner of every strip on the sheet: tall ones first, each in the first row with room for it."""
    rows, at = [], {}                               # a row: y, height, next free x
    for name, (w, h, ppm, _) in sorted(STRIPS.items(), key=lambda s: -s[1][1] * s[1][2]):
        pw, ph = round(w * ppm), round(h * ppm)
        row = next((r for r in rows if r[2] + pw + 2 <= SIZE), None)
        if row is None:
            rows.append([rows[-1][0] + rows[-1][1] + 6 if rows else 4, ph, 4])
            row = rows[-1]
        assert row[0] + ph + 2 <= SIZE, (name, rows)
        at[name] = (row[2], row[0], pw, ph)
        row[2] += pw + 4
    return at


def shoot(only):
    import le_blend as L
    L.reset_scene()
    os.makedirs(WORK, exist_ok=True)
    objects = {}
    for f in ("grass_medium_01", "grass_medium_02", "shrub_04"):
        objects.update(load_scan(f))
    mats = {f: (plain(f), plain(f, True) if f.startswith("grass") else None) for f in ("grass_medium_01", "grass_medium_02", "shrub_04")}
    sc, cam = T.twig_scene()
    sc.cycles.samples = 24; sc.cycles.use_denoising = False
    at = lay_out()
    for k, (name, (w, h, ppm, parts)) in enumerate(STRIPS.items()):
        if only and name not in only:
            continue
        rng = np.random.default_rng(50 + k)
        made = []
        for source, count, s0, s1, dry in parts:
            src = objects[source]
            folder = next(f for f in mats if source.startswith(f))
            co = np.empty(len(src.data.vertices) * 3, "f"); src.data.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
            wide, tall = np.percentile(np.hypot(co[:, 0], co[:, 1]), 97), co[:, 2].max()
            for i in range(count):
                s = min(rng.uniform(s0, s1), (h - 0.012) / tall)
                room = max(w / 2 - wide * s, 0.0)
                x = room * (rng.uniform(-1, 1) if count < 3 else np.clip((i + rng.uniform(0.1, 0.9)) / count * 2 - 1, -1, 1))
                s *= 1 - 0.22 * abs(x / (w / 2)) ** 1.5
                o = bpy.data.objects.new("p", src.data.copy())
                o.data.materials.clear(); o.data.materials.append(mats[folder][1 if rng.random() < dry else 0])
                o.location = (x, rng.uniform(-0.05, 0.05), -0.006); o.scale = (s, s, s); o.rotation_euler = (0, 0, rng.uniform(0, 6.28))
                leaf = o.data.color_attributes.new("leaf", "FLOAT_COLOR", "POINT")
                value = rng.uniform(0.3, 0.9) if folder == "shrub_04" else 0.0
                leaf.data.foreach_set("color", np.tile((value, value, value, 1), len(co)).astype("f"))
                sc.collection.objects.link(o); made.append(o)
        sc.render.resolution_x, sc.render.resolution_y = at[name][2] * 2, at[name][3] * 2
        cam.data.ortho_scale = max(w, h)
        cam.location, cam.rotation_euler = (0, -5, h / 2), (math.pi / 2, 0, 0)
        for mode in ("color", "normal", "leaf", "open"):
            for pair in mats.values():
                for m in pair:
                    if m:
                        T.glow(m, mode)
            sc.view_settings.view_transform = "Standard" if mode == "color" else "Raw"
            if mode == "open":
                sc.render.engine = "CYCLES"
            else:
                T.engine(sc)
            sc.render.filepath = f"{WORK}/{name}_{mode}.png"
            bpy.ops.render.render(write_still=True)
        for o in made:
            bpy.data.objects.remove(o)
    # normal maps of the scans that stay models: Blender reads the exr files, Python does not
    T.engine(sc)
    for f in SCANS:
        d = f"{T.SCANS}/{f}/textures/"
        file = next(q for q in os.listdir(d) if "nor_gl" in q)
        img = bpy.data.images.load(d + file); img.colorspace_settings.name = "Non-Color"
        n = img.size[0] * img.size[1]
        px = np.empty(n * 4, "f"); img.pixels.foreach_get(px)
        out = bpy.data.images.new("n", *img.size, alpha=False); out.colorspace_settings.name = "Non-Color"
        out.pixels.foreach_set(px); out.filepath_raw = f"{WORK}/{f}_normal.png"; out.file_format = "PNG"; out.save()
    json.dump({"size": SIZE, "at": at, "scans": SCANS}, open(f"{WORK}/sheet.json", "w"))


# ---------------------------------------------------------------- patches

def card(mesh, picture, at, rng, x, y, yaw, size, lean, top, bow=0.06, rows=2):
    """A strip of grass: two squares wide and one or two high, bowed like a piece of paper and leaning over at the top. top = tallest point of the patch."""
    w, h, ppm, _ = STRIPS[picture]
    px, py, pw, ph = at[picture]
    side, out = np.array((math.cos(yaw), math.sin(yaw), 0)), np.array((-math.sin(yaw), math.cos(yaw), 0))
    flip, luck = rng.random() < 0.5, rng.random()
    v, n, uv, c = [], [], [], []
    for j in range(rows + 1):
        for i in range(3):
            a, b = i / 2, j / rows
            p = np.array((x, y, 0.0)) + side * ((a - 0.5) * w * size) + out * (bow * w * size * (1 - (2 * a - 1) ** 2) + lean * h * size * b * b)
            p[2] = h * size * b * math.sqrt(max(1 - (lean * b) ** 2, 0.25)) - 0.02
            v.append(p)
            n.append(np.array((0, 0, 1.0)) + out * 0.45 + side * (a - 0.5) * 0.5)
            u = 1 - a if flip else a
            uv.append(((px + 0.5 + u * (pw - 1)) / SIZE, 1 - (py + ph - 0.5 - b * (ph - 1)) / SIZE))
            c.append((0.30 + 0.70 * min(1.0, (p[2] + 0.02) / 0.22) ** 0.8, np.clip(p[2] / top, 0, 1), luck, 1))
    t = []
    for j in range(rows):
        for i in range(2):
            q = j * 3 + i
            t += [(q, q + 1, q + 4), (q, q + 4, q + 3)]
    mesh.add(np.array(v), np.array(n), np.array(uv), np.array(c), t, 0)


# name: radius of the patch, then cards: picture, how many, smallest and biggest size, how far they lean
TURF = ("turf_a", "turf_b", "turf_c", "turf_d")
PATCHES = {
    "Meadow": (0.48, [("meadow_a", 3, 0.7, 1.15, 0.4), ("meadow_b", 3, 0.7, 1.15, 0.4), (TURF, 5, 1.1, 1.5, 0.7)]),
    "Steppe": (0.48, [("steppe", 3, 0.6, 1.1, 0.25), ("meadow_a", 3, 0.8, 1.1, 0.35), (TURF, 5, 1.1, 1.5, 0.7)]),
    "Forest": (0.52, [(TURF, 7, 1.0, 1.4, 0.7), ("meadow_b", 2, 0.6, 0.9, 0.4)]),
    "Tundra": (0.50, [(TURF, 8, 0.9, 1.3, 0.7), ("shrub_a", 1, 0.5, 0.7, 0.4), ("shrub_b", 1, 0.5, 0.7, 0.4)]),
}


def ring(rng, count, radius):
    """Points spread evenly over a disc (sunflower), a little out of place."""
    for i in range(count):
        r, a = radius * math.sqrt((i + 0.5) / count), i * 2.39996 + rng.uniform(-0.4, 0.4)
        yield r * math.cos(a), r * math.sin(a), a


def patches(at):
    mat = T.show_material(TEX + "/T_Meadow_Color.png", True)
    objs = []
    for k, (name, (radius, parts)) in enumerate(PATCHES.items()):
        rng, mesh = np.random.default_rng(70 + k), T.Mesh()
        cards = [(p if isinstance(p, str) else p[i % len(p)], s0, s1, lean) for p, count, s0, s1, lean in parts for i in range(count)]
        cards = [cards[i] for i in rng.permutation(len(cards))]
        top = max(STRIPS[c[0]][1] * c[2] for c in cards)
        for (p, s0, s1, lean), (x, y, a) in zip(cards, ring(rng, len(cards), radius)):
            # half of them along the edge of the patch, half across, never two the same way
            low = p.startswith("turf")
            card(mesh, p, at, rng, x, y, a - math.pi / 2 + rng.uniform(-0.8, 0.8), rng.uniform(s0, s1), lean * rng.uniform(0.35, 1), top, rng.uniform(-0.06, 0.1), 1 if low else 2)
        objs.append(mesh.object(f"SM_Grass_{name}", [mat]))
    # sedge: three tussocks of crossed cards
    rng, mesh = np.random.default_rng(80), T.Mesh()
    for x, y, a in ring(rng, 3, 0.34):
        for q in range(3):
            yaw = a + q * math.pi / 3 + rng.uniform(-0.2, 0.2)
            card(mesh, "sedge", at, rng, x + rng.uniform(-0.03, 0.03), y + rng.uniform(-0.03, 0.03), yaw, rng.uniform(0.8, 1.2), rng.uniform(-0.15, 0.15), 0.6, 0.04)
    objs.append(mesh.object("SM_Grass_Sedge", [mat]))
    # dwarf willow and bilberry: a few twiggy bushes close together
    rng, mesh = np.random.default_rng(81), T.Mesh()
    for x, y, a in ring(rng, 4, 0.30):
        for q in range(2):
            card(mesh, "shrub_a" if (q + int(x > 0)) % 2 else "shrub_b", at, rng, x, y, a + q * 1.5 + rng.uniform(-0.3, 0.3), rng.uniform(0.9, 1.35), rng.uniform(-0.2, 0.2), 0.45, 0.05)
    objs.append(mesh.object("SM_Plant_Shrub", [mat]))
    return objs


def light_scan(mesh, src, quadrant, faces, at=(0, 0), yaw=0.0, size=1.0):
    """Adds a scan with at most so many triangles; its picture is one quarter of the sheet, or all of it (None)."""
    o = src.copy(); o.data = src.data.copy(); o.modifiers.clear()
    bpy.context.scene.collection.objects.link(o)
    o.modifiers.new("t", "TRIANGULATE")
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    if len(me.polygons) > faces:
        d = o.modifiers.new("d", "DECIMATE"); d.ratio = faces / len(me.polygons)
        bpy.context.view_layer.update()
        me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    co, li, ls, lt, _, uv = T.arrays(me)
    n = np.empty(len(me.loops) * 3, "f"); me.corner_normals.foreach_get("vector", n); n = n.reshape(-1, 3)
    # one vertex per corner that differs in picture or direction
    key = np.concatenate((li[:, None], np.round(uv * 4096), np.round(n * 20)), 1)
    _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
    c, s = math.cos(yaw), math.sin(yaw); turn = np.array(((c, s, 0), (-s, c, 0), (0, 0, 1.0)))
    p = co[li[first]] * size @ turn
    nn = n[first] @ turn
    reach = np.hypot(p[:, 0], p[:, 1]); top = max(p[:, 2].max(), 0.05)
    u = np.mod(uv[first], 1.0) if uv.max() > 1.001 or uv.min() < -0.001 else uv[first]
    qx, qy = (quadrant or 0) % 2, (quadrant or 0) // 2
    sheet = u if quadrant is None else np.stack(((u[:, 0] + qx) / 2, (u[:, 1] + 1 - qy) / 2), 1)
    col = np.stack((np.clip(0.35 + 0.65 * (p[:, 2] / top * 0.6 + reach / max(reach.max(), 0.05) * 0.6), 0.3, 1), np.clip(p[:, 2] / top, 0, 1) * 0.6,
                    np.full(len(p), 0.5), np.ones(len(p))), 1)
    tri = np.asarray(back).reshape(-1)[np.arange(len(li)).reshape(-1, 3)]
    mesh.add(p + (at[0], at[1], -0.005), nn, sheet, col, tri, 0)
    bpy.data.objects.remove(o)


def plants():
    mat = T.show_material(TEX + "/T_Herbs_Color.png", True)
    got = {}
    for f in SCANS:
        got.update(load_scan(f))
    objs = []
    for name, src, faces, size in (("Fern_A", "fern_02_b", 620, 0.95), ("Fern_B", "fern_02_d", 380, 1.0)):
        mesh = T.Mesh(); light_scan(mesh, got[src], 0, faces, size=size)
        objs.append(mesh.object("SM_Plant_" + name, [mat]))
    mesh = T.Mesh()
    light_scan(mesh, got["dandelion_01_a_LOD3"], 2, 200, (0.16, 0.10), 0.4, 1.0)
    light_scan(mesh, got["weed_plant_02_a_LOD3"], 1, 130, (-0.17, 0.05), 2.0, 1.0)
    light_scan(mesh, got["celandine_01_e_LOD0"], 3, 170, (0.02, -0.18), 4.0, 0.9)
    objs.append(mesh.object("SM_Plant_Herbs", [mat]))
    return objs


def check(objs):
    """A small field of every kind, from standing height."""
    sc = bpy.context.scene
    T.engine(sc); sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.42, 0.55, 0.75, 1); bg.inputs[1].default_value = 0.9
    sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); sun.data.energy = 3.5; sun.rotation_euler = (0.9, 0.2, 0.7)
    sc.collection.objects.link(sun)
    bpy.ops.mesh.primitive_plane_add(size=60)
    ground = bpy.data.materials.new("ground"); ground.use_nodes = True
    next(n for n in ground.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.13, 0.135, 0.05, 1)
    bpy.context.object.data.materials.append(ground)
    cam = T.camera(sc, fov=50); cam.location = (0, -1.2, 1.5); cam.rotation_euler = (math.radians(66), 0, 0)
    sc.render.resolution_x, sc.render.resolution_y = 640, 480
    for o in objs:
        o.hide_render = True
    for o in objs:
        rng = np.random.default_rng(1); made = []
        sparse = o.name.startswith("SM_Plant")
        for i in range(24 if sparse else 330):
            q = bpy.data.objects.new("q", o.data); x = rng.uniform(-7, 7); y = rng.uniform(-0.6, 11)
            s = rng.uniform(0.8, 1.2); q.location = (x, y, 0); q.scale = (s, s, s); q.rotation_euler = (0, 0, rng.uniform(0, 6.28))
            sc.collection.objects.link(q); made.append(q)
        sc.render.filepath = f"{T.WORK}/shots/{o.name}.png"
        bpy.ops.render.render(write_still=True)
        for q in made:
            bpy.data.objects.remove(q)


if __name__ == "__main__":
    what = sys.argv[sys.argv.index("--") + 1:]
    if "shots" in what:
        shoot([w for w in what if w in STRIPS])
    if "models" in what:
        import le_blend as L
        L.reset_scene()
        objs = patches(json.load(open(f"{WORK}/sheet.json"))["at"]) + plants()
        for o in objs:
            print(f"{o.name}: triangles {len(o.data.polygons)}, vertices {len(o.data.vertices)}, size {tuple(round(d, 2) for d in o.dimensions)}")
            L.export_fbx([o], f"Plants/{o.name}.fbx", "LINEAR")
        if "check" in what:
            check(objs)
