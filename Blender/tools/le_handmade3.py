"""Hand-made batch 3: birch bark, bark cup, clay cups, ember carrier, tinder fungus, mud, fat.
   blender -b -Y --python Blender/tools/le_handmade3.py -- look|export <keys> [{"at":[x,y,z],"zoom":1.5}]"""
import os
__file__ = os.path.abspath(__file__)
_here, _main = os.path.dirname(__file__), __name__
__name__ = "le_parts"
exec(open(os.path.join(_here, "le_handmade2.py"), encoding="utf-8-sig").read())
__name__ = _main
from mathutils import Vector as V, noise

N = 56


def grid(t, rows, mat, closed=True, flat=False, flip=False):
    """Skins rows of points (one vertex per point, rows of one point are a pole). mat: index or f(row, column).
    "photo" UV = metres round / along, so scans and painted detail wrap with the part."""
    vr = [[t.bm.verts.new(p) for p in r] for r in rows]
    n = max(len(r) for r in rows); at = t._spot(); along = 0.0
    girth = max(sum((r[(i + 1) % n] - r[i]).length for i in range(n)) for r in rows if len(r) == n)
    for k in range(len(rows) - 1):
        a, b = vr[k], vr[k + 1]; step = (rows[k + 1][0] - rows[k][0]).length
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            cs = [(a[i % len(a)], i, 0), (a[j % len(a)], i + 1, 0), (b[j % len(b)], i + 1, 1), (b[i % len(b)], i, 1)]
            cs = [c for x, c in enumerate(cs) if c[0] not in [d[0] for d in cs[:x]]]
            if flip: cs = cs[::-1]
            f = t.bm.faces.new([c[0] for c in cs]); f.material_index = mat(k, i) if callable(mat) else mat; f.smooth = True
            for l, (_, col, row) in zip(f.loops, cs):
                u = V((col / n * girth, along + row * step))
                l[t.uv].uv = (V((l.vert.co.x, l.vert.co.y)) if flat else u) + at; l[t.ph].uv = u; l[t.wr].uv = (col / n, girth)
        along += step
    return vr


def lathe(t, prof, mat, shape=None, n=N, cuts=()):
    """prof: (r, z) from the bottom centre round to the inner centre. shape(r, z, angle, k) -> (r, z).
    cuts: rows where the UVs split (each part its own picture)."""
    def row(k):
        r, z = prof[k]
        if r == 0: return [V((0, 0, z))]
        out = []
        for i in range(n):
            a = TAU * i / n; rr, zz = shape(r, z, a, k) if shape else (r, z)
            out.append(V((math.cos(a) * rr, math.sin(a) * rr, zz)))
        return out
    rows = [row(k) for k in range(len(prof))]
    marks = [0, *cuts, len(prof) - 1]; vr = []
    for s, e in zip(marks, marks[1:]):
        flat = len(rows[s]) == 1 or len(rows[e]) == 1
        vr.append(grid(t, rows[s:e + 1], lambda k, i, s=s: mat(k + s) if callable(mat) else mat, flat=flat))
    bmesh.ops.remove_doubles(t.bm, verts=[v for g in vr for r in g for v in r], dist=1e-6)


def fit(ob, lo, hi):
    me = ob.data
    a = [min(v.co[i] for v in me.vertices) for i in range(3)]; b = [max(v.co[i] for v in me.vertices) for i in range(3)]
    for v in me.vertices:
        for i in range(3): v.co[i] = lo[i] + (v.co[i] - a[i]) * (hi[i] - lo[i]) / (b[i] - a[i])


def _sep(nt, vec):
    s = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(vec, s.inputs[0]); return s.outputs


def _c(rgb): return (*_lin(rgb), 1)


def fine(nt, scale): return noise3(nt, ocoords(nt), scale, 3.0).outputs['Fac']


def birch_white(name, axis=2):
    """Outer birch: chalk white, peeling pinkish flakes, dark lenticels lying round the trunk (thin along `axis`)."""
    m, nt, bsdf = node_mat(name)
    thin = [1.0, 1.0, 1.0]; thin[axis] = 7.0
    c = mixc(nt, spotty(nt, 38.0, .38, .68), _c((232, 228, 216)), _c((200, 194, 180)))
    peel = spotty(nt, 24.0, .56, .62, 6.0, tuple(2.0 if i == axis else 1.0 for i in range(3)))
    c = mixc(nt, _m(nt, 'MULTIPLY', peel, .8), c, _c((205, 172, 138)))
    dash = spotty(nt, 80.0, .60, .66, 2.0, tuple(thin)); dash2 = spotty(nt, 190.0, .62, .68, 1.0, tuple(thin))
    c = mixc(nt, dash, c, _c((62, 48, 38))); c = mixc(nt, _m(nt, 'MULTIPLY', dash2, .7), c, _c((100, 80, 62)))
    c = mixc(nt, spotty(nt, 17.0, .66, .72), c, _c((88, 80, 72)))
    finish_skin(nt, bsdf, c, .78, _m(nt, 'SUBTRACT', 1.0, dash), .5, ((peel, .25), (fine(nt, 700.0), .08))); return m


def birch_tan(name, axis=2, tint=(176, 130, 86)):
    m, nt, bsdf = node_mat(name)
    c, r, h = scan(nt, "leather_pale", .09, tint, 1.0, box=True)
    thin = [1.0, 1.0, 1.0]; thin[axis] = 10.0
    st = spotty(nt, 55.0, .5, .66, 3.0, tuple(thin))
    c = mixc(nt, _m(nt, 'MULTIPLY', st, .65), c, _c((104, 70, 44))); c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 26.0, .45, .72), .5), c, _c((200, 162, 118)))
    finish_skin(nt, bsdf, c, .72, h, .3, ((st, .3),)); return m


def clay(name, tint, rough, wet=0.0, cracked=0.0, kind="clay", grit=1.0):
    m, nt, bsdf = node_mat(name)
    c, r, h = scan(nt, kind, .22, tint, .8, box=True)
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 30.0, .4, .7), .55), c, _c(tuple(int(x * .72) for x in tint)))
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 420.0, .63, .68), .8 * grit), c, _c((188, 176, 156)))
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 260.0, .62, .68), .8 * grit), c, _c((42, 32, 24)))
    height = h
    if cracked:
        _, _, ch = scan(nt, "dry_mud", .16, tint, 1.0, box=True)
        crack = mrange(nt, ch, .12, .34, 1.0, 0.0, smooth=True)
        c = mixc(nt, _m(nt, 'MULTIPLY', crack, cracked), c, _c((70, 56, 42))); height = ch
    if wet:
        sh = spotty(nt, 34.0, .42, .62)
        c = mixc(nt, _m(nt, 'MULTIPLY', sh, .5), c, _c(tuple(int(x * .65) for x in tint)))
        rough = mixc(nt, sh, (rough,) * 3 + (1,), (rough * .55,) * 3 + (1,))
    finish_skin(nt, bsdf, c, rough, height, .5 if wet else .9, ((noise3(nt, ocoords(nt), 130.0, 4.0).outputs['Fac'], .5),)); return m


def top_row(z, h): return z > h - .006


# ---------------------------------------------------------------- birch bark

def make_birch_bark(name="SM_Item_BirchBark", outer=None):
    t = Thing(31); nx, nu = 26, 24; th = .0022

    def pt(i, k, off):
        x = i / (nx - 1) - .5; u = k / (nu - 1)
        a = math.radians(-118 + 250 * u); r = .0235 - .009 * u - off * th          # off 0 = outer face
        edge = max(0.0, abs(x) * 2 - .8) * 5
        r -= .003 * edge * edge + .0012 * noise.noise(V((x * 9, u * 5, 1)))
        ragged = .004 * noise.noise(V((u * 11, x * 2, 7))) + .0016 * noise.noise(V((u * 37, x * 3, 2)))
        lip = .0035 * noise.noise(V((x * 14, k, 4))) if k in (0, nu - 1) else 0.0
        return V((x * .102 + ragged * abs(x) * 2, math.cos(a) * r + lip, math.sin(a) * r))
    rows_o = [[pt(i, k, 0) for i in range(nx)] for k in range(nu)]
    rows_i = [[pt(i, k, 1) for i in range(nx)] for k in range(nu)]
    o = grid(t, rows_o, 0, closed=False, flip=True); n = grid(t, rows_i, 1, closed=False)
    loop = lambda g: g[0] + [r[-1] for r in g[1:]] + g[-1][::-1][1:] + [r[0] for r in g[::-1][1:-1]]
    lo, li = loop(o), loop(n); at = t._spot(); s = 0.0
    for j in range(len(lo)):                                                        # the cut edge shows the layers
        q = (j + 1) % len(lo); d = (lo[q].co - lo[j].co).length
        f = t.bm.faces.new((lo[j], lo[q], li[q], li[j])); f.material_index = 2
        for l, uv in zip(f.loops, ((s, 0), (s + d, 0), (s + d, th), (s, th))): l[t.uv].uv = V(uv) + at; l[t.ph].uv = uv; l[t.wr].uv = (0, 1)
        s += d
    ob = t.done(name, [outer() if outer else birch_white("H3_BirchOut", 0), birch_tan("H3_BirchIn", 0), birch_tan("H3_BirchEdge", 0, (140, 96, 62))], angle=50)
    fit(ob, (-.0517, -.0059, 0.0), (.0508, .0282, .0432))
    return ob


def make_willow_bark():
    return make_birch_bark("SM_Item_WillowBark", lambda: bark("H3_WillowOut", "bark_oak", (116, 104, 84), .09, 1.6, lichen=.25))


# ---------------------------------------------------------------- bark cup, ember carrier

SEAM = .35


def flap(a, width=.55):
    """The overlapping end of the folded sheet: proud at its cut edge, thinning back into the wall."""
    d = (a - SEAM + .1) % TAU
    return max(0.0, 1.0 - d / width) if d < width else 0.0


def cord_ring(t, r, z, mat, turns_dz=0.0, rad=.0011, n=52, wob=0.0004):
    pts = [V((math.cos(a) * (r + wob * math.sin(a * 9)), math.sin(a) * (r + wob * math.sin(a * 9)), z + wob * math.sin(a * 7) + turns_dz * a / TAU))
           for a in (TAU * i / n for i in range(n + 1))]
    t.strand(pts, rad, mat, sides=5)


def make_bark_cup():
    t = Thing(32); T = .0025
    prof = [(0, 0), (.028, 0), (.031, .012), (.036, .040), (.040, .068), (.0405, .0738), (.0394, .0756), (.040 - T, .0740), (.040 - T, .068),
            (.036 - T, .040), (.031 - T, .012), (.027 - T, T), (0, T)]

    def shape(r, z, a, k):
        fold = .0007 * noise.noise(V((math.cos(a) * 3, math.sin(a) * 3, z * 60)))
        if k <= 5: r += .0017 * flap(a) + fold                                       # outside only: the tea inside stays put
        if z > .066: z += .0011 * math.sin(a * 2 + 1) + .0006 * noise.noise(V((a * 4, 0, 3)))
        return r, z
    lathe(t, prof, lambda k: 0 if 1 <= k < 5 else (2 if k in (0, 5, 6) else 1), shape, cuts=(1, 5, 7, 11))
    ro = lambda z: .031 + (z - .012) * (.0093 / .058) + .0017
    for j in range(6):                                                              # root stitches along the seam
        z = .014 + j * .0102; r = ro(z) + .0003
        pts = [V((math.cos(a) * rr, math.sin(a) * rr, zz)) for a, rr, zz in ((SEAM - .2, r - .0014, z), (SEAM - .14, r + .0006, z + .001), (SEAM + .1, r + .0003, z + .0048), (SEAM + .17, r - .0025, z + .0054))]
        t.strand(pts, .0009, 3, sides=5)
    cord_ring(t, .0408, .0682, 3, .0022, .0010)
    cord_ring(t, .0409, .0704, 3, .0012, .0009)
    return t.done("SM_Item_BarkCup", [birch_white("H3_CupOut"), birch_tan("H3_CupIn"), birch_tan("H3_CupEdge", 2, (150, 104, 66)), cord("H3_CupRoot", (128, 94, 58), ply=.006)], angle=50)


def make_ember_carrier():
    t = Thing(33)
    prof = [(0, 0), (.043, 0), (.046, .004), (.0458, .040), (.0455, .075), (.045, .105), (.0425, .106), (.0502, .1062), (.0510, .110), (.0506, .128),
            (.048, .1325), (.034, .1335), (.016, .134), (0, .134)]

    def shape(r, z, a, k):
        if 1 <= k <= 5: r += .0018 * flap(a, .7) + .0006 * noise.noise(V((math.cos(a) * 3, math.sin(a) * 3, z * 45)))
        if 7 <= k <= 9: r += .0012 * flap(a + 2.4, .6) + .0004 * noise.noise(V((a * 3, z * 60, 5)))
        if 10 <= k: z += .0006 * noise.noise(V((math.cos(a) * r * 90, math.sin(a) * r * 90, 2)))
        return r, z
    lathe(t, prof, lambda k: 0 if 2 <= k < 6 or 7 <= k < 9 else (1 if k >= 10 else 2), shape, cuts=(1, 6, 10))
    for j in range(7):
        z = .013 + j * .0128; r = .0475
        pts = [V((math.cos(a) * rr, math.sin(a) * rr, zz)) for a, rr, zz in ((SEAM - .2, r - .002, z), (SEAM - .14, r + .0008, z + .001), (SEAM + .08, r + .0003, z + .0062), (SEAM + .15, r - .003, z + .007))]
        t.strand(pts, .00115, 3, sides=5)
    for z, r in ((.0075, .0468), (.1115, .0516)):
        cord_ring(t, r, z, 3, .0028, .0012); cord_ring(t, r, z + .0028, 3, .0012, .0011)
    for s in (-1, 1):                                                               # lid ties
        a = math.pi * (1.0 + .5 * s) + .4
        pts = [V((math.cos(a + d) * r, math.sin(a + d) * r, z)) for d, r, z in ((0, .0502, .114), (.02, .0495, .104), (.05, .047, .09), (.03, .0465, .078))]
        t.strand(pts, .001, 3, sides=5)
    soot = birch_tan("H3_EmberTop", 0, (150, 112, 78)); nt = soot.node_tree
    link_in = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color']
    old = link_in.links[0].from_socket
    x, y, z = _sep(nt, ocoords(nt)); d = _m(nt, 'SQRT', _m(nt, 'ADD', _m(nt, 'MULTIPLY', x, x), _m(nt, 'MULTIPLY', y, y)))
    mask = _m(nt, 'MULTIPLY', mrange(nt, _m(nt, 'ADD', d, _m(nt, 'MULTIPLY', spotty(nt, 90.0, .3, .7), .012)), .018, .036, 1.0, 0.0, smooth=True), .9)
    nt.links.new(mixc(nt, mask, old, _c((34, 28, 24))), link_in)
    return t.done("SM_Item_EmberCarrier", [birch_white("H3_EmbOut"), soot, birch_tan("H3_EmbEdge", 2, (140, 98, 62)), cord("H3_EmbRoot", (124, 92, 58), ply=.007)], angle=50)


# ---------------------------------------------------------------- clay cups

def clay_cup(name, mat, seed, lumps=1.0):
    t = Thing(seed); W = .006
    prof = [(0, 0), (.027, 0), (.032, .004), (.0362, .014), (.039, .025), (.0405, .045), (.0394, .057), (.038, .068), (.0372, .0737), (.0359, .0757),
            (.0345, .0752), (.0372 - .0035, .072), (.038 - W, .067), (.0405 - W, .045), (.039 - W, .026), (.031 - W + .002, .013), (.022, .0103), (0, .010)]
    rnd = random.Random(seed)
    dents = [(rnd.uniform(0, TAU), rnd.uniform(.022, .056)) for _ in range(7)]

    def shape(r, z, a, k):
        if 2 <= k <= 9:                                                             # finger dents and pinch ridges outside
            for da, dz in dents:
                q = (((a - da + math.pi) % TAU - math.pi) * .04 / .0085) ** 2 + ((z - dz) / .0105) ** 2
                if q < 1: r -= .0028 * (1 - q) ** 1.2 * lumps
            r += .0009 * lumps * noise.noise(V((math.cos(a) * 3.3, math.sin(a) * 3.3, z * 55 + seed)))
        if z > .06: z += (.0013 * math.sin(a * 3 + seed) + .0009 * noise.noise(V((a * 5, seed, 1)))) * min(1.0, (z - .06) / .012)
        return r, z
    lathe(t, prof, 0, shape, cuts=(1, 9, 16))
    return t.done(name, [mat], angle=60)


def make_clay_dry():
    return clay_cup("SM_Item_ClayCupDry", clay("H3_ClayDry", (162, 140, 114), .93, cracked=.55), 41)


def make_clay_wet():
    return clay_cup("SM_Item_ClayCupWet", clay("H3_ClayWet", (96, 72, 52), .42, wet=1.0), 41, 1.15)


def make_clay_fired():
    m = clay("H3_ClayFired", (168, 112, 76), .78, grit=.9); nt = m.node_tree
    col = next(x for x in nt.nodes if x.type == 'BSDF_PRINCIPLED').inputs['Base Color']; old = col.links[0].from_socket
    c = mixc(nt, spotty(nt, 26.0, .40, .66), old, _c((138, 122, 110)))                      # orange-grey where the fire licked unevenly
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 22.0, .52, .70, 6.0), .9), c, _c((48, 38, 32)))   # soot
    nt.links.new(c, col)
    return clay_cup("SM_Item_ClayCup", m, 41)


# ---------------------------------------------------------------- tinder fungus

def make_tinder_fungus():
    t = Thing(34); n = 30
    # (reach, height): top of the hoof from the trunk out to the rim, then the pore face back in
    prof = [(.001, .081), (.012, .0805), (.022, .078), (.026, .0755), (.033, .0715), (.043, .063), (.046, .058), (.053, .052), (.060, .043), (.0625, .038),
            (.067, .032), (.0705, .024), (.0712, .018), (.069, .012), (.065, .009), (.059, .0095), (.045, .006), (.025, .0025), (.001, 0)]
    rows = []
    for k, (r, z) in enumerate(prof):
        row = []
        for i in range(n + 1):
            a = math.pi * i / n
            w = 1 + .09 * noise.noise(V((a * 2.2, r * 40, 3))) + .035 * noise.noise(V((a * 9, r * 90, 8)))
            dz = .0025 * noise.noise(V((a * 3, r * 60, 11))) if 1 < k < 14 else 0.0
            row.append(V((math.cos(a) * r * w, math.sin(a) * r * w * 1.4, z + dz)))
        rows.append(row)
    vr = grid(t, rows, lambda k, i: 0 if k < 13 else 1, closed=False, flip=True)
    at = t._spot()
    for k in range(len(rows) - 1):                                                  # the flat torn back
        f = t.bm.faces.new((vr[k][0], vr[k + 1][0], vr[k + 1][-1], vr[k][-1])); f.material_index = 2
        for l in f.loops: l[t.uv].uv = V((l.vert.co.x, l.vert.co.z)) + at; l[t.ph].uv = (l.vert.co.x, l.vert.co.z); l[t.wr].uv = (0, 1)
    top, nt, bsdf = node_mat("H3_FungusTop")
    c, ro, h = scan(nt, "stone_warm", .12, (134, 128, 118), 1.0, box=True)
    x, y, z = _sep(nt, ocoords(nt))
    wob = _m(nt, 'MULTIPLY', spotty(nt, 45.0, .3, .7), .004)
    d = _m(nt, 'ADD', _m(nt, 'SQRT', _m(nt, 'ADD', _m(nt, 'MULTIPLY', x, x), _m(nt, 'MULTIPLY', _m(nt, 'MULTIPLY', y, y), .5))), wob)
    band = _m(nt, 'SINE', _m(nt, 'MULTIPLY', d, TAU / .014)); band2 = _m(nt, 'SINE', _m(nt, 'MULTIPLY', d, TAU / .0045))
    c = mixc(nt, mrange(nt, band, .2, .9, 0.0, .75, smooth=True), c, _c((72, 62, 52)))
    c = mixc(nt, mrange(nt, band, -.95, -.4, .6, 0.0, smooth=True), c, _c((178, 170, 154)))
    c = mixc(nt, mrange(nt, band2, .6, 1.0, 0.0, .4), c, _c((60, 48, 38)))
    c = mixc(nt, mrange(nt, d, .060, .070, 0.0, .9, smooth=True), c, _c((168, 134, 98)))
    finish_skin(nt, bsdf, c, .9, _m(nt, 'ADD', _m(nt, 'MULTIPLY', band, .3), _m(nt, 'MULTIPLY', band2, .1)), 1.6, ((h, .8), (fine(nt, 500.0), .15)))
    pore, nt, bsdf = node_mat("H3_FungusPores")
    holes = spotty(nt, 650.0, .52, .62, 1.0)
    c = mixc(nt, spotty(nt, 40.0, .35, .65), _c((150, 112, 76)), _c((118, 84, 56)))
    c = mixc(nt, _m(nt, 'MULTIPLY', holes, .75), c, _c((62, 42, 28)))
    finish_skin(nt, bsdf, c, .92, _m(nt, 'SUBTRACT', 1.0, holes), .7)
    back, nt, bsdf = node_mat("H3_FungusBack")
    c, ro, h = scan(nt, "bark_oak", .09, (120, 88, 60), 1.0, box=True)
    finish_skin(nt, bsdf, c, .9, h, 1.5)
    ob = t.done("SM_Item_TinderFungus", [top, pore, back], angle=55)
    fit(ob, (-.0715, 0.0, 0.0), (.0707, .1002, .0812))
    return ob


# ---------------------------------------------------------------- mud, fat

def weld(ob, voxel, want):
    """Overlapping lumps become one skin (buried faces would bake black), then thinned to `want` triangles."""
    select_only(ob)
    md = ob.modifiers.new("v", 'REMESH'); md.mode = 'VOXEL'; md.voxel_size = voxel; bpy.ops.object.modifier_apply(modifier="v")
    md = ob.modifiers.new("d", 'DECIMATE'); md.ratio = min(1.0, want / sum(len(p.vertices) - 2 for p in ob.data.polygons)); bpy.ops.object.modifier_apply(modifier="d")
    for p in ob.data.polygons: p.use_smooth = True
    smart_uv(ob, angle=66, margin=0.004)


def lump_into(t, centre, size, sub, seed, mat, rough=(.22, .07)):
    b = bmesh.new(); bmesh.ops.create_icosphere(b, subdivisions=sub, radius=1.0)
    vs = {}
    for v in b.verts:
        d = v.co.normalized()
        r = 1 + rough[0] * noise.fractal(d * 1.6 + V((seed, 0, 0)), 1.0, 2.0, 3) + rough[1] * noise.noise(d * 6.0 + V((0, seed, 0)))
        vs[v.index] = V(centre) + V((d.x * size[0], d.y * size[1], d.z * size[2])) * r
    nv = {i: t.bm.verts.new(p) for i, p in vs.items()}; at = t._spot()
    for f in b.faces:
        g = t.bm.faces.new([nv[v.index] for v in f.verts]); g.material_index = mat; g.smooth = True
        for l in g.loops: l[t.uv].uv = V((l.vert.co.x, l.vert.co.y + l.vert.co.z)) + at; l[t.ph].uv = (l.vert.co.x, l.vert.co.y); l[t.wr].uv = (0, 1)
    b.free()
    return list(nv.values())


def make_mud():
    t = Thing(35)
    for v in lump_into(t, (0, 0, .030), (.078, .064, .044), 4, 12, 0):
        for off, turn in ((-.028, .2), (.002, -.1), (.032, .15)):                    # finger prints dragged across the top
            g = max(0.0, 1.0 - abs(v.co.x - off - turn * v.co.y) / .011)
            if v.co.z > .03: v.co.z -= .009 * g * g
        if v.co.z < .006: v.co.z = .006 + (v.co.z - .006) * .12
    for c, s, seed in (((.052, -.028, .012), (.026, .022, .016), 3), ((-.05, .03, .010), (.022, .02, .013), 5)):
        for v in lump_into(t, c, s, 3, seed, 0): v.co.z = max(v.co.z, .0)
    ob = t.done("SM_Item_Mud", [clay("H3_Mud", (84, 62, 44), .78, grit=.8)], angle=60)
    weld(ob, .0022, 2400)
    fit(ob, (-.0797, -.0674, -.0018), (.080, .0633, .0775))
    return ob


def make_fat():
    t = Thing(36)
    for c, s, sub, seed in (((-.012, .0, .0), (.042, .032, .027), 4, 34), ((.028, -.006, .004), (.030, .028, .024), 4, 7), ((.006, .016, .010), (.028, .022, .021), 3, 19),
                            ((-.036, -.014, -.008), (.022, .02, .016), 3, 23), ((.014, -.022, -.010), (.024, .018, .015), 3, 29)):
        lump_into(t, c, s, sub, seed, 0, (.2, .11))
    m, nt, bsdf = node_mat("H3_Fat")
    c, ro, h = scan(nt, "leather_pale", .12, (190, 170, 134), .7, box=True)
    c = mixc(nt, spotty(nt, 55.0, .42, .68), c, _c((206, 194, 166)))
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 28.0, .5, .72), .55), c, _c((188, 148, 90)))
    skin = spotty(nt, 34.0, .55, .66, 6.0)                                          # thin membrane, pink-grey, with fine veins
    c = mixc(nt, _m(nt, 'MULTIPLY', skin, .55), c, _c((158, 108, 92)))
    vein = mrange(nt, _m(nt, 'ABSOLUTE', _m(nt, 'SUBTRACT', noise3(nt, ocoords(nt), 75.0, 3.0).outputs['Fac'], .5)), 0.0, .018, 1.0, 0.0, smooth=True)
    c = mixc(nt, _m(nt, 'MULTIPLY', _m(nt, 'MULTIPLY', vein, skin), .8), c, _c((150, 74, 66)))
    crease = noise3(nt, ocoords(nt), 110.0, 3.0).outputs['Fac']
    finish_skin(nt, bsdf, c, mrange(nt, skin, 0, 1, .66, .50), crease, 1.6, ((fine(nt, 420.0), .2),))
    ob = t.done("SM_Item_Fat", [m], angle=70)
    weld(ob, .0014, 2600)
    fit(ob, (-.0592, -.0455, -.0331), (.0615, .0404, .0374))
    return ob


# key: (bake name, maker, max smoothness, ao strength)
MAKE3 = {"birch_bark": ("Item_BirchBark", make_birch_bark, .3, .6), "willow_bark": ("Item_WillowBark", make_willow_bark, .25, .7), "bark_cup": ("Item_BarkCup", make_bark_cup, .25, .5),
         "clay_fired": ("Item_ClayCup", make_clay_fired, .3, .6), "clay_dry": ("Item_ClayCupDry", make_clay_dry, .2, .6), "clay_wet": ("Item_ClayCupWet", make_clay_wet, .6, .6),
         "ember_carrier": ("Item_EmberCarrier", make_ember_carrier, .25, .5), "tinder_fungus": ("Item_TinderFungus", make_tinder_fungus, .2, .6),
         "mud": ("Item_Mud", make_mud, .34, .55), "fat": ("Item_Fat", make_fat, .4, .5)}

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]; opt = json.loads(argv[-1]) if argv[-1][0] == "{" else {}
    for key in [a for a in argv[1:] if a[0] != "{"]:
        reset_scene(); name, make, shine, ao = MAKE3[key]
        ob = make()
        if argv[0] == "export":
            bake_set(ob, None, name, size=1024, ao=True, rough=True, ao_strength=ao, max_smooth=shine)
            for l in [u.name for u in ob.data.uv_layers if u.name in ("photo", "wrap")]: ob.data.uv_layers.remove(ob.data.uv_layers[l])
            export_fbx([ob], "Items/SM_%s.fbx" % name)
        co = [v.co for v in ob.data.vertices]
        print("DONE", name, ob.name, tris(ob), [round(min(p[i] for p in co), 4) for i in range(3)], [round(max(p[i] for p in co), 4) for i in range(3)])
        if "turn" in opt: ob.data.transform(Matrix.Rotation(math.radians(opt["turn"]), 4, "Z")); ob.data.update()
        _shot(ob, "hm_%s.jpg" % key, opt)
