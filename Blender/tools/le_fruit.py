"""Wild fruit plants of the late Ice Age (wild ancestors of fruit people know today).

Trees : wild apple (Malus sylvestris), wild pear (Pyrus pyraster), wild cherry (Prunus avium), rowan (Sorbus aucuparia).
Shrubs: sloe (Prunus spinosa), raspberry (Rubus idaeus), blackberry (Rubus fruticosus).
Ground: wild strawberry (Fragaria vesca).

Per plant -> Plants/Fruit/SM_<Kind>_<Name>.fbx with _LOD0.._LODn (trees: LOD3 billboard) and _Fruit
(the fruit is its own mesh so the game can hide it once picked or out of season).
Per fruit -> Items/SM_Item_<Name>.fbx (held / dropped item).
Needs le_all.py loaded first (le_blend, le_plants, le_props helpers).
"""
import bpy, bmesh, math, os, random
import numpy as np
from mathutils import Vector, Quaternion

FRUIT_DIR = "Plants/Fruit"
# fruit on plants is drawn larger than life (held items stay true size): at true size it vanishes in the crown in game
FRUIT_VIS = 1.6
UP = Vector((0.0, 0.0, 1.0))      # le_arms.py (loaded later by le_all) redefines UP as Y-up; the plant helpers need Z-up


# ================================================================= bark (seamless tiles)

def _bark_scaly(name, stops, crack_col, scale, stretch, fresh_col, fresh=0.85):
    """Old fruit-tree bark: small flaking plates (apple, pear, sloe), darker cracks, a few fresh-coloured flakes."""
    m, nt, bsdf = node_mat(name)
    v, w = torus(nt, stretch=stretch)
    vw, ww = warp4(nt, v, w, 6.0, 0.09)
    vw, ww = warp4(nt, vw, ww, 25.0, 0.02)
    cell = vor4(nt, vw, ww, scale)
    edge = vor4(nt, vw, ww, scale, 'DISTANCE_TO_EDGE')
    crack = mrange(nt, edge.outputs['Distance'], 0.0, 0.035, 1.0, 0.0, smooth=True)
    big = noise4(nt, v, w, 2.4, 5.0)
    col = ramp(nt, big.outputs['Fac'], stops)
    tone = bw(nt, cell.outputs['Color'])
    col = mixc(nt, 0.35, col, tone, 'OVERLAY')
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, tone, fresh, fresh + 0.05), 0.8), col, fresh_col)
    grain = noise4(nt, v, w, 80.0, 2.0)
    col = mixc(nt, 0.15, col, grain.outputs['Fac'], 'OVERLAY')
    col = mixc(nt, crack, col, crack_col)
    col, lich = _lichen(nt, v, w, col, 0.63)
    rough = mrange(nt, crack, 0.0, 1.0, 0.78, 0.95)
    dome = mrange(nt, cell.outputs['Distance'], 0.0, 0.7, 1.0, 0.3)
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', dome, 0.45), _m(nt, 'MULTIPLY', crack, -0.7))
    h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', lich, 0.12))
    finish(nt, bsdf, col, rough, h, 0.8, 0.012)
    return m


def _bark_smooth(name, stops, lent_col, lent_scale=24.0, rough=0.45, prickles=None):
    """Smooth bark with horizontal lenticels (cherry, rowan) or a smooth cane (raspberry, blackberry);
    prickles = (colour, density) adds small hooked thorn bases."""
    m, nt, bsdf = node_mat(name)
    v, w = torus(nt)
    big = noise4(nt, v, w, 3.0, 5.0)
    col = ramp(nt, big.outputs['Fac'], stops)
    grime = noise4(nt, v, w, 9.0, 6.0, 0.6)
    col = mixc(nt, 0.15, col, grime.outputs['Fac'], 'OVERLAY')
    vl, wl = torus(nt, stretch=(1.0, 0.22))
    lc = vor4(nt, vl, wl, lent_scale)
    lent = _m(nt, 'MULTIPLY', mrange(nt, lc.outputs['Distance'], 0.3, 0.2), mrange(nt, bw(nt, lc.outputs['Color']), 0.3, 0.36))
    col = mixc(nt, lent, col, lent_col)
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', lent, 0.25), _m(nt, 'MULTIPLY', grime.outputs['Fac'], 0.08))
    if prickles:
        pc = vor4(nt, v, w, prickles[1])
        dot = mrange(nt, pc.outputs['Distance'], 0.09, 0.04, smooth=True)
        col = mixc(nt, dot, col, prickles[0])
        h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', dot, 0.6))
    finish(nt, bsdf, col, rough, h, 0.5, 0.006)
    return m


BARKS["Apple"] = lambda n: _bark_scaly(n, [(0.3, (0.06, 0.05, 0.042)), (0.55, (0.11, 0.095, 0.08)), (0.8, (0.16, 0.14, 0.12))],
                                       (0.03, 0.022, 0.018), 22.0, (1.0, 2.2), (0.3, 0.16, 0.08))
BARKS["Pear"] = lambda n: _bark_scaly(n, [(0.3, (0.05, 0.045, 0.04)), (0.55, (0.1, 0.09, 0.08)), (0.8, (0.15, 0.135, 0.12))],
                                      (0.015, 0.012, 0.01), 18.0, (1.0, 1.5), (0.2, 0.12, 0.07), 0.9)
BARKS["Cherry"] = lambda n: _bark_smooth(n, [(0.3, (0.07, 0.035, 0.03)), (0.6, (0.12, 0.06, 0.05)), (0.85, (0.17, 0.1, 0.085))],
                                         (0.42, 0.3, 0.22), 18.0, 0.35)
BARKS["Rowan"] = lambda n: _bark_smooth(n, [(0.3, (0.08, 0.075, 0.065)), (0.6, (0.12, 0.11, 0.095)), (0.85, (0.17, 0.155, 0.13))],
                                        (0.12, 0.1, 0.09), 30.0, 0.5)
BARKS["Juniper"] = lambda n: _bark_scaly(n, [(0.3, (0.07, 0.04, 0.028)), (0.6, (0.13, 0.08, 0.055)), (0.85, (0.2, 0.15, 0.115))],
                                        (0.03, 0.018, 0.012), 9.0, (3.0, 0.35), (0.22, 0.1, 0.055), 0.8)
BARKS["Sloe"] = lambda n: _bark_scaly(n, [(0.3, (0.035, 0.032, 0.03)), (0.6, (0.07, 0.065, 0.06)), (0.85, (0.11, 0.1, 0.095))],
                                      (0.01, 0.009, 0.008), 26.0, (1.0, 1.3), (0.15, 0.09, 0.07), 0.92)
BARKS["Raspberry"] = lambda n: _bark_smooth(n, [(0.3, (0.2, 0.17, 0.11)), (0.6, (0.28, 0.24, 0.15)), (0.85, (0.34, 0.3, 0.2))],
                                            (0.18, 0.12, 0.08), 40.0, 0.55, ((0.25, 0.13, 0.1), 55.0))
BARKS["Blackberry"] = lambda n: _bark_smooth(n, [(0.3, (0.16, 0.05, 0.06)), (0.6, (0.12, 0.16, 0.05)), (0.85, (0.22, 0.08, 0.08))],
                                             (0.1, 0.05, 0.05), 40.0, 0.45, ((0.5, 0.3, 0.2), 28.0))
BARKS["Strawberry"] = lambda n: _bark_smooth(n, [(0.3, (0.12, 0.2, 0.05)), (0.6, (0.17, 0.26, 0.07)), (0.85, (0.24, 0.2, 0.08))],
                                             (0.25, 0.1, 0.06), 40.0, 0.6)


# ================================================================= leaves (high-poly twigs baked onto cards)

def _leaf_at(g, rnd, p, t, sd, greens, size, ratio, teeth, petiole, extra=0.0, spread=0.45):
    side = t.cross(UP).normalized()
    pd = (t * spread + side * sd).normalized()
    pet = p + pd * petiole
    if petiole > 0.004:
        g_tube(g, [p, p.lerp(pet, 0.5), pet], [0.0008, 0.0007, 0.0005], 3, (0.08, 0.1, 0.03, 1.0))
    ld = (pd + Vector((rnd.uniform(-0.2, 0.2), rnd.uniform(-0.1, 0.2) + extra, 0))).normalized()
    upv = (UP + Vector((rnd.uniform(-0.45, 0.45), rnd.uniform(-0.45, 0.45), 0))).normalized()
    c = rnd.choice(greens)
    if rnd.random() < 0.05:
        c = (0.24, 0.2, 0.05)
    g_leaf(g, pet, ld, upv, size, size * ratio, _vary(c, rnd, 0.12), rnd, teeth=teeth)


def simple_twig(g, rnd, stem_c, greens, leaf=(0.06, 0.085), ratio=0.6, teeth=12, spacing=(0.022, 0.032),
                petiole=0.012, L=0.56, spurs=0.5, spines=False, cluster=False):
    """Woody shoot with alternate simple leaves (apple, pear, cherry, sloe). cluster: leaves bunched at spurs."""
    nodes = 9
    stem = [Vector(((0.009 if i % 2 else -0.009) * (i > 0), L * i / nodes, 0.0)) for i in range(nodes + 1)]
    g_tube(g, stem, [0.0028 * (1 - 0.6 * i / nodes) for i in range(nodes + 1)], 4, stem_c)
    shoots = [stem]
    for k in (1, 2, 3, 4, 5, 6, 7):
        p, t = point_tangent(stem, L * k / nodes)
        sd = 1 if k % 2 else -1
        d = (Quaternion(UP, sd * math.radians(rnd.uniform(30, 50))) @ t).normalized()
        ln = L * rnd.uniform(0.2, 0.34) * (1.0 - 0.06 * k)
        sh = [p + d * ln * i / 3 for i in range(4)]
        g_tube(g, sh, [0.0016, 0.0013, 0.001, 0.0007], 3, stem_c)
        shoots.append(sh)
        if spines and rnd.random() < 0.7:                 # sloe: side shoots end in a sharp thorn
            g_needle(g, sh[-1], d, 0.02, 0.0012, stem_c)
    for sh in shoots:
        total = polylen(sh)
        s, sd = 0.02, 1
        while s < total:
            p, t = point_tangent(sh, s)
            n = rnd.randint(3, 6) if cluster and rnd.random() < spurs else (2 if rnd.random() < spurs * 0.6 else 1)
            for j in range(n):                            # a spur: a rosette of leaves fanning out every way
                tt = (Quaternion(UP, (j - (n - 1) / 2) * (1.1 if cluster else 0.5) + rnd.uniform(-0.3, 0.3)) @ t).normalized()
                size = rnd.uniform(*leaf) * (0.75 if s > total * 0.8 else 1.0)
                _leaf_at(g, rnd, p, tt, sd if j % 2 == 0 else -sd, greens, size, ratio, teeth, petiole,
                         spread=rnd.uniform(0.6, 2.0) if cluster else 0.45)
            sd = -sd
            s += rnd.uniform(*spacing) * (1.4 if cluster else 1.0)


def compound_leaf(g, rnd, base, d, greens, rachis, leaflets, size, ratio, teeth, palmate, stem_c, pair_angle=70):
    """Pinnate (rowan: pairs along a rachis + one at the tip) or palmate (bramble, strawberry: leaflets from one point)."""
    tip = base + d * rachis
    g_tube(g, [base, base.lerp(tip, 0.5), tip], [0.0012, 0.001, 0.0007], 3, stem_c)
    c = rnd.choice(greens)
    if palmate:
        n = leaflets
        for j in range(n):
            a = (j - (n - 1) / 2) * math.radians(150 / max(n - 1, 1))
            ld = (Quaternion(UP, a) @ d).normalized()
            sz = size * (1.0 if j == n // 2 else 0.85)
            g_leaf(g, tip, ld, UP, sz, sz * ratio, _vary(c, rnd, 0.08), rnd, teeth=teeth)
        return
    pairs = leaflets // 2
    for k in range(pairs):
        p = base + d * rachis * (0.25 + 0.75 * k / max(pairs, 1))
        for sd in (-1, 1):
            ld = (Quaternion(UP, sd * math.radians(pair_angle + rnd.uniform(-8, 8))) @ d).normalized()
            g_leaf(g, p, ld, UP, size, size * ratio, _vary(c, rnd, 0.08), rnd, teeth=teeth)
    g_leaf(g, tip, d, UP, size * 0.95, size * ratio, _vary(c, rnd, 0.08), rnd, teeth=teeth)


def compound_twig(g, rnd, stem_c, greens, rachis, leaflets, size, ratio, teeth, palmate, n_leaves, L=0.56, stem_r=0.0028):
    nodes = 8
    stem = [Vector(((0.01 if i % 2 else -0.01) * (i > 0), L * i / nodes, 0.0)) for i in range(nodes + 1)]
    g_tube(g, stem, [stem_r * (1 - 0.5 * i / nodes) for i in range(nodes + 1)], 4, stem_c)
    for k in range(n_leaves):
        s = L * (0.08 + 0.9 * k / max(n_leaves - 1, 1))
        p, t = point_tangent(stem, min(s, L * 0.98))
        sd = 1 if k % 2 else -1
        d = (Quaternion(UP, sd * math.radians(rnd.uniform(35, 60) if k < n_leaves - 1 else 0)) @ t).normalized()
        compound_leaf(g, rnd, p, d, greens, rachis * rnd.uniform(0.85, 1.1), leaflets, size * rnd.uniform(0.9, 1.1),
                      ratio, teeth, palmate, stem_c)


_BROWN = (0.09, 0.06, 0.04, 1.0)
_GREENS_DARK = ((0.05, 0.11, 0.025), (0.06, 0.13, 0.03), (0.07, 0.15, 0.035))
_GREENS_MID = ((0.07, 0.15, 0.03), (0.09, 0.18, 0.035), (0.1, 0.2, 0.045))
_GREENS_APPLE = ((0.09, 0.19, 0.04), (0.11, 0.22, 0.045), (0.13, 0.25, 0.055))
_GREENS_LIGHT = ((0.1, 0.2, 0.04), (0.12, 0.23, 0.05), (0.13, 0.25, 0.06))

FOLIAGE["Apple"] = (lambda g, r: simple_twig(g, r, _BROWN, _GREENS_APPLE, (0.07, 0.095), 0.62, 14, cluster=True, L=0.36),
                    lambda g, r: simple_twig(g, r, _BROWN, _GREENS_APPLE, (0.065, 0.09), 0.6, 14, spurs=0.8, cluster=True, L=0.36))
FOLIAGE["Pear"] = (lambda g, r: simple_twig(g, r, (0.05, 0.04, 0.035, 1.0), _GREENS_MID, (0.055, 0.075), 0.78, 22, petiole=0.03, cluster=True, L=0.36),
                   lambda g, r: simple_twig(g, r, (0.05, 0.04, 0.035, 1.0), _GREENS_MID, (0.05, 0.07), 0.8, 22, petiole=0.03, spurs=0.8, cluster=True, L=0.36))
FOLIAGE["Cherry"] = (lambda g, r: simple_twig(g, r, (0.12, 0.05, 0.04, 1.0), _GREENS_MID, (0.09, 0.12), 0.45, 20, petiole=0.022, cluster=True, L=0.36),
                     lambda g, r: simple_twig(g, r, (0.12, 0.05, 0.04, 1.0), _GREENS_MID, (0.085, 0.11), 0.45, 20, petiole=0.022, spurs=0.8, cluster=True, L=0.36))
FOLIAGE["Rowan"] = (lambda g, r: compound_twig(g, r, (0.1, 0.09, 0.07, 1.0), _GREENS_MID, 0.11, 11, 0.05, 0.45, 12, False, 7, 0.36),
                    lambda g, r: compound_twig(g, r, (0.1, 0.09, 0.07, 1.0), _GREENS_MID, 0.1, 9, 0.05, 0.45, 12, False, 8, 0.36))
FOLIAGE["Sloe"] = (lambda g, r: simple_twig(g, r, (0.03, 0.025, 0.022, 1.0), _GREENS_DARK, (0.03, 0.045), 0.5, 12, (0.014, 0.02), 0.004, spines=True),
                   lambda g, r: simple_twig(g, r, (0.03, 0.025, 0.022, 1.0), _GREENS_DARK, (0.028, 0.04), 0.5, 12, (0.012, 0.018), 0.004, spurs=0.8, spines=True))
FOLIAGE["Raspberry"] = (lambda g, r: compound_twig(g, r, (0.2, 0.18, 0.1, 1.0), _GREENS_LIGHT, 0.07, 5, 0.085, 0.68, 16, False, 4),
                        lambda g, r: compound_twig(g, r, (0.2, 0.18, 0.1, 1.0), _GREENS_LIGHT, 0.06, 3, 0.09, 0.7, 16, True, 5))
FOLIAGE["Blackberry"] = (lambda g, r: compound_twig(g, r, (0.16, 0.06, 0.06, 1.0), _GREENS_DARK, 0.06, 5, 0.08, 0.72, 18, True, 5),
                         lambda g, r: compound_twig(g, r, (0.16, 0.06, 0.06, 1.0), _GREENS_DARK, 0.055, 3, 0.085, 0.72, 18, True, 5))
def strawberry_leaf(g, rnd, size=0.14):
    """One strawberry leaf filling the card: a straight hairy stalk with three broad toothed leaflets at the top."""
    stalk = [Vector((0.0, 0.33 * k / 3, 0.0)) for k in range(4)]
    g_tube(g, stalk, [0.004, 0.0035, 0.003, 0.0025], 4, (0.12, 0.2, 0.05, 1.0))
    compound_leaf(g, rnd, stalk[-1], Vector((0.0, 1.0, 0.0)), _GREENS_LIGHT, 0.012, 3, size, 0.72, 12, True,
                  (0.12, 0.2, 0.05, 1.0))


FOLIAGE["Strawberry"] = (lambda g, r: strawberry_leaf(g, r, 0.15), lambda g, r: strawberry_leaf(g, r, 0.13))


# ================================================================= fruit skin textures (written directly, sRGB, alpha = smoothness)

def _smooth(rng, size, sigma, stretch=(1.0, 1.0)):
    f = np.fft.fft2(rng.standard_normal((size, size)))
    ky = np.fft.fftfreq(size)[:, None] * stretch[1]
    kx = np.fft.fftfreq(size)[None, :] * stretch[0]
    f *= np.exp(-(kx ** 2 + ky ** 2) * (sigma ** 2) * 20.0)
    n = np.real(np.fft.ifft2(f))
    return (n - n.min()) / (n.max() - n.min())


def make_fruit_texture(kind, size=256, seed=3):
    """UV: u around the fruit, v = 0 at the bottom (calyx / tip), v = 1 at the stalk; v > 0.95 is the stalk itself."""
    rng = np.random.default_rng(seed)
    u = (np.arange(size)[None, :] + 0.5) / size * np.ones((size, 1))
    v = (np.arange(size)[:, None] + 0.5) / size * np.ones((1, size))
    n1, n2 = _smooth(rng, size, 5.0), _smooth(rng, size, 1.5)
    streak = _smooth(rng, size, 3.0, (4.0, 0.25))
    spec = rng.random((size, size))
    C = lambda *c: np.array(c, np.float32)

    def lerp(a, b, t):
        return a + (b - a) * np.clip(t, 0, 1)[..., None]

    def drupelets(nu, nv):
        cu, cv = (u * nu + 0.5 * (np.floor(v * nv) % 2)) % 1.0, (v * nv) % 1.0
        return np.clip(1.0 - np.sqrt((cu - 0.5) ** 2 + (cv - 0.5) ** 2) * 2.2, 0, 1)

    stalk = C(0.3, 0.25, 0.12)
    if kind == "Apple":
        col = lerp(C(0.52, 0.6, 0.16), C(0.7, 0.66, 0.22), n2)
        blush = np.clip((n1 * 0.6 + streak * 0.6 - 0.35) * 2.0, 0, 1) * np.clip(np.sin(math.pi * u) * 1.4, 0, 1)
        col = lerp(col, C(0.66, 0.12, 0.06), np.clip(blush * 1.4, 0, 0.92))
        col = np.where((spec > 0.985)[..., None], col * 1.35 + 0.05, col)
        smooth = 0.42 + 0.1 * n2
        stalk = C(0.25, 0.18, 0.08)
    elif kind == "Pear":
        col = lerp(C(0.5, 0.55, 0.16), C(0.62, 0.6, 0.22), n2)
        russet = np.clip((n1 - 0.35) * 2.5, 0, 1) * 0.6 + (spec > 0.9) * 0.5
        col = lerp(col, C(0.42, 0.29, 0.12), russet)
        col = lerp(col, C(0.55, 0.22, 0.08), np.clip((streak - 0.6) * 3, 0, 1) * 0.4)
        smooth = 0.25 - 0.1 * russet
        stalk = C(0.22, 0.15, 0.07)
    elif kind == "Cherry":
        col = lerp(C(0.25, 0.01, 0.03), C(0.55, 0.05, 0.07), n2 * 0.7 + streak * 0.3)
        smooth = 0.78 + 0.0 * n2
        stalk = C(0.25, 0.35, 0.1)
    elif kind == "Rowan":
        col = lerp(C(0.8, 0.22, 0.04), C(0.92, 0.38, 0.06), n2)
        col = np.where((spec > 0.97)[..., None], col * 0.7, col)
        smooth = 0.5 + 0.0 * n2
    elif kind == "RowanCooked":
        col = lerp(C(0.38, 0.1, 0.04), C(0.55, 0.18, 0.05), n2)
        col = lerp(col, C(0.15, 0.05, 0.03), np.clip((streak - 0.5) * 3, 0, 1) * 0.6)
        smooth = 0.6 + 0.0 * n2
    elif kind == "Sloe":
        bloom = np.clip((n1 * 0.7 + n2 * 0.3 - 0.2) * 1.6, 0, 1)
        col = lerp(C(0.07, 0.07, 0.15), C(0.4, 0.45, 0.62), bloom * 0.8)
        smooth = 0.45 - 0.3 * bloom
    elif kind == "Juniper":
        bloom = np.clip((n1 * 0.7 + n2 * 0.3 - 0.35) * 1.6, 0, 1)
        col = lerp(C(0.05, 0.05, 0.1), C(0.3, 0.35, 0.5), bloom * 0.8)
        smooth = 0.4 - 0.25 * bloom
    elif kind == "Raspberry":
        d = drupelets(9, 7)
        col = lerp(C(0.35, 0.02, 0.08), C(0.78, 0.12, 0.2), d * 0.8 + n2 * 0.2)
        smooth = 0.15 + 0.3 * d
    elif kind == "Blackberry":
        d = drupelets(8, 6)
        col = lerp(C(0.03, 0.01, 0.03), C(0.18, 0.06, 0.14), d)
        col = np.where((d > 0.75)[..., None], col + 0.12, col)
        smooth = 0.3 + 0.55 * d
    elif kind == "Strawberry":
        col = lerp(C(0.82, 0.1, 0.06), C(0.9, 0.55, 0.3), np.clip((v - 0.78) * 6, 0, 1))
        su, sv = (u * 10 + 0.5 * (np.floor(v * 9) % 2)) % 1.0, (v * 9) % 1.0
        seed_dot = np.sqrt((su - 0.5) ** 2 + (sv - 0.5) ** 2) < 0.14
        col = np.where(seed_dot[..., None], C(0.85, 0.7, 0.2), col)
        col = np.where((np.sqrt((su - 0.5) ** 2 + (sv - 0.5) ** 2) < 0.22)[..., None] & ~seed_dot[..., None], col * 0.6, col)
        smooth = 0.5 + 0.0 * n2
        stalk = C(0.15, 0.35, 0.08)
    else:
        raise KeyError(kind)
    col = np.where((v < 0.04)[..., None], col * 0.35 + C(0.08, 0.06, 0.03), col)   # calyx / blossom end
    col = np.where((v > 0.95)[..., None], stalk, col)
    smooth = np.where(v > 0.95, 0.2, smooth)
    name = "Fruit_" + kind
    img = new_image("T_%s_BaseColor" % name, size, alpha=True)
    img.pixels.foreach_set(np.concatenate([col, np.asarray(smooth, np.float32)[..., None]], axis=2).astype(np.float32).ravel())
    save_png(img, img.name)
    return baked_material("M_" + name, img)


# ================================================================= fruit mesh

def _sstep(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


SHAPES = {   # unit sphere point -> fruit shape (z up = stalk end)
    "Apple": lambda x, y, z: Vector((x, y, z * (0.6 if z > 0.99 else -0.66 if z < -0.99 else 0.86))),
    "Pear": lambda x, y, z: Vector((x * (1 - 0.45 * _sstep(-0.1, 1.0, z)), y * (1 - 0.45 * _sstep(-0.1, 1.0, z)), z * 1.4 + 0.15)),
    "Cherry": lambda x, y, z: Vector((x, y, z * (0.7 if z > 0.99 else 0.92))),
    "Rowan": lambda x, y, z: Vector((x, y, z * 0.92)),
    "Sloe": lambda x, y, z: Vector((x, y, z)),
    "Juniper": lambda x, y, z: Vector((x, y, z * 0.95)),
    "Raspberry": lambda x, y, z: Vector((x, y, z * (0.75 if z > 0.99 else 1.08))),
    "Blackberry": lambda x, y, z: Vector((x, y, z * 1.25)),
    "Strawberry": lambda x, y, z: Vector((x * (1 - 0.6 * _sstep(0.3, -1.0, z)), y * (1 - 0.6 * _sstep(0.3, -1.0, z)), z * 1.25)),
}


def fruit_mesh(name, fruits, shape, seg=6, rings=4, stalk_r=0.0009):
    """fruits: (centre, radius, tilt quaternion, stalk base or None). Poles: v=0 bottom, v=1 top (stalk end)."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")

    def face(verts, uvs):
        f = bm.faces.new(verts)
        f.smooth = True
        for l, uv in zip(f.loops, uvs):
            l[uvl].uv = uv

    for c, r, q, base in fruits:
        P = lambda x, y, z: c + q @ (shape(x, y, z) * r)
        if base is not None and stalk_r > 0:
            tip = P(0, 0, 1)
            d = (tip - base).normalized()
            n = perp(d)
            b = d.cross(n)
            r0 = [bm.verts.new(base + (n * math.cos(TAU * i / 3) + b * math.sin(TAU * i / 3)) * stalk_r) for i in range(3)]
            r1 = [bm.verts.new(tip + (n * math.cos(TAU * i / 3) + b * math.sin(TAU * i / 3)) * stalk_r * 0.8) for i in range(3)]
            for i in range(3):
                j = (i + 1) % 3
                face((r0[i], r0[j], r1[j], r1[i]), ((i / 3, 0.965), ((i + 1) / 3, 0.965), ((i + 1) / 3, 0.985), (i / 3, 0.985)))
        bot, top = bm.verts.new(P(0, 0, -1)), bm.verts.new(P(0, 0, 1))
        rv = []
        for i in range(1, rings):
            th = math.pi * i / rings - math.pi / 2
            rv.append([bm.verts.new(P(math.cos(TAU * j / seg) * math.cos(th), math.sin(TAU * j / seg) * math.cos(th), math.sin(th)))
                       for j in range(seg)])
        vs = [0.04 + 0.9 * i / rings for i in range(rings + 1)]
        vs[0], vs[-1] = 0.0, 0.94
        for j in range(seg):
            k = (j + 1) % seg
            u0, u1 = j / seg, (j + 1) / seg
            face((bot, rv[0][k], rv[0][j]), ((u0 + 0.5 / seg, vs[0]), (u1, vs[1]), (u0, vs[1])))
            for i in range(len(rv) - 1):
                face((rv[i][j], rv[i][k], rv[i + 1][k], rv[i + 1][j]), ((u0, vs[i + 1]), (u1, vs[i + 1]), (u1, vs[i + 2]), (u0, vs[i + 2])))
            face((rv[-1][j], rv[-1][k], top), ((u0, vs[-2]), (u1, vs[-2]), (u0 + 0.5 / seg, vs[-1])))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return me


def hang(p, o, rnd, r, stalk, out=0.02):
    """A fruit hanging from p (o = outward from the crown) on a stalk of length stalk."""
    d = (o * rnd.uniform(0.15, 0.5) - UP + Vector((rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3), 0))).normalized()
    p = p + o * out
    c = p + d * (stalk + r)
    return c, r, UP.rotation_difference(-d), p


# ================================================================= fruit tree plans

class TreeKind:
    def __init__(self, H, crown_base, length, pitch, droop, step, jitter, sub, flare, r0k, fruit_n, fruit_r, stalk,
                 seg_rings, cluster=1, cluster_r=0.0, stalk_r=0.0012, card=0.75, wob=0.35, lean=0.5,
                 scaffold=0, trunk=0.3, spread=1.0):
        self.__dict__.update(locals())
        del self.__dict__['self']


TREE_KINDS = {
    #                 H    cb    len   pitch         droop step         jit   sub  flare r0k     n    r               stalk           seg/rings
    "Apple":  TreeKind(5.5, 0.26, 0.5, (0.35, 0.75), 0.75, (0.35, 0.55), 0.3, 1.0, 0.5, 0.022, 55, (0.02, 0.024), (0.015, 0.025), (8, 6),
                       stalk_r=0.0016, card=0.8, wob=0.5, lean=0.8, scaffold=5, trunk=0.28, spread=1.0),
    "Pear":   TreeKind(8.0, 0.22, 0.34, (0.95, 1.2), 0.45, (0.4, 0.6), 0.2, 0.8, 0.5, 0.02, 32, (0.016, 0.019), (0.025, 0.035), (8, 6),
                       stalk_r=0.0015, card=0.9, wob=0.3, lean=0.4, scaffold=4, trunk=0.26, spread=0.65),
    "Cherry": TreeKind(10.0, 0.28, 0.42, (0.5, 0.8), 0.45, (0.34, 0.5), 0.15, 1.0, 0.55, 0.02, 45, (0.008, 0.0095), (0.03, 0.045), (6, 4),
                       cluster=2, cluster_r=0.015, stalk_r=0.0007, card=0.9, wob=0.2, lean=0.3),
    "Rowan":  TreeKind(7.0, 0.3, 0.3, (0.9, 1.15), 0.35, (0.35, 0.55), 0.2, 0.8, 0.4, 0.018, 12, (0.0048, 0.0055), (0.004, 0.008), (5, 3),
                       cluster=22, cluster_r=0.06, stalk_r=0.0, card=0.95, wob=0.3, lean=0.4, scaffold=5, trunk=0.3, spread=0.75),
}


def _fruit_cards(P, rnd, pts, L, t, start, spots, card):
    s = L * start
    while s < L:
        p, tg = point_tangent(pts, s)
        a = P.axis(p.z)
        o = Vector((p.x - a.x, p.y - a.y, 0.0))
        o = o.normalized() if o.length > 1e-3 else Vector((1.0, 0.0, 0.0))
        for _ in range(rnd.randint(1, 3)):
            rv = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized()
            y = o * 0.6 + rv * 0.9 + Vector((0.0, 0.0, rnd.uniform(-0.3, 0.3)))
            card_at(P, p, y, rnd.uniform(0, TAU), rnd.uniform(0.85, 1.15) * card, rnd.randint(0, 1), rnd)
        if s > L * 0.4 and p.z > 1.0:
            spots.append((p, o))
        s += rnd.uniform(0.08, 0.13)


def plan_fruit_tree(kind, seed):
    K = TREE_KINDS[kind]
    rnd = random.Random(seed)
    H = K.H
    P = Plan(H, K.r0k * H + 0.05, Spine(rnd, H, K.wob, K.lean), ["Bark_" + kind, "Foliage_" + kind])
    P.flare, P.roots, P.root_phase, P.taper, P.r_top = K.flare, 5, rnd.uniform(0, TAU), 0.8, 0.01
    P.trunk_hs = _heights(H, 1.0, 0.7)
    P.split = None
    cb = H * K.crown_base
    mid = cb + (H - cb) * 0.5
    a0 = P.axis(mid)
    P.center = (Vector((a0.x, a0.y, mid)), 0.75)
    spots = []
    h, a = cb, rnd.uniform(0, TAU)
    while h < H * 0.93:
        t = (h - cb) / (H - cb)
        L = K.length * H * (0.3 + 0.7 * math.sin(math.pi * 0.92 * (1 - t) ** 0.75 + 0.08)) * rnd.uniform(0.8, 1.1)
        p0 = P.surface(h, a, 0.5)
        pitch0 = rnd.uniform(*K.pitch)
        droop = K.droop * rnd.uniform(0.7, 1.1)
        pts = branch_path(p0, a, lambda f, p0_=pitch0, d_=droop: p0_ - d_ * f ** 1.4, L, 6, K.jitter, rnd)
        r = min(0.012 + 0.03 * L, P.r(h) * 0.7)
        P.limbs.append(Limb(pts, taper(r, 6), 1, 0))
        n2 = max(2, int(L / 0.45 * K.sub))
        for k in range(n2):
            s = L * (0.2 + 0.75 * (k + rnd.random()) / n2)
            p, tg = point_tangent(pts, s)
            a2 = math.atan2(tg.y, tg.x) + rnd.choice((-1, 1)) * rnd.uniform(0.5, 1.1)
            L2 = L * rnd.uniform(0.3, 0.5) * (1 - 0.35 * s / L)
            pb = math.asin(max(-1.0, min(1.0, tg.z))) * 0.6 + 0.2
            pts2 = branch_path(p, a2, lambda f, pb=pb: pb - 0.5 * f ** 1.3, L2, 4, K.jitter * 1.3, rnd)
            P.limbs.append(Limb(pts2, taper(max(r * 0.4, 0.006), 4), 2, 0))
            _fruit_cards(P, rnd, pts2, L2, t, 0.1, spots, K.card)
        _fruit_cards(P, rnd, pts, L, t, 0.35, spots, K.card)
        a += 2.39996 + rnd.uniform(-0.3, 0.3)
        h += rnd.uniform(*K.step)
    top = P.axis(H - 0.4)
    for k in range(4):
        card_at(P, top, UP + dir_from(k * TAU / 4, 0) * 0.6, k, K.card, rnd.randint(0, 1), rnd)
    P.fruits = _place_fruit(K, rnd, spots)
    return P


def _place_fruit(K, rnd, spots):
    """Fruit on the outside of the crown, hanging on stalks; cherries in pairs, rowan berries in flat-topped clusters."""
    # outermost spots first (a little shuffled): fruit hangs where it is seen, not deep in the crown
    spots.sort(key=lambda so: -(Vector((so[0].x, so[0].y)).length + so[0].z * 0.25) * rnd.uniform(0.85, 1.15))
    spots = spots[:max(K.fruit_n * 3, 1)]
    rnd.shuffle(spots)
    fruits = []
    for p, o in spots[:K.fruit_n]:
        if K.cluster == 1:
            fruits.append(hang(p, o, rnd, rnd.uniform(*K.fruit_r) * FRUIT_VIS, rnd.uniform(*K.stalk), 0.12))
            continue
        hub = p + o * 0.06 - UP * 0.02
        for j in range(K.cluster):
            ang, rr = rnd.uniform(0, TAU), K.cluster_r * math.sqrt(rnd.random())
            q = hub + Vector((math.cos(ang) * rr, math.sin(ang) * rr, -rr * 0.4))
            fruits.append(hang(q, o, rnd, rnd.uniform(*K.fruit_r) * FRUIT_VIS, rnd.uniform(*K.stalk), 0.0))
    return fruits


def plan_scaffold_tree(kind, seed):
    """Apple, pear, rowan: a short trunk that splits into a few big limbs rising up and out; side branches and
    twigs along them fill a rounded (apple) or upright oval (pear, rowan) crown."""
    K = TREE_KINDS[kind]
    rnd = random.Random(seed)
    H = K.H
    Ht = H * K.trunk
    P = Plan(Ht, K.r0k * H + 0.05, Spine(rnd, Ht, K.wob * 0.5, K.lean * 0.3), ["Bark_" + kind, "Foliage_" + kind])
    P.flare, P.roots, P.root_phase, P.taper, P.r_top = K.flare, 5, rnd.uniform(0, TAU), 0.35, K.r0k * H * 0.45
    P.trunk_hs = _heights(Ht, 1.0, 0.5)
    P.split = None
    cz = Ht + (H - Ht) * 0.5
    a0 = P.axis(Ht)
    P.center = (Vector((a0.x, a0.y, cz)), 0.8)
    spots = []
    crown_r = (H - Ht) * 0.55 * K.spread + 0.6

    def twigs(pts, L, t):
        _fruit_cards(P, rnd, pts, L, t, 0.25, spots, K.card)

    a = rnd.uniform(0, TAU)
    r_trunk = P.r(Ht * 0.9)
    for i in range(K.scaffold):
        h0 = Ht * rnd.uniform(0.75, 1.0)
        p0 = P.surface(h0, a, 0.3)
        Ls = math.hypot(crown_r, H - Ht) * rnd.uniform(0.8, 1.0)
        rise = math.atan2(H - Ht, crown_r * 0.9)
        pitch0 = min(rise + rnd.uniform(0.15, 0.35), 1.45)
        pts = branch_path(p0, a, lambda f, p0_=pitch0: p0_ - 0.55 * f ** 1.2, Ls, 7, K.jitter, rnd)
        rs = r_trunk * rnd.uniform(0.55, 0.7)
        P.limbs.append(Limb(pts, taper(rs, 7, 0.15), 1, 0))
        s, sd = Ls * 0.15, 1
        while s < Ls * 0.95:
            p, tg = point_tangent(pts, s)
            f = s / Ls
            a2 = math.atan2(tg.y, tg.x) + sd * rnd.uniform(0.6, 1.3)
            L2 = Ls * rnd.uniform(0.3, 0.5) * (1.0 - 0.5 * f)
            pb = rnd.uniform(-0.2, 0.7)
            pts2 = branch_path(p, a2, lambda q, pb=pb: pb - 0.6 * q ** 1.3, L2, 5, K.jitter * 1.3, rnd)
            P.limbs.append(Limb(pts2, taper(max(rs * 0.35, 0.008), 5), 2, 0))
            twigs(pts2, L2, f)
            for k in range(rnd.randint(1, 2)):          # small twigs off the side branch
                p3, tg3 = point_tangent(pts2, L2 * rnd.uniform(0.3, 0.8))
                a3 = math.atan2(tg3.y, tg3.x) + rnd.choice((-1, 1)) * rnd.uniform(0.6, 1.2)
                L3 = L2 * rnd.uniform(0.35, 0.55)
                pts3 = branch_path(p3, a3, lambda q: rnd.uniform(-0.3, 0.5) - 0.4 * q, L3, 3, 0.25, rnd)
                P.limbs.append(Limb(pts3, taper(0.006, 3), 3, 0))
                twigs(pts3, L3, f)
            sd = -sd
            s += rnd.uniform(0.3, 0.5)
        twigs(pts, Ls, 1.0)
        a += TAU / K.scaffold + rnd.uniform(-0.35, 0.35)
    P.fruits = _place_fruit(K, rnd, spots)
    return P


# ================================================================= shrub plans

class ShrubKind:
    def __init__(self, stems, height, spread, arch, branches, sub_len, card, card_step, fruit_n, fruit_r, stalk, seg_rings,
                 stem_r=0.006, lods=2, cluster=1, low=False):
        self.__dict__.update(locals())
        del self.__dict__['self']


SHRUB_KINDS = {
    "Sloe":       ShrubKind(14, 2.2, 0.7, (78, 45), (4, 7), (0.3, 0.6), 3.4, 0.11, 70, (0.0065, 0.0075), (0.005, 0.01), (7, 5),
                            stem_r=0.016, lods=3),
    # common juniper: a dense upright evergreen, 1.5-2 m; needles are on the cards
    "Juniper":    ShrubKind(12, 1.9, 0.32, (86, 74), (6, 9), (0.25, 0.5), 2.4, 0.10, 90, (0.0033, 0.0043), (0.002, 0.004), (6, 4),
                            stem_r=0.014, lods=3),
    "Raspberry":  ShrubKind(14, 1.5, 0.5, (84, 55), (2, 4), (0.15, 0.3), 2.2, 0.075, 45, (0.0075, 0.0085), (0.01, 0.015), (6, 4),
                            stem_r=0.0055, lods=3),
    "Blackberry": ShrubKind(12, 1.4, 0.8, (65, -15), (3, 5), (0.2, 0.4), 2.2, 0.07, 45, (0.008, 0.009), (0.01, 0.015), (6, 4),
                            stem_r=0.007, lods=3),
    "Strawberry": ShrubKind(10, 0.3, 0.05, (8, -4), (0, 0), (0.0, 0.0), 1.05, 0.5, 8, (0.006, 0.008), (0.012, 0.025), (6, 4),
                            stem_r=0.0018, low=True),
}


def plan_shrub(kind, seed):
    """Stems (canes) from the root, curving from arch[0] to arch[1] degrees; leaf cards along them; fruit on the outside."""
    K = SHRUB_KINDS[kind]
    rnd = random.Random(seed)
    limbs, cards, spots = [], [], []

    def outward(p):
        o = Vector((p.x, p.y, 0.0))
        return o.normalized() if o.length > 1e-3 else Vector((1.0, 0.0, 0.0))

    def add_cards(pts, L, start, step, scale):
        s = start
        while s < L:
            p, t = point_tangent(pts, s)
            o = outward(p)
            y = (t * 0.35 + UP * 0.5 + o * 0.3 + Vector((rnd.uniform(-0.35, 0.35), rnd.uniform(-0.35, 0.35), rnd.uniform(-0.1, 0.2)))).normalized()
            x = y.cross(UP)
            x = x.normalized() if x.length > 1e-3 else Vector((1.0, 0.0, 0.0))
            x = Quaternion(y, rnd.uniform(0.0, math.pi)) @ x
            sz = BUSH_CARD * scale * K.card * rnd.uniform(0.8, 1.15)
            cards.append(Card(p - y * CARD_H * sz * 0.15, x, y, CARD_W * sz, CARD_H * sz, rnd.randrange(2), rnd.random()))
            if s > L * 0.35:
                spots.append((p, o))
            s += step * rnd.uniform(0.8, 1.25)

    for i in range(K.stems):
        a = TAU * i / K.stems + rnd.uniform(-0.3, 0.3)
        r0 = math.sqrt(rnd.random()) * K.spread
        p0 = Vector((math.cos(a) * r0, math.sin(a) * r0, -0.02))
        az = a + rnd.uniform(-0.5, 0.5)
        if K.low:      # strawberry: leaves on long stalks fan out from the crown (stalks are on the cards); runners creep off
            if i < 3:
                pts = branch_path(p0, az, lambda f: math.radians(K.arch[0] + (K.arch[1] - K.arch[0]) * f), K.height, 4, 0.15, rnd)
                limbs.append(Limb(pts, taper(K.stem_r, 4, 0.6), 1, 0))
            o = Vector((math.cos(az), math.sin(az), 0.0))
            y = (o * rnd.uniform(0.5, 0.9) + UP * rnd.uniform(0.7, 1.0)).normalized()
            x = Quaternion(y, rnd.uniform(-0.3, 0.3)) @ y.cross(UP).normalized()
            sz = BUSH_CARD * K.card * rnd.uniform(0.85, 1.15)
            cards.append(Card(p0 * 0.3 + Vector((0, 0, 0.01)), x, y, CARD_W * sz, CARD_H * sz, rnd.randrange(2), rnd.random()))
            continue
        L = rnd.uniform(0.75, 1.05) * K.height * (1.0 - 0.4 * r0 / max(K.spread, 1e-3))
        a0, a1 = math.radians(K.arch[0] + rnd.uniform(-6, 6)), math.radians(K.arch[1] + rnd.uniform(-10, 10))
        pts = branch_path(p0, az, lambda f, a0=a0, a1=a1: a0 + (a1 - a0) * f ** 1.3, L, 7, 0.12, rnd)
        limbs.append(Limb(pts, taper(K.stem_r * rnd.uniform(0.8, 1.15), 7, 0.3), 1, 0))
        add_cards(pts, L, L * 0.15, K.card_step, 1.0)
        for k in range(rnd.randint(*K.branches)):
            f = rnd.uniform(0.25, 0.85)
            p, t = point_tangent(pts, L * f)
            baz = az + rnd.choice((-1, 1)) * rnd.uniform(0.5, 1.3)
            bl = rnd.uniform(*K.sub_len) * (1.0 - 0.4 * f)
            pitch = math.asin(max(-1.0, min(1.0, t.z))) * 0.5 + math.radians(rnd.uniform(10, 35))
            bp = branch_path(p, baz, lambda q, pt=pitch: pt * (1 - 0.4 * q), bl, 4, 0.2, rnd)
            limbs.append(Limb(bp, taper(K.stem_r * 0.45, 4, 0.4), 2, 0))
            add_cards(bp, bl, bl * 0.1, K.card_step * 0.9, 0.9)
    rnd.shuffle(spots)
    fruits = []
    if K.low:      # strawberries on thin stalks arching out low over the ground
        for i in range(K.fruit_n):
            a = rnd.uniform(0, TAU)
            p = Vector((math.cos(a) * 0.05, math.sin(a) * 0.05, rnd.uniform(0.025, 0.045)))
            o = Vector((math.cos(a), math.sin(a), 0.0))
            fruits.append(hang(p, o, rnd, rnd.uniform(*K.fruit_r) * FRUIT_VIS, rnd.uniform(*K.stalk), 0.03))
    else:
        for p, o in spots[:K.fruit_n]:
            fruits.append(hang(p, o, rnd, rnd.uniform(*K.fruit_r) * FRUIT_VIS, rnd.uniform(*K.stalk), 0.02))
    return limbs, cards, fruits


def shrub_mesh(name, limbs, cards, lod, crown):
    """Like bush_mesh (le_props) with a third LOD for big shrubs: fewer, larger cards, main stems only."""
    if lod < 2:
        return bush_mesh(name, limbs, cards, lod, crown)
    return bush_mesh(name, [l for l in limbs if l.level == 1 and l.radii[0] > 0.004], [c for c in cards if c.rank < 0.2], 1, crown)


# ================================================================= build

def _ensure(kind, size, seed):
    if "M_Bark_" + kind not in bpy.data.materials:
        make_bark(kind, size)
    if "M_Foliage_" + kind not in bpy.data.materials:
        make_foliage(kind, 1024 if size >= 512 else 512, seed=seed)
    if "M_Fruit_" + kind not in bpy.data.materials:
        make_fruit_texture(kind)


def _fruit_obj(name, fruits, kind, seg_rings, stalk_r, coll):
    me = fruit_mesh(name, fruits, SHAPES[kind], seg_rings[0], seg_rings[1], stalk_r)
    me.materials.append(bpy.data.materials["M_Fruit_" + kind])
    return link(bpy.data.objects.new(me.name, me), coll)


def build_fruit_tree(kind, seed=7, rebake=False):
    name = "SM_FruitTree_" + kind
    if rebake:
        for m in ("M_Bark_", "M_Foliage_", "M_Fruit_"):
            if m + kind in bpy.data.materials:
                bpy.data.materials.remove(bpy.data.materials[m + kind])
    _ensure(kind, 1024, seed)
    _clear(name)
    P = (plan_scaffold_tree if TREE_KINDS[kind].scaffold else plan_fruit_tree)(kind, seed)
    coll = collection("FruitTrees")
    objs = []
    for lod in range(3):
        me = tree_mesh("%s_LOD%d" % (name, lod), P, lod)
        for mn in P.mats:
            me.materials.append(bpy.data.materials["M_" + mn])
        objs.append(link(bpy.data.objects.new(me.name, me), coll))
    K = TREE_KINDS[kind]
    fruit = _fruit_obj(name + "_Fruit", P.fruits, kind, K.seg_rings, K.stalk_r, coll)
    path, Wf, Hf, cx, cy, z0 = render_billboard(objs[0], "FruitTree_" + kind)
    objs.append(billboard_object("%s_LOD3" % name, path, Wf, Hf, cx, cy, z0, coll))
    export_fbx(objs + [fruit], "%s/%s.fbx" % (FRUIT_DIR, name))
    for o in objs[1:]:
        o.hide_set(True)
        o.hide_render = True
    return {"tris": [tris(o) for o in objs], "fruit_tris": tris(fruit), "fruits": len(P.fruits), "cards": len(P.cards),
            "size": tuple(round(d, 2) for d in objs[0].dimensions)}


def build_fruit_shrub(kind, seed=11, rebake=False):
    name = "SM_Shrub_" + kind
    if rebake:
        for m in ("M_Bark_", "M_Foliage_", "M_Fruit_"):
            if m + kind in bpy.data.materials:
                bpy.data.materials.remove(bpy.data.materials[m + kind])
    K = SHRUB_KINDS[kind]
    _ensure(kind, 256 if K.low else 512, seed)
    _clear(name)
    limbs, cards, fruits = plan_shrub(kind, seed)
    crown = _Crown(Vector((0.0, 0.0, K.height * 0.15)), 1.2)
    coll = collection("FruitShrubs")
    objs = []
    for lod in range(K.lods):
        me = shrub_mesh("%s_LOD%d" % (name, lod), limbs, cards, lod, crown)
        me.materials.append(bpy.data.materials["M_Bark_" + kind])
        me.materials.append(bpy.data.materials["M_Foliage_" + kind])
        objs.append(link(bpy.data.objects.new(me.name, me), coll))
    fruit = _fruit_obj(name + "_Fruit", fruits, kind, K.seg_rings, 0.0008, coll)
    export_fbx(objs + [fruit], "%s/%s.fbx" % (FRUIT_DIR, name))
    for o in objs[1:]:
        o.hide_set(True)
        o.hide_render = True
    return {"tris": [tris(o) for o in objs], "fruit_tris": tris(fruit), "fruits": len(fruits), "cards": len(cards),
            "size": tuple(round(d, 2) for d in objs[0].dimensions)}


# ================================================================= items (held / dropped)

ITEMS = {   # name: (kind, count, radius range, seg/rings, stalk length, pack radius)
    "Apple":      ("Apple", 1, (0.021, 0.021), (10, 8), 0.018, 0.0),
    "Pear":       ("Pear", 1, (0.02, 0.02), (10, 8), 0.025, 0.0),
    "Cherries":   ("Cherry", 4, (0.0085, 0.009), (8, 6), 0.03, 0.02),
    "Rowan":      ("Rowan", 16, (0.0048, 0.0052), (6, 4), 0.006, 0.026),
    "RowanCooked": ("RowanCooked", 16, (0.0044, 0.0048), (6, 4), 0.004, 0.026),
    "Sloes":      ("Sloe", 6, (0.007, 0.0078), (8, 6), 0.006, 0.02),
    "JuniperBerries": ("Juniper", 14, (0.0034, 0.0043), (8, 6), 0.0, 0.02),
    "Raspberries": ("Raspberry", 10, (0.008, 0.009), (7, 5), 0.0, 0.026),
    "Blackberries": ("Blackberry", 10, (0.0085, 0.0095), (7, 5), 0.0, 0.026),
    "Strawberries": ("Strawberry", 9, (0.0065, 0.0085), (7, 5), 0.0, 0.024),
}


def build_fruit_item(item, seed=4):
    kind, count, rr, (seg, rings), stalk, pack = ITEMS[item]
    shape_kind = "Rowan" if kind == "RowanCooked" else kind
    if "M_Fruit_" + kind not in bpy.data.materials:
        make_fruit_texture(kind)
    rnd = random.Random(seed)
    placed, tries = [], 0
    while len(placed) < count and tries < 5000:
        tries += 1
        r = rnd.uniform(*rr)
        layer = 0 if len(placed) < max(1, int(count * 0.7)) else 1
        rad = pack if layer == 0 else pack * 0.5
        a, d = rnd.uniform(0, TAU), rad * math.sqrt(rnd.random())
        c = Vector((math.cos(a) * d, math.sin(a) * d, r if layer == 0 else r * 2.3))
        if all((c - q).length > (r + rq) * 0.97 for q, rq in placed):
            placed.append((c, r))
    fruits = []
    for c, r in placed:
        up = Vector((rnd.uniform(-0.6, 0.6), rnd.uniform(-0.6, 0.6), 1.0)).normalized() if count > 1 else UP
        q = UP.rotation_difference(up)
        top = c + q @ (SHAPES[shape_kind](0, 0, 1) * r)
        fruits.append((c, r, q, top + up * stalk if stalk > 0 else None))
    name = "SM_Item_" + item
    _clear(name)
    me = fruit_mesh(name, fruits, SHAPES[shape_kind], seg, rings, 0.0012 if count == 1 else 0.0008)
    me.materials.append(bpy.data.materials["M_Fruit_" + kind])
    zmin = min(v.co.z for v in me.vertices)
    for v in me.vertices:
        v.co.z -= zmin
    ob = link(bpy.data.objects.new(me.name, me), collection("Items"))
    export_fbx([ob], "Items/%s.fbx" % name)
    return {"tris": tris(ob), "size": tuple(round(d, 3) for d in ob.dimensions)}


TREE_LIST = ("Apple", "Pear", "Cherry", "Rowan")
SHRUB_LIST = ("Sloe", "Raspberry", "Blackberry", "Strawberry", "Juniper")

print("le_fruit loaded")
