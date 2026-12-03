"""River fish for Last Ember (needs le_blend, le_plants, le_items, le_props loaded).

Fish lie along Blender -Y (Unity +Z), back up (+Z), origin at the body centre. One mesh per species with two
baked colour sets: raw (living fish and raw item) and cooked. Salmon comes from the user's GLB models
(raw + cooked); the other species are built here from real proportions:
  body  = a loft of egg-shaped cross sections along dorsal / ventral / width outlines (fractions of body length)
  fins  = pleated two-sided membranes on rays, each fin with its own outline
  eyes  = flattened spheres with pupil, iris and rim; gill cover, mouth, lateral line, scales and the species'
          markings are painted procedurally through a second UV set (AuxUV: u = along the body, v = belly..back)
Run headless:  blender -b --python le_fish_run.py
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

SALMON_RAW = r"C:\Users\furst\dl_salmon\raw\Atlantic_Salmon_Realistic.glb"
SALMON_COOKED = r"C:\Users\furst\dl_salmon\cooked\Atlantic_Salmon_Cooked.glb"

# Outlines are (t, value) with t = 0 snout .. 1 tail stalk end, values as a share of body length (no caudal fin).
# Median fins: (edge, ta, tb, height profile [(s, h)], rake = how far the rays lean back, ray count).
# Paired fins: (t, base length, side angle v (0 belly .. 1 back), ray length, direction (out, back, down), rays).
SPECIES = {
    # Atlantic salmon (Salmo salar): slim, small head, steel-blue back, bright silver sides, X-shaped black spots.
    "Salmon": dict(
        L=0.75, caudal=0.12,
        top=[(0, 0.0), (0.03, 0.026), (0.1, 0.058), (0.22, 0.088), (0.4, 0.1), (0.56, 0.094), (0.72, 0.068), (0.86, 0.042), (0.94, 0.038), (1, 0.046)],
        bot=[(0, -0.012), (0.04, -0.035), (0.14, -0.066), (0.3, -0.088), (0.46, -0.092), (0.62, -0.08), (0.76, -0.056), (0.88, -0.038), (1, -0.044)],
        wid=[(0, 0.006), (0.05, 0.03), (0.18, 0.052), (0.38, 0.058), (0.6, 0.046), (0.8, 0.026), (0.93, 0.015), (1, 0.011)],
        eye=(0.068, 0.017, 0.66), gill=0.19, mouth=(0.095, 0.4),
        dorsal=[("top", 0.4, 0.53, [(0, 0.0), (0.06, 0.12), (0.35, 0.105), (1, 0.03)], 0.7, 12)],
        adipose=("top", 0.81, 0.87, [(0, 0.0), (0.25, 0.024), (0.75, 0.03), (1, 0.0)], 1.0, 5),
        anal=("bot", 0.67, 0.77, [(0, 0.0), (0.06, 0.1), (0.4, 0.08), (1, 0.02)], 0.65, 10),
        tail=dict(spread=0.14, length=0.16, fork=0.07, rounded=False),
        pectoral=(0.19, 0.035, 0.26, 0.13, (0.4, 1.0, 0.45), 12), pelvic=(0.52, 0.03, 0.1, 0.09, (0.3, 1.0, 0.3), 9),
        back=(0.035, 0.055, 0.075), flank=(0.42, 0.45, 0.48), belly=(0.78, 0.78, 0.76), cheek=(0.48, 0.5, 0.5),
        scale=0.006, iris=(0.6, 0.6, 0.55),
        spots=[dict(col=(0.01, 0.012, 0.014), scale=55, r=0.17, v=(0.54, 1.02), u=(0.05, 0.9), keep=0.3, stretch=(1.0, 0.7, 1.0))],
        fin=dict(base=(0.17, 0.19, 0.21), tip=(0.08, 0.09, 0.1), ray=(0.05, 0.05, 0.06), edge=((0.04, 0.04, 0.05), 0.08), spots=0.12),
    ),
    # Brown trout (Salmo trutta): olive-brown back, golden flanks, black spots and red spots with pale rings.
    "Trout": dict(
        L=0.42, caudal=0.13,
        top=[(0, 0.0), (0.03, 0.03), (0.1, 0.07), (0.22, 0.1), (0.38, 0.115), (0.55, 0.105), (0.72, 0.075), (0.86, 0.048), (0.94, 0.044), (1, 0.052)],
        bot=[(0, -0.012), (0.04, -0.04), (0.14, -0.075), (0.3, -0.098), (0.46, -0.102), (0.62, -0.088), (0.76, -0.062), (0.88, -0.044), (1, -0.05)],
        wid=[(0, 0.006), (0.05, 0.035), (0.18, 0.06), (0.38, 0.066), (0.6, 0.052), (0.8, 0.03), (0.93, 0.017), (1, 0.012)],
        eye=(0.075, 0.021, 0.66), gill=0.205, mouth=(0.1, 0.4),
        dorsal=[("top", 0.38, 0.52, [(0, 0.0), (0.06, 0.135), (0.35, 0.12), (1, 0.035)], 0.65, 12)],
        adipose=("top", 0.8, 0.87, [(0, 0.0), (0.25, 0.028), (0.75, 0.034), (1, 0.0)], 1.0, 5),
        anal=("bot", 0.65, 0.75, [(0, 0.0), (0.06, 0.11), (0.4, 0.09), (1, 0.025)], 0.6, 10),
        tail=dict(spread=0.13, length=0.165, fork=0.1, rounded=False),
        pectoral=(0.2, 0.035, 0.24, 0.14, (0.4, 1.0, 0.45), 12), pelvic=(0.5, 0.03, 0.1, 0.1, (0.3, 1.0, 0.3), 9),
        back=(0.07, 0.06, 0.025), flank=(0.42, 0.3, 0.1), belly=(0.72, 0.62, 0.36), cheek=(0.5, 0.38, 0.16),
        scale=0.006, iris=(0.55, 0.42, 0.12),
        spots=[dict(col=(0.012, 0.01, 0.008), scale=60, r=0.19, v=(0.42, 1.05), u=(0.04, 0.95), keep=0.35),
               dict(col=(0.48, 0.05, 0.02), scale=38, r=0.13, v=(0.36, 0.62), u=(0.2, 0.9), keep=0.55,
                    halo=(0.78, 0.72, 0.55), off=(3.3, 1.1, 0.7))],
        fin=dict(base=(0.3, 0.22, 0.1), tip=(0.18, 0.13, 0.06), ray=(0.12, 0.08, 0.04), edge=((0.7, 0.62, 0.45), 0.06), spots=0.35),
    ),
    # Grayling (Thymallus thymallus): small mouth, big eye, huge purple sail of a dorsal fin, silver-violet sides.
    "Grayling": dict(
        L=0.4, caudal=0.15,
        top=[(0, 0.0), (0.03, 0.025), (0.1, 0.055), (0.22, 0.095), (0.35, 0.11), (0.5, 0.1), (0.7, 0.07), (0.85, 0.042), (0.94, 0.038), (1, 0.046)],
        bot=[(0, -0.01), (0.04, -0.035), (0.14, -0.07), (0.3, -0.095), (0.45, -0.098), (0.62, -0.084), (0.78, -0.056), (0.9, -0.04), (1, -0.045)],
        wid=[(0, 0.006), (0.05, 0.03), (0.18, 0.052), (0.38, 0.058), (0.6, 0.046), (0.8, 0.026), (0.93, 0.015), (1, 0.011)],
        eye=(0.07, 0.026, 0.64), gill=0.18, mouth=(0.045, 0.42),
        dorsal=[("top", 0.28, 0.58, [(0, 0.03), (0.08, 0.13), (0.45, 0.17), (0.85, 0.2), (1, 0.09)], 0.45, 20)],
        adipose=("top", 0.81, 0.87, [(0, 0.0), (0.3, 0.025), (0.7, 0.028), (1, 0.0)], 1.0, 5),
        anal=("bot", 0.66, 0.77, [(0, 0.0), (0.06, 0.09), (0.4, 0.08), (1, 0.025)], 0.6, 10),
        tail=dict(spread=0.15, length=0.18, fork=0.32, rounded=False),
        pectoral=(0.19, 0.035, 0.22, 0.13, (0.4, 1.0, 0.45), 12), pelvic=(0.5, 0.03, 0.1, 0.11, (0.3, 1.0, 0.3), 10),
        back=(0.045, 0.05, 0.05), flank=(0.3, 0.29, 0.33), belly=(0.7, 0.68, 0.66), cheek=(0.45, 0.4, 0.3),
        scale=0.011, iris=(0.6, 0.45, 0.2), lines=0.25,
        spots=[dict(col=(0.015, 0.012, 0.012), scale=45, r=0.12, v=(0.38, 0.8), u=(0.12, 0.45), keep=0.6)],
        fin=dict(base=(0.16, 0.07, 0.11), tip=(0.22, 0.08, 0.12), ray=(0.06, 0.03, 0.04), edge=((0.5, 0.07, 0.05), 0.1), spots=0.5),
    ),
    # Pike (Esox lucius): long, flat duck-bill snout, dorsal and anal fins far back, rows of pale bean spots.
    "Pike": dict(
        L=0.85, caudal=0.12,
        top=[(0, 0.0), (0.06, 0.016), (0.14, 0.035), (0.26, 0.055), (0.45, 0.068), (0.65, 0.07), (0.8, 0.058), (0.91, 0.044), (1, 0.05)],
        bot=[(0, -0.008), (0.06, -0.02), (0.16, -0.045), (0.34, -0.066), (0.55, -0.07), (0.72, -0.06), (0.88, -0.04), (1, -0.045)],
        wid=[(0, 0.012), (0.06, 0.028), (0.16, 0.042), (0.4, 0.052), (0.65, 0.044), (0.85, 0.025), (1, 0.013)],
        eye=(0.125, 0.016, 0.78), gill=0.27, mouth=(0.135, 0.42),
        dorsal=[("top", 0.71, 0.86, [(0, 0.0), (0.1, 0.1), (0.5, 0.115), (1, 0.07)], 0.75, 14)],
        adipose=None,
        anal=("bot", 0.74, 0.87, [(0, 0.0), (0.1, 0.09), (0.5, 0.1), (1, 0.06)], 0.75, 12),
        tail=dict(spread=0.12, length=0.15, fork=0.12, rounded=False),
        pectoral=(0.27, 0.03, 0.2, 0.1, (0.4, 1.0, 0.4), 11), pelvic=(0.55, 0.03, 0.08, 0.09, (0.3, 1.0, 0.25), 9),
        back=(0.03, 0.04, 0.012), flank=(0.1, 0.13, 0.04), belly=(0.7, 0.66, 0.5), cheek=(0.2, 0.2, 0.08),
        scale=0.007, iris=(0.6, 0.5, 0.15), bars=0.35,
        spots=[dict(col=(0.42, 0.42, 0.2), scale=34, r=0.33, v=(0.3, 0.88), u=(0.2, 0.97), keep=0.15, stretch=(1.0, 0.45, 1.0))],
        fin=dict(base=(0.3, 0.14, 0.05), tip=(0.38, 0.17, 0.06), ray=(0.15, 0.07, 0.03), edge=((0.3, 0.12, 0.04), 0.0), spots=0.55),
    ),
    # Burbot (Lota lota): broad flat head, one chin barbel, long low second dorsal and anal fins, marbled skin.
    "Burbot": dict(
        L=0.55, caudal=0.1,
        top=[(0, 0.0), (0.04, 0.025), (0.13, 0.05), (0.28, 0.068), (0.48, 0.066), (0.7, 0.052), (0.86, 0.038), (1, 0.03)],
        bot=[(0, -0.01), (0.04, -0.03), (0.13, -0.055), (0.3, -0.066), (0.5, -0.058), (0.7, -0.043), (0.86, -0.03), (1, -0.025)],
        wid=[(0, 0.02), (0.05, 0.045), (0.18, 0.065), (0.38, 0.058), (0.6, 0.04), (0.8, 0.022), (1, 0.012)],
        eye=(0.07, 0.014, 0.74), gill=0.17, mouth=(0.085, 0.42), barbel=True,
        dorsal=[("top", 0.36, 0.44, [(0, 0.0), (0.2, 0.05), (1, 0.02)], 0.5, 8),
                ("top", 0.47, 0.97, [(0, 0.02), (0.08, 0.055), (0.9, 0.055), (1, 0.03)], 0.35, 28)],
        adipose=None,
        anal=("bot", 0.5, 0.97, [(0, 0.015), (0.08, 0.05), (0.9, 0.05), (1, 0.03)], 0.35, 26),
        tail=dict(spread=0.07, length=0.11, fork=0.0, rounded=True),
        pectoral=(0.2, 0.035, 0.36, 0.09, (0.45, 1.0, 0.2), 12), pelvic=(0.15, 0.02, 0.06, 0.07, (0.25, 1.0, 0.35), 6),
        back=(0.05, 0.04, 0.018), flank=(0.12, 0.1, 0.045), belly=(0.42, 0.38, 0.26), cheek=(0.1, 0.08, 0.035),
        scale=0.0, iris=(0.35, 0.3, 0.12), marble=((0.17, 0.14, 0.06), 0.35),
        spots=[],
        fin=dict(base=(0.12, 0.1, 0.045), tip=(0.08, 0.065, 0.03), ray=(0.05, 0.04, 0.02), edge=((0.04, 0.03, 0.02), 0.08), spots=0.6),
    ),
}


# ================================================================= shape helpers

def curve(pts, t):
    """Catmull-Rom through (t, value) points."""
    t = min(max(t, pts[0][0]), pts[-1][0])
    i = next((k for k in range(len(pts) - 1) if pts[k + 1][0] >= t), len(pts) - 2)
    p0, p1, p2 = pts[max(i - 1, 0)], pts[i], pts[i + 1]
    p3 = pts[min(i + 2, len(pts) - 1)]
    u = (t - p1[0]) / max(1e-6, p2[0] - p1[0])
    m1 = (p2[1] - p0[1]) / max(1e-6, p2[0] - p0[0]) * (p2[0] - p1[0])
    m2 = (p3[1] - p1[1]) / max(1e-6, p3[0] - p1[0]) * (p2[0] - p1[0])
    u2, u3 = u * u, u * u * u
    return (2 * u3 - 3 * u2 + 1) * p1[1] + (u3 - 2 * u2 + u) * m1 + (-2 * u3 + 3 * u2) * p2[1] + (u3 - u2) * m2


def lin(pts, s):
    s = min(max(s, pts[0][0]), pts[-1][0])
    for k in range(len(pts) - 1):
        if pts[k + 1][0] >= s:
            u = (s - pts[k][0]) / max(1e-6, pts[k + 1][0] - pts[k][0])
            return pts[k][1] + (pts[k + 1][1] - pts[k][1]) * u
    return pts[-1][1]


class Body:
    def __init__(self, sp):
        self.sp = sp
        self.Lb = sp["L"] * (1.0 - sp["caudal"])
        self.y0 = -sp["L"] / 2

    def y(self, t):
        return self.y0 + t * self.Lb

    def top(self, t): return curve(self.sp["top"], t) * self.Lb
    def bot(self, t): return curve(self.sp["bot"], t) * self.Lb
    def wid(self, t): return max(0.0015, curve(self.sp["wid"], t) * self.Lb)

    def point(self, t, a):
        """Surface point at t along the body, angle a around it (0 = +x side, pi/2 = back)."""
        top, bot, w = self.top(t), self.bot(t), self.wid(t)
        mid, hh = (top + bot) / 2, max(0.0015, (top - bot) / 2)
        s, c = math.sin(a), math.cos(a)
        z = mid + hh * math.copysign(abs(s) ** 0.85, s)
        # egg section: narrow ridge on the back, full belly
        x = w * math.copysign(abs(c) ** 0.75, c) * (1.0 - 0.32 * max(0.0, s) ** 1.5) * (1.0 + 0.08 * max(0.0, -s))
        mt, mv = self.sp["mouth"]
        if t < mt:   # the mouth slit cuts into the snout
            v = (s + 1) / 2
            k = math.exp(-((v - mv) / 0.05) ** 2) * (1 - t / mt)
            x *= 1 - 0.35 * k
        return Vector((x, self.y(t), z))

    @staticmethod
    def angle_for_v(v):
        return math.asin(max(-1.0, min(1.0, v * 2 - 1)))


def _assign(faces, uv, aux, lookup):
    for f in faces:
        for loop in f.loops:
            loop[uv].uv = (0.0, 0.0)
            loop[aux].uv = lookup[loop.vert]


def build_body(bm, body, uv, aux, rings=56, seg=30):
    lookup, faces, grid = {}, [], []
    for i in range(rings + 1):
        t = (i / rings) ** 1.25            # denser near the head
        row = []
        for j in range(seg):
            a = 2 * math.pi * j / seg
            vt = bm.verts.new(body.point(t, a))
            lookup[vt] = (t, (math.sin(a) + 1) / 2)
            row.append(vt)
        grid.append(row)
    for i in range(rings):
        for j in range(seg):
            faces.append(bm.faces.new((grid[i][j], grid[i][(j + 1) % seg], grid[i + 1][(j + 1) % seg], grid[i + 1][j])))
    tip = bm.verts.new((0, body.y0 - 0.006 * body.Lb, (body.top(0) + body.bot(0)) / 2))
    lookup[tip] = (0.0, 0.5)
    cen = bm.verts.new(sum((v.co for v in grid[-1]), Vector()) / seg)
    lookup[cen] = (1.0, 0.5)
    for j in range(seg):
        faces.append(bm.faces.new((grid[0][(j + 1) % seg], grid[0][j], tip)))
        faces.append(bm.faces.new((grid[-1][j], grid[-1][(j + 1) % seg], cen)))
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    _assign(faces, uv, aux, lookup)


def fin(bm, uv, aux, base, tips, normal, uid, rows=6, pleat=0.0, thick=0.0012, mat=1):
    """Two-sided pleated membrane from base points to tip points (one ray per point)."""
    n = len(base)
    normal = normal.normalized()
    lookup, faces = {}, []
    for side in (1, -1):
        grid = []
        for i in range(n):
            col = []
            for j in range(rows + 1):
                f = j / rows
                p = base[i].lerp(tips[i], f)
                p = p + normal * (side * thick * 0.5 * (1 - 0.6 * f) + pleat * (1 if i % 2 else -1) * f * (tips[i] - base[i]).length)
                vt = bm.verts.new(p)
                lookup[vt] = (uid + i * 0.1, f)
                col.append(vt)
            grid.append(col)
        for i in range(n - 1):
            for j in range(rows):
                q = [grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]]
                fc = bm.faces.new(q)
                fc.material_index = mat
                fc.normal_update()
                if fc.normal.dot(normal) * side < 0:       # front faces look along +normal, back faces the other way
                    fc.normal_flip()
                faces.append(fc)
    _assign(faces, uv, aux, lookup)


def median_fin(bm, body, uv, aux, spec, uid):
    edge, ta, tb, heights, rake, n = spec
    sign = 1 if edge == "top" else -1
    base, tips = [], []
    for i in range(n):
        s = i / (n - 1)
        t = ta + (tb - ta) * s
        z = (body.top(t) if sign > 0 else body.bot(t)) * 0.97
        b = Vector((0, body.y(t), z))
        h = lin(heights, s) * body.Lb
        d = Vector((0, rake, sign)).normalized()
        base.append(b)
        tips.append(b + d * max(h, 0.0005))
    fin(bm, uv, aux, base, tips, Vector((1, 0, 0)), uid, pleat=0.05 if n > 6 else 0.0)


def paired_fin(bm, body, uv, aux, spec, uid):
    t0, blen, v, length, d, n = spec
    for side in (1, -1):
        base, tips = [], []
        for i in range(n):
            s = i / (n - 1)
            t = t0 + blen * 0.3 * s
            ai = Body.angle_for_v(min(0.98, max(0.02, v + (0.5 - s) * blen * 3)))
            p = body.point(t, ai if side > 0 else math.pi - ai)
            p.x *= 0.96
            base.append(p)
            # leading rays longest, trailing short: a rounded paddle
            ln = length * body.Lb * (0.45 + 0.55 * math.sin(math.pi * (0.15 + 0.7 * (1 - s))) ** 0.7)
            dd = Vector((side * d[0], d[1], -d[2])).normalized()
            dd = (dd + Vector((0, 0, -0.25 * s))).normalized()
            tips.append(p + dd * ln)
        nrm = (base[-1] - base[0]).cross(tips[0] - base[0])
        fin(bm, uv, aux, base, tips, nrm * side, uid + (side + 1) * 0.6, pleat=0.04)


def caudal_fin(bm, body, uv, aux, tail, uid, n=15):
    y = body.y(1.0) - 0.01 * body.Lb
    zt, zb = body.top(1.0), body.bot(1.0)
    mid = (zt + zb) / 2
    base, tips = [], []
    for i in range(n):
        s = i / (n - 1)
        base.append(Vector((0, y, zb + (zt - zb) * s)))
        spread = (s * 2 - 1) * tail["spread"] * body.Lb
        if tail["rounded"]:
            ln = tail["length"] * (0.75 + 0.25 * math.sin(math.pi * s))
        else:
            ln = tail["length"] * (1 - tail["fork"] * math.exp(-((s - 0.5) / 0.2) ** 2)) * (0.88 + 0.12 * abs(2 * s - 1))
        tips.append(Vector((0, body.y(1.0) + ln * body.Lb, mid + spread)))
    fin(bm, uv, aux, base, tips, Vector((1, 0, 0)), uid, rows=7, pleat=0.035)


def eyes(bm, body, uv, aux):
    t, r, v = body.sp["eye"]
    r *= body.Lb
    a = Body.angle_for_v(v)
    for side in (1, -1):
        p = body.point(t, a if side > 0 else math.pi - a)
        c = Vector((p.x - side * 0.3 * r, p.y, p.z))
        made = bmesh.ops.create_icosphere(bm, subdivisions=3, radius=r)
        vs = made['verts']
        for vt in vs:
            vt.co = Vector((vt.co.x * 0.55, vt.co.y, vt.co.z)) + c
        for f in {f for vt in vs for f in vt.link_faces}:
            f.material_index = 2
            for loop in f.loops:
                d = loop.vert.co - c
                loop[uv].uv = (0.0, 0.0)
                loop[aux].uv = (0.5 + d.y / (2.2 * r) * side, 0.5 + d.z / (2.2 * r))


def barbel(bm, body, uv, aux):
    t = 0.035
    p = Vector((0, body.y(t), body.bot(t) * 0.98))
    made = bmesh.ops.create_cone(bm, cap_ends=False, segments=6, radius1=0.006 * body.Lb, radius2=0.0012 * body.Lb, depth=0.06 * body.Lb)
    rot = Matrix.Rotation(math.radians(160), 4, 'X')
    for vt in made['verts']:
        vt.co = rot @ (vt.co + Vector((0, 0, 0.03 * body.Lb))) + p
    for f in {f for vt in made['verts'] for f in vt.link_faces}:
        f.material_index = 1
        for loop in f.loops:
            loop[uv].uv = (0.0, 0.0)
            loop[aux].uv = (0.05, 0.5)


def fish_mesh(sp):
    body = Body(sp)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")      # first channel: the baked textures in Unity
    aux = bm.loops.layers.uv.new("AuxUV")     # painting coordinates, removed before export
    build_body(bm, body, uv, aux)
    uid = 1.0
    for spec in sp["dorsal"]:
        median_fin(bm, body, uv, aux, spec, uid); uid += 3.0
    if sp["adipose"]:
        median_fin(bm, body, uv, aux, sp["adipose"], uid); uid += 3.0
    median_fin(bm, body, uv, aux, sp["anal"], uid); uid += 3.0
    caudal_fin(bm, body, uv, aux, sp["tail"], uid); uid += 3.0
    paired_fin(bm, body, uv, aux, sp["pectoral"], uid); uid += 3.0
    paired_fin(bm, body, uv, aux, sp["pelvic"], uid); uid += 3.0
    eyes(bm, body, uv, aux)
    if sp.get("barbel"):
        barbel(bm, body, uv, aux)
    return bm


# ================================================================= materials

def auxuv(nt):
    n = nt.nodes.new('ShaderNodeUVMap'); n.uv_map = "AuxUV"
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(n.outputs['UV'], sep.inputs[0])
    return sep.outputs[0], sep.outputs[1]


def band(nt, x, a, b, soft=0.04):
    return _m(nt, 'MULTIPLY', mrange(nt, x, a - soft, a, 0.0, 1.0, True), mrange(nt, x, b, b + soft, 1.0, 0.0, True))


def body_material(name, sp, cooked=False):
    m, nt, bsdf = node_mat(name)
    u, v = auxuv(nt)
    L = sp["L"]
    o = ocoords(nt)
    col = ramp(nt, v, [(0.0, sp["belly"]), (0.3, sp["belly"]), (0.5, sp["flank"]), (0.66, sp["flank"]), (0.86, sp["back"]), (1.0, sp["back"])])
    n1 = noise3(nt, o, 7.0 / L, 4.0, 0.55)          # soft blotches so the colour is never flat
    col = mixc(nt, 0.35, col, n1.outputs['Fac'], 'OVERLAY')
    gt = sp["gill"]
    head = mrange(nt, u, gt - 0.01, gt + 0.01, 1.0, 0.0, True)
    col = mixc(nt, _m(nt, 'MULTIPLY', head, _m(nt, 'MULTIPLY', band(nt, v, 0.25, 0.62, 0.08), 0.55)), col, sp["cheek"])
    if sp.get("lines"):        # grayling: fine dark lines along the flanks
        ln = mrange(nt, _m(nt, 'SINE', _m(nt, 'MULTIPLY', v, 70.0)), 0.6, 1.0, 0.0, 1.0, True)
        col = mixc(nt, _m(nt, 'MULTIPLY', ln, _m(nt, 'MULTIPLY', band(nt, v, 0.3, 0.75), sp["lines"])), col, (0.05, 0.05, 0.06))
    if sp.get("bars"):         # pike: faint vertical bars
        br = noise3(nt, ocoords(nt, (1.0, 0.15, 1.0)), 40.0 / L, 2.0)
        bb = mrange(nt, br.outputs['Fac'], 0.5, 0.6, 0.0, 1.0, True)
        col = mixc(nt, _m(nt, 'MULTIPLY', bb, _m(nt, 'MULTIPLY', band(nt, v, 0.35, 0.85), sp["bars"])), col, (0.16, 0.2, 0.06))
    if sp.get("marble"):       # burbot: marbled skin
        mc, amt = sp["marble"]
        mn = noise3(nt, o, 16.0 / L, 6.0, 0.6, 1.2)
        mk = mrange(nt, mn.outputs['Fac'], 0.47, 0.55, 0.0, 1.0, True)
        col = mixc(nt, _m(nt, 'MULTIPLY', mk, _m(nt, 'MULTIPLY', mrange(nt, v, 0.2, 0.35), amt * 2)), col, mc)
    for s in sp["spots"]:
        vo = vor3(nt, ocoords(nt, s.get("stretch", (1.0, 1.0, 1.0)), s.get("off", (0.0, 0.0, 0.0))), s["scale"] / L)
        rnd = bw(nt, vo.outputs['Color'])
        rr = _m(nt, 'MULTIPLY', _m(nt, 'ADD', 0.6, _m(nt, 'MULTIPLY', rnd, 0.8)), s["r"])
        ratio = _m(nt, 'DIVIDE', vo.outputs['Distance'], rr)
        region = _m(nt, 'MULTIPLY', band(nt, v, *s["v"]), band(nt, u, *s["u"]))
        region = _m(nt, 'MULTIPLY', region, mrange(nt, rnd, s["keep"], s["keep"] + 0.01))
        if s.get("halo"):
            col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, ratio, 1.25, 1.6, 1.0, 0.0, True), region), col, s["halo"])
        col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, ratio, 0.8, 1.0, 1.0, 0.0, True), region), col, s["col"])
    # lateral line: a row of small pale pores
    llv = _m(nt, 'ADD', 0.6, _m(nt, 'MULTIPLY', _m(nt, 'SINE', _m(nt, 'MULTIPLY', u, 6.0)), 0.015))
    ll = mrange(nt, _m(nt, 'ABSOLUTE', _m(nt, 'SUBTRACT', v, llv)), 0.0, 0.008, 1.0, 0.0, True)
    dots = mrange(nt, _m(nt, 'SINE', _m(nt, 'MULTIPLY', u, 500.0)), 0.2, 0.6)
    ll = _m(nt, 'MULTIPLY', _m(nt, 'MULTIPLY', ll, dots), band(nt, u, gt + 0.02, 0.98))
    col = mixc(nt, _m(nt, 'MULTIPLY', ll, 0.45), col, (0.75, 0.73, 0.65))
    # gill cover edge: a curved groove with a red gill slit behind it
    vv = _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', v, 0.5), 2.0)
    du = _m(nt, 'SUBTRACT', u, _m(nt, 'SUBTRACT', gt, _m(nt, 'MULTIPLY', _m(nt, 'MULTIPLY', vv, vv), 0.05)))
    gv = band(nt, v, 0.1, 0.85, 0.03)
    groove = _m(nt, 'MULTIPLY', mrange(nt, _m(nt, 'ABSOLUTE', du), 0.0, 0.005, 1.0, 0.0, True), gv)
    slit = _m(nt, 'MULTIPLY', band(nt, du, 0.0015, 0.006, 0.002), gv)
    col = mixc(nt, _m(nt, 'MULTIPLY', groove, 0.6), col, (0.03, 0.025, 0.02))
    if not cooked:
        col = mixc(nt, _m(nt, 'MULTIPLY', slit, 0.35), col, (0.3, 0.06, 0.05))
    mt, mv = sp["mouth"]
    mouth = _m(nt, 'MULTIPLY', mrange(nt, _m(nt, 'ABSOLUTE', _m(nt, 'SUBTRACT', v, mv)), 0.0, 0.015, 1.0, 0.0, True),
               mrange(nt, u, mt - 0.012, mt, 1.0, 0.0, True))
    col = mixc(nt, mouth, col, (0.02, 0.015, 0.012))
    height = _m(nt, 'SUBTRACT', 1.0, _m(nt, 'ADD', groove, mouth))
    if sp["scale"] > 0:
        sv = vor3(nt, o, 1.0 / sp["scale"], 'DISTANCE_TO_EDGE')
        se = mrange(nt, sv.outputs['Distance'], 0.0, 0.12, 1.0, 0.0, True)
        se = _m(nt, 'MULTIPLY', se, mrange(nt, u, gt, gt + 0.03))     # no scales on the head
        col = mixc(nt, _m(nt, 'MULTIPLY', se, 0.12), col, (0.0, 0.0, 0.0))
        col = mixc(nt, _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', 1.0, se), _m(nt, 'MULTIPLY', band(nt, v, 0.0, 0.7), 0.04)), col, (1.0, 1.0, 1.0))
        height = _m(nt, 'SUBTRACT', height, _m(nt, 'MULTIPLY', se, 0.5))
    rough = mrange(nt, v, 0.0, 1.0, 0.2, 0.34)
    if cooked:
        # roasted over the fire: golden-brown skin, darker on the back, blistered black char
        col = mixc(nt, 0.55, col, ramp(nt, v, [(0.0, (0.32, 0.17, 0.06)), (0.6, (0.2, 0.09, 0.03)), (1.0, (0.1, 0.045, 0.016))]))
        col = mixc(nt, 0.9, col, (0.62, 0.36, 0.15), 'MULTIPLY')
        ch = noise3(nt, o, 18.0 / L, 6.0, 0.65)
        char = mrange(nt, ch.outputs['Fac'], 0.5, 0.64, 0.0, 1.0, True)
        col = mixc(nt, _m(nt, 'MULTIPLY', char, 0.95), col, (0.018, 0.012, 0.008))
        ed = mrange(nt, ch.outputs['Fac'], 0.44, 0.5, 0.0, 1.0, True)        # scorched rim around each char patch
        col = mixc(nt, _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', ed, char), 0.6), col, (0.07, 0.03, 0.012))
        bl = noise3(nt, o, 90.0 / L, 3.0)
        height = _m(nt, 'ADD', height, _m(nt, 'MULTIPLY', bl.outputs['Fac'], 0.6))
        rough = _m(nt, 'ADD', 0.55, _m(nt, 'MULTIPLY', char, 0.3))
    finish(nt, bsdf, col, rough, height, 0.35, 0.0006)
    return m


def fin_material(name, sp, cooked=False):
    m, nt, bsdf = node_mat(name)
    u, v = auxuv(nt)
    f = sp["fin"]
    o = ocoords(nt)
    col = ramp(nt, v, [(0.0, f["base"]), (1.0, f["tip"])])
    d = _m(nt, 'ABSOLUTE', _m(nt, 'SUBTRACT', _m(nt, 'FRACT', _m(nt, 'ADD', _m(nt, 'MULTIPLY', u, 10.0), 0.5)), 0.5))
    ray = _m(nt, 'MULTIPLY', mrange(nt, d, 0.0, 0.16, 1.0, 0.0, True), mrange(nt, v, 0.0, 0.85, 1.0, 0.4))
    col = mixc(nt, _m(nt, 'MULTIPLY', ray, 0.75), col, f["ray"])
    seg_ = mrange(nt, _m(nt, 'SINE', _m(nt, 'MULTIPLY', v, 60.0)), 0.85, 1.0)     # segmented rays
    col = mixc(nt, _m(nt, 'MULTIPLY', _m(nt, 'MULTIPLY', seg_, ray), 0.3), col, (0.8, 0.75, 0.6))
    if f["spots"] > 0:
        vo = vor3(nt, o, 90.0 / sp["L"])
        sm = _m(nt, 'MULTIPLY', mrange(nt, vo.outputs['Distance'], 0.15, 0.3, 1.0, 0.0, True),
                mrange(nt, bw(nt, vo.outputs['Color']), 1 - f["spots"], 1.01 - f["spots"]))
        col = mixc(nt, _m(nt, 'MULTIPLY', sm, 0.8), col, (0.02, 0.015, 0.012))
    ec, ew = f["edge"]
    if ew > 0:
        col = mixc(nt, mrange(nt, v, 1.0 - ew, 1.0 - ew + 0.03, 0.0, 1.0, True), col, ec)
    n1 = noise3(nt, o, 30.0 / sp["L"], 3.0)
    col = mixc(nt, 0.2, col, n1.outputs['Fac'], 'OVERLAY')
    rough = 0.4
    if cooked:
        col = mixc(nt, 0.85, col, (0.22, 0.1, 0.035), 'MULTIPLY')
        col = mixc(nt, mrange(nt, v, 0.25, 0.8), col, (0.015, 0.01, 0.007))   # burnt, brittle edges
        rough = 0.7
    finish(nt, bsdf, col, rough, ray, 0.25, 0.0004)
    return m


def eye_material(name, sp, cooked=False):
    m, nt, bsdf = node_mat(name)
    u, v = auxuv(nt)
    du, dv = _m(nt, 'SUBTRACT', u, 0.5), _m(nt, 'SUBTRACT', v, 0.5)
    d = _m(nt, 'SQRT', _m(nt, 'ADD', _m(nt, 'MULTIPLY', du, du), _m(nt, 'MULTIPLY', dv, dv)))
    if cooked:
        col = ramp(nt, d, [(0.0, (0.75, 0.72, 0.62)), (0.3, (0.65, 0.6, 0.5)), (0.45, (0.2, 0.15, 0.1))])
        rough = 0.5
    else:
        ir = sp["iris"]
        col = ramp(nt, d, [(0.0, (0.005, 0.005, 0.006)), (0.15, (0.005, 0.005, 0.006)), (0.17, ir),
                           (0.27, tuple(c * 0.55 for c in ir)), (0.33, (0.04, 0.035, 0.03)), (0.45, (0.25, 0.24, 0.22))])
        rough = 0.04
    finish(nt, bsdf, col, rough, d, 0.0, 0.0001)
    return m


def species_materials(key, cooked=False):
    sp = SPECIES[key]
    tag = "_Cooked" if cooked else ""
    return [body_material("SRC_Fish_%s%s" % (key, tag), sp, cooked), fin_material("SRC_Fish_%s_Fin%s" % (key, tag), sp, cooked),
            eye_material("SRC_Fish_%s_Eye%s" % (key, tag), sp, cooked)]


def _set_mats(ob, mats):
    ob.data.materials.clear()
    for mt in mats:
        ob.data.materials.append(mt)


def build_species(key):
    name = "SM_Fish_" + key
    _clear(name)
    _clear("HI_" + key)
    ob = mesh_object(name, fish_mesh(SPECIES[key]), collection("Fish"))
    ob.data.uv_layers.active_index = 0
    ob.data.uv_layers["UVMap"].active_render = True
    shade_smooth(ob)
    hi = duplicate(ob, "HI_" + key)
    mod = hi.modifiers.new("sub", 'SUBSURF'); mod.levels = mod.render_levels = 1
    apply_modifiers(hi)
    smart_uv(ob, angle=60, margin=0.004)
    for cooked in (False, True):
        mats = species_materials(key, cooked)
        _set_mats(ob, mats); _set_mats(hi, mats)
        bake_set(ob, hi, "Fish_%s%s" % (key, "_Cooked" if cooked else ""), size=1024, ao=True, rough=True,
                 extrusion=0.003, max_ray=0.008, ao_strength=0.45, max_smooth=0.35 if cooked else 0.75)
    ob.data.uv_layers.remove(ob.data.uv_layers["AuxUV"])
    _set_mats(ob, [bpy.data.materials["M_Fish_" + key]])
    hi.hide_render = True
    hi.hide_set(True)
    return ob


# ================================================================= salmon (user's model)

def _smoothness(img, value):
    import numpy as np
    px = np.empty(img.size[0] * img.size[1] * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    px[3::4] = value
    img.pixels.foreach_set(px)


def _import_salmon(path, tag):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        if o.type == 'MESH' and ("_Ray_" in o.name or "Glint" in o.name):
            bpy.data.objects.remove(o, do_unlink=True)
    meshes = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
    select_only(*meshes)
    for o in meshes:
        o.select_set(True)
    # the active mesh keeps its UV layers in the join: use the textured body, not a fin without UVs
    bpy.context.view_layer.objects.active = max(meshes, key=lambda o: (len(o.data.uv_layers) > 0, len(o.data.polygons)))
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.join()
    hi = bpy.context.view_layer.objects.active
    hi.name = "HI_Salmon_" + tag
    for o in [o for o in bpy.data.objects if o not in before and o.type != 'MESH']:
        bpy.data.objects.remove(o, do_unlink=True)
    # model: head -X, up +Z, 3.93 units long -> head -Y, 0.75 m (a grown Atlantic salmon)
    s = 0.75 / max(hi.dimensions)
    apply_transform(hi)
    from mathutils import Matrix
    hi.data.transform(Matrix.Rotation(math.radians(90), 4, 'Z') @ Matrix.Scale(s, 4))
    c = sum((Vector(b) for b in hi.bound_box), Vector()) / 8
    hi.data.transform(__import__("mathutils").Matrix.Translation(-c))
    return hi


def build_salmon():
    hi = _import_salmon(SALMON_RAW, "Raw")
    hic = _import_salmon(SALMON_COOKED, "Cooked")
    ob = duplicate(hi, "SM_Fish_Salmon", collection("Fish"))
    select_only(ob)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=0.0005)
    bpy.ops.object.mode_set(mode='OBJECT')
    decimate(ob, min(1.0, 6000.0 / max(1, tris(ob))))
    while ob.data.uv_layers:
        ob.data.uv_layers.remove(ob.data.uv_layers[0])
    ob.data.uv_layers.new(name="UVMap")
    ob.data.materials.clear()
    ob.data.materials.append(node_mat("TMP_Salmon")[0])
    smart_uv(ob, angle=60, margin=0.006)
    shade_smooth(ob)
    out = {}
    for tag, src in (("", hi), ("_Cooked", hic)):
        col = new_image("T_Fish_Salmon%s_BaseColor" % tag, 1024, alpha=True)
        bake(ob, src, 'DIFFUSE', col, extrusion=0.01, max_ray=0.03)
        _smoothness(col, 0.6 if not tag else 0.3)
        save_png(col, col.name)
        out[tag] = col
    nor = new_image("T_Fish_Salmon_Normal", 1024, non_color=True, color=(0.5, 0.5, 1.0, 1.0))
    bake(ob, hi, 'NORMAL', nor, extrusion=0.01, max_ray=0.03)
    save_png(nor, nor.name)
    import shutil
    shutil.copy(os.path.join(TEX_DIR, nor.name + ".png"), os.path.join(TEX_DIR, "T_Fish_Salmon_Cooked_Normal.png"))
    ob.data.materials.clear()
    ob.data.materials.append(baked_material("M_Fish_Salmon", out[""], nor))
    hi.hide_render = hic.hide_render = True
    hi.hide_set(True); hic.hide_set(True)
    return ob


def build_fish(keys=None):
    res = {}
    # build_salmon() (the user's GLB) stays available; the procedural salmon matches the other species
    keys = keys or list(SPECIES)
    obs = [build_species(k) for k in keys]
    for ob in obs:
        export_fbx([ob], "Animals/%s.fbx" % ob.name)
        res[ob.name] = (tris(ob), tuple(round(d, 3) for d in ob.dimensions))
    preview(obs, "Fish_All.png")
    save_blend("SM_Fish")
    return res


def preview(obs, file, size=(1000, 820)):
    """All fish at the same length, seen from their left side."""
    for i, ob in enumerate(obs):
        s = 1.0 / max(ob.dimensions)
        ob.scale = (s, s, s)
        ob.location = (0, (i % 2 - 0.5) * 1.2, -(i // 2) * 0.55)
        ob.hide_render = False
    stage(ground=False)
    w = bpy.context.scene.world
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs[0].default_value = (0.3, 0.33, 0.36, 1)
    cam = bpy.data.objects.get("LE_FishCam") or link(bpy.data.objects.new("LE_FishCam", bpy.data.cameras.new("LE_FishCam")))
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = 2.75
    rows = (len(obs) + 1) // 2
    cam.location = (4.0, 0, -(rows - 1) * 0.55 / 2)
    cam.rotation_euler = (math.radians(90), 0, math.radians(90))
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.cycles.samples = 48
    try:
        sc.cycles.use_denoising = True
    except Exception:
        pass
    sc.render.filepath = os.path.join(SHOT_DIR, file)
    bpy.ops.render.render(write_still=True)
    for ob in obs:
        ob.scale = (1, 1, 1); ob.location = (0, 0, 0)


print("le_fish loaded")
