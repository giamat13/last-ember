"""Plant fibre: the tall grass the player gathers (Plants/SM_TallGrass.fbx), the cut grass in hand
(Items/SM_Item_Grass.fbx) and the twisted grass rope (Items/SM_Item_Rope.fbx). Loaded by le_all.py (uses le_blend,
le_plants and le_items helpers)."""
import math
import os
import random
import numpy as np
import bpy
import bmesh
from mathutils import Vector, Quaternion

GRASS_SEED_U = 0.82          # texture columns right of this are the seed heads, left of it the blades


def tallgrass_texture(name="TallGrass", w=128, h=512, seed=4):
    """Blades: v = up the blade, u = how dry it is (greener on the left, straw on the right), with fine
    lengthwise veins. The right strip is the grainy seed head colour. sRGB; alpha = smoothness."""
    rng = np.random.default_rng(seed)
    u = np.linspace(0.0, 1.0, w)[None, :].repeat(h, 0)
    v = np.linspace(0.0, 1.0, h)[:, None].repeat(w, 1)
    dry = np.clip(u / (GRASS_SEED_U - 0.02), 0.0, 1.0)
    base = np.array([0.30, 0.26, 0.12])
    green = np.array([0.45, 0.47, 0.20])
    straw = np.array([0.80, 0.68, 0.38])
    mid = green + (straw - green) * (dry ** 1.2)[..., None]
    col = base + (mid - base) * np.clip(v * 2.6, 0.0, 1.0)[..., None]
    tip = np.clip((v - (1.0 - 0.55 * dry - 0.08)) / 0.35, 0.0, 1.0)
    col = col + (straw * 1.04 - col) * (tip * 0.85)[..., None]
    veins = rng.uniform(-1.0, 1.0, w)[None, :].repeat(h, 0)
    blotch = _smooth_noise(rng, h, w, 6.0)
    col = col * (1.0 + 0.09 * veins[..., None] + 0.22 * (blotch[..., None] - 0.5))
    brown = np.clip((_smooth_noise(rng, h, w, 3.0) - 0.68) * 5.0, 0.0, 1.0) * np.clip(v * 1.5 - 0.2, 0.0, 1.0)
    col = col + (np.array([0.42, 0.28, 0.13]) - col) * (brown * 0.6)[..., None]
    grain = _smooth_noise(rng, h, w, 1.6)
    head = np.array([0.40, 0.29, 0.15]) + (np.array([0.72, 0.58, 0.33]) - np.array([0.40, 0.29, 0.15])) * grain[..., None]
    col = np.where((u >= GRASS_SEED_U)[..., None], head, col)
    rgba = np.dstack([np.clip(col, 0.0, 1.0), np.full((h, w), 0.12)]).astype(np.float32)
    img = _image_from("T_%s_BaseColor" % name, rgba)
    save_png(img, img.name)
    m = baked_material("M_" + name, img, None, None)
    inp(next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), 'Roughness').default_value = 0.85
    return m


class _Fiber:
    """Collects two-sided strips (blades, stalks, seed grains) with their own soft normals."""

    def __init__(self):
        self.bm = bmesh.new()
        self.uvl = self.bm.loops.layers.uv.new("UVMap")
        self.normals = []            # per loop, in face creation order

    def quad(self, pts, uvs, nrm):
        for flip in (False, True):
            order = list(range(len(pts)))
            if flip:
                order.reverse()
            f = self.bm.faces.new([self.bm.verts.new(pts[i]) for i in order])
            f.smooth = True
            for loop, i in zip(f.loops, order):
                loop[self.uvl].uv = uvs[i]
                self.normals.append(nrm(pts[i], flip))

    def blade(self, spine, w0, u, nrm, twist=0.0, v0=0.0, v1=1.0, taper=1.4):
        rows = []
        n = len(spine) - 1
        for s, p in enumerate(spine):
            t = s / n
            d = (spine[min(s + 1, n)] - spine[max(s - 1, 0)]).normalized()
            side = d.cross(Vector((0, 0, 1)))
            if side.length < 1e-4:
                side = d.cross(Vector((1, 0, 0)))
            side.normalize()
            side.rotate(Quaternion(d, twist * t))
            w = w0 * (1.0 - t ** taper) + 0.0004
            rows.append((p - side * w, p + side * w, v0 + (v1 - v0) * t))
        for a, b in zip(rows, rows[1:]):
            self.quad([a[0], a[1], b[1], b[0]],
                      [(u - 0.012, a[2]), (u + 0.012, a[2]), (u + 0.012, b[2]), (u - 0.012, b[2])], nrm)

    def seed_head(self, tip, d, rnd, grains, nrm, size=1.0):
        """A loose spike of pointed grains running down from the stalk tip."""
        for g in range(grains):
            c = tip - d * (g * 0.011 * size)
            a = rnd.uniform(0, TAU)
            out = d.orthogonal().normalized()
            out.rotate(Quaternion(d, a))
            axis_ = (d * 0.8 + out * 0.6).normalized()
            side = axis_.cross(out).normalized()
            base, end = c + out * 0.002, c + out * 0.002 + axis_ * (0.022 * size * rnd.uniform(0.7, 1.15))
            half = base.lerp(end, 0.45)
            u = rnd.uniform(0.86, 0.97)
            v = rnd.uniform(0.1, 0.9)
            self.quad([base, half + side * 0.0035 * size, end, half - side * 0.0035 * size],
                      [(u, v), (u + 0.02, v + 0.02), (u, v + 0.05), (u - 0.02, v + 0.02)], nrm)

    def object(self, name, mat, coll):
        _clear(name)
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        me.normals_split_custom_set([tuple(n) for n in self.normals])
        me.materials.append(mat)
        return link(bpy.data.objects.new(name, me), coll)


def _meadow_normal(p, flip):
    """Mostly up and a bit outwards: the tussock is lit like a soft mass, with no black backs."""
    out = Vector((p.x, p.y, 0.0))
    return (Vector((0, 0, 0.8)) + (out.normalized() * 0.4 if out.length > 1e-4 else Vector())).normalized()


def _arc(root, d, h, lean, segs):
    """A blade or stalk leaving root, bending over toward d."""
    up = Vector((0, 0, 1))
    return [root + d * (math.sin(lean * t) * h * t * 0.8 + lean * lean * h * t ** 3 * 0.3)
            + up * (h * t * (1.0 - 0.28 * lean * t * t)) for t in (s / segs for s in range(segs + 1))]


def tallgrass_plan(seed=5):
    """(blades, stalks, stubble): the long leaves and seed stalks that are picked, and the short stumps that stay."""
    rnd = random.Random(seed)

    def root(r):
        a = rnd.uniform(0, TAU)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        return d * r * math.sqrt(rnd.random()), d

    blades, stalks, stubble = [], [], []
    for _ in range(150):
        p, d = root(0.15)
        out = (d + Vector((rnd.uniform(-0.5, 0.5), rnd.uniform(-0.5, 0.5), 0))).normalized()
        lean = rnd.uniform(0.12, 0.95)
        blades.append((p, out, rnd.uniform(0.42, 0.82), lean, rnd.uniform(0.005, 0.0095),
                       rnd.uniform(0.04, 0.76), rnd.uniform(-1.2, 1.2)))
    for _ in range(26):
        p, d = root(0.11)
        stalks.append((p, d, rnd.uniform(0.78, 1.05), rnd.uniform(0.08, 0.42), rnd.uniform(0.55, 0.78),
                       rnd.randint(8, 13)))
    for _ in range(70):
        p, d = root(0.17)
        stubble.append((p, d, rnd.uniform(0.05, 0.14), rnd.uniform(0.1, 0.9), rnd.uniform(0.004, 0.008),
                        rnd.uniform(0.3, 0.76)))
    return blades, stalks, stubble


def build_tallgrass(seed=5, bake_textures=True):
    """-> Plants/SM_TallGrass.fbx: _LOD0, _LOD1, _LOD2 (picked part) and _Stubble (stays after picking)."""
    name = "SM_TallGrass"
    mat = bpy.data.materials.get("M_TallGrass")
    if bake_textures or mat is None:
        mat = tallgrass_texture()
    blades, stalks, stubble = tallgrass_plan(seed)
    coll = collection("Props")
    objs = []
    # per LOD: every n-th blade kept, segments, width factor (fewer but wider blades keep the same mass)
    for lod, (step, segs, wide, hstep) in enumerate(((1, 4, 1.1, 1), (3, 3, 2.2, 2), (7, 2, 4.0, 3))):
        f = _Fiber()
        rnd = random.Random(seed + 1)
        for p, d, h, lean, w, u, tw in blades[::step]:
            f.blade(_arc(p, d, h, lean, segs), w * wide, u, _meadow_normal, tw)
        for p, d, h, lean, u, grains in stalks[::hstep]:
            pts = _arc(p, d, h, lean, segs)
            f.blade(pts, 0.0024 * (1.0 + (wide - 1.0) * 0.6), u, _meadow_normal, taper=5.0)
            tip, td = pts[-1], (pts[-1] - pts[-2]).normalized()
            f.seed_head(tip, td, rnd, max(2, grains // hstep), _meadow_normal, 1.0 + 0.7 * (hstep - 1))
        objs.append(f.object("%s_LOD%d" % (name, lod), mat, coll))
    f = _Fiber()
    for p, d, h, lean, w, u in stubble:
        f.blade(_arc(p, d, h, lean, 2), w, u, _meadow_normal, v1=0.4, taper=3.0)
    objs.append(f.object(name + "_Stubble", mat, coll))
    export_fbx(objs, "Plants/%s.fbx" % name)
    for o in objs[1:3]:
        o.hide_set(True)
        o.hide_render = True
    return {"tris": [tris(o) for o in objs], "size": tuple(round(d, 2) for d in objs[0].dimensions)}


def item_grass(seed=9):
    """An armful bunch of cut grass lying along Y, gathered at one point by a twisted blade and fanning to the tips."""
    rnd = random.Random(seed)
    mat = bpy.data.materials.get("M_TallGrass") or tallgrass_texture()
    f = _Fiber()
    tie_y, tie_r = 0.09, 0.019

    def nrm(p, flip):
        out = Vector((p.x, 0.0, p.z - 0.022))
        return (out.normalized() * 0.7 + Vector((0, 0, 0.7))).normalized() if out.length > 1e-4 else Vector((0, 0, 1))

    def path(a, r, length, spread, segs):
        c = Vector((math.cos(a), 0.0, math.sin(a))) * r
        drift = Vector((rnd.uniform(-1, 1), 0.0, rnd.uniform(-0.4, 0.7))) * spread
        pts = []
        for s in range(segs + 1):
            t = s / segs
            y = 0.19 - length * t
            fan = max(0.0, (tie_y - y) / length) if y < tie_y else (y - tie_y) * 2.0
            q = c * (1.0 + fan * 1.5) + drift * fan ** 1.5
            q.y = y
            q.z = max(0.0, q.z + 0.022 - 0.025 * fan * fan)
            pts.append(q)
        return pts

    for _ in range(85):
        a, r = rnd.uniform(0, TAU), tie_r * math.sqrt(rnd.random())
        f.blade(path(a, r, rnd.uniform(0.3, 0.5), 0.085, 7), rnd.uniform(0.004, 0.0072), rnd.uniform(0.3, 0.76),
                nrm, rnd.uniform(-2.0, 2.0), v0=0.4)
    for _ in range(9):
        a, r = rnd.uniform(0, TAU), tie_r * math.sqrt(rnd.random())
        pts = path(a, r, rnd.uniform(0.45, 0.55), 0.1, 7)
        f.blade(pts, 0.0022, rnd.uniform(0.6, 0.76), nrm, v0=0.45, taper=5.0)
        f.seed_head(pts[-1], (pts[-1] - pts[-2]).normalized(), rnd, rnd.randint(6, 9), nrm, 1.0)
    for k in range(3):                                  # the blade twisted around the middle
        y = tie_y + (k - 1) * 0.0065
        ring = [Vector((math.cos(TAU * i / 14 + k) * (tie_r + 0.0035), y + 0.004 * math.sin(TAU * i / 14 + k * 2),
                        math.sin(TAU * i / 14 + k) * (tie_r + 0.0035) + 0.022)) for i in range(15)]
        f.blade(ring, 0.0035, 0.66, nrm, v0=0.45, v1=0.75, taper=30.0)
    return f.object("SM_Item_Grass", mat, collection("Items"))


def rope_material(name):
    """Dry twisted grass: straw strands with dark grooves between the two plies and fine fibres along them.
    Reads the vertex attribute "rope" = (cos, sin) of the ply angle and the length along the rope."""
    m, nt, bsdf = node_mat(name)
    at = nt.nodes.new('ShaderNodeAttribute')
    at.attribute_name = "rope"
    v = at.outputs['Vector']

    def coords(sx, sy, sz):
        n = nt.nodes.new('ShaderNodeVectorMath')
        n.operation = 'MULTIPLY'
        nt.links.new(v, n.inputs[0])
        n.inputs[1].default_value = (sx, sy, sz)
        return n.outputs[0]

    fib = noise3(nt, coords(9.0, 9.0, 28.0), 1.0, 3.0, 0.6)
    patch = noise3(nt, coords(1.2, 1.2, 14.0), 1.0, 4.0)
    col = ramp(nt, fib.outputs['Fac'], [(0.32, (0.10, 0.065, 0.028)), (0.5, (0.30, 0.21, 0.09)),
                                        (0.68, (0.55, 0.42, 0.20))])
    green = mrange(nt, patch.outputs['Fac'], 0.52, 0.66, smooth=True)
    col = mixc(nt, _m(nt, 'MULTIPLY', green, 0.55), col, (0.17, 0.17, 0.055))
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(v, sep.inputs[0])
    groove = mrange(nt, sep.outputs['X'], -0.35, -0.98, smooth=True)       # x = cos(ply angle): -1 in the groove
    col = mixc(nt, _m(nt, 'MULTIPLY', groove, 0.75), col, (0.035, 0.022, 0.01))
    h = _m(nt, 'ADD', fib.outputs['Fac'], _m(nt, 'MULTIPLY', groove, -0.8))
    finish(nt, bsdf, col, 0.9, h, 0.7, 0.0012)
    return m


def rope_mesh(name, seed=3, turns=3.0, coil_r=0.082, rope_r=0.0072, pitch=0.034, sides=9):
    """A coil of two-ply cord with a loose end, held together by a few wraps on one side."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    layer = bm.verts.layers.float_vector.new("rope")

    def strand(pts, r, sides_, pit, offset=0.0, fray=True):
        frames = transport(pts)
        s, rings = 0.0, []
        for k, (p, (t, n, b)) in enumerate(zip(pts, frames)):
            if k:
                s += (p - pts[k - 1]).length
            taper = 1.0
            if fray:
                taper = min(1.0, 0.45 + min(k, len(pts) - 1 - k) * 0.2)
            ring = []
            for i in range(sides_):
                a = TAU * i / sides_
                ply = 2.0 * (a - TAU * s / (pit * 2.0))
                rr = r * (1.0 + 0.2 * math.cos(ply)) * taper * (1.0 + rnd.uniform(-0.035, 0.035))
                x = bm.verts.new(p + (n * math.cos(a) + b * math.sin(a)) * rr)
                x[layer] = (math.cos(ply), math.sin(ply), s + offset)
                ring.append(x)
            rings.append(ring)
        for ra, rb in zip(rings, rings[1:]):
            for i in range(sides_):
                j = (i + 1) % sides_
                bm.faces.new((ra[i], ra[j], rb[j], rb[i])).smooth = True
        for ring, end, flip in ((rings[0], pts[0], True), (rings[-1], pts[-1], False)):
            c = bm.verts.new(end)
            c[layer] = (1.0, 0.0, offset)
            for i in range(sides_):
                j = (i + 1) % sides_
                bm.faces.new((ring[j], ring[i], c) if flip else (ring[i], ring[j], c))

    def coil(a):
        t = a / (TAU * turns)
        r = coil_r + 0.009 * math.sin(a * 1.37 + 0.8) + 0.004 * math.sin(a * 3.1)
        z = rope_r + max(0.0, t * turns - 0.3) * rope_r * 1.25 + 0.0025 * math.sin(a * 2.3 + 1.0)
        return Vector((math.cos(a) * r + 0.006 * math.sin(a * 0.9), math.sin(a) * r, z))

    n = int(TAU * coil_r * turns / 0.0072)
    pts = [coil(TAU * turns * k / n) for k in range(n + 1)]
    last = pts[-1]
    d = (pts[-1] - pts[-2]).normalized()
    out = Vector((last.x, last.y, 0.0)).normalized()
    for k in range(1, 15):                                  # the loose end drops to the ground and curls away
        t = k / 14
        p = last + d * 0.1 * t + out * 0.055 * t * t
        p.z = rope_r + (last.z - rope_r) * max(0.0, 1.0 - t * 1.6)
        pts.append(p)
    strand(pts, rope_r, sides, pitch)
    a0 = 2.2                                                # wraps binding the turns together
    mid = coil(a0)
    radial = Vector((math.cos(a0), math.sin(a0), 0.0))
    along = Vector((-radial.y, radial.x, 0.0))
    centre = Vector((mid.x, mid.y, rope_r * 2.3))
    wraps, m = 3.5, 70
    band = []
    for k in range(m + 1):
        t = k / m
        w = TAU * wraps * t
        band.append(centre + radial * math.cos(w) * 0.023 + Vector((0, 0, math.sin(w) * 0.021))
                    + along * (t - 0.5) * 0.034)
    strand(band, rope_r * 0.62, 7, pitch * 0.65, 3.0)
    for _ in range(90):                                     # stray fibre ends
        p, (t, nn, b) = rnd.choice(list(zip(pts, transport(pts))))
        a = rnd.uniform(0, TAU)
        o = nn * math.cos(a) + b * math.sin(a)
        base = p + o * rope_r * 0.9
        if base.z + o.z * 0.012 < 0.0:
            continue
        tip = base + (o * 0.55 + t * rnd.choice((-1, 1))).normalized() * rnd.uniform(0.008, 0.019)
        side = t.cross(o).normalized() * 0.00045
        tri = [bm.verts.new(base - side), bm.verts.new(base + side), bm.verts.new(tip)]
        for x in tri:
            x[layer] = (1.0, 0.0, rnd.uniform(0.0, 2.0))
        bm.faces.new(tri)
        bm.faces.new([bm.verts.new(x.co) for x in reversed(tri)])
    _clear(name)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    # the back faces made new verts without the attribute: give them a plain straw value
    data = me.attributes["rope"].data
    for item in data:
        if item.vector.length < 1e-6:
            item.vector = (1.0, 0.0, 0.5)
    return me


def item_rope(seed=3):
    me = rope_mesh("SM_Item_Rope", seed)
    ob = link(bpy.data.objects.new(me.name, me), collection("Items"))
    ob.data.materials.append(rope_material("SRC_Rope"))
    _bake_item("Item_Rope", ob, 1024, max_smooth=0.12, ao_strength=0.65)
    return ob


ITEMS.update({"grass": item_grass, "rope": item_rope})

print("le_fiber loaded")


def preview_copy(ob):
    """Front sheets only, with face normals: Cycles shows coincident two-sided sheets black, Unity does not."""
    me = ob.data.copy()
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index % 2], context='FACES')
    bm.to_mesh(me)
    bm.free()
    if "custom_normal" in me.attributes:
        me.attributes.remove(me.attributes["custom_normal"])
    _clear("pv_" + ob.name)
    return link(bpy.data.objects.new("pv_" + ob.name, me), collection("Preview"))
