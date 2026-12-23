"""The wooden and stone things you hold, built as they are made: a whittled or barked pole, knapped flint, real windings of cord and
strap, pitch in the joint. Surfaces are photo scans (le_photo.py) laid along every part. Same size, place and file names as before.

blender -b -Y --python Blender/tools/le_handmade.py -- <look|export> stone_axe [...]"""
import os, sys
import numpy as np

_H = os.path.dirname(os.path.abspath(__file__))
exec(open(os.path.join(_H, "le_rebake.py")).read().split('if __name__ == "__main__"')[0], globals())


# ---------------------------------------------------------------- geometry

class Thing:
    """One mesh; every face knows where on its own part it lies: UV layer "photo" (metres across, metres along), "wrap" (0..1 round, girth)."""
    def __init__(self, seed):
        self.bm = bmesh.new(); self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.ph = self.bm.loops.layers.uv.new("photo"); self.wr = self.bm.loops.layers.uv.new("wrap")
        self.rnd = random.Random(seed); self.isl = 0; self.stone = -1; self.pack = 'CONCAVE'

    def _spot(self):
        self.isl += 1
        return Vector((10.0 * (self.isl % 40), 10.0 * (self.isl // 40)))

    def tube(self, pts, rad, sides, mat, cut=0.3, caps=(True, True), capmat=None, bulge=0.0):
        """rad(k, angle) -> metres. The skin is cut into pieces of about `cut` metres for the picture."""
        pts = [p + Vector((1e-5 * math.sin(k * 2.1), 0, 1e-5 * math.cos(k * 1.7))) for k, p in enumerate(pts)]           # a dead straight line has no frame
        fr = transport(pts); o = Vector((self.rnd.uniform(0, 5), self.rnd.uniform(0, 5))); rings, s, along = [], 0.0, [0.0]
        for k, (p, (t, n, b)) in enumerate(zip(pts, fr)):
            if k:
                s += (p - pts[k - 1]).length; along.append(s)
            rings.append([self.bm.verts.new(p + (n * math.cos(TAU * i / sides) + b * math.sin(TAU * i / sides)) * rad(k, TAU * i / sides)) for i in range(sides)])
        girth = max(TAU * sum(rad(k, 0.0) for k in range(len(pts))) / len(pts), 1e-4); at, last = self._spot(), 0.0
        for k in range(len(pts) - 1):
            if along[k] - last > cut:
                last = along[k]; at = self._spot()
            for i in range(sides):
                j = (i + 1) % sides
                f = self.bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i])); f.material_index = mat; f.smooth = True
                for l, (a, kk) in zip(f.loops, ((i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1))):
                    u = Vector((a / sides * girth, along[kk])); l[self.uv].uv = u + at; l[self.ph].uv = u + o; l[self.wr].uv = (a / sides, girth)
        for on, ring, k, sg in ((caps[0], rings[0], 0, -1.0), (caps[1], rings[-1], len(pts) - 1, 1.0)):
            if on:
                t, n, b = fr[k]; r = max(rad(k, 0.0), 1e-4); c = self.bm.verts.new(pts[k] + t * sg * bulge); at = self._spot()
                for i in range(sides):
                    j = (i + 1) % sides; f = self.bm.faces.new((ring[j], ring[i], c) if sg < 0 else (ring[i], ring[j], c)); f.material_index = mat if capmat is None else capmat
                    f.smooth = capmat is None
                    for l in f.loops:
                        d = l.vert.co - pts[k]; q = Vector((d.dot(n), d.dot(b))); l[self.uv].uv = q + at
                        l[self.ph].uv = q / (r * 2.1) + Vector((0.5, 0.5)); l[self.wr].uv = (0.0, girth)
        return rings

    def wind(self, at, y0, y1, turns, r, mat, sides=5, step=11, lift=0.75, loose=0.12, tail=True):
        """Cord wound round something: at(y) -> (centre, radius). Slightly uneven, the end tucked under with a frayed tail."""
        rnd = self.rnd; n = int(turns * step); ph = rnd.uniform(0, TAU); path = []
        jit = [rnd.uniform(-1, 1) for _ in range(int(turns) + 3)]
        for i in range(n + 1):
            t = i / n; w = t * turns; k = int(w); e = jit[k] + (jit[k + 1] - jit[k]) * (w - k)
            y = y0 + (y1 - y0) * t + e * r * loose * 4; c, rr = at(y); a = ph + w * TAU
            path.append(Vector((c.x + math.cos(a) * (rr + r * lift), y, c.z + math.sin(a) * (rr + r * lift))))
        if tail:
            a = ph + turns * TAU; d = Vector((-math.sin(a), 0.5, math.cos(a))).normalized(); q = path[-1]
            path += [q + d * r * 3 + Vector((math.cos(a), 0, math.sin(a))) * r * 0.6, q + d * r * 7 + Vector((math.cos(a), -0.6, math.sin(a))) * r * 2.0]
        m = len(path)
        self.tube(path, lambda k, a: r * (0.35 if tail and k == m - 1 else 1.0) * (1.0 + 0.10 * math.sin(k * 1.9 + a)), sides, mat, cut=0.28)

    def strand(self, pts, r, mat, sides=5):
        self.tube(pts, lambda k, a: r * (1.0 + 0.1 * math.sin(k * 2.3 + a)), sides, mat, cut=0.28)

    def flint(self, piece, matrix, mat, tris_=2200, shape=None):
        """A dense knapped piece, thinned so its edges follow the ridges between the flake scars."""
        me = bpy.data.meshes.new("head"); piece.to_mesh(me); piece.free(); ob = link(bpy.data.objects.new("head", me))
        if shape:
            for v in me.vertices: v.co = shape(v.co)
        select_only(ob); md = ob.modifiers.new("d", 'DECIMATE'); md.ratio = min(1.0, tris_ / sum(len(p.vertices) - 2 for p in me.polygons)); bpy.ops.object.modifier_apply(modifier="d")
        smart_uv(ob, angle=60, margin=0.004); me = ob.data; self.stone = mat; me.transform(matrix); vs = [self.bm.verts.new(v.co) for v in me.vertices]; at = self._spot()
        for p in me.polygons:
            f = self.bm.faces.new([vs[i] for i in p.vertices]); f.material_index = mat; f.smooth = True
            for l, li in zip(f.loops, p.loop_indices):
                l[self.uv].uv = me.uv_layers.active.data[li].uv + at; l[self.ph].uv = me.uv_layers.active.data[li].uv; l[self.wr].uv = (0, 1)
        bpy.data.objects.remove(ob)

    def done(self, name, mats, angle=38):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces); ob = mesh_object(name, self.bm)
        for m in mats: ob.data.materials.append(m)
        select_only(ob); bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle), keep_sharp_edges=False)
        if self.stone >= 0:                                                       # scars meet in crisp ridges
            b = bmesh.new(); b.from_mesh(ob.data)
            for e in b.edges:
                if len(e.link_faces) == 2 and e.link_faces[0].material_index == self.stone and e.calc_face_angle(0) > math.radians(11): e.smooth = False
            b.to_mesh(ob.data); b.free()
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT')
        bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(rotate=True, scale=True, margin=0.004, shape_method=self.pack); bpy.ops.object.mode_set(mode='OBJECT')
        return ob


def pole(seed, length, n, bend, wobble=0.0015):
    """Centre line of a grown branch from +y to -y."""
    return [Vector((math.sin(k / n * math.pi) * bend + noise.noise(Vector((k * 6.0 / n, seed, 0.0))) * wobble * 4,
                    length / 2 - length * k / n, noise.noise(Vector((k * 5.0 / n, seed, 9.0))) * wobble * 5)) for k in range(n + 1)]


def grown(seed, r0, r1, n, knots=3, facet=0.0):
    """Radius of a grown pole: tapering, never quite round, with swellings where twigs sat; facet = whittled flats."""
    rnd = random.Random(seed); ks = [(rnd.uniform(0.08, 0.92) * n, rnd.uniform(0, TAU), rnd.uniform(0.10, 0.22)) for _ in range(knots)]
    def r(k, a):
        x = (r0 + (r1 - r0) * k / n) * (1.0 + 0.07 * noise.noise(Vector((math.cos(a) * 0.8, math.sin(a) * 0.8, k * 7.0 / n + seed))))
        for kk, ka, h in ks:
            x *= 1.0 + h * math.exp(-((k - kk) * 26.0 / n) ** 2 * 0.5) * max(0.0, math.cos(a - ka)) ** 2
        if facet:
            x *= 1.0 - facet * abs(math.sin(a * 3.5 + noise.noise(Vector((k * 4.0 / n, seed, 3.0))) * 3.0))
        return x
    return r


# ---------------------------------------------------------------- surfaces

def _lin(rgb):
    return tuple((x / 255 / 12.92) if x <= 10 else ((x / 255 + 0.055) / 1.055) ** 2.4 for x in rgb)


def _m(nt, op, a, b=0.0):
    n = nt.nodes.new('ShaderNodeMath'); n.operation = op
    for i, x in enumerate((a, b)):
        if hasattr(x, "is_output"): nt.links.new(x, n.inputs[i])
        else: n.inputs[i].default_value = x
    return n.outputs[0]


def _vm(nt, op, a, b):
    n = nt.nodes.new('ShaderNodeVectorMath'); n.operation = op
    for i, x in enumerate((a, b)):
        if hasattr(x, "is_output"): nt.links.new(x, n.inputs[i])
        else: n.inputs[i].default_value = x if isinstance(x, tuple) else (x,) * 3
    return n.outputs[0]


def _uvn(nt, name):
    n = nt.nodes.new('ShaderNodeUVMap'); n.uv_map = name; return n.outputs[0]


def scan(nt, kind, tile, tint, contrast=1.0, box=False, raw=False, squash=1.0):
    """(colour averaging to tint, roughness 0..1, height) of a scan wrapped round the part without a seam."""
    im = _photo_image(kind, "C", True); a = _pixels(im)[::8, ::8, :3]; mean = np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4).reshape(-1, 3).mean(0)
    if box:
        c, r, h = photo(nt, kind, tile)
    else:
        uv, sep = _uvn(nt, "photo"), nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(_uvn(nt, "wrap"), sep.inputs[0])
        turn = LIB[kind]["grain"].strip().lower().startswith("u")                  # scans with their grain sideways
        def at(shift):
            v = uv
            if shift is not None:
                cb = nt.nodes.new('ShaderNodeCombineXYZ'); nt.links.new(shift, cb.inputs[0]); v = _vm(nt, 'SUBTRACT', uv, cb.outputs[0])
            v = v if raw else _vm(nt, 'MULTIPLY', v, (squash / tile, 1.0 / tile, 1.0))
            if turn:
                rt = nt.nodes.new('ShaderNodeVectorRotate'); rt.rotation_type = 'Z_AXIS'; rt.inputs['Angle'].default_value = math.pi / 2; nt.links.new(v, rt.inputs[0]); v = rt.outputs[0]
            out = []
            for sfx in ("C", "R", "H"):
                i2 = _photo_image(kind, sfx, sfx == "C")
                if i2 is None: out.append(None); continue
                n = nt.nodes.new('ShaderNodeTexImage'); n.image = i2; nt.links.new(v, n.inputs[0]); out.append(n.outputs[0])
            return out
        A = at(None)
        if raw:
            c, r, h = A
        else:
            B = at(sep.outputs[1]); f = mrange(nt, sep.outputs[0], 0.72, 0.98, 0.0, 1.0, smooth=True)
            c, r, h = [None if x is None else mixc(nt, f, x, y) for x, y in zip(A, B)]
        r = 0.8 if r is None else r; h = bw(nt, c) if h is None else h
    ratio = _vm(nt, 'DIVIDE', c, tuple(float(max(x, .01)) for x in mean))
    if contrast != 1.0:
        g = nt.nodes.new('ShaderNodeGamma'); g.inputs['Gamma'].default_value = contrast; nt.links.new(ratio, g.inputs[0]); ratio = g.outputs[0]
    if isinstance(tint, tuple): tint = _lin(tint)
    return _vm(nt, 'MULTIPLY', ratio, tint), r, h


def finish_skin(nt, bsdf, col, rough, height, deep_mm, extra=()):
    nt.links.new(col, inp(bsdf, 'Base Color'))
    if hasattr(rough, "is_output"): nt.links.new(rough, inp(bsdf, 'Roughness'))
    else: inp(bsdf, 'Roughness').default_value = rough
    last = None
    for h, mm in ((height, deep_mm),) + tuple(extra):
        b = nt.nodes.new('ShaderNodeBump'); b.inputs['Strength'].default_value = 1.0; b.inputs['Distance'].default_value = mm * 0.001; nt.links.new(h, b.inputs['Height'])
        if last is not None: nt.links.new(last, b.inputs['Normal'])
        last = b.outputs[0]
    nt.links.new(last, inp(bsdf, 'Normal'))


def spotty(nt, scale, lo, hi, detail=5.0, stretch=(1, 1, 1)):
    return mrange(nt, noise3(nt, ocoords(nt, stretch), scale, detail, 0.62).outputs['Fac'], lo, hi, 0.0, 1.0, smooth=True)


def wood(name, tint=(150, 122, 88), grip=None, char=None, tile=0.30, rough=(.55, .8)):
    """Peeled, scraped branch wood. grip = (y0, y1) greasy from hands; char = (y0, y1) burnt more and more towards y1."""
    m, nt, bsdf = node_mat(name)
    c, r, h = scan(nt, "wood_dark", tile, tint, 1.25); c2, _, h2 = scan(nt, "wood_bare", 0.83, tint, 1.2, squash=1.6)     # even grain, and the odd crack and knot
    c = mixc(nt, .38, c, c2); h = mixc(nt, .45, h, h2)
    c = _vm(nt, 'MULTIPLY', c, mixc(nt, noise3(nt, ocoords(nt, (1, .25, 1)), 26.0, 5.0, 0.6).outputs['Fac'], (.66, .62, .56, 1), (1.34, 1.36, 1.38, 1)))
    bark = _m(nt, 'MULTIPLY', spotty(nt, 30.0, 0.60, 0.66, 6.0, (1, .22, 1)), 0.75)                  # slivers of inner bark left by the scraper
    c = mixc(nt, bark, c, (*_lin((92, 60, 36)), 1)); c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 13.0, 0.5, 0.75), 0.35), c, (*_lin((70, 54, 38)), 1))
    ro = mrange(nt, r, 0.2, 0.9, *rough); y = axis(nt, ocoords(nt), 1)
    if grip:
        mid, half = (grip[0] + grip[1]) / 2, abs(grip[1] - grip[0]) / 2
        g = mrange(nt, _m(nt, 'ABSOLUTE', _m(nt, 'SUBTRACT', y, mid)), half * 1.25, half * 0.6, 0.0, 0.62, smooth=True)
        c = mixc(nt, g, c, (*_lin((86, 58, 36)), 1)); ro = _m(nt, 'SUBTRACT', ro, _m(nt, 'MULTIPLY', g, 0.28))
    if char:
        b = _m(nt, 'ADD', mrange(nt, y, char[0], char[1], 0.0, 1.0), _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', noise3(nt, ocoords(nt, (1, .3, 1)), 40.0, 5.0).outputs['Fac'], 0.5), 0.5))
        c = mixc(nt, mrange(nt, b, 0.05, 0.5, smooth=True), c, (*_lin((74, 46, 26)), 1)); c = mixc(nt, mrange(nt, b, 0.35, 0.8, smooth=True), c, (*_lin((24, 21, 20)), 1))
    finish_skin(nt, bsdf, c, ro, h, 0.8, ((noise3(nt, ocoords(nt, (1, .05, 1)), 420.0, 3.0).outputs['Fac'], 0.25),))
    return m


def bark(name, kind="bark_stick", tint=(108, 88, 70), tile=0.45, deep=0.9, bare=0.0, lichen=0.35, char=None):
    """bare = share of the bark rubbed off to the wood."""
    m, nt, bsdf = node_mat(name)
    c, r, h = scan(nt, kind, tile, tint, 1.1)
    c = _vm(nt, 'MULTIPLY', c, mixc(nt, noise3(nt, ocoords(nt), 11.0, 5.0, 0.6).outputs['Fac'], (.62, .6, .58, 1), (1.4, 1.38, 1.36, 1)))
    if lichen: c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 48.0, 0.60, 0.68, 6.0), lichen), c, (*_lin((132, 138, 116)), 1))
    ro = mrange(nt, r, 0.2, 0.9, .72, .95); ex = ()
    if bare:
        w = spotty(nt, 17.0, 0.66 - bare * 0.35, 0.68 - bare * 0.35, 6.0, (1, .3, 1)); cw, _, _ = scan(nt, "wood_bare", 0.3, (156, 122, 82), 1.1)
        c = mixc(nt, w, c, cw); ex = ((_m(nt, 'SUBTRACT', 1.0, w), 0.8),)
    if char:
        b = _m(nt, 'ADD', mrange(nt, axis(nt, ocoords(nt), 1), char[0], char[1]), _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', noise3(nt, ocoords(nt), 30.0, 5.0).outputs['Fac'], 0.5), 0.7))
        c = mixc(nt, mrange(nt, b, 0.3, 0.8, 0.0, 0.93, smooth=True), c, (*_lin((26, 23, 21)), 1))
    finish_skin(nt, bsdf, c, ro, h, deep, ex)
    return m


def cut_end(name, tint=(150, 122, 88)):
    m, nt, bsdf = node_mat(name); c, r, h = scan(nt, "wood_cut", 1.0, tint, 1.2, raw=True)
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 40.0, 0.45, 0.7), 0.5), c, (*_lin((84, 62, 42)), 1))
    finish_skin(nt, bsdf, c, .85, h, 0.5, ((noise3(nt, ocoords(nt), 160.0, 4.0).outputs['Fac'], 0.8),)); return m


def cord(name, tint=(150, 122, 82), ply=0.011, dirt=0.4, shine=.75, fine=900.0):
    """Two-ply twisted cord: the twist and its fibres run slanting round every winding."""
    m, nt, bsdf = node_mat(name); uv = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(_uvn(nt, "photo"), uv.inputs[0])
    wr = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(_uvn(nt, "wrap"), wr.inputs[0])
    ph = _m(nt, 'ADD', _m(nt, 'MULTIPLY', wr.outputs[0], 1.0), _m(nt, 'DIVIDE', uv.outputs[1], ply))
    tw = _m(nt, 'ABSOLUTE', _m(nt, 'SINE', _m(nt, 'MULTIPLY', ph, math.pi)))                                # 0 in the groove between the plies
    cb = nt.nodes.new('ShaderNodeCombineXYZ'); nt.links.new(_m(nt, 'MULTIPLY', ph, 5.0), cb.inputs[0]); nt.links.new(_m(nt, 'MULTIPLY', uv.outputs[1], 60.0), cb.inputs[1])
    fib = nt.nodes.new('ShaderNodeTexNoise'); fib.inputs['Scale'].default_value = 2.2; fib.inputs['Detail'].default_value = 6.0; nt.links.new(cb.outputs[0], fib.inputs['Vector'])
    c = mixc(nt, mrange(nt, fib.outputs['Fac'], .3, .7), tuple(x * .5 for x in _lin(tint)) + (1,), tuple(min(1, x * 1.5) for x in _lin(tint)) + (1,))
    c = mixc(nt, mrange(nt, tw, 0.0, 0.55, 0.75, 0.0), c, (*_lin((46, 34, 22)), 1)); c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 45.0, .42, .7), dirt), c, (*_lin((58, 42, 28)), 1))
    finish_skin(nt, bsdf, c, shine, tw, 0.7, ((fib.outputs['Fac'], 0.35), (noise3(nt, ocoords(nt), fine, 2.0).outputs['Fac'], 0.12))); return m


def strap(name, tint=(98, 62, 38)):
    m, nt, bsdf = node_mat(name); c, r, h = scan(nt, "leather_brown", 0.16, tint, 1.0)
    wr = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(_uvn(nt, "wrap"), wr.inputs[0])
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 38.0, .42, .7), .6), c, (*_lin((44, 28, 18)), 1)); c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 70.0, .56, .7), .5), c, (*_lin((150, 108, 72)), 1))
    finish_skin(nt, bsdf, c, mrange(nt, r, .2, .9, .42, .72), h, 0.5, ((noise3(nt, ocoords(nt), 240.0, 4.0).outputs['Fac'], .4),)); return m


def pitch(name):
    m, nt, bsdf = node_mat(name); n = noise3(nt, ocoords(nt), 60.0, 5.0).outputs['Fac']
    c = mixc(nt, mrange(nt, n, .4, .7), (*_lin((66, 42, 26)), 1), (*_lin((112, 74, 44)), 1)); finish_skin(nt, bsdf, c, mrange(nt, n, .3, .7, .3, .6), n, 1.6); return m


def flint(name, tint=(70, 66, 61), cortex=None):
    """Glassy flint: cloudy and speckled inside, faint rings running out from the blows, thin edges lighter; cortex = (axis, from, to) chalky rind."""
    m, nt, bsdf = node_mat(name); c, r, h = scan(nt, "flint", 0.35, tint, 0.55, box=True); p = ocoords(nt)
    n1 = noise3(nt, p, 24.0, 6.0, 0.6, 0.6).outputs['Fac']
    c = _vm(nt, 'MULTIPLY', c, mixc(nt, mrange(nt, n1, .3, .7), (.55, .54, .53, 1), (1.55, 1.5, 1.42, 1)))
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 60.0, .64, .74, 3.0), .3), c, (*_lin((126, 120, 110)), 1)); c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 210.0, .67, .74, 2.0), .3), c, (*_lin((178, 172, 160)), 1))
    ge = nt.nodes.new('ShaderNodeNewGeometry'); c = mixc(nt, mrange(nt, ge.outputs['Pointiness'], .52, .60, 0.0, .55), c, (*_lin((164, 152, 132)), 1))
    ro = mrange(nt, noise3(nt, p, 90.0, 4.0).outputs['Fac'], .3, .7, .26, .44); rings = wave(nt, p, 190.0, 'RINGS', 'SPHERICAL', 2.5) if False else noise3(nt, ocoords(nt, (1, .35, 1)), 150.0, 2.0, .5, 1.2).outputs['Fac']
    if cortex:
        ax, a, b = cortex; k = _m(nt, 'ADD', mrange(nt, axis(nt, p, ax), a, b), _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', noise3(nt, p, 50.0, 4.0).outputs['Fac'], .5), .9)); k = mrange(nt, k, .45, .6, smooth=True)
        cc, _, _ = scan(nt, "stone_warm", 0.3, (176, 160, 134), 1.0, box=True); c = mixc(nt, k, c, cc); ro = mixc(nt, k, ro, (.9, .9, .9, 1))
    finish_skin(nt, bsdf, c, ro, rings, 0.35, ((h, .12), (noise3(nt, p, 700.0, 2.0).outputs['Fac'], .05))); return m


def straw(name, tint=(158, 138, 98), char=None):
    m, nt, bsdf = node_mat(name); c, r, h = scan(nt, "straw", 0.35, tint, 1.25)
    c = _vm(nt, 'MULTIPLY', c, mixc(nt, noise3(nt, ocoords(nt), 60.0, 4.0).outputs['Fac'], (.55, .52, .48, 1), (1.5, 1.5, 1.5, 1)))
    if char:
        b = _m(nt, 'ADD', mrange(nt, axis(nt, ocoords(nt), 1), char[0], char[1]), _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', noise3(nt, ocoords(nt), 50.0, 5.0).outputs['Fac'], .5), .8))
        c = mixc(nt, mrange(nt, b, .1, .6, 0.0, .8, smooth=True), c, (*_lin((60, 38, 20)), 1)); c = mixc(nt, mrange(nt, b, .5, .9, 0.0, .95, smooth=True), c, (*_lin((20, 17, 15)), 1))
    finish_skin(nt, bsdf, c, .85, h, 1.4); return m


# ---------------------------------------------------------------- the things

def _on(pts, rad):
    """at(y) for windings on a pole that runs along y."""
    ys = [p.y for p in pts]; n = len(pts) - 1
    def at(y):
        t = max(0.0, min(n - 1e-4, (ys[0] - y) / (ys[0] - ys[-1]) * n)); i = int(t)
        return pts[i].lerp(pts[i + 1], t - i), sum(rad(t, TAU * j / 8) for j in range(8)) / 8
    return at


def make_stone_axe():
    t = Thing(5); n = 46
    pts = [Vector((math.sin((1 - k / n) * 2.6 + .3) * .010 - .004, .285 - .605 * k / n, -.024 + .030 * math.sin((1 - k / n) * math.pi) ** 1.0 - .006 * k / n)) for k in range(n + 1)]
    g = grown(5, .0205, .0165, n, 3, .035)
    def rad(k, a):
        f = 1 - k / n; r = g(k, a) * (1 + .38 * math.exp(-((f - .87) / .10) ** 2)) * (1 + .30 * math.exp(-((f - .0) / .05) ** 2))         # swollen round the head, a knob at the end
        return r * (.80 if k in (0, n) else .95 if k in (1, n - 1) else 1.0)
    t.tube(pts, rad, 14, 0, capmat=5); at = _on(pts, rad); top, _ = at(.212)
    def shape(c):
        s = max(0., min(1., (c.y + .082) / .164)); return Vector((c.x * (.55 + .75 * s * s + .05 * s), c.y, c.z * (1.15 - .85 * s ** 2.2)))
    M = Matrix.Translation(Vector((top.x, top.y, top.z + .036))) @ Matrix.Rotation(math.pi / 2, 4, 'Z') @ Matrix.Rotation(math.pi / 2, 4, 'X') @ Matrix.Diagonal((1.18, 1.10, 1.0, 1.0))
    t.flint(flint_piece(.045, .082, .026, 41, bifacial=True, n_big=9, n_small=34, angles=170, rings=36), M, 2, 1900, shape)
    t.tube([Vector((top.x, top.y, top.z + z)) for z in (-.0335, -.031, -.024, 0, .024, .031, .0335)], lambda k, a: (.5, .92, 1, 1, 1, .92, .5)[k] * (.0165 * abs(math.sin(a)) ** 2 + .036 * abs(math.cos(a)) ** 2) * (1 + .10 * noise.noise(Vector((k * .8, math.cos(a) * 1.6, math.sin(a) * 1.6)))), 16, 4)
    t.wind(at, .128, .172, 9, .0021, 1); t.wind(at, .250, .272, 5, .0021, 1)
    for s in (-1, 1):
        for d in (-1, 1):
            for off in (-.0052, 0, .0052):                                                          # three strands side by side cross each cheek
                path = []
                for i in range(11):
                    u = i / 10; y = .212 + d * (-.052 + .104 * u) + off; c, r = at(max(.13, min(.272, y))); lift = math.sin(u * math.pi)
                    path.append(Vector((c.x + s * (max(r, .026 * lift) + .0022 + .0035 * lift * (1.15 if d > 0 else 1)), y, c.z + (-.021 + .042 * u) * (1 + .1 * off * 100))))
                t.strand(path, .0020, 1, 4)
    t.wind(at, -.292, -.165, 17, .0036, 3, sides=5, step=10, lift=.35)
    return t.done("SM_Item_StoneAxe", [wood("H_AxeWood", (140, 112, 80), grip=(-.33, .02)), cord("H_AxeSinew", (150, 126, 94), .009, .35, .6), flint("H_AxeFlint"), strap("H_AxeGrip"), pitch("H_AxePitch"), cut_end("H_AxeEnd")])


def _shaft(t, seed, r0, r1, n, L, bend):
    pts = pole(seed, L, n, bend); g = grown(seed, r0, r1, n, 6, .03)
    return pts, g


def make_spear():
    t = Thing(4); n = 64; pts, g = _shaft(t, 4, .0170, .0145, n, 2.012, .006)
    def rad(k, a):
        f = max(0., (k - (n - 11)) / 11.); r = g(k, a) * (1 - f ** 1.25 * .93)
        if 0 < f < 1: r *= 1 - .07 * abs(math.sin(a * 2.5 + k * .4))                                        # long knife cuts on the point
        return r * (.82 if k == 0 else 1)
    t.tube(pts, rad, 12, 0, cut=.26, capmat=1, caps=(True, False)); t.tube([pts[-1] + Vector((0, .0004, 0)), pts[-1] + Vector((0, -.004, 0))], lambda k, a: rad(n, a) * (1 - .9 * k), 12, 0)
    return t.done("SM_Item_Spear", [wood("H_SpearWood", (150, 124, 90), grip=(-.25, .35), char=(-.70, -1.0)), cut_end("H_SpearEnd")])


def make_stone_spear():
    t = Thing(8); n = 56; L = 1.885; pts = [p + Vector((0, .0575, 0)) for p in pole(8, L, n, .006)]; g = grown(8, .0170, .0142, n, 6, .03)
    rad = lambda k, a: g(k, a) * (.82 if k in (0, n) else 1)
    t.tube(pts, rad, 12, 0, cut=.26, capmat=4); at = _on(pts, rad); e = pts[-1]
    H = HEAD_SPEAR; M = Matrix.Translation(Vector((e.x, -.94 - (H[1] - .058), e.z))) @ Matrix.Rotation(math.pi, 4, 'Z')
    t.flint(flint_piece(H[0], H[1], H[2] * 2, 14, leaf=True, bifacial=True, n_big=13, n_small=40, angles=170, rings=34), M, 2, 1500, lambda c: Vector((c.x, c.y, c.z * .8)))
    t.tube([Vector((e.x, y, e.z)) for y in (-.872, -.884, -.896, -.908, -.918, -.925)], lambda k, a: (.0150, .0160, .0150, .0125, .0100, .004)[k] * (1 + .10 * noise.noise(Vector((k * .9, math.cos(a) * 1.5, math.sin(a) * 1.5)))) * (1 - .3 * abs(math.sin(a)) * k / 5), 12, 3)
    cone = lambda y: (Vector((e.x, y, e.z)), .0146 if y > -.885 else .0155 - (-.885 - y) * .13)
    t.wind(lambda y: at(y) if y > -.86 else cone(y), -.80, -.906, 25, .0019, 1, step=10)
    return t.done("SM_Item_StoneSpear", [wood("H_SSpearWood", (142, 116, 84), grip=(-.25, .35)), cord("H_SSpearSinew", (154, 130, 98), .008, .3, .55), flint("H_SSpearFlint", (82, 73, 63)), pitch("H_SSpearPitch"), cut_end("H_SSpearEnd")])


def make_stone_knife():
    t = Thing(53); n = 22; pts = [Vector((.0022 * math.sin(k * .16), .065 - .13 * k / n, 0)) for k in range(n + 1)]; g = grown(3, .0138, .0128, n, 1, .05)
    def rad(k, a): return g(k, a) * (1 + .13 * math.sin(math.pi * k / n)) * (.75 if k in (0, n) else .93 if k in (1, n - 1) else 1) * (1 - .12 * abs(math.sin(a)))
    t.tube(pts, rad, 16, 0, capmat=4); at = _on(pts, rad)
    t.flint(flint_piece(.025, .065, .016, 53, leaf=True, bifacial=True, n_big=13, n_small=44, angles=170, rings=36), Matrix.Translation(Vector((0, -.105, 0))) @ Matrix.Rotation(math.pi, 4, 'Z'), 2, 2200, lambda c: Vector((c.x, c.y, c.z * .8)))
    t.tube([Vector((0, y, 0)) for y in (-.0575, -.063, -.068, -.073, -.077, -.081)], lambda k, a: (.0135, .0152, .0152, .0128, .0090, .003)[k] * (1 + .12 * noise.noise(Vector((k * .9, math.cos(a) * 1.5, math.sin(a) * 1.5)))) * (1 - .35 * abs(math.sin(a)) * k / 5), 14, 3)
    t.wind(at, -.026, -.066, 11, .0018, 1, sides=6, step=14)
    return t.done("SM_Item_StoneKnife", [wood("H_KnifeWood", (128, 98, 68), grip=(-.03, .07), tile=.2), cord("H_KnifeCord", (144, 120, 88), .008, .35, .6), flint("H_KnifeFlint", (76, 69, 61)), pitch("H_KnifePitch"), cut_end("H_KnifeEnd")])


def _twigs(t, pts, rad, n, spec, mat, end):
    for s, ang, ln, r in spec:
        k = int(s * n); p = pts[k]; d = ((pts[k + 1] - p).normalized() * .6 + Vector((math.cos(ang), 0, math.sin(ang)))).normalized(); m = 8 if ln > .05 else 3
        tw = [p + d * (ln * i / m) + Vector((math.sin(i * .9), 0, math.cos(i * .7))) * .0022 * (ln > .05) for i in range(m + 1)]
        t.tube(tw, lambda i, a: r * (1.7 if i == 0 else 1.15 - .55 * i / m) * (1 + .06 * math.sin(a * 2 + i)), 8, mat, caps=(False, True), capmat=end, bulge=.002)


def make_stick():
    t = Thing(3); n = 44; L = .9
    pts = [Vector((math.sin(k / n * math.pi) * .022 + noise.noise(Vector((k * 5.6 / n, 3, 0))) * .010, L / 2 - L * k / n, math.sin(k / n * 5) * .006)) for k in range(n + 1)]; g = grown(3, .0205, .0135, n, 5)
    jag = lambda k, a: .55 + .3 * noise.noise(Vector((math.cos(a) * 2, math.sin(a) * 2, k))) if k in (0, n) else 1.0
    t.tube(pts, lambda k, a: g(k, a) * jag(k, a), 14, 0, capmat=1, bulge=.010)
    _twigs(t, pts, g, n, ((.32, .4, .13, .0075), (.62, 2.6, .03, .0065), (.15, 4.2, .022, .0070)), 0, 1)
    return t.done("SM_Item_Stick", [bark("H_StickBark", tint=(112, 92, 74), bare=.16), wood("H_StickEnd", (170, 136, 94), tile=.08)])


def make_digging_stick():
    return None


def make_torch():
    t = Thing(21); n = 34; L = .62; pts = [Vector((p.x, L / 2 - (L / 2 - p.y) * .88, p.z)) for p in pole(21, L, n, .004, .001)]; g = grown(21, .0165, .0185, n, 3)
    t.tube(pts, lambda k, a: g(k, a) * (.8 if k in (0, n) else 1), 14, 0, capmat=3); rnd = t.rnd; y0, y1 = -L / 2 + .172, -L / 2 - .018
    m = 14; prof = lambda u: .0205 + .0135 * math.sin(min(1, u * 1.15) * math.pi) ** .8 - .004 * u
    core = [Vector((pts[-1].x, y0 + (y1 - y0) * k / m, pts[-1].z)) for k in range(m + 1)]
    squeeze = lambda y: (1 - .55 * max(0., ((y0 - y) / (y0 - y1) - .82) / .18) ** 2) * (1 - .20 * math.exp(-((y - (y0 - .022)) / .010) ** 2) - .17 * math.exp(-((y - (y0 - .098)) / .011) ** 2))
    R = lambda u, y: prof(u) * squeeze(y)
    t.tube(core, lambda k, a: R(k / m, core[k].y) * (1 + .09 * noise.noise(Vector((math.cos(a) * 3.2, math.sin(a) * 3.2, k * .25)))), 20, 1, caps=(True, True), bulge=.012)
    for i in range(96):                                                                             # single stems standing off the bundle
        a = TAU * i / 96 + rnd.uniform(-.1, .1); u0, u1 = rnd.uniform(-.10, .25), rnd.uniform(.7, 1.05); tw = rnd.uniform(-.35, .35); up = rnd.uniform(.0004, .0040) ** 1 * (.35 if i % 4 else 1.2); path = []
        for k in range(5):
            q = k / 4; u = u0 + (u1 - u0) * q; y = y0 + (y1 - y0) * u; out = up * (.4 + .6 * abs(2 * q - 1)) + (rnd.uniform(0, .003 if i % 5 else .009) if k in (0, 4) else 0)
            rr = R(max(0, min(1, u)), y) + out; aa = a + tw * q; path.append(Vector((core[0].x + math.cos(aa) * rr, y, core[0].z + math.sin(aa) * rr)))
        t.tube(path, lambda k, _a: rnd_r[i % 5] * (1 - .5 * (k == 4)), 3, 1, caps=(False, False), cut=1)
    on = lambda y: (core[0], R(max(0, min(1, (y - y0) / (y1 - y0))), y) + .0012)
    t.wind(on, y0 - .013, y0 - .031, 5, .0024, 2); t.wind(on, y0 - .089, y0 - .107, 5, .0024, 2)
    return t.done("SM_Item_Torch", [bark("H_TorchBark", tint=(104, 84, 66), bare=.22, lichen=.2, char=(-.05, -.25)), straw("H_TorchStraw", char=(y0 - .12, y1 - .01)), cord("H_TorchCord", (134, 106, 68), .010, .5, .85), cut_end("H_TorchEnd")])


rnd_r = (.0009, .0012, .0007, .0010, .0014)


def make_log():
    t = Thing(33); n = 26; L = 1.1; pts = [Vector((math.sin(k * .24) * .007, -L / 2 + L * k / n, 0)) for k in range(n + 1)]; g = grown(33, .088, .083, n, 0)
    def rad(k, a):
        r = g(k, a) + .0035 * noise.noise(Vector((math.cos(a) * 5, math.sin(a) * 5, k * .55))); return r * (.90 if k in (0, n) else 1)
    t.tube(pts, rad, 26, 0, cut=.6, capmat=1, bulge=.006)
    _twigs(t, pts, g, n, ((.3, .9, .105, .013), (.66, 3.6, .100, .010)), 0, 1)
    return t.done("SM_Item_Log", [bark("H_LogBark", "bark_spruce", (92, 78, 66), .62, 4.0, lichen=.45), cut_end("H_LogEnd", (158, 128, 92))], 45)


HEAD_SPEAR = (.026, .085, .0085)
MAKE = {"stone_axe": ("Item_StoneAxe", make_stone_axe, 2048, .6), "spear": ("Item_Spear", make_spear, 2048, .5), "stone_spear": ("Item_StoneSpear", make_stone_spear, 2048, .6),
        "stone_knife": ("Item_StoneKnife", make_stone_knife, 2048, .65), "stick": ("Item_Stick", make_stick, 1024, .2), "torch": ("Item_Torch", make_torch, 2048, .2), "log": ("Item_Log", make_log, 2048, .2)}

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    for key in [a for a in argv[1:] if a[0] != "{"]:
        reset_scene(); name, make, size, shine = MAKE[key]; ob = make(); size = size if argv[0] == "export" else 1024
        if argv[0] == "export":
            bake_set(ob, None, name, size=size, ao=True, rough=True, ao_strength=.6, max_smooth=shine)
            for l in ("photo", "wrap"): ob.data.uv_layers.remove(ob.data.uv_layers[l])
            export_fbx([ob], "Items/SM_%s.fbx" % name)
        lo, hi = Vector(ob.bound_box[0]), Vector(ob.bound_box[6]); print("DONE", name, tris(ob), [round(x, 3) for x in lo], [round(x, 3) for x in hi]); _shot(ob, "hm_%s.jpg" % key, json.loads(argv[-1]) if argv[-1][0] == "{" else {})
