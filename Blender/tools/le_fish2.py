"""The five river fish again: same mesh builder as le_fish.py, textures painted texel by texel (numpy).
  blender -b -Y --python Blender/tools/le_fish2.py -- look|export Salmon Trout ...
look = side renders only (Tools/dev/gfx/shots/f2_<Species>[_Cooked].jpg), export also writes FBX + textures."""
import os, sys, math
import bpy, bmesh
import numpy as np
from mathutils import Vector

__file__ = os.path.abspath(__file__)
_kit = os.path.join(os.path.dirname(__file__), "le_handmade.py")
_me, __file__ = __file__, _kit
exec(open(_kit, encoding="utf-8").read().rsplit('\nif __name__ == "__main__"', 1)[0])
if "fish_mesh" not in globals():
    exec(open(os.path.join(os.path.dirname(_kit), "le_fish.py"), encoding="utf-8").read())
__file__ = _me

N = 1024
BODY, DORSAL, ADIPOSE, ANAL, CAUDAL, PECT, PELV, EYE = range(8)

# ---------------------------------------------------------------- geometry
_point0 = Body.point


def _point(self, t, a):
    p = _point0(self, t, a)
    gt = self.sp["gill"]
    s = math.sin(a)
    edge = gt - 0.07 * min(1.0, s * s)
    if s < 0.75:        # the gill cover stands a little proud of the flank behind it
        d = t - edge
        p.x *= 1 + 0.07 * math.exp(-((d + 0.012) / 0.02) ** 2) - 0.035 * math.exp(-((d - 0.022) / 0.018) ** 2)
    return p


Body.point = _point


def mesh2(sp):
    sp = dict(sp)
    t, r, v = sp["eye"]; sp["eye"] = (t, r * 1.15, v)
    pe = sp["pectoral"]; sp["pectoral"] = (pe[0], pe[1], pe[2], pe[3] * 0.88, pe[4], pe[5])
    body = Body(sp)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    aux = bm.loops.layers.uv.new("AuxUV")
    kind = bm.faces.layers.int.new("kind")

    def tag(k, fn, *args):
        old = set(bm.faces)
        fn(bm, body, uv, aux, *args)
        for f in bm.faces:
            if f not in old:
                f[kind] = k

    tag(BODY, build_body)
    uid = 1.0
    for spec in sp["dorsal"]:
        tag(DORSAL, median_fin, spec, uid); uid += 3.0
    if sp["adipose"]:
        tag(ADIPOSE, median_fin, sp["adipose"], uid); uid += 3.0
    tag(ANAL, median_fin, sp["anal"], uid); uid += 3.0
    tag(CAUDAL, caudal_fin, sp["tail"], uid); uid += 3.0
    tag(PECT, paired_fin, sp["pectoral"], uid); uid += 3.0
    tag(PELV, paired_fin, sp["pelvic"], uid); uid += 3.0
    tag(EYE, eyes)
    if sp.get("barbel"):
        tag(BODY, barbel)
    return bm, sp


# ---------------------------------------------------------------- texel maps
def raster(me):
    me.calc_loop_triangles()
    uvs = np.array([d.uv for d in me.uv_layers["UVMap"].data])
    aux = np.array([d.uv for d in me.uv_layers["AuxUV"].data])
    kinds = [d.value for d in me.attributes["kind"].data]
    co = np.array([v.co for v in me.vertices])
    out = {k: np.zeros((N, N), np.float32) for k in ("u", "v", "y", "x", "z")}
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
        m = (a > -0.02) & (b > -0.02) & (c > -0.02)
        if not m.any():
            continue
        yy, xx = Y[m], X[m]
        w = np.stack([a[m], b[m], c[m]], 1)
        q = aux[list(t.loops)]
        out["u"][yy, xx], out["v"][yy, xx] = (w @ q[:, 0]), (w @ q[:, 1])
        P = w @ co[list(t.vertices)]
        out["x"][yy, xx], out["y"][yy, xx], out["z"][yy, xx] = P[:, 0], P[:, 1], P[:, 2]
        kind[yy, xx] = kinds[t.polygon_index]
    return out, kind


def dilate(valid, *arrs, n=8):
    valid = valid.copy()
    for _ in range(n):
        for ax, s in ((0, 1), (0, -1), (1, 1), (1, -1)):
            take = ~valid & np.roll(valid, s, ax)
            for a in arrs:
                a[take] = np.roll(a, s, ax)[take]
            valid |= take


# ---------------------------------------------------------------- noise and helpers
def _hash(i, j, k, seed):
    h = (i * 374761393 + j * 668265263 + k * 1274126177 + seed * 982451653) & 0xffffffff
    h = ((h ^ (h >> 13)) * 1103515245) & 0xffffffff
    return ((h ^ (h >> 16)) & 0xffff) / 65535.0


def noise(P, freq, seed=0, octaves=3):
    res, amp, tot = 0.0, 1.0, 0.0
    for o in range(octaves):
        q = P * freq * 2 ** o + 71.3
        i = np.floor(q).astype(np.int64)
        f = q - i
        f = f * f * (3 - 2 * f)
        acc = 0.0
        for dx in (0, 1):
            for dy in (0, 1):
                for dz in (0, 1):
                    w = (f[..., 0] if dx else 1 - f[..., 0]) * (f[..., 1] if dy else 1 - f[..., 1]) * (f[..., 2] if dz else 1 - f[..., 2])
                    acc = acc + w * _hash(i[..., 0] + dx, i[..., 1] + dy, i[..., 2] + dz, seed + o)
        res, tot, amp = res + acc * amp, tot + amp, amp * 0.55
    return res / tot


def sm(x, a, b):
    t = np.clip((x - a) / (b - a + 1e-12), 0, 1)
    return t * t * (3 - 2 * t)


def band(x, a, b, s=0.04):
    return sm(x, a - s, a) * (1 - sm(x, b, b + s))


def mix(col, c, f):
    f = np.clip(f, 0, 1)[..., None]
    return col * (1 - f) + np.asarray(c, np.float32) * f


def grad(v, stops):
    p = [s[0] for s in stops]
    return np.stack([np.interp(v, p, [s[1][k] for s in stops]) for k in range(3)], -1).astype(np.float32)


def spots(X, Y, cell, r, keep, seed, sx=1.0, jit=0.8, cross=0.0, ragged=0.25):
    """Jittered spots on the flat (X, Y) skin coordinates: (core, halo) masks."""
    core, halo = np.zeros_like(X), np.zeros_like(X)
    cx, cy = np.floor(X / (cell * sx)).astype(np.int64), np.floor(Y / cell).astype(np.int64)
    wob = noise(np.stack([X, Y, X * 0], -1), 1.6 / (cell * r), seed + 9, 2) - 0.5
    for i in (-1, 0, 1):
        for j in (-1, 0, 1):
            a, b = cx + i, cy + j
            z = a * 0 + seed
            px = (a + 0.5 + jit * (_hash(a, b, z, 1) - 0.5)) * cell * sx
            py = (b + 0.5 + jit * (_hash(a, b, z, 2) - 0.5)) * cell
            on = _hash(a, b, z, 3) < keep
            rr = cell * r * (0.65 + 0.7 * _hash(a, b, z, 4))
            dx, dy = (X - px) / sx, Y - py
            d = np.sqrt(dx * dx + dy * dy) / rr
            if cross:        # salmon: little x-shaped marks
                d = d * (1 + cross * np.abs(dx * dx - dy * dy) / (dx * dx + dy * dy + 1e-12) - cross * 0.5)
            d = d + wob * ragged * 2
            core = np.maximum(core, on * (1 - sm(d, 0.75, 1.1)))
            halo = np.maximum(halo, on * (1 - sm(d, 1.5, 2.3)))
    return core, halo


def scales(X, Y, lx, ly):
    """Overlapping scales in staggered rows: (rear edge line, dome height, per-scale random, radius 0..1)."""
    row0 = np.floor(Y / ly).astype(np.int64)
    best = np.full(X.shape, 1e9)
    d_best, rnd = np.ones_like(X), np.zeros_like(X)
    for j in (-1, 0, 1):
        row = row0 + j
        off = (row & 1) * 0.5
        col0 = np.floor(X / lx - off).astype(np.int64)
        for i in (-1, 0, 1):
            col = col0 + i
            px, py = (col + 0.5 + off) * lx, (row + 0.5) * ly
            d = np.sqrt(((X - px) / (lx * 0.95)) ** 2 + ((Y - py) / (ly * 0.82)) ** 2)
            win = (d < 1) & (px < best)          # the scale nearer the head lies on top
            best = np.where(win, px, best)
            d_best = np.where(win, d, d_best)
            rnd = np.where(win, _hash(col, row, col * 0, 7), rnd)
    edge = sm(d_best, 0.72, 0.97)
    return edge, d_best * 0.8 + edge * 0.2, rnd, d_best


# ---------------------------------------------------------------- species looks (sRGB 0..1)
def c(r, g, b):
    return (r / 255, g / 255, b / 255)


LOOK = {
    "Salmon": dict(
        ramp=[(0, c(226, 224, 214)), (0.24, c(214, 216, 212)), (0.45, c(164, 176, 182)), (0.6, c(122, 140, 150)),
              (0.72, c(78, 101, 114)), (0.86, c(40, 58, 70)), (1, c(26, 38, 46))],
        sheen=c(168, 156, 176), head=c(150, 160, 162), iris=c(190, 188, 160), n_row=34, scale=0.0064, scale_k=0.34, gloss=0.74,
        fin=(c(86, 94, 98), c(46, 52, 58))),
    "Trout": dict(
        ramp=[(0, c(206, 178, 108)), (0.2, c(224, 196, 120)), (0.4, c(190, 152, 72)), (0.58, c(154, 122, 56)),
              (0.72, c(100, 82, 40)), (0.86, c(58, 50, 26)), (1, c(36, 32, 18))],
        sheen=c(186, 150, 96), head=c(140, 112, 58), iris=c(196, 150, 60), n_row=36, scale=0.0048, scale_k=0.3, gloss=0.68,
        fin=(c(150, 118, 60), c(104, 82, 40))),
    "Grayling": dict(
        ramp=[(0, c(212, 205, 192)), (0.24, c(198, 193, 186)), (0.46, c(144, 138, 144)), (0.62, c(114, 112, 124)),
              (0.76, c(96, 98, 106)), (0.9, c(62, 68, 72)), (1, c(44, 48, 52))],
        sheen=c(150, 126, 160), head=c(138, 128, 108), iris=c(200, 164, 80), n_row=20, scale=0.0062, scale_k=0.55, gloss=0.66,
        fin=(c(104, 86, 92), c(90, 74, 88))),
    "Pike": dict(
        ramp=[(0, c(222, 212, 166)), (0.22, c(214, 204, 148)), (0.4, c(132, 140, 66)), (0.58, c(92, 108, 44)),
              (0.76, c(60, 76, 30)), (0.9, c(40, 52, 20)), (1, c(30, 38, 16))],
        sheen=c(160, 150, 80), head=c(84, 94, 40), iris=c(214, 180, 46), n_row=32, scale=0.0068, scale_k=0.26, gloss=0.66,
        fin=(c(172, 112, 52), c(150, 100, 48))),
    "Burbot": dict(
        ramp=[(0, c(186, 170, 122)), (0.22, c(180, 162, 108)), (0.42, c(142, 120, 62)), (0.65, c(112, 94, 48)),
              (0.85, c(84, 70, 36)), (1, c(64, 54, 30))],
        sheen=c(150, 130, 70), head=c(98, 82, 42), iris=c(150, 128, 58), n_row=60, scale=0.003, scale_k=0.1, gloss=0.72,
        fin=(c(122, 102, 52), c(78, 64, 32))),
}


def paint(key, sp, tex, kind, cooked):
    lk = LOOK[key]
    u, v = tex["u"].astype(float), tex["v"].astype(float)
    P = np.stack([tex["x"], tex["y"], tex["z"]], -1).astype(float)
    L = sp["L"]; Lb = L * (1 - sp["caudal"])
    Q = P / L                                   # size-free coordinates for noise
    col = np.zeros(u.shape + (3,), np.float32)
    smooth = np.full(u.shape, lk["gloss"], np.float32)
    height = np.zeros(u.shape, np.float32)

    # ---- body
    t = np.clip(u, 0, 1); vv = np.clip(v, 0, 1)
    ang = np.arcsin(np.clip(vv * 2 - 1, -1, 1))             # -pi/2 belly .. pi/2 back
    girth = curve_np(sp, t, Lb)
    S, G = t * Lb, ang * girth                              # flat skin coordinates in metres
    gt = sp["gill"]
    edge_t = gt - 0.07 * np.clip((vv * 2 - 1) ** 2, 0, 1)
    head = 1 - sm(t - edge_t, -0.004, 0.004)
    wav = noise(Q, 9, 3) - 0.5
    b = grad(vv + wav * 0.09, lk["ramp"])
    b = mix(b, lk["sheen"], band(vv + wav * 0.2, 0.45, 0.6, 0.14) * 0.35)
    b = b * (1 + (noise(Q, 28, 4) - 0.5)[..., None] * 0.16 + (noise(Q, 260, 5, 2) - 0.5)[..., None] * 0.1)
    h = np.zeros(u.shape)

    # scales: rows follow the body outline, so they get smaller toward the tail like real ones
    rows = ang / (math.pi / 2) * lk["n_row"] / 2
    edge, dome, rnd, _ = scales(S, rows * lk["scale"] * 0.8, lk["scale"], lk["scale"] * 0.8)
    sc = (1 - head) * (1 - sm(t, 0.985, 1.0) * 0.5) * (1 - 0.55 * sm(vv, 0.02, 0.18)[..., ] * 0 - 0.5 * (1 - sm(vv, 0.05, 0.3)))
    k = lk["scale_k"]
    b = b * (1 + ((rnd - 0.5) * 0.3 * k + (dome - 0.45) * 0.25 * k - edge * 0.55 * k) * sc)[..., None]
    silver = (rnd > 0.9) * band(vv, 0.25, 0.65, 0.1) * sc * (1 - edge)
    b = mix(b, (0.92, 0.93, 0.9), silver * 0.25 * (1.0 if key in ("Salmon", "Grayling") else 0.3))
    h += (dome * 0.9 - edge * 0.5) * sc * (0.35 + k)

    # species markings
    if key == "Salmon":
        core, _ = spots(S, G, 0.024, 0.21, 0.6, 11, cross=0.9)
        b = mix(b, c(14, 18, 22), core * sm(vv, 0.6, 0.66) * (1 - head) * (1 - sm(t, 0.75, 0.95)) * 0.95)
        core, _ = spots(S, G, 0.028, 0.14, 0.3, 12)
        b = mix(b, c(16, 18, 22), core * head * band(vv, 0.5, 0.68) * sm(t, 0.1, 0.13))
        b = mix(b, c(170, 120, 122), band(vv + wav * 0.1, 0.47, 0.5, 0.08) * 0.16 * (1 - head))
    elif key == "Trout":
        core, halo = spots(S, G, 0.0125, 0.24, 0.55, 21)
        reg = sm(vv + wav * 0.2, 0.46, 0.56)
        b = mix(b, c(214, 190, 130), halo * reg * 0.22)
        b = mix(b, c(28, 20, 12), core * reg * 0.9)
        core, halo = spots(S, G, 0.022, 0.14, 0.6, 22)
        reg = band(vv, 0.38, 0.62, 0.05) * sm(t, gt, gt + 0.05)
        b = mix(b, c(230, 212, 160), halo * reg * 0.55)
        b = mix(b, c(158, 56, 26), core * reg * 0.85)
        core, halo = spots(S, G, 0.014, 0.25, 0.4, 23)
        b = mix(b, c(32, 24, 14), core * head * sm(vv, 0.5, 0.62) * sm(t, 0.12, 0.15))
    elif key == "Grayling":
        stripe = 0.5 + 0.5 * np.cos(2 * math.pi * rows)
        b = mix(b, c(78, 72, 90), (1 - sm(stripe, 0.0, 0.45)) * band(vv, 0.28, 0.72, 0.08) * (1 - head) * 0.3)
        core, _ = spots(S, G, 0.014, 0.2, 0.45, 31)
        b = mix(b, c(20, 16, 20), core * band(vv, 0.45, 0.74, 0.06) * band(t, gt + 0.02, 0.48, 0.08))
    elif key == "Pike":
        warp = (noise(Q, 22, 41) - 0.5) * 0.03
        core, _ = spots(S + warp * 0.5, G + 0.25 * S + warp, 0.028, 0.34, 0.9, 42, sx=0.85, jit=0.75, ragged=0.45)
        core2, _ = spots(S, G, 0.014, 0.25, 0.5, 43, sx=1.3, ragged=0.5)
        bars = sm(np.sin(S / 0.048 * 2 * math.pi + (noise(Q, 14, 44) - 0.5) * 7 + G * 40), 0.1, 0.8)
        reg = band(vv, 0.3, 0.84, 0.1) * (1 - head)
        b = mix(b, c(38, 50, 18), (1 - bars) * reg * 0.3)
        b = mix(b, c(200, 204, 128), np.maximum(core * (0.45 + 0.55 * bars), core2 * 0.6) * reg * (0.65 + 0.35 * noise(Q, 120, 45)))
        # pale streaks on the cheek and the dark tear stripe under the eye
        st = sm(noise(Q * np.array([1.0, 0.45, 2.2]), 55, 46), 0.55, 0.66)
        b = mix(b, c(190, 186, 110), st * head * band(vv, 0.3, 0.66, 0.1) * 0.7)
        et = sp["eye"][0]
        b = mix(b, c(24, 28, 10), (1 - sm(np.abs(t - et - (0.66 - vv) * 0.12), 0.006, 0.016)) * band(vv, 0.3, 0.62, 0.05) * 0.8)
    else:
        w = np.stack([noise(Q, 10, 51), noise(Q, 10, 52), noise(Q, 10, 53)], -1)
        m1 = noise(Q * np.array([1.0, 0.75, 1.0]) + w * 0.14, 17, 54, 4)
        net = sm(np.abs(m1 - 0.5), 0.015, 0.085)             # dark winding network
        blot = sm(noise(Q + w * 0.1, 11, 55), 0.45, 0.62)
        reg = sm(vv + wav * 0.2, 0.22, 0.45)
        b = mix(b, c(44, 34, 16), ((1 - net) * 0.6 + blot * 0.7) * reg)
        b = mix(b, c(188, 166, 98), sm(noise(Q, 45, 56), 0.6, 0.72) * reg * 0.4)

    # lateral line: a raised pore on each scale
    llv = 0.55 + 0.1 * np.exp(-((t - gt) / 0.14) ** 2)
    dll = np.abs(G - np.arcsin(llv * 2 - 1) * girth)
    pore = sm(np.cos(2 * math.pi * S / lk["scale"]), -0.2, 0.7)
    ll = (1 - sm(dll, L * 0.0016, L * 0.0034)) * (1 - head) * (1 - sm(t, 0.96, 1.0))
    b = mix(b, c(60, 56, 44), ll * 0.22)
    b = mix(b, c(214, 206, 176), ll * pore * 0.3)
    h += ll * (0.3 + pore * 0.5)

    # head: smooth plates, gill cover, preopercle, mouth, jaw, nostril
    hb = mix(b, lk["head"], band(vv, 0.28, 0.7, 0.15) * 0.4)
    hb = hb * (1 + (noise(Q, 70, 6) - 0.5)[..., None] * 0.18)
    b = np.where(head[..., None] > 0.5, hb, b)
    gv = band(vv, 0.08, 0.86, 0.06)
    d = (t - edge_t) * Lb / L
    fold = (1 - sm(np.abs(d), 0.0015, 0.0055)) * gv
    b = mix(b, c(34, 28, 22), fold * 0.65)
    if not cooked:
        b = mix(b, c(150, 60, 52), band(d, 0.004, 0.008, 0.003) * band(vv, 0.1, 0.55, 0.1) * 0.3)
    b = mix(b, (1, 1, 1), band(d, -0.016, -0.007, 0.006) * band(vv, 0.2, 0.7, 0.15) * 0.14)
    h += head * gv * (1 - sm(d, -0.004, 0.002)) * 3.0 * (1 - sm(-d, 0.03, 0.09))
    pre = t - (gt * 0.76 - 0.05 * (vv * 2 - 1) ** 2)
    pf = (1 - sm(np.abs(pre) * Lb / L, 0.001, 0.0045)) * band(vv, 0.18, 0.72, 0.08)
    b = mix(b, c(44, 38, 30), pf * 0.35)
    h -= pf * 1.2
    h += head * (noise(Q * np.array([3.0, 1.0, 1.0]), 60, 8) - 0.5) * 0.7
    mt, mv = sp["mouth"]
    mline = mv + 0.035 - 0.11 * (t / mt) ** 1.3
    mouth = (1 - sm(np.abs(vv - mline), 0.008, 0.022)) * (1 - sm(t, mt * 0.92, mt * 1.05))
    jaw = (1 - sm(np.abs(vv - mline - 0.055 * np.clip(t / mt, 0, 1)), 0.008, 0.02)) * band(t, mt * 0.3, mt * 1.05, 0.01)
    lip = (1 - sm(np.abs(vv - mline + 0.04), 0.01, 0.03)) * (1 - sm(t, mt * 0.85, mt))
    b = mix(b, (0.93, 0.9, 0.82), lip * 0.18)
    b = mix(b, c(26, 18, 12), np.maximum(mouth * 0.92, jaw * 0.45))
    h += -mouth * 3.0 - jaw * 1.0 + lip * 1.0
    et, er, ev = sp["eye"]
    nos = np.hypot((t - et * 0.5) * Lb, (vv - ev - 0.03) * girth * 1.6) / (L * 0.0042)
    b = mix(b, c(20, 16, 12), 1 - sm(nos, 0.7, 1.2))
    h -= (1 - sm(nos, 0.7, 1.4)) * 2.0
    er_m = er * Lb
    ed = np.hypot((t - et) * Lb, (np.arcsin(vv * 2 - 1) - math.asin(ev * 2 - 1)) * girth) / er_m
    b = mix(b, c(30, 28, 22), band(ed, 0.9, 1.15, 0.15) * 0.55)
    b = mix(b, (0.85, 0.82, 0.68), band(ed, 1.3, 1.45, 0.2) * 0.18)
    body = kind == BODY
    col[body] = b[body]
    height[body] = h[body]
    sbody = lk["gloss"] - 0.08 * sm(vv, 0.75, 0.95) + head * 0.03 - edge * sc * 0.12
    smooth[body] = sbody[body]

    # ---- fins: rays branch toward the tip, thin membrane between them
    r = u * 10.0
    fv = np.clip(v, 0, 1)
    branch = np.where(fv > 0.55, 2.0, 1.0)
    dray = np.abs((r * branch + 0.5) % 1.0 - 0.5) / branch
    ray = 1 - sm(dray, 0.05 + 0.09 * (1 - fv), 0.13 + 0.1 * (1 - fv))
    joint = sm(np.cos(fv * 2 * math.pi * 13), 0.75, 0.98)
    fin_all = (kind >= DORSAL) & (kind <= PELV)
    base, tip = lk["fin"]
    f = grad(fv, [(0, base), (1, tip)])
    f = mix(f, lk["ramp"][4][1], (kind == DORSAL) * (1 - sm(fv, 0.0, 0.35)) * 0.6)
    pale = np.isin(kind, (PECT, PELV, ANAL))
    f = mix(f, lk["ramp"][1][1], pale * 0.3)
    f = f * (1 + (noise(Q, 90, 61) - 0.5)[..., None] * 0.22)
    f = mix(f, f * 0.55, ray * 0.6)
    f = mix(f, (0.8, 0.76, 0.62), joint * ray * 0.16)
    f = mix(f, (1, 1, 1), (1 - ray) * sm(fv, 0.3, 0.9) * 0.1)
    R = r * 0.0075
    D = fv * 0.07
    if key == "Salmon":
        core, _ = spots(R, D, 0.012, 0.22, 0.5, 71)
        f = mix(f, c(18, 20, 24), core * (kind == DORSAL) * (1 - sm(fv, 0.4, 0.6)))
    elif key == "Trout":
        core, _ = spots(R, D, 0.013, 0.26, 0.65, 72)
        f = mix(f, c(36, 24, 12), core * np.isin(kind, (DORSAL, CAUDAL)) * (1 - sm(fv, 0.55, 0.8)))
        f = mix(f, c(186, 74, 30), (kind == ADIPOSE) * sm(fv, 0.45, 0.85))
        lead = np.isin(kind, (ANAL, PELV)) * (1 - sm(r % 10, 1.0, 1.6))
        f = mix(f, c(236, 228, 196), (kind == ANAL) * (1 - sm(np.abs(r - np.floor(r.min() + 1)), 0, 1)) * 0 + lead * 0)
    elif key == "Grayling":
        dorsal = kind == DORSAL
        row = np.floor(fv * 5.0)
        dots = (1 - sm(np.hypot(((r + row * 0.5) % 2.0 - 1.0) * 0.62, (fv * 5.0) % 1.0 - 0.5), 0.26, 0.42))
        f = mix(f, c(78, 62, 92), dorsal * band(fv, 0.15, 0.85, 0.15) * 0.35)
        f = mix(f, c(150, 58, 54), dots * dorsal * band(fv, 0.45, 0.95, 0.08) * 0.6)
        f = mix(f, c(40, 22, 40), dots * dorsal * band(fv, 0.05, 0.45, 0.08) * 0.8)
        f = mix(f, c(150, 78, 64), dorsal * sm(fv, 0.9, 0.96) * 0.7)
        stripe = sm(np.sin(fv * 26 + r * 0.7), 0.2, 0.8)
        f = mix(f, c(60, 40, 76), np.isin(kind, (PELV, CAUDAL)) * stripe * 0.45)
    elif key == "Pike":
        bars = sm(np.sin(fv * 24 + (noise(Q, 40, 73) - 0.5) * 9), 0.15, 0.75)
        f = mix(f, c(40, 30, 14), bars * np.isin(kind, (DORSAL, ANAL, CAUDAL)) * sm(fv, 0.05, 0.3) * 0.8)
        core, _ = spots(R, D, 0.015, 0.3, 0.5, 74, ragged=0.5)
        f = mix(f, c(44, 32, 14), core * np.isin(kind, (DORSAL, ANAL, CAUDAL)) * 0.7)
    else:
        m1 = noise(Q * np.array([1.0, 0.75, 1.0]), 26, 75, 3)
        f = mix(f, c(40, 30, 14), (1 - sm(np.abs(m1 - 0.5), 0.02, 0.09)) * 0.65)
        f = mix(f, c(34, 26, 14), sm(fv, 0.78, 0.92) * 0.7)
    f = mix(f, f * 0.7, sm(fv, 0.92, 1.0) * (1 - ray))
    f = mix(f, f * 0.6, (1 - sm(fv, 0.0, 0.08)) * 0.6)
    col[fin_all] = f[fin_all]
    height[fin_all] = (ray * (2.2 - 1.4 * fv) + joint * ray * 0.4)[fin_all]
    smooth[fin_all] = (lk["gloss"] - 0.14 + (1 - ray) * 0.08)[fin_all]

    # ---- eyes: pupil, iris with flecks, metallic ring, socket
    e = kind == EYE
    du, dv = u - 0.5, v - 0.5
    d = np.hypot(du, dv)
    iris = np.array(lk["iris"], np.float32)
    ir = grad(d, [(0, iris * 1.15), (0.22, iris * 1.1), (0.34, iris * 0.6), (0.5, iris * 0.4)])
    ir = ir * (1 + (noise(Q, 900, 81, 2) - 0.5)[..., None] * 0.5)
    ir = mix(ir, iris * 0.35, sm(dv, 0.08, 0.3) * 0.7)
    ir = mix(ir, c(236, 214, 130), band(d, 0.19, 0.2, 0.012) * 0.8)
    ec = mix(ir, c(6, 6, 8), 1 - sm(np.hypot(du * 0.92, dv), 0.175, 0.19))
    ec = mix(ec, c(20, 18, 14), band(d, 0.345, 0.385, 0.012))
    ec = mix(ec, mix(np.zeros(u.shape + (3,)) + np.array(lk["head"]), c(20, 20, 16), 0.35), sm(d, 0.39, 0.41))
    if cooked:
        ec = grad(d, [(0, c(232, 228, 214)), (0.19, c(222, 216, 200)), (0.24, c(160, 140, 100)), (0.36, c(96, 66, 36)), (0.5, c(80, 52, 28))])
    col[e] = ec[e]
    height[e] = 0
    smooth[e] = 0.45 if cooked else np.where(d < 0.4, 0.93, lk["gloss"])[e]

    if cooked:
        sd = list(LOOK).index(key) * 10               # no two species roast alike
        lum = col @ np.array([0.3, 0.55, 0.15], np.float32)
        roast = grad(vv + wav * 0.25, [(0, c(190, 148, 86)), (0.35, c(166, 110, 52)), (0.65, c(122, 76, 34)), (1, c(78, 48, 24))])
        roast[fin_all] = grad(fv, [(0, c(104, 66, 30)), (0.55, c(70, 42, 20)), (1, c(32, 20, 12))])[fin_all]
        roast = roast * np.clip(0.45 + lum * 1.0, 0.55, 1.25)[..., None]      # the markings still show through
        roast = roast * (1 + (noise(Q, 45, 91 + sd) - 0.5)[..., None] * 0.35 + (noise(Q, 170, 98 + sd, 2) - 0.5)[..., None] * 0.25)
        # char: fine speckled scorching, heavier along slanted lines where the skin touched the hot stick grid
        line = sm(np.sin((S + G * 0.6) / (L * 0.1) * 2 * math.pi), 0.55, 1.0) * (1 - head)
        ch = noise(Q, 34, 92 + sd, 4) + 0.09 * line + 0.05 * (noise(Q, 7, 99 + sd) - 0.5) * 4
        char = sm(ch, 0.6, 0.72) * (~e)
        roast = mix(roast, c(76, 38, 14), sm(ch, 0.5, 0.64) * 0.55)
        roast = mix(roast, c(32, 22, 14), char * (0.6 + 0.35 * noise(Q, 160, 93 + sd)))
        blister = sm(noise(Q, 95, 94 + sd, 2), 0.64, 0.76) * (~e)
        roast = mix(roast, c(208, 158, 88), blister * (1 - char) * 0.3)
        split = 1 - sm(np.abs(noise(Q * np.array([1.0, 2.6, 1.0]), 16, 95 + sd, 3) - 0.5), 0.003, 0.014)
        split = split * sm(noise(Q, 11, 96 + sd), 0.6, 0.72) * body * (1 - head)
        roast = mix(roast, c(206, 168, 116), split * 0.45)
        col[~e] = roast[~e]
        col[e] = col[e] * 0.82
        height = np.where(e, 0, height * 0.7 + blister * 1.8 + (noise(Q, 120, 97) - 0.5) * 1.6 - split * 2.0 - char * 0.6).astype(np.float32)
        smooth = np.where(e, smooth, 0.46 - char * 0.26 + blister * 0.06).astype(np.float32)
    return np.clip(col, 0, 1), np.clip(smooth, 0, 0.95), height


def curve_np(sp, t, Lb):
    """Half height of the body at t, metres (the radius the scale rows wrap around)."""
    ts = np.linspace(0, 1, 201)
    hh = np.array([max(0.0015, (curve(sp["top"], x) - curve(sp["bot"], x)) * Lb / 2) for x in ts])
    return np.interp(t, ts, hh)


def write(name, rgb, alpha, non_color=False):
    img = new_image(name, N, alpha=True, non_color=non_color)
    img.pixels.foreach_set(np.dstack([rgb, alpha]).astype(np.float32).ravel())
    return img


def side_shot(ob, L, path):
    sc = bpy.context.scene
    stage(5.0, ground=False).rotation_euler = (math.radians(45), math.radians(25), math.radians(60))
    hide_except(ob)
    sc.view_settings.view_transform = 'Standard'
    cam = bpy.data.objects.get("F2Cam") or link(bpy.data.objects.new("F2Cam", bpy.data.cameras.new("F2Cam")))
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = L * 1.04
    cam.location = (3, 0, 0.012 * L); cam.rotation_euler = (math.radians(90), 0, math.radians(90))
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 1100, 440
    sc.cycles.samples = 24
    sc.render.image_settings.file_format = 'JPEG'
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def build(key, mode):
    reset_scene()
    name = "SM_Fish_" + key
    bm, sp = mesh2(SPECIES[key])
    ob = mesh_object(name, bm, collection("Fish"))
    ob.data.uv_layers.active_index = 0
    ob.data.uv_layers["UVMap"].active_render = True
    shade_smooth(ob)
    smart_uv(ob, angle=60, margin=0.006)
    tex, kind = raster(ob.data)
    valid = kind >= 0
    shots = os.path.abspath("Tools/dev/gfx/shots")
    maps = {}
    for cooked in (False, True):
        tag = "_Cooked" if cooked else ""
        # paint only the covered texels, then spread them back over the sheet
        painted = paint(key, sp, {k: a[valid] for k, a in tex.items()}, kind[valid], cooked)
        col, smooth, height = np.zeros((N, N, 3), np.float32), np.zeros((N, N), np.float32), np.zeros((N, N), np.float32)
        col[valid], smooth[valid], height[valid] = painted
        dilate(valid, col, smooth, height)
        gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5 * 0.42
        gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5 * 0.42
        nm = np.dstack([-gx, -gy, np.ones_like(gx)])
        nm /= np.linalg.norm(nm, axis=2, keepdims=True)
        maps[cooked] = (write("F2_%s%s_col" % (key, tag), col, smooth),
                        write("F2_%s%s_nrm" % (key, tag), nm * 0.5 + 0.5, np.ones((N, N)), True))
    ob.data.uv_layers.remove(ob.data.uv_layers["AuxUV"])
    ob.data.attributes.remove(ob.data.attributes["kind"])
    mat, nt, bsdf = node_mat("M_Fish_" + key)
    ob.data.materials.clear(); ob.data.materials.append(mat)
    for p in ob.data.polygons:
        p.material_index = 0
    tc = nt.nodes.new('ShaderNodeTexImage'); tn = nt.nodes.new('ShaderNodeTexImage')
    nt.links.new(tc.outputs['Color'], inp(bsdf, 'Base Color'))
    inv = nt.nodes.new('ShaderNodeInvert')
    nt.links.new(tc.outputs['Alpha'], inv.inputs[1])
    nt.links.new(inv.outputs[0], inp(bsdf, 'Roughness'))
    nmap = nt.nodes.new('ShaderNodeNormalMap')
    nt.links.new(tn.outputs['Color'], nmap.inputs['Color'])
    nt.links.new(nmap.outputs['Normal'], inp(bsdf, 'Normal'))
    if mode == "export":
        export_fbx([ob], "Animals/%s.fbx" % name)
    for cooked in (False, True):
        tag = "_Cooked" if cooked else ""
        col, nrm = maps[cooked]
        col.alpha_mode = 'CHANNEL_PACKED'
        if mode == "export":
            save_png(col, "T_Fish_%s%s_BaseColor" % (key, tag))
            save_png(nrm, "T_Fish_%s%s_Normal" % (key, tag))
        tc.image, tn.image = col, nrm
        side_shot(ob, sp["L"], os.path.join(shots, "f2_%s%s.jpg" % (key, tag)))
    cs = np.array([v.co for v in ob.data.vertices])
    assert abs(cs[:, 1].max() - cs[:, 1].min() - sp["L"]) < 0.06 * sp["L"], "length changed"
    assert len(ob.data.uv_layers) == 1 and len(ob.data.materials) == 1
    print("DONE", key, tris(ob), cs.min(0).round(3).tolist(), cs.max(0).round(3).tolist(), flush=True)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    for k in a[1:]:
        build(k, a[0])
