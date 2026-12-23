"""Light game trees out of scanned ones (Poly Haven, CC0), and a birch grown by rules.

blender -b -Y --python Blender/tools/le_trees.py -- twigs            photographs pine and birch twigs from above and from the side
python -I Tools/make_twig_textures.py                                packs those pictures into the textures of the game
blender -b -Y --python Blender/tools/le_trees.py -- Spruce_A ...     the tree with its LODs -> Art/Models/Trees/SM_Tree_<name>.fbx
                                                                     and a check picture -> Tools/dev/gfx/shots/tree_<name>.png
A scan has 50-360 thousand faces. Its trunk is measured and built again with few sides, the branches get three sides,
and every one of its 1000-1800 twigs is found again and replaced by a few triangles with the picture of that twig on them.
Farther away there are fewer, bigger twigs. Vertex colour: r = sky light that gets in, g = how far up the tree (bark colour).
"""
import bpy, sys, os, math, json
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
WORK = ROOT + "/Tools/dev/gfx"
SCANS = WORK + "/models"
TWIGS = WORK + "/tex/twigs"
TEX = ROOT + "/Assets/_Game/Art/Textures/Trees"

# height and trunk radius at 1.5 m are those of the trees the game had: colliders, logs and carvings stay right
TREES = {
    "Spruce_A": dict(scan=("fir_tree_01", "fir_tree_01_a_LOD2"), height=17.0, trunk=0.26, bark="Spruce", tile=1.0),
    "Spruce_B": dict(scan=("fir_tree_01", "fir_tree_01_b_LOD2"), height=13.0, trunk=0.19, bark="Spruce", tile=1.0),
    "Pine_A": dict(scan=("pine_tree_01", "pine_tree_01_a_LOD2"), height=22.0, trunk=0.36, bark="Pine", tile=1.15),
    "Pine_B": dict(scan=("pine_tree_01", "pine_tree_01_b_LOD2"), height=14.0, trunk=0.24, bark="Pine", tile=1.0),
    "Birch_A": dict(height=19.0, trunk=0.17, bark="Birch", tile=0.8, seed=3),
    "Birch_B": dict(height=12.0, trunk=0.125, bark="Birch", tile=0.8, seed=8),
    # white willow of the river bank (#33): a short trunk, long limbs that rise early, a broad crown with hanging ends
    "Willow_A": dict(height=13.0, trunk=0.17, bark="Willow", tile=0.9, seed=5),
    "Willow_B": dict(height=9.0, trunk=0.125, bark="Willow", tile=0.8, seed=12),
}
# twig pictures: size of the sheet in pixels, pixels per metre, then each picture: name, x range, y range (metres), corner on the sheet
SHEETS = {
    "Pine": dict(size=(1024, 1024), ppm=560, shots=[]),
    "Birch": dict(size=(1024, 1024), ppm=800, shots=[]),
    "Willow": dict(size=(1024, 1024), ppm=800, shots=[]),
}


# ---------------------------------------------------------------- reading a scan

def arrays(m):
    nv, nl, nf = len(m.vertices), len(m.loops), len(m.polygons)
    co, li = np.empty(nv * 3, "f"), np.empty(nl, "i")
    ls, lt, mi = np.empty(nf, "i"), np.empty(nf, "i"), np.empty(nf, "i")
    m.vertices.foreach_get("co", co); m.loops.foreach_get("vertex_index", li)
    m.polygons.foreach_get("loop_start", ls); m.polygons.foreach_get("loop_total", lt); m.polygons.foreach_get("material_index", mi)
    a = m.attributes["UVMap"]
    k = 2 if a.data_type == "FLOAT2" else 3
    uv = np.empty(nl * k, "f"); a.data.foreach_get("vector", uv)
    return co.reshape(-1, 3).astype("d"), li, ls, lt, mi, uv.reshape(-1, k)[:, :2].astype("d")


def vertex_keys(n, li, uv):
    k = np.full(n, np.inf)
    np.minimum.at(k, li, np.round(uv[:, 0], 4) * 10 + uv[:, 1])
    return k


def islands(nv, li, ls, lt):
    """Label of the connected piece each vertex belongs to."""
    lab, f = np.arange(nv), np.repeat(np.arange(len(ls)), lt)
    while True:
        low = np.full(len(ls), nv)
        np.minimum.at(low, f, lab[li])
        new = lab.copy()
        np.minimum.at(new, li, low[f])
        new = new[new]
        if (new == lab).all():
            return lab
        lab = new


def fan(li, ls, lt, faces, uv=None):
    """Triangles of the chosen faces, as loop numbers."""
    out = []
    for f in faces:
        for k in range(1, lt[f] - 1):
            out.append((ls[f], ls[f] + k, ls[f] + k + 1))
    return np.array(out, "i")


class Source:
    """One twig of the scan: its own little mesh."""
    def __init__(self, obj):
        self.name = obj.name
        self.co, self.li, self.ls, self.lt, _, self.uv = arrays(obj.data)
        self.key = vertex_keys(len(self.co), self.li, self.uv)

    def copies(self, co, key):
        """Where this twig stands in the joined tree: 4x3 matrices (row vectors)."""
        n = len(self.key)
        start = np.nonzero(np.abs(key[:len(key) - n + 1] - self.key[0]) < 2e-3)[0]
        flat = np.c_[self.co, np.ones(n)]
        return [np.linalg.lstsq(flat, co[i:i + n], rcond=None)[0]
                for i in start if (np.abs(key[i:i + n] - self.key) < 2e-3).mean() > 0.95]


def tube(co):
    """Centre line and radius of a branch whose vertices come ring after ring."""
    c = co.mean(1)
    return c, np.linalg.norm(co - c[:, None], axis=2).mean(1)


def ring_size(quads):
    """Vertices per ring, from the first faces of a tube: a face joins i, i+1 of one ring to the same of the next."""
    for q in quads:
        d = sorted(q)
        if d[2] - d[0] == d[3] - d[1] and d[1] - d[0] == 1:
            return d[2] - d[0]
    return 0


def read_scan(file, name, height, trunk):
    bpy.ops.wm.open_mainfile(filepath=f"{SCANS}/{file}/{file}.blend", load_ui=False)
    o = bpy.data.objects[name]
    co, li, ls, lt, mi, uv = arrays(o.data)
    names = [m.name if m else "" for m in o.data.materials]
    key = vertex_keys(len(co), li, uv)
    lab = islands(len(co), li, ls, lt)
    face_lab = lab[li[ls]]

    def of(word):
        return np.nonzero(np.isin(mi, [i for i, n in enumerate(names) if word in n]))[0]

    # the trunk: rays towards its middle, all the way up
    tr = {}
    scanned = of("trunk")
    if len(scanned):
        used = np.unique(li[np.concatenate([np.arange(ls[f], ls[f] + lt[f]) for f in scanned])])
        tv = co[used]
        tree = BVHTree.FromPolygons(co.tolist(), [li[ls[f]:ls[f] + lt[f]].tolist() for f in scanned])
        A = 24
        ways = np.array([(math.cos(a / A * math.tau), math.sin(a / A * math.tau)) for a in range(A)])
        zs = np.concatenate((np.arange(0.0, 1.6, 0.1), np.arange(1.6, tv[:, 2].max() - 0.1, 0.4)))

        def ring(c, z):
            """Centre and radii at this height, starting from the centre next to it: stumps of branches do not pull it away."""
            for _ in range(4):
                r = []
                for w in ways:
                    out = Vector((*w, 0))
                    hit = tree.ray_cast(Vector((*c, z)) + out * 1.2, -out, 1.2)
                    r.append(1.2 - hit[3] if hit[3] is not None else np.nan)
                r = np.array(r)
                if z < 0.5 or z > 3.5 or np.isnan(r).all():
                    break
                near = np.nan_to_num(np.minimum(r, np.nanmedian(r) * 1.25), nan=np.nanmedian(r))
                c = c + 2 * (near[:, None] * ways).mean(0)
            return c, r
        start = int(np.abs(zs - 3.2).argmin())
        s = tv[np.abs(tv[:, 2] - zs[start]) < 0.3]
        c0 = (s[:, :2].max(0) + s[:, :2].min(0)) / 2
        cen, rad = [None] * len(zs), [None] * len(zs)
        for way in (range(start, -1, -1), range(start, len(zs))):
            c = c0
            for k in way:
                s = tv[np.abs(tv[:, 2] - zs[k]) < 0.2]
                s = s[np.linalg.norm(s[:, :2] - c, axis=1) < 0.3]
                if zs[k] > 3.5 and len(s) > 4:  # no stumps up here
                    c = (s[:, :2].max(0) + s[:, :2].min(0)) / 2
                c, rad[k] = ring(c, zs[k]); cen[k] = c
        foot = np.array((*np.mean([c for c, z in zip(cen, zs) if 0.5 < z < 2], 0), 0))
        cen, rad = np.array(cen), np.array(rad)
        mid = np.nanmedian(rad, axis=1)
        mid[start:] = np.fmin.accumulate(mid[start:])  # a trunk only gets thinner
        for k in range(len(rad)):
            good = np.nan_to_num(rad[k], nan=mid[k])
            rad[k] = np.clip(good, mid[k] * 0.6, mid[k] * 1.6)
        tr = dict(z=zs, c=cen - foot[:2], r=rad)
    else:
        foot = None

    # the branches: rings of three or five points
    tubes = []
    bark = of("bark") if len(of("bark")) else np.setdiff1d(of("branches"), of("dead"))
    order = bark[np.argsort(face_lab[bark], kind="stable")]
    for part in np.split(order, np.nonzero(np.diff(face_lab[order]))[0] + 1):
        n = ring_size([li[ls[f]:ls[f] + 4] for f in part[:12] if lt[f] == 4])
        ids = np.nonzero(lab == face_lab[part[0]])[0]
        if n < 3 or len(ids) % n:
            continue
        tubes.append(tube(co[ids].reshape(-1, n, 3)))
    if foot is None:  # a young tree: its trunk is the longest tube
        i = int(np.argmax([np.linalg.norm(np.diff(c, axis=0), axis=1).sum() * r.max() for c, r in tubes]))
        c, r = tubes.pop(i)
        if c[0, 2] > c[-1, 2]:
            c, r = c[::-1], r[::-1]
        foot = c[0] * (1, 1, 0)
        rng = np.random.default_rng(1)
        wave = 1 + 0.06 * np.cos(np.arange(24) / 24 * math.tau * 3 + 1) + 0.04 * np.cos(np.arange(24) / 24 * math.tau * 5)
        tr = dict(z=c[:, 2], c=c[:, :2] - foot[:2], r=r[:, None] * wave[None])

    dead = of("dead")
    dead_mesh = None
    if len(dead):
        t = li[fan(li, ls, lt, dead)]
        ids, t = np.unique(t, return_inverse=True)
        dead_mesh = (co[ids] - foot, t.reshape(-1, 3))

    twigs, sources = [], []
    for s in sorted((x for x in bpy.data.objects if x.type == "MESH" and "twig" in x.name and x.name.endswith("LOD2")), key=lambda x: x.name):
        src = Source(s)
        if any(len(q.key) == len(src.key) and np.allclose(q.key, src.key) for q in sources):
            continue  # the scan has some twigs twice under two names
        sources.append(src)
        for m in src.copies(co, key):
            m = m.copy(); m[3] -= foot
            twigs.append((len(sources) - 1, m))

    top = max(np.max([m[3, 2] for _, m in twigs]), tr["z"].max())
    k = height / (top + 0.5)
    tr = dict(z=tr["z"] * k, c=tr["c"] * k, r=tr["r"] * k)
    at = np.interp(1.5, tr["z"], tr["r"].mean(1))
    # thicker or thinner trunk, fading out towards the top where the scan's own twigs sit on it
    grow = 1 + (trunk / at - 1) * np.clip(1.15 - tr["z"] / height, 0, 1)
    tr["r"] = tr["r"] * grow[:, None]
    flare = trunk * (1.15 + 0.95 * np.exp(-tr["z"] / 0.3)) / tr["r"].mean(1)  # a thickened trunk must not get giant roots
    tr["r"] *= np.where(tr["z"] < 1.5, np.minimum(flare, 1), 1)[:, None]
    tubes = [((c - foot) * k, r * k * min(1.6, max(1.0, trunk / at))) for c, r in tubes]
    twigs = [(s, m * k) for s, m in twigs]
    if dead_mesh:
        dead_mesh = (dead_mesh[0] * k, dead_mesh[1])
    print("trunk radius going up:", [f"{np.interp(z, tr['z'], tr['r'].mean(1)):.2f}" for z in np.linspace(0, height, 12)])
    print(f"{name}: scale {k:.2f}, trunk radius {at:.3f} -> {trunk}, tubes {len(tubes)}, twigs {len(twigs)}, kinds {[s.name for s in sources]}")
    return dict(trunk=tr, tubes=tubes, twigs=twigs, sources=sources, dead=dead_mesh, height=height)


# ---------------------------------------------------------------- pictures on few triangles

def hull(p, k):
    """Smallest polygon with at most k corners around the points: the convex outline, then the cheapest sides are dropped."""
    p = np.unique(np.round(p, 5), axis=0)

    def half(q):
        out = []
        for a in q:
            while len(out) > 1 and np.cross(out[-1] - out[-2], a - out[-1]) <= 1e-12:
                out.pop()
            out.append(a)
        return out
    h = half(p)[:-1] + half(p[::-1])[:-1]
    while len(h) > k:
        best = None
        for i in range(len(h)):
            a, b, c, d = h[i - 1], h[i], h[(i + 1) % len(h)], h[(i + 2) % len(h)]
            u, v = b - a, c - d
            det = np.cross(u, v)
            if abs(det) < 1e-9:
                continue
            t = np.cross(d - b, v) / det
            x = b + u * t
            if t < 0 or np.dot(x - c, c - d) < 0:
                continue
            area = abs(np.cross(b - x, c - x)) / 2
            if best is None or area < best[0]:
                best = (area, i, x)
        if best is None:
            break
        _, i, x = best
        j = (i + 1) % len(h)
        h[i] = x
        h.pop(j)
    return np.array(h)


def bend(p):
    return np.c_[np.ones(len(p)), p, p ** 2, p[:, :1] * p[:, 1:]]


class Card:
    """A few triangles in the twig's own space, with the picture's coordinates."""
    def __init__(self, v, uv, t):
        self.v, self.uv, self.t = np.asarray(v, "d"), np.asarray(uv, "d"), np.asarray(t, "i")

    @staticmethod
    def flat(flat, co, to_uv, k):
        """flat = where each point of the twig lies on the picture (any units), to_uv maps that to the sheet."""
        c, *_ = np.linalg.lstsq(bend(flat), co, rcond=None)
        h = hull(flat, k)
        base = np.linalg.norm(bend(h) @ c, axis=1).argmin()  # folds run from the foot of the twig
        h = np.roll(h, -base, axis=0)
        return Card(bend(h) @ c, to_uv(h), [(0, i, i + 1) for i in range(1, len(h) - 1)])

    def __add__(self, o):
        return Card(np.r_[self.v, o.v], np.r_[self.uv, o.uv], np.r_[self.t, o.t + len(self.v)])


def spruce_cards(src):
    five, four = (Card.flat(src.uv, src.co[src.li], lambda p: p, k) for k in (5, 4))
    return five, five, four


def on_sheet(sheet, shot):
    """Metres on the picture -> coordinates on the sheet (v from the bottom)."""
    s = SHEETS[sheet]
    name, x0, x1, y0, y1, px, py = next(q for q in s["shots"] if q[0] == shot)
    w, h = s["size"]
    return lambda p: np.c_[(px + (p[:, 0] - x0) * s["ppm"]) / w, 1 - (py + (y1 - p[:, 1]) * s["ppm"]) / h]


def pine_cards(src):
    shot = {"a": "a", "f": "a", "b": "b", "c": "c", "g": "c", "d": "d", "e": "d"}[src.name.split("_twig_")[1][0]]
    p = src.co
    top = [Card.flat(p[:, :2], p, on_sheet("Pine", shot), k) for k in (5, 4)]
    if shot == "d":
        return top[1], top[1], top[1]
    side = Card.flat(p[:, [2, 1]], p, on_sheet("Pine", "side_" + shot), 4)
    return top[0] + side, top[0] + side, top[1]


# ---------------------------------------------------------------- birch and willow grown by rules

# where the crown starts and ends (share of the height), branches on a 19 m tree, their length (share of the height) and thickness
BIRCH = dict(start=0.24, span=0.72, count=38, reach=0.215, thick=0.040, rise=(46, 62), lean=0.035, sides=2.3, limbs=0)
# limbs = heavy arms that leave the trunk low and rise beside it: they make the wide round crown
WILLOW = dict(start=0.40, span=0.53, count=26, reach=0.32, thick=0.065, rise=(38, 60), lean=0.075, sides=2.4, limbs=8)


def grow_tree(height, trunk, seed, G):
    rng = np.random.default_rng(seed)
    zs = np.linspace(0, height * 0.97, 22)
    lean = np.cumsum(rng.normal(0, G["lean"], (22, 2)), 0) * (height / 19)
    lean -= lean[0]
    r = trunk * np.clip(1.06 - zs / height, 0.02, 1) ** 0.9
    r *= 1 + 0.55 * np.exp(-zs / 0.28)
    a = np.arange(24) / 24 * math.tau
    lobes = 1 + (0.10 * np.cos(a * 3 + 0.5) + 0.07 * np.cos(a * 5 + 2))[None] * np.exp(-zs / 0.8)[:, None] + 0.02 * np.cos(a * 2)[None]
    tr = dict(z=zs, c=lean, r=r[:, None] * lobes)
    tubes, twigs = [], []
    up = np.array((0, 0, 1.0))

    def branch(p, d, length, r0, droop, steps):
        pts, step = [p], length / steps
        for i in range(steps):
            d = d + np.array((0, 0, -droop * step)) + rng.normal(0, 0.10, 3) * step ** 0.5
            d /= np.linalg.norm(d)
            p = p + d * step
            pts.append(p)
        return np.array(pts), np.linspace(r0, r0 * 0.25, steps + 1)

    def hang(p, out, size):
        """A twig that hangs (at the very top it still stands up): the picture's y runs down along it."""
        turn = rng.uniform(0, math.tau)
        side = np.array((math.cos(turn), math.sin(turn), 0))
        young = np.clip(p[2] / height - 0.78, 0, 0.22) / 0.22
        down = -up * (1 - 0.95 * young) + out * rng.uniform(0.05, 0.5) + side * rng.normal(0, 0.15)
        down /= np.linalg.norm(down)
        side -= down * side.dot(down); side /= np.linalg.norm(side)
        twigs.append((int(rng.integers(0, 3)), np.array((side, down, np.cross(side, down), p / size)) * size))

    limbs, n = G["limbs"], int(G["count"] * (height / 19) ** 0.5)
    turn = rng.uniform(0, math.tau)
    for i in range(-limbs, n):
        f = (i + rng.uniform(-0.3, 0.3)) / (n - 1)
        z = height * (G["start"] + G["span"] * np.clip(f, 0, 1) ** 0.9)
        turn += 2.39996 + rng.normal(0, 0.3)
        out = np.array((math.cos(turn), math.sin(turn), 0))
        c = np.array((np.interp(z, zs, lean[:, 0]), np.interp(z, zs, lean[:, 1]), z))
        length = height * (G["reach"] * math.sin(math.pi * np.clip(0.24 + 0.70 * f, 0, 1)) + 0.03) * rng.uniform(0.7, 1.2)
        rise = math.radians(rng.uniform(*G["rise"]) + 16 * f)
        pts, rad = branch(c, out * math.cos(rise) + up * math.sin(rise), length, G["thick"] * (height / 19) * (1.1 - 0.7 * f), 0.24 * 19 / height, 6)
        if i < 0:
            low = (i + limbs) / limbs
            z = height * (0.16 + 0.20 * low)
            c = np.array((np.interp(z, zs, lean[:, 0]), np.interp(z, zs, lean[:, 1]), z))
            rise = math.radians(46 + 22 * low + rng.uniform(-5, 5))
            length = height * rng.uniform(0.50, 0.60)
            pts, rad = branch(c, out * math.cos(rise) + up * math.sin(rise), length, trunk * rng.uniform(0.42, 0.58), 0.05, 6)
        tubes.append((pts, rad))
        along = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]
        sides = max(3, int(length * G["sides"] * (1.5 if i < 0 else 1)))
        for j in range(sides):
            t = 0.22 + 0.78 * (j + rng.uniform(0, 0.8)) / sides
            at = np.array([np.interp(t * along[-1], along, pts[:, q]) for q in range(3)])
            d = pts[min(5, int(t * 6)) + 1] - pts[min(5, int(t * 6))]
            d /= np.linalg.norm(d)
            across = np.cross(d, up) * (1 if j % 2 else -1)
            q, qr = branch(at, d * 0.75 + across * 0.75 + up * rng.uniform(-0.1, 0.25), length * rng.uniform(0.22, 0.38) * (1.15 - 0.5 * t),
                           0.014 * (height / 19) ** 0.5, 0.9, 3)
            tubes.append((q, qr))
            for e in range(5):
                w = (e + rng.uniform(0.2, 1)) / 5 * 3
                k = min(int(w), 2)
                hang(q[k] + (q[k + 1] - q[k]) * (w - k), out, rng.uniform(0.55, 1.0) * (0.8 + 0.2 * height / 19))
        for e in range(4):
            w = 3 + 3 * (e + rng.uniform(0.2, 1)) / 4
            k = min(int(w), 5)
            hang(pts[k] + (pts[k + 1] - pts[k]) * (w - k), out, rng.uniform(0.6, 1.0))
    print(f"grown: branches {len(tubes)}, twigs {len(twigs)}")
    return dict(trunk=tr, tubes=tubes, twigs=twigs, sources=[0, 1, 2], dead=None, height=height)


def hanging_cards(sheet, kind):
    """A long kite that curls a little, so it never vanishes when seen from the edge."""
    pts = np.array(json.load(open(f"{TWIGS}/{sheet.lower()}_{kind}.json")))
    co = np.c_[pts, 0.10 * np.sin(pts[:, 1] * 3.0 + kind) - 0.9 * pts[:, 0] ** 2]
    five, four = (Card.flat(pts, co, on_sheet(sheet, f"{sheet.lower()}_{kind}"), k) for k in (6, 4))
    return five, five, four


# ---------------------------------------------------------------- building the tree

class Mesh:
    def __init__(self):
        self.v, self.n, self.uv, self.c, self.t, self.m, self.count = [], [], [], [], [], [], 0

    def add(self, v, n, uv, c, t, mat):
        self.v.append(v); self.n.append(n); self.uv.append(uv); self.c.append(c)
        self.t.append(np.asarray(t) + self.count); self.m.append(np.full(len(t), mat, "i")); self.count += len(v)

    def object(self, name, materials):
        v, n, uv, c, t, m = (np.concatenate(x) for x in (self.v, self.n, self.uv, self.c, self.t, self.m))
        # triangles without area would only cost
        area = np.linalg.norm(np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]), axis=1)
        t, m = t[area > 1e-7], m[area > 1e-7]
        me = bpy.data.meshes.new(name)
        me.vertices.add(len(v)); me.vertices.foreach_set("co", v.astype("f").ravel())
        me.loops.add(len(t) * 3); me.loops.foreach_set("vertex_index", t.astype("i").ravel())
        me.polygons.add(len(t)); me.polygons.foreach_set("loop_start", np.arange(len(t), dtype="i") * 3)
        me.polygons.foreach_set("material_index", m)
        me.polygons.foreach_set("use_smooth", np.ones(len(t), bool))
        for x in materials:
            me.materials.append(x)
        layer = me.uv_layers.new(name="UVMap")
        layer.data.foreach_set("uv", uv[t.ravel()].astype("f").ravel())
        col = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
        col.data.foreach_set("color", c[t.ravel()].astype("f").ravel())
        me.update(); me.validate(clean_customdata=False)
        me.normals_split_custom_set_from_vertices((n / np.linalg.norm(n, axis=1, keepdims=True)).tolist())
        o = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(o)
        return o


def spread_order(p, count):
    """The first n of this order are always spread evenly over the points."""
    order = [int(p[:, 2].argmax())]
    d = np.linalg.norm(p - p[order[0]], axis=1)
    for _ in range(count - 1):
        i = int(d.argmax())
        order.append(i)
        d = np.minimum(d, np.linalg.norm(p - p[i], axis=1))
    return np.array(order)


def build(tree, cards, tile, lod, sky):
    """lod: sides and rings of the trunk, twigs kept, which card, branches kept, steps along a branch, dead wood."""
    out = Mesh()
    tr, H = tree["trunk"], tree["height"]
    axis = lambda z: np.c_[np.interp(z, tr["z"], tr["c"][:, 0]), np.interp(z, tr["z"], tr["c"][:, 1])]
    up01 = lambda z: np.clip(z / H, 0, 1)

    def colour(v, dark=1.0):
        # light bounces about inside a crown, so it is never as dark as the share of open sky says
        return np.c_[np.clip(sky(v) * dark, 0, 1) ** 0.45, up01(v[:, 2]), np.zeros(len(v)), np.ones(len(v))]

    # trunk: more rings near the ground, where it spreads and where the player stands
    S, R = lod["trunk"]
    top = tr["z"].max()
    z = np.r_[-0.35, top * np.linspace(0, 1, R) ** 2.0]
    a = np.arange(S + 1) / S * math.tau
    rows = np.array([np.interp(np.maximum(z, 0.0), tr["z"], tr["r"][:, q]) for q in range(24)]).T
    ang = np.arange(25) / 24 * math.tau
    r = np.array([np.interp(a, ang, np.r_[q, q[0]]) for q in rows])
    c = axis(np.maximum(z, 0.0))
    ca, sa = np.cos(a), np.sin(a)
    v = np.dstack((c[:, :1] + r * ca, c[:, 1:] + r * sa, np.repeat(z[:, None], S + 1, 1)))
    slope = np.gradient(r.mean(1), z)[:, None]
    n = np.dstack((np.broadcast_to(ca, r.shape), np.broadcast_to(sa, r.shape), np.broadcast_to(-slope, r.shape)))
    around = max(1, round(math.tau * np.interp(1.5, tr["z"], tr["r"].mean(1)) / tile))
    uv = np.dstack((np.broadcast_to(a / math.tau * around, r.shape), np.repeat(z[:, None] / tile, S + 1, 1)))
    i, j = np.mgrid[0:len(z) - 1, 0:S]
    q = (i * (S + 1) + j).ravel()
    t = np.r_[np.c_[q, q + 1, q + S + 2], np.c_[q, q + S + 2, q + S + 1]]
    v = v.reshape(-1, 3)
    foot = 0.55 + 0.45 * np.clip(v[:, 2] / 0.7, 0, 1)
    out.add(v, n.reshape(-1, 3), uv.reshape(-1, 2), colour(v, foot), t, 0)

    # branches: three sides, a few steps
    sizes = np.array([np.linalg.norm(np.diff(c, axis=0), axis=1).sum() * r.max() for c, r in tree["tubes"]])
    for i in np.argsort(-sizes)[:int(len(sizes) * lod["branches"])]:
        c, r = tree["tubes"][i]
        big = sizes[i] > np.percentile(sizes, 85)
        steps = min(len(c) - 1, lod["steps"] * (2 if big else 1))
        k = np.round(np.linspace(0, len(c) - 1, steps + 1)).astype(int)
        c, r = c[k], r[k] * 1.15
        d = np.gradient(c, axis=0); d /= np.linalg.norm(d, axis=1, keepdims=True) + 1e-9
        x = np.cross(d, (0.03, 0.02, 1.0)); x /= np.linalg.norm(x, axis=1, keepdims=True) + 1e-9
        y = np.cross(x, d)
        a = np.arange(4) / 3 * math.tau + 0.5
        n = x[:, None] * np.cos(a)[None, :, None] + y[:, None] * np.sin(a)[None, :, None]
        v = (c[:, None] + n * r[:, None, None]).reshape(-1, 3)
        length = np.r_[0, np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))]
        uv = np.dstack((np.broadcast_to(a / math.tau * 0.3 + i * 0.37, (len(c), 4)), np.repeat(length[:, None] / tile, 4, 1)))
        p, q = np.mgrid[0:len(c) - 1, 0:3]
        q = (p * 4 + q).ravel()
        out.add(v, n.reshape(-1, 3), uv.reshape(-1, 2), colour(v, 0.85), np.r_[np.c_[q, q + 1, q + 5], np.c_[q, q + 5, q + 4]], 0)

    if lod["dead"] and tree["dead"] is not None:
        me = bpy.data.meshes.new("dead")
        me.from_pydata(tree["dead"][0].tolist(), [], tree["dead"][1].tolist())
        o = bpy.data.objects.new("dead", me); bpy.context.scene.collection.objects.link(o)
        mod = o.modifiers.new("d", "DECIMATE"); mod.ratio = lod["dead"]
        e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        v = np.array([x.co for x in e.vertices]); n = np.array([x.normal for x in e.vertices])
        t = np.array([x.vertices[:] for x in e.polygons if len(x.vertices) == 3])
        if len(t):
            out.add(v, n, np.c_[np.arctan2(v[:, 1], v[:, 0]) / math.tau * 3, v[:, 2] / tile], colour(v, 0.8), t, 0)
        bpy.data.objects.remove(o)

    # twigs
    mids = np.array([cards[s][1].v.mean(0) @ m[:3] + m[3] for s, m in tree["twigs"]])
    keep = tree["order"][:int(len(mids) * lod["twigs"])]
    big = (len(mids) / len(keep)) ** 0.5
    big = 1 + (big - 1) * 0.92
    for i in keep:
        s, m = tree["twigs"][i]
        card = cards[s][lod["card"]]
        v = card.v @ m[:3] + m[3]
        if lod["roll"]:
            c = v.mean(0)
            d = np.linalg.svd(v - c, full_matrices=False)[2][0]
            w = math.radians(lod["roll"]) * (1 if i % 2 else -1)
            v = c + (v - c) * math.cos(w) + np.cross(d, v - c) * math.sin(w) + np.outer((v - c) @ d, d) * (1 - math.cos(w))
        if big > 1:
            c = mids[i] - np.r_[mids[i][:2] - axis(mids[i][2:3])[0], 0] * (1 - 1 / big) * 0.18
            v = c + (v - mids[i]) * big
        rel = np.c_[v[:, :2] - axis(v[:, 2]), np.zeros(len(v))]
        rel /= np.linalg.norm(rel, axis=1, keepdims=True) + 0.4
        n = rel + (0, 0, 0.45) + np.array((0, 0, 0.5)) * up01(v[:, 2:3])
        out.add(v, n, card.uv, colour(v), card.t, 1)
    return out


def sky_light(tree, cards):
    """How much sky a point inside the crown sees: every twig around it takes some away, most of all those above."""
    mids = np.array([cards[s][1].v.mean(0) @ m[:3] + m[3] for s, m in tree["twigs"]])
    size = np.array([np.linalg.norm(np.ptp(cards[s][1].v @ m[:3], axis=0)) for s, m in tree["twigs"]]) * 0.4

    def raw(p):
        out = np.empty(len(p))
        for i in range(0, len(p), 2000):
            d = mids[None] - p[i:i + 2000, None]
            q = (d ** 2).sum(2)
            w = 0.3 + 0.7 * np.clip(d[..., 2] / np.sqrt(q + 1e-6), 0, 1)
            out[i:i + 2000] = (size[None] ** 2 / (q + size[None] ** 2) * w).sum(1)
        return out
    lo, hi = np.percentile(raw(mids), (5, 95))
    return lambda p: 1 - 0.72 * np.clip((raw(np.asarray(p)) - lo) / (hi - lo), 0, 1) ** 0.8


LODS = [dict(trunk=(12, 15), twigs=1.0, card=1, roll=0, branches=1.0, steps=1, dead=0.35),
        dict(trunk=(7, 8), twigs=0.45, card=2, roll=40, branches=0.22, steps=1, dead=0),
        dict(trunk=(4, 5), twigs=0.16, card=2, roll=50, branches=0.05, steps=1, dead=0)]


def make(name):
    t = TREES[name]
    if "scan" in t:
        tree = read_scan(*t["scan"], t["height"], t["trunk"])
        cards = [(pine_cards if t["bark"] == "Pine" else spruce_cards)(s) for s in tree["sources"]]
    else:
        tree = grow_tree(t["height"], t["trunk"], t["seed"], WILLOW if t["bark"] == "Willow" else BIRCH)
        cards = [hanging_cards(t["bark"], k) for k in tree["sources"]]
    import le_blend as L
    L.reset_scene()
    mids = np.array([cards[s][1].v.mean(0) @ m[:3] + m[3] for s, m in tree["twigs"]])
    tree["order"] = spread_order(mids, len(mids))
    sky = sky_light(tree, cards)
    mats = [show_material(f"T_Bark_{t['bark']}_Color.jpg"), show_material(f"T_Twigs_{t['bark']}_Color.png", True)]
    objs = []
    for i, lod in enumerate(LODS):
        o = build(tree, cards, t["tile"], lod, sky).object(f"SM_Tree_{name}_LOD{i}", mats)
        n = np.bincount([p.material_index for p in o.data.polygons], minlength=2)
        print(f"{o.name}: triangles {n.sum()} (bark {n[0]}, twigs {n[1]}), vertices {len(o.data.vertices)}")
        objs.append(o)
    L.export_fbx(objs, f"Trees/SM_Tree_{name}.fbx", "LINEAR")
    check_picture(name, objs)


# ---------------------------------------------------------------- pictures of twigs, and a look at the result

def show_material(file, cut=False):
    m = bpy.data.materials.new(file)
    m.use_nodes = True
    nt = m.node_tree
    p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    img = nt.nodes.new("ShaderNodeTexImage")
    img.image = bpy.data.images.load(file if "/" in file else f"{TEX}/{file}")
    light = nt.nodes.new("ShaderNodeVertexColor"); light.layer_name = "Col"
    split = nt.nodes.new("ShaderNodeSeparateColor")
    mul = nt.nodes.new("ShaderNodeVectorMath"); mul.operation = "SCALE"
    nt.links.new(light.outputs[0], split.inputs[0])
    nt.links.new(img.outputs[0], mul.inputs[0]); nt.links.new(split.outputs[0], mul.inputs["Scale"])
    nt.links.new(mul.outputs[0], p.inputs["Base Color"])
    p.inputs["Roughness"].default_value = 0.9
    if cut:
        g = nt.nodes.new("ShaderNodeMath"); g.operation = "GREATER_THAN"; g.inputs[1].default_value = 0.4
        nt.links.new(img.outputs[1], g.inputs[0]); nt.links.new(g.outputs[0], p.inputs["Alpha"])
    return m


def engine(sc):
    for e in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try:
            sc.render.engine = e
            return
        except TypeError:
            pass


def camera(sc, ortho=None, fov=60):
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam); sc.camera = cam
    if ortho:
        cam.data.type = "ORTHO"; cam.data.ortho_scale = ortho
    else:
        cam.data.sensor_fit = "VERTICAL"; cam.data.angle = math.radians(fov)
    cam.data.clip_end = 500
    return cam


def check_picture(name, objs):
    """The three LODs as the player meets them: from below at 9 m, whole at 28 m, then LOD1 at 45 m and LOD2 at 90 m."""
    sc = bpy.context.scene
    engine(sc)
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.42, 0.55, 0.75, 1); bg.inputs[1].default_value = 0.9
    sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); sun.data.energy = 3.5
    sun.rotation_euler = (0.9, 0.2, 0.7); sc.collection.objects.link(sun)
    cam = camera(sc)
    H = TREES[name]["height"]
    sc.render.resolution_x, sc.render.resolution_y = 520, 900
    for k, (lod, dist, look, fov) in enumerate(((0, 6, 0.42, 62), (0, 28, 0.47, 42), (1, 45, 0.5, 28), (2, 90, 0.5, 14.2))):
        for i, o in enumerate(objs):
            o.hide_render = i != lod
        cam.location = (0.3 * dist, -0.95 * dist, 1.7)
        cam.rotation_euler = (Vector((0, 0, H * look)) - cam.location).to_track_quat("-Z", "Y").to_euler()
        cam.data.angle = math.radians(fov)
        sc.render.filepath = f"{WORK}/shots/tree_{name}_{k}.png"
        bpy.ops.render.render(write_still=True)


def picture(sc, cam, objs, view, x0, x1, y0, y1, ppm, path):
    """Colour, normal and leaf number of the objects, seen along -z ('top') or +x ('side'), one pixel = 1/ppm metres."""
    w, h = round((x1 - x0) * ppm), round((y1 - y0) * ppm)
    sc.render.resolution_x, sc.render.resolution_y = w * 2, h * 2
    cam.data.ortho_scale = max(x1 - x0, y1 - y0)
    if view == "top":
        cam.location, cam.rotation_euler = ((x0 + x1) / 2, (y0 + y1) / 2, 5), (0, 0, 0)
    else:  # picture x = the twig's z, picture y = the twig's y
        cam.location = (-5, (y0 + y1) / 2, (x0 + x1) / 2)
        cam.matrix_world = Matrix_from(np.array((0, 0, 1.0)), np.array((0, 1.0, 0)), cam.location)
    mats = {s.material for o in objs for s in o.material_slots if s.material}
    mats |= {m for o in bpy.data.objects if o.type == "MESH" for m in o.data.materials if m}
    for mode in ("color", "normal", "leaf"):
        for m in mats:
            glow(m, mode)
        sc.view_settings.view_transform = "Standard" if mode == "color" else "Raw"
        sc.render.filepath = f"{path}_{mode}.png"
        bpy.ops.render.render(write_still=True)


def Matrix_from(x, y, at):
    from mathutils import Matrix
    z = np.cross(x, y)
    return Matrix(((x[0], y[0], z[0], at[0]), (x[1], y[1], z[1], at[1]), (x[2], y[2], z[2], at[2]), (0, 0, 0, 1)))


def glow(m, mode):
    """Turns a material into plain light: its colour, the way it faces, the number of the leaf, or how open it lies (Cycles)."""
    m.use_nodes = True
    nt = m.node_tree
    if "le_glow" not in m:
        m["le_glow"] = 1
        pick = lambda *words: next((n for n in nt.nodes if n.type == "TEX_IMAGE" and n.image
                                    and any(w in n.image.name.lower() for w in words)), None)
        col, alp = pick("diff", "color"), pick("alpha", "opacity")
        for link in list(nt.links):
            if link.to_node.type == "OUTPUT_MATERIAL":
                nt.links.remove(link)
        em = nt.nodes.new("ShaderNodeEmission"); em.name = "le_em"
        tr = nt.nodes.new("ShaderNodeBsdfTransparent"); mix = nt.nodes.new("ShaderNodeMixShader")
        out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
        cut = nt.nodes.new("ShaderNodeMath"); cut.operation = "GREATER_THAN"; cut.inputs[0].default_value = 1; cut.inputs[1].default_value = 0.35
        if alp:
            nt.links.new(alp.outputs[0], cut.inputs[0])
        nt.links.new(cut.outputs[0], mix.inputs[0]); nt.links.new(tr.outputs[0], mix.inputs[1])
        nt.links.new(em.outputs[0], mix.inputs[2]); nt.links.new(mix.outputs[0], out.inputs[0])
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        nor = nt.nodes.new("ShaderNodeVectorMath"); nor.operation = "MULTIPLY_ADD"; nor.name = "le_nor"
        nor.inputs[1].default_value = (0.5, 0.5, 0.5); nor.inputs[2].default_value = (0.5, 0.5, 0.5)
        nt.links.new(geo.outputs["Normal"], nor.inputs[0])
        leaf = nt.nodes.new("ShaderNodeVertexColor"); leaf.layer_name = "leaf"; leaf.name = "le_leaf"
        shade = nt.nodes.new("ShaderNodeAmbientOcclusion"); shade.name = "le_open"; shade.samples = 12
        shade.inputs["Distance"].default_value = 0.12
        m["le_col"] = col.name if col else ""
    em, src = nt.nodes["le_em"], {"color": m["le_col"], "normal": "le_nor", "leaf": "le_leaf", "open": "le_open"}[mode]
    for link in list(em.inputs[0].links):
        nt.links.remove(link)
    if src:
        nt.links.new(nt.nodes[src].outputs[0], em.inputs[0])
    else:
        em.inputs[0].default_value = (0.05, 0.035, 0.025, 1)


def twig_scene():
    sc = bpy.data.scenes.new("twigs")
    bpy.context.window.scene = sc
    engine(sc)
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGBA"
    sc.render.filter_size = 0.8
    return sc, camera(sc, 1.0)


def shoot_pine():
    bpy.ops.wm.open_mainfile(filepath=f"{SCANS}/pine_tree_01/pine_tree_01.blend", load_ui=False)
    sc, cam = twig_scene()
    for shot, *_ in SHEETS["Pine"]["shots"]:
        kind, view = shot[-1], "side" if shot.startswith("side") else "top"
        o = bpy.data.objects[f"pine_tree_01_twig_{kind}_LOD1"]
        o.location = (0, 0, 0); o.hide_render = False
        sc.collection.objects.link(o)
        _, x0, x1, y0, y1, *_ = next(q for q in SHEETS["Pine"]["shots"] if q[0] == shot)
        picture(sc, cam, [o], view, x0, x1, y0, y1, SHEETS["Pine"]["ppm"], f"{TWIGS}/pine_{shot}")
        sc.collection.objects.unlink(o)


# seed, share of the leaf photo's width, leaf length (m), side shoots, how far they stand off (degrees), their length (m)
TWIG_BIRCH = dict(name="Birch", seed=20, wide=1.0, leaf=(0.045, 0.068), shoots=15, off=(28, 55), long=(0.10, 0.23), loose=16)
TWIG_WILLOW = dict(name="Willow", seed=60, wide=0.36, leaf=(0.065, 0.105), shoots=13, off=(14, 34), long=(0.10, 0.20), loose=30)


def shoot_twigs(W):
    """Three hanging twigs of about a metre: thin wood, small leaves from a photo on short stalks."""
    import le_blend as L
    L.reset_scene()
    sc, cam = twig_scene()
    leaf = bpy.data.materials.new("leaf"); wood = bpy.data.materials.new("wood")
    leaf.use_nodes = True
    for kind, f in (("Color", "LeafSet014_1K-JPG_Color.jpg"), ("Opacity", "LeafSet014_1K-JPG_Opacity.jpg")):
        n = leaf.node_tree.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(f"{WORK}/tex/acg_LeafSet014/{f}"); n.image.name = kind
        if kind == "Opacity":
            n.image.colorspace_settings.name = "Non-Color"
    # the six leaves on the photo: x range, y range (from the bottom), stalk at the lower end
    cells = [(0.055, 0.260, 0.500, 0.945), (0.380, 0.620, 0.530, 0.975), (0.720, 0.950, 0.540, 0.955),
             (0.055, 0.310, 0.035, 0.465), (0.400, 0.640, 0.020, 0.480), (0.720, 0.945, 0.020, 0.470)]
    for kind in range(3):
        rng = np.random.default_rng(W["seed"] + kind)
        v, f, uv, ids, mat = [], [], [], [], []

        def stick(pts, r0, r1):
            for i, p in enumerate(pts):
                r = r0 + (r1 - r0) * i / (len(pts) - 1)
                for a in range(4):
                    v.append(p + r * np.array((math.cos(a * math.pi / 2), 0, math.sin(a * math.pi / 2)))); ids.append(0.0)
            b = len(v) - 4 * len(pts)
            for i in range(len(pts) - 1):
                for a in range(4):
                    f.append((b + i * 4 + a, b + i * 4 + (a + 1) % 4, b + i * 4 + 4 + (a + 1) % 4, b + i * 4 + 4 + a)); mat.append(0)
                    uv.extend([(0, 0)] * 4)

        def blade(p, d, size):
            """One leaf from its stalk's foot p along d, turned any way round its own length."""
            d = d / np.linalg.norm(d)
            s = np.cross(d, rng.normal(0, 0.45, 3) + (0, 0, 1)); s /= np.linalg.norm(s)
            n = np.cross(s, d)
            x0, x1, y0, y1 = cells[rng.integers(6)]
            wide = size * (x1 - x0) / (y1 - y0) * W["wide"]
            curl, b, luck = rng.uniform(-0.2, 0.35), len(v), rng.uniform(0.25, 1)
            for i in range(4):
                for j in range(3):
                    t, u = i / 3, j / 2
                    v.append(p + d * size * t + s * wide * (u - 0.5) + n * size * (curl * t * t + 0.35 * (u - 0.5) ** 2)); ids.append(luck)
            for i in range(3):
                for j in range(2):
                    q = b + i * 3 + j
                    f.append((q, q + 1, q + 4, q + 3)); mat.append(1)
                    uv.extend([(x0 + (x1 - x0) * (j + a) / 2, y0 + (y1 - y0) * (i + c) / 3) for a, c in ((0, 0), (1, 0), (1, 1), (0, 1))])

        length, y, x = 0.98, 0.0, 0.0
        pts = [np.zeros(3)]
        for i in range(12):
            pts.append(pts[-1] + np.array((rng.normal(0, 0.012), length / 12, rng.normal(0, 0.012))))
        pts = np.array(pts); pts[:, 0] -= pts[:, 0].mean() * np.linspace(0, 1, 13)
        stick(pts, 0.0032, 0.0012)
        at = lambda t: np.array([np.interp(t, np.linspace(0, 1, 13), pts[:, q]) for q in range(3)])
        side = 1
        for i in range(W["shoots"]):  # short shoots left and right, longer in the middle
            t = 0.08 + 0.86 * (i + rng.uniform(-0.2, 0.2)) / (W["shoots"] - 1)
            side = -side
            a = math.radians(rng.uniform(*W["off"]))
            d = np.array((side * math.sin(a), math.cos(a), rng.normal(0, 0.35)))
            l = rng.uniform(*W["long"]) * (0.55 + 0.9 * math.sin(math.pi * min(1, t + 0.1)))
            q = [at(t)]
            for _ in range(4):
                d = d + (0, 0.16, 0) + rng.normal(0, 0.05, 3); d /= np.linalg.norm(d)
                q.append(q[-1] + d * l / 4)
            stick(np.array(q), 0.0016, 0.0008)
            for k in range(1, 5):
                for w in (-1, 1) if k < 4 else (-1, 0, 1):
                    if rng.random() < 0.12:
                        continue
                    blade(q[k], d + np.array((w * rng.uniform(0.5, 1.1), rng.uniform(0.0, 0.5), rng.normal(0, 0.5))), rng.uniform(*W["leaf"]))
        for i in range(W["loose"]):
            blade(at(rng.uniform(0.1, 1)), np.array((rng.choice((-1, 1)) * rng.uniform(0.3, 1), 0.8, rng.normal(0, 0.5))), rng.uniform(W["leaf"][0], W["leaf"][1] - 0.003))
        me = bpy.data.meshes.new(f"twig{kind}")
        me.from_pydata([tuple(p) for p in v], [], f)
        me.materials.append(wood); me.materials.append(leaf)
        me.polygons.foreach_set("material_index", mat); me.polygons.foreach_set("use_smooth", [True] * len(f))
        me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(uv, "f").ravel())
        c = me.color_attributes.new("leaf", "FLOAT_COLOR", "POINT")
        c.data.foreach_set("color", np.array([(q, q, q, 1) for q in ids], "f").ravel())
        o = bpy.data.objects.new(f"twig{kind}", me); sc.collection.objects.link(o)
        p = np.array(v)[:, :2]
        json.dump(np.round(p[::3], 4).tolist(), open(f"{TWIGS}/{W['name'].lower()}_{kind}.json", "w"))
        _, x0, x1, y0, y1, *_ = SHEETS[W["name"]]["shots"][kind]
        print(f"{W['name']} twig {kind}: x {p[:, 0].min():.2f}..{p[:, 0].max():.2f} y {p[:, 1].min():.2f}..{p[:, 1].max():.2f}, leaves {mat.count(1) // 6}")
        picture(sc, cam, [o], "top", x0, x1, y0, y1, SHEETS[W["name"]]["ppm"], f"{TWIGS}/{W['name'].lower()}_{kind}")
        sc.collection.objects.unlink(o)


def lay_out():
    """Places the pictures on their sheets, row by row."""
    ranges = {
        "Pine": [("a", -0.27, 0.325, -0.015, 0.775), ("b", -0.32, 0.385, -0.015, 0.86), ("c", -0.22, 0.262, -0.015, 0.83),
                 ("side_a", -0.222, 0.05, -0.015, 0.775), ("side_b", -0.23, 0.055, -0.015, 0.86), ("side_c", -0.133, 0.168, -0.015, 0.83),
                 ("d", -0.145, 0.115, -0.015, 0.48)],
        "Birch": [(f"birch_{k}", -0.205, 0.205, -0.01, 1.09) for k in range(3)],
        "Willow": [(f"willow_{k}", -0.205, 0.205, -0.01, 1.09) for k in range(3)],
    }
    for name, shots in ranges.items():
        s, x, y, row = SHEETS[name], 4, 4, 0
        for shot in shots:
            w, h = round((shot[2] - shot[1]) * s["ppm"]), round((shot[4] - shot[3]) * s["ppm"])
            if x + w + 4 > s["size"][0]:
                x, y, row = 4, y + row + 6, 0
            assert y + h + 4 <= s["size"][1], (name, shot, x, y)
            s["shots"].append((*shot, x, y))
            x, row = x + w + 6, max(row, h)


if __name__ == "__main__":
    what = sys.argv[sys.argv.index("--") + 1:]
    os.makedirs(TWIGS, exist_ok=True)
    lay_out()
    for w in what:
        if w in ("twigs", "willow_twigs"):
            if w == "twigs":
                shoot_pine(); shoot_twigs(TWIG_BIRCH)
            shoot_twigs(TWIG_WILLOW)
            json.dump({k: {"size": s["size"], "ppm": s["ppm"], "shots": s["shots"]} for k, s in SHEETS.items()}, open(f"{TWIGS}/sheets.json", "w"))
        else:
            make(w)
