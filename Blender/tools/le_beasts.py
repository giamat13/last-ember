"""Animals with real anatomy, real fur and a real gait. One table per animal (le_beasts_data.py) drives everything: lofts (elliptical
sections along a bone or muscle) are melted into one skin; the same lofts tell which way the hair lies, which bone moves the skin and
where the picture is cut. 80 000 locks of hair are laid on the skin and baked into the picture; loose locks (cards) break the outline.

blender -b -Y --python Blender/tools/le_beasts.py -- <shape|fur|rig> reindeer [...]
Points are in Unity space: +z forward, +y up, animal's right = +x, ground at y = 0. Only x >= 0 is written, the other half is its mirror."""
import os, sys, time
import numpy as np

_H = os.path.dirname(os.path.abspath(__file__))
exec(open(os.path.join(_H, "le_rebake.py")).read().split('if __name__ == "__main__"')[0], globals())
import openvdb
SHOTS = os.path.join(REPO, "Tools", "dev", "gfx", "shots")
T0 = time.time()


def say(*a):
    print("BEAST %5.0fs" % (time.time() - T0), *a, flush=True)


# ---------------------------------------------------------------- lofts and their melted skin

class Loft:
    """st: rows (x, y, z, half width across, half width the other way), from where the hair starts to where it points."""
    def __init__(self, part, st, k=0.03, chain="Body", lat=(1, 0, 0), sub=6, carve=False, hard=None):
        self.part, self.k, self.chain, self.carve, self.hard = part, k, chain, carve, hard
        s = np.array(st, float)
        if len(s) == 1:
            s = np.vstack([s, s]); s[1, 2] += 1e-4
        P = np.vstack([2 * s[0] - s[1], s, 2 * s[-1] - s[-2]]); out = []
        for i in range(1, len(P) - 2):
            for t in np.arange(sub) / sub:
                a, b, c, d = P[i - 1:i + 3]
                q = .5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)
                q[3:] = np.clip(q[3:], np.minimum(b, c)[3:], np.maximum(b, c)[3:]); out.append(q)
        out.append(P[-2]); s = np.array(out); self.s = s
        self.A, self.B = s[:-1, :3], s[1:, :3]; self.ra, self.rb = s[:-1, 3:], s[1:, 3:]
        ab = self.B - self.A; self.l2 = (ab ** 2).sum(1); self.ab = ab; self.T = ab / np.sqrt(self.l2)[:, None]
        L = np.array(lat, float)[None] - self.T * (self.T @ np.array(lat, float))[:, None]
        self.L = L / np.linalg.norm(L, axis=1)[:, None]; self.D = np.cross(self.T, self.L)
        for n in ('A', 'B', 'ra', 'rb', 'l2', 'ab', 'T', 'L', 'D'):
            setattr(self, n, getattr(self, n).astype(np.float32))
        r = s[:, 3:].max(1)[:, None]; self.lo, self.hi = (s[:, :3] - r).min(0).astype(np.float32), (s[:, :3] + r).max(0).astype(np.float32)
        self.pair = abs(s[:, 0]).max() > 1e-6; self.near_mid = self.pair and (s[:, 0] - s[:, 3]).min() < k

    def dist(self, P, info=False):
        """Distance to the loft; info: also the axis direction there and the side of the axis (-1..1)."""
        out = np.empty(len(P), np.float32); tan = np.empty((len(P), 3), np.float32) if info else None; sd = np.empty(len(P), np.float32) if info else None
        for a in range(0, len(P), 60000):
            p = P[a:a + 60000, None, :]; ap = p - self.A[None]
            t = np.clip((ap * self.ab[None]).sum(2) / self.l2[None], 0, 1)[..., None]
            o = ap - t * self.ab[None]; r = self.ra[None] + (self.rb - self.ra)[None] * t
            ol, od, ot = (o * self.L[None]).sum(2), (o * self.D[None]).sum(2), (o * self.T[None]).sum(2); rl, rd = r[..., 0], r[..., 1]; rt = np.minimum(rl, rd)
            k0 = np.sqrt((ol / rl) ** 2 + (od / rd) ** 2 + (ot / rt) ** 2); k1 = np.sqrt((ol / rl ** 2) ** 2 + (od / rd ** 2) ** 2 + (ot / rt ** 2) ** 2)
            d = (k0 - 1) * np.where(k1 > 1e-6, k0 / np.maximum(k1, 1e-6), rt); i = d.argmin(1); q = np.arange(len(i))
            out[a:a + 60000] = d[q, i]
            if info:
                tan[a:a + 60000] = self.T[i]; sd[a:a + 60000] = ol[q, i] / rl[q, i]
        return out if not info else (out, tan, sd)

    def fast(self, P, pad):
        """dist, but points far from the loft only get the way to its box."""
        far = np.maximum(np.maximum(self.lo - P, P - self.hi), 0); out = np.sqrt((far ** 2).sum(1)).astype(np.float32) + pad * 0.5; m = out < pad * 1.5
        if m.any():
            out[m] = self.dist(P[m])
        return out


def smin(a, b, k):
    h = np.maximum(k - abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * k * 0.25


MIR = np.array((-1.0, 1, 1), np.float32)


def field(lofts, P):
    d = np.full(len(P), 9.0, np.float32); Q = P.copy(); Q[:, 0] = abs(Q[:, 0])
    for L in lofts:
        pad = L.k + 0.05; e = L.fast(Q, pad)
        if L.near_mid:
            e = smin(e, L.fast(Q * MIR, pad), L.k)
        d = -smin(-d, e, L.k) if L.carve else smin(d, e, L.k)
    return np.maximum(d, -P[:, 1])


def skin(lofts, vox, name, half=True):
    """The melted lofts as a dense mesh. half: x from a little under 0."""
    lo = np.min([L.lo for L in lofts], 0) - 0.03; hi = np.max([L.hi for L in lofts], 0) + 0.03; lo[1] = -0.02
    if half:
        lo[0] = -0.02
    else:
        lo[0] = -hi[0]
    b0, b1 = np.floor(lo / vox / 8).astype(int), np.ceil(hi / vox / 8).astype(int)
    ijk = np.stack(np.meshgrid(*[np.arange(a, b) for a, b in zip(b0, b1)], indexing='ij'), -1).reshape(-1, 3)
    dc = field(lofts, ((ijk * 8 + 3.5) * vox).astype(np.float32)); r = 8 * vox * 1.35
    g = openvdb.FloatGrid(0.05); g.transform = openvdb.createLinearTransform(vox)
    for b in ijk[dc < -r]:
        g.fill(tuple(int(v) for v in b * 8), tuple(int(v) for v in b * 8 + 7), -0.05, False)
    near = ijk[abs(dc) <= r]; cell = np.stack(np.meshgrid(*[np.arange(8)] * 3, indexing='ij'), -1).reshape(-1, 3)
    for a in range(0, len(near), 800):
        bl = near[a:a + 800]; v = field(lofts, ((bl[:, None] * 8 + cell[None]).reshape(-1, 3) * vox).astype(np.float32)).reshape(-1, 8, 8, 8)
        for b, w in zip(bl, v):
            g.copyFromArray(w, ijk=tuple(int(x) for x in b * 8))
    p, q = g.convertToQuads(0.0); say(name, "blocks", len(near), "verts", len(p))
    me = bpy.data.meshes.new(name); set_mesh(me, u2b(p), q[:, ::-1])
    o = link(bpy.data.objects.new(name, me)); shade_smooth(o)
    return o


def u2b(p):
    p = np.asarray(p, np.float32)
    return np.stack([-p[:, 0], -p[:, 2], p[:, 1]], 1)


def b2u(p):
    return np.stack([-p[:, 0], p[:, 2], -p[:, 1]], 1)


def shade_smooth(o, angle=None):
    o.data.polygons.foreach_set("use_smooth", np.ones(len(o.data.polygons), bool)); o.data.update()


def set_mesh(me, co, faces):
    """faces: (n, 3) or (n, 4) indices."""
    n, k = faces.shape
    me.vertices.add(len(co)); me.vertices.foreach_set("co", np.asarray(co, np.float32).ravel())
    me.loops.add(n * k); me.loops.foreach_set("vertex_index", faces.astype(np.int32).ravel())
    me.polygons.add(n); me.polygons.foreach_set("loop_start", np.arange(0, n * k, k, dtype=np.int32))
    me.update(calc_edges=True); me.validate()


def arr(seq, name, k, t=np.float32):
    a = np.empty(len(seq) * k, t); seq.foreach_get(name, a)
    return a.reshape(-1, k) if k > 1 else a


def shoot(file, at, frm, lens=60, res=(900, 600)):
    """A picture from `frm` to `at` (Unity points)."""
    at, frm = U2B(Vector(at)), U2B(Vector(frm)); sc = bpy.context.scene
    cam = bpy.data.objects.get("cam") or link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); cam.hide_render = False; cam.hide_set(False); sc.camera = cam
    cam.data.lens = lens; cam.data.clip_start = 0.01; cam.location = frm; cam.rotation_euler = (at - frm).to_track_quat('-Z', 'Y').to_euler()
    sc.view_settings.view_transform = 'Standard'; sc.render.engine = 'CYCLES'; sc.cycles.samples = 8 if res[0] < 500 else 24; sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = res; sc.render.image_settings.file_format = 'JPEG'
    sc.render.filepath = os.path.join(SHOTS, file); bpy.ops.render.render(write_still=True)


exec(open(os.path.join(_H, "le_beasts_data.py")).read(), globals())


def shape(kind):
    """Grey clay pictures of the body, to judge the anatomy."""
    reset_scene(); K = KINDS[kind]; obs = [skin([L for L in K["lofts"] if not L.hard], K["vox"] * 1.4, "body", half=False)]
    hard = [L for L in K["lofts"] if L.hard]
    if hard:
        obs.append(skin(hard, K["vox"], "hard", half=False))
    for o, c in zip(obs, ((.35, .33, .3, 1), (.12, .1, .08, 1))):
        m, nt, b = node_mat("clay_" + o.name); inp(b, 'Base Color').default_value = c; inp(b, 'Roughness').default_value = .8; o.data.materials.append(m)
    stage(4.0).rotation_euler = (math.radians(45), math.radians(-25), 0); s = K["size"]; h = K["head"]
    shoot("be_%s_1.jpg" % kind, (0, s * .5, 0), (s * 3.6, s * .6, 0)); shoot("be_%s_2.jpg" % kind, (0, s * .5, 0), (s * 1.9, s * .9, s * 2.9))
    shoot("be_%s_3.jpg" % kind, h, (h[0] + s * .75, h[1] + s * .15, h[2] + s * .75)); shoot("be_%s_4.jpg" % kind, (0, s * .5, 0), (s * 1.6, s * .8, -s * 3.0))



# ---------------------------------------------------------------- what every point of the skin knows

def vnoise(P, size, seed=0):
    """Smooth value noise, about -1..1."""
    q = P / size + 100 + seed * 7.3; i = np.floor(q).astype(np.int64); f = q - i; f = f * f * (3 - 2 * f); out = 0
    for c in range(8):
        o = np.array((c & 1, c >> 1 & 1, c >> 2)); j = i + o; h = np.sin((j * (127.1, 311.7, 74.7)).sum(1) + seed) * 43758.5453
        out = out + (h - np.floor(h)) * np.prod(np.where(o, f, 1 - f), 1)
    return (out * 2 - 1).astype(np.float32)


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


class Know:
    """Per point (x mirrored to the right): how much of each body part, hair direction, nearest part, side of its axis, bone weights."""
    def __init__(self, K, P, soft=0.022, hard=False):
        lofts = [L for L in K["lofts"] if not L.carve and bool(L.hard) == hard]; self.K = K; self.P = P = np.asarray(P, np.float32); Q = P.copy(); Q[:, 0] = abs(Q[:, 0])
        n = len(Q); D = np.full((n, len(lofts)), 1.0, np.float32); T = np.zeros((n, len(lofts), 3), np.float32); S = np.zeros((n, len(lofts)), np.float32)
        for i, L in enumerate(lofts):
            m = (np.maximum(L.lo - Q, Q - L.hi).max(1)) < 0.12
            if m.any():
                D[m, i], T[m, i], S[m, i] = L.dist(Q[m], True)
        self.d = D.min(1); w = np.exp(-(D - D.min(1)[:, None]) / soft); w /= w.sum(1)[:, None]; self.Q, self.side = Q, S[np.arange(n), D.argmin(1)]
        parts = sorted({L.part for L in lofts}); self.w = {p: w[:, [i for i, L in enumerate(lofts) if L.part == p]].sum(1) for p in parts}
        self.near = np.array([L.part for L in lofts])[D.argmin(1)]
        f = (T * w[..., None]).sum(1); f[:, 0] *= np.where(P[:, 0] < 0, -1, 1); self.flow = f
        self.bones = {}
        for c in {L.chain for L in lofts}:
            ww = w[:, [i for i, L in enumerate(lofts) if L.chain == c]].sum(1); self._chain(c, ww, P[:, 0] < 0)

    def _chain(self, c, ww, left):
        names, J, r = self.K["chains"][c]; J = np.array(J, np.float32)
        if "{S}" in "".join(names):
            keep = step(0.0, 0.05, self.Q[:, 0]); self._add(self.K["body"], ww * (1 - keep)); ww = ww * keep
        if len(names) == 1:
            ws = [ww]
        else:
            seg = J[1:] - J[:-1]; l = np.linalg.norm(seg, axis=1); cum = np.concatenate([[0], np.cumsum(l)]); best = np.full(len(ww), 9.0, np.float32); s = np.zeros(len(ww), np.float32)
            for i in range(len(seg)):
                t = ((self.Q - J[i]) @ seg[i]) / l[i] ** 2; t = np.clip(t, -9 if i == 0 else 0, 9 if i == len(seg) - 1 else 1)
                d = np.linalg.norm(self.Q - J[i] - t[:, None] * seg[i], axis=1); m = d < best; best[m] = d[m]; s[m] = cum[i] + t[m] * l[i]
            on = [np.ones(len(ww), np.float32)] + [step(cum[i] - r[i - 1], cum[i] + r[i - 1], s) for i in range(1, len(names))] + [np.zeros(len(ww), np.float32)]
            ws = [ww * on[i] * (1 - on[i + 1]) for i in range(len(names))]
        for n, w in zip(names, ws):
            if "{S}" in n:
                self._add(n.format(S="R"), w * ~left); self._add(n.format(S="L"), w * left)
            else:
                self._add(n, w)

    def _add(self, n, w):
        self.bones[n] = self.bones.get(n, 0) + w

    def mix(self, table, default=0.0):
        """A number per part, blended."""
        return sum(w * table.get(p, default) for p, w in self.w.items())


def lin(c):
    c = np.clip(np.asarray(c, np.float32), 0, 1); return np.where(c < .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def over(a, b, w):
    return a + (np.asarray(b, np.float32) - a) * np.asarray(w)[:, None]


# ---------------------------------------------------------------- the game mesh: half a body, cut and unwrapped by body part

def cut_half(o):
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, 0), plane_no=(1, 0, 0), clear_outer=True, dist=1e-5)
    bm.to_mesh(o.data); bm.free()


def reduce(o, want, weight=None):
    """Collapse to `want` triangles; weight 0..1 per vertex: 1 keeps more."""
    m = o.modifiers.new("d", 'DECIMATE'); m.use_collapse_triangulate = True; m.ratio = min(1.0, want / max(1, tris(o)))
    if weight is not None:
        g = o.vertex_groups.new(name="keep"); lv = np.round(weight * 10).astype(int)
        for k in range(1, 11):
            i = np.nonzero(lv == k)[0]
            if len(i):
                g.add(i.tolist(), k / 10 * .9, 'REPLACE')
        m.vertex_group = "keep"; m.invert_vertex_group = True; m.vertex_group_factor = 0.5
    apply_modifiers(o); o.vertex_groups.clear()
    co = arr(o.data.vertices, "co", 3); mid = abs(co[:, 0]) < 0.0015; co[mid, 0] = 0; o.data.vertices.foreach_set("co", co.ravel()); o.data.update()


def patches(me, lab, rounds=6):
    """Labels per face, smoothed over the neighbours; a seam wherever two labels meet."""
    F = len(me.polygons); ev = arr(me.edges, "vertices", 2, np.int32); lt = arr(me.polygons, "loop_total", 1, np.int32); le = arr(me.loops, "edge_index", 1, np.int32); lf = np.repeat(np.arange(F), lt)
    o = np.argsort(le, kind="stable"); e, f = le[o], lf[o]; two = np.nonzero(e[:-1] == e[1:])[0]; A, B, E = f[two], f[two + 1], e[two]; n = lab.max() + 1
    for _ in range(rounds):
        v = np.zeros((F, n), np.int32); np.add.at(v, (A, lab[B]), 1); np.add.at(v, (B, lab[A]), 1); v[np.arange(F), lab] += 1; lab = v.argmax(1)
    s = np.zeros(len(ev), bool); s[E[lab[A] != lab[B]]] = True; me.edges.foreach_set("use_seam", s)
    return lab


def unwrap(low, K, lab, bigger):
    """bigger: size factor per label."""
    me = low.data
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    select_only(low); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.unwrap(method='ANGLE_BASED', margin=0.001); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT')
    uv = arr(me.uv_layers[0].uv, "vector", 2); f = np.repeat(bigger[lab], arr(me.polygons, "loop_total", 1, np.int32)); uv *= f[:, None]; me.uv_layers[0].uv.foreach_set("vector", uv.ravel())
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(margin=0.003, rotate=True, shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT')


def centers(o):
    return b2u(arr(o.data.polygons, "center", 3))


def flat_material(name):
    """Colour and roughness as painted on the points."""
    m, nt, b = node_mat(name)
    for at, sock in (("Col", 'Base Color'), ("Rough", 'Roughness')):
        n = nt.nodes.new('ShaderNodeAttribute'); n.attribute_name = at; nt.links.new(n.outputs['Color' if at == "Col" else 'Fac'], inp(b, sock))
    return m


def paint(me, col, rough):
    a = me.attributes.new("Col", 'FLOAT_COLOR', 'POINT'); a.data.foreach_set("color", np.concatenate([col, np.ones((len(col), 1), np.float32)], 1).astype(np.float32).ravel())
    r = me.attributes.new("Rough", 'FLOAT', 'POINT'); r.data.foreach_set("value", np.asarray(rough, np.float32))


# ---------------------------------------------------------------- hair

def scatter(o, rnd, dens, K):
    """Random points on a mesh; dens(Know at face centres) = points per square metre."""
    me = o.data; v = b2u(arr(me.vertices, "co", 3)); n = b2u(arr(me.vertices, "normal", 3)); me.calc_loop_triangles(); t = arr(me.loop_triangles, "vertices", 3, np.int32); ar = arr(me.loop_triangles, "area", 1)
    want = ar * dens(v[t].mean(1)); num = np.floor(want + rnd.rand(len(want))).astype(int); i = np.repeat(np.arange(len(t)), num)
    a, b = rnd.rand(len(i)), rnd.rand(len(i)); s = a + b > 1; a[s], b[s] = 1 - a[s], 1 - b[s]; w = np.stack([1 - a - b, a, b], 1)[..., None]
    p = (v[t[i]] * w).sum(1); nn = (n[t[i]] * w).sum(1)
    return p.astype(np.float32), (nn / np.linalg.norm(nn, axis=1)[:, None]).astype(np.float32)


def unit(a):
    return a / np.maximum(np.linalg.norm(a, axis=1), 1e-9)[:, None]


def comb(K, know, n, rnd, wild=0.12):
    """Which way each hair lies: along the part, a little down, with soft waves."""
    f = know.flow + np.array((0, -0.22, 0), np.float32); P = know.P
    f = f + np.stack([vnoise(P, .09, 1), vnoise(P, .09, 2), vnoise(P, .09, 3)], 1) * 0.22 + rnd.normal(0, wild, f.shape)
    return unit(f - n * (f * n).sum(1)[:, None])


def strands(K, body, seed=4):
    rnd = np.random.RandomState(seed); lofts = [L for L in K["lofts"] if not L.hard]; bare = K.get("bare", lambda q: np.zeros(len(q)))

    def dens(c):
        k = Know(K, c); L = k.mix(K["hair"]); return K.get("cover", 3.0) / (L * width(L))

    def width(L):
        return (0.0009 + 0.020 * L * np.minimum(1, .06 / L)) * K.get("thick", 1.0)
    p, n = scatter(body, rnd, dens, K); keep = rnd.rand(len(p)) > bare(p); p, n = p[keep], n[keep]; k = Know(K, p); L = k.mix(K["hair"]) * rnd.uniform(.7, 1.15, len(p)); f = comb(K, k, n, rnd); N = len(p); say("locks", N)
    lift = np.clip(L * .10, .0008, K.get("puff", .006)) * rnd.uniform(.35, 1.25, N) * (1 + .5 * vnoise(p, .035, 5)); w = width(L) * rnd.uniform(.6, 1.4, N) / 2; rows, q, m = [], p.copy(), 5
    for i in range(m):
        u = i / (m - 1); side = unit(np.cross(f, n)); h = lift * (0.15 + 1.6 * u - .75 * u * u); ww = w * (.75, 1, .95, .7, .12)[i]
        rows.append((q + n * h[:, None], side, ww))
        if i < m - 1:
            q = q + f * (L / (m - 1))[:, None]; q = q - n * np.clip(field(lofts, q.astype(np.float32)), -.02, .02)[:, None]
    co = np.stack([r[0] + s * r[1] * r[2][:, None] for r in rows for s in (-1, 1)], 1); nor = np.stack([unit(n + s * r[1] * .75) for r in rows for s in (-1, 1)], 1); C = 2 * m
    faces = (np.arange(N)[:, None, None] * C + np.array([[2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1] for i in range(m - 1)])[None]).reshape(-1, 4)
    base = lin(K["coat"](k)); tone = rnd.uniform(.72, 1.28, N)[:, None] * (1 + .10 * vnoise(p, .02, 9))[:, None]; warm = 1 + rnd.normal(0, .05, (N, 1)) * np.array((1, 0, -1))
    ramp_ = np.array((.40, .72, 1.0, 1.12, 1.05) if not K.get("dark_tips") else (.5, .95, 1.12, .8, .42)); col = (base * tone * warm)[:, None, :] * np.repeat(ramp_, 2)[None, :, None]
    me = bpy.data.meshes.new("hair"); set_mesh(me, u2b(co.reshape(-1, 3)), faces); paint(me, np.clip(col, 0, 1).reshape(-1, 3), np.full(N * C, .72))
    o = link(bpy.data.objects.new("hair", me)); shade_smooth(o); me.normals_split_custom_set_from_vertices(u2b(nor.reshape(-1, 3)).tolist())
    return o


# ---------------------------------------------------------------- build

CACHE = os.path.join(REPO, "Tools", "dev", "gfx", "models")


def fur(kind):
    """Body, hair and picture; the half game mesh is kept in Tools/dev/gfx/models/beast_<kind>.blend for `rig`."""
    K = KINDS[kind]; name = kind.capitalize(); kept = os.path.join(CACHE, "skin_%s.blend" % kind); os.makedirs(CACHE, exist_ok=True)
    if os.environ.get("SKIN") and os.path.exists(kept):                   # same shape as last time: only the coat or the cut changed
        bpy.ops.wm.open_mainfile(filepath=kept); body = bpy.data.objects["body"]; hard = [o for o in bpy.data.objects if o.name.startswith("hard_")]
    else:
        reset_scene(); body = skin([L for L in K["lofts"] if not L.hard], K["vox"], "body"); hard = [skin([L for L in K["lofts"] if L.hard == h], K["vox"] * K.get("fine", {}).get(h, .75), "hard_" + h) for h in sorted({L.hard for L in K["lofts"] if L.hard})]
        bpy.ops.wm.save_as_mainfile(filepath=kept, check_existing=False)
    mat = flat_material("paint")
    lows = []; soft = [L for L in K["lofts"] if not L.hard]
    for o in [body] + hard:
        lo = duplicate(o, "low_" + o.name); cut_half(lo); P = b2u(arr(lo.data.vertices, "co", 3))
        if o is body:
            k = Know(K, P); reduce(lo, K["tris"]["body"], np.clip(k.mix(K["detail"]), 0, 1)); k = Know(K, centers(lo)); names = K["patch"]
            lab = np.array([names[p][0] if len(names[p]) == 1 or s < 0 else names[p][1] for p, s in zip(k.near, k.side)])
        else:
            h = o.name[5:]; bm = bmesh.new(); bm.from_mesh(lo.data); bm.verts.ensure_lookup_table(); d = field(soft, P)                 # what the skin hides is dropped
            bmesh.ops.delete(bm, geom=[v for v, x in zip(bm.verts, d) if x < -K.get("sunk", .006)], context='VERTS'); bm.to_mesh(lo.data); bm.free(); reduce(lo, K["tris"][h])
            c = centers(lo); side = np.zeros(len(c)); best = np.full(len(c), 9.0)
            for L in K["lofts"]:
                if L.hard == h:
                    d, _, s = L.dist(c.astype(np.float32), True); m = d < best; best[m] = d[m]; side[m] = s[m]
            j = K["patch"][h]; lab = np.where(side < 0, j[0], j[-1])
        lo["lab"] = lab.tolist(); lows.append(lo); say(lo.name, tris(lo))
    lab = np.concatenate([np.array(o["lab"]) for o in lows]); low = _join(lows, "low"); shade_smooth(low); lab = patches(low.data, lab)
    big = np.ones(lab.max() + 1); [big.__setitem__(i, v) for i, v in K["bigger"].items()]; unwrap(low, K, lab, big); say("unwrapped")
    k = Know(K, b2u(arr(body.data.vertices, "co", 3))); paint(body.data, lin(K["coat"](k)) * .32, np.full(len(k.P), .85))
    for o in hard:
        c, r = K["hard"][o.name[5:]](b2u(arr(o.data.vertices, "co", 3)), b2u(arr(o.data.vertices, "normal", 3))); paint(o.data, lin(c), r)
    if "bare_paint" in K:
        K["bare_paint"](body, k)
    hair = strands(K, body); high = [body, hair] + hard
    for o in high + [low]:
        o.data.materials.clear(); o.data.materials.append(mat)
    high = _join(high, "high"); say("high", len(high.data.polygons))
    bake_set(low, high, name, size=K["size_px"], ao=True, rough=True, extrusion=K.get("cage", .012), max_ray=K.get("cage", .012) * 3.2, ao_strength=.55, color_from_low=False, max_smooth=.95)
    bpy.data.objects.remove(high); os.makedirs(CACHE, exist_ok=True); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(CACHE, "beast_%s.blend" % kind), check_existing=False); say("baked", tris(low))
    look(kind)


def look(kind):
    K = KINDS[kind]; s = K["size"]; h = K["head"]; low = bpy.data.objects.get("low")
    if low and not low.modifiers:
        m = low.modifiers.new("m", 'MIRROR'); m.use_axis[0] = True
    stage(4.0).rotation_euler = (math.radians(45), math.radians(-25), 0)
    shoot("be_%s_1.jpg" % kind, (0, s * .5, 0), (s * 3.6, s * .6, s * .8)); shoot("be_%s_2.jpg" % kind, (0, s * .5, 0), (s * 1.9, s * .9, s * 2.9))
    shoot("be_%s_3.jpg" % kind, h, (h[0] + s * .75, h[1] + s * .15, h[2] + s * .75)); shoot("be_%s_4.jpg" % kind, (0, s * .5, 0), (s * 1.6, s * .8, -s * 3.0))



# ---------------------------------------------------------------- loose locks, bones and skin weights

def cards(K, body):
    """Locks of hair standing off the skin, where the coat is long: they break the smooth outline."""
    rnd = np.random.RandomState(8); lofts = [L for L in K["lofts"] if not L.hard]; bare = K.get("bare", lambda q: np.zeros(len(q)))

    def dens(c, scale=[None]):
        k = Know(K, c); d = k.mix(K["cards"]) * (abs(field(lofts, k.P)) < .006)
        if scale[0] is None:
            t = arr(body.data.loop_triangles, "area", 1); scale[0] = K["card_n"] / (t * d).sum()
        return d * scale[0]
    body.data.calc_loop_triangles(); p, n = scatter(body, rnd, dens, K); k = Know(K, p); L = k.mix(K["hair"]) * rnd.uniform(1.0, 1.7, len(p)); f = comb(K, k, n, rnd, .22); N = len(p)
    w = np.clip(L * rnd.uniform(.11, .20, N), .005, .2); stand = rnd.uniform(.12, .42, N); rows, q, u0 = [], p - n * .004, 1
    for i in range(3):
        side = unit(np.cross(f, n) + n * rnd.uniform(-.35, .35, N)[:, None]); rows.append([q + s * side * (w * (1, 1, .8)[i])[:, None] for s in (-1, 1)])
        d = unit(f + n * (stand * (1.0, .75)[min(i, 1)])[:, None] + np.array((0, -.25, 0)) * (L * 4)[:, None]); q = q + d * (L / 2)[:, None]
    co = np.stack([r[s] for r in rows for s in (0, 1)], 1); nor = np.repeat(unit(n + f * .25)[:, None], 6, 1); cell = rnd.randint(0, 8, N); top = rnd.uniform(.86, .97, N)
    uv = np.stack([np.stack([(cell + .5 + s * .47) / 8, .01 + v * top], 1) for v in (0, .5, 1) for s in (-1, 1)], 1)
    faces = (np.arange(N)[:, None, None] * 6 + np.array([[0, 2, 3, 1], [2, 4, 5, 3]])[None]).reshape(-1, 4); me = bpy.data.meshes.new("cards"); set_mesh(me, u2b(co.reshape(-1, 3)), faces)
    lay = me.uv_layers.new(name="UVMap"); lay.uv.foreach_set("vector", uv.reshape(-1, 2)[arr(me.loops, "vertex_index", 1, np.int32)].astype(np.float32).ravel())
    col = lin(K["coat"](k)) * rnd.uniform(.85, 1.2, N)[:, None]; tint(me, np.repeat(np.clip(col, 0, 1), 6, 0))
    o = link(bpy.data.objects.new("cards", me)); shade_smooth(o); me.normals_split_custom_set_from_vertices(u2b(nor.reshape(-1, 3)).tolist())
    return o, np.repeat(p, 6, 0)


def card_material():
    m, nt, b = node_mat("M_Fur_Cards"); im = nt.nodes.new('ShaderNodeTexImage'); im.image = bpy.data.images.load(os.path.join(TEX_DIR, "T_Fur_Cards_BaseColor.png")); nt.links.new(im.outputs[1], inp(b, 'Alpha')); inp(b, 'Roughness').default_value = .8
    at = nt.nodes.new('ShaderNodeAttribute'); at.attribute_name = "Col"; mx = nt.nodes.new('ShaderNodeVectorMath'); mx.operation = 'MULTIPLY'; two = nt.nodes.new('ShaderNodeVectorMath'); two.operation = 'SCALE'; two.inputs[3].default_value = 2.0
    nt.links.new(im.outputs[0], mx.inputs[0]); nt.links.new(at.outputs[0], mx.inputs[1]); nt.links.new(mx.outputs[0], two.inputs[0]); nt.links.new(two.outputs[0], inp(b, 'Base Color'))
    return m


def tint(me, col):
    a = me.color_attributes.new("Col", 'FLOAT_COLOR', 'POINT'); a.data.foreach_set("color", np.concatenate([col, np.ones((len(col), 1))], 1).astype(np.float32).ravel())


def weigh(K, P):
    """Bone weights at Unity points: hooves, horn and eyes follow their own part."""
    a, b = Know(K, P, .03), Know(K, P, .004, hard=True); m = b.d < np.minimum(a.d - .0005, .02) if len(P) else None; out = {}
    for n in set(a.bones) | set(b.bones):
        out[n] = np.where(m, b.bones.get(n, 0) * np.ones(len(P)), a.bones.get(n, 0) * np.ones(len(P)))
    names = sorted(out); W = np.stack([out[n] for n in names], 1); drop = np.sort(W, 1)[:, -5][:, None]; W = np.where((W <= drop) | (W < .01), 0, W); return names, W / W.sum(1)[:, None]


def skin_to(o, names, W):
    for j, n in enumerate(names):
        g = o.vertex_groups.new(name=n); w = np.round(W[:, j], 2)
        for v in np.unique(w[w > 0]):
            g.add(np.nonzero(w == v)[0].tolist(), float(v), 'REPLACE')


def bones(K):
    """name -> (head, tail, parent), Unity points, both sides."""
    out = {K["body"]: (K["pivot"], (K["pivot"][0], K["pivot"][1], K["pivot"][2] + .3), None)}
    for names, J, _ in K["chains"].values():
        for i in range(1, len(names)):
            for S, s in (("R", 1), ("L", -1)):
                out.setdefault(names[i].format(S=S), (tuple(np.array(J[i]) * (s, 1, 1)), tuple(np.array(J[i + 1]) * (s, 1, 1)), names[i - 1].format(S=S)))
    return out


def armature(K, kind):
    ad = bpy.data.armatures.new("SK_%s_Rig" % kind.capitalize()); arm = link(bpy.data.objects.new(ad.name, ad)); select_only(arm); bpy.ops.object.mode_set(mode='EDIT'); B = bones(K)
    for n, (h, t, _) in B.items():
        b = ad.edit_bones.new(n); b.head, b.tail, b.roll = U2B(Vector(h)), U2B(Vector(t)), 0
    for n, (_, _, p) in B.items():
        if p:
            ad.edit_bones[n].parent = ad.edit_bones[p]
    bpy.ops.object.mode_set(mode='OBJECT')
    return arm


# ---------------------------------------------------------------- movement: feet are placed, the legs follow

def rx(a):
    c, s = math.cos(a), math.sin(a); return np.array(((c, -s), (s, c)))                       # turns (back, up); + = a hanging leg swings back


def ang(v):
    return math.atan2(v[0], -v[1])                                                              # a hanging leg = 0, swung back = +


class Mover:
    """Writes clips. Poses: {bone: (pitch, yaw, roll) degrees about world axes, relative to the parent}; pitch + = nose down / foot back."""
    def __init__(self, K, arm):
        self.K, self.arm = K, arm; self.B = {n: (np.array(U2B(Vector(h))), np.array(U2B(Vector(t))), p) for n, (h, t, p) in bones(K).items()}
        self.M = {n: arm.data.bones[n].matrix_local.to_3x3().normalized() for n in self.B}; self.body = K["body"]; self.roots = ["Leg_" + a + b for a in "FB" for b in "LR"]; self.acts = {}; self.scale = self.B[self.body][0][2]

    def leg(self, pre, body, off, tip, foot, toe, slide=0.0):
        """Angles for one leg: `tip` (back, up) of the toe, world turns of the cannon and toe from rest (radians), body pitch and shift."""
        J = [self.B[pre + e][0][1:] for e in ("", "_Low", "_Foot", "_Toe")] + [self.B[pre + "_Toe"][1][1:]]; piv = self.B[self.body][0][1:]
        S = piv + rx(body) @ (J[0] - piv) + off + (slide, 0); u, l, f, t = [J[i + 1] - J[i] for i in range(4)]
        C = tip - rx(toe) @ t - rx(foot) @ f; d = C - S; D = np.linalg.norm(d); a, b = np.linalg.norm(u), np.linalg.norm(l); D2 = min(max(D, abs(a - b) * 1.05), (a + b) * .999)
        bend = 1 if ang(u) > ang(l) else -1; q = math.acos(np.clip((a * a + D2 * D2 - b * b) / (2 * a * D2), -1, 1)); au = ang(d) + bend * q; e = S + a * np.array((math.sin(au), -math.cos(au))); al = ang(C - e)
        tu, tl = au - ang(u), al - ang(l); g = math.degrees
        return {pre: (g(tu - body), 0, 0, slide), pre + "_Low": (g(tl - tu), 0, 0), pre + "_Foot": (g(foot - tl), 0, 0), pre + "_Toe": (g(toe - foot), 0, 0)}, D / (a + b)

    def tip(self, pre):
        return self.B[pre + "_Toe"][1][1:]

    def clip(self, name, frames, cyclic):
        """frames: list of (frame, pose, body shift (side, back, up))."""
        act = bpy.data.actions.new(name); act.use_fake_user = True; self.arm.animation_data_create(); self.arm.animation_data.action = act
        for fr, pose, off in frames:
            for n in self.B:
                p, y, r = [math.radians(v) for v in pose.get(n, (0, 0, 0))[:3]]; m = self.M[n]; pb = self.arm.pose.bones[n]; pb.rotation_mode = 'QUATERNION'
                q = (m.inverted() @ (Matrix.Rotation(y, 3, 'Z') @ Matrix.Rotation(r, 3, 'Y') @ Matrix.Rotation(p, 3, 'X')) @ m).to_quaternion()
                if q.dot(pb.rotation_quaternion) < 0:
                    q.negate()
                pb.rotation_quaternion = q; pb.keyframe_insert("rotation_quaternion", frame=fr)
                if n == self.body:
                    pb.location = m.inverted() @ Vector(off); pb.keyframe_insert("location", frame=fr)
                elif n in self.roots:                                                       # the shoulder blade glides over the ribs
                    pb.location = m.inverted() @ Vector((0, (pose.get(n, ()) + (0, 0, 0, 0))[3] if len(pose.get(n, ())) > 3 else 0, 0)); pb.keyframe_insert("location", frame=fr)
        act.frame_range = (frames[0][0], frames[-1][0]); act.use_frame_range = True; act.use_cyclic = cyclic; self.acts[name] = act

    def gait(self, name, g):
        """g: frames, stride (m), duty, start of each foot's stance (BL, FL, BR, FR), lift, fold (front, hind degrees), bob, pitch, nod."""
        N = g["frames"]; out = []; far = 0; H, Nk = self.K["head_bone"], self.K.get("neck_bone")
        for fr in range(N + 1):
            c = fr / N % 1; w = 2 * math.pi; beats = g.get("beats", 2); pitch = math.radians(g["pitch"]) * math.sin(w * (c - g.get("pitch_at", 0))); up = g["bob"] * math.sin(w * beats * (c - g.get("bob_at", 0))) - g.get("sink", 0)
            pose = {self.body: (math.degrees(pitch), g.get("yaw", 1.2) * math.sin(w * c), g.get("roll", 1.2) * math.cos(w * c))}; off = np.array((0.0, up))
            for pre, start in zip(("Leg_BL", "Leg_FL", "Leg_BR", "Leg_FR"), g["start"]):
                hind = pre[4] == "B"; q = (c - start) % 1; du = g["duty"]; reach = g["stride"] * du / 2; tip = self.tip(pre).copy(); h = abs(self.B[pre][0][2]) * .95; mid = g.get("lead", (0, 0))[hind]
                fold = math.radians(g["fold"][hind])
                if q < du:
                    s = q / du; y = -reach + 2 * reach * s; heel = step(.62, 1.0, s); foot = math.atan2(y, h) * .9 + heel * math.radians(20); toe = heel * math.radians(48); z = 0
                else:
                    s = (q - du) / (1 - du); v = 2 * reach / du * (1 - du); a, b = reach, -reach; y = (2 * s ** 3 - 3 * s * s + 1) * a + (s ** 3 - 2 * s * s + s) * v + (-2 * s ** 3 + 3 * s * s) * b + (s ** 3 - s * s) * v
                    hump = math.sin(math.pi * s ** .8) ** 1.3; z = g["lift"] * hump; e = step(0, 1, s); foot = (math.atan2(reach, h) * .9 + math.radians(20)) * (1 - e) - math.atan2(reach, h) * .9 * e + fold * hump
                    toe = math.radians(48) * (1 - step(0, .55, s)) + hump * math.radians(38) * (1 - s) - math.radians(8) * math.sin(math.pi * s) * s
                tip += (y + mid, z); a, st = self.leg(pre, pitch, off, tip, foot, toe, g.get("glide", (.16, .05))[hind] * y); pose.update(a)
                if q < du:
                    far = max(far, st)
            nod = g["nod"] * math.sin(w * beats * (c - g.get("nod_at", .1)))
            if Nk:
                pose[Nk] = (g.get("neck", 0) + nod - math.degrees(pitch) * .7, 0, 0); pose[H] = (-g.get("neck", 0) * .6 - nod * .6, 0, 0)
            else:
                pose[H] = (g.get("neck", 0) + nod - math.degrees(pitch) * .8, 0, 0)
            pose[self.K["tail_bone"]] = (g.get("tail", 0) + 3 * math.sin(w * beats * c), 6 * math.sin(w * c), 0)
            for i, tb in enumerate(self.K.get("more_tail", ())):
                pose[tb] = (g.get("tail", 0) * .4 + 4 * math.sin(w * (beats * c - .12 * (i + 1))), 5 * math.sin(w * (c - .1 * (i + 1))), 0)
            pose.update(self.trunk(c, 5, 2.5)); out.append((fr, pose, (0, 0, up)))
        self.clip(name, out, True); say(name, "legs stretched to %.2f" % far)

    def trunk(self, c, side, fore, curl=0.0):
        """A hanging trunk: swings with the steps; curl 0..1 brings its tip to the mouth."""
        w = 2 * math.pi; return {b: (fore * math.sin(w * (2 * c - .12 * i)) + curl * a, 0, side * math.sin(w * (c - .1 * i))) for i, (b, a) in enumerate(zip(self.K.get("trunk", ()), (6, 48, 72, 78)))}

    def stand(self, pitch=0.0, down=0.0, back=0.0, front=0.0, hind=0.0):
        """All feet planted while the body leans (degrees) and sinks; front/hind: feet set apart (m, + = back)."""
        pose = {self.body: (pitch, 0, 0)}; a = math.radians(pitch)
        for pre in ("Leg_BL", "Leg_FL", "Leg_BR", "Leg_FR"):
            m = hind if pre[4] == "B" else front; q, _ = self.leg(pre, a, np.array((back, -down)), self.tip(pre) + (m, 0), math.atan2(m, abs(self.B[pre][0][2])), 0); pose.update(q)
        return pose, (0, back, -down)

    def reach(self, pose, off, point):
        """Where a point of the head (Unity) ends up: (side, back, up)."""
        chain, n = [], self.K["head_bone"]
        while n:
            chain.append(n); n = self.B[n][2]
        R, at, last = np.eye(3), None, None
        for n in chain[::-1]:
            h = self.B[n][0]; at = h + np.array(off) if last is None else at + R @ (h - last); last = h; p, y, r = [math.radians(v) for v in pose.get(n, (0, 0, 0))[:3]]
            R = R @ np.array(Matrix.Rotation(y, 3, 'Z') @ Matrix.Rotation(r, 3, 'Y') @ Matrix.Rotation(p, 3, 'X'))
        return at + R @ (np.array(U2B(Vector(point))) - last)

    def graze(self):
        """Lowest head: the neck goes down until the mouth touches the ground, the front bends as far as needed."""
        e = self.K["eat"]; H, Nk = self.K["head_bone"], self.K.get("neck_bone"); best = None
        for lean in np.arange(0, e.get("lean", 16), 1.5):
            for a in np.arange(5, e["max"], 3):
                pose, off = self.stand(lean, e.get("sink", .004) * lean, 0, e.get("front", 0) * lean / 16); face = e["face"] - lean - a if Nk else 0
                pose[Nk or H] = (a, 0, 0)
                if Nk:
                    pose[H] = (face, 0, 0)
                z = self.reach(pose, off, e["mouth"])[2]
                if best is None or abs(z - e.get("at", .015)) < best[0]:
                    best = (abs(z - e.get("at", .015)), pose, off, a, lean, z)
                if z < e.get("at", .015):
                    break
            if best[0] < .02:
                break
        say("graze: neck %.0f lean %.0f mouth at %.2f" % best[3:]); return best[1], best[2]

    def rest_clips(self):
        K = self.K; H, Nk, T = K["head_bone"], K.get("neck_bone"), K["tail_bone"]; k = self.scale; look_ = Nk or H; wave = lambda c, n, p=0: math.sin(2 * math.pi * (c * n + p)); bump = lambda c, a, b: math.sin(math.pi * np.clip((c - a) / (b - a), 0, 1)) ** 2
        N = 150; out = []
        for fr in range(0, N + 1, 2):
            c = fr / N; pose, off = self.stand(.5 * wave(c, 1), .004 * k * (1 + wave(c, 3))); turn = 24 * bump(c, .12, .42) - 18 * bump(c, .55, .86); pose[look_] = (-3 * bump(c, .1, .9) + 1.0 * wave(c, 3, .2), turn * .6, 0)
            if Nk:
                pose[H] = (1.5 * wave(c, 2, .3), turn * .5, 3 * wave(c, 1, .1))
            pose[T] = (0, 12 * wave(c, 6) * bump(c, .4, .62) + 3 * wave(c, 1), 0)
            for i, tb in enumerate(K.get("more_tail", ())):
                pose[tb] = (0, 5 * wave(c, 1, -.1 * (i + 1)), 0)
            for S, s, a in (("R", -1, .28), ("L", 1, .7)):
                if "Ear_" + S in self.B:
                    f = bump(c, a, a + .05) + bump(c, a + .05, a + .1) * .7; pose["Ear_" + S] = (0, 35 * s * f, 12 * s * f)
            pose.update(self.trunk(c, 4, 1.5)); out.append((fr, pose, off))
        self.clip("Idle", out, True); down, doff = self.graze() if "eat" in K else (None, None)
        if "trunk" in K:                                                                            # tears grass off with the trunk and brings it to the mouth
            out = []
            for fr in range(0, 121, 2):
                c = fr / 120; pose, off = self.stand(1.5, .01 * k); up = step(.34, .55, c) - step(.74, .95, c); pose[H] = (9 - 7 * up, 3 * wave(c, 1), 0); pose[T] = (0, 9 * wave(c, 3), 0)
                pose.update(self.trunk(c, 3, 1, float(up))); out.append((fr, pose, off))
            self.clip("Eat", out, True)
        if down:
            out = []
            for fr in range(0, 91, 2):
                c = fr / 90; pose = dict(down); a = pose[look_]; pose[look_] = (a[0] + 2.2 * wave(c, 3), 7 * wave(c, 1), 0)
                if Nk:
                    a = pose[H]; pose[H] = (a[0] + 3.0 * wave(c, 6, .2), 4 * wave(c, 1, .15), 3 * wave(c, 2))
                pose[T] = (0, 10 * wave(c, 4) * bump(c, .3, .6), 0); out.append((fr, pose, doff))
            self.clip("Eat", out, True)

    def fall(self):
        """Death: the front gives way, the animal rolls on its side, legs and head go limp."""
        K = self.K; H, Nk, T, B = K["head_bone"], K.get("neck_bone"), K["tail_bone"], self.body; h = self.scale; lie = h - K["half_width"]; P = lambda f, u, l, t, s=1: {"Leg_F%s" % S: f for S in "LR"}
        def legs(fr, hi, d=0):
            q = {}
            for S, e in (("L", 1), ("R", -1)):
                for pre, v in (("Leg_F", fr), ("Leg_B", hi)):
                    for n, a in zip(("", "_Low", "_Foot", "_Toe"), v):
                        q[pre + S + n] = (a + d * e * (1 if n == "" else .5), 0, 0)
            return q
        keys = [(0, {}, (0, 0, 0)), (7, {B: (9, 0, 5), H: (-12, 0, 0), **legs((-18, 34, 30, 10), (-6, 10, -8, 5))}, (0, 0, -.10 * h)), (15, {B: (12, 3, 38), H: (8, 8, 0), **legs((-30, 60, 42, 20), (-18, 26, -20, 12), 5)}, (.10 * h, 0, -.45 * h)),
                (23, {B: (3, 4, 84), H: (14, 14, 0), **legs((-14, 40, 34, 25), (-14, 24, -18, 14), 7)}, (.2 * h, 0, -lie * .96)), (28, {B: (0, 4, 92), H: (6, 6, 0), **legs((-10, 30, 28, 25), (-8, 18, -14, 14), 9)}, (.2 * h, 0, -lie * .98)), (42, {B: (0, 4, 89), H: (10, 10, 0), **legs((-6, 24, 26, 28), (-4, 14, -10, 16), 9)}, (.2 * h, 0, -lie))]
        if Nk:
            for _, p, _ in keys[1:]:
                p[Nk] = tuple(v * 1.0 for v in p[H])
        self.clip("Death", keys, False)

    def strike(self):
        """Attack: crouch on the hind legs, spring with the forepaws out, bite, settle."""
        K = self.K; a = K["attack"]; H, Nk, T = K["head_bone"], K.get("neck_bone"), K["tail_bone"]; h = self.scale; out = []
        for fr, pitch, dn, back, front, open_, neck in ((0, 0, 0, 0, 0, 0, 0), (6, a["crouch"], .13 * h, .10 * h, -.04 * h, 0, -14), (11, -a["rear"], -.02 * h, -.30 * h, None, 1, -20), (14, -a["rear"] * .5, .02 * h, -.36 * h, None, .6, 12), (18, 4, .07 * h, -.22 * h, -.2 * h, 0, 10), (27, 0, 0, 0, 0, 0, 0)):
            pose, off = self.stand(pitch, dn, back, front or 0, 0)
            if front is None:
                for S, d in (("L", 0), ("R", 10)):
                    pose.update({"Leg_F" + S: (-a["paw"] * open_ + d, 0, 0), "Leg_F%s_Low" % S: (-10 * open_, 0, 0), "Leg_F%s_Foot" % S: (12 + d, 0, 0), "Leg_F%s_Toe" % S: (-20, 0, 0)})
            pose[Nk or H] = (neck, 0, 0); pose[T] = (-18 if fr else 0, 0, 0); out.append((fr, pose, off))
        self.clip("Attack", out, False)


exec(open(os.path.join(_H, "le_anim.py")).read(), globals())


def rig(kind):
    """Whole animal from the kept half: mirror, loose locks, bones, clips, a light version for far away -> Animals/SK_<Kind>.fbx."""
    bpy.ops.wm.open_mainfile(filepath=os.path.join(CACHE, "beast_%s.blend" % kind)); K = KINDS[kind]; name = "SK_" + kind.capitalize()
    for o in list(bpy.data.objects):
        if o.name != "low":
            bpy.data.objects.remove(o)
    low = bpy.data.objects["low"]; low.modifiers.clear(); m = low.modifiers.new("m", 'MIRROR'); m.use_axis[0] = True; m.merge_threshold = .0004; apply_modifiers(low); low.name = name
    for a in [a.name for a in low.data.attributes if a.name in ("Col", "Rough")]:
        low.data.attributes.remove(low.data.attributes[a])
    P = b2u(arr(low.data.vertices, "co", 3)); names, W = weigh(K, P); skin_to(low, names, W); tint(low.data, np.ones((len(P), 3))); far = duplicate(low, name + "_LOD1"); reduce_far(far, K.get("far", 6000)); say("body", tris(low), "far", tris(far)); parts = [low, far]
    if K.get("card_n"):
        fur_, root = cards(K, low); nm, W = weigh(K, root); skin_to(fur_, nm, W); m = card_material(); fur_.data.materials.append(m); say("cards", tris(fur_)); low = _join([low, fur_], name); parts[0] = low
    arm = armature(K, kind)
    for o in parts:
        o.parent = arm; m = o.modifiers.new("Armature", 'ARMATURE'); m.object = arm
    mv = Mover(K, arm); mv.gait("Walk", K["walk"]); mv.gait("Run", K["run"]); mv.rest_clips(); mv.fall()
    if "attack" in K:
        mv.strike()
    arm.animation_data.action = None; bpy.ops.wm.save_as_mainfile(filepath=os.path.join(CACHE, "rig_%s.blend" % kind), check_existing=False)
    export_rig(kind, arm, parts); say("exported", tris(low)); far.hide_render = True
    stage(4.0).rotation_euler = (math.radians(45), math.radians(-25), 0); s = K["size"]; h = K["head"]
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix()
    shoot("be_%s_1.jpg" % kind, (0, s * .5, 0), (s * 3.4, s * .8, s * 1.4)); shoot("be_%s_3.jpg" % kind, h, (h[0] + s * .75, h[1] + s * .15, h[2] + s * .75))
    for clip, frs in (("Walk", 8), ("Run", 6), ("Eat", 2), ("Death", 2)):
        if clip in mv.acts:
            film(arm, mv.acts[clip], frs, "bm_%s_%s" % (kind, clip.lower()), s)


def reduce_far(o, want):
    m = o.modifiers.new("d", 'DECIMATE'); m.use_collapse_triangulate = True; m.ratio = min(1, want / tris(o)); select_only(o); bpy.ops.object.modifier_apply(modifier="d")


def film(arm, act, n, file, s):
    """Poses from the side, one picture each: <file>_<i>.jpg."""
    arm.animation_data.action = act; arm.animation_data.action_slot = act.slots[0]; a, b = act.frame_range
    for i in range(n):
        bpy.context.scene.frame_set(int(round(a + (b - a) * (i / n if n > 2 else i / (n - 1))))); shoot("%s_%d.jpg" % (file, i), (0, s * .5, .1), (s * 4.6, s * .7, .1), 60, (360, 270))


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    for kind in argv[1:]:
        globals()[argv[0]](kind); say("DONE", argv[0], kind)
