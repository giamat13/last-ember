"""The small hand things (digging stick, fishing rod, bone, bone tools, antler, antler pick, snare), made with le_handmade.py's kit.
Same size, place and file names as before.

blender -b -Y --python Blender/tools/le_handmade_small.py -- <look|export> bone [...] [{"at":[x,y,z],"zoom":1.5}]"""
import os, sys

_H = os.path.dirname(os.path.abspath(__file__))
exec(open(os.path.join(_H, "le_handmade.py")).read().rsplit('\nif __name__ == "__main__"', 1)[0], globals())

V = Vector


# ---------------------------------------------------------------- geometry

def _closed_tube(pts, rad, sides=20, sx=1.0, sz=1.0, bulge=0.0):
    t = Thing(1)
    rings = t.tube(pts, lambda k, a: rad[k], sides, 0, bulge=bulge)
    for ring, p in zip(rings, pts):
        for v in ring:
            v.co.x = p.x + (v.co.x - p.x) * sx; v.co.z = p.z + (v.co.z - p.z) * sz
    return t.bm


def _ball(c, r):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0, matrix=Matrix.Translation(V(c)) @ Matrix.Diagonal((*r, 1.0)))
    return bm


def _object(bms):
    me = bpy.data.meshes.new("blob"); out = bmesh.new()
    for b in bms:
        bmesh.ops.recalc_face_normals(b, faces=b.faces); tmp = bpy.data.meshes.new("p"); b.to_mesh(tmp); b.free(); out.from_mesh(tmp); bpy.data.meshes.remove(tmp)
    out.to_mesh(me); out.free(); return link(bpy.data.objects.new("blob", me))


def _apply(ob, kind, **kw):
    md = ob.modifiers.new("m", kind)
    for k, v in kw.items(): setattr(md, k, v)
    select_only(ob); bpy.ops.object.modifier_apply(modifier=md.name)


def blob(t, parts, mat, tris_, voxel, cuts=(), smooth=3, shape=None):
    """Grown shape: closed parts melted into one skin (voxel union), optional holes cut, then thinned to tris_."""
    ob = _object(parts); _apply(ob, 'REMESH', mode='VOXEL', voxel_size=voxel)
    for q in cuts:                                                  # one at a time: cutters may overlap each other
        cut = _object([q]); _apply(ob, 'BOOLEAN', operation='DIFFERENCE', object=cut, solver='EXACT'); bpy.data.objects.remove(cut)
    if cuts: _apply(ob, 'REMESH', mode='VOXEL', voxel_size=voxel)
    if smooth: _apply(ob, 'SMOOTH', iterations=smooth, factor=0.5)
    piece = bmesh.new(); piece.from_mesh(ob.data); bpy.data.objects.remove(ob); bmesh.ops.triangulate(piece, faces=piece.faces)
    t.flint(piece, Matrix.Identity(4), mat, tris_, shape); t.stone = -1


def fit(ob, lo, hi):
    """Stretch onto the old model's box, so the poses in the game still hold."""
    vs = ob.data.vertices; a = [min(v.co[i] for v in vs) for i in range(3)]; b = [max(v.co[i] for v in vs) for i in range(3)]
    for v in vs:
        for i in range(3): v.co[i] = lo[i] + (v.co[i] - a[i]) * (hi[i] - lo[i]) / (b[i] - a[i])
    ob.data.update(); return ob


# ---------------------------------------------------------------- surfaces

def bone_skin(name, tint=(184, 170, 144), ends=None, furrow=0.0, pale=(), scratch=0.0, grain=(1, .05, 1), size=1.0):
    """ends = (middle y, half length): yellowed towards both ends; pale = worn tips (points); size < 1 shrinks the detail for tiny things."""
    m, nt, bsdf = node_mat(name); c, r, h = scan(nt, "bone", 0.2 * size, tint, 1.3, box=True); p = ocoords(nt); k = 1.0 / size
    c = _vm(nt, 'MULTIPLY', c, mixc(nt, mrange(nt, noise3(nt, p, 34.0 * k, 6.0, 0.65).outputs['Fac'], .32, .68), (.70, .65, .57, 1), (1.22, 1.22, 1.22, 1)))
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 19.0 * k, .46, .70), .55), c, (*_lin(tuple(int(x * f) for x, f in zip(tint, (.74, .64, .50)))), 1))
    ex = []
    if furrow:
        f = noise3(nt, ocoords(nt, grain), 230.0 * k, 4.0, 0.55, 0.8).outputs['Fac']
        fm = mrange(nt, f, .40, .52, 1.0, 0.0, smooth=True)
        c = mixc(nt, _m(nt, 'MULTIPLY', fm, .8 * furrow), c, (*_lin((48, 33, 22)), 1)); ex.append((f, 1.2 * furrow))
        pearl = noise3(nt, p, 330.0, 2.0).outputs['Fac']; c = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, pearl, .58, .7), .5 * furrow), c, (*_lin((172, 146, 112)), 1))
    crack = noise3(nt, ocoords(nt, (1, .035, 1)), 120.0 * k, 2.0, 0.5, 0.4).outputs['Fac']
    cm = _m(nt, 'MULTIPLY', mrange(nt, _m(nt, 'ABSOLUTE', _m(nt, 'SUBTRACT', crack, .5)), .004, .016, 1.0, 0.0), spotty(nt, 28.0 * k, .42, .58))
    c = mixc(nt, _m(nt, 'MULTIPLY', cm, .6), c, (*_lin((60, 42, 28)), 1))
    pores = spotty(nt, 640.0 * k, .60, .68, 2.0); c = mixc(nt, _m(nt, 'MULTIPLY', pores, .6 * min(1.0, size)), c, (*_lin((88, 66, 44)), 1))
    ge = nt.nodes.new('ShaderNodeNewGeometry')
    c = mixc(nt, mrange(nt, ge.outputs['Pointiness'], .44, .50, .65, 0.0), c, (*_lin((76, 55, 36)), 1))            # dirt in the hollows
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 55.0 * k, .56, .72, 6.0), .45), c, (*_lin((92, 70, 48)), 1))
    if ends:
        y = axis(nt, p, 1); e = mrange(nt, _m(nt, 'ABSOLUTE', _m(nt, 'SUBTRACT', y, ends[0])), ends[1] * .45, ends[1], 0.0, .75, smooth=True)
        c = mixc(nt, e, c, (*_lin(tuple(int(x * f) for x, f in zip(tint, (.80, .69, .52)))), 1))
    ro = mrange(nt, noise3(nt, p, 60.0 * k, 5.0).outputs['Fac'], .3, .7, .45, .70)
    for q in pale:
        d = _vm(nt, 'SUBTRACT', p, tuple(q)); ln = nt.nodes.new('ShaderNodeVectorMath'); ln.operation = 'LENGTH'; nt.links.new(d, ln.inputs[0])
        w = mrange(nt, _m(nt, 'ADD', ln.outputs['Value'], _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', noise3(nt, p, 90.0, 4.0).outputs['Fac'], .5), .04)), .008, .038, 1.0, 0.0, smooth=True)
        c = mixc(nt, w, c, (*_lin((192, 174, 140)), 1)); ro = _m(nt, 'SUBTRACT', ro, _m(nt, 'MULTIPLY', w, .08))
    if scratch:
        s = noise3(nt, ocoords(nt, (.25, 1, .25)), 700.0 * k, 2.0).outputs['Fac']; c = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, s, .60, .68), .35 * scratch), c, (*_lin((214, 200, 170)), 1))
        ex.append((s, .12 * scratch))
    ex.append((pores, -.18 * min(1.0, size)))
    finish_skin(nt, bsdf, c, ro, h, .25 * size, tuple(ex)); return m


def digger(name):
    """Barked pole, the far end (+y) whittled bare, scorched and caked with dry earth."""
    m, nt, bsdf = node_mat(name)
    c, r, h = scan(nt, "bark_stick", .45, (104, 84, 66), 1.1); w, _, wh = scan(nt, "wood_bare", .3, (152, 120, 84), 1.2)
    p = ocoords(nt); y = axis(nt, p, 1)
    yn = _m(nt, 'ADD', y, _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', noise3(nt, ocoords(nt, (1, .35, 1)), 55.0, 5.0).outputs['Fac'], .5), .09))
    bare = mrange(nt, yn, .285, .295, 0.0, 1.0)
    rub = _m(nt, 'MULTIPLY', spotty(nt, 17.0, .63, .66, 6.0, (1, .3, 1)), .9)
    mask = _m(nt, 'MAXIMUM', bare, rub)
    c = mixc(nt, mask, c, w); h = mixc(nt, mask, h, wh)
    c = _vm(nt, 'MULTIPLY', c, mixc(nt, noise3(nt, p, 14.0, 5.0).outputs['Fac'], (.6, .58, .56, 1), (1.4, 1.38, 1.36, 1)))
    c = mixc(nt, mrange(nt, y, -.12, .02, 0.0, .45, smooth=True), c, mixc(nt, mrange(nt, y, .08, .2, 0.0, 1.0), (*_lin((70, 50, 34)), 1), c))   # hand grease
    c = mixc(nt, mrange(nt, yn, .34, .41, 0.0, .85, smooth=True), c, (*_lin((52, 34, 22)), 1)); c = mixc(nt, mrange(nt, yn, .40, .455, 0.0, .9, smooth=True), c, (*_lin((24, 20, 18)), 1))
    mud, _, mh = scan(nt, "dry_mud", .12, (146, 122, 92), 1.0, box=True)
    e = _m(nt, 'MULTIPLY', mrange(nt, y, .33, .42, 0.0, 1.0), spotty(nt, 62.0, .43, .50, 6.0))
    c = mixc(nt, e, c, mud); h = mixc(nt, e, h, mh)
    finish_skin(nt, bsdf, c, mixc(nt, e, (.72,) * 3 + (1,), (.95,) * 3 + (1,)), h, 0.9, ((e, .9),)); return m


# ---------------------------------------------------------------- the things

def make_digging_stick():
    t = Thing(61); L = .902
    ys = [-.453 + .803 * k / 32 for k in range(33)] + [.350 + .099 * k / 12 for k in range(1, 13)]; n = len(ys) - 1
    pts = [V((math.sin((y + .453) / L * 6.3) * .005 + noise.noise(V(((y + .453) * 5.5, 61, 0))) * .004, y, noise.noise(V(((y + .453) * 4.4, 61, 9))) * .003)) for y in ys]
    g = grown(61, .0205, .0190, n, 5)
    rad = lambda k, a: g(k, a) * (.84 if k == 0 else 1) * (1 - .12 * max(0.0, (ys[k] - .35) / .099))
    rings = t.tube(pts, rad, 16, 0, capmat=2, bulge=.002)
    zc = pts[-1].z
    for y0, z0, z1, side in ((.350, .0185, -.0022, 1), (.362, -.0185, -.0092, -1)):          # one long flat knife cut on top, a short one below
        along = V((0, .449 - y0, z1 - z0)).normalized(); no = V((0, -along.z, along.y)) * side
        got = bmesh.ops.bisect_plane(t.bm, geom=t.bm.verts[:] + t.bm.edges[:] + t.bm.faces[:], plane_co=V((0, y0, zc + z0)), plane_no=no, clear_outer=True)
        for f in bmesh.ops.edgenet_fill(t.bm, edges=[e for e in got['geom_cut'] if isinstance(e, bmesh.types.BMEdge) and e.is_boundary])['faces']:
            f.material_index = 2
            for l in f.loops: l[t.uv].uv = V((l.vert.co.x, l.vert.co.y)); l[t.ph].uv = (l.vert.co.x, l.vert.co.y); l[t.wr].uv = (0, 1)
    _twigs(t, pts, g, n, ((.22, .7, .016, .0065), (.55, 3.5, .012, .0060)), 0, 1)
    fresh = wood("H_DigCut", tint=(196, 166, 118), tile=.16, rough=(.55, .75)); nt = fresh.node_tree
    col = next(x for x in nt.nodes if x.type == 'BSDF_PRINCIPLED').inputs['Base Color']; old = col.links[0].from_socket
    sp = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(ocoords(nt), sp.inputs[0])
    hard = mrange(nt, _m(nt, 'ADD', sp.outputs[1], _m(nt, 'MULTIPLY', spotty(nt, 60.0, .3, .7), .030)), .395, .455, 0.0, .9, smooth=True)   # hardened in the fire
    nt.links.new(mixc(nt, hard, old, (*_lin((66, 40, 22)), 1)), col)
    return fit(t.done("SM_Item_DiggingStick", [digger("H_DigStick"), cut_end("H_DigEnd"), fresh]), (-.026, -.459, -.022), (.025, .452, .022))


def _hook(t, mat, origin, scale, tris_):
    pts = [V((0, .028 - .03 * k / 6, 0)) for k in range(7)]
    pts += [V((.0085 - .0085 * math.cos(math.pi * k / 8), -.002 - .0085 * math.sin(math.pi * k / 8), 0)) for k in range(1, 9)]
    pts[-8:] = [V((.0085 - .0085 * math.cos(math.pi * k / 16), -.002 - .0085 * math.sin(math.pi * k / 16), 0)) for k in range(1, 17)]
    pts += [V((.0172, .004, 0)), V((.0163, .009, 0)), V((.0150, .0135, 0))]
    n = len(pts) - 1
    rad = [.0022 * (1 - .82 * max(0.0, (k - (n - 4)) / 4)) for k in range(n + 1)]
    parts = [_closed_tube([origin + p * scale for p in pts], [r * scale for r in rad], 12, sz=.85),
             _ball(origin + V((0, .0272, 0)) * scale, (.0029 * scale, .0016 * scale, .0024 * scale)),
             _ball(origin + V((0, .0302, 0)) * scale, (.0022 * scale, .0016 * scale, .0019 * scale))]
    blob(t, parts, mat, tris_, .00022 * scale, smooth=2)


def make_bone_hook():
    t = Thing(13); _hook(t, 0, V((0, 0, 0)), 1.0, 1400)
    return fit(t.done("SM_Item_BoneHook", [bone_skin("H_Hook", (180, 164, 132), ends=(.008, .022), scratch=1.0, size=.3)], 50), (-.003, -.013, -.003), (.019, .030, .003))


def make_bone_awl():
    t = Thing(22); n = 24
    pts = [V((.0012 * math.sin(k / n * 3), .058 - .119 * k / n, 0)) for k in range(n + 1)]
    rad = [max(.0007, (.0090 - .0022 * math.exp(-((k / n - .24) / .12) ** 2)) * (1 - (k / n) ** 1.7) ** .9 + .0004) * (1 + .16 * noise.noise(V((k * .5, 22, 0)))) for k in range(n + 1)]
    parts = [_closed_tube(pts, rad, 20, sx=1.1, sz=1.0),
             _ball((.0042, .0555, -.001), (.0078, .0095, .0090)), _ball((-.0052, .0575, -.002), (.0066, .0090, .0085)), _ball((.0000, .050, -.002), (.0085, .012, .0075))]  # half a joint as the grip
    cuts = [_closed_tube([V((x, y, z)) for x, y, z in ((.000, .048, .0145), (.001, .02, .0118), (-.001, -.02, .0105), (.000, -.062, .0092))], [.0095, .0105, .0092, .0090], 24, sx=1.6),  # split face
            _closed_tube([V((0, y, .0030)) for y in (.052, .03, .0, -.025)], [.0030, .0034, .0022, .0004], 16),                  # marrow channel
            _closed_tube([V((-.012, .066, 0)), V((.012, .063, 0))], [.0022, .0022], 12)]
    blob(t, parts, 0, 598, .0005, cuts, smooth=4)
    return fit(t.done("SM_Item_BoneAwl", [bone_skin("H_Awl", (180, 164, 134), ends=(.0, .062), scratch=.9, size=.45)], 50), (-.012, -.061, -.015), (.012, .067, .015))


def make_bone_needle():
    t = Thing(23); n = 30
    pts = [V((0, .0345 - .0695 * k / n, 0)) for k in range(n + 1)]
    rad = [max(.00018, .00185 * (1 - (k / n) ** 2.2)) * (.8 if k == 0 else 1) for k in range(n + 1)]
    parts = [_closed_tube(pts, rad, 16, sx=.8, sz=1.1), _ball((0, .0290, 0), (.0014, .0062, .0029))]
    eye = _closed_tube([V((-.006, .0292, 0)), V((.006, .0292, 0))], [.00085, .00085], 16)
    for v in eye.verts: v.co.y = .0292 + (v.co.y - .0292) * 2.4                                                                       # a long slot, ground through
    blob(t, parts, 0, 598, .00016, [eye], smooth=2)
    return fit(t.done("SM_Item_BoneNeedle", [bone_skin("H_Needle", (190, 176, 146), ends=(0, .036), scratch=1.0, size=.2)], 50), (-.002, -.035, -.003), (.002, .036, .003))


def make_bone():
    t = Thing(12); n = 30
    at = lambda u: V((math.sin(u * math.pi) * .0065 - .001, -.080 + .156 * u, 0))
    pts = [at(k / n) for k in range(n + 1)]
    rad = [.0072 + .0058 * max(0, 1 - k / n / .25) ** 2 + .0048 * max(0, (k / n - .70) / .30) ** 2 for k in range(n + 1)]
    parts = [_closed_tube(pts, rad, 24, sx=1.08, sz=.88),
             # far end: two rounded condyles, a deep groove between them
             _ball((.0062, -.0815, .0005), (.0074, .0105, .0150)), _ball((-.0068, -.0800, -.0005), (.0062, .0100, .0128)),
             _ball((-.0005, -.0745, 0), (.0120, .0135, .0100)), _ball((.0125, -.0730, .001), (.0040, .0070, .0055)),
             # near end: ball on a neck, trochanter beside it
             _closed_tube([V((.000, .064, 0)), V((.0075, .078, 0))], [.0095, .0075], 20), _ball((.0085, .0815, .0005), (.0096, .0110, .0118)),
             _ball((-.0068, .0770, .0015), (.0072, .0145, .0100)), _ball((-.0062, .0855, .002), (.0050, .0075, .0065))]
    cuts = [_closed_tube([V((0, -.102, -.02)), V((0, -.102, .02))], [.0075, .0075], 24, sx=.36, sz=1.0)]
    cuts.append(_ball((0, -.084, .0165), (.0022, .016, .006))); cuts.append(_ball((0, -.084, -.0165), (.0022, .016, .006)))
    blob(t, parts, 0, 2400, .00065, cuts, smooth=6)
    return fit(t.done("SM_Item_Bone", [bone_skin("H_Bone", (182, 169, 142), ends=(0, .094), scratch=.3, size=.8)], 55), (-.014, -.094, -.018), (.017, .094, .018))


def _curve(a, b, c, m):
    a, b, c = V(a), V(b), V(c)
    return [a.lerp(b, i / m).lerp(b.lerp(c, i / m), i / m) for i in range(m + 1)]


def _tine(start, mid, end, r0, r1, m=14, sx=1.0, swell=.75):
    pts = _curve(start, mid, end, m)
    rad = [(r0 + (r1 - r0) * (i / m) ** 1.1) * (1 + swell * max(0, 1 - i / m / .22) ** 2) for i in range(m + 1)]
    return _closed_tube(pts, rad, 16, sx=sx, bulge=r1)


def make_antler():
    t = Thing(21); n = 36
    beam = [V((math.sin(k / n * 2.4) * .09, -.342 + .702 * k / n, math.sin(k / n * math.pi) * .048)) for k in range(n + 1)]
    rad = [(.0200 - .0110 * (k / n) ** 1.2) * (1 + .06 * noise.noise(V((k * .4, 21, 0)))) for k in range(n + 1)]
    parts = [_closed_tube(beam, rad, 20, sx=.86, sz=1.12, bulge=.009)]
    rnd = t.rnd
    for i in range(26):                                                                                          # burr: a rough beaded ring
        a = TAU * i / 26
        parts.append(_ball((math.cos(a) * .0228 + rnd.uniform(-.001, .001), -.344 + rnd.uniform(-.003, .003), math.sin(a) * .0252), (rnd.uniform(.0040, .0058),) * 3))
    parts.append(_ball((0, -.346, 0), (.0225, .011, .025)))
    # brow tine: up and back over the burr, ending in a small palm with three points
    b = beam[3]
    parts.append(_tine(b, b + V((-.004, -.004, .075)), V((-.006, -.263, .112)), .0105, .0095))
    # a soft flat palm spreading from the tine, ending in three short uneven points
    for c, r in (((-.006, -.263, .112), (.0080, .016, .018)), ((-.007, -.253, .130), (.0056, .033, .028)), ((-.008, -.244, .146), (.0046, .044, .024))):
        parts.append(_ball(c, r))
    tips = [V((-.012, -.312, .192)), V((-.011, -.246, .198)), V((-.008, -.174, .168))]        # uneven: long, longest, short and low
    for root, tip in zip((V((-.007, -.262, .132)), V((-.008, -.245, .142)), V((-.008, -.222, .142))), tips):
        parts.append(_tine(root, root.lerp(tip, .5) + V((0, 0, .004)), tip, .0170, .0028, 10, sx=.30, swell=0))
    # top tines, curving forward as they grow
    for k, mid, tip, r in ((25, (-.012, .070, .020), (-.018, .115, .052), .0100), (31, (.050, .045, .000), (.078, .082, .012), .0085), (34, (-.028, .040, .034), (-.028, .072, .066), .0074)):
        p = beam[k]; end = p + V(tip); parts.append(_tine(p, p + V(mid), end, r, .0024)); tips.append(end)
    tips.append(beam[-1])
    blob(t, parts, 0, 2980, .0015, smooth=4)
    ob = t.done("SM_Item_Antler", [bone_skin("H_Antler", (122, 96, 70), furrow=1.0, pale=tips, grain=(1, .09, 1))], 55)
    return fit(ob, (-.022, -.362, -.024), (.164, .367, .202))


def make_antler_pick():
    t = Thing(24); n = 24
    pts = [V((math.sin(k / n * 5) * .003 + noise.noise(V((k * 5 / n, 24, 0))) * .002, -.305 + .557 * k / n, noise.noise(V((k * 4 / n, 24, 9))) * .002)) for k in range(n + 1)]
    g = grown(24, .0168, .0150, n, 4, .03)
    rad = lambda k, a: g(k, a) * (.82 if k in (0, n) else 1) * (1 + .12 * math.exp(-((k / n - .02) / .05) ** 2))
    t.tube(pts, rad, 12, 0, capmat=3); ys = [p.y for p in pts]
    def at(y):
        u = max(0.0, min(n - 1e-3, (y - ys[0]) / (ys[-1] - ys[0]) * n)); i = int(u)
        return pts[i].lerp(pts[i + 1], u - i), sum(rad(i, TAU * j / 8) for j in range(8)) / 8
    y0 = .220
    head = _curve((0, y0, -.120), (0, y0 + .052, .010), (0, y0 - .012, .178), 24)
    hr = [.0215 - .0185 * max(0, (k - 9) / 15) ** 1.25 for k in range(25)]
    parts = [_closed_tube(head, hr, 20, sx=.9, bulge=.003), _ball((0, y0 + .002, -.116), (.0245, .0225, .009))]
    rnd = t.rnd
    for i in range(18):
        a = TAU * i / 18
        parts.append(_ball((math.cos(a) * .0222, y0 + math.sin(a) * .0205 + .002, -.116 + rnd.uniform(-.003, .003)), (rnd.uniform(.0038, .0052),) * 3))
    parts.append(_tine((0, y0 + .016, -.066), (0, y0 - .020, -.074), (0, y0 - .044, -.092), .0095, .0035, 8, swell=.5))       # stub of the next tine
    blob(t, parts, 1, 850, .0012, smooth=4)
    t.wind(at, .176, .200, 6, .0030, 2, sides=4, step=8, lift=.6)
    t.wind(at, .236, .246, 2, .0030, 2, sides=4, step=8, lift=.6)
    for s in (-1, 1):                                                                             # crossed turns over the joint
        for d in (-1, 1):
            path = []
            for i in range(9):
                u = i / 8; y = y0 + d * (-.032 + .060 * u); c, r = at(max(.0, min(.245, y))); out = max(r, .0235 * math.sin(u * math.pi) ** .5) + .0030
                a = (u - .5) * 2.2
                path.append(V((c.x + s * out * math.cos(a), y, c.z + out * math.sin(a))))
            t.strand(path, .0028, 2, 4)
    ob = t.done("SM_Item_AntlerPick", [wood("H_PickWood", (134, 106, 76), grip=(-.30, -.10), tile=.22), bone_skin("H_PickAntler", (122, 96, 70), furrow=.9, pale=[head[-1]], grain=(1, 1, .09), scratch=.5),
                                       strap("H_PickStrap"), cut_end("H_PickEnd")], 50)
    return fit(ob, (-.034, -.309, -.132), (.026, .267, .183))


def make_fishing_rod():
    t = Thing(14); n = 40; L = 2.2
    axis_ = lambda u: V((math.sin(u * 14.4) * .0035, L * u, -.09 * u ** 2.2))
    pts = [axis_(k / n) for k in range(n + 1)]; g = grown(14, .0138, .0036, n, 7)
    rad = lambda k, a: g(k, a) * (.8 if k == 0 else 1)
    t.tube(pts, rad, 12, 0, capmat=3, bulge=.007)
    at = lambda y: (axis_(y / L), .0138 - .0102 * y / L + .0003)
    t.wind(at, .448, .491, 11, .0019, 1, sides=5, step=13, loose=.02, tail=False)
    t.wind(at, .455, .481, 3, .0017, 1, sides=5, step=14, lift=2.4, loose=.02, tail=False)                    # second layer
    tip = pts[-1]
    t.wind(at, 2.172, 2.192, 4, .0013, 1, sides=4, step=9)
    a, b = at(.491)[0] + V((0, 0, -.0142)), tip + V((0, 0, -.0045))
    t.strand([a.lerp(b, u) + V((0, 0, -.006 * math.sin(math.pi * u))) for u in (i / 24 for i in range(25))], .0008, 1, 4)
    _hook(t, 2, V((.012, .47, .012)), .8, 300)
    eye = V((.012, .47 + .0288 * .8, .012))
    t.strand(_curve((.004, .490, .0135), (.012, .500, .017), eye, 8), .0008, 1, 4)
    t.wind(lambda y: (V((eye.x, y, eye.z)), .0014), eye.y - .0035, eye.y - .0005, 3, .0007, 1, sides=4, step=8, tail=False)
    return t.done("SM_Item_FishingRod", [bark("H_Rod", tint=(112, 90, 68), bare=.62, lichen=.15), cord("H_RodLine", (158, 140, 104), .009, .35, .7),
                                         bone_skin("H_RodHook", (180, 164, 132), size=.3, scratch=1.0), cut_end("H_RodEnd")], 80)


def make_snare():
    t = Thing(62)
    def stake(x, z0, z1, r, n):
        pts = [V((x + noise.noise(V((k * 3 / n, x * 30, 0))) * .006, noise.noise(V((k * 3 / n, x * 30, 5))) * .004, z0 + (z1 - z0) * k / n)) for k in range(n + 1)]
        rad = lambda k, a: r * (.12 if k == 0 else .62 if k == 1 else 1 - .12 * k / n) * (.72 if k == n - 2 else 1) * (1 + .09 * noise.noise(V((math.cos(a) * 2, math.sin(a) * 2, k * .4 + x))))
        t.tube(pts, rad, 12, 0, capmat=2, caps=(True, True), bulge=.003)
    stake(-.259, -.040, .278, .0215, 14)
    stake(.133, -.030, .180, .0085, 10)
    def rope(path, r=.0042, pitch_=.034):
        """Two plies really twisted round each other: a two-lobed section that turns along the cord."""
        pts, s = [path[0]], [0.0]
        for p, q in zip(path, path[1:]):
            m = max(1, math.ceil((q - p).length / (pitch_ / 3.3)))
            for i in range(1, m + 1): pts.append(p.lerp(q, i / m))
        for p, q in zip(pts, pts[1:]): s.append(s[-1] + (q - p).length)
        t.tube(pts, lambda k, a: r * (1 + .30 * math.cos(2 * (a - TAU * s[k] / pitch_ / 2))), 5, 1, cut=.2)
    c = lambda a: V((.02 + .11 * math.cos(a), .004 * math.sin(a * 3), .136 + .106 * math.sin(a) - .008 * max(0, -math.sin(a)) ** 3))
    rope([c(math.radians(165) + TAU * i / 40) for i in range(41)], .0037)
    knot = c(math.radians(165))
    rope([V((-.245, 0, .212)), V((-.200, 0, .186)), V((-.150, 0, .160)), knot], .0040)
    t.wind(lambda y: (knot, .004), knot.y - .006, knot.y + .006, 2, .0030, 1, sides=4, step=10, tail=False)                      # slip knot
    ring = lambda cx, cz, r: [V((cx + r * math.cos(TAU * i / 11), r * math.sin(TAU * i / 11), cz + .0064 * i / 22)) for i in range(23)]
    rope(ring(-.259, .210, .0235), .0034)                                                                                        # tied round the stake
    top = c(math.radians(90))
    t.strand([V((.134, -.006, .162)), V((.128, -.004, .208)), V((.075, -.002, .236)), top], .0014, 1, 4)                         # holder thread
    t.tube([V((.133 + .0095 * math.cos(TAU * i / 9), .0095 * math.sin(TAU * i / 9), .158 + .006 * i / 18)) for i in range(19)], lambda k, a: .0018, 4, 1)
    ob = t.done("SM_Snare", [bark("H_SnareBark", tint=(108, 90, 70), bare=.2, tile=.25), cord("H_SnareCord", (152, 130, 94), .012, .35, .8),
                             cut_end("H_SnareEnd", (176, 142, 100))])
    return fit(ob, (-.282, -.022, -.040), (.142, .024, .280))


def make_fire_drill():
    """Fire bow lying ready: 46 cm bent bow, its cord looped twice round a 24 cm spindle that rests in a 28 x 6 x 2 cm hearth board."""
    t = Thing(39); n = 30; z = .033
    bow = [V((.030 + .072 * math.sin(math.pi * k / n), .230 - .460 * k / n, z + .003 * math.sin(k * .5))) for k in range(n + 1)]; g = grown(39, .0098, .0080, n, 4)
    t.tube(bow, lambda k, a: g(k, a) * (.8 if k in (0, n) else 1), 12, 0, capmat=3)
    m = 24; x = lambda k: -.170 + .240 * k / m                                                                    # spindle: thick in the middle, blunt burnt foot on the board
    prof = lambda k: .0110 * (min(1, .62 + k * .19) if k < 3 else min(1, .45 + (m - k) * .11) if k > m - 6 else 1)
    t.tube([V((x(k), 0, z)) for k in range(m + 1)], lambda k, a: prof(k) * (1 - .05 * abs(math.sin(a * 3.5 + k * .3))), 12, 1, capmat=3)
    r = .0110 + .0017; loop = [V((.022 + .010 * i / 24, r * math.sin(TAU * i / 12), z + r * math.cos(TAU * i / 12))) for i in range(25)]
    a, b = bow[-2], bow[1]
    t.strand([a.lerp(loop[0], k / 8) for k in range(8)] + loop + [loop[-1].lerp(b, k / 8) for k in range(1, 9)], .0017, 2, 6)
    on = _on(bow, g); t.wind(on, .224, .208, 5, .0017, 2); t.wind(on, -.224, -.208, 5, .0017, 2)
    c = V((-.112, 0, .010)); rows = 14
    for ring in t.tube([c + V((0, -.140 + .280 * k / rows, 0)) for k in range(rows + 1)], lambda k, a: .03, 24, 1, capmat=3):   # round tube pressed into a split board
        for v in ring:
            d = V((v.co.x - c.x, 0, v.co.z - c.z)).normalized(); f = (abs(d.x) ** 7 + abs(d.z) ** 7) ** (-1 / 7)
            v.co.x = c.x + d.x * f * (.030 + .0016 * noise.noise(V((v.co.y * 22, d.x, 3)))); v.co.z = c.z + d.z * f * .010
    for y in (-.085, -.045, .045):                                                                                # burnt sockets, each with its notch to the edge
        t.tube([V((c.x, y, .0165)), V((c.x, y, .0206))], lambda k, a: .0088, 14, 4)
        t.tube([V((c.x - .006, y, .0190)), V((c.x - .0315, y, .0190))], lambda k, a: .0015 + .0018 * k, 6, 4)
    return t.done("SM_Item_FireDrill", [bark("H_DrillBark", tint=(108, 88, 68), bare=.25, tile=.25), wood("H_DrillWood", (168, 136, 94), tile=.18), cord("H_DrillCord", (140, 112, 74), .010, .5, .85),
                                        cut_end("H_DrillEnd"), wood("H_DrillChar", (26, 20, 16), tile=.1, rough=(.8, .95))])


MAKE = {"fire_drill": ("Item_FireDrill", make_fire_drill, 1024, .25), "digging_stick": ("Item_DiggingStick", make_digging_stick, 1024, .25), "fishing_rod": ("Item_FishingRod", make_fishing_rod, 2048, .3),
        "bone": ("Item_Bone", make_bone, 1024, .45), "bone_awl": ("Item_BoneAwl", make_bone_awl, 512, .5), "bone_needle": ("Item_BoneNeedle", make_bone_needle, 512, .55),
        "bone_hook": ("Item_BoneHook", make_bone_hook, 512, .5), "antler": ("Item_Antler", make_antler, 1024, .4),
        "antler_pick": ("Item_AntlerPick", make_antler_pick, 1024, .4), "snare": ("Snare", make_snare, 1024, .2)}

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    for key in [a for a in argv[1:] if a[0] != "{"]:
        reset_scene(); name, make, size, shine = MAKE[key]; ob = make(); size = size if argv[0] == "export" else 1024
        if argv[0] == "export":
            bake_set(ob, None, name, size=size, ao=True, rough=True, ao_strength=.6, max_smooth=shine)
            for l in ("photo", "wrap"): ob.data.uv_layers.remove(ob.data.uv_layers[l])
            export_fbx([ob], "Props/SM_Snare.fbx" if key == "snare" else "Items/SM_%s.fbx" % name)
        vs = ob.data.vertices; lo = [round(min(v.co[i] for v in vs), 3) for i in range(3)]; hi = [round(max(v.co[i] for v in vs), 3) for i in range(3)]
        print("DONE", key, ob.name, tris(ob), lo, hi); _shot(ob, "hm_%s.jpg" % key, json.loads(argv[-1]) if argv[-1][0] == "{" else {})
