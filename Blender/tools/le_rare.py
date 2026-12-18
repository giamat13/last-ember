"""Rare prizes: New Year meteorite and its crater, the moon amulet (bone disc with an engraved wolf), the eclipse
handprints and the polished hearth stone.
Each is its own look. Loaded by le_all.py (uses le_blend, le_items and le_plants helpers). Fronts face Blender -Y."""
import math
import random
import bpy
import bmesh
from mathutils import Vector, Matrix, noise

METEOR_FACE_Y = -0.052      # the flat scratched face of the meteorite (Blender -Y = Unity +Z front)
METEOR_FACE_Z = 0.062       # centre height of that face


def _voronoi_pits(p, scale, depth, seed=0.0):
    """Thumbprint dimples (regmaglypts): deepest at a cell's middle, sharp ridges between cells."""
    d, _ = noise.voronoi(p * scale + Vector((seed, seed * 0.7, seed * 1.3)), distance_metric='DISTANCE')
    f1, f2 = d[0], d[1]
    edge = min(1.0, (f2 - f1) * 2.2)           # 0 on a ridge, 1 in a pit's middle
    return -depth * edge * edge


def _ico(radius, subdiv):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    return bm


def meteorite_material(name):
    """Fusion crust: black-brown glassy skin with flow lines, rust in the pits, bright iron grains where it chipped."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    big = noise3(nt, v, 9.0, 5.0, 0.62)
    flow = wave(nt, ocoords(nt, (1.0, 1.0, 3.0)), 30.0, 'BANDS', 'Z', 9.0, 4.0)
    grains = vor3(nt, v, 260.0)
    chips = noise3(nt, v, 22.0, 3.0, 0.5)
    col = ramp(nt, big.outputs['Fac'], [(0.3, (0.018, 0.016, 0.014)), (0.55, (0.045, 0.036, 0.028)), (0.8, (0.09, 0.055, 0.03))])
    col = mixc(nt, _m(nt, 'MULTIPLY', flow.outputs['Fac'], 0.25), col, (0.11, 0.085, 0.06))
    # rust bloom where water sat in the hollows
    rust = mrange(nt, chips.outputs['Fac'], 0.62, 0.7, smooth=True)
    col = mixc(nt, _m(nt, 'MULTIPLY', rust, 0.7), col, (0.22, 0.09, 0.035))
    # iron grains glinting through the crust
    grain = mrange(nt, grains.outputs['Distance'], 0.12, 0.05, smooth=True)
    grain = _m(nt, 'MULTIPLY', grain, mrange(nt, chips.outputs['Fac'], 0.42, 0.5, smooth=True))
    col = mixc(nt, grain, col, (0.62, 0.6, 0.56))
    rough = _m(nt, 'SUBTRACT', 0.5, _m(nt, 'MULTIPLY', grain, 0.32))
    # the knapped face shows the inside: grey stone thick with iron grains, no crust
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(v, sep.inputs[0])
    face = mrange(nt, sep.outputs['Y'], METEOR_FACE_Y + 0.0012, METEOR_FACE_Y + 0.0003, smooth=True)
    inner_grains = mrange(nt, vor3(nt, v, 520.0).outputs['Distance'], 0.2, 0.08, smooth=True)
    inner = ramp(nt, noise3(nt, v, 80.0, 4.0, 0.6).outputs['Fac'], [(0.3, (0.07, 0.068, 0.064)), (0.7, (0.14, 0.13, 0.12))])
    inner = mixc(nt, inner_grains, inner, (0.6, 0.58, 0.55))
    # hairline cracks in the crust, still glowing with the heat of the fall (an emission map, baked apart)
    cr = vor3(nt, ocoords(nt), 38.0, 'DISTANCE_TO_EDGE')
    crack = mrange(nt, cr.outputs['Distance'], 0.014, 0.004, smooth=True)
    crack = _m(nt, 'MULTIPLY', crack, mrange(nt, noise3(nt, v, 6.0, 2.0, 0.5).outputs['Fac'], 0.45, 0.55, smooth=True))
    crack = _m(nt, 'MULTIPLY', crack, _m(nt, 'SUBTRACT', 1.0, face))
    col = mixc(nt, crack, col, (0.02, 0.008, 0.004))
    em = mixc(nt, crack, (0.0, 0.0, 0.0), (1.0, 0.32, 0.06))
    nt.links.new(em, inp(bsdf, 'Emission Color'))
    inp(bsdf, 'Emission Strength').default_value = 1.0
    col = mixc(nt, face, col, inner)
    rough = mixc(nt, face, rough, (0.38, 0.38, 0.38))
    finish(nt, bsdf, col, rough, big.outputs['Fac'], 0.35, 0.002)
    return m


def item_meteorite(seed=11):
    """A fist-and-a-half chunk of star iron and stone (~18 cm): lumpy, thumbprint-pitted, one face ground flat
    where the years are scratched (the text is laid on in Unity)."""
    rnd = random.Random(seed)
    name = "SM_Item_Meteorite"
    _clear(name)
    _clear("HP_Meteorite")
    bm = _ico(1.0, 6)
    off = Vector((seed * 3.1, seed * 1.7, seed * 0.9))
    for v in bm.verts:
        n = v.co.normalized()
        r = 1.0 + 0.16 * noise.noise(n * 1.3 + off) + 0.06 * noise.noise(n * 3.5 + off)
        p = Vector((n.x * 0.092, n.y * 0.07, n.z * 0.058)) * r
        p += n * (_voronoi_pits(n, 5.5, 0.009, seed) + _voronoi_pits(n, 13.0, 0.0028, seed + 4))
        v.co = p + Vector((0, 0, 0.058))
    # the flat face: knapped flat with a hammer stone so the years could be cut into it
    for v in bm.verts:
        if v.co.y < METEOR_FACE_Y:
            t = min(1.0, (METEOR_FACE_Y - v.co.y) / 0.02)
            v.co.y = METEOR_FACE_Y - 0.0006 * noise.noise(v.co * 160.0) * (1.0 - t)
    # a flat bottom to rest on
    for v in bm.verts:
        if v.co.z < 0.006:
            v.co.z = 0.006 * (1.0 - 0.5 * min(1.0, (0.006 - v.co.z) / 0.01))
    bm.normal_update()
    high = mesh_object("HP_Meteorite", bm)
    shade_smooth(high)
    low = duplicate(high, name, collection("Items"))
    decimate(low, 0.12)
    low.modifiers.new("Tri", 'TRIANGULATE')
    apply_modifiers(low)
    low.data.materials.clear()
    low.data.materials.append(meteorite_material("SRC_Meteorite"))
    high.data.materials.append(low.data.materials[0])
    smart_uv(low, angle=60, margin=0.006)
    em = new_image("T_Item_Meteorite_Emission", 1024)
    bake(low, None, 'EMIT', em)
    save_png(em, em.name)
    bake_set(low, high, "Item_Meteorite", size=1024, ao=True, rough=True, ao_strength=0.75, max_smooth=0.55,
             extrusion=0.006)
    high.hide_set(True)
    high.hide_render = True
    return low


def _radius_socket(nt, v):
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(v, sep.inputs[0])
    comb = nt.nodes.new('ShaderNodeCombineXYZ')
    nt.links.new(sep.outputs['X'], comb.inputs['X'])
    nt.links.new(sep.outputs['Y'], comb.inputs['Y'])
    vm = nt.nodes.new('ShaderNodeVectorMath')
    vm.operation = 'LENGTH'
    nt.links.new(comb.outputs[0], vm.inputs[0])
    return vm.outputs['Value'], sep


def crater_material(name):
    """Fresh impact: glassy black fused earth in the pit, scorched walls, a torn rim of raw soil, grey ash thrown out."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    r, sep = _radius_socket(nt, v)
    n_big = noise3(nt, v, 1.6, 5.0, 0.6)
    n_fine = noise3(nt, v, 14.0, 6.0, 0.6)
    # wobble the zones so no ring is a perfect circle
    rw = _m(nt, 'ADD', r, _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', n_big.outputs['Fac'], 0.5), 0.5))
    soil = ramp(nt, n_fine.outputs['Fac'], [(0.3, (0.07, 0.05, 0.034)), (0.55, (0.13, 0.095, 0.062)), (0.75, (0.2, 0.15, 0.1))])
    pebbles = mrange(nt, vor3(nt, ocoords(nt), 60.0).outputs['Distance'], 0.12, 0.05, smooth=True)
    soil = mixc(nt, _m(nt, 'MULTIPLY', pebbles, 0.6), soil, (0.3, 0.28, 0.25))
    burnt = ramp(nt, n_fine.outputs['Fac'], [(0.3, (0.035, 0.03, 0.026)), (0.7, (0.08, 0.065, 0.05))])
    glass = vor3(nt, ocoords(nt), 26.0, 'F1')
    fused = ramp(nt, glass.outputs['Distance'], [(0.0, (0.006, 0.006, 0.007)), (0.5, (0.014, 0.013, 0.012)), (0.9, (0.035, 0.028, 0.022))])
    ash = ramp(nt, n_fine.outputs['Fac'], [(0.3, (0.15, 0.145, 0.14)), (0.7, (0.24, 0.23, 0.22))])
    # rays of ash and soil thrown out (radial streaks), heavier towards +X where it came in low
    comb = nt.nodes.new('ShaderNodeCombineXYZ')
    nt.links.new(sep.outputs['X'], comb.inputs['X']); nt.links.new(sep.outputs['Y'], comb.inputs['Y'])
    dirn = nt.nodes.new('ShaderNodeVectorMath'); dirn.operation = 'NORMALIZE'
    nt.links.new(comb.outputs[0], dirn.inputs[0])
    rays = noise3(nt, dirn.outputs[0], 5.0, 3.0, 0.6)
    ray_mask = _m(nt, 'MULTIPLY', mrange(nt, rays.outputs['Fac'], 0.52, 0.66, smooth=True),
                  mrange(nt, rw, 2.4, 1.35, smooth=True))
    ray_mask = _m(nt, 'MULTIPLY', ray_mask, mrange(nt, n_fine.outputs['Fac'], 0.35, 0.6))
    col = mixc(nt, mrange(nt, rw, 2.2, 1.6, smooth=True), soil, burnt)             # scorch reaches past the rim
    col = mixc(nt, _m(nt, 'MULTIPLY', ray_mask, 0.6), col, ash)
    col = mixc(nt, mrange(nt, rw, 1.55, 1.25, smooth=True), col, soil)               # the torn rim: raw soil
    col = mixc(nt, mrange(nt, rw, 1.15, 0.85, smooth=True), col, burnt)              # the wall: scorched
    col = mixc(nt, mrange(nt, rw, 0.75, 0.45, smooth=True), col, fused)              # the pit: fused black glass
    rough = mrange(nt, rw, 0.75, 0.45, 0.92, 0.25, smooth=True)
    finish(nt, bsdf, col, rough, _m(nt, 'ADD', n_fine.outputs['Fac'], _m(nt, 'MULTIPLY', pebbles, 0.5)), 0.8, 0.02)
    return m


def _vec(nt, x, y, z):
    c = nt.nodes.new('ShaderNodeCombineXYZ')
    for i, val in enumerate((x, y, z)):
        _sock(nt, val, c.inputs[i])
    return c.outputs[0]


def _crater_height(x, y, rnd_off):
    """Height (m) of the ground the star threw up, at a point; 0 = the world's ground."""
    a = math.atan2(y, x)
    r = math.hypot(x, y) * (1.0 + 0.08 * noise.noise(Vector((math.cos(a), math.sin(a), 0.0)) * 1.7 + rnd_off))
    r *= 1.0 - 0.1 * max(0.0, math.cos(a))          # came in low from -X: the far (+X) side is thrown further
    def ss(a0, a1, t):
        t = min(1.0, max(0.0, (t - a0) / (a1 - a0)))
        return t * t * (3 - 2 * t)
    floor = 0.03 + 0.015 * noise.noise(Vector((x, y, 0.0)) * 6.0 + rnd_off)
    rim = 0.42 + 0.1 * noise.noise(Vector((x, y, 0.0)) * 2.2 + rnd_off)
    h = floor + (rim - floor) * ss(0.55, 1.25, r)                    # inner wall up to the rim
    h -= (rim + 0.05) * ss(1.3, 2.35, r)                             # outer slope down under the ground
    h += 0.025 * noise.noise(Vector((x, y, 0.5)) * 9.0 + rnd_off)    # clods and torn sod
    torn = ss(0.8, 1.2, r) * (1.0 - ss(1.5, 2.0, r))                 # the rim is broken up into chunks
    h += torn * (0.07 * noise.noise(Vector((x, y, 1.5)) * 4.5 + rnd_off) + 0.03 * noise.noise(Vector((x, y, 2.5)) * 14.0 + rnd_off))
    return h


def prop_crater(seed=21):
    """The New Year crater: ~3.2 m across, a raised torn rim ~35 cm high around a fused black pit (it stands on
    the ground, its outer skirt sinks under it). Ejected clods and stones lie around, thrown further to +X."""
    rnd = random.Random(seed)
    name = "SM_Rare_Crater"
    _clear(name)
    off = Vector((seed * 1.3, seed * 0.4, 0.0))
    bm = bmesh.new()
    rings, segs, rmax = 34, 72, 2.4
    grid = []
    centre = bm.verts.new((0.0, 0.0, _crater_height(0.0, 0.0, off)))
    for i in range(1, rings + 1):
        rr = rmax * (i / rings) ** 1.25
        row = []
        for j in range(segs):
            a = 2 * math.pi * j / segs
            x, y = rr * math.cos(a), rr * math.sin(a)
            row.append(bm.verts.new((x, y, _crater_height(x, y, off))))
        grid.append(row)
    for j in range(segs):
        bm.faces.new((centre, grid[0][j], grid[0][(j + 1) % segs]))
    for i in range(rings - 1):
        for j in range(segs):
            k = (j + 1) % segs
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][k], grid[i][k]))
    # thrown-out clods and stones
    for c in range(16):
        a = rnd.uniform(-1.4, 1.4) if c < 11 else rnd.uniform(0, 2 * math.pi)
        rr = rnd.uniform(1.6, 3.2)
        size = rnd.uniform(0.05, 0.14)
        x, y = rr * math.cos(a), rr * math.sin(a)
        geo = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=size)
        for v in geo['verts']:
            v.co.x *= rnd.uniform(0.8, 1.3); v.co.z *= rnd.uniform(0.5, 0.8)
            v.co += v.co.normalized() * size * 0.25 * noise.noise(v.co * 30.0 + Vector((c, c, c)))
            v.co += Vector((x, y, max(0.0, _crater_height(x, y, off)) + size * 0.2))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new(name, bm, [crater_material("SRC_Crater")], smooth_angle=50)
    ob.modifiers.new("Tri", 'TRIANGULATE')
    apply_modifiers(ob)
    smart_uv(ob, angle=66, margin=0.004)
    bake_set(ob, None, "Rare_Crater", size=1024, ao=True, rough=True, ao_strength=0.8, max_smooth=0.6)
    return ob


# ---------------------------------------------------------------- painted textures (numpy)

def _np():
    import numpy as np
    return np


def _up(g, n):
    """Smooth bilinear upsample of a square grid to n x n."""
    np = _np()
    k = g.shape[0] - 1
    t = np.linspace(0, k - 1e-4, n)
    i = t.astype(int)
    f = t - i
    f = f * f * (3 - 2 * f)
    a, b, c, d = g[i][:, i], g[i + 1][:, i], g[i][:, i + 1], g[i + 1][:, i + 1]
    fy, fx = f[:, None], f[None, :]
    return (a * (1 - fy) + b * fy) * (1 - fx) + (c * (1 - fy) + d * fy) * fx


def _fbm(n, seed, base=6, octaves=5, gain=0.5):
    np = _np()
    rng = np.random.default_rng(seed)
    acc, amp, tot = np.zeros((n, n), np.float32), 1.0, 0.0
    for o in range(octaves):
        acc += amp * _up(rng.random((base * 2 ** o + 1,) * 2).astype(np.float32), n)
        tot += amp
        amp *= gain
    return acc / tot


def _catmull(pts, steps=6):
    """A smooth line through the points (Catmull-Rom)."""
    if len(pts) < 3:
        return pts
    P = [pts[0]] + list(pts) + [pts[-1]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = (Vector((*P[j], 0.0)) for j in (i - 1, i, i + 1, i + 2))
        for k in range(steps):
            t = k / steps
            q = 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)
            out.append((q.x, q.y))
    out.append(pts[-1])
    return out


def _stroke_dist(X, Y, pts):
    """Distance from every pixel point to a polyline."""
    np = _np()
    d = np.full(X.shape, 1e9, np.float32)
    for (ax, ay), (bx, by) in zip(pts[:-1], pts[1:]):
        dx, dy = bx - ax, by - ay
        L2 = dx * dx + dy * dy or 1e-12
        t = np.clip(((X - ax) * dx + (Y - ay) * dy) / L2, 0.0, 1.0)
        d = np.minimum(d, np.hypot(X - ax - t * dx, Y - ay - t * dy))
    return d


def _image(name, rgba, non_color=False):
    """A Blender image from an (H, W, 4) array (row 0 = bottom)."""
    np = _np()
    h, w = rgba.shape[:2]
    if name in bpy.data.images:
        bpy.data.images.remove(bpy.data.images[name])
    img = bpy.data.images.new(name, w, h, alpha=True)
    if non_color:
        img.colorspace_settings.name = 'Non-Color'     # before the pixels: changing it later clears them
    img.pixels.foreach_set(np.ascontiguousarray(rgba, np.float32).ravel())
    return img


def _normal_from_height(h, strength):
    np = _np()
    gy, gx = np.gradient(h)
    n = np.dstack((-gx * strength, -gy * strength, np.ones_like(h)))
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    out = np.ones(h.shape + (4,), np.float32)
    out[..., :3] = n * 0.5 + 0.5
    return out


# ---------------------------------------------------------------- moon amulet

AMULET_R = 0.026        # disc radius (m)
AMULET_T = 0.005        # thickness
AMULET_HOLE = (0.0, 0.0195, 0.0026)   # x, z, radius of the cord hole


def _wolf_strokes():
    """The engraving in mm on the front face: a wolf sitting, howling up at two full moons (one inside the other:
    the night the sky's moon and the world's moon are full together), song lines between, a ring of dots."""
    def tr(pts):   # drawn facing left, then turned to face the moons on the right and fitted in
        return [(-x * 0.78 - 4.0, z * 0.78 - 4.2) for x, z in pts]
    body = [(-7, -18), (-8, -11), (-8, -4), (-9, 0), (-9.2, 5), (-11, 9), (-15, 15), (-13, 15.2), (-15.6, 17.2),
            (-11, 16.2), (-8, 14.6), (-7, 16.6), (-5.6, 19.6), (-4.2, 14.2), (-2, 11), (1, 6), (5, 1.5), (9, -3.5),
            (12, -8.5), (12.3, -13.5), (10, -18)]
    strokes = [tr(body)]
    for s in ([(-9.5, -18), (-3, -18)], [(-4, -18), (-4.6, -10), (-5.2, -5)], [(2, -18), (4.2, -13), (7, -9.4), (10.2, -7.2)],
              [(2, -18), (8, -18)], [(10, -17.4), (13.5, -17.7), (16.2, -16.2), (17.2, -13.8), (16.2, -12.2)],
              [(-4.5, -6), (0.5, -7.2), (4, -9.4)],
              # fur: short ticks down the neck and chest, along the back and the haunch
              [(-9.6, 2), (-8.2, 1.2)], [(-9.8, 5), (-8.4, 4)], [(-10.4, 7.6), (-9, 6.6)], [(-7.6, -1.5), (-6.6, -2.4)],
              [(-1, 9.4), (-0.2, 8)], [(2.4, 4.6), (3, 3.2)], [(5.8, 0.6), (6.2, -0.8)], [(9, -5), (9, -6.6)],
              [(8, -12), (8.8, -13.6)], [(5.4, -11), (6, -12.6)],
              # ear inner line, mouth line
              [(-6.6, 16.8), (-5.8, 18.4)], [(-13.2, 15.4), (-10.8, 14.6)]):
        strokes.append(tr(_catmull(s, 5) if len(s) > 2 else s))
    strokes[0] = _catmull(strokes[0], 4)
    dots = [tr([(-9.2, 13.2)])[0]]   # the eye
    moon_c, r1, r2 = (13.4, 13.6), 4.6, 2.9
    for rr in (r1, r2):
        strokes.append([(moon_c[0] + rr * math.cos(a / 40 * 2 * math.pi), moon_c[1] + rr * math.sin(a / 40 * 2 * math.pi))
                        for a in range(41)])
    # the song: three short arcs rising from the muzzle to the moons
    mz = tr([(-15.4, 16.6)])[0]
    for k, rr in enumerate((1.5, 2.5, 3.5)):
        a0, a1 = math.radians(15), math.radians(70)
        strokes.append([(mz[0] + rr * math.cos(a0 + (a1 - a0) * i / 8), mz[1] + rr * math.sin(a0 + (a1 - a0) * i / 8))
                        for i in range(9)])
    for i in range(44):
        a = i / 44 * 2 * math.pi
        x, z = 23.3 * math.cos(a), 23.3 * math.sin(a)
        if (abs(x) < 5.0 and z > 15) or math.hypot(x - moon_c[0], z - moon_c[1]) < r1 + 1.6:   # room for the hole, the moons
            continue
        dots.append((x, z))
    return strokes, dots


def _amulet_texture(size=1024):
    """Polished bone with the wolf cut in fine lines and rubbed with charcoal; a leather strip for the cord.
    UV layout: front face [0,.5]^2, back face [.5,1]x[0,.5], edge band v .52-.68, cord v .8-.95."""
    np = _np()
    n = size
    v, u = np.mgrid[0:n, 0:n].astype(np.float32) / n
    big, fine, fine2 = _fbm(n, 1, 5), _fbm(n, 2, 40, 4), _fbm(n, 3, 120, 3)
    bone = np.dstack([0.83 + 0.07 * (big - 0.5), 0.79 + 0.07 * (big - 0.5), 0.68 + 0.08 * (big - 0.5)])
    bone *= (0.94 + 0.1 * fine)[..., None]
    stain = np.clip((big - 0.62) * 4, 0, 1)[..., None]                       # yellowed where it lay against skin
    bone = bone * (1 - 0.35 * stain) + np.array([0.7, 0.58, 0.38]) * 0.35 * stain
    col = bone.copy()
    smooth = 0.62 + 0.1 * (fine - 0.5)
    height = 0.012 * (fine2 - 0.5)
    # the front: grooves in mm space
    R = AMULET_R * 1000.0
    front = (u < 0.5) & (v < 0.5)
    X = (u - 0.25) / 0.24 * R
    Y = (v - 0.25) / 0.24 * R
    strokes, dots = _wolf_strokes()
    d = np.full((n, n), 1e9, np.float32)
    for s in strokes:
        d = np.minimum(d, _stroke_dist(X, Y, s))
    g = np.clip(1.0 - d / 0.42, 0.0, 1.0)
    g = g * g * (3 - 2 * g)
    for dx, dz in dots:
        dd = np.hypot(X - dx, Y - dz)
        g = np.maximum(g, np.clip(1.0 - dd / (0.5 if (dx, dz) != dots[0] else 0.65), 0.0, 1.0) ** 0.7)
    g = np.where(front, g, 0.0)
    rr = np.hypot(X, Y) / R
    # grime: darker in the old handling marks near the rim and around the hole
    grime = np.where(front, np.clip((rr - 0.86) * 6, 0, 1) * 0.25, 0.0)
    soot = np.array([0.11, 0.085, 0.065])
    col = col * (1 - g[..., None] * 0.9) + soot * g[..., None] * 0.9
    col *= (1 - grime)[..., None]
    smooth = smooth * (1 - g) + 0.2 * g
    height -= 0.35 * g
    # the back: plain, a few old scratches
    back = (u >= 0.5) & (v < 0.5)
    rng = random.Random(4)
    Xb, Yb = (0.75 - u) / 0.24 * R, (v - 0.25) / 0.24 * R
    sc = np.full((n, n), 1e9, np.float32)
    for k in range(14):
        a = rng.uniform(0, math.pi); c = (rng.uniform(-14, 14), rng.uniform(-14, 14)); L = rng.uniform(3, 9)
        sc = np.minimum(sc, _stroke_dist(Xb, Yb, [(c[0] - L * math.cos(a), c[1] - L * math.sin(a)), (c[0] + L * math.cos(a), c[1] + L * math.sin(a))]))
    sg = np.where(back, np.clip(1.0 - sc / 0.12, 0, 1), 0.0) * 0.5
    col *= (1 - 0.25 * sg)[..., None]
    height -= 0.08 * sg
    # the cord: greased hide thong, darkened by handling
    cord = (v > 0.78)
    leather = np.dstack([0.17 + 0.06 * fine, 0.105 + 0.04 * fine, 0.06 + 0.025 * fine]) * (0.85 + 0.3 * fine2)[..., None]
    col = np.where(cord[..., None], leather, col)
    smooth = np.where(cord, 0.28 + 0.1 * fine2, smooth)
    height = np.where(cord, 0.05 * fine2, height)
    rgba = np.dstack([np.clip(col, 0, 1), np.clip(smooth, 0, 0.75)]).astype(np.float32)
    nor = _normal_from_height(height, 6.0)
    return rgba, nor


def item_moon_amulet():
    """The double full moon's gift: a hand-ground bone disc (5.2 cm) with a wolf howling at two moons cut into
    its front, on a greased hide thong knotted above the hole. Stands in the XZ plane, front = -Y."""
    np = _np()
    name = "SM_Item_MoonAmulet"
    _clear(name)
    _clear("AmuletTmp")
    R, t = AMULET_R, AMULET_T
    segs, lip = 72, 0.0013
    dome = 0.0004
    prof = []                                           # (radius fraction of the outline, y) from front to back
    for f in (0.0, 0.18, 0.36, 0.54, 0.7, 0.84, 0.95):
        rr = f * (R - lip)
        prof.append((rr / R, -(t / 2 + dome * (1 - (rr / R) ** 2))))
    for k in (1, 2, 3, 4):
        a = k / 4 * math.pi / 2
        prof.append(((R - lip + lip * math.sin(a)) / R, -(t / 2) * math.cos(a)))
    prof += [(f, -y) for f, y in reversed(prof[:-1])]
    bm = bmesh.new()
    rings = []
    for f, y in prof:
        if f == 0.0:
            rings.append([bm.verts.new((0.0, y, 0.0))])
            continue
        ring = []
        for j in range(segs):
            a = 2 * math.pi * j / segs
            wob = 1.0 + 0.012 * noise.noise(Vector((math.cos(a) * 1.5, math.sin(a) * 1.5, 0.3)))
            ring.append(bm.verts.new((R * f * wob * math.cos(a), y, R * f * wob * math.sin(a))))
        rings.append(ring)
    for i in range(len(rings) - 1):
        A, B = rings[i], rings[i + 1]
        for j in range(segs):
            k = (j + 1) % segs
            if len(A) == 1:
                bm.faces.new((A[0], B[k], B[j]))
            elif len(B) == 1:
                bm.faces.new((A[j], A[k], B[0]))
            else:
                bm.faces.new((A[j], A[k], B[k], B[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = mesh_object(name, bm, collection("Items"))
    # the hole, drilled from both sides (a little wider at each face, worn smooth by the cord)
    hb = bmesh.new()
    bmesh.ops.create_cone(hb, cap_ends=True, segments=24, radius1=AMULET_HOLE[2] * 1.25, radius2=AMULET_HOLE[2] * 1.25, depth=0.02)
    for vv in hb.verts:
        y = vv.co.z
        vv.co = Vector((vv.co.x, y, vv.co.y))
        sq = 0.8 + 0.2 * min(1.0, abs(y) / (t * 0.5))       # hourglass: narrowest in the middle
        vv.co.x *= sq; vv.co.z *= sq
        vv.co += Vector((AMULET_HOLE[0], 0.0, AMULET_HOLE[1]))
    cutter = mesh_object("AmuletTmp_Hole", hb)
    bo = ob.modifiers.new("Hole", 'BOOLEAN')
    bo.operation = 'DIFFERENCE'; bo.solver = 'EXACT'; bo.object = cutter
    apply_modifiers(ob)
    bpy.data.objects.remove(cutter, do_unlink=True)
    # the thong: through the hole, both sides up to a knot, two ends going on up to the neck
    hz = AMULET_HOLE[1] + AMULET_HOLE[2] - 0.0011
    cd = bpy.data.curves.new("AmuletTmp_Cord", 'CURVE')
    cd.dimensions = '3D'; cd.bevel_depth = 0.00105; cd.bevel_resolution = 2; cd.resolution_u = 10
    def spline(pts, closed=False):
        sp = cd.splines.new('BEZIER')
        sp.bezier_points.add(len(pts) - 1)
        for bp, p in zip(sp.bezier_points, pts):
            bp.co = p; bp.handle_left_type = bp.handle_right_type = 'AUTO'
        sp.use_cyclic_u = closed
    spline([(0.0, -0.0038, hz + 0.0004), (0.0, 0.0, hz), (0.0, 0.0038, hz + 0.0004), (0.0004, 0.0034, hz + 0.008),
            (0.0006, 0.0012, hz + 0.0165), (0.0006, -0.0012, hz + 0.0165), (0.0004, -0.0034, hz + 0.008)], closed=True)
    knot = (0.0006, 0.0, hz + 0.0185)
    spline([knot, (-0.004, 0.0006, hz + 0.026), (-0.0085, 0.0012, hz + 0.036), (-0.0115, 0.0018, hz + 0.047)])
    spline([knot, (0.0045, -0.0004, hz + 0.0255), (0.009, -0.0008, hz + 0.0355), (0.0125, -0.001, hz + 0.046)])
    cob = bpy.data.objects.new("AmuletTmp_Cord", cd)
    bpy.context.scene.collection.objects.link(cob)
    select_only(cob); bpy.context.view_layer.objects.active = cob
    bpy.ops.object.convert(target='MESH')
    kb = bmesh.new()
    bmesh.ops.create_icosphere(kb, subdivisions=2, radius=0.0027)
    for vv in kb.verts:
        vv.co.z *= 0.85
        vv.co += vv.co.normalized() * 0.0006 * noise.noise(vv.co * 900.0)
        vv.co += Vector(knot)
    kob = mesh_object("AmuletTmp_Knot", kb)
    # slot 0 = bone, slot 1 = cord: tells the faces apart after the join (one material in the end)
    tmp_bone = bpy.data.materials.get("AmuletTmp_Bone") or bpy.data.materials.new("AmuletTmp_Bone")
    tmp_cord = bpy.data.materials.get("AmuletTmp_Cord") or bpy.data.materials.new("AmuletTmp_Cord")
    ob.data.materials.clear(); ob.data.materials.append(tmp_bone); ob.data.materials.append(tmp_cord)
    for o in (cob, kob):
        o.data.materials.clear(); o.data.materials.append(tmp_bone); o.data.materials.append(tmp_cord)
        for poly in o.data.polygons:
            poly.material_index = 1
    select_only(ob, cob, kob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.join()
    shade_smooth(ob, 35)
    ob.modifiers.new("Tri", 'TRIANGULATE')
    apply_modifiers(ob)
    # UVs: front/back planar, edge band by angle, cord strip
    me = ob.data
    uvl = me.uv_layers.new(name="UVMap") if not me.uv_layers else me.uv_layers[0]
    bm2 = bmesh.new(); bm2.from_mesh(me)
    uv = bm2.loops.layers.uv.active
    for fc in bm2.faces:
        is_cord = fc.material_index == 1
        fc.material_index = 0
        n = fc.normal
        for lp in fc.loops:
            p = lp.vert.co
            if is_cord:
                lp[uv].uv = ((p.z * 40.0 + math.atan2(p.y, p.x) * 0.05) % 0.96 + 0.02, 0.8 + 0.15 * (0.5 + 0.5 * math.sin(p.x * 900.0)))
            elif n.y < -0.6:
                lp[uv].uv = (0.25 + p.x / R * 0.24, 0.25 + p.z / R * 0.24)
            elif n.y > 0.6:
                lp[uv].uv = (0.75 - p.x / R * 0.24, 0.25 + p.z / R * 0.24)
            else:
                a = (math.atan2(p.z, p.x) / (2 * math.pi)) % 1.0
                lp[uv].uv = (0.02 + a * 0.96, 0.6 + p.y / t * 0.14)
    # fix the seam on the edge band: faces spanning the wrap
    for fc in bm2.faces:
        us = [lp[uv].uv.x for lp in fc.loops]
        if 0.52 < min(lp[uv].uv.y for lp in fc.loops) < 0.7 and max(us) - min(us) > 0.5:
            for lp in fc.loops:
                if lp[uv].uv.x < 0.5:
                    lp[uv].uv.x += 0.96
    bm2.to_mesh(me); bm2.free()
    rgba, nor = _amulet_texture(1024)
    col = _image("T_Item_MoonAmulet_BaseColor", rgba)
    nimg = _image("T_Item_MoonAmulet_Normal", nor, non_color=True)
    save_png(col, col.name); save_png(nimg, nimg.name)
    me.transform(Matrix.Translation((0.0, 0.0, R)))
    me.materials.clear()
    me.materials.append(baked_material("M_Item_MoonAmulet", col, nimg))
    return ob


# ---------------------------------------------------------------- hearth stone

def hearth_stone_material(name):
    """River-polished black basalt: near black with a faint grain, sparse pale crystals and one thin quartz
    ring all the way round (a 'wishing stone'), glassy smooth except the ring."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    g = noise3(nt, v, 40.0, 6.0, 0.6)
    col = ramp(nt, g.outputs['Fac'], [(0.3, (0.010, 0.010, 0.012)), (0.7, (0.032, 0.030, 0.030))])
    xtal = vor3(nt, ocoords(nt, (1.0, 1.0, 1.0), (3.1, 1.7, 0.4)), 260.0)
    sparse = mrange(nt, noise3(nt, v, 30.0, 2.0).outputs['Fac'], 0.58, 0.66, smooth=True)
    dots = _m(nt, 'MULTIPLY', mrange(nt, xtal.outputs['Distance'], 0.09, 0.03), sparse)
    col = mixc(nt, dots, col, (0.22, 0.21, 0.2))
    # the ring: a tilted plane through the stone, wobbled by noise
    dp = nt.nodes.new('ShaderNodeVectorMath'); dp.operation = 'DOT_PRODUCT'
    nt.links.new(v, dp.inputs[0]); dp.inputs[1].default_value = (0.9, 0.25, 0.36)
    wob = noise3(nt, v, 25.0, 3.0)
    d = _m(nt, 'ADD', dp.outputs['Value'], _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', wob.outputs['Fac'], 0.5), 0.006))
    ring = mrange(nt, _m(nt, 'ABSOLUTE', d), 0.0016, 0.0007, smooth=True)
    col = mixc(nt, ring, col, (0.72, 0.70, 0.64))
    rough = mixc(nt, ring, (0.07, 0.07, 0.07), (0.3, 0.3, 0.3))
    finish(nt, bsdf, col, rough, ring, 0.15, 0.0003)
    return m


def prop_hearth_stone(seed=5):
    """One polished black stone (~12 cm) laid at the hearth for every 100 days the fire never went out."""
    name = "SM_Prop_HearthStone"
    _clear(name)
    _clear("HP_HearthStone")
    bm = _ico(1.0, 5)
    off = Vector((seed * 2.3, seed * 0.7, seed * 1.9))
    for v in bm.verts:
        n = v.co.normalized()
        r = 1.0 + 0.07 * noise.noise(n * 1.2 + off) + 0.025 * noise.noise(n * 2.6 + off)
        v.co = Vector((n.x * 0.06, n.y * 0.044, n.z * 0.027)) * r
    for v in bm.verts:            # sits flat-ish, worn by the river on its underside too
        if v.co.z < -0.017:
            v.co.z = -0.017 + (v.co.z + 0.017) * 0.35
    zmin = min(v.co.z for v in bm.verts)
    for v in bm.verts:
        v.co.z -= zmin
    bm.normal_update()
    high = mesh_object("HP_HearthStone", bm)
    shade_smooth(high)
    low = duplicate(high, name, collection("Items"))
    decimate(low, 0.2)
    low.modifiers.new("Tri", 'TRIANGULATE')
    apply_modifiers(low)
    low.data.materials.clear()
    low.data.materials.append(hearth_stone_material("SRC_HearthStone"))
    high.data.materials.append(low.data.materials[0])
    smart_uv(low, angle=60, margin=0.006)
    bake_set(low, high, "Prop_HearthStone", size=512, ao=True, rough=True, ao_strength=0.4, max_smooth=0.92,
             extrusion=0.004)
    high.hide_set(True)
    high.hide_render = True
    return low


# ---------------------------------------------------------------- eclipse handprints (red ochre on rock)

def _hand_sdf(X, Y, cx, cy, s, flip=False):
    """Signed distance (texture units) to a left hand, fingers up, centred on the palm. flip = right hand."""
    np = _np()
    xs = -1.0 if flip else 1.0
    U = (X - cx) / s * xs
    V = (Y - cy) / s
    d = (np.sqrt((U / 0.15) ** 2 + (V / 0.165) ** 2) - 1.0) * 0.15          # palm
    fingers = [([(-0.10, 0.13), (-0.13, 0.30), (-0.145, 0.43)], 0.036),     # index
               ([(-0.02, 0.15), (-0.025, 0.34), (-0.03, 0.48)], 0.039),     # middle
               ([(0.06, 0.14), (0.085, 0.31), (0.10, 0.44)], 0.036),        # ring
               ([(0.12, 0.09), (0.165, 0.22), (0.19, 0.31)], 0.03),         # little
               ([(-0.12, -0.04), (-0.21, 0.06), (-0.27, 0.15)], 0.041)]     # thumb
    for pts, r in fingers:
        df = _stroke_dist(U, V, _catmull(pts, 5)) - r
        k = 0.03                                                              # smooth union
        h = np.clip(0.5 + 0.5 * (df - d) / k, 0.0, 1.0)
        d = df * (1 - h) + d * h - k * h * (1 - h)
    wrist = _stroke_dist(U, V, [(0.0, -0.1), (0.0, -0.32)]) - 0.115
    h = np.clip(0.5 + 0.5 * (wrist - d) / 0.05, 0.0, 1.0)
    d = wrist * (1 - h) + d * h - 0.05 * h * (1 - h)
    # creases and finger joints stay pale: the skin there did not touch the rock
    crease = [[(-0.15, 0.06), (-0.02, 0.08), (0.14, 0.04)], [(-0.15, 0.0), (-0.04, -0.03), (0.08, -0.1)],
              [(-0.09, 0.03), (-0.1, -0.08), (-0.06, -0.17)]]
    for pts, r in fingers[:4]:
        a, b, c = pts
        for t in (0.42, 0.72):
            mx, my = a[0] + (c[0] - a[0]) * t, a[1] + (c[1] - a[1]) * t
            crease.append([(mx - r, my), (mx + r, my)])
    cr = np.full(X.shape, 1e9, np.float32)
    for pts in crease:
        cr = np.minimum(cr, _stroke_dist(U, V, _catmull(pts, 4) if len(pts) > 2 else pts))
    palm = np.exp(-((U + 0.01) ** 2 + (V + 0.01) ** 2) / 0.006)              # less pressure in the hollow
    return d * s, cr * s, palm, V


def _ochre(cov, seed, n):
    """Red ochre RGBA from a coverage map: patchy, darker where thick, orange where thin."""
    np = _np()
    grain = _fbm(n, seed + 1, base=90, octaves=3)
    patch = _fbm(n, seed + 2, base=8, octaves=4)
    pores = np.clip((_fbm(n, seed + 3, base=160, octaves=2) - 0.36) / 0.1, 0.0, 1.0)   # rock pores the hand missed
    a = np.clip(cov * np.clip(0.2 + 1.2 * grain, 0, 1) * (0.65 + 0.55 * patch) * (0.35 + 0.65 * pores), 0.0, 1.0)
    thick = np.clip(a * 1.2, 0, 1)[..., None]
    col = np.array((0.68, 0.24, 0.09)) * (1 - thick) + np.array((0.43, 0.085, 0.045)) * thick
    out = np.zeros((n, n, 4), np.float32)
    out[..., :3] = col
    out[..., 3] = np.clip(a * 0.95, 0, 1)
    return out


def _hand_cov(X, Y, n, cx, cy, s, seed, flip=False):
    np = _np()
    d, cr, palm, V = _hand_sdf(X, Y, cx, cy, s, flip)
    edge = (_fbm(n, seed, base=30, octaves=3) - 0.5) * 0.012 * s / 0.5
    cov = np.clip(0.5 - (d + edge) / (0.004 * s / 0.5), 0.0, 1.0)
    broken = np.clip((_fbm(n, seed + 5, base=20, octaves=2) - 0.38) / 0.12, 0.0, 1.0)     # creases print in pieces
    cov *= 1.0 - 0.5 * broken * np.clip(1.0 - cr / (0.0035 * s / 0.5), 0.0, 1.0)
    cov *= 1.0 - 0.5 * palm
    cov *= np.clip((V + 0.3) / 0.16, 0.0, 1.0)                               # the wrist fades out
    return cov


def _spatter(X, Y, n, seed, cx, cy, spread, count, rmax):
    np = _np()
    rng = np.random.default_rng(seed)
    cov = np.zeros(X.shape, np.float32)
    for _ in range(count):
        a = rng.uniform(0, 2 * math.pi)
        r = spread * (0.6 + 0.6 * rng.random())
        x, y, rr = cx + r * math.cos(a), cy + r * math.sin(a), rmax * rng.uniform(0.2, 1.0)
        cov = np.maximum(cov, np.clip(1.0 - np.hypot(X - x, Y - y) / rr, 0, 1) ** 0.5)
    return cov


def hand_textures(size=1024):
    """T_Rare_Hand_BaseColor (one hand) and T_Rare_Hand2_BaseColor (a big and a small hand under a black moon)."""
    np = _np()
    n = size
    t = (np.arange(n, dtype=np.float32) + 0.5) / n
    X, Y = np.meshgrid(t, t)
    one = _hand_cov(X, Y, n, 0.5, 0.42, 1.55, 31)
    one = np.maximum(one, 0.7 * _spatter(X, Y, n, 7, 0.5, 0.5, 0.36, 26, 0.006))
    img1 = _image("T_Rare_Hand_BaseColor", _ochre(one, 41, n))
    two = np.maximum(_hand_cov(X, Y, n, 0.33, 0.27, 0.95, 32), _hand_cov(X, Y, n, 0.7, 0.22, 0.6, 33, flip=True))
    two = np.maximum(two, 0.7 * _spatter(X, Y, n, 8, 0.5, 0.38, 0.38, 34, 0.005))
    rgba = _ochre(two, 42, n)
    # the black moon: charcoal disc with a thin ochre rim, rubbed on above the hands
    mx, my, mr = 0.56, 0.84, 0.085
    rr = np.hypot(X - mx, Y - my) + (_fbm(n, 9, base=24, octaves=3) - 0.5) * 0.01
    disc = np.clip((mr - rr) / 0.004, 0, 1) * (0.75 + 0.3 * _fbm(n, 10, base=50, octaves=2))
    rim = np.clip(1.0 - np.abs(rr - mr - 0.012) / 0.006, 0, 1) * (0.6 + 0.5 * _fbm(n, 11, base=40, octaves=2))
    rim_rgba = _ochre(np.clip(rim, 0, 1), 43, n)
    a_rim = rim_rgba[..., 3:4]
    rgba[..., :3] = rgba[..., :3] * (1 - a_rim) + rim_rgba[..., :3] * a_rim
    rgba[..., 3] = np.maximum(rgba[..., 3], rim_rgba[..., 3])
    dc = np.clip(disc, 0, 1)[..., None]
    rgba[..., :3] = rgba[..., :3] * (1 - dc) + np.array((0.025, 0.02, 0.02)) * dc
    rgba[..., 3] = np.maximum(rgba[..., 3], dc[..., 0] * 0.95)
    img2 = _image("T_Rare_Hand2_BaseColor", rgba)
    for im in (img1, img2):
        save_png(im, im.name)
    return img1, img2


def hand_preview():
    """Two upright ochre quads on a grey slab, for a screenshot only (the game builds its own quads)."""
    img1, img2 = hand_textures()
    for nm in ("PV_HandSlab", "PV_Hand", "PV_Hand2"):
        _clear(nm)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    slab = mesh_object("PV_HandSlab", bm, collection("Preview"))
    slab.scale = (1.9, 0.3, 1.0); slab.location = (0.0, 0.16, 0.5)
    sm = rock_material("PV_SlabMat", 3) if 'rock_material' in globals() else node_mat("PV_SlabMat")[0]
    slab.data.materials.append(sm)
    out = [slab]
    for nm, img, w, x in (("PV_Hand", img1, 0.32, -0.5), ("PV_Hand2", img2, 0.62, 0.35)):
        bm = bmesh.new()
        bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=w / 2)
        uv = bm.loops.layers.uv.new("UVMap")
        for f in bm.faces:
            for lp in f.loops:
                lp[uv].uv = (lp.vert.co.x / w + 0.5, lp.vert.co.y / w + 0.5)
        q = mesh_object(nm, bm, collection("Preview"))
        q.rotation_euler = (math.radians(90), 0, 0); q.location = (x, 0.0095, 0.52)
        q.data.materials.append(baked_material("PV_" + nm, img, alpha=True))
        out.append(q)
    return out


RARE_PROPS = {"crater": (prop_crater, "Props"), "hearth_stone": (prop_hearth_stone, "Props")}


def build_rare_props(keys=None):
    out = {}
    for k in (keys or RARE_PROPS):
        fn, folder = RARE_PROPS[k]
        ob = fn()
        export_fbx([ob], "%s/%s.fbx" % (folder, ob.name))
        out[k] = (tris(ob), tuple(round(d, 3) for d in ob.dimensions))
    return out


ITEMS.update({"meteorite": item_meteorite, "moon_amulet": item_moon_amulet})

print("le_rare loaded")
