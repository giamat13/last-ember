"""Bog and meadow plants (late Ice Age):
- Plants/SM_Cattail.fbx: bulrush (Typha latifolia) in bog shallows; the roots are food.
- Plants/SM_Flower_Yarrow.fbx, SM_Flower_Dryas.fbx, SM_Flower_Marigold.fbx: flowers to pick. Each has the plant
  (_LOD0.._LOD2) and its blooms (_Bloom_LOD0.._LOD2), so the blooms can be hidden once picked.
Loaded by le_all.py (uses le_blend, le_items and le_fiber helpers)."""
import math
import random
import numpy as np
import bpy
from mathutils import Vector

# texture columns (u): leaves | stems | petals | flower centre
U_LEAF, U_STEM, U_PETAL, U_EYE = 0.25, 0.6, 0.78, 0.93


def plant_atlas(name, leaf_dark, leaf_light, stem, petal, eye, gloss=0.2, seed=3, w=128, h=256):
    """Four columns: leaves (dark base to light tip), stems, petals, flower centres. sRGB; alpha = smoothness."""
    rng = np.random.default_rng(seed)
    u = np.linspace(0.0, 1.0, w)[None, :].repeat(h, 0)
    v = np.linspace(0.0, 1.0, h)[:, None].repeat(w, 1)
    leaf = np.array(leaf_dark) + (np.array(leaf_light) - np.array(leaf_dark)) * np.clip(v * 1.3, 0, 1)[..., None]
    col = np.where((u < 0.5)[..., None], leaf, np.array(stem))
    col = np.where((u >= 0.7)[..., None], np.array(petal), col)
    col = np.where((u >= 0.86)[..., None], np.array(eye), col)
    blotch = _smooth_noise(rng, h, w, 5.0)
    veins = rng.uniform(-1.0, 1.0, w)[None, :].repeat(h, 0)
    col = col * (1.0 + 0.06 * veins[..., None] + 0.16 * (blotch[..., None] - 0.5))
    rgba = np.dstack([np.clip(col, 0.0, 1.0), np.full((h, w), gloss)]).astype(np.float32)
    img = _image_from("T_%s_BaseColor" % name, rgba)
    save_png(img, img.name)
    m = baked_material("M_" + name, img, None, None)
    inp(next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), 'Roughness').default_value = 1.0 - gloss
    return m


def _up_normal(p, flip):
    return _meadow_normal(p, flip)


def _disc(f, c, n, r, petals, u, rnd, cup=0.0, petal_w=0.5):
    """A flower: petals around c facing n (cup > 0 bends them up), each a two-sided kite, plus a centre."""
    a0 = n.orthogonal().normalized()
    b0 = n.cross(a0).normalized()
    for k in range(petals):
        a = TAU * k / petals + rnd.uniform(-0.1, 0.1)
        out = a0 * math.cos(a) + b0 * math.sin(a)
        side = n.cross(out).normalized()
        tip = c + out * r + n * (cup * r)
        mid = c + out * (r * 0.55) + n * (cup * r * 0.4)
        w = r * petal_w * math.sin(math.pi / petals) * 1.8
        f.quad([c + n * 0.001, mid + side * w, tip, mid - side * w],
               [(u, 0.4), (u + 0.03, 0.5), (u, 0.6), (u - 0.03, 0.5)], _up_normal)
    if r > 0.004:
        e = r * 0.28
        f.quad([c + a0 * e + n * 0.002, c + b0 * e + n * 0.002, c - a0 * e + n * 0.002, c - b0 * e + n * 0.002],
               [(U_EYE, 0.4), (U_EYE + 0.03, 0.5), (U_EYE, 0.6), (U_EYE - 0.03, 0.5)], _up_normal)


def _round_leaf(f, c, d, r, u, n):
    """A round, kidney-shaped leaf lying nearly flat, notched where the stalk joins (toward -d)."""
    up = Vector((0, 0, 1))
    side = up.cross(d).normalized()
    pts, uvs = [], []
    for k in range(n):
        a = math.pi + TAU * (k + 0.5) / n          # start at the notch (back), go round
        rr = r * (0.55 if k in (0, n - 1) else 1.0)
        q = d * math.cos(a) * rr + side * math.sin(a) * rr
        pts.append(c + q + up * (0.012 * (1.0 - q.length / r) - 0.006 * math.cos(a)))
        uvs.append((u + 0.04 * math.sin(a), 0.5 + 0.4 * math.cos(a)))
    pts.append(c - d * r * 0.25 + up * 0.012)
    uvs.append((u, 0.5))
    f.quad(pts, uvs, _up_normal)


def _blob(f, c, d, length, radius, sides, u):
    """A closed sausage along d (the cattail's brown head)."""
    a0 = d.orthogonal().normalized()
    b0 = d.cross(a0).normalized()
    rings = [c + d * (length * t) for t in (0.0, 0.08, 0.92, 1.0)]
    rad = [radius * 0.55, radius, radius, radius * 0.55]
    for i in range(3):
        for k in range(sides):
            a, b = TAU * k / sides, TAU * (k + 1) / sides
            pa = [rings[i] + (a0 * math.cos(x) + b0 * math.sin(x)) * rad[i] for x in (a, b)]
            pb = [rings[i + 1] + (a0 * math.cos(x) + b0 * math.sin(x)) * rad[i + 1] for x in (a, b)]
            vv = (i / 3, (i + 1) / 3)
            f.quad([pa[0], pa[1], pb[1], pb[0]], [(u, vv[0]), (u + 0.03, vv[0]), (u + 0.03, vv[1]), (u, vv[1])],
                   lambda p, flip, c=c: (p - c - d * (p - c).dot(d)).normalized() if not flip else -(p - c - d * (p - c).dot(d)).normalized())


def _export(name, groups, coll):
    """groups: list of per-LOD _Fiber lists; [plant] or [plant, bloom]. Exports one FBX with all LODs."""
    objs = []
    for lod, fibers in enumerate(groups):
        for part, (f, mat) in zip(("", "_Bloom"), fibers):
            objs.append(f.object("%s%s_LOD%d" % (name, part, lod), mat, coll))
    export_fbx(objs, "Plants/%s.fbx" % name)
    for o in objs:
        if not o.name.endswith("_LOD0"):
            o.hide_set(True)
            o.hide_render = True
    return {"tris": {o.name: tris(o) for o in objs}, "size": tuple(round(x, 2) for x in objs[0].dimensions)}


# ---------------------------------------------------------------- cattail

def build_cattail(seed=31):
    """-> Plants/SM_Cattail.fbx: a clump of broad sword leaves and stalks with brown heads, ~2 m, in shallow water."""
    mat = plant_atlas("Cattail", (0.16, 0.2, 0.08), (0.42, 0.48, 0.22), (0.38, 0.42, 0.2),
                      (0.27, 0.16, 0.08), (0.55, 0.5, 0.36), gloss=0.25, seed=seed)
    rnd = random.Random(seed)
    leaves, stalks = [], []
    for _ in range(40):
        a = rnd.uniform(0, TAU)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        leaves.append((d * 0.28 * math.sqrt(rnd.random()), d, rnd.uniform(1.3, 2.1), rnd.uniform(0.08, 0.45),
                       rnd.uniform(0.02, 0.028), rnd.uniform(0.05, 0.45)))
    for _ in range(7):
        a = rnd.uniform(0, TAU)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        stalks.append((d * 0.2 * math.sqrt(rnd.random()), d, rnd.uniform(1.6, 2.1), rnd.uniform(0.0, 0.08)))
    coll = collection("Props")
    groups = []
    up = Vector((0, 0, 1))
    for step, segs, wide, sides in ((1, 5, 1.0, 8), (2, 3, 1.5, 6), (3, 2, 2.2, 4)):
        f = _Fiber()
        for p, d, h, lean, w, u in leaves[::step]:
            f.blade(_arc(p, d, h, lean, segs), w * wide, u, _up_normal, twist=0.4, taper=4.0)
        for p, d, h, lean in stalks[::max(1, step - 1)]:
            pts = [p + d * (lean * h * t * t) + up * (h * t) for t in (s / segs for s in range(segs + 1))]
            f.blade(pts, 0.006 * wide, U_LEAF + 0.3, _up_normal, taper=0.5)
            top = pts[-1]
            dd = (pts[-1] - pts[-2]).normalized()
            # brown head ~0.22 m below the tip, then a thin spike
            _blob(f, top - dd * 0.42, dd, 0.22, 0.02, sides, U_PETAL)
        groups.append([(f, mat)])
    return _export("SM_Cattail", groups, coll)


# ---------------------------------------------------------------- flowers

FLOWERS = {
    # name: (leaf dark, leaf light, stem, petal, centre)
    "Yarrow": ((0.14, 0.2, 0.08), (0.36, 0.45, 0.2), (0.32, 0.38, 0.2), (0.88, 0.86, 0.78), (0.78, 0.74, 0.55)),
    "Dryas": ((0.08, 0.14, 0.06), (0.24, 0.32, 0.14), (0.35, 0.25, 0.18), (0.93, 0.92, 0.86), (0.85, 0.66, 0.12)),
    "Marigold": ((0.08, 0.18, 0.05), (0.25, 0.42, 0.12), (0.3, 0.4, 0.15), (0.95, 0.72, 0.05), (0.85, 0.55, 0.05)),
    "Heather": ((0.07, 0.1, 0.045), (0.2, 0.26, 0.11), (0.2, 0.13, 0.08), (0.44, 0.27, 0.43), (0.7, 0.48, 0.66)),
    "Plantain": ((0.1, 0.2, 0.06), (0.28, 0.44, 0.14), (0.36, 0.4, 0.2), (0.45, 0.42, 0.22), (0.62, 0.6, 0.45)),
}


def _yarrow(rnd, segs, step, wide):
    """Feathery leaves low down; stalks ~0.5 m with a flat top of tiny white florets."""
    plant, bloom = _Fiber(), _Fiber()
    up = Vector((0, 0, 1))
    for k in range(0, 14, step):
        a = rnd.uniform(0, TAU)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        plant.blade(_arc(d * 0.03, d, rnd.uniform(0.15, 0.25), rnd.uniform(0.6, 1.2), max(2, segs - 1)),
                    0.012 * wide, rnd.uniform(0.05, 0.45), _up_normal, taper=1.0)
    for k in range(0, 5, max(1, step - 1)):
        a = rnd.uniform(0, TAU)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        h = rnd.uniform(0.4, 0.6)
        pts = [d * (0.04 + 0.06 * t * t) + up * (h * t) for t in (s / segs for s in range(segs + 1))]
        plant.blade(pts, 0.003 * wide, U_LEAF + 0.3, _up_normal, taper=0.3)
        top = pts[-1]
        for i in range(0, 30, step * step):
            r = 0.04 * math.sqrt(rnd.random())
            b = rnd.uniform(0, TAU)
            c = top + Vector((math.cos(b) * r, math.sin(b) * r, 0.01 - r * 0.2))
            _disc(bloom, c, up, 0.009 * min(wide, 1.6), 4, U_PETAL, rnd, cup=0.1, petal_w=0.8)
    return plant, bloom


def _dryas(rnd, segs, step, wide):
    """A low mat of small dark leaves; white eight-petal flowers with a gold centre on short stalks."""
    plant, bloom = _Fiber(), _Fiber()
    up = Vector((0, 0, 1))
    for k in range(0, 40, step):
        a = rnd.uniform(0, TAU)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        p = d * 0.18 * math.sqrt(rnd.random())
        plant.blade(_arc(p, d, rnd.uniform(0.04, 0.06), 1.3, 2), 0.009 * wide, rnd.uniform(0.05, 0.35), _up_normal, taper=1.5)
    for k in range(0, 9, max(1, step - 1)):
        a = rnd.uniform(0, TAU)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        p = d * 0.15 * math.sqrt(rnd.random())
        h = rnd.uniform(0.07, 0.12)
        pts = [p + d * 0.02 * t + up * (h * t) for t in (s / max(2, segs - 2) for s in range(max(2, segs - 2) + 1))]
        plant.blade(pts, 0.0025 * wide, U_LEAF + 0.3, _up_normal, taper=0.3)
        n = (up + d * rnd.uniform(0.1, 0.4)).normalized()
        _disc(bloom, pts[-1], n, 0.017, 8 if step == 1 else 5, U_PETAL, rnd, cup=0.25, petal_w=0.6)
    return plant, bloom


def _marigold(rnd, segs, step, wide):
    """A clump of round glossy leaves on stalks ~0.25 m; golden cup flowers above them."""
    plant, bloom = _Fiber(), _Fiber()
    up = Vector((0, 0, 1))
    for k in range(0, 12, step):
        a = rnd.uniform(0, TAU)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        h = rnd.uniform(0.12, 0.22)
        pts = _arc(d * 0.03, d, h, 0.5, max(2, segs - 2))
        plant.blade(pts, 0.003 * wide, U_LEAF + 0.3, _up_normal, taper=0.3)
        # the round leaf: a wide, short blade lying almost flat from the stalk's tip
        tip, r = pts[-1], rnd.uniform(0.05, 0.07)
        _round_leaf(plant, tip + d * r * 0.8, d, r * wide ** 0.3, rnd.uniform(0.25, 0.45), 14 if step == 1 else 8)
    for k in range(0, 8, max(1, step - 1)):
        a = rnd.uniform(0, TAU)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        h = rnd.uniform(0.22, 0.32)
        pts = _arc(d * 0.02, d, h, 0.35, max(2, segs - 1))
        plant.blade(pts, 0.003 * wide, U_LEAF + 0.3, _up_normal, taper=0.3)
        n = (up + d * 0.3).normalized()
        _disc(bloom, pts[-1], n, 0.024, 5, U_PETAL, rnd, cup=0.45, petal_w=0.85)
    return plant, bloom


def _oval_leaf(f, base, d, length, width, rise, u, segs):
    """A broad ribbed leaf: narrow stalk at base, widest past the middle, blunt tip, lifted and folded along the midrib."""
    up = Vector((0, 0, 1))
    side = up.cross(d).normalized()
    rows = []
    for i in range(segs + 1):
        t = i / segs
        w = width * 0.5 * max(0.12, math.sin(math.pi * min(0.96, t ** 1.3)) if t > 0.15 else 0.12)
        mid = base + d * (length * t) + up * (rise * math.sin(t * 2.2))
        rows.append((mid + side * w + up * (w * 0.25), mid, mid - side * w + up * (w * 0.25), t))
    for (l0, m0, r0, t0), (l1, m1, r1, t1) in zip(rows, rows[1:]):
        f.quad([l0, m0, m1, l1], [(u + 0.09, t0), (u, t0), (u, t1), (u + 0.09, t1)], _up_normal)
        f.quad([m0, r0, r1, m1], [(u, t0), (u - 0.09, t0), (u - 0.09, t1), (u, t1)], _up_normal)


def _plantain(rnd, segs, step, wide):
    """A flat rosette of broad ribbed leaves with thin upright seed spikes. The outer leaves and spikes are picked."""
    plant, bloom = _Fiber(), _Fiber()
    up = Vector((0, 0, 1))
    for k in range(11):
        a = TAU * k / 11 * 3 + rnd.uniform(-0.25, 0.25)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        big = k < 6
        length = rnd.uniform(0.17, 0.23) if big else rnd.uniform(0.09, 0.13)
        _oval_leaf(bloom if big else plant, d * 0.015 + up * (0.004 + 0.002 * (k % 3)), d, length, length * 0.5,
                   rnd.uniform(0.02, 0.05) if big else rnd.uniform(0.05, 0.08), rnd.uniform(0.14, 0.34), max(3, segs))
    for k in range(0, 4, max(1, step - 1)):
        a = rnd.uniform(0, TAU)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        h = rnd.uniform(0.22, 0.32)
        pts = _arc(d * 0.01, d, h, 0.25, max(2, segs - 1))
        bloom.blade(pts, 0.0028 * wide, U_LEAF + 0.3, _up_normal, taper=0.3)
        _blob(bloom, pts[-1], (pts[-1] - pts[-2]).normalized(), rnd.uniform(0.06, 0.09), 0.006 * min(wide, 1.6),
              8 if step == 1 else 4, U_PETAL)
    return plant, bloom


def _heather_sprig(plant, bloom, rnd, pts, wide, step, flower_from):
    """One wiry shoot: scale leaves pressed along the lower part, small nodding bells up the rest."""
    plant.blade(pts, 0.0022 * wide, U_LEAF + 0.3, _up_normal, taper=0.4)
    n = 18
    for i in range(1, n, step):
        t = i / n * (len(pts) - 1)
        k = min(int(t), len(pts) - 2)
        c = pts[k].lerp(pts[k + 1], t - k)
        along = (pts[k + 1] - pts[k]).normalized()
        a = i * 2.4 + rnd.uniform(-0.4, 0.4)
        s0 = along.orthogonal().normalized()
        out = s0 * math.cos(a) + along.cross(s0) * math.sin(a)
        if i / n < flower_from:
            plant.blade([c, c + (out * 0.5 + along).normalized() * 0.014], 0.006 * wide, rnd.uniform(0.05, 0.45), _up_normal, taper=1.0)
        else:
            d, w = (out + along * 0.25 - Vector((0, 0, 0.35))).normalized(), 0.0058 * wide
            side = d.cross(along).normalized()
            u = U_PETAL + rnd.uniform(-0.05, 0.05)
            for q in (side, d.cross(side).normalized()):      # a bell = two crossed kites
                bloom.quad([c, c + d * 0.006 + q * w, c + d * 0.0125, c + d * 0.006 - q * w], [(u, 0.4), (u + 0.02, 0.5), (u, 0.6), (u - 0.02, 0.5)], _up_normal)


def _heather(rnd, segs, step, wide):
    """A low evergreen bush of wiry shoots, 0.3-0.45 m, purple bells on the upper part in late summer."""
    plant, bloom = _Fiber(), _Fiber()
    for k in range(0, 60, step):
        a = rnd.uniform(0, TAU)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        r = math.sqrt(rnd.random())
        h = rnd.uniform(0.3, 0.45) * (1.0 - 0.3 * r)
        _heather_sprig(plant, bloom, rnd, _arc(d * 0.14 * r, d, h, 0.15 + 0.5 * r, max(2, segs - 1)), wide, step, rnd.uniform(0.5, 0.65))
    return plant, bloom


def build_flower(kind, seed=41):
    cols = FLOWERS[kind]
    mat = plant_atlas("Flower_" + kind, *cols, gloss=0.35 if kind == "Marigold" else 0.15, seed=seed)
    make = {"Yarrow": _yarrow, "Dryas": _dryas, "Marigold": _marigold, "Plantain": _plantain, "Heather": _heather}[kind]
    coll = collection("Props")
    groups = []
    for step, segs, wide in ((1, 5, 1.0), (2, 3, 1.5), (3, 2, 2.2)):
        plant, bloom = make(random.Random(seed), segs, step, wide)
        groups.append([(plant, mat), (bloom, mat)])
    return _export("SM_Flower_" + kind, groups, coll)


# ---------------------------------------------------------------- items

def _item(name, f, mat):
    o = f.object(name, mat, collection("Items"))
    export_fbx([o], "Items/%s.fbx" % name)
    return {"tris": tris(o), "size": tuple(round(x, 3) for x in o.dimensions)}


def item_flowers(kind, seed=51):
    """-> Items/SM_Item_Flower_<kind>.fbx: a small bunch of picked stems lying along +Y, blooms at the far end."""
    mat = bpy.data.materials.get("M_Flower_" + kind) or plant_atlas("Flower_" + kind, *FLOWERS[kind], seed=41)
    rnd = random.Random(seed)
    f = _Fiber()
    if kind == "Plantain":  # a few picked leaves fanned out
        for k in range(4):
            a = (k - 1.5) * 0.28 + rnd.uniform(-0.05, 0.05)
            d = Vector((math.sin(a), math.cos(a), 0.0))
            _oval_leaf(f, Vector((0, 0, 0.004 + 0.003 * k)), d, rnd.uniform(0.15, 0.2), 0.085, 0.008, rnd.uniform(0.14, 0.34), 6)
        return _item("SM_Item_Flower_" + kind, f, mat)
    if kind == "Heather":
        for k in range(7):
            a = (k - 3) * 0.1 + rnd.uniform(-0.04, 0.04)
            d = Vector((math.sin(a), math.cos(a), 0.0))
            pts = [Vector((0, 0, 0.012 + 0.004 * (k % 3))) + d * (rnd.uniform(0.17, 0.22) * t) for t in (0.0, 0.5, 1.0)]
            _heather_sprig(f, f, rnd, pts, 1.0, 1, 0.4)
        return _item("SM_Item_Flower_" + kind, f, mat)
    length = {"Yarrow": 0.3, "Dryas": 0.12, "Marigold": 0.2}[kind]
    fwd = Vector((0, 1, 0))
    for k in range(5):
        a = (k - 2) * 0.12 + rnd.uniform(-0.04, 0.04)
        d = Vector((math.sin(a), math.cos(a), 0.0))
        z = 0.006 + 0.004 * (k % 2)
        pts = [Vector((0, 0, z)) + d * (length * t) for t in (0.0, 0.5, 1.0)]
        f.blade(pts, 0.003, U_LEAF + 0.3, _up_normal, taper=0.3)
        tip, n = pts[-1], (d + Vector((0, 0, 0.6))).normalized()
        if kind == "Yarrow":
            for i in range(10):
                r, b = 0.025 * math.sqrt(rnd.random()), rnd.uniform(0, TAU)
                _disc(f, tip + d * 0.01 + Vector((math.cos(b) * r, 0, math.sin(b) * r + 0.02)), d, 0.008, 4, U_PETAL, rnd, petal_w=0.8)
        else:
            _disc(f, tip, n, 0.017 if kind == "Dryas" else 0.024, 8 if kind == "Dryas" else 5, U_PETAL, rnd,
                  cup=0.25 if kind == "Dryas" else 0.45, petal_w=0.7)
        if kind == "Marigold" and k % 2 == 0:
            _round_leaf(f, pts[1] + Vector((0.03 * (1 if a > 0 else -1), 0, 0.004)), d, 0.04, 0.35, 12)
    return _item("SM_Item_Flower_" + kind, f, mat)


def item_cattail_root(seed=61):
    """-> Items/SM_Item_CattailRoot.fbx: a pale, muddy rhizome ~0.25 m with a few rootlets."""
    mat = bpy.data.materials.get("M_Cattail") or plant_atlas("Cattail", (0.16, 0.2, 0.08), (0.42, 0.48, 0.22), (0.38, 0.42, 0.2),
                                                            (0.27, 0.16, 0.08), (0.55, 0.5, 0.36), gloss=0.25, seed=31)
    rnd = random.Random(seed)
    f = _Fiber()
    pts = [Vector((math.sin(t * 2.0) * 0.02, t * 0.26 - 0.13, 0.02)) for t in (0.0, 0.33, 0.66, 1.0)]
    for a, b in zip(pts, pts[1:]):
        _blob(f, a, (b - a).normalized(), (b - a).length * 1.08, 0.016, 8, U_EYE)
    for i in range(9):
        c = pts[0].lerp(pts[-1], rnd.random())
        d = Vector((rnd.uniform(-1, 1), rnd.uniform(-0.3, 0.3), -0.4)).normalized()
        f.blade([c, c + d * 0.03, c + d * 0.06 + Vector((0, 0, -0.01))], 0.0015, U_PETAL + 0.02, _up_normal, taper=0.5)
    return _item("SM_Item_CattailRoot", f, mat)


def item_wild_root(seed=67):
    """-> Items/SM_Item_WildRoot.fbx: a brown forked taproot ~0.2 m with hair roots."""
    mat = plant_atlas("WildRoot", (0.2, 0.16, 0.08), (0.34, 0.3, 0.16), (0.36, 0.24, 0.14),
                      (0.62, 0.5, 0.34), (0.34, 0.22, 0.13), gloss=0.1, seed=seed)
    rnd = random.Random(seed)
    f = _Fiber()
    for pts, rad in (([(-0.1, 0.0), (-0.04, 0.008), (0.02, -0.004), (0.08, 0.004)], 0.022),
                     ([(-0.04, 0.008), (0.01, 0.035), (0.06, 0.045)], 0.012)):
        pts = [Vector((y, x, 0.022)) for x, y in pts]
        for i, (a, b) in enumerate(zip(pts, pts[1:])):
            _blob(f, a, (b - a).normalized(), (b - a).length * 1.1, rad * (1.0 - i * 0.28), 8, U_EYE)
    for i in range(14):
        c = Vector((rnd.uniform(-0.008, 0.012), rnd.uniform(-0.08, 0.08), 0.018))
        d = Vector((rnd.uniform(-1, 1), rnd.uniform(-0.4, 0.4), -0.3)).normalized()
        f.blade([c, c + d * 0.025, c + d * 0.05 + Vector((0, 0, -0.008))], 0.0012, U_PETAL, _up_normal, taper=0.5)
    return _item("SM_Item_WildRoot", f, mat)


def build_bog_all():
    out = {"cattail": build_cattail(), "root": item_cattail_root(), "wild_root": item_wild_root()}
    for k in FLOWERS:
        out[k] = build_flower(k)
        out["item_" + k] = item_flowers(k)
    return out


print("le_bog loaded")
