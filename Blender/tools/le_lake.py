"""Lake plants: common reed standing in the shallows (Plants/SM_Reeds.fbx) and pondweed on the lake floor
(Plants/SM_Pondweed.fbx). Both are cold-tolerant wetland plants that grew in late Ice Age lakes.
Loaded by le_all.py (uses le_blend, le_items and le_fiber helpers)."""
import math
import random
import numpy as np
import bpy
from mathutils import Vector

REED_PLUME_U = 0.84          # texture columns right of this are the plume, left of it stems and leaves


def reeds_texture(name="Reeds", w=128, h=512, seed=6):
    """Stems and leaves: v = up, u = how dry (grey-green on the left, pale straw on the right).
    The right strip is the purple-brown plume. sRGB; alpha = smoothness."""
    rng = np.random.default_rng(seed)
    u = np.linspace(0.0, 1.0, w)[None, :].repeat(h, 0)
    v = np.linspace(0.0, 1.0, h)[:, None].repeat(w, 1)
    dry = np.clip(u / (REED_PLUME_U - 0.02), 0.0, 1.0)
    base = np.array([0.22, 0.22, 0.12])
    green = np.array([0.36, 0.43, 0.22])
    straw = np.array([0.74, 0.66, 0.44])
    mid = green + (straw - green) * (dry ** 1.4)[..., None]
    col = base + (mid - base) * np.clip(v * 3.0, 0.0, 1.0)[..., None]
    veins = rng.uniform(-1.0, 1.0, w)[None, :].repeat(h, 0)
    blotch = _smooth_noise(rng, h, w, 6.0)
    col = col * (1.0 + 0.08 * veins[..., None] + 0.2 * (blotch[..., None] - 0.5))
    grain = _smooth_noise(rng, h, w, 1.5)
    plume = np.array([0.30, 0.22, 0.20]) + (np.array([0.62, 0.52, 0.42]) - np.array([0.30, 0.22, 0.20])) * grain[..., None]
    col = np.where((u >= REED_PLUME_U)[..., None], plume, col)
    rgba = np.dstack([np.clip(col, 0.0, 1.0), np.full((h, w), 0.2)]).astype(np.float32)
    img = _image_from("T_%s_BaseColor" % name, rgba)
    save_png(img, img.name)
    m = baked_material("M_" + name, img, None, None)
    inp(next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), 'Roughness').default_value = 0.8
    return m


def pondweed_texture(name="Pondweed", w=128, h=256, seed=8):
    """Leaves and stems under water: dark olive at the base, brighter yellow-green toward the tips, with a
    brown film of silt on some of them. sRGB; alpha = smoothness (wet)."""
    rng = np.random.default_rng(seed)
    u = np.linspace(0.0, 1.0, w)[None, :].repeat(h, 0)
    v = np.linspace(0.0, 1.0, h)[:, None].repeat(w, 1)
    dark = np.array([0.08, 0.15, 0.05])
    tip = np.array([0.30, 0.46, 0.10]) + (np.array([0.42, 0.42, 0.12]) - np.array([0.30, 0.46, 0.10])) * u[..., None]
    col = dark + (tip - dark) * np.clip(v * 1.6, 0.0, 1.0)[..., None]
    silt = np.clip((_smooth_noise(rng, h, w, 4.0) - 0.55) * 3.0, 0.0, 1.0)
    col = col + (np.array([0.30, 0.24, 0.14]) - col) * (silt * 0.6)[..., None]
    veins = rng.uniform(-1.0, 1.0, w)[None, :].repeat(h, 0)
    col = col * (1.0 + 0.1 * veins[..., None])
    rgba = np.dstack([np.clip(col, 0.0, 1.0), np.full((h, w), 0.45)]).astype(np.float32)
    img = _image_from("T_%s_BaseColor" % name, rgba)
    save_png(img, img.name)
    m = baked_material("M_" + name, img, None, None)
    inp(next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), 'Roughness').default_value = 0.45
    return m


def _reed_normal(p, flip):
    """Mostly sideways out of the clump and a little up: tall stems lit like a soft mass."""
    out = Vector((p.x, p.y, 0.0))
    return (Vector((0, 0, 0.45)) + (out.normalized() * 0.8 if out.length > 1e-4 else Vector((0, 0, 0.5)))).normalized()


def _stem(root, d, h, lean, segs):
    """A nearly straight stem leaning a little toward d."""
    up = Vector((0, 0, 1))
    return [root + d * (lean * h * t * t) + up * (h * t) for t in (s / segs for s in range(segs + 1))]


def reeds_plan(seed=12):
    rnd = random.Random(seed)
    stems = []
    for _ in range(34):
        a = rnd.uniform(0, TAU)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        p = d * 0.35 * math.sqrt(rnd.random())
        h = rnd.uniform(1.5, 2.4)
        leaves = []
        for k in range(rnd.randint(4, 7)):
            t = 0.15 + k * 0.11 + rnd.uniform(-0.03, 0.03)
            if t > 0.8:
                break
            la = rnd.uniform(0, TAU)
            leaves.append((t, Vector((math.cos(la), math.sin(la), 0.0)), rnd.uniform(0.3, 0.5),
                           rnd.uniform(0.35, 0.9), rnd.uniform(0.012, 0.018), rnd.uniform(0.05, 0.6)))
        plume = rnd.random() < 0.7
        stems.append((p, d, h, rnd.uniform(0.02, 0.12), rnd.uniform(0.3, 0.8), leaves, plume))
    return stems


def build_reeds(seed=12):
    """-> Plants/SM_Reeds.fbx: _LOD0, _LOD1, _LOD2. About 2 m tall; the base stands in up to 0.8 m of water."""
    name = "SM_Reeds"
    mat = reeds_texture()
    stems = reeds_plan(seed)
    coll = collection("Props")
    objs = []
    for lod, (step, segs, wide) in enumerate(((1, 5, 1.0), (2, 3, 1.6), (4, 2, 2.6))):
        f = _Fiber()
        rnd = random.Random(seed + 3)
        for p, d, h, lean, u, leaves, plume in stems[::step]:
            pts = _stem(p, d, h, lean, segs)
            f.blade(pts, 0.006 * wide, u * 0.6, _reed_normal, taper=3.0)
            for t, ld, ll, llean, lw, lu in leaves[::step]:
                at = p.lerp(pts[-1], t)
                leaf = _arc(at, ld, ll, llean + 0.6, max(2, segs - 1))
                # the leaf leaves the stem and droops: _arc bends it over toward ld
                f.blade(leaf, lw * wide, lu, _reed_normal, twist=0.5)
            if plume:
                tip, td = pts[-1], (pts[-1] - pts[-2]).normalized()
                # a plume: a loose spray of grains hanging to one side of the tip
                f.seed_head(tip + td * 0.25, td, rnd, max(5, 30 // step), _reed_normal, 2.4 * wide)
        objs.append(f.object("%s_LOD%d" % (name, lod), mat, coll))
    export_fbx(objs, "Plants/%s.fbx" % name)
    for o in objs[1:]:
        o.hide_set(True)
        o.hide_render = True
    return {"tris": [tris(o) for o in objs], "size": tuple(round(x, 2) for x in objs[0].dimensions)}


def _weed_normal(p, flip):
    return _meadow_normal(p, flip)


def pondweed_plan(seed=21):
    rnd = random.Random(seed)
    stems = []
    for _ in range(26):
        a = rnd.uniform(0, TAU)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        p = d * 0.3 * math.sqrt(rnd.random())
        h = rnd.uniform(0.5, 1.3)
        sway = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), 0.0)).normalized() * rnd.uniform(0.05, 0.15)
        leaves = [(k / 13 + rnd.uniform(0.0, 0.05), rnd.uniform(0, TAU), rnd.uniform(0.12, 0.24), rnd.uniform(0.1, 0.9))
                  for k in range(1, 13)]
        stems.append((p, d, h, sway, rnd.uniform(0.2, 0.8), leaves))
    return stems


def build_pondweed(seed=21):
    """-> Plants/SM_Pondweed.fbx: _LOD0, _LOD1, _LOD2. A clump of wavy stems with narrow leaves, 0.5-1.3 m tall."""
    name = "SM_Pondweed"
    mat = pondweed_texture()
    stems = pondweed_plan(seed)
    coll = collection("Props")
    objs = []
    up = Vector((0, 0, 1))
    for lod, (step, segs, wide) in enumerate(((1, 8, 1.0), (2, 5, 1.6), (3, 3, 2.4))):
        f = _Fiber()
        for p, d, h, sway, u, leaves in stems[::step]:
            # stems wave gently in the water
            pts = [p + d * 0.12 * t + sway * math.sin(t * 5.0) * t + up * h * t for t in (s / segs for s in range(segs + 1))]
            f.blade(pts, 0.004 * wide, u, _weed_normal, taper=1.0)
            for t, a, ll, lu in leaves[::step]:
                t = min(t, 0.98)
                i = t * segs
                at = pts[int(i)].lerp(pts[min(int(i) + 1, segs)], i - int(i))
                ld = Vector((math.cos(a), math.sin(a), 0.0))
                f.blade([at, at + ld * ll * 0.5 + up * ll * 0.45, at + ld * ll + up * ll * 0.5],
                        0.02 * wide, lu, _weed_normal, taper=1.2)
        objs.append(f.object("%s_LOD%d" % (name, lod), mat, coll))
    export_fbx(objs, "Plants/%s.fbx" % name)
    for o in objs[1:]:
        o.hide_set(True)
        o.hide_render = True
    return {"tris": [tris(o) for o in objs], "size": tuple(round(x, 2) for x in objs[0].dimensions)}
