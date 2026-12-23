"""Hand items of the prototype: stick, hand stone, flint flake (sharp stone), spear, a handful of berries,
a piece of meat (raw + cooked textures on one mesh) and an animal hide.

Needs le_blend.py, le_plants.py and le_props.py loaded first (le_all.py does that).
Every item is one game mesh with an object-space procedural material that is baked to its own textures
(colour x AO with smoothness in alpha, normal from the procedural bump). Stick and berries reuse the dead-wood
and bilberry textures. Axes: Blender -Y becomes Unity +Z, so long items lie along Y with their working end at -Y.
Origins sit in the middle of each item (as the old placeholder meshes), so held offsets in the game still fit.
"""
import bpy, bmesh, math, os, random
import numpy as np
from mathutils import Vector, Quaternion, Matrix, noise


# ================================================================= object-space node helpers

def ocoords(nt, scale=(1.0, 1.0, 1.0), offset=(0.0, 0.0, 0.0)):
    tc = nt.nodes.new('ShaderNodeTexCoord')
    mp = nt.nodes.new('ShaderNodeMapping')
    mp.inputs['Location'].default_value = offset
    mp.inputs['Scale'].default_value = scale
    nt.links.new(tc.outputs['Object'], mp.inputs['Vector'])
    return mp.outputs['Vector']


def noise3(nt, vec, scale, detail=4.0, rough=0.55, dist=0.0):
    n = nt.nodes.new('ShaderNodeTexNoise')
    n.noise_dimensions = '3D'
    nt.links.new(vec, n.inputs['Vector'])
    n.inputs['Scale'].default_value = scale
    n.inputs['Detail'].default_value = detail
    n.inputs['Roughness'].default_value = rough
    n.inputs['Distortion'].default_value = dist
    return n


def vor3(nt, vec, scale, feature='F1'):
    v = nt.nodes.new('ShaderNodeTexVoronoi')
    v.voronoi_dimensions = '3D'
    v.feature = feature
    nt.links.new(vec, v.inputs['Vector'])
    v.inputs['Scale'].default_value = scale
    return v


def wave(nt, vec, scale, kind='BANDS', direction='X', distortion=0.0, detail=2.0):
    w = nt.nodes.new('ShaderNodeTexWave')
    w.wave_type = kind
    if kind == 'BANDS':
        w.bands_direction = direction
    else:
        w.rings_direction = direction
    nt.links.new(vec, w.inputs['Vector'])
    w.inputs['Scale'].default_value = scale
    w.inputs['Distortion'].default_value = distortion
    w.inputs['Detail'].default_value = detail
    return w


def axis(nt, vec, i):
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(vec, sep.inputs[0])
    return sep.outputs[i]


def ridge(nt, fac, width):
    """1 on the 0.5 contour of a noise value (thin meandering lines), 0 away from it."""
    return mrange(nt, _m(nt, 'ABSOLUTE', _m(nt, 'SUBTRACT', fac, 0.5)), 0.0, width, 1.0, 0.0, smooth=True)


# ================================================================= materials

def flint_material(name, cortex_y=0.032):
    """Late-glacial flint: dark grey-brown, glassy, faint banding and percussion ripples; a chalky
    cortex (the rind of the nodule) left on the back end, where the hand holds it (object y above cortex_y)."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    big = noise3(nt, v, 30.0, 5.0)
    col = ramp(nt, big.outputs['Fac'], [(0.3, (0.03, 0.028, 0.026)), (0.55, (0.06, 0.052, 0.045)), (0.8, (0.11, 0.09, 0.07))])
    band = wave(nt, v, 25.0, 'BANDS', 'DIAGONAL', 6.0, 3.0)
    col = mixc(nt, 0.2, col, band.outputs['Fac'], 'OVERLAY')
    cloud = noise3(nt, v, 90.0, 3.0)
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, cloud.outputs['Fac'], 0.55, 0.7), 0.3), col, (0.15, 0.14, 0.13))
    ring = wave(nt, ocoords(nt, offset=(0.0, -0.06, 0.0)), 160.0, 'RINGS', 'SPHERICAL', 1.5, 1.0)
    y = axis(nt, v, 1)
    edge_n = noise3(nt, v, 9.0, 2.0)
    yc = _m(nt, 'ADD', y, _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', edge_n.outputs['Fac'], 0.5), 0.02))
    cortex = mrange(nt, yc, cortex_y - 0.003, cortex_y + 0.003, smooth=True)
    pit = noise3(nt, v, 300.0, 4.0, 0.6)
    ccol = ramp(nt, pit.outputs['Fac'], [(0.35, (0.3, 0.28, 0.23)), (0.65, (0.4, 0.38, 0.32))])
    col = mixc(nt, cortex, col, ccol)
    rough = mrange(nt, cortex, 0.0, 1.0, 0.2, 0.92)
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', ring.outputs['Fac'], 0.12), _m(nt, 'MULTIPLY', _m(nt, 'MULTIPLY', pit.outputs['Fac'], cortex), 0.5))
    finish(nt, bsdf, col, rough, h, 0.35, 0.0008)
    return m


def cobble_material(name):
    """River cobble of fine-grained grey sandstone: soft colour drift, tiny grains, one thin pale vein,
    rusty iron stain, water-worn and smooth."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    big = noise3(nt, v, 12.0, 6.0)
    col = ramp(nt, big.outputs['Fac'], [(0.3, (0.07, 0.068, 0.062)), (0.5, (0.12, 0.115, 0.105)), (0.7, (0.17, 0.16, 0.145))])
    tint = noise3(nt, v, 3.0, 3.0)
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, tint.outputs['Fac'], 0.45, 0.65), 0.5), col, (0.14, 0.11, 0.08))
    gr = vor3(nt, v, 900.0)
    g = bw(nt, gr.outputs['Color'])
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, g, 0.12, 0.06), 0.6), col, (0.07, 0.068, 0.064))
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, g, 0.9, 0.96), 0.5), col, (0.38, 0.37, 0.35))
    vein = ridge(nt, noise3(nt, v, 6.0, 2.0).outputs['Fac'], 0.005)
    col = mixc(nt, _m(nt, 'MULTIPLY', vein, 0.4), col, (0.3, 0.29, 0.27))
    st = noise3(nt, v, 5.0, 4.0)
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, st.outputs['Fac'], 0.58, 0.72), 0.4), col, (0.22, 0.14, 0.08))
    fine = noise3(nt, v, 500.0, 2.0)
    rough = _m(nt, 'ADD', 0.6, _m(nt, 'MULTIPLY', g, 0.1))
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', fine.outputs['Fac'], 0.2), _m(nt, 'MULTIPLY', vein, 0.08))
    finish(nt, bsdf, col, rough, h, 0.3, 0.0012)
    return m


def shaft_material(name):
    """Spear shaft: a debarked, fire-hardened spruce sapling, aged grey-brown with long grain, scraped
    facets, cut-off knots, scorch marks, darker and polished where the hand grips it (object y 0 .. 0.45)."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    g = noise3(nt, ocoords(nt, (160.0, 3.0, 160.0)), 1.0, 5.0, 0.6)
    col = ramp(nt, g.outputs['Fac'], [(0.4, (0.13, 0.075, 0.038)), (0.5, (0.22, 0.135, 0.068)), (0.6, (0.31, 0.21, 0.11))])
    fg = noise3(nt, ocoords(nt, (700.0, 6.0, 700.0)), 1.0, 3.0, 0.5)
    col = mixc(nt, _m(nt, 'MULTIPLY', ridge(nt, fg.outputs['Fac'], 0.05), 0.45), col, (0.08, 0.045, 0.022))
    big = noise3(nt, v, 5.0, 4.0)
    col = mixc(nt, 0.25, col, big.outputs['Fac'], 'OVERLAY')
    scr = noise3(nt, ocoords(nt, (40.0, 1.5, 40.0)), 1.0, 2.0)
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, scr.outputs['Fac'], 0.55, 0.62), 0.35), col, (0.32, 0.24, 0.15))
    sc = noise3(nt, v, 8.0, 5.0, 0.6)
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, sc.outputs['Fac'], 0.6, 0.7, smooth=True), 0.7), col, (0.04, 0.025, 0.015))
    kn = vor3(nt, ocoords(nt, (1.0, 0.35, 1.0)), 9.0)
    knot = mrange(nt, kn.outputs['Distance'], 0.035, 0.018, smooth=True)
    knot_ring = _m(nt, 'MULTIPLY', mrange(nt, kn.outputs['Distance'], 0.055, 0.035), _m(nt, 'SUBTRACT', 1.0, knot))
    col = mixc(nt, knot, col, (0.06, 0.035, 0.02))
    col = mixc(nt, _m(nt, 'MULTIPLY', knot_ring, 0.6), col, (0.1, 0.06, 0.035))
    y = axis(nt, v, 1)
    grip = _m(nt, 'MULTIPLY', mrange(nt, y, -0.05, 0.05, smooth=True), mrange(nt, y, 0.5, 0.4, smooth=True))
    col = mixc(nt, _m(nt, 'MULTIPLY', grip, 0.5), col, (0.08, 0.05, 0.03))
    rough = _m(nt, 'SUBTRACT', 0.82, _m(nt, 'MULTIPLY', grip, 0.25))
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', g.outputs['Fac'], 0.4), _m(nt, 'MULTIPLY', knot, 0.5))
    h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', scr.outputs['Fac'], 0.3))
    finish(nt, bsdf, col, rough, h, 0.45, 0.0015)
    return m


def sinew_material(name, y0=-0.885, y1=-0.8):
    """Sinew lashing wound tight round the split shaft, birch-tar glue showing at both ends."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    wr = wave(nt, ocoords(nt, (1.0, 1.0, 1.0)), 220.0, 'BANDS', 'Y', 2.0, 2.0)
    n = noise3(nt, v, 120.0, 3.0)
    col = ramp(nt, n.outputs['Fac'], [(0.3, (0.22, 0.15, 0.08)), (0.7, (0.4, 0.29, 0.16))])
    col = mixc(nt, _m(nt, 'MULTIPLY', wr.outputs['Fac'], 0.5), col, (0.1, 0.065, 0.035))
    y = axis(nt, v, 1)
    tar = _m(nt, 'MAXIMUM', mrange(nt, y, y0 + 0.012, y0 + 0.004, smooth=True), mrange(nt, y, y1 - 0.012, y1 - 0.004, smooth=True))
    col = mixc(nt, tar, col, (0.012, 0.01, 0.008))
    rough = mrange(nt, tar, 0.0, 1.0, 0.75, 0.3)
    h = _m(nt, 'ADD', wr.outputs['Fac'], _m(nt, 'MULTIPLY', n.outputs['Fac'], 0.3))
    finish(nt, bsdf, col, rough, h, 0.8, 0.0012)
    return m


def meat_material(name, cooked=False):
    """Meat: muscle fibres along x, a strip of fat along one side (+y), soft marbling, silverskin sheen.
    Raw: deep wet maroon. Cooked: dark browned crust, charred spots, rendered golden fat."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    fib = noise3(nt, ocoords(nt, (8.0, 120.0, 120.0)), 1.0, 5.0, 0.6)
    big = noise3(nt, v, 25.0, 4.0)
    y = axis(nt, v, 1)
    yc = _m(nt, 'ADD', y, _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', big.outputs['Fac'], 0.5), 0.03))
    fat = mrange(nt, yc, 0.036, 0.042, smooth=True)
    marb = _m(nt, 'MULTIPLY', ridge(nt, noise3(nt, v, 30.0, 3.0).outputs['Fac'], 0.006), 0.22)
    blot = noise3(nt, v, 12.0, 4.0)
    if not cooked:
        col = ramp(nt, fib.outputs['Fac'], [(0.3, (0.11, 0.008, 0.01)), (0.55, (0.2, 0.016, 0.018)), (0.8, (0.3, 0.035, 0.03))])
        col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, blot.outputs['Fac'], 0.4, 0.65), 0.5), col, (0.06, 0.004, 0.007))
        col = mixc(nt, marb, col, (0.45, 0.25, 0.22))
        sk = mrange(nt, noise3(nt, v, 18.0, 3.0).outputs['Fac'], 0.6, 0.7, smooth=True)
        col = mixc(nt, _m(nt, 'MULTIPLY', sk, 0.3), col, (0.4, 0.33, 0.36))
        col = mixc(nt, fat, col, (0.34, 0.27, 0.19))
        rough = mrange(nt, fat, 0.0, 1.0, 0.3, 0.6)
        h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', fib.outputs['Fac'], 0.5), _m(nt, 'MULTIPLY', fat, 0.2))
        finish(nt, bsdf, col, rough, h, 0.4, 0.0018)
    else:
        col = ramp(nt, fib.outputs['Fac'], [(0.3, (0.035, 0.016, 0.009)), (0.55, (0.075, 0.034, 0.016)), (0.8, (0.13, 0.06, 0.026))])
        col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, blot.outputs['Fac'], 0.35, 0.65), 0.5), col, (0.16, 0.075, 0.03))
        col = mixc(nt, _m(nt, 'MULTIPLY', marb, 0.6), col, (0.22, 0.12, 0.045))
        col = mixc(nt, _m(nt, 'MULTIPLY', fat, 0.9), col, (0.3, 0.17, 0.05))
        ch = noise3(nt, v, 16.0, 6.0, 0.65)
        char = mrange(nt, ch.outputs['Fac'], 0.56, 0.66, smooth=True)
        col = mixc(nt, char, col, (0.012, 0.009, 0.007))
        rough = _m(nt, 'ADD', 0.5, _m(nt, 'MULTIPLY', char, 0.35))
        crust = noise3(nt, v, 90.0, 4.0, 0.6)
        h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', fib.outputs['Fac'], 0.6), _m(nt, 'MULTIPLY', crust.outputs['Fac'], 0.5))
        finish(nt, bsdf, col, rough, h, 0.8, 0.002)
    return m


def fur_material(name):
    """Wolf fur seen from above: guard hairs flowing along the spine (y) in tufts with dark partings,
    a dark saddle down the back, grey-buff flanks, cream belly and leg edges, pale banded hair tips."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    strand = noise3(nt, ocoords(nt, (700.0, 40.0, 700.0)), 1.0, 4.0, 0.7)
    fine = noise3(nt, ocoords(nt, (1600.0, 90.0, 1600.0)), 1.0, 2.0, 0.6)
    tuft = vor3(nt, ocoords(nt, (55.0, 16.0, 55.0)), 1.0, 'DISTANCE_TO_EDGE')
    flow = noise3(nt, v, 9.0, 3.0)
    big = noise3(nt, v, 4.0, 5.0)
    x = axis(nt, v, 0)
    ax = _m(nt, 'ADD', _m(nt, 'ABSOLUTE', x), _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', flow.outputs['Fac'], 0.5), 0.05))
    col = ramp(nt, ax, [(0.02, (0.05, 0.042, 0.035)), (0.07, (0.15, 0.13, 0.11)), (0.14, (0.3, 0.26, 0.2)), (0.2, (0.45, 0.4, 0.31))])
    col = mixc(nt, 0.35, col, big.outputs['Fac'], 'OVERLAY')
    col = mixc(nt, 0.7, col, strand.outputs['Fac'], 'OVERLAY')
    tips = mrange(nt, fine.outputs['Fac'], 0.6, 0.75)
    col = mixc(nt, _m(nt, 'MULTIPLY', tips, 0.35), col, (0.55, 0.5, 0.42))
    part = mrange(nt, tuft.outputs['Distance'], 0.0, 0.12, 1.0, 0.0)
    col = mixc(nt, _m(nt, 'MULTIPLY', part, 0.6), col, (0.02, 0.017, 0.014))
    rough = 0.82
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', strand.outputs['Fac'], 0.5), _m(nt, 'MULTIPLY', tuft.outputs['Distance'], 2.0))
    h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', fine.outputs['Fac'], 0.3))
    finish(nt, bsdf, col, rough, h, 1.0, 0.004)
    return m


def stick_material(name):
    """Dead branch: grey-brown bark with long splits and flaking, patches where it has peeled to pale grey
    wood, a few tiny lichen rosettes; object space, so nothing repeats along the stick."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    big = noise3(nt, v, 9.0, 5.0)
    bark = ramp(nt, big.outputs['Fac'], [(0.3, (0.05, 0.042, 0.035)), (0.55, (0.09, 0.075, 0.06)), (0.8, (0.13, 0.11, 0.09))])
    spl = noise3(nt, ocoords(nt, (120.0, 6.0, 120.0)), 1.0, 4.0, 0.6)
    split = ridge(nt, spl.outputs['Fac'], 0.03)
    bark = mixc(nt, _m(nt, 'MULTIPLY', split, 0.8), bark, (0.015, 0.012, 0.01))
    grain = noise3(nt, ocoords(nt, (220.0, 4.0, 220.0)), 1.0, 3.0)
    wood = ramp(nt, grain.outputs['Fac'], [(0.3, (0.13, 0.115, 0.095)), (0.7, (0.21, 0.185, 0.155))])
    pe = noise3(nt, v, 14.0, 4.0, 0.6)
    peel = mrange(nt, pe.outputs['Fac'], 0.63, 0.66, smooth=True)
    col = mixc(nt, peel, bark, wood)
    li = vor3(nt, v, 160.0)
    lsel = mrange(nt, noise3(nt, v, 20.0, 2.0).outputs['Fac'], 0.6, 0.66)
    lich = _m(nt, 'MULTIPLY', mrange(nt, li.outputs['Distance'], 0.3, 0.15), lsel)
    col = mixc(nt, _m(nt, 'MULTIPLY', lich, 0.8), col, (0.34, 0.36, 0.28))
    rough = 0.85
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', spl.outputs['Fac'], 0.3), _m(nt, 'MULTIPLY', split, -0.6))
    h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', peel, -0.3))
    h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', lich, 0.2))
    finish(nt, bsdf, col, rough, h, 0.6, 0.0015)
    return m


def leather_material(name):
    """Flesh side of a scraped, drying hide: pale tan with darker patches, membrane remnants, scrape marks."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    big = noise3(nt, v, 8.0, 5.0)
    col = ramp(nt, big.outputs['Fac'], [(0.3, (0.24, 0.17, 0.1)), (0.55, (0.36, 0.27, 0.17)), (0.8, (0.45, 0.36, 0.24))])
    scr = noise3(nt, ocoords(nt, (8.0, 120.0, 8.0)), 1.0, 2.0)
    col = mixc(nt, 0.3, col, scr.outputs['Fac'], 'OVERLAY')
    mem = noise3(nt, v, 20.0, 4.0)
    mm = mrange(nt, mem.outputs['Fac'], 0.6, 0.68, smooth=True)
    col = mixc(nt, _m(nt, 'MULTIPLY', mm, 0.6), col, (0.55, 0.47, 0.32))
    rough = mrange(nt, mm, 0.0, 1.0, 0.75, 0.45)
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', scr.outputs['Fac'], 0.4), _m(nt, 'MULTIPLY', mm, 0.2))
    finish(nt, bsdf, col, rough, h, 0.4, 0.002)
    return m


# ================================================================= shapes

def flint_piece(rx, ry, thick, seed, leaf=False, bifacial=False, n_big=7, n_small=28, angles=80, rings=16):
    """Knapped flint as the lower envelope of flake-scar planes: every removal leaves a plane sloping down to
    the edge it was struck from, slightly dished (conchoidal); where two scars meet there is a crisp ridge and
    where the scars reach the other face there is a sharp edge. Small steep scars nibble the edge (retouch).
    Flat ventral face for a flake, mirrored scars for a bifacial point. Long axis y, leaf tip at +y."""
    rnd = random.Random(seed)

    def outline(phi):
        c, s_ = abs(math.cos(phi)), abs(math.sin(phi))
        n = (1.6 if math.sin(phi) > 0 else 2.3) if leaf else 2.0
        return (c ** n / rx ** n + s_ ** n / ry ** n) ** (-1.0 / n)

    def tangent(phi, scale_r):
        """Point on the outline and its outward normal; a scar plane meets the other face along the tangent."""
        u = Vector((math.cos(phi), math.sin(phi)))
        P = u * outline(phi) * scale_r
        n = (1.6 if math.sin(phi) > 0 else 2.3) if leaf else 2.0
        g = Vector((math.copysign(abs(P.x) ** (n - 1) / rx ** n, P.x), math.copysign(abs(P.y) ** (n - 1) / ry ** n, P.y)))
        d = g.normalized() if g.length > 1e-12 else u
        return P, d

    def scars(scale_r):
        out = []
        for i in range(n_big):
            phi = TAU * (i + rnd.uniform(-0.3, 0.3)) / n_big
            P, d = tangent(phi, scale_r)
            sl = rnd.uniform(0.28, 0.5)
            R = P.dot(d) * rnd.uniform(1.01, 1.08)
            out.append((d, sl, sl * R, P * 0.6, R * 0.45, thick * rnd.uniform(0.05, 0.12)))
        for i in range(n_small):
            phi = rnd.uniform(0, TAU)
            P, d = tangent(phi, scale_r)
            sl = rnd.uniform(0.8, 1.4)
            R = P.dot(d) * rnd.uniform(0.985, 1.01)
            out.append((d, sl, sl * R, P * 0.92, R * 0.1, thick * 0.03))
        return out

    top = scars(1.0)
    if not leaf:
        d = Vector((0.0, 1.0))                                  # striking platform: the butt is cut square
        top.append((d, 3.0, 3.0 * ry * 0.86, d * ry, 0.001, 0.0))
    bot = scars(1.08) if bifacial else None

    def env(sc, q, cap):
        z = cap
        for d, sl, h, c, r, dep in sc:
            v = h - sl * q.dot(d)
            dd = (q - c).length
            if dd < r:
                v -= dep * (1.0 - (dd / r) ** 2)
            z = min(z, v)
        return z

    ring_dirs = [Vector((math.cos(TAU * j / angles), math.sin(TAU * j / angles))) for j in range(angles)]
    rho = []
    for u in ring_dirs:
        lo, hi = 0.0, 2.0 * max(rx, ry)
        for _ in range(28):
            mid = (lo + hi) / 2
            if env(top, u * mid, thick) > 0:
                lo = mid
            else:
                hi = mid
        rho.append(lo)
    fs = [1.0 - (1.0 - k / rings) ** 1.4 for k in range(1, rings + 1)]
    bm = bmesh.new()
    edge = [bm.verts.new((u.x * r, u.y * r, 0.0)) for u, r in zip(ring_dirs, rho)]

    def surface(sign):
        c = bm.verts.new((0.0, 0.0, sign * zfun(sign, Vector((0.0, 0.0)), 0.0)))
        rings_v = []
        for f in fs[:-1]:
            rings_v.append([bm.verts.new((u.x * r * f, u.y * r * f, sign * zfun(sign, u * r * f, f)))
                            for u, r in zip(ring_dirs, rho)])
        rings_v.append(edge)
        for j in range(angles):
            k = (j + 1) % angles
            vs = (c, rings_v[0][j], rings_v[0][k])
            bm.faces.new(vs if sign > 0 else vs[::-1])
        for i in range(len(rings_v) - 1):
            for j in range(angles):
                k = (j + 1) % angles
                q = (rings_v[i][j], rings_v[i + 1][j], rings_v[i + 1][k], rings_v[i][k])
                bm.faces.new(q if sign > 0 else q[::-1])

    def zfun(sign, q, f):
        if sign > 0:
            return max(env(top, q, thick), 0.0)
        if bifacial:
            return max(min(env(top, q, thick) * 0.9, env(bot, q, thick)), 0.0)
        return thick * 0.07 * (1.0 - f * f)                   # ventral face: almost flat, a faint bulb

    surface(1.0)
    surface(-1.0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def cobble(size, seed, subdiv=5):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
    sx, sy, sz = size
    off = Vector((seed * 3.1, seed * 1.7, seed * 0.3))
    for vt in bm.verts:
        p = vt.co.copy()
        p += p.normalized() * (noise.noise(p * 1.3 + off) * 0.16 + noise.noise(p * 4.0 + off) * 0.03)
        p = Vector((p.x * sx, p.y * sy, p.z * sz))
        if p.z < -0.55 * sz:
            p.z = -0.55 * sz + (p.z + 0.55 * sz) * 0.3
        vt.co = p
    return bm


def meat_chunk(size, seed):
    """Irregular hunk of muscle: lumpy lobes, a flat underside, one knife-cut end showing the grain."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=5, radius=1.0)
    sx, sy, sz = size
    off = Vector((seed, seed * 2.0, 0.0))
    for vt in bm.verts:
        p = vt.co.copy()
        lump = noise.noise(p * 1.4 + off) * 0.28 + noise.noise(p * 3.2 + off) * 0.08 + noise.noise(p * 8.0 + off) * 0.015
        p = p * (1.0 + lump)
        p = Vector((p.x * sx, p.y * sy, p.z * sz))
        if p.z < -0.5 * sz:
            p.z = -0.5 * sz + (p.z + 0.5 * sz) * 0.2
        if p.x > 0.75 * sx:
            p.x = 0.75 * sx + (p.x - 0.75 * sx) * 0.3
        vt.co = p
    return bm


def pelt(seed, L=0.6, W=0.44, rings=12, seg=72, thick=0.022):
    """Pelt laid out flat: body with four leg flaps, neck and tail, folds and a deep fur pile that rolls
    down to a thin edge. Fur up (material 0), flesh side down (material 1). Head end at -y."""
    bm = bmesh.new()

    def radius(a):
        r = 1.0
        for c, wdt, amp in ((math.radians(50), 0.2, 0.34), (math.radians(130), 0.2, 0.36),
                            (math.radians(230), 0.2, 0.36), (math.radians(310), 0.2, 0.34),
                            (math.radians(270), 0.15, 0.3), (math.radians(90), 0.1, 0.35)):
            d = math.atan2(math.sin(a - c), math.cos(a - c))
            r += amp * math.exp(-(d / wdt) ** 2)
        e = Vector((math.cos(a) * 3.0, math.sin(a) * 3.0, seed))
        return r * (1.0 + 0.07 * noise.noise(e) + 0.03 * noise.noise(e * 4.0))

    def fold(x, y):
        return (noise.noise(Vector((x * 4.0, y * 4.0, seed))) * 0.03 + noise.noise(Vector((x * 11.0, y * 11.0, seed + 5))) * 0.006)

    top, bot = [], []
    for side, store in ((1, top), (-1, bot)):
        c = bm.verts.new((0.0, 0.0, fold(0, 0) + (thick if side > 0 else -0.002)))
        store.append([c])
        for k in range(1, rings + 1):
            f = k / rings
            ring = []
            for j in range(seg):
                a = TAU * j / seg
                r = radius(a) * f
                x, y = math.sin(a) * r * W / 2.6, -math.cos(a) * r * L / 2.6
                pile = thick * (1.0 - f ** 4) * (0.8 + 0.3 * noise.noise(Vector((x * 30.0, y * 30.0, seed + 9)))
                                                 + 0.2 * noise.noise(Vector((x * 70.0, y * 25.0, seed + 3))))
                ring.append(bm.verts.new((x, y, fold(x, y) + (max(pile, 0.003) if side > 0 else -0.002))))
            store.append(ring)
    for store, mat, flip in ((top, 0, False), (bot, 1, True)):
        c = store[0][0]
        for j in range(seg):
            k = (j + 1) % seg
            vs = (c, store[1][j], store[1][k]) if flip else (c, store[1][k], store[1][j])
            bm.faces.new(vs).material_index = mat
        for i in range(1, rings):
            for j in range(seg):
                k = (j + 1) % seg
                q = (store[i][j], store[i][k], store[i + 1][k], store[i + 1][j])
                f = bm.faces.new(q if flip else q[::-1])
                f.material_index = mat
    for j in range(seg):
        k = (j + 1) % seg
        f = bm.faces.new((top[-1][j], top[-1][k], bot[-1][k], bot[-1][j]))
        f.material_index = 0
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def _cap(bm, ring, centre, mat):
    """Close an open tube end with a fan around centre."""
    c = bm.verts.new(centre)
    ax = ring[0].co - centre
    ref = ax.normalized()
    nrm = (ring[1].co - centre).cross(ax).normalized() or Vector((0.0, 1.0, 0.0))
    side = nrm.cross(ref)
    ring = sorted(ring, key=lambda v: math.atan2((v.co - centre).dot(side), (v.co - centre).dot(ref)))
    for i in range(len(ring)):
        try:
            bm.faces.new((ring[i], ring[(i + 1) % len(ring)], c)).material_index = mat
        except ValueError:
            pass


def _bake_item(name, ob, size, max_smooth=0.3, ao_strength=0.5):
    smart_uv(ob, angle=55, margin=0.006)
    return bake_set(ob, None, name, size=size, ao=True, rough=True, ao_strength=ao_strength, max_smooth=max_smooth)


def _new(name, bm, mats, smooth_angle=None):
    _clear(name)
    ob = mesh_object(name, bm, collection("Items"))
    for m in mats:
        ob.data.materials.append(m)
    if smooth_angle is None:
        shade_smooth(ob)
    else:
        select_only(ob)
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(smooth_angle), keep_sharp_edges=False)
    return ob


def item_stick(seed=3):
    """A dry branch, gently crooked, a forked twig and two broken-off side stubs; its own baked bark."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 16
    pts = [Vector((math.sin(k / n * math.pi) * 0.022 + noise.noise(Vector((k * 0.35, seed, 0.0))) * 0.006,
                   0.45 - 0.9 * k / n, math.sin(k / n * 5.0) * 0.005)) for k in range(n + 1)]
    emit_log(bm, uvl, pts, [0.021 - 0.008 * k / n for k in range(n + 1)], 10, 0, rnd)
    for s_, ang, ln, r in ((0.32, 0.4, 0.13, 0.008), (0.62, 2.6, 0.03, 0.007), (0.15, 4.2, 0.022, 0.0075)):
        p, t = point_tangent(pts, s_)
        side = Vector((math.cos(ang), 0.0, math.sin(ang)))
        d = (t * 0.55 + side).normalized()
        k = 5 if ln > 0.05 else 2
        tw = [p - d * 0.006 + d * (ln * i / k) + Vector((0, 0, 1)) * (0.004 * math.sin(i)) for i in range(k + 1)]
        emit_log(bm, uvl, tw, [r * (1.0 - 0.5 * i / k) for i in range(k + 1)], 7, 0, rnd, caps=(False, True))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_Stick", bm, [stick_material("SRC_Stick")])
    _bake_item("Item_Stick", ob, 512, max_smooth=0.15)
    return ob


def item_stone(seed=6):
    hi = _new("SM_Item_Stone", cobble((0.05, 0.04, 0.03), seed), [cobble_material("SRC_Cobble")])
    decimate(hi, 0.36)
    _bake_item("Item_Stone", hi, 512, max_smooth=0.45)
    return hi


def item_sharp_stone(seed=9):
    """A big flint flake: flat ventral face, dorsal scars and ridges, razor edges, cortex left on the butt."""
    ob = _new("SM_Item_SharpStone", flint_piece(0.032, 0.05, 0.012, seed), [flint_material("SRC_Flint")], 25)
    _bake_item("Item_SharpStone", ob, 512, max_smooth=0.75)
    return ob


def item_wooden_spear(seed=4):
    """Tier 2: a straight sapling whittled to a long point with the sharp stone and hardened in the fire
    (scorched, darker tip). No stone on it - that is the tier-4 stone spear."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 18
    ys = [1.0 - 2.0 * k / n for k in range(n + 1)]
    pts = [Vector((math.sin(k * 0.5) * 0.004 + rnd.uniform(-0.0015, 0.0015), y, math.cos(k * 0.6) * 0.004)) for k, y in enumerate(ys)]
    def r(k):
        base = (0.0165 - 0.0025 * k / n) * (1.0 + 0.05 * noise.noise(Vector((k * 0.9, seed, 1.0))))
        t = max(0.0, (k - (n - 4)) / 4.0)                      # last 4 rings: the whittled point
        return max(0.0012, base * (1.0 - t ** 0.8))
    emit_tube(bm, uvl, pts, lambda k, a: r(k) * (1.0 + (0.08 if k > n - 4 else 0.025) * math.sin(a * 5.0 + k)), 12, 0)
    vs = list(bm.verts)
    _cap(bm, vs[:12], Vector((pts[0].x, 1.006, pts[0].z)), 0)
    _cap(bm, vs[-12:], pts[-1] + Vector((0.0, -0.012, 0.0)), 0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_Spear", bm, [shaft_material("SRC_Shaft")], 35)
    _bake_item("Item_Spear", ob, 2048, max_smooth=0.6)
    return ob


def item_spear(seed=4, name="SM_Item_Spear", head_size=(0.02, 0.058, 0.0075), lash_mat=None):
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    ys = [1.0 - 1.885 * k / 12 for k in range(13)]                        # butt at +y, binding ends at -0.885
    pts = [Vector((math.sin(k * 0.7) * 0.004 + rnd.uniform(-0.002, 0.002), y, math.cos(k * 0.9) * 0.004)) for k, y in enumerate(ys)]
    radii = [(0.0165 - 0.0025 * k / 12) * (1.0 + 0.05 * noise.noise(Vector((k * 0.9, seed, 1.0)))) for k in range(13)]
    radii[-1] = 0.0141
    emit_tube(bm, uvl, pts, lambda k, a: radii[k] * (1.0 + 0.025 * math.sin(a * 3.0 + k)), 12, 0)
    _cap(bm, [v for v in bm.verts if v.co.y > 0.999], Vector((pts[0].x, 1.006, pts[0].z)), 0)
    _cap(bm, [v for v in bm.verts if v.co.y < -0.884], Vector((pts[-1].x, -0.887, pts[-1].z)), 0)
    # sinew lashing: starts flush with the shaft, swells with each wrap, closes in onto the stone point
    def lash(k, a):
        r = 0.0141 + 0.0018 * min(k / 3.0, 1.0) + 0.0015 * abs(math.sin(k * math.pi / 2.0))
        return r * (1.0 - 0.42 * max(0.0, (k - 17) / 7.0) ** 1.5)
    n0 = len(bm.verts)
    lp = [Vector((pts[-1].x, -0.795 - 0.1 * k / 24, pts[-1].z)) for k in range(25)]
    emit_tube(bm, uvl, lp, lash, 12, 1)
    bm.verts.ensure_lookup_table()
    _cap(bm, list(bm.verts)[n0 + 24 * 12:], Vector((pts[-1].x, -0.898, pts[-1].z)), 1)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # flint point, tip at -y
    head = flint_piece(*head_size, seed + 10, leaf=True, bifacial=True, n_big=9, n_small=34, angles=64, rings=10)
    bmesh.ops.rotate(head, verts=head.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi, 3, 'Z'))
    bmesh.ops.translate(head, verts=head.verts, vec=(pts[-1].x, -0.94 - (head_size[1] - 0.058), pts[-1].z))
    hm = bpy.data.meshes.new("tmp_head")
    head.to_mesh(hm)
    head.free()
    hob = link(bpy.data.objects.new("tmp_head", hm), collection("Items"))
    for p in hob.data.polygons:
        p.material_index = 2
    _clear(name)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = link(bpy.data.objects.new(me.name, me), collection("Items"))
    for m in (shaft_material("SRC_Shaft"), lash_mat or sinew_material("SRC_Sinew"), flint_material("SRC_Flint_Head", cortex_y=10.0)):
        ob.data.materials.append(m)
        hob.data.materials.append(m)
    select_only(ob, hob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.join()
    ob.data.polygons.foreach_set("use_smooth", [True] * len(ob.data.polygons))
    select_only(ob)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(30), keep_sharp_edges=False)
    _bake_item(name[3:], ob, 2048, max_smooth=0.6)
    return ob


def item_berries(seed=2):
    """A handful of bilberries: one layer packed without overlap, a few resting on top in the gaps."""
    rnd = random.Random(seed)
    placed = []
    tries = 0
    while len(placed) < 22 and tries < 4000:
        tries += 1
        r = rnd.uniform(0.0055, 0.0068)
        layer = 0 if len(placed) < 15 else 1
        rad = 0.03 if layer == 0 else 0.016
        a, d = rnd.uniform(0, TAU), rad * math.sqrt(rnd.random())
        c = Vector((math.cos(a) * d, math.sin(a) * d, r if layer == 0 else r + 0.0085))
        if all((c - q).length > (r + rq) * 0.97 for q, rq in placed):
            placed.append((c, r))
    berries = []
    for c, r in placed:
        dvec = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(0.3, 1.0))).normalized()
        q = UP.rotation_difference(dvec)
        berries.append((c, r, q, c + dvec * (r + 0.004)))
    _clear("SM_Item_Berries")
    me = berry_mesh("SM_Item_Berries", berries)
    me.materials.append(bpy.data.materials["M_Berries_Bilberry"])
    for v in me.vertices:
        v.co.z -= 0.008
    return link(bpy.data.objects.new(me.name, me), collection("Items"))


def item_meat(seed=7):
    ob = _new("SM_Item_Meat", meat_chunk((0.075, 0.055, 0.03), seed), [meat_material("SRC_Meat_Raw")])
    decimate(ob, 0.4)
    smart_uv(ob, angle=55, margin=0.006)
    bake_set(ob, None, "Meat_Raw", size=512, ao=True, rough=True, ao_strength=0.5, max_smooth=0.55)
    ob.data.materials.clear()
    ob.data.materials.append(meat_material("SRC_Meat_Cooked", True))
    bake_set(ob, None, "Meat_Cooked", size=512, ao=True, rough=True, ao_strength=0.5, max_smooth=0.35)
    return ob


def _smooth_noise(rng, h, w, sigma):
    f = np.fft.fft2(rng.standard_normal((h, w)))
    ky = np.fft.fftfreq(h)[:, None]
    kx = np.fft.fftfreq(w)[None, :]
    f *= np.exp(-(kx ** 2 + ky ** 2) * (sigma ** 2) * 20.0)
    n = np.real(np.fft.ifft2(f))
    return (n - n.min()) / (n.max() - n.min())


def _sstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


FUR_SPLIT = 0.8      # fur in v 0..0.8, leather (flesh side) in v 0.8..1


def paint_pelt(R, size=1024, seed=5, n_locks=9000):
    """Wolf pelt texture painted hair by hair: woolly underfur, then guard hairs laid along a flow field
    (towards the tail and down the flanks), each with a dark root, a pale band and a dark tip (agouti).
    Saddle dark, flanks buff, edges cream. Height grows along each hair and with paint order, giving the
    normal map and a little occlusion. Leather strip below. Returns (colour RGBA with smoothness in A,
    normal RGBA) as float arrays [row, col, 4], row 0 = bottom (Blender pixel order)."""
    rng = np.random.default_rng(seed)
    S = size
    fr = int(S * FUR_SPLIT)
    rows, cols = np.mgrid[0:S, 0:S].astype(np.float32)
    X = (cols + 0.5) / S * 2 * R - R
    Y = (rows + 0.5) / fr * 2 * R - R

    def region(x, y, nz):
        ax = np.abs(x) + (nz - 0.5) * 0.04
        saddle = _sstep(0.06, 0.015, ax)
        flank = _sstep(0.07, 0.15, ax)
        r = np.sqrt((x / 0.21) ** 2 + (y / 0.23) ** 2)
        edge = _sstep(0.7, 1.0, r)
        head = _sstep(-0.12, -0.2, y)
        c = np.empty(x.shape + (3,), np.float32)
        mid, dark, buff, cream, tawny = (np.array(v, np.float32) for v in
            ((0.16, 0.135, 0.105), (0.05, 0.043, 0.036), (0.3, 0.25, 0.18), (0.46, 0.41, 0.33), (0.28, 0.2, 0.12)))
        c[:] = mid
        c = c + (dark - c) * saddle[..., None]
        c = c + (buff - c) * flank[..., None]
        c = c + (tawny - c) * (head * 0.5)[..., None]
        c = c + (cream - c) * (edge * 0.75)[..., None]
        return c, saddle, flank

    big = _smooth_noise(rng, S, S, 40.0)
    flow = _smooth_noise(rng, S, S, 25.0)
    wool = _smooth_noise(rng, S, S, 1.5)
    base_c, _, _ = region(X, Y, big)
    col = base_c * (0.45 + 0.25 * wool)[..., None] * (0.85 + 0.3 * big)[..., None]
    hgt = 0.15 * wool

    # guard hairs, laid in locks: bundles of strands sharing a root area and direction, tapering to a tip
    N = n_locks
    M = 22
    r0 = rng.uniform(0, fr, N).astype(np.float32)
    c0 = rng.uniform(0, S, N).astype(np.float32)
    ri, ci = np.clip(r0.astype(int), 0, S - 1), np.clip(c0.astype(int), 0, S - 1)
    x0, y0 = X[ri, ci], Y[ri, ci]
    sc, sad, fl = region(x0, y0, big[ri, ci])
    dx = np.sign(x0) * 0.75 * np.clip(np.abs(x0) / 0.08, 0.0, 1.0)
    dy = np.ones_like(x0)
    ang = np.arctan2(dy, dx) + (flow[ri, ci] - 0.5) * 1.2 + rng.normal(0, 0.1, N)
    pdx, pdy = np.cos(ang) * S / (2 * R), np.sin(ang) * fr / (2 * R)
    ln = np.hypot(pdx, pdy)
    pdx, pdy = pdx / ln, pdy / ln
    L = rng.uniform(34, 70, N).astype(np.float32)
    W = rng.uniform(5, 11, N).astype(np.float32)
    curv = rng.normal(0, 4.0, N).astype(np.float32)
    var = rng.uniform(0.75, 1.25, N).astype(np.float32)[:, None] * rng.uniform(0.94, 1.06, (N, 3)).astype(np.float32)
    darktip = 1.0 - fl
    # strands: (lock, strand) flattened
    li = np.repeat(np.arange(N), M)
    so = rng.uniform(-0.5, 0.5, N * M).astype(np.float32) * W[li]
    sl = rng.uniform(0.75, 1.0, N * M).astype(np.float32) * L[li]
    sv = rng.uniform(0.85, 1.15, N * M).astype(np.float32)
    order = (np.arange(N, dtype=np.float32) / N)[li]
    K = 30
    flat_c = col.reshape(-1, 3)
    flat_h = hgt.reshape(-1)
    for k in range(K):
        t = k / (K - 1)
        g = 0.45 + 0.4 * t + 0.6 * np.exp(-((t - 0.68) / 0.11) ** 2) - 0.55 * max(0.0, (t - 0.85) / 0.15) * darktip[li]
        off = so * (1.0 - 0.6 * t)
        bend = curv[li] * math.sin(math.pi * t) + off
        rr = r0[li] + pdy[li] * sl * t + pdx[li] * bend
        cc = c0[li] + pdx[li] * sl * t - pdy[li] * bend
        hv = 0.3 + 0.4 * order + 0.3 * t
        cv = sc[li] * var[li] * (g * sv)[:, None]
        r_ = np.clip(rr.astype(int), 0, fr - 1)
        c_ = np.clip(cc.astype(int), 0, S - 1)
        idx = r_ * S + c_
        flat_c[idx] = cv
        flat_h[idx] = hv
    col = flat_c.reshape(S, S, 3)
    hgt = flat_h.reshape(S, S)

    # flesh side
    lz = slice(fr, S)
    ln_ = _smooth_noise(rng, S, S, 12.0)[lz]
    scrape = _smooth_noise(rng, S, S, 1.0)[lz]
    leather = np.array((0.24, 0.17, 0.1), np.float32) + (np.array((0.42, 0.33, 0.22), np.float32) - (0.24, 0.17, 0.1)) * ln_[..., None]
    leather *= (0.9 + 0.2 * scrape)[..., None]
    col[lz] = leather
    hgt[lz] = 0.3 * scrape + 0.2 * ln_

    hb = (hgt + np.roll(hgt, 1, 0) + np.roll(hgt, -1, 0) + np.roll(hgt, 1, 1) + np.roll(hgt, -1, 1)) / 5.0
    hb2 = hb.copy()
    for _ in range(3):
        hb2 = (hb2 + np.roll(hb2, 2, 0) + np.roll(hb2, -2, 0) + np.roll(hb2, 2, 1) + np.roll(hb2, -2, 1)) / 5.0
    col[:fr] *= (0.45 + 0.55 * np.clip(hb[:fr] * 0.6 + hb2[:fr] * 0.6, 0.0, 1.0))[..., None]
    gy, gx = np.gradient(hb)
    k = np.where(rows < fr, 5.0, 1.5)
    nx, ny, nz = -gx * k, -gy * k, np.ones_like(hb)
    nl = np.sqrt(nx * nx + ny * ny + nz * nz)
    nor = np.stack([nx / nl * 0.5 + 0.5, ny / nl * 0.5 + 0.5, nz / nl * 0.5 + 0.5, np.ones_like(hb)], -1)
    srgb = np.clip(col, 0.0, 1.0) ** (1.0 / 2.2)
    smooth = np.where(rows < fr, 0.22, 0.4)
    out = np.concatenate([srgb, smooth[..., None]], -1)
    return out.astype(np.float32), nor.astype(np.float32)


def _image_from(name, arr, non_color=False):
    h, w = arr.shape[:2]
    img = new_image(name, (w, h), alpha=True, non_color=non_color)
    img.pixels.foreach_set(arr.reshape(-1))
    img.update()
    return img


def item_hide(seed=5):
    """Wolf pelt: mesh from pelt(), planar UVs (fur on top, flesh side in its own strip), painted textures."""
    ob = _new("SM_Item_Hide", pelt(seed), [])
    me = ob.data
    R = max(max(abs(v.co.x), abs(v.co.y)) for v in me.vertices) * 1.02
    uvl = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        leather = poly.material_index == 1
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            u = (co.x + R) / (2 * R)
            v = (co.y + R) / (2 * R)
            uvl.data[li].uv = (u, FUR_SPLIT + (1 - FUR_SPLIT) * v) if leather else (u, FUR_SPLIT * v)
        poly.material_index = 0
    col, nor = paint_pelt(R, 1024, seed)
    ci = _image_from("T_Item_Hide_BaseColor", col)
    ni = _image_from("T_Item_Hide_Normal", nor, non_color=True)
    save_png(ci, ci.name)
    save_png(ni, ni.name)
    me.materials.clear()
    me.materials.append(baked_material("M_Item_Hide", ci, ni))
    return ob


def item_sheet(shots, out, cols=3, cell=(640, 480), samples=32):
    """Render each (object name, target offset from its centre or None, distance factor, azimuth) on the
    stage and tile the renders into one review image."""
    tmp = os.path.join(BLEND_DIR, "renders")
    os.makedirs(tmp, exist_ok=True)
    tiles = []
    for i, (name, off, fac, az) in enumerate(shots):
        o = bpy.data.objects[name]
        pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
        ctr = sum(pts, Vector()) / 8
        size = max((max(q[j] for q in pts) - min(q[j] for q in pts)) for j in range(3))
        if off is not None:
            ctr = o.matrix_world @ Vector(off)
            size = 0.12
        d = size * fac + 0.05
        path = os.path.join(tmp, "sheet_%d.png" % i)
        beauty_shot([o], path, cam_dist=d, cam_h=ctr.z + d * 0.75, target=ctr, lens=50, res=cell, samples=samples, az=az)
        im = bpy.data.images.load(path, check_existing=False)
        a = np.empty(cell[0] * cell[1] * 4, np.float32)
        im.pixels.foreach_get(a)
        tiles.append(a.reshape(cell[1], cell[0], 4))
        bpy.data.images.remove(im)
    rows_n = (len(tiles) + cols - 1) // cols
    W, H = cell[0] * cols, cell[1] * rows_n
    sheet = np.ones((H, W, 4), np.float32)
    for i, t in enumerate(tiles):
        r, c = divmod(i, cols)
        y0 = H - (r + 1) * cell[1]
        sheet[y0:y0 + cell[1], c * cell[0]:(c + 1) * cell[0]] = t
    img = bpy.data.images.new("tmp_sheet", W, H, alpha=False)
    img.pixels.foreach_set(sheet.reshape(-1))
    img.filepath_raw = out
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)
    return out


def pyrite_material(name):
    """Brassy pyrite crystal faces: pale gold, fine growth lines, a dull brown tarnish in places."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    big = noise3(nt, v, 40.0, 4.0)
    col = ramp(nt, big.outputs['Fac'], [(0.3, (0.3, 0.22, 0.07)), (0.55, (0.55, 0.43, 0.15)), (0.8, (0.72, 0.62, 0.28))])
    ta = noise3(nt, v, 60.0, 5.0, 0.6)
    tarn = mrange(nt, ta.outputs['Fac'], 0.56, 0.68, smooth=True)
    col = mixc(nt, _m(nt, 'MULTIPLY', tarn, 0.75), col, (0.12, 0.075, 0.035))
    li = noise3(nt, ocoords(nt, (60.0, 900.0, 200.0)), 1.0, 2.0)
    rough = mrange(nt, tarn, 0.0, 1.0, 0.25, 0.6)
    h = _m(nt, 'MULTIPLY', li.outputs['Fac'], 0.4)
    finish(nt, bsdf, col, rough, h, 0.3, 0.0004)
    return m


def item_pyrite(seed=15):
    """A fist-sized lump of dark rock crowded with brassy cube crystals (the stone that gives sparks)."""
    rnd = random.Random(seed)
    bm = cobble((0.038, 0.032, 0.024), seed, subdiv=4)
    for f in bm.faces:
        f.material_index = 0
    for i in range(16):
        # crystals sit on the upper half, half sunk in the matrix
        d = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.15, 1))).normalized()
        p = Vector((d.x * 0.036, d.y * 0.03, d.z * 0.022))
        a = rnd.uniform(0.007, 0.017)
        rot = Matrix.Rotation(rnd.uniform(0, TAU), 4, Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), 1.0)).normalized())
        made = bmesh.ops.create_cube(bm, size=a, matrix=Matrix.Translation(p) @ rot)
        for vt in made['verts']:
            for f in vt.link_faces:
                f.material_index = 1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_Pyrite", bm, [cobble_material("SRC_PyriteRock"), pyrite_material("SRC_Pyrite")], 25)
    _bake_item("Item_Pyrite", ob, 512, max_smooth=0.75)
    return ob


ITEMS = {"stick": item_stick, "stone": item_stone, "sharp_stone": item_sharp_stone, "spear": item_wooden_spear,
         "pyrite": item_pyrite,
         "berries": item_berries, "meat": item_meat, "hide": item_hide}


def build_items(keys=None):
    out = {}
    for k in (keys or ITEMS):
        ob = ITEMS[k]()
        export_fbx([ob], "Items/%s.fbx" % ob.name)
        out[k] = (tris(ob), tuple(round(d, 3) for d in ob.dimensions))
    return out


print("le_items loaded")


def item_stone_knife(seed=53):
    """Knapped flint blade, short wooden handle and fibre binding."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new('UVMap')
    pts = [Vector((0.002 * math.sin(i * 0.3), 0.065 - i * 0.13 / 12, 0)) for i in range(13)]
    emit_log(bm, uv, pts, [0.013 + 0.002 * math.sin(math.pi*i/12) for i in range(13)], 16, 0, random.Random(seed))
    path = [Vector((0.014 * math.cos(i*TAU/12), -0.035-i*0.035/96, 0.014*math.sin(i*TAU/12))) for i in range(97)]
    emit_tube(bm, uv, path, lambda k,a: 0.0018, 6, 1)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    blade = flint_piece(0.025, 0.065, 0.008, seed, leaf=True, bifacial=True, angles=64, rings=10)
    bmesh.ops.rotate(blade, verts=blade.verts, cent=(0,0,0), matrix=Matrix.Rotation(math.pi,3,'Z'))
    bmesh.ops.translate(blade, verts=blade.verts, vec=(0,-0.105,0))
    mats = [shaft_material('SRC_KnifeWood'), sinew_material('SRC_KnifeBinding'), flint_material('SRC_KnifeFlint', cortex_y=10)]
    ob = _new('SM_Item_StoneKnife', bm, mats)
    head = mesh_object('KnifeBlade', blade, collection('Items'))
    for mat in mats:
        head.data.materials.append(mat)
    for face in head.data.polygons:
        face.material_index = 2
    select_only(ob, head)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.join()
    _bake_item('Item_StoneKnife', ob, 2048, max_smooth=0.65)
    return ob
ITEMS["stone_knife"] = item_stone_knife


def item_flint(seed=104):
    """A dark flint nodule ~11 x 8 x 6 cm, a bit larger than a river stone, chalky rind at one end."""
    hi = _new("SM_Item_Flint", cobble((0.055, 0.04, 0.03), seed), [flint_material("SRC_FlintNodule", cortex_y=0.012)])
    decimate(hi, 0.36)
    _bake_item("Item_Flint", hi, 512, max_smooth=0.7)
    return hi


def item_flint_blade(seed=105):
    """A long knapped flint blade ~12 x 4 cm: longer and thinner than the sharp stone."""
    ob = _new("SM_Item_FlintBlade", flint_piece(0.022, 0.062, 0.009, seed, leaf=True), [flint_material("SRC_FlintBladeStone", cortex_y=0.05)], 25)
    _bake_item("Item_FlintBlade", ob, 512, max_smooth=0.75)
    return ob
ITEMS["flint"] = item_flint
ITEMS["flint_blade"] = item_flint_blade
