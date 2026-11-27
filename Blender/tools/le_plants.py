"""Trees of the late Ice Age: Norway spruce, Scots pine, downy birch (two of each).

Pipeline per species:
  1. Bark: a procedural material sampled on a flat 4D torus, so the baked texture tiles seamlessly both ways
     (T_Bark_<kind>_BaseColor with smoothness in alpha + T_Bark_<kind>_Normal). 1 texture tile = 1 x 1 m.
  2. Foliage cards: a real twig with every needle / leaf modelled, baked onto two cards in one atlas
     (colour + coverage alpha, normal). Baked 2x and filtered down for soft edges.
  3. Tree: a seeded skeleton (trunk with root flare, whorled or spiral branches, sub-branches, dead lower
     branches) -> LOD0/1/2 from the same skeleton. Card normals follow the crown shape (soft, volumetric
     light). LOD3 = two crossed billboards rendered from LOD0.
"""
import bpy, bmesh, math, os, random
import numpy as np
from mathutils import Vector, Quaternion, noise

TAU = math.tau
UP = Vector((0.0, 0.0, 1.0))
CARD_W, CARD_H = 0.3, 0.6          # one foliage card in metres (atlas half = 512 x 1024 px)
CARD_SCALE = 1.7                   # cards on the tree are drawn larger than the baked twig: fuller crowns, same card count


# ================================================================= node helpers

def _sock(nt, x, sock):
    if isinstance(x, (int, float)):
        sock.default_value = x
    elif isinstance(x, tuple):
        sock.default_value = x if len(x) == 4 else (*x, 1.0)
    else:
        nt.links.new(x, sock)


def _m(nt, op, a, b=None, clamp=False):
    n = nt.nodes.new('ShaderNodeMath')
    n.operation = op
    n.use_clamp = clamp
    _sock(nt, a, n.inputs[0])
    if b is not None:
        _sock(nt, b, n.inputs[1])
    return n.outputs[0]


def mixc(nt, fac, a, b, blend='MIX'):
    n = nt.nodes.new('ShaderNodeMix')
    n.data_type = 'RGBA'
    n.blend_type = blend
    n.clamp_result = True
    _sock(nt, fac, n.inputs[0]); _sock(nt, a, n.inputs[6]); _sock(nt, b, n.inputs[7])
    return n.outputs[2]


def mrange(nt, v, a, b, c=0.0, d=1.0, smooth=False):
    n = nt.nodes.new('ShaderNodeMapRange')
    n.clamp = True
    if smooth:
        n.interpolation_type = 'SMOOTHSTEP'
    _sock(nt, v, n.inputs['Value'])
    n.inputs['From Min'].default_value = a
    n.inputs['From Max'].default_value = b
    n.inputs['To Min'].default_value = c
    n.inputs['To Max'].default_value = d
    return n.outputs['Result']


def ramp(nt, fac, stops):
    r = nt.nodes.new('ShaderNodeValToRGB')
    e = r.color_ramp.elements
    e[0].position = stops[0][0]; e[0].color = (*stops[0][1], 1.0)
    e[1].position = stops[-1][0]; e[1].color = (*stops[-1][1], 1.0)
    for p, c in stops[1:-1]:
        x = e.new(p); x.color = (*c, 1.0)
    _sock(nt, fac, r.inputs['Fac'])
    return r.outputs['Color']


def bw(nt, col):
    n = nt.nodes.new('ShaderNodeRGBToBW')
    nt.links.new(col, n.inputs[0])
    return n.outputs[0]


def torus(nt, tile=(1.0, 1.0), stretch=(1.0, 1.0)):
    """UV 0..1 -> point on a flat 4D torus (one noise unit = 1 m). Noise sampled there repeats exactly at the
    UV edges, so the bake tiles with no seam. stretch > 1 makes features longer along that axis."""
    tc = nt.nodes.new('ShaderNodeTexCoord')
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(tc.outputs['UV'], sep.inputs[0])
    a = _m(nt, 'MULTIPLY', sep.outputs[0], TAU)
    b = _m(nt, 'MULTIPLY', sep.outputs[1], TAU)
    ru = tile[0] / TAU / stretch[0]
    rv = tile[1] / TAU / stretch[1]
    cv = nt.nodes.new('ShaderNodeCombineXYZ')
    nt.links.new(_m(nt, 'MULTIPLY', _m(nt, 'COSINE', a), ru), cv.inputs[0])
    nt.links.new(_m(nt, 'MULTIPLY', _m(nt, 'SINE', a), ru), cv.inputs[1])
    nt.links.new(_m(nt, 'MULTIPLY', _m(nt, 'COSINE', b), rv), cv.inputs[2])
    return cv.outputs[0], _m(nt, 'MULTIPLY', _m(nt, 'SINE', b), rv)


def noise4(nt, vec, w, scale, detail=4.0, rough=0.55, dist=0.0):
    n = nt.nodes.new('ShaderNodeTexNoise')
    n.noise_dimensions = '4D'
    nt.links.new(vec, n.inputs['Vector']); nt.links.new(w, n.inputs['W'])
    n.inputs['Scale'].default_value = scale
    n.inputs['Detail'].default_value = detail
    n.inputs['Roughness'].default_value = rough
    n.inputs['Distortion'].default_value = dist
    return n


def vor4(nt, vec, w, scale, feature='F1', rnd=1.0):
    v = nt.nodes.new('ShaderNodeTexVoronoi')
    v.voronoi_dimensions = '4D'
    v.feature = feature
    nt.links.new(vec, v.inputs['Vector']); nt.links.new(w, v.inputs['W'])
    v.inputs['Scale'].default_value = scale
    v.inputs['Randomness'].default_value = rnd
    return v


def warp4(nt, vec, w, scale, amount):
    """Wobble the torus point with (also seamless) noise: organic, non-grid shapes."""
    n = noise4(nt, vec, w, scale, 3.0)
    sub = nt.nodes.new('ShaderNodeVectorMath'); sub.operation = 'SUBTRACT'
    nt.links.new(n.outputs['Color'], sub.inputs[0]); sub.inputs[1].default_value = (0.5, 0.5, 0.5)
    sc = nt.nodes.new('ShaderNodeVectorMath'); sc.operation = 'SCALE'
    nt.links.new(sub.outputs[0], sc.inputs[0]); sc.inputs['Scale'].default_value = amount
    add = nt.nodes.new('ShaderNodeVectorMath'); add.operation = 'ADD'
    nt.links.new(vec, add.inputs[0]); nt.links.new(sc.outputs[0], add.inputs[1])
    w2 = _m(nt, 'ADD', w, _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', n.outputs['Fac'], 0.5), amount))
    return add.outputs[0], w2


def finish(nt, bsdf, col, rough, height, strength, dist):
    nt.links.new(col, inp(bsdf, 'Base Color'))
    _sock(nt, rough, inp(bsdf, 'Roughness'))
    bp = nt.nodes.new('ShaderNodeBump')
    bp.inputs['Strength'].default_value = strength
    bp.inputs['Distance'].default_value = dist
    nt.links.new(height, bp.inputs['Height'])
    nt.links.new(bp.outputs['Normal'], inp(bsdf, 'Normal'))


def _lichen(nt, v, w, col, threshold=0.6):
    ln = noise4(nt, v, w, 3.5, 6.0, 0.6)
    lich = mrange(nt, ln.outputs['Fac'], threshold, threshold + 0.06, smooth=True)
    ls = noise4(nt, v, w, 45.0, 3.0)
    lcol = ramp(nt, ls.outputs['Fac'], [(0.35, (0.15, 0.17, 0.12)), (0.65, (0.33, 0.35, 0.27))])
    return mixc(nt, lich, col, lcol), lich


# ================================================================= 1. seamless bark

def _ridged_fissures(nt, v, w, edge, scale, width):
    """Meandering, branching cracks (the 0.5 contour of stretched noise) joined by a few cell breaks:
    reads as real furrowed bark instead of a tiled cell pattern. Returns (fissure 0..1, deepest part)."""
    n = noise4(nt, v, w, scale, 2.0, 0.5, 0.0)
    rid = _m(nt, 'ABSOLUTE', _m(nt, 'SUBTRACT', n.outputs['Fac'], 0.5))
    jag = noise4(nt, v, w, scale * 9.0, 3.0, 0.6)          # small ragged edges on the furrow walls
    rid = _m(nt, 'ADD', rid, _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', jag.outputs['Fac'], 0.5), width * 0.6))
    a = mrange(nt, rid, 0.0, width, 1.0, 0.0, smooth=True)
    b = _m(nt, 'MULTIPLY', mrange(nt, edge.outputs['Distance'], 0.0, 0.06, 1.0, 0.0, smooth=True), 0.75)
    fiss = _m(nt, 'MAXIMUM', a, b)
    deep = mrange(nt, rid, 0.0, width * 0.35, 1.0, 0.0)
    return fiss, deep


def bark_spruce(name):
    """Norway spruce: thin grey-brown bark of small round scales, a few fresh reddish ones, lichen, resin."""
    m, nt, bsdf = node_mat(name)
    v, w = torus(nt, stretch=(1.0, 1.6))
    vw, ww = warp4(nt, v, w, 9.0, 0.035)
    cell = vor4(nt, vw, ww, 30.0)
    edge = vor4(nt, vw, ww, 30.0, 'DISTANCE_TO_EDGE')
    crack = _m(nt, 'MULTIPLY', mrange(nt, edge.outputs['Distance'], 0.0, 0.05, 1.0, 0.0, smooth=True), 0.6)
    tone = bw(nt, cell.outputs['Color'])
    big = noise4(nt, v, w, 2.2, 5.0)
    col = ramp(nt, big.outputs['Fac'], [(0.32, (0.07, 0.055, 0.045)), (0.5, (0.12, 0.092, 0.07)),
                                         (0.7, (0.165, 0.118, 0.085))])
    col = mixc(nt, 0.4, col, tone, 'OVERLAY')
    fresh = mrange(nt, tone, 0.8, 0.86)
    col = mixc(nt, _m(nt, 'MULTIPLY', fresh, 0.8), col, (0.2, 0.085, 0.042))
    grain = noise4(nt, v, w, 90.0, 2.0)
    col = mixc(nt, 0.15, col, grain.outputs['Fac'], 'OVERLAY')
    col = mixc(nt, crack, col, (0.022, 0.017, 0.013))
    col, lich = _lichen(nt, v, w, col, 0.6)
    rs = vor4(nt, v, w, 7.0)
    resin = _m(nt, 'MULTIPLY', mrange(nt, rs.outputs['Distance'], 0.05, 0.03),
               mrange(nt, bw(nt, rs.outputs['Color']), 0.9, 0.92))
    col = mixc(nt, resin, col, (0.32, 0.13, 0.02))
    rough = _m(nt, 'SUBTRACT', mrange(nt, crack, 0.0, 1.0, 0.8, 0.95), _m(nt, 'MULTIPLY', resin, 0.6))
    dome = mrange(nt, cell.outputs['Distance'], 0.0, 0.7, 1.0, 0.2)
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', dome, 0.5), _m(nt, 'MULTIPLY', crack, -0.6))
    h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', grain.outputs['Fac'], 0.12))
    h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', lich, 0.15))
    finish(nt, bsdf, col, rough, h, 0.7, 0.012)
    return m


def bark_pine_lower(name):
    """Scots pine, lower trunk: thick grey-brown plates, tall and narrow, deep red-brown fissures."""
    m, nt, bsdf = node_mat(name)
    v, w = torus(nt, stretch=(1.0, 2.6))
    vw, ww = warp4(nt, v, w, 7.0, 0.06)
    vw, ww = warp4(nt, vw, ww, 30.0, 0.012)               # ragged furrow walls
    cell = vor4(nt, vw, ww, 9.0)
    edge = vor4(nt, vw, ww, 9.0, 'DISTANCE_TO_EDGE')
    fiss = mrange(nt, edge.outputs['Distance'], 0.02, 0.2, 1.0, 0.0, smooth=True)
    deep = mrange(nt, edge.outputs['Distance'], 0.0, 0.07, 1.0, 0.0)
    vb, wb = torus(nt, stretch=(2.5, 0.35))
    layers = noise4(nt, vb, wb, 14.0, 4.0)
    big = noise4(nt, v, w, 2.0, 4.0)
    plate = ramp(nt, big.outputs['Fac'], [(0.35, (0.1, 0.08, 0.068)), (0.55, (0.16, 0.13, 0.11)),
                                           (0.75, (0.23, 0.2, 0.17))])
    plate = mixc(nt, 0.35, plate, bw(nt, cell.outputs['Color']), 'OVERLAY')
    plate = mixc(nt, 0.3, plate, layers.outputs['Fac'], 'OVERLAY')
    grain = noise4(nt, v, w, 70.0, 3.0, 0.6)
    plate = mixc(nt, 0.3, plate, grain.outputs['Fac'], 'OVERLAY')
    fcol = mixc(nt, deep, (0.14, 0.05, 0.022), (0.03, 0.014, 0.009))
    col = mixc(nt, fiss, plate, fcol)
    col, lich = _lichen(nt, v, w, col, 0.64)
    rough = mrange(nt, fiss, 0.0, 1.0, 0.82, 0.94)
    h = _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', 1.0, fiss), 0.8)
    h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', layers.outputs['Fac'], 0.15))
    h = _m(nt, 'SUBTRACT', h, _m(nt, 'MULTIPLY', deep, 0.4))
    finish(nt, bsdf, col, rough, h, 1.0, 0.025)
    return m


def bark_pine_upper(name):
    """Scots pine, upper trunk and branches: orange-red, thin papery flakes with lighter curled rims."""
    m, nt, bsdf = node_mat(name)
    v, w = torus(nt, stretch=(1.7, 0.7))
    vw, ww = warp4(nt, v, w, 7.0, 0.03)
    cell = vor4(nt, vw, ww, 24.0)
    edge = vor4(nt, vw, ww, 24.0, 'DISTANCE_TO_EDGE')
    ed = edge.outputs['Distance']
    gap = mrange(nt, ed, 0.0, 0.05, 1.0, 0.0)
    rim = _m(nt, 'MULTIPLY', mrange(nt, ed, 0.04, 0.08), mrange(nt, ed, 0.14, 0.1))
    big = noise4(nt, v, w, 2.5, 5.0)
    col = ramp(nt, big.outputs['Fac'], [(0.3, (0.3, 0.1, 0.04)), (0.55, (0.46, 0.18, 0.07)), (0.8, (0.58, 0.28, 0.12))])
    col = mixc(nt, 0.35, col, bw(nt, cell.outputs['Color']), 'OVERLAY')
    col = mixc(nt, _m(nt, 'MULTIPLY', rim, 0.7), col, (0.68, 0.44, 0.27))
    col = mixc(nt, gap, col, (0.16, 0.06, 0.03))
    gp = noise4(nt, v, w, 3.0, 5.0)
    grey = mrange(nt, gp.outputs['Fac'], 0.64, 0.7, smooth=True)
    col = mixc(nt, grey, col, (0.2, 0.17, 0.15))
    rough = mrange(nt, gap, 0.0, 1.0, 0.72, 0.88)
    dome = mrange(nt, cell.outputs['Distance'], 0.0, 0.7, 1.0, 0.3)
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', dome, 0.4), _m(nt, 'MULTIPLY', rim, 0.3))
    h = _m(nt, 'SUBTRACT', h, _m(nt, 'MULTIPLY', gap, 0.5))
    finish(nt, bsdf, col, rough, h, 0.6, 0.008)
    return m


def bark_birch(name):
    """Downy birch: chalk-white bark, peeling peach bands, short dark horizontal lenticels, black rough patches."""
    m, nt, bsdf = node_mat(name)
    v, w = torus(nt)
    big = noise4(nt, v, w, 3.0, 5.0)
    col = ramp(nt, big.outputs['Fac'], [(0.3, (0.58, 0.56, 0.51)), (0.6, (0.72, 0.7, 0.65)), (0.85, (0.78, 0.76, 0.71))])
    grime = noise4(nt, v, w, 8.0, 6.0, 0.6)
    col = mixc(nt, 0.18, col, grime.outputs['Fac'], 'OVERLAY')
    vp, wp = torus(nt, stretch=(3.0, 0.45))
    pn = noise4(nt, vp, wp, 5.0, 3.0)
    peel = mrange(nt, pn.outputs['Fac'], 0.58, 0.62, smooth=True)
    peel_edge = _m(nt, 'MULTIPLY', mrange(nt, pn.outputs['Fac'], 0.555, 0.58), _m(nt, 'SUBTRACT', 1.0, peel))
    col = mixc(nt, _m(nt, 'MULTIPLY', peel, 0.8), col, (0.8, 0.62, 0.52))
    col = mixc(nt, _m(nt, 'MULTIPLY', peel_edge, 0.6), col, (0.25, 0.2, 0.17))
    vl, wl = torus(nt, stretch=(1.0, 0.22))
    lc = vor4(nt, vl, wl, 26.0)
    lent = _m(nt, 'MULTIPLY', mrange(nt, lc.outputs['Distance'], 0.32, 0.22), mrange(nt, bw(nt, lc.outputs['Color']), 0.35, 0.4))
    col = mixc(nt, lent, col, (0.09, 0.075, 0.065))
    vw, ww = warp4(nt, v, w, 2.0, 0.15)
    dk = noise4(nt, vw, ww, 1.6, 6.0, 0.65)
    dark = mrange(nt, dk.outputs['Fac'], 0.64, 0.69, smooth=True)
    vf, wf = torus(nt, stretch=(1.0, 2.2))
    fe = vor4(nt, vf, wf, 10.0, 'DISTANCE_TO_EDGE')
    fis = mrange(nt, fe.outputs['Distance'], 0.0, 0.1, 1.0, 0.0)
    dcol = mixc(nt, fis, (0.07, 0.06, 0.055), (0.02, 0.018, 0.016))
    col = mixc(nt, dark, col, dcol)
    rough = _m(nt, 'ADD', 0.55, _m(nt, 'MULTIPLY', dark, 0.35))
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', peel, 0.3), _m(nt, 'MULTIPLY', lent, 0.2))
    h = _m(nt, 'SUBTRACT', h, _m(nt, 'MULTIPLY', dark, 0.3))
    h = _m(nt, 'SUBTRACT', h, _m(nt, 'MULTIPLY', _m(nt, 'MULTIPLY', fis, dark), 0.5))
    h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', grime.outputs['Fac'], 0.05))
    finish(nt, bsdf, col, rough, h, 0.5, 0.006)
    return m


def bark_birch_base(name):
    """Old birch trunk base: dark grey, deeply fissured, a few white remnants on the plates."""
    m, nt, bsdf = node_mat(name)
    v, w = torus(nt, stretch=(1.0, 3.0))
    vw, ww = warp4(nt, v, w, 7.0, 0.06)
    vw, ww = warp4(nt, vw, ww, 30.0, 0.012)
    cell = vor4(nt, vw, ww, 10.0)
    edge = vor4(nt, vw, ww, 10.0, 'DISTANCE_TO_EDGE')
    fiss = mrange(nt, edge.outputs['Distance'], 0.02, 0.22, 1.0, 0.0, smooth=True)
    big = noise4(nt, v, w, 2.0, 5.0)
    plate = ramp(nt, big.outputs['Fac'], [(0.3, (0.05, 0.047, 0.043)), (0.55, (0.1, 0.095, 0.088)),
                                           (0.8, (0.14, 0.13, 0.12))])
    plate = mixc(nt, 0.3, plate, bw(nt, cell.outputs['Color']), 'OVERLAY')
    grain = noise4(nt, v, w, 70.0, 3.0, 0.6)
    plate = mixc(nt, 0.3, plate, grain.outputs['Fac'], 'OVERLAY')
    big2 = noise4(nt, v, w, 4.0, 3.0)
    white = _m(nt, 'MULTIPLY', mrange(nt, bw(nt, cell.outputs['Color']), 0.78, 0.82), mrange(nt, big2.outputs['Fac'], 0.5, 0.6))
    plate = mixc(nt, _m(nt, 'MULTIPLY', white, 0.45), plate, (0.5, 0.48, 0.45))
    col = mixc(nt, fiss, plate, (0.02, 0.018, 0.016))
    col, lich = _lichen(nt, v, w, col, 0.62)
    rough = mrange(nt, fiss, 0.0, 1.0, 0.8, 0.95)
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', 1.0, fiss), 0.8), _m(nt, 'MULTIPLY', white, 0.1))
    finish(nt, bsdf, col, rough, h, 1.0, 0.02)
    return m


BARKS = {"Spruce": bark_spruce, "PineLower": bark_pine_lower, "PineUpper": bark_pine_upper,
         "Birch": bark_birch, "BirchBase": bark_birch_base}


def _quad_object(name, size=1.0, mat=None):
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    h = size / 2
    vs = [bm.verts.new(p) for p in ((-h, -h, 0), (h, -h, 0), (h, h, 0), (-h, h, 0))]
    f = bm.faces.new(vs)
    for l, u in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
        l[uv].uv = u
    ob = mesh_object(name, bm)
    if mat:
        ob.data.materials.append(mat)
    return ob


def make_bark(kind, size=1024):
    """Bake one seamless bark tile. Returns the Blender preview material M_Bark_<kind>."""
    src = BARKS[kind]("SRC_Bark_" + kind)
    ob = _quad_object("tmp_bark_tile", 1.0, src)
    base = "Bark_" + kind
    try:
        col = new_image("T_%s_BaseColor" % base, size, alpha=True)
        bake(ob, None, 'DIFFUSE', col, margin=0, samples=4)
        r = new_image("T_%s_Roughness" % base, size, non_color=True)
        bake(ob, None, 'ROUGHNESS', r, margin=0, samples=4)
        nor = new_image("T_%s_Normal" % base, size, non_color=True, color=(0.5, 0.5, 1.0, 1.0))
        bake(ob, None, 'NORMAL', nor, margin=0, samples=4)
    finally:
        bpy.data.objects.remove(ob, do_unlink=True)
    pack_smoothness(col, r, 0.4)
    save_png(col, col.name); save_png(nor, nor.name); save_png(r, r.name, BAKE_DIR)
    return baked_material("M_" + base, col, nor, r)


# ================================================================= 2. foliage cards (high-poly twigs)

class Geo:
    """bmesh with a colour layer, for the bake-only high-poly twigs."""

    def __init__(self):
        self.bm = bmesh.new()
        self.cl = self.bm.loops.layers.float_color.new("Col")
        self.verts = []

    def v(self, p):
        x = self.bm.verts.new(p)
        self.verts.append(x)
        return x

    def face(self, vs, col):
        f = self.bm.faces.new(vs)
        for l in f.loops:
            l[self.cl] = col
        return f


def perp(t):
    a = UP if abs(t.z) < 0.9 else Vector((1.0, 0.0, 0.0))
    return t.cross(a).normalized()


def transport(pts):
    """Parallel-transport frames (t, n, b) along a polyline: rings never twist."""
    out, n = [], None
    for k in range(len(pts)):
        a, b = pts[max(k - 1, 0)], pts[min(k + 1, len(pts) - 1)]
        t = (b - a).normalized()
        n = perp(t) if n is None else (n - t * n.dot(t)).normalized()
        out.append((t, n, t.cross(n)))
    return out


def polylen(pts):
    return sum((b - a).length for a, b in zip(pts, pts[1:]))


def point_tangent(pts, s):
    acc = 0.0
    for a, b in zip(pts, pts[1:]):
        d = b - a
        l = d.length
        if acc + l >= s:
            f = 0.0 if l < 1e-9 else max(0.0, min(1.0, (s - acc) / l))
            return a.lerp(b, f), d.normalized()
        acc += l
    return pts[-1].copy(), (pts[-1] - pts[-2]).normalized()


def g_tube(g, pts, radii, sides, col):
    rings = []
    for p, r, (t, n, b) in zip(pts, radii, transport(pts)):
        rings.append([g.v(p + (n * math.cos(a) + b * math.sin(a)) * r) for a in (TAU * i / sides for i in range(sides))])
    for k in range(len(rings) - 1):
        for i in range(sides):
            j = (i + 1) % sides
            g.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], col)
    tip = g.v(pts[-1] + (pts[-1] - pts[-2]).normalized() * radii[-1] * 2)
    for i in range(sides):
        g.face([rings[-1][i], rings[-1][(i + 1) % sides], tip], col)


def g_needle(g, base, d, length, rad, col):
    n = perp(d)
    b = d.cross(n)
    tip = g.v(base + d * length)
    vs = [g.v(base + (n * math.cos(a) + b * math.sin(a)) * rad) for a in (0.0, TAU / 3, 2 * TAU / 3)]
    for i in range(3):
        g.face([vs[i], vs[(i + 1) % 3], tip], col)


def needles_on(g, pts, rnd, spacing, lens, angle, flat, twig_r, colfn, start=0.004, rad=0.0009):
    """Needles all around a twig, spiralling by the golden angle, squashed toward the card plane by 'flat'."""
    total = polylen(pts)
    s = start
    phi = rnd.uniform(0, TAU)
    while s < total - 0.002:
        p, t = point_tangent(pts, s)
        side = t.cross(UP)
        side = side.normalized() if side.length > 1e-6 else perp(t)
        upv = side.cross(t)
        radial = (side * math.cos(phi) + upv * math.sin(phi) * flat).normalized()
        a = math.radians(rnd.uniform(*angle))
        d = (t * math.cos(a) + radial * math.sin(a)).normalized()
        f = s / total
        ln = rnd.uniform(*lens) * (0.65 if f > 0.93 else 1.0)
        g_needle(g, p + radial * twig_r * 0.8, d, ln, rad, colfn(f, rnd))
        phi += 2.39996
        s += spacing * rnd.uniform(0.75, 1.25)


def _vary(c, rnd, k=0.15):
    f = rnd.uniform(1 - k, 1 + k)
    return (c[0] * f, c[1] * f, c[2] * f, 1.0)


def spruce_frond(g, rnd, dense=False):
    """Norway spruce shoot: main twig with alternate side twigs (and some third-order ones), ~8 needles per cm."""
    L = 0.55
    twig = (0.12, 0.07, 0.035, 1.0)
    dark, fresh = (0.028, 0.065, 0.024), (0.075, 0.15, 0.035)

    def ncol(f, r):
        return _vary(fresh if (f > 0.8 and r.random() < 0.55) else dark, r, 0.25)

    flat = 0.8 if dense else 0.45
    stem = [Vector((0.004 * math.sin(i * 1.3), L * i / 8, -0.015 * (i / 8) ** 2)) for i in range(9)]
    g_tube(g, stem, [0.0028 * (1 - 0.6 * i / 8) for i in range(9)], 4, twig)
    needles_on(g, stem, rnd, 0.0009, (0.017, 0.024), (50, 68), flat, 0.0028, ncol)
    side = rnd.choice((-1, 1))
    s = 0.06 * L
    while s < 0.9 * L:
        t = s / L
        p0, tg = point_tangent(stem, s)
        ang = math.radians(rnd.uniform(45, 60))
        ln = ((0.26 if dense else 0.36) * L * (1 - t) ** 0.6 + 0.03) * rnd.uniform(0.85, 1.1)
        d = Vector((side * math.sin(ang), math.cos(ang), 0.0))
        pts = [p0 + d * ln * k / 4 + Vector((0, 0.02 * ln * (k / 4) ** 2, -0.006 * (k / 4) ** 2)) for k in range(5)]
        g_tube(g, pts, [0.0018 * (1 - 0.5 * k / 4) for k in range(5)], 3, twig)
        needles_on(g, pts, rnd, 0.001, (0.015, 0.021), (50, 68), flat, 0.0018, ncol)
        if ln > 0.08:
            for q in (0.25, 0.5, 0.75):
                p1, t1 = point_tangent(pts, ln * q)
                for sd in (-1, 1):
                    if rnd.random() < 0.85:
                        d2 = (Quaternion(UP, sd * math.radians(rnd.uniform(40, 55))) @ t1).normalized()
                        l2 = ln * rnd.uniform(0.3, 0.45) * (1 - q * 0.5)
                        pts2 = [p1 + d2 * l2 * k / 2 for k in range(3)]
                        g_tube(g, pts2, [0.0012, 0.001, 0.0008], 3, twig)
                        needles_on(g, pts2, rnd, 0.0011, (0.013, 0.018), (50, 68), flat, 0.0012, ncol)
        side = -side
        s += rnd.uniform(0.024, 0.034)


def pine_tuft(g, rnd, cone=False):
    """Scots pine shoot: bare orange twig, then a dense brush of long grey-green needle pairs, a bud at the tip."""
    L = 0.55
    twig = (0.3, 0.12, 0.05, 1.0)
    needle, old = (0.06, 0.105, 0.055), (0.13, 0.12, 0.045)
    stem = [Vector((0.01 * math.sin(i * 0.9 + rnd.random()), L * i / 6, 0.0)) for i in range(7)]
    g_tube(g, stem, [0.0045 * (1 - 0.4 * i / 6) for i in range(7)], 5, twig)

    def brush(pts, start, r0):
        total = polylen(pts)
        s = start * total
        phi = rnd.uniform(0, TAU)
        while s < total - 0.004:
            p, t = point_tangent(pts, s)
            f = (s / total - start) / (1 - start)
            side = t.cross(UP).normalized()
            upv = side.cross(t)
            for pair in (0.0, 0.25):
                radial = (side * math.cos(phi + pair) + upv * math.sin(phi + pair) * 0.7).normalized()
                a = math.radians(rnd.uniform(30, 55) * (1.15 - 0.4 * f))
                d = (t * math.cos(a) + radial * math.sin(a)).normalized()
                c = old if (f < 0.12 and rnd.random() < 0.35) else needle
                g_needle(g, p + radial * r0, d, rnd.uniform(0.045, 0.065) * (0.6 if f > 0.9 else 1.0), 0.0011,
                         _vary(c, rnd, 0.2))
            phi += 2.39996
            s += 0.0015 * rnd.uniform(0.8, 1.2)
        bud = point_tangent(pts, total)[0]
        g_tube(g, [bud, bud + t * 0.015, bud + t * 0.025], [0.004, 0.003, 0.001], 5, (0.25, 0.12, 0.06, 1.0))

    brush(stem, 0.14, 0.004)
    sd = rnd.choice((-1, 1))
    for q, ang, ln in ((0.3, 42, 0.2), (0.5, 35, 0.24), (0.68, 30, 0.2), (0.82, 22, 0.14)):
        p, t = point_tangent(stem, L * q)
        d2 = (Quaternion(UP, math.radians(sd * ang * rnd.uniform(0.85, 1.15))) @ t).normalized()
        ln *= rnd.uniform(0.85, 1.1)
        fork = [p + d2 * ln * k / 3 + Vector((0, 0, 0.01 * (k % 2))) for k in range(4)]
        g_tube(g, fork, [0.0035, 0.003, 0.0026, 0.002], 4, twig)
        brush(fork, 0.15, 0.003)
        sd = -sd
    if cone:
        c0, tc = point_tangent(stem, L * 0.35)
        hang = Vector((0.6, -0.3, -0.75)).normalized()
        axis = [c0 + hang * 0.045 * k / 6 for k in range(7)]
        rad = [0.008, 0.016, 0.019, 0.018, 0.015, 0.01, 0.004]
        g_tube(g, axis, rad, 10, (0.22, 0.17, 0.12, 1.0))
        for k in range(1, 6):
            for i in range(8):
                pa, ta = point_tangent(axis, 0.045 * k / 6)
                n = perp(ta)
                a = i * TAU / 8 + k * 0.4
                r = (n * math.cos(a) + ta.cross(n) * math.sin(a))
                g_needle(g, pa + r * rad[k] * 0.8, (r - ta * 0.4).normalized(), 0.008, 0.004, (0.18, 0.13, 0.09, 1.0))


def g_leaf(g, base, d, up, length, width, col, rnd, teeth=9):
    """Birch leaf: rhombic-ovate blade, double-serrated edge, raised midrib, tip bent down a little."""
    side = up.cross(d).normalized()
    nrm = d.cross(side).normalized()
    N = 10
    mids, rights, lefts = [], [], []
    for i in range(N + 1):
        t = i / N
        wv = width * 0.5 * max(math.sin(math.pi * t ** 0.65), 0.0) ** 1.1 * (1 - 0.15 * t)
        saw = (t * teeth) % 1.0
        wv *= 0.9 + 0.08 * saw + 0.03 * ((t * teeth * 2) % 1.0)
        wv = max(wv, 0.0004)
        m = base + d * (t * length) - nrm * (length * 0.1 * t * t)
        mids.append(g.v(m))
        rights.append(g.v(m + side * wv - nrm * wv * 0.25))
        lefts.append(g.v(m - side * wv - nrm * wv * 0.25))
    for i in range(N):
        g.face([mids[i], mids[i + 1], rights[i + 1], rights[i]], col)
        g.face([mids[i], lefts[i], lefts[i + 1], mids[i + 1]], col)


def birch_twig(g, rnd, catkin=True):
    """Hanging birch twig: thin dark zig-zag shoot, alternate leaves on short stalks, a summer catkin."""
    L = 0.56
    twig = (0.07, 0.03, 0.022, 1.0)
    greens = ((0.06, 0.14, 0.028), (0.08, 0.17, 0.035), (0.1, 0.2, 0.04))
    nodes = 9
    stem = [Vector(((0.008 if i % 2 else -0.008) * (i > 0), L * i / nodes, 0.0)) for i in range(nodes + 1)]
    g_tube(g, stem, [0.0018 * (1 - 0.6 * i / nodes) for i in range(nodes + 1)], 4, twig)
    shoots = [stem]
    for k in (1, 2, 3, 4, 5, 6, 7):
        p, t = point_tangent(stem, L * k / nodes)
        sd = 1 if k % 4 else -1
        d = (Quaternion(UP, sd * math.radians(rnd.uniform(30, 45))) @ t).normalized()
        ln = L * rnd.uniform(0.2, 0.36) * (1.0 - 0.06 * k)
        sh = [p + d * ln * i / 3 + Vector((0.004 * (i % 2), 0, 0)) for i in range(4)]
        g_tube(g, sh, [0.0012, 0.001, 0.0008, 0.0006], 3, twig)
        shoots.append(sh)
    for sh in shoots:
        total = polylen(sh)
        s, sd = 0.02, 1
        while s < total:
            p, t = point_tangent(sh, s)
            side = t.cross(UP).normalized()
            pd = (t * 0.45 + side * sd).normalized()
            pet = p + pd * 0.015
            g_tube(g, [p, p.lerp(pet, 0.5), pet], [0.0007, 0.0006, 0.0005], 3, twig)
            ld = (pd + Vector((rnd.uniform(-0.2, 0.2), rnd.uniform(-0.1, 0.2), 0))).normalized()
            upv = (UP + Vector((rnd.uniform(-0.5, 0.5), rnd.uniform(-0.5, 0.5), 0))).normalized()
            size = rnd.uniform(0.042, 0.064) * (0.75 if s > total * 0.8 else 1.0)
            c = rnd.choice(greens)
            if rnd.random() < 0.06:
                c = (0.22, 0.22, 0.05)
            g_leaf(g, pet, ld, upv, size, size * 0.72, _vary(c, rnd, 0.12), rnd)
            if rnd.random() < 0.5:                      # short spur shoot: a second leaf beside the first
                ld2 = (Quaternion(UP, -sd * rnd.uniform(0.4, 0.8)) @ ld).normalized()
                g_leaf(g, pet, ld2, upv, size * 0.85, size * 0.62, _vary(rnd.choice(greens), rnd, 0.12), rnd)
            sd = -sd
            s += rnd.uniform(0.02, 0.03)
    if catkin:
        p, t = point_tangent(stem, L * 0.7)
        d = Vector((0.3, 0.2, -0.93)).normalized()
        ax = [p + d * 0.03 * i / 4 for i in range(5)]
        g_tube(g, ax, [0.0015, 0.003, 0.0032, 0.003, 0.0015], 6, (0.12, 0.11, 0.04, 1.0))


def _fit(g, verts, x0):
    """Scale a twig to fit inside its card (0.29 x 0.59 m) and place it on card x0."""
    xs = [v.co.x for v in verts]
    ys = [v.co.y for v in verts]
    cx = (min(xs) + max(xs)) / 2
    k = min(0.285 / max(max(xs) - min(xs), 1e-6), 0.585 / max(max(ys) - min(ys), 1e-6), 1.0)
    y0 = min(ys)
    for v in verts:
        v.co = Vector(((v.co.x - cx) * k + x0, (v.co.y - y0) * k + 0.005, v.co.z * k))


def twig_material(name):
    m, nt, bsdf = node_mat(name)
    at = nt.nodes.new('ShaderNodeAttribute')
    at.attribute_name = "Col"
    nt.links.new(at.outputs['Color'], inp(bsdf, 'Base Color'))
    inp(bsdf, 'Roughness').default_value = 0.6
    _sock(nt, (1.0, 1.0, 1.0), inp(bsdf, 'Emission Color', 'Emission'))
    inp(bsdf, 'Emission Strength').default_value = 1.0
    return m


def _arr(img):
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(img.size[1], img.size[0], 4)


def _down(a, f):
    h, w, c = a.shape
    return a.reshape(h // f, f, w // f, f, c).sum(axis=(1, 3))


FOLIAGE = {
    "Spruce": (lambda g, r: spruce_frond(g, r, False), lambda g, r: spruce_frond(g, r, True)),
    "Pine": (lambda g, r: pine_tuft(g, r, False), lambda g, r: pine_tuft(g, r, True)),
    "Birch": (lambda g, r: birch_twig(g, r, True), lambda g, r: birch_twig(g, r, False)),
}


def make_foliage(kind, size=1024, ss=2, seed=7, ao_strength=0.5):
    """Model two twigs, bake them onto two cards (left / right half of one atlas)."""
    rnd = random.Random(seed)
    g = Geo()
    for i, fn in enumerate(FOLIAGE[kind]):
        start = len(g.verts)
        fn(g, rnd)
        _fit(g, g.verts[start:], i * 1.0)
    high = mesh_object("tmp_twig_high", g.bm)
    high.data.materials.append(twig_material("SRC_Twig"))
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    for i in range(2):
        x0 = i * 1.0
        vs = [bm.verts.new(p) for p in ((x0 - CARD_W / 2, 0, 0), (x0 + CARD_W / 2, 0, 0),
                                         (x0 + CARD_W / 2, CARD_H, 0), (x0 - CARD_W / 2, CARD_H, 0))]
        f = bm.faces.new(vs)
        for l, u in zip(f.loops, ((i / 2, 0), ((i + 1) / 2, 0), ((i + 1) / 2, 1), (i / 2, 1))):
            l[uv].uv = u
    low = mesh_object("tmp_card_low", bm)
    low.data.materials.append(node_mat("tmp_card")[0])
    S = size * ss
    maps = {}
    try:
        for kind_, nc, smp in (('DIFFUSE', False, 2), ('AO', False, 16), ('EMIT', False, 1), ('NORMAL', True, 2)):
            im = new_image("tmp_" + kind_, S, alpha=True, non_color=nc, color=(0.0, 0.0, 0.0, 0.0))
            bake(low, high, kind_, im, extrusion=0.08, max_ray=0.25, samples=smp, margin=0)
            maps[kind_] = _arr(im)
            bpy.data.images.remove(im)
    finally:
        tris_high = tris(high)
        bpy.data.objects.remove(high, do_unlink=True)
        bpy.data.objects.remove(low, do_unlink=True)
    cov = (maps['EMIT'][..., :1] > 0.5).astype(np.float32)
    ao = 1.0 - ao_strength * (1.0 - maps['AO'][..., :1])
    k = _down(cov, ss)
    kk = np.maximum(k, 1e-6)
    col = np.where(k > 0, _down(maps['DIFFUSE'][..., :3] * ao * cov, ss) / kk, 0.0)
    nor = np.where(k > 0, _down(maps['NORMAL'][..., :3] * cov, ss) / kk, np.array([0.5, 0.5, 1.0], np.float32))
    alpha = k / (ss * ss)
    base = "Foliage_" + kind
    out_c = new_image("T_%s_BaseColor" % base, size, alpha=True)
    out_c.pixels.foreach_set(np.concatenate([col, alpha], axis=2).astype(np.float32).ravel())
    out_n = new_image("T_%s_Normal" % base, size, non_color=True)
    out_n.pixels.foreach_set(np.concatenate([nor, np.ones_like(alpha)], axis=2).astype(np.float32).ravel())
    save_png(out_c, out_c.name)
    save_png(out_n, out_n.name)
    baked_material("M_" + base, out_c, out_n, None, alpha=True)
    return tris_high, float(alpha.mean())


# ================================================================= 3. tree skeleton

class Limb:
    def __init__(self, pts, radii, level, mat):
        self.pts, self.radii, self.level, self.mat = pts, radii, level, mat


class Card:
    def __init__(self, p, x, y, w, h, variant, rank):
        self.p, self.x, self.y, self.w, self.h, self.variant, self.rank = p, x, y, w, h, variant, rank


class Spine:
    """Trunk centre line: gentle S-curve plus a lean, zero offset at the ground."""

    def __init__(self, rnd, H, wob, lean):
        self.H = H
        self.wob = wob
        self.ph = [rnd.uniform(0, TAU) for _ in range(2)]
        a = rnd.uniform(0, TAU)
        self.lean = Vector((math.cos(a), math.sin(a), 0.0)) * lean

    def at(self, h):
        t = max(h, 0.0) / self.H
        o = Vector((math.sin(t * 2.3 * math.pi + self.ph[0]) - math.sin(self.ph[0]),
                    math.sin(t * 1.9 * math.pi + self.ph[1]) - math.sin(self.ph[1]), 0.0)) * self.wob * t
        return Vector((0.0, 0.0, h)) + o + self.lean * t * t


class Plan:
    def __init__(self, H, r0, spine, mats):
        self.H, self.r0, self.spine, self.mats = H, r0, spine, mats
        self.limbs, self.cards = [], []
        self.trunk_hs = []
        self.split = None          # trunk faces above this height use material 1
        self.flare, self.roots, self.root_phase, self.taper, self.r_top = 0.8, 5, 0.0, 0.9, 0.01
        self.center = None         # (centre, vertical squash) for card normals; None = around the trunk
        self.variants = 2
        self.card_scale = 1.0
        self.fold_share = 0.6         # LOD0 cards folded along their middle (more volume, 2 more triangles)

    def r(self, h):
        t = min(max(h, 0.0) / self.H, 1.0)
        return self.r0 * (1 - t) ** self.taper + self.r_top * (1 - t * 0.5)

    def axis(self, h):
        return self.spine.at(h)

    def surface(self, h, az, k=0.6):
        return self.axis(h) + Vector((math.cos(az), math.sin(az), 0.0)) * self.r(h) * k


def dir_from(az, pitch):
    return Vector((math.cos(az) * math.cos(pitch), math.sin(az) * math.cos(pitch), math.sin(pitch)))


def branch_path(p0, az, pitch_fn, L, n, jitter, rnd):
    pts, p = [p0.copy()], p0.copy()
    for k in range(1, n):
        f = k / (n - 1)
        a = az + (rnd.uniform(-jitter, jitter) if jitter else 0.0)
        p = p + dir_from(a, pitch_fn(f) + (rnd.uniform(-jitter, jitter) * 0.5 if jitter else 0.0)) * (L / (n - 1))
        pts.append(p.copy())
    return pts


def taper(r, n=5, tip=0.18):
    return [r * (1 - (1 - tip) * k / (n - 1)) for k in range(n)]


def card_at(P, p, ydir, roll, size, variant, rnd):
    y = ydir.normalized()
    x = y.cross(UP)
    if x.length < 1e-3:
        x = y.cross(Vector((1.0, 0.0, 0.0)))
    x.normalize()
    if roll:
        x = Quaternion(y, roll) @ x
    size *= CARD_SCALE * P.card_scale
    P.cards.append(Card(p - y * CARD_H * size * 0.06, x, y, CARD_W * size, CARD_H * size, variant, rnd.random()))


def _heights(H, dense_to, step):
    hs = [-0.35, 0.0, 0.08, 0.18, 0.32, 0.5, 0.75, 1.1]
    h = 1.6
    while h < H - 0.6:
        hs.append(h)
        h += step
    return hs + [H - 0.25, H]


# ---- Norway spruce

def spruce_branch(P, rnd, h, az, L, t):
    p0 = P.surface(h, az, 0.6)
    pitch0 = -0.38 + 0.95 * t ** 1.6 + rnd.uniform(-0.08, 0.08)
    droop, up_tip = 0.35 * (1 - t), 0.45
    pts = branch_path(p0, az, lambda f: pitch0 - droop * f + up_tip * f ** 3, L, 5, 0.08, rnd)
    r = 0.006 + 0.01 * L
    P.limbs.append(Limb(pts, taper(r), 1, 0))
    s, side = 0.15 * L, rnd.choice((-1, 1))
    while s < L * 0.93:
        p, tg = point_tangent(pts, s)
        f = s / L
        size = (0.6 + 0.4 * (1 - f)) * (0.75 + 0.25 * (1 - t)) * rnd.uniform(0.9, 1.15)
        hor = Vector((tg.x, tg.y, 0.0))
        hor = hor.normalized() if hor.length > 1e-4 else Vector((1.0, 0.0, 0.0))
        y = Quaternion(UP, side * rnd.uniform(0.5, 1.05)) @ hor
        y.z = tg.z * 0.5 - rnd.uniform(0.15, 0.7) * (1 - t)
        card_at(P, p, y, rnd.uniform(-0.6, 0.6), size, 0 if rnd.random() < 0.7 else 1, rnd)
        side = -side
        s += CARD_H * size * rnd.uniform(0.38, 0.52)
    p, tg = point_tangent(pts, L * 0.9)
    card_at(P, p, tg, rnd.uniform(-0.3, 0.3), 0.75, 1, rnd)


def plan_spruce(seed, H, young=False):
    rnd = random.Random(seed)
    P = Plan(H, 0.017 * H + 0.04, Spine(rnd, H, 0.12, 0.25), ["Bark_Spruce", "Foliage_Spruce"])
    P.flare, P.roots, P.root_phase, P.taper, P.r_top = 0.9, 5, rnd.uniform(0, TAU), 0.95, 0.01
    P.trunk_hs = _heights(H, 1.1, 0.9)
    cb = H * (0.05 if young else 0.15)
    for i in range(3 if young else 12):          # dead, bare lower branches
        h = rnd.uniform(0.9, max(1.2, cb + 0.8))
        az = rnd.uniform(0, TAU)
        L = rnd.uniform(0.25, 1.1)
        pit = rnd.uniform(-0.55, -0.15)
        pts = branch_path(P.surface(h, az, 0.7), az, lambda f, a=pit: a - 0.2 * f, L, 3, 0.2, rnd)
        P.limbs.append(Limb(pts, [0.012 * L + 0.008, 0.008, 0.003], 9, 0))
    h = cb
    while h < H - 0.45:
        t = (h - cb) / (H - cb)
        L = (0.2 * H * (1 - t) ** 0.85 + 0.3) * rnd.uniform(0.85, 1.1)
        n = rnd.choice((4, 5, 5, 6))
        a0 = rnd.uniform(0, TAU)
        for j in range(n):
            spruce_branch(P, rnd, h, a0 + TAU * j / n + rnd.uniform(-0.3, 0.3), L * rnd.uniform(0.85, 1.05), t)
        if t < 0.9:                              # interwhorl branches fill the gaps between whorls
            for dh in (0.14, 0.27):
                spruce_branch(P, rnd, h + dh, rnd.uniform(0, TAU), L * rnd.uniform(0.4, 0.6), t)
        h += rnd.uniform(0.33, 0.5) * (0.85 if young else 1.0)
    top = P.axis(H - 0.55)
    for k in range(3):
        card_at(P, top, UP + dir_from(k * TAU / 3, 0) * 0.15, k * TAU / 3, 0.9, 1, rnd)
    return P


# ---- Scots pine

def pine_tufts(P, rnd, pts, L):
    p, tg = point_tangent(pts, L * 0.97)
    n = rnd.choice((3, 4, 4, 5))
    ax = perp(tg)
    for k in range(n):
        tilt = Quaternion(ax, rnd.uniform(0.35, 0.7)) @ tg
        y = Quaternion(tg, TAU * k / n + rnd.uniform(-0.3, 0.3)) @ tilt
        card_at(P, p - tg * 0.08, y + UP * 0.25, rnd.uniform(-0.5, 0.5), rnd.uniform(0.75, 1.0), rnd.randint(0, 1), rnd)
    s = L * 0.25
    while s < L * 0.88:
        p, tg = point_tangent(pts, s)
        y = Quaternion(UP, rnd.choice((-1, 1)) * rnd.uniform(0.5, 1.3)) @ tg
        y.z += rnd.uniform(0.2, 0.6)
        card_at(P, p, y, rnd.uniform(-0.8, 0.8), rnd.uniform(0.7, 0.95), rnd.randint(0, 1), rnd)
        s += rnd.uniform(0.16, 0.25)


def pine_branch(P, rnd, h, az, L, t):
    p0 = P.surface(h, az, 0.6)
    pitch0 = 0.05 + 0.75 * t + rnd.uniform(-0.12, 0.12)
    pts = branch_path(p0, az, lambda f: pitch0 + 0.3 * f * f - 0.15 * f * (1 - t), L, 5, 0.25, rnd)
    r = 0.009 + 0.013 * L
    P.limbs.append(Limb(pts, taper(r), 1, 1))
    tips = [(pts, L)]
    for k in range(int(L / 0.55)):
        s = L * rnd.uniform(0.25, 0.8)
        p, tg = point_tangent(pts, s)
        a2 = math.atan2(tg.y, tg.x) + rnd.choice((-1, 1)) * rnd.uniform(0.6, 1.0)
        L2 = L * rnd.uniform(0.3, 0.5)
        b = math.asin(max(-1.0, min(1.0, tg.z))) + 0.25
        pts2 = branch_path(p, a2, lambda f, b=b: b + 0.2 * f, L2, 4, 0.3, rnd)
        P.limbs.append(Limb(pts2, taper(r * 0.35, 4), 2, 1))
        tips.append((pts2, L2))
    for pts_, L_ in tips:
        pine_tufts(P, rnd, pts_, L_)


def plan_pine(seed, H, young=False):
    rnd = random.Random(seed)
    P = Plan(H, 0.02 * H + 0.03, Spine(rnd, H, 0.15 if young else 0.25, 0.4),
             ["Bark_PineLower", "Bark_PineUpper", "Foliage_Pine"])
    P.fold_share = 0.15
    P.card_scale = 1.35
    P.flare, P.roots, P.root_phase, P.taper, P.r_top = 0.55, 4, rnd.uniform(0, TAU), 0.8, 0.02
    P.trunk_hs = _heights(H, 1.1, 1.0)
    cb = H * (0.4 if young else 0.58)
    P.split = cb * 0.8
    for i in range(3 if young else 7):           # broken stubs of old branches
        h = rnd.uniform(2.0, cb)
        az = rnd.uniform(0, TAU)
        L = rnd.uniform(0.1, 0.45)
        pts = branch_path(P.surface(h, az, 0.7), az, lambda f: -0.1, L, 2, 0.0, rnd)
        P.limbs.append(Limb(pts, [0.03, 0.02], 9, 1))
    h = cb
    while h < H - 0.6:
        t = (h - cb) / (H - cb)
        if young:
            L = 0.2 * H * (1 - t) ** 0.9 + 0.3
        else:
            L = 0.23 * H * math.sqrt(max(0.0, 1 - t * t)) * (0.65 + 0.35 * (1 - t)) + 0.4
        n = rnd.choice((3, 4, 4, 5))
        a0 = rnd.uniform(0, TAU)
        for j in range(n):
            pine_branch(P, rnd, h, a0 + TAU * j / n + rnd.uniform(-0.35, 0.35), L * rnd.uniform(0.8, 1.1), t)
        h += rnd.uniform(0.5, 0.75)
    top = P.axis(H - 0.4)
    for k in range(4):
        card_at(P, top, UP + dir_from(k * TAU / 4, 0) * 0.5, k, 0.85, rnd.randint(0, 1), rnd)
    return P


# ---- Downy birch

def birch_cards(P, rnd, pts, L, t, start):
    s = L * start
    while s < L:
        p, tg = point_tangent(pts, s)
        a = P.axis(p.z)
        o = Vector((p.x - a.x, p.y - a.y, 0.0))
        o = o.normalized() if o.length > 1e-3 else Vector((1.0, 0.0, 0.0))
        for _ in range(2 if rnd.random() < 0.5 else 1):   # loose clumps of twigs pointing every way
            rv = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized()
            y = o * 0.6 + rv * 0.9 + Vector((0.0, 0.0, -rnd.uniform(0.2, 0.9) * (1.0 - 0.5 * t)))
            card_at(P, p, y, rnd.uniform(0, TAU), rnd.uniform(0.55, 0.85), rnd.randint(0, 1), rnd)
        s += rnd.uniform(0.12, 0.2)


def birch_branch(P, rnd, h, az, L, t):
    p0 = P.surface(h, az, 0.5)
    pitch0 = rnd.uniform(0.6, 1.0)
    droop = (pitch0 + 0.45) * rnd.uniform(0.7, 1.0)
    pts = branch_path(p0, az, lambda f: pitch0 - droop * f ** 1.5, L, 5, 0.15, rnd)
    r = 0.01 + 0.016 * L
    P.limbs.append(Limb(pts, taper(r), 1, 1))
    n2 = max(3, int(L / 0.32))
    for k in range(n2):
        s = L * (0.25 + 0.7 * (k + rnd.random()) / n2)
        p, tg = point_tangent(pts, s)
        a2 = math.atan2(tg.y, tg.x) + rnd.choice((-1, 1)) * rnd.uniform(0.5, 1.0)
        L2 = L * rnd.uniform(0.3, 0.5) * (1 - 0.4 * s / L)
        pb = math.asin(max(-1.0, min(1.0, tg.z))) * 0.5
        pts2 = branch_path(p, a2, lambda f, pb=pb: pb - 0.7 * f ** 1.3, L2, 4, 0.2, rnd)
        P.limbs.append(Limb(pts2, taper(max(r * 0.4, 0.006), 4), 2, 1))
        birch_cards(P, rnd, pts2, L2, t, 0.1)
    birch_cards(P, rnd, pts, L, t, 0.45)


def plan_birch(seed, H, young=False):
    rnd = random.Random(seed)
    P = Plan(H, 0.011 * H + 0.035, Spine(rnd, H, 0.3, 0.6), ["Bark_BirchBase", "Bark_Birch", "Foliage_Birch"])
    P.flare, P.roots, P.root_phase, P.taper, P.r_top = 0.45, 4, rnd.uniform(0, TAU), 0.85, 0.008
    P.trunk_hs = _heights(H, 1.1, 0.8)
    P.split = 0.45 if young else rnd.uniform(0.7, 1.4)
    cb = H * (0.25 if young else 0.32)
    P.center = (P.axis(cb + (H - cb) * 0.5) + Vector((0, 0, cb + (H - cb) * 0.5 - P.axis(0).z)) * 0, 0.6)
    P.center = (Vector((P.axis(cb + (H - cb) * 0.5).x, P.axis(cb + (H - cb) * 0.5).y, cb + (H - cb) * 0.5)), 0.6)
    h, a = cb, rnd.uniform(0, TAU)
    while h < H * 0.95:
        t = (h - cb) / (H - cb)
        L = 0.32 * H * (0.25 + 0.75 * math.sin(math.pi * 0.9 * (1 - t) ** 0.8 + 0.1)) * rnd.uniform(0.8, 1.1)
        birch_branch(P, rnd, h, a, L * (0.85 if young else 1.0), t)
        a += 2.39996 + rnd.uniform(-0.3, 0.3)
        h += rnd.uniform(0.3, 0.55) * (0.85 if young else 1.0)
    top = P.axis(H - 0.4)
    for k in range(4):
        card_at(P, top, UP + dir_from(k * TAU / 4, 0) * 0.6, k, 0.9, rnd.randint(0, 1), rnd)
    return P


# ================================================================= tree meshes (LOD0/1/2)

LOD_CARDS = ((1.0, 1.0), (0.5, 1.25), (0.2, 1.8))     # (share of cards kept, card scale)


def _lod_list(xs, lod):
    if lod == 0 or len(xs) <= 2:
        return list(xs)
    if lod == 1:
        return [xs[i] for i in sorted({0, len(xs) // 2, len(xs) - 1})]
    return [xs[0], xs[-1]]


def _lod_heights(hs, lod):
    if lod == 0:
        return hs
    step = 2 if lod == 1 else 4
    keep = [hs[0], hs[1]] + hs[2:-1][step - 1::step] + [hs[-1]]
    return sorted(set(keep))


def _limb_sides(r, lod):
    tbl = ((6, 4, 3), (4, 3, 3), (3, 3, 3))[lod]
    return tbl[0] if r > 0.05 else tbl[1] if r > 0.02 else tbl[2]


def _keep_limb(L, lod):
    if lod == 0:
        return True
    if lod == 1:
        return L.radii[0] >= 0.012 and (L.level != 9 or L.radii[0] > 0.015)
    return L.level == 1 and L.radii[0] > 0.035


def emit_tube(bm, uvl, pts, rfunc, sides, mat, tile=1.0):
    """Bark tube; UVs keep the bark texel square (u repeats a whole number of times around)."""
    circ = TAU * sum(rfunc(0, TAU * i / sides) for i in range(sides)) / sides
    u_rep = max(1, round(circ / tile))
    v_rate = u_rep / max(circ, 1e-3)
    rings, s = [], 0.0
    for k, (p, (t, n, b)) in enumerate(zip(pts, transport(pts))):
        if k:
            s += (p - pts[k - 1]).length
        ring = [bm.verts.new(p + (n * math.cos(a) + b * math.sin(a)) * rfunc(k, a))
                for a in (TAU * i / sides for i in range(sides))]
        rings.append((ring, s * v_rate))
    faces = []
    for k in range(len(rings) - 1):
        (r0, v0), (r1, v1) = rings[k], rings[k + 1]
        for i in range(sides):
            j = (i + 1) % sides
            f = bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
            f.material_index = mat
            f.smooth = True
            u0, u1 = i / sides * u_rep, (i + 1) / sides * u_rep
            for l, uv in zip(f.loops, ((u0, v0), (u1, v0), (u1, v1), (u0, v1))):
                l[uvl].uv = uv
            faces.append(f)
    return faces


def emit_card(bm, uvl, c, scale, fold, mat, nvar):
    w, h = c.w * scale, c.h * scale
    x, y = c.x, c.y
    n = x.cross(y).normalized()
    u0, u1 = c.variant / nvar, (c.variant + 1) / nvar
    sag = n * (-0.1 * h)
    if fold:
        base = [c.p - x * w / 2, c.p + n * w * 0.12, c.p + x * w / 2]
        us = (u0, (u0 + u1) / 2, u1)
    else:
        base = [c.p - x * w / 2, c.p + x * w / 2]
        us = (u0, u1)
    vb = [bm.verts.new(q) for q in base]
    vt = [bm.verts.new(q + y * h + sag) for q in base]
    for i in range(len(base) - 1):
        f = bm.faces.new((vb[i], vb[i + 1], vt[i + 1], vt[i]))
        f.material_index = mat
        f.smooth = True
        for l, uv in zip(f.loops, ((us[i], 0), (us[i + 1], 0), (us[i + 1], 1), (us[i], 1))):
            l[uvl].uv = uv
    return vb + vt, n


def crown_normal(P, co, fn):
    if P.center is None:
        a = P.axis(co.z)
        o = Vector((co.x - a.x, co.y - a.y, 0.0))
        o = o.normalized() if o.length > 1e-4 else Vector((1.0, 0.0, 0.0))
        o = (o + UP * 0.45).normalized()
    else:
        c, squash = P.center
        o = co - c
        o.z *= squash
        o = (o.normalized() if o.length > 1e-4 else UP) + UP * 0.2
        o.normalize()
    if fn.dot(o) < 0:
        fn = -fn
    return (fn * 0.3 + o * 0.7).normalized()


def tree_mesh(name, P, lod):
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    hs = _lod_heights(P.trunk_hs, lod)
    pts = [P.axis(h) for h in hs]

    def rf(k, a):
        h = hs[k]
        fl = P.flare * math.exp(-max(h, 0.0) / 0.35)
        lobe = max(0.0, math.cos(P.roots * a + P.root_phase)) ** 3
        return P.r(h) * (1.0 + fl * (0.2 + 0.8 * lobe))

    for f in emit_tube(bm, uvl, pts, rf, (12, 8, 5)[lod], 0):
        if P.split is not None:
            c = f.calc_center_median()
            if c.z > P.split + 0.35 * noise.noise(c * 1.7):
                f.material_index = 1
    for L in P.limbs:
        if not _keep_limb(L, lod):
            continue
        lp, lr = _lod_list(L.pts, lod), _lod_list(L.radii, lod)
        emit_tube(bm, uvl, lp, lambda k, a, lr=lr: lr[k], _limb_sides(L.radii[0], lod), L.mat)
    keep, scale = LOD_CARDS[lod]
    fol = len(P.mats) - 1
    custom = {}
    for c in P.cards:
        if c.rank > keep:
            continue
        verts, fn = emit_card(bm, uvl, c, scale, lod == 0 and c.rank < P.fold_share, fol, P.variants)
        for v in verts:
            custom[v] = crown_normal(P, v.co, fn)
    bm.verts.index_update()
    by_index = {v.index: n for v, n in custom.items()}
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    normals = [tuple(by_index[i]) if i in by_index else tuple(v.normal) for i, v in enumerate(me.vertices)]
    me.normals_split_custom_set_from_vertices(normals)
    return me


# ================================================================= billboard (LOD3)

def render_billboard(obj, name, res=(256, 512), samples=32):
    sc = bpy.context.scene
    was = {o.name: o.hide_render for o in sc.objects}
    for o in sc.objects:
        o.hide_render = o is not obj and o.type == 'MESH'
    pts = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    xs, ys, zs = [p.x for p in pts], [p.y for p in pts], [p.z for p in pts]
    W = max(max(xs) - min(xs), max(ys) - min(ys))
    z0 = -0.2
    Hf = max(max(zs) - z0, 2 * W) * 1.02
    Wf = Hf / 2
    cx, cy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
    cam = bpy.data.objects.get("LE_BB_Cam")
    if cam is None:
        cam = link(bpy.data.objects.new("LE_BB_Cam", bpy.data.cameras.new("LE_BB_Cam")))
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = Hf
    cam.data.clip_end = 500
    cam.location = (cx, cy - 80.0, z0 + Hf / 2)
    cam.rotation_euler = (math.pi / 2, 0.0, 0.0)
    sun = bpy.data.objects.get("LE_BB_Sun")
    if sun is None:
        sun = link(bpy.data.objects.new("LE_BB_Sun", bpy.data.lights.new("LE_BB_Sun", 'SUN')))
    sun.data.energy = 2.5
    sun.rotation_euler = (math.radians(50), 0.0, math.radians(-30))
    sun.hide_render = False
    prev = (sc.camera, sc.render.resolution_x, sc.render.resolution_y, sc.render.film_transparent,
            sc.render.filepath, sc.render.resolution_percentage)
    sc.camera = cam
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = samples
    sc.cycles.transparent_max_bounces = 32
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGBA'
    path = os.path.join(TEX_DIR, "T_%s_Billboard_BaseColor.png" % name)
    sc.render.filepath = path
    try:
        bpy.ops.render.render(write_still=True)
    finally:
        sc.camera, sc.render.resolution_x, sc.render.resolution_y, sc.render.film_transparent, \
            sc.render.filepath, sc.render.resolution_percentage = prev
        for o in sc.objects:
            if o.name in was:
                o.hide_render = was[o.name]
        sun.hide_render = True
    return path, Wf, Hf, cx, cy, z0


def billboard_object(name, path, Wf, Hf, cx, cy, z0, coll):
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    custom = {}
    c = Vector((cx, cy, z0))
    for ax in (Vector((1.0, 0.0, 0.0)), Vector((0.0, 1.0, 0.0))):
        a = ax * (Wf / 2)
        bv = [bm.verts.new(q) for q in (c - a, c + a, c + a + UP * Hf, c - a + UP * Hf)]
        f = bm.faces.new(bv)
        f.smooth = True
        for l, uv in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
            l[uvl].uv = uv
        for v in bv:
            o = Vector((v.co.x - cx, v.co.y - cy, 0.0)).normalized()
            custom[v] = (o * 0.6 + UP * (0.3 if v.co.z < z0 + Hf / 2 else 0.8)).normalized()
    bm.verts.index_update()
    by_index = {v.index: n for v, n in custom.items()}
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.normals_split_custom_set_from_vertices([tuple(by_index[i]) for i in range(len(me.vertices))])
    img = bpy.data.images.load(path, check_existing=True)
    img.reload()
    me.materials.append(baked_material("M_%s_Billboard" % name.replace("SM_", "").rsplit("_LOD", 1)[0], img, None, None, alpha=True))
    return link(bpy.data.objects.new(name, me), coll)


# ================================================================= build

TREES = {
    "Spruce_A": (lambda: plan_spruce(101, 16.0)),
    "Spruce_B": (lambda: plan_spruce(202, 11.0, True)),
    "Pine_A": (lambda: plan_pine(303, 17.0)),
    "Pine_B": (lambda: plan_pine(404, 11.0, True)),
    "Birch_A": (lambda: plan_birch(505, 13.0)),
    "Birch_B": (lambda: plan_birch(606, 9.0, True)),
}


def build_tree(key):
    name = "Tree_" + key
    for o in list(bpy.data.objects):
        if o.name.startswith("SM_%s_LOD" % name):
            bpy.data.objects.remove(o, do_unlink=True)
    for me in list(bpy.data.meshes):              # old meshes would push the new names to ".001"
        if me.name.startswith("SM_%s_LOD" % name) and me.users == 0:
            bpy.data.meshes.remove(me)
    P = TREES[key]()
    coll = collection("Trees")
    objs = []
    for lod in range(3):
        me = tree_mesh("SM_%s_LOD%d" % (name, lod), P, lod)
        for mn in P.mats:
            me.materials.append(bpy.data.materials["M_" + mn])
        objs.append(link(bpy.data.objects.new(me.name, me), coll))
    path, Wf, Hf, cx, cy, z0 = render_billboard(objs[0], name)
    objs.append(billboard_object("SM_%s_LOD3" % name, path, Wf, Hf, cx, cy, z0, coll))
    export_fbx(objs, "Trees/SM_%s.fbx" % name)
    for o in objs[1:]:
        o.hide_set(True)
        o.hide_render = True
    return {"tris": [tris(o) for o in objs], "cards": len(P.cards), "limbs": len(P.limbs),
            "height": round(max((o.matrix_world @ Vector(c)).z for c in objs[0].bound_box for o in [objs[0]]), 2)}
