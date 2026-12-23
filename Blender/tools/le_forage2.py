"""Mushrooms again: same builders (le_mushrooms.py / le_agaric.py, same seeds, names and pivots), textures painted
texel by texel instead of baked from noise.
  blender -b -Y --python Blender/tools/le_forage2.py -- look|export Porcini FlyAgaric ...   (or: all / a-b index range)"""
import os, sys, math
import bpy, bmesh
import numpy as np
from mathutils import Vector

_dir = os.path.dirname(os.path.abspath(__file__))
_me, __file__ = os.path.abspath(__file__), os.path.join(_dir, "le_fish2.py")
exec(open(__file__, encoding="utf-8").read().rsplit('\nif __name__ == "__main__"', 1)[0])
__file__ = _me
N = 512
# le_fish.py reuses the name SPECIES: load the mushroom builder again over it
exec(open(os.path.join(_dir, "le_mushrooms.py"), encoding="utf-8").read())
ATTR = ("s", "c", "sn", "r", "z", "rmax", "zmax")

# ---------------------------------------------------------------- remember where every vertex sits on its mushroom
_revolve0, _litter0 = _revolve, _litter


def _layers(bm):
    return [bm.verts.layers.float.get(n) or bm.verts.layers.float.new(n) for n in ATTR]


def _revolve(bm, profile, seg, mat, at, tilt=Vector((0, 0, 1)), wob=0.0, rnd=None):
    lay = _layers(bm)
    n0 = len(bm.verts)
    faces = _revolve0(bm, profile, seg, mat, at, tilt, wob, rnd)
    bm.verts.ensure_lookup_table()
    d = [0.0]
    for (r0, z0), (r1, z1) in zip(profile, profile[1:]):
        d.append(d[-1] + math.hypot(r1 - r0, z1 - z0))
    rmax, zmax = max(r for r, _ in profile), max(z for _, z in profile)
    k = n0
    for (r, z), s in zip(profile, d):
        for i in range(1 if r <= 1e-5 else seg):
            a = 2 * math.pi * i / seg
            for l, val in zip(lay, (s / d[-1], math.cos(a), math.sin(a), r, z, rmax, zmax)):
                bm.verts[k][l] = val
            k += 1
    return faces


def _litter(bm, rnd, n=7, R=0.16):
    lay = _layers(bm)
    n0 = len(bm.verts)
    _litter0(bm, rnd, n, R)
    bm.verts.ensure_lookup_table()
    for k in range(n0, len(bm.verts)):
        lx, ly = ((1, 0), (0, 1), (-1, 0), (0, -1))[(k - n0) % 4]
        bm.verts[k][lay[1]], bm.verts[k][lay[2]] = lx, ly


def raster_attr(me):
    me.calc_loop_triangles()
    uvs = np.array([d.uv for d in me.uv_layers.active.data])
    co = np.array([v.co for v in me.vertices])
    per = np.array([[d.value for d in me.attributes[n].data] for n in ATTR] + list(co.T)).T
    names = ATTR + ("x", "y", "h")
    val = np.zeros((N, N, len(names)), np.float32)
    kind = np.full((N, N), -1, np.int8)
    for t in me.loop_triangles:
        p = uvs[list(t.loops)] * N - 0.5
        lo = np.maximum(np.floor(p.min(0)).astype(int) - 1, 0)
        hi = np.minimum(np.ceil(p.max(0)).astype(int) + 2, N)
        X, Y = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(lo[1], hi[1]))
        e1, e2 = p[1] - p[0], p[2] - p[0]
        den = e1[0] * e2[1] - e1[1] * e2[0]
        if abs(den) < 1e-9:
            continue
        dx, dy = X - p[0, 0], Y - p[0, 1]
        b = (dx * e2[1] - dy * e2[0]) / den
        c = (dy * e1[0] - dx * e1[1]) / den
        a = 1 - b - c
        m = (a > -0.03) & (b > -0.03) & (c > -0.03)
        if m.any():
            w = np.stack([a[m], b[m], c[m]], 1)
            val[Y[m], X[m]] = w @ per[list(t.vertices)]
            kind[Y[m], X[m]] = t.material_index
    return {n: val[..., i] for i, n in enumerate(names)}, kind


# ---------------------------------------------------------------- looks
def srgb(col, k=1.0):
    return tuple(k * (x * 12.92 if x <= 0.0031308 else 1.055 * x ** (1 / 2.4) - 0.055) for x in col)


# what the colour table of le_mushrooms.py cannot say: underside type, centre/rim tone, striped rim, shine
EXTRA = {
    "Porcini": dict(under='pores', centre=0.72, rimc=(0.82, 0.7, 0.5), stemt='net'),
    "BirchBolete": dict(under='pores', centre=0.85, stemt='scabers'),
    "OrangeBirchBolete": dict(under='pores', centre=0.82, stemt='scabers'),
    "SlipperyJack": dict(under='pores', centre=0.7, gloss=0.75, fibres=0.5),
    "BitterBolete": dict(under='pores', centre=0.85, stemt='net'),
    "DevilsBolete": dict(under='pores', stemt='net'),
    "Chanterelle": dict(under='ridges', centre=0.9, k=0.95),
    "Hedgehog": dict(under='spines', centre=0.9),
    "SaffronMilkcap": dict(zones=8, centre=0.85, green=0.5, stemt='pits'),
    "WoollyMilkcap": dict(zones=7, centre=0.85, woolly=True),
    "Parasol": dict(centre=0.45, stemt='snake', k=0.84, fibres=0.45),
    "Sickener": dict(centre=0.8, striate=0.12, gloss=0.55, k=0.92),
    "DeathCap": dict(centre=0.72, fibres=0.7, stemt='snake', gloss=0.45),
    "DestroyingAngel": dict(gloss=0.4),
    "DeadlyWebcap": dict(centre=0.75, fibres=0.5),
    "LibertyCap": dict(centre=0.85, striate=0.4, gloss=0.5),
    "FieldMushroom": dict(centre=0.93, fibres=0.2, young_pink=True),
    "YellowStainer": dict(centre=0.95),
    "ShaggyInkCap": dict(centre=0.7, inky=True),
    "Morel": dict(under='none'),
    "PantherCap": dict(centre=0.75, striate=0.14, gloss=0.45, k=0.95),
    "Blusher": dict(centre=0.8, fibres=0.3),
    "HoneyFungus": dict(centre=0.55, striate=0.1, fuzz=True),
    "SulphurTuft": dict(centre=0.75, centrec=(0.82, 0.45, 0.08)),
    "FuneralBell": dict(centre=0.8, striate=0.3, gloss=0.5),
    "AmethystDeceiver": dict(centre=0.78, striate=0.15, fibres=0.3),
    "FoolsFunnel": dict(zones=5, centre=0.92),
    "BrownRollrim": dict(centre=0.75, fibres=0.4, gloss=0.45),
    "CharcoalBurner": dict(fibres=0.4, gloss=0.4),
    "FlyAgaric": dict(centre=0.85, striate=0.12, gloss=0.5),
    "Puffball": dict(under='none'),
}
SPECIES = dict(SPECIES)
SPECIES["FlyAgaric"] = dict(shape='dome', rough=0.45,
                            capc=[(0.42, 0.02, 0.01), (0.56, 0.04, 0.015), (0.68, 0.15, 0.02)],
                            stemc=[(0.74, 0.7, 0.6), (0.82, 0.79, 0.7), (0.87, 0.85, 0.77)],
                            underc=[(0.8, 0.77, 0.66), (0.85, 0.82, 0.72), (0.88, 0.86, 0.77)])


def paint_shroom(kind, t, part, agaric):
    sp, ex = SPECIES[kind], EXTRA.get(kind, {})
    seed = sum(map(ord, kind))
    P = np.stack([t["x"], t["y"], t["h"]], -1).astype(float)
    s, r, z = t["s"].astype(float), t["r"].astype(float), t["z"].astype(float)
    rmax = np.maximum(t["rmax"], 1e-4).astype(float)
    zmax = np.maximum(t["zmax"], 1e-4).astype(float)
    th = np.arctan2(t["sn"], t["c"]).astype(float)
    col = np.zeros(s.shape + (3,), np.float32)
    smooth = np.full(s.shape, 0.12, np.float32)
    height = np.zeros(s.shape, np.float32)
    k = ex.get("k", 0.93)
    n1, n2, n3 = noise(P, 55, seed, 4), noise(P, 160, seed + 1, 3), noise(P, 520, seed + 2, 2)

    def tones(cs, noise_):
        return grad(noise_, [(0.3, srgb(cs[0], k)), (0.5, srgb(cs[1], k)), (0.72, srgb(cs[2], k))])

    def radial(count, warp=0.0, sharp=1.0):
        """Stripes running out from the axis, never perfectly regular."""
        a = th * count + (noise(P, 240, seed + 7, 2) - 0.5) * warp
        return np.abs(np.sin(a * 0.5)) ** sharp

    # ---- cap (material 0): colour zones by distance from the centre
    q = np.clip(r / rmax, 0, 1)
    cap = tones(sp["capc"], n1)
    centre = ex.get("centre", 0.88)
    cw = 1 - sm(q + (n1 - 0.5) * 0.7, 0.15, 0.75)
    cap = mix(cap, ex.get("centrec", tuple(x * centre for x in srgb(sp["capc"][0], k))), cw * (0.9 if centre < 0.97 else 0))
    cap = mix(cap, ex.get("rimc", tuple(min(1, x * 1.18) for x in srgb(sp["capc"][2], k))), sm(q + (n2 - 0.5) * 0.15, 0.82, 1.0) * 0.75)
    ch = (n2 - 0.5) * 0.7
    fib = ex.get("fibres", 0.12)
    fl = noise(np.stack([th * 9, q * 3, th * 0], -1), 3.0, seed + 3, 3)          # fine radial fibres
    cap = cap * (1 + ((fl - 0.5) * fib * 0.9)[..., None])
    ch = ch + (fl - 0.5) * fib * 2
    if ex.get("zones"):
        ring = sm(np.sin(q * ex["zones"] * 2 * math.pi + (n1 - 0.5) * 4), 0.2, 0.85)
        cap = mix(cap, srgb(sp.get("cappc", sp["capc"][0]), k), ring * sm(q, 0.2, 0.4) * 0.55)
    if ex.get("green"):
        cap = mix(cap, (0.36, 0.45, 0.28), sm(noise(P, 70, seed + 4), 0.6, 0.72) * ex["green"])
    if ex.get("striate"):
        st = (1 - radial(56, 1.5)) * sm(q, 0.68, 0.95)
        cap = mix(cap, cap * 0.6, st * min(1, ex["striate"] * 2.5))
        ch -= st * 1.5
    pat, pc = sp.get("capp"), srgb(sp.get("cappc", (0.9, 0.9, 0.85)))
    if pat == 'scales' and kind == "Parasol":
        core, _ = spots(th * np.maximum(r, 0.004), r, 0.016, 0.42, 0.95, seed, ragged=0.6)
        sc = np.maximum(core * sm(q, 0.12, 0.3), 1 - sm(q + (n2 - 0.5) * 0.2, 0.14, 0.24))
        cap = mix(cap, tuple(x * 0.82 for x in pc), sc * 0.95)
        ch += sc * 2.0
    elif pat == 'scales':            # shaggy ink cap: upturned flakes in rows down the bell
        row = s * 9 + (n2 - 0.5) * 1.6
        cell = noise(np.stack([th * 4.5, np.floor(row), th * 0], -1), 1.7, seed + 5, 1)
        flake = sm(row % 1.0, 0.25, 0.8) * sm(cell, 0.42, 0.6) * (1 - sm(row % 1.0, 0.86, 0.98))
        cap = mix(cap, (0.95, 0.94, 0.9), sm(cell, 0.42, 0.6) * 0.5)
        cap = mix(cap, pc, flake * sm(q, 0.0, 0.9) * 0.8)
        cap = mix(cap, (0.55, 0.42, 0.28), 1 - sm(1 - s, 0.0, 0.18))
        ch += flake * 2.5
    elif pat == 'flecks':
        core, _ = spots(th * np.maximum(r, 0.004), r, 0.006, 0.28, 0.7, seed)
        cap = mix(cap, pc, core * (0.75 if kind != "HoneyFungus" else 0.9 * (1 - sm(q, 0.45, 0.8))))
        ch += core
    elif pat == 'net':               # morel: deep pits between pale ridges
        cell = 0.0085
        a3, d1, d2 = P / cell, 1e9, 1e9
        base = np.floor(a3).astype(np.int64)
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                for dz in (-1, 0, 1):
                    i, j, l = base[..., 0] + dx, base[..., 1] + dy, base[..., 2] + dz
                    d = np.sqrt(sum((a3[..., m] - (idx + _hash(i, j, l, seed + m))) ** 2 for m, idx in enumerate((i, j, l))))
                    d2 = np.where(d < d1, d1, np.minimum(d2, d))
                    d1 = np.minimum(d1, d)
        ridge = 1 - sm(d2 - d1 + (n3 - 0.5) * 0.15, 0.05, 0.3)
        cap = mix(cap * 0.85, pc, (1 - ridge) * 0.7)
        cap = mix(cap, srgb(sp["capc"][2], 0.95), ridge * 0.6)
        ch += ridge * 6.0
    if ex.get("woolly"):
        hair = sm(noise(np.stack([th * 40, q * 9, th * 0], -1), 2.5, seed + 6, 2), 0.55, 0.7) * sm(q, 0.55, 0.9)
        cap = mix(cap, (0.96, 0.86, 0.82), hair * 0.7)
        ch += hair * 2.0
    if ex.get("fuzz"):
        core, _ = spots(th * np.maximum(r, 0.004), r, 0.0035, 0.3, 0.8, seed + 8)
        cap = mix(cap, (0.28, 0.18, 0.08), core * (1 - sm(q, 0.3, 0.65)) * 0.9)
    if kind == "FlyAgaric":
        core, _ = spots(th * np.maximum(r, 0.006), r, 0.011, 0.2, 0.55, seed, ragged=0.6)
        cap = mix(cap, (0.92, 0.88, 0.74), core * band(q, 0.2, 0.9, 0.1))
        ch += core * 1.6
    if ex.get("inky"):
        cap = mix(cap, (0.09, 0.08, 0.09), 1 - sm(s + (n2 - 0.5) * 0.12, 0.04, 0.2))
    # life on the cap: fine speckle, a few bruises and nibbles, bits of soil
    cap = cap * (1 + (n3 - 0.5)[..., None] * 0.14)
    cap = mix(cap, cap * 0.62, sm(noise(P, 120, seed + 11), 0.66, 0.76) * 0.6)
    dirt_spot = sm(noise(P, 260, seed + 12), 0.73, 0.8)
    cap = mix(cap, (0.2, 0.15, 0.09), dirt_spot * 0.7)
    cg = ex.get("gloss", max(0.08, (1 - sp["rough"]) * 0.7))

    # ---- stem (material 1)
    hgt = np.clip(z / np.maximum(zmax, 1e-4), 0, 1)
    stem = tones(sp["stemc"], n1)
    fibres = noise(np.stack([th * 7, z * 40, th * 0], -1), 2.2, seed + 13, 3)
    stem = stem * (1 + (fibres - 0.5)[..., None] * 0.35 + (n3 - 0.5)[..., None] * 0.1)
    sh = (fibres - 0.5) * 2.2
    stemt = ex.get("stemt") or {'net': 'net', 'flecks': 'pits', 'bands': 'snake', 'streaks': 'streaks'}.get(sp.get("stemp"))
    spc = srgb(sp.get("stempc", (0.5, 0.45, 0.35)))
    R_ = np.maximum(r, 0.004)
    if stemt == 'net':
        gx, gy = th * R_ / 0.0052, z / 0.008
        net = np.minimum(np.abs(((gx + gy) % 1.0) - 0.5), np.abs(((gx - gy) % 1.0) - 0.5))
        net = (1 - sm(net + (n2 - 0.5) * 0.25, 0.05, 0.2)) * sm(hgt, 0.25, 0.65)
        stem = mix(stem, spc, net * 0.8)
        sh += net * 1.8
        if kind == "DevilsBolete":
            stem = mix(stem, (0.93, 0.68, 0.16), sm(hgt + (n1 - 0.5) * 0.2, 0.62, 0.85) * (1 - net * 0.7))
    elif stemt == 'scabers':
        core, _ = spots(th * R_, z, 0.0042, 0.3, 0.75, seed + 14, sx=0.7, ragged=0.5)
        stem = mix(stem, spc, core * (0.95 - 0.45 * sm(hgt, 0.6, 0.95)))
        sh += core * 2.0
    elif stemt == 'pits':
        core, _ = spots(th * R_, z, 0.008, 0.24, 0.5, seed + 15)
        stem = mix(stem, spc, core * 0.7)
        sh -= core
    elif stemt == 'snake':
        zig = np.sin(z / 0.008 * 2 * math.pi + np.sin(th * 5) * 1.6 + (n2 - 0.5) * 8)
        z_ = sm(zig, 0.25, 0.8) * (1 - sm(hgt, 0.75, 0.9))
        stem = mix(stem, spc if kind != "DeathCap" else (0.64, 0.68, 0.44), z_ * (0.65 if kind != "DeathCap" else 0.4))
        sh += z_
    elif stemt == 'streaks':
        stem = mix(stem, spc, sm(fibres, 0.52, 0.68) * 0.6)
    if ex.get("under") == 'ridges':
        rid = radial(34, 3.0, 0.6)
        up = sm(hgt, 0.4, 0.8)
        stem = mix(stem, stem * 0.72, (1 - rid) * up * 0.8)
        sh += rid * up * 3.0
    stem = mix(stem, (0.93, 0.9, 0.82), sm(hgt, 0.9, 1.0) * 0.25)
    # soil: dark crumbs and a brown stain creeping up from the foot
    foot = 1 - sm(z + (n2 - 0.5) * 0.03 + (n3 - 0.5) * 0.012, 0.004, 0.028)
    stem = mix(stem, (0.34, 0.25, 0.16), foot * 0.75)
    crumbs = sm(n3 + foot * 0.25, 0.8, 0.9) * (1 - sm(z, 0.01, 0.045))
    stem = mix(stem, (0.14, 0.1, 0.07), crumbs)
    sh += crumbs * 2.5

    # ---- underside (material 2): gills, pores, spines or ridges
    qu = np.clip(r / rmax, 0, 1)
    under = tones(sp["underc"], n1)
    ut = ex.get("under", 'gills')
    if ut == 'pores':
        core, _ = spots(th * np.maximum(r, 0.004), r, 0.0024, 0.34, 0.97, seed + 16)
        under = mix(under, under * 0.55, core * 0.85)
        uh = -core * 1.8
    elif ut == 'spines':
        core, _ = spots(th * np.maximum(r, 0.004), r, 0.0038, 0.34, 0.97, seed + 17, sx=0.8)
        under = mix(under * 0.72, (0.95, 0.84, 0.62), core)
        uh = core * 4.0
    else:
        count = 34 if ut == 'ridges' else 70
        g = radial(count, 3.0 if ut == 'ridges' else 0.7, 0.55)
        short = radial(count, 0.7, 0.55)
        short = np.abs(np.sin(th * count * 0.5 + math.pi / 2))             # short gills between the long ones
        g = np.minimum(g, np.where(qu > 0.55, np.maximum(short ** 0.55, 0.0), 1.0))
        under = mix(under * 0.52, under * 1.08, g)
        uh = g * 3.2
        under = mix(under, under * 0.7, (1 - sm(qu, 0.2, 0.45)) * 0.6)
    under = mix(under, tuple(min(1, x * 1.15) for x in srgb(sp["capc"][2], k)), sm(qu, 0.93, 0.99) * 0.6)
    under = under * (1 + (n3 - 0.5)[..., None] * 0.1)

    # ---- veil, warts, ring (material 4)
    white = tones([(0.78, 0.76, 0.68), (0.86, 0.84, 0.77), (0.92, 0.9, 0.85)], n2) * (1 + (n3 - 0.5)[..., None] * 0.2)
    if kind == "Blusher":
        white = mix(white, (0.68, 0.54, 0.5), 0.45)
    white = mix(white, (0.34, 0.25, 0.16), (1 - sm(t["h"] + (n2 - 0.5) * 0.02, 0.004, 0.022)) * 0.6)

    # ---- fallen leaves (material 3): midrib, side veins, rot spots
    lx, ly = t["c"].astype(float), t["sn"].astype(float)
    leaf = grad(noise(P, 21, seed + 20, 2), [(0.3, (0.27, 0.19, 0.1)), (0.48, (0.45, 0.31, 0.15)), (0.62, (0.58, 0.44, 0.2)), (0.75, (0.34, 0.33, 0.14))])
    leaf = leaf * (1 + (n2 - 0.5)[..., None] * 0.5 + (n3 - 0.5)[..., None] * 0.3)
    mid = 1 - sm(np.abs(ly), 0.02, 0.09)
    veins = (1 - sm(np.abs(((lx * 4 - np.abs(ly) * 2.2) % 1.0) - 0.5), 0.04, 0.14)) * (1 - mid)
    leaf = mix(leaf, (0.66, 0.52, 0.28), mid * 0.7 + veins * 0.3)
    leaf = mix(leaf, (0.13, 0.09, 0.05), sm(noise(P, 130, seed + 21), 0.62, 0.72) * 0.8)

    for mat, c_, sm_, h_ in ((0, cap, cg - dirt_spot * 0.2, ch), (1, stem, 0.16 - foot * 0.1, sh), (2, under, 0.12, uh),
                             (3, leaf, 0.14, mid * 2.0 + veins + (n2 - 0.5)), (4, white, 0.14, (n2 - 0.5) * 4)):
        m = part == mat
        col[m] = c_[m]
        height[m] = h_[m]
        smooth[m] = sm_[m] if isinstance(sm_, np.ndarray) else sm_
    return np.clip(col, 0, 1), np.clip(smooth, 0, 0.9), height


# ---------------------------------------------------------------- replaces le_items._bake_item
KIND = None


def _bake_item(name, ob, size, max_smooth=0.3, ao_strength=0.5):
    me = ob.data
    smart_uv(ob, angle=55, margin=0.008)
    tex, part = raster_attr(me)
    if KIND == "FlyAgaric":          # its builder numbers the materials differently: 1 stem+gills+ring, 2 warts
        part = np.where(part == 2, 4, part)
        part = np.where((part == 1) & (tex["rmax"] > tex["zmax"] * 0 + 0.028), 2, part)
    valid = part >= 0
    col, smooth, height = np.zeros((N, N, 3), np.float32), np.zeros((N, N), np.float32), np.zeros((N, N), np.float32)
    col[valid], smooth[valid], height[valid] = paint_shroom(KIND, {k: a[valid] for k, a in tex.items()}, part[valid], KIND == "FlyAgaric")
    dilate(valid, col, smooth, height)
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5 * 0.3
    gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5 * 0.3
    nm = np.dstack([-gx, -gy, np.ones_like(gx)])
    nm /= np.linalg.norm(nm, axis=2, keepdims=True)
    ci = write("F2_%s_col" % KIND, col, smooth); ci.alpha_mode = 'CHANNEL_PACKED'
    ni = write("F2_%s_nrm" % KIND, nm * 0.5 + 0.5, np.ones((N, N)), True)
    save_png(ci, "T_%s_BaseColor" % name)
    save_png(ni, "T_%s_Normal" % name)
    mat, nt, bsdf = node_mat("M_" + name)
    tc = nt.nodes.new('ShaderNodeTexImage'); tn = nt.nodes.new('ShaderNodeTexImage')
    tc.image, tn.image = ci, ni
    nt.links.new(tc.outputs['Color'], inp(bsdf, 'Base Color'))
    inv = nt.nodes.new('ShaderNodeInvert')
    nt.links.new(tc.outputs['Alpha'], inv.inputs[1])
    nt.links.new(inv.outputs[0], inp(bsdf, 'Roughness'))
    nmap = nt.nodes.new('ShaderNodeNormalMap')
    nt.links.new(tn.outputs['Color'], nmap.inputs['Color'])
    nt.links.new(nmap.outputs['Normal'], inp(bsdf, 'Normal'))
    me.materials.clear()
    me.materials.append(mat)


# ---------------------------------------------------------------- run
KINDS = [k for k in SPECIES]


def shot(objs, path):
    sc = bpy.context.scene
    stage(3.2, ground=False).rotation_euler = (math.radians(40), math.radians(-25), 0)
    for o in sc.collection.all_objects:
        if o.type == 'MESH':
            o.hide_render = o not in objs
            o.hide_set(False)
    item = objs[-1]
    pts = [Vector(c) for o in objs[:-1] if "Bloom" in o.name for c in o.bound_box]
    lo = Vector([min(p[i] for p in pts) for i in range(3)]); hi = Vector([max(p[i] for p in pts) for i in range(3)])
    ib = [Vector(c) for c in item.bound_box]
    iw = max(c.x for c in ib) - min(c.x for c in ib)
    item.rotation_euler = (0, 0, math.radians(145))          # show the underside of the picked one
    bpy.context.view_layer.update()
    ib = [item.matrix_world @ Vector(c) for c in item.bound_box]
    iw = max(c.x for c in ib) - min(c.x for c in ib)
    item.location = (hi.x + iw * 0.6 + 0.015 - (max(c.x for c in ib) + min(c.x for c in ib)) / 2, lo.y, 0)
    top = max(hi.z, max(c.z for c in ib))
    x0, x1 = lo.x, hi.x + iw + 0.03
    mid = Vector(((x0 + x1) / 2, (lo.y + hi.y) / 2, top / 2))
    cam = bpy.data.objects.get("F2Cam") or link(bpy.data.objects.new("F2Cam", bpy.data.cameras.new("F2Cam")))
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = max(x1 - x0, (top + (hi.y - lo.y) * 0.45) * 1.45) * 1.08
    el = math.radians(10)
    cam.location = mid + Vector((0, -math.cos(el), math.sin(el))) * 3
    cam.rotation_euler = (math.radians(90) - el, 0, 0)
    sc.camera = cam
    sc.view_settings.view_transform = 'Standard'
    sc.render.resolution_x, sc.render.resolution_y = 600, 440
    sc.cycles.samples = 16
    sc.render.image_settings.file_format = 'JPEG'
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    item.location = (0, 0, 0)
    item.rotation_euler = (0, 0, 0)


def build(kind, mode):
    global KIND, export_fbx, save_png
    KIND = kind
    reset_scene()
    if mode != "export":
        export_fbx, save_png = (lambda *a: None), (lambda *a: None)
    if kind == "FlyAgaric":
        build_fly_agaric()
    else:
        build_mushroom(kind)
    names = ["SM_Flower_%s_LOD0" % kind, "SM_Flower_%s_Bloom_LOD0" % kind, "SM_Item_Flower_%s" % kind]
    objs = [bpy.data.objects[n] for n in names]
    shot(objs, os.path.abspath("Tools/dev/gfx/shots/f2m_%s.jpg" % kind))
    print("DONE", kind, [tris(o) for o in objs], [round(x, 3) for o in objs[1:] for x in o.dimensions], flush=True)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    for k in a[1:]:
        build(k, a[0])
