"""Gives the hand-painted (procedural) game models real photo surfaces: same mesh, same UVs, same texture files, no cost in the game.
Every loose part of the model gets a scan from the library (le_photo.py), laid along the part's own length, so wood grain runs
along the stick and hair along the hide. The old picture keeps its say in the broad colours (soot, stains, shading).

blender -b -Y --python Blender/tools/le_rebake.py -- <parts|bake|look> <job> [job...]
The old pictures are kept in Blender/bakes/base, so a job can be run again and again."""
import json, math, os, shutil, sys
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
exec(open(os.path.join(HERE, "le_all.py")).read(), globals())
exec(open(os.path.join(HERE, "le_photo.py")).read(), globals())
REPO = os.path.dirname(os.path.dirname(HERE))
BASE = os.path.join(BAKE_DIR, "base")
JOBS = json.load(open(os.path.join(HERE, "le_rebake.json"), encoding="utf-8"))
LIB = _lib_rows()


def _old(name, kind):
    """The picture before the first re-bake."""
    f = "T_%s_%s.png" % (name, kind); keep = os.path.join(BASE, f); game = os.path.join(TEX_DIR, f)
    os.makedirs(BASE, exist_ok=True)
    if not os.path.exists(keep):
        if not os.path.exists(game):
            return None
        shutil.copyfile(game, keep)
    im = bpy.data.images.load(keep)
    if kind != "BaseColor":
        im.colorspace_settings.name = 'Non-Color'
    return im


def _pixels(im):
    a = np.empty(im.size[0] * im.size[1] * 4, np.float32); im.pixels.foreach_get(a)
    return a.reshape(im.size[1], im.size[0], 4)


def _load(job):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(MODEL_DIR, job["fbx"]))
    obs = [o for o in bpy.data.objects if o not in before]
    want = job.get("object")
    ob = next(o for o in obs if o.type == 'MESH' and (want is None or o.name == want or o.name.endswith(want)))
    ob.data = ob.data.copy(); ob.data.transform(ob.matrix_world); ob.parent = None; ob.matrix_world = Matrix(); ob.modifiers.clear()
    for o in obs:
        if o is not ob:
            bpy.data.objects.remove(o)
    return ob


def _parts(ob, old):
    """Loose parts (joined at equal positions): id per vertex, and for each its size, axes and mean old colour."""
    me = ob.data; n = len(me.vertices)
    co = np.empty(n * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    _, weld = np.unique(np.round(co, 5), axis=0, return_inverse=True); weld = weld.ravel()
    root = np.arange(weld.max() + 1)
    e = np.empty(len(me.edges) * 2, np.int32); me.edges.foreach_get("vertices", e); e = weld[e.reshape(-1, 2)]
    while True:                                                    # spread the smallest number along the edges
        m = np.minimum(root[e[:, 0]], root[e[:, 1]]); r2 = root.copy()
        np.minimum.at(r2, e[:, 0], m); np.minimum.at(r2, e[:, 1], m); r2 = r2[r2]
        if (r2 == root).all():
            break
        root = r2
    _, part = np.unique(root[weld], return_inverse=True); part = part.ravel()
    lv = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", lv)
    uv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers.active.data.foreach_get("uv", uv); uv = uv.reshape(-1, 2) % 1.0
    px = _pixels(old); H, W = px.shape[:2]
    c = px[np.minimum((uv[:, 1] * H).astype(int), H - 1), np.minimum((uv[:, 0] * W).astype(int), W - 1), :3]
    out = []
    for p in range(part.max() + 1):
        s = part == p; q = co[s]; mid = (q.min(0) + q.max(0)) / 2
        w, v = np.linalg.eigh(np.cov((q - q.mean(0)).T) + np.eye(3) * 1e-12)
        ax = v[:, ::-1]                                             # longest first
        ext = np.ptp((q - mid) @ ax, axis=0)
        out.append(dict(id=p, n=int(s.sum()), mid=mid, ax=ax, ext=ext, col=c[s[lv]].mean(0) if s[lv].any() else np.zeros(3)))
    return part, co, out


def _pick(job, p):
    """The first rule that fits this part."""
    for r in job["rules"]:
        ok = True
        if "near" in r:                                            # sRGB colour the old part is closest to, among all rules with one
            best = min((x for x in job["rules"] if "near" in x), key=lambda x: np.abs(np.array(x["near"]) / 255.0 - p["col"]).sum())
            ok = best is r
        if "min" in r: ok &= bool((p["mid"] >= np.array(r["min"])).all())
        if "max" in r: ok &= bool((p["mid"] <= np.array(r["max"])).all())
        if "longer" in r: ok &= p["ext"][0] >= r["longer"]
        if "shorter" in r: ok &= p["ext"][0] < r["shorter"]
        if ok:
            return r
    raise SystemExit("no rule fits part %d" % p["id"])


# how each scan behaves: relief depth (mm), roughness range, how much of the old broad colour stays
KIND = {"wood_bare": (0.9, .62, .9, .7), "wood_dark": (0.6, .55, .85, .7), "wood_cut": (0.25, .7, .9, .6), "bark_stick": (0.7, .7, .95, .7),
        "bark_spruce": (3.0, .8, 1, .5), "bark_birch": (0.4, .55, .8, .3), "bark_oak": (4.0, .8, 1, .5), "flint": (0.25, .25, .5, .7),
        "stone_grey": (0.9, .55, .9, .6), "stone_warm": (0.8, .7, .95, .6), "stone_cave": (6.0, .7, .95, .6), "bone": (0.15, .35, .6, .7),
        "leather_brown": (0.35, .55, .8, .75), "leather_pale": (0.3, .6, .85, .8), "fibre": (0.5, .75, .95, .6), "wicker": (1.0, .6, .85, .5),
        "straw": (1.2, .75, .95, .5), "charcoal": (1.4, .75, 1, .85), "clay": (1.0, .45, .85, .6), "dry_mud": (1.0, .8, 1, .6), "moss": (2.0, .85, 1, .4),
        "fur": (2.0, .85, 1, .8), "ice": (0.5, .05, .3, .3), "snow": (1.0, .5, .8, .5)}


def _material(rule, old, oldn, blur):
    m, nt, bsdf = node_mat("M_re_" + rule["kind"])
    kind = rule["kind"]; deep, r0, r1, keep = KIND[kind]; keep = rule.get("keep", keep * 0.5); row = LIB[kind]
    tile = rule.get("tile", float(row["tile_m"].split()[0]))
    vec = nt.nodes.new('ShaderNodeAttribute'); vec.attribute_name = "pc"
    # pc.x runs along the part; scans have their grain along V, so those turn a quarter
    col, rough, h = photo(nt, kind, tile, vec.outputs['Vector'], (0.0, 0.0, 0.0))
    mean = _photo_image(kind, "C", True); mp = _pixels(mean)[::8, ::8, :3]
    mp = np.where(mp <= 0.04045, mp / 12.92, ((mp + 0.055) / 1.055) ** 2.4).reshape(-1, 3).mean(0)
    uv = nt.nodes.new('ShaderNodeUVMap')
    def tex(im):
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = im; nt.links.new(uv.outputs[0], n.inputs[0]); return n.outputs[0]
    def vmath(op, a, b):
        n = nt.nodes.new('ShaderNodeVectorMath'); n.operation = op
        for k, x in enumerate((a, b)):
            if hasattr(x, "is_output"): nt.links.new(x, n.inputs[k])
            else: n.inputs[k].default_value = x
        return n.outputs[0]
    ratio = vmath('DIVIDE', col, tuple(float(max(x, .01)) for x in mp))              # the scan as light and dark around 1
    con = rule.get("contrast", 1.0)
    if con != 1.0:
        g = nt.nodes.new('ShaderNodeGamma'); g.inputs['Gamma'].default_value = con; nt.links.new(ratio, g.inputs[0]); ratio = g.outputs[0]
    target = mixc(nt, keep, tuple(float(x) for x in mp) + (1.0,), tex(blur))
    if "tint" in rule:                                                                 # sRGB colour the result should average to
        t = [((x / 255 + .055) / 1.055) ** 2.4 if x > 10 else x / 255 / 12.92 for x in rule["tint"]]
        target = mixc(nt, rule.get("tint_amount", 0.6), target, (*t, 1.0))
    c = vmath('MULTIPLY', ratio, target)
    patch = noise3(nt, vec.outputs['Vector'], rule.get("patch", 14.0), 5.0, 0.6)           # no two places the same
    c = vmath('MULTIPLY', c, mixc(nt, patch.outputs['Fac'], (0.72, 0.70, 0.68, 1), (1.27, 1.27, 1.27, 1)))
    if rule.get("dirt", 0.3) > 0:
        c = mixc(nt, mrange(nt, noise3(nt, vec.outputs['Vector'], 9.0, 6.0, 0.65).outputs['Fac'], 0.5, 0.72, 0.0, rule.get("dirt", 0.3), smooth=True), c, (0.05, 0.036, 0.025))
    nt.links.new(c, inp(bsdf, 'Base Color'))
    sh = rule.get("rough", (r0, r1))
    nt.links.new(mrange(nt, rough, 0.2, 0.9, sh[0], sh[1]), inp(bsdf, 'Roughness'))
    bp = nt.nodes.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = 1.0; bp.inputs['Distance'].default_value = rule.get("deep", deep) * 0.001
    nt.links.new(h, bp.inputs['Height'])
    if oldn is not None and rule.get("relief", 0.6) > 0:
        nm = nt.nodes.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value = rule.get("relief", 0.6); nm.uv_map = ""
        nt.links.new(tex(oldn), nm.inputs['Color']); nt.links.new(nm.outputs[0], bp.inputs['Normal'])
    nt.links.new(bp.outputs[0], inp(bsdf, 'Normal'))
    return m


def _blurred(old, px=6):
    """Broad colours only: the drawn-on fine lines of the old picture go, the scan brings its own."""
    a = _pixels(old).copy(); w = (a[..., :3].sum(-1, keepdims=True) > 0.02).astype(np.float32); acc = a[..., :3] * w
    k = max(1, px * a.shape[0] // 1024)
    for _ in range(3):
        for ax in (0, 1):
            acc = sum(np.roll(acc, s, ax) for s in range(-k, k + 1)) / (2 * k + 1); w = sum(np.roll(w, s, ax) for s in range(-k, k + 1)) / (2 * k + 1)
    a[..., :3] = acc / np.maximum(w, 1e-3)
    im = bpy.data.images.new("blur", old.size[0], old.size[1]); im.pixels.foreach_set(a.ravel()); im.update()
    return im


def bake_job(name):
    job = JOBS[name]; ob = _load(job); old, oldn = _old(name, "BaseColor"), _old(name, "Normal")
    me = ob.data; part, co, parts = _parts(ob, old); blur = _blurred(old, job.get("blur", 6))
    rules, pc = [], np.zeros_like(co); idx = np.zeros(len(parts), np.int32)
    for p in parts:
        r = _pick(job, p); idx[p["id"]] = rules.index(r) if r in rules else len(rules)
        if r not in rules: rules.append(r)
        ax = p["ax"]
        if np.linalg.det(ax) < 0: ax = ax * np.array((1, 1, -1))
        s = part == p["id"]; q = (co[s] - p["mid"]) @ ax
        if LIB[r["kind"]]["grain"].strip().lower().startswith("v"):
            q = q[:, [1, 0, 2]] * np.array((1, 1, -1))                 # length along V
            q = q[:, [0, 2, 1]] if False else np.stack([q[:, 0], q[:, 2], q[:, 1]], 1)   # box sides show (x, z) and (y, z): z is up in the picture
        else:
            q = np.stack([q[:, 0], q[:, 1], q[:, 2]], 1)
        pc[s] = q + np.random.RandomState(p["id"]).uniform(0, 3, 3)
    me.attributes.new("pc", 'FLOAT_VECTOR', 'POINT').data.foreach_set("vector", pc.astype(np.float32).ravel())
    me.materials.clear()
    for r in rules: me.materials.append(_material(r, old, oldn, blur))
    lv = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", lv)
    st = np.empty(len(me.polygons), np.int32); me.polygons.foreach_get("loop_start", st)
    me.polygons.foreach_set("material_index", idx[part[lv[st]]]); me.update()
    size = job.get("size", old.size[0])
    bake_set(ob, None, name, size=size, ao=True, rough=True, ao_strength=job.get("ao", 0.5), max_smooth=job.get("shine", 0.6))
    return ob


def _shot(ob, file, job):
    stage(5.0, ground=False).rotation_euler = (math.radians(38), math.radians(-28), 0); hide_except(ob)
    bpy.context.scene.view_settings.view_transform = 'Standard'
    b = [Vector(c) for c in ob.bound_box]; lo, hi = b[0], b[6]; mid = (lo + hi) / 2; r = (hi - lo).length / 2
    d = (hi - lo); short = min(range(3), key=lambda i: d[i]); longest = max(range(3), key=lambda i: d[i])
    view = Vector((.45, -.75, .5)) if short != 0 else Vector((-.95, -.45, .35))
    cam = bpy.data.objects.get("cam") or link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); cam.hide_render = False
    sc = bpy.context.scene; sc.camera = cam; cam.data.lens = 60; cam.data.clip_start = 0.001
    mid = Vector(job["at"]) if "at" in job else mid; cam.location = mid + view.normalized() * r * job.get("zoom", 3.5); cam.rotation_euler = (-view).to_track_quat('-Z', 'Y').to_euler()
    if longest == 2 and d[2] > 2 * max(d[0], d[1]): cam.rotation_euler.rotate_axis('Z', math.radians(90))
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 16; sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 800, 500; sc.render.image_settings.file_format = 'JPEG'
    sc.render.filepath = os.path.join(REPO, "Tools", "dev", "gfx", "shots", file); bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    for name in argv[1:]:
        reset_scene()
        if argv[0] == "parts":
            ob = _load(JOBS[name])
            for p in sorted(_parts(ob, _old(name, "BaseColor"))[2], key=lambda p: -p["n"])[:14]:
                print("PART", name, p["id"], "verts", p["n"], "size", np.round(p["ext"], 3).tolist(), "mid", np.round(p["mid"], 3).tolist(), "sRGB", (p["col"] * 255).astype(int).tolist())
        else:
            ob = bake_job(name); _shot(ob, "rb_%s.jpg" % name, JOBS[name]); print("DONE", name, tris(ob))
