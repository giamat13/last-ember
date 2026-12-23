"""Twigs of the fruit shrubs, fruit trees, bilberry and hazel, put together out of photographed leaves (ambientCG LeafSet009 and LeafSet014, CC0).

python -I Tools/make_leaf_textures.py <folder with LeafSet009 and LeafSet014> Assets/_Game/Art/Textures/Plants [names]
T_Foliage_<name>_Color / _Shape, as in make_twig_textures.py. Left and right half = two twigs growing up from the middle of the
lower edge: the layout of the leaf cards of Blender/tools/le_fruit.py and le_props.py.
"""
import math
import os
import runpy
import sys
import numpy as np
from PIL import Image, ImageFilter

source, target = sys.argv[1:3]
only = sys.argv[3:]
W, H, SS = 512, 1024, 2                     # one twig, and how much bigger it is drawn


def leaves(name):
    """Every leaf of a photo, upright: colour (linear, mean 1), relief, coverage, where its stalk begins."""
    f = f"{source}/{name}/{name}_1K-JPG_"
    c, n = (np.asarray(Image.open(f + k).convert("RGB"), np.float32) / 255 for k in ("Color.jpg", "NormalGL.jpg"))
    a = np.asarray(Image.open(f + "Opacity.jpg").convert("L"), np.float32) / 255
    found = []
    rows, cols = 2, 3
    h, w = a.shape[0] // rows, a.shape[1] // cols
    for r in range(rows):
        for q in range(cols):
            cut = (slice(r * h, r * h + h), slice(q * w, q * w + w))
            m = a[cut] > 0.5
            ys, xs = np.where(m)
            box = (slice(ys.min(), ys.max() + 1), slice(xs.min(), xs.max() + 1))
            col, mask = c[cut][box] ** 2.2, a[cut][box]
            # the photo is darker towards the edges of a leaf, which would look like a drawn outline
            blur = lambda q: np.asarray(Image.fromarray((np.clip(q, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(9)), np.float32) / 255
            mask = np.asarray(Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(5)), np.float32) / 255
            grey = col.mean(2)
            around = blur(grey * 2 * mask) / np.maximum(blur(mask), 0.02)
            col = col / np.maximum(around, 0.05)[..., None] ** 0.75
            col = col / col[mask > 0.5].mean(0)
            wide = (mask > 0.5).sum(1)
            blade = np.where(wide > 0.2 * wide.max())[0].max()              # below this only the stalk
            foot = np.where(mask[min(blade + 2, len(mask) - 1)] > 0.5)[0]
            found.append((col, n[cut][box], mask, blade, foot.mean() if len(foot) else mask.shape[1] / 2))
    return found


class Twig:
    def __init__(self, seed):
        self.rng = np.random.default_rng(seed)
        s = (H * SS, W * SS)
        self.c, self.n, self.leaf, self.a = np.zeros(s + (3,), np.float32), np.full(s + (3,), 0.5, np.float32), np.zeros(s, np.float32), np.zeros(s, np.float32)

    def paste(self, box, c, n, a, leaf, shade):
        x0, y0 = box
        h, w = a.shape
        X0, Y0, X1, Y1 = max(x0, 0), max(y0, 0), min(x0 + w, W * SS), min(y0 + h, H * SS)
        if X1 <= X0 or Y1 <= Y0:
            return
        s, d = (slice(Y0 - y0, Y1 - y0), slice(X0 - x0, X1 - x0)), (slice(Y0, Y1), slice(X0, X1))
        k = a[s][..., None]
        if shade is not None:                                              # what lies above keeps light from what lies below
            self.c[d] *= 1 - shade[s][..., None]
        self.c[d] = self.c[d] * (1 - k) + c[s] * k
        self.n[d] = self.n[d] * (1 - k) + n[s] * k
        self.leaf[d] = np.where(a[s] > 0.5, leaf, self.leaf[d])
        self.a[d] = np.maximum(self.a[d], a[s])

    def stem(self, points, r0, r1, colour):
        """A round, slightly crooked stem through points (px of the finished picture, y down)."""
        p = np.array(points, np.float32) * SS
        lo, hi = np.floor(p.min(0) - r0 * SS - 2).astype(int), np.ceil(p.max(0) + r0 * SS + 2).astype(int)
        yy, xx = np.mgrid[lo[1]:hi[1], lo[0]:hi[0]]
        best, side, rad = np.full(xx.shape, 1e9), np.zeros(xx.shape), np.ones(xx.shape)
        for i in range(len(p) - 1):
            d = p[i + 1] - p[i]; L = max(np.hypot(*d), 1e-3); d = d / L
            t = np.clip((xx - p[i][0]) * d[0] + (yy - p[i][1]) * d[1], 0, L)
            ox, oy = xx - p[i][0] - d[0] * t, yy - p[i][1] - d[1] * t
            dist = np.hypot(ox, oy); near = dist < best
            best = np.where(near, dist, best); side = np.where(near, ox * -d[1] + oy * d[0], side)
            rad = np.where(near, (r0 + (r1 - r0) * (i + t / L) / (len(p) - 1)) * SS, rad)
        a = np.clip(rad - best + 0.5, 0, 1).astype(np.float32)
        q = np.clip(side / rad, -1, 1)
        spots = self.rng.uniform(0.8, 1.2, (a.shape[0] // 6 + 1, a.shape[1] // 6 + 1)).repeat(6, 0).repeat(6, 1)[:a.shape[0], :a.shape[1]]
        c = np.array(colour, np.float32) * ((0.55 + 0.6 * np.sqrt(1 - q * q)) * spots)[..., None]
        n = np.dstack((0.5 - 0.35 * q, np.full(a.shape, 0.5), np.sqrt(1 - q * q) * 0.5 + 0.5)).astype(np.float32)
        self.paste((lo[0], lo[1]), c.astype(np.float32), n, a, 0.0, None)

    def put(self, picture, x, y, angle, size, colour, narrow=1.0):
        """A leaf growing from x, y: angle from straight up (clockwise), size = length in px. It is turned a little out of the picture."""
        rng = self.rng
        c, n, a, blade, foot = picture
        turn, dip = rng.uniform(0.62, 1.0), rng.uniform(0.78, 1.0)         # seen from the side: narrower, or shorter
        s = size * SS / blade
        w, h = max(int(a.shape[1] * s * turn * narrow), 3), max(int(blade * s * dip), 3)
        if rng.random() < 0.5:                                             # no two alike
            c, a, foot = c[:, ::-1], a[:, ::-1], a.shape[1] - 1 - foot
            n = n[:, ::-1] * (-1, 1, 1) + (1, 0, 0)
        c, n, a = c[:blade], n[:blade].astype(np.float32), a[:blade]
        u = np.linspace(-1, 1, a.shape[1])[None, :] * np.ones((a.shape[0], 1))
        v = np.linspace(1, 0, a.shape[0])[:, None] * np.ones((1, a.shape[1]))
        fold, curl, lean = rng.uniform(0.05, 0.4), rng.uniform(-0.2, 0.5), rng.uniform(-0.3, 0.3)
        slope = np.dstack(((n[..., 0] * 2 - 1) * 1.2 - np.tanh(u * 6) * fold + lean, (n[..., 1] * 2 - 1) * 1.2 + (v - 0.4) * curl))
        light = 1 - 0.28 * np.exp(-(u / 0.10) ** 2) * fold - 0.18 * (1 - v)  # darker in the fold and near the twig
        tone = np.array(colour) * rng.uniform(0.72, 1.28) * (1 + rng.uniform(-0.12, 0.12) * np.array((1.0, 0.0, -0.6)))
        c = (c ** 1.15 * tone * light[..., None]).astype(np.float32)
        r = math.radians(angle); cs, sn = math.cos(r), math.sin(r)
        size2 = int(math.hypot(w, h) * 2) + 4
        mid = size2 / 2
        fx, fy = foot / a.shape[1] * w, h
        # picture point -> leaf point
        m = (cs * a.shape[1] / w, sn * a.shape[1] / w, 0, -sn * a.shape[0] / h, cs * a.shape[0] / h, 0)
        ox = fx - (cs * mid + sn * mid); oy = fy - (-sn * mid + cs * mid)
        m = (m[0], m[1], ox * a.shape[1] / w, m[3], m[4], oy * a.shape[0] / h)
        def go(q):
            return np.asarray(Image.fromarray(q.astype(np.float32)).transform((size2, size2), Image.AFFINE, m, Image.BILINEAR), np.float32)
        A = go(a)
        over = np.maximum(A, 1e-3)[..., None]
        C = np.dstack([go(c[..., i] * a) for i in range(3)]) / over
        S = np.dstack([go(slope[..., i] * a) for i in range(2)]) / over
        nx, ny = S[..., 0] * cs + S[..., 1] * sn, S[..., 1] * cs - S[..., 0] * sn
        z = 1 / np.sqrt(1 + nx * nx + ny * ny)
        N = np.dstack((nx * z, ny * z, z)) * 0.5 + 0.5
        dark = np.asarray(Image.fromarray((np.clip(A, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(float(size * SS * 0.05))), np.float32) / 255
        dark = np.roll(dark, (int(size * SS * 0.04), int(size * SS * 0.02)), (0, 1)) * 0.45
        self.paste((int(x * SS - mid), int(y * SS - mid)), C, N.astype(np.float32), A, rng.uniform(0.28, 1.0), dark)

    def small(self):
        f = lambda q: q.reshape(H, SS, W, SS, -1).mean((1, 3))
        k = f(self.a); over = np.maximum(k, 1e-4)
        return f(self.c * self.a[..., None]) / over, f(self.n * self.a[..., None]) / over, self.leaf[::SS, ::SS], k[..., 0]


def way(points, t):
    """Point and direction (degrees from straight up) at t 0..1 along a line."""
    p = np.array(points, float); i = min(int(t * (len(p) - 1)), len(p) - 2); f = t * (len(p) - 1) - i
    d = p[i + 1] - p[i]
    return p[i] + d * f, math.degrees(math.atan2(d[0], -d[1]))


def grow(rng, x, y, angle, length, bends=5, crook=7.0):
    pts = [(x, y)]
    for i in range(bends):
        angle += rng.uniform(-crook, crook)
        x += math.sin(math.radians(angle)) * length / bends; y -= math.cos(math.radians(angle)) * length / bends
        pts.append((x, y))
    return pts


def upright(pts):
    """The main shoot may wind but has to end above its foot, or the twig leaves its card."""
    off = (pts[-1][0] - W / 2) * 0.8
    return [(x - off * i / (len(pts) - 1), y) for i, (x, y) in enumerate(pts)]


def simple(k, seed):
    """Leaves one by one along a shoot and its side shoots (apple, pear, cherry, sloe, bilberry, hazel)."""
    t = Twig(seed); rng = t.rng
    main = upright(grow(rng, W / 2, H - 6, rng.uniform(-3, 3), H * 0.90 - k["leaf"][1] * 0.8))
    shoots = [(main, k["wood"], 1.0)]
    for i in range(k["side"]):
        f = 0.08 + 0.78 * (i + rng.uniform(0.2, 0.8)) / k["side"]
        (x, y), a = way(main, f)
        shoots.append((grow(rng, x, y, a + (1 if i % 2 else -1) * rng.uniform(32, 58), W * rng.uniform(0.30, 0.46) * (1.05 - 0.45 * f), 3), k["wood"] * 0.55, 0.9))
    work = []
    for pts, r, scale in reversed(shoots):
        t.stem(pts, r, r * 0.35, k["bark"])
        length = sum(math.dist(a, b) for a, b in zip(pts, pts[1:]))
        n = max(int(length / k["step"]), 2)
        for j in range(n):
            f = min((j + rng.uniform(0.3, 0.9)) / n, 1.0) if j < n - 1 else 1.0
            (x, y), a = way(pts, min(f, 0.999))
            for q in range(rng.integers(*k["bunch"]) if j < n - 1 else 1):
                turn = 0 if j == n - 1 else (1 if (j + q) % 2 else -1) * rng.uniform(30, 80)
                work.append((rng.random(), x, y, a + turn, rng.uniform(*k["leaf"]) * scale * (1 - 0.2 * f)))
    for _, x, y, a, size in sorted(work):
        x2, y2 = x + math.sin(math.radians(a)) * size * k["stalk"], y - math.cos(math.radians(a)) * size * k["stalk"]
        if k["stalk"] > 0.05:
            t.stem([(x, y), (x2, y2)], 1.1, 0.8, k["green"])
        t.put(PHOTOS[k["photo"]][rng.integers(6)], x2, y2, a + rng.uniform(-14, 14), size, k["tone"], k["narrow"])
    return t


def compound(k, seed):
    """Leaves of several leaflets (rowan, raspberry, blackberry, strawberry) along a cane; strawberry: a single one on its stalk."""
    t = Twig(seed); rng = t.rng
    one = k["count"] == 1
    main = upright(grow(rng, W / 2, H - 6, rng.uniform(-2, 2), H * (0.62 if one else 0.90) - (0 if one else k["rib"] + k["leaf"][1] * 0.5), 6, 5 if one else 9))
    t.stem(main, k["wood"], k["wood"] * (0.8 if one else 0.45), k["bark"])
    order = list(range(k["count"]))
    for i in rng.permutation(order):
        f = 0.999 if one or i == k["count"] - 1 else 0.06 + 0.86 * (i + rng.uniform(0.1, 0.6)) / k["count"]
        (x, y), a = way(main, f)
        if f < 0.99:
            a += (1 if i % 2 else -1) * rng.uniform(38, 70)
        big = rng.uniform(0.85, 1.15) * (1 - 0.15 * f if not one else 1)
        rib = grow(rng, x, y, a, k["rib"] * big, 4, 5)
        if not one:
            t.stem(rib, 1.7, 0.9, k["green"])
        pairs = k["pairs"]
        for j in range(pairs):
            q = 1.0 if k["palm"] and j == pairs - 1 else k["from"] + (1 - k["from"]) * (j / pairs if not k["palm"] else 0.92)
            (px, py), pa = way(rib, min(q, 0.97) if not one else 0.02)
            spread = k["spread"] * (1 if not k["palm"] else (j + 1) / pairs)
            for side in (-1, 1):
                t.put(PHOTOS[k["photo"]][rng.integers(6)], px, py, pa + side * (spread + rng.uniform(-7, 7)), rng.uniform(*k["leaf"]) * big * (0.86 if k["palm"] else 1 - 0.25 * abs(j / pairs - 0.45)), k["tone"], k["narrow"])
        (px, py), pa = way(rib, 0.999 if not one else 0.02)
        t.put(PHOTOS[k["photo"]][rng.integers(6)], px, py, pa + rng.uniform(-6, 6), rng.uniform(*k["leaf"]) * big, k["tone"], k["narrow"])
    return t


BROWN, GREY, DARK, RED = (0.10, 0.065, 0.045), (0.13, 0.115, 0.095), (0.05, 0.042, 0.038), (0.16, 0.055, 0.045)
GREEN = (0.13, 0.16, 0.05)


def bush(photo, tone, leaf, bark, wood, side, step, stalk=0.2, bunch=(1, 2), narrow=1.0):
    return dict(make=simple, photo=photo, tone=tone, leaf=leaf, bark=bark, wood=wood, side=side, step=step, stalk=stalk, bunch=bunch, narrow=narrow, green=GREEN)


def fan(photo, tone, leaf, bark, wood, count, rib, pairs, palm, spread, narrow=1.0, start=0.3, green=GREEN):
    return dict(make=compound, photo=photo, tone=tone, leaf=leaf, bark=bark, wood=wood, count=count, rib=rib, pairs=pairs, palm=palm, spread=spread, narrow=narrow, green=green, **{"from": start})


# sizes in px of the finished picture; a card is 0.27 m high for bilberry, 0.9 m for sloe, hazel and trees, 0.6 m for the brambles
E, Z = "LeafSet014", "LeafSet009"
KINDS = {
    "Apple": bush(E, (0.070, 0.105, 0.028), (78, 104), BROWN, 4.5, 8, 34, 0.25, (1, 4)),
    "Pear": bush(E, (0.062, 0.098, 0.026), (62, 84), GREY, 4.5, 8, 32, 0.45, (1, 4), 1.12),
    "Cherry": bush(E, (0.066, 0.100, 0.026), (100, 132), RED, 4.0, 7, 40, 0.25, (1, 4), 0.85),
    "Sloe": bush(E, (0.054, 0.082, 0.026), (40, 56), DARK, 4.5, 11, 19, 0.12, (1, 4), 0.85),
    "Juniper": bush(E, (0.050, 0.078, 0.040), (26, 38), (0.11, 0.06, 0.04), 4.0, 24, 6, 0.0, (4, 7), 0.30),
    "Bilberry": bush(E, (0.074, 0.112, 0.030), (62, 92), (0.075, 0.11, 0.035), 4.0, 8, 40, 0.04, (1, 2)),
    "Hazel": bush(Z, (0.068, 0.100, 0.026), (82, 118), BROWN, 4.5, 7, 46, 0.14, (1, 3)),
    "Rowan": fan(E, (0.060, 0.092, 0.027), (46, 58), GREY, 4.5, 12, 170, 6, False, 62, 0.72),
    "Raspberry": fan(E, (0.078, 0.112, 0.036), (105, 135), (0.20, 0.15, 0.08), 4.0, 9, 95, 2, False, 68, 1.05, 0.55),
    "Blackberry": fan(E, (0.052, 0.080, 0.025), (98, 128), RED, 4.5, 9, 90, 2, True, 78, 1.12, 0.5, (0.12, 0.07, 0.045)),
    "Strawberry": fan(E, (0.074, 0.112, 0.030), (235, 270), (0.12, 0.15, 0.05), 6.0, 1, 20, 1, True, 78, 1.25),
}

PHOTOS = {n: leaves(n) for n in (E, Z)}
if __name__ == "__main__":
    # bleed() and save() of the other script; it does nothing without its own arguments
    sys.argv = ["", "", target, "none"]
    save = runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_twig_textures.py"))["save"]
    for i, (name, k) in enumerate(KINDS.items()):
        if only and name not in only:
            continue
        halves = [k["make"](k, 100 + i * 10 + q).small() for q in range(2)]
        if name == "Juniper":                                              # needles: number 0 = they stay green and never fall
            halves = [(c, n, leaf * 0, k2) for c, n, leaf, k2 in halves]
        save("Foliage_" + name, *(np.concatenate([h[j] for h in halves], 1) for j in range(4)))
