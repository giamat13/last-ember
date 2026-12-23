"""Bow, arrow and feather (#68), made with le_handmade.py's kit. The bow has a shape key "Draw": limbs bent, string pulled to the cheek.

blender -b -Y --python Blender/tools/le_bow.py -- <look|export> bow|arrow|feather [...] [{"at":[x,y,z],"zoom":1.5}]"""
import os, sys

_H = os.path.dirname(os.path.abspath(__file__))
exec(open(os.path.join(_H, "le_handmade_small.py")).read().rsplit('\nif __name__ == "__main__"', 1)[0], globals())

HALF, BRACE = .60, .15                       # half length of the bow, string to grip at rest (m)
TIP_X, TIP_Y, NOCK = .30, .52, .57           # full draw: where the tips and the middle of the string go
STRING = .585                                # the string is tied this far from the middle


def _rest(y): return V((BRACE * (y / HALF) ** 2, y, 0))
def _bent(y): return V((TIP_X * (y / HALF) ** 2, TIP_Y * y / HALF, 0))


def _drawn(co, is_string):
    y = co.y
    if is_string:
        end = _bent(math.copysign(STRING, y or 1.0)); k = min(1.0, abs(y) / STRING)
        return V((NOCK + (end.x - NOCK) * k + co.x - _rest(STRING).x, end.y * k, co.z))
    slope = lambda f: math.atan2((f(y + .001) - f(y - .001)).x, (f(y + .001) - f(y - .001)).y)
    turn = Matrix.Rotation(slope(_rest) - slope(_bent), 3, 'Z')
    return turn @ (co - _rest(y)) + _bent(y)


def make_bow():
    """1.2 m bow of two whittled sticks spliced at the grip, bound with sinew, strung with cord."""
    t = Thing(68); n = 34
    for sg in (1, -1):
        g = grown(68 + sg, .0088, .0160, n, 3, .05); y = lambda k: sg * (HALF - (HALF + .10) * k / n)
        pts = [_rest(y(k)) + V((sg * -.0065 * min(1, max(0, (.16 - sg * y(k)) / .10)), 0, noise.noise(V((k * .12, sg, 4))) * .004 * min(1, k / 6))) for k in range(n + 1)]
        t.tube(pts, lambda k, a, g=g: g(k, a) * (.6 if k == 0 else 1 - max(0, (k - n + 6) / 6) * .55), 12, 0, cut=.26, capmat=2)
    at = lambda y: (_rest(y), .0088 + .0072 * (1 - abs(y) / HALF) + .0045 * max(0, 1 - abs(y) / .12))
    for a, b, turns in ((.105, .060, 14), (-.060, -.105, 14)): t.wind(at, a, b, turns, .0016, 1, sides=4, step=8)
    t.wind(lambda y: (_rest(y), at(y)[1] + .0008), .056, -.056, 9, .0066, 4, sides=6, step=11, lift=.12, loose=.02, tail=False)
    for sg in (1, -1): t.wind(at, sg * STRING, sg * (STRING - .012), 4, .0015, 3, sides=4, step=8)
    x = _rest(STRING).x
    t.strand([V((x, STRING - 2 * STRING * k / 24, 0)) for k in range(25)], .0016, 3, 5)
    return t.done("SK_Item_Bow", [wood("H_BowWood", (150, 116, 78), grip=(-.10, .10)), cord("H_BowSinew", (168, 142, 104), .008, .3, .55), cut_end("H_BowEnd"),
                                  cord("H_BowString", (150, 126, 88), .009, .3, .7), strap("H_BowGrip", (96, 62, 40))])


def string_of(ob):
    return {v for p in ob.data.polygons if p.material_index == 3 for v in p.vertices if abs(ob.data.vertices[v].co.y) < STRING - .02}


def add_draw(ob, string):
    ob.shape_key_add(name="Basis"); key = ob.shape_key_add(name="Draw"); key.value = 0.0
    for v in ob.data.vertices: key.data[v.index].co = _drawn(v.co, v.index in string)


def plume(name, tint=(112, 96, 80)):
    """Barbs slanting off the quill, darker bars across, a pale down foot."""
    m, nt, bsdf = node_mat(name); o = ocoords(nt); x, y = _m(nt, 'ABSOLUTE', axis(nt, o, 0)), axis(nt, o, 1)
    slant = _m(nt, 'ADD', y, _m(nt, 'MULTIPLY', x, 1.1))
    barb = _m(nt, 'ADD', _m(nt, 'MULTIPLY', _m(nt, 'SINE', _m(nt, 'MULTIPLY', slant, 5200.0)), .5), .5)
    bars = mrange(nt, _m(nt, 'SINE', _m(nt, 'MULTIPLY', slant, 300.0)), .1, .7, 0.0, .6, smooth=True)
    c = mixc(nt, noise3(nt, o, 60.0, 4.0).outputs['Fac'], (*_lin([v * .8 for v in tint]), 1), (*_lin([v * 1.25 for v in tint]), 1))
    c = mixc(nt, bars, c, (*_lin((50, 42, 36)), 1)); c = mixc(nt, _m(nt, 'MULTIPLY', barb, .28), c, (*_lin((190, 176, 156)), 1))
    finish_skin(nt, bsdf, c, .7, barb, .10)
    return m


def vane(t, foot, tip, across, width, mat, seed):
    """One side of a feather: a thin blade from the quill outwards, its edge split here and there."""
    rnd = random.Random(seed); n = 26; d = tip - foot; side = across.normalized(); up = d.cross(side).normalized() * .00035
    split = {rnd.randrange(4, n - 2) for _ in range(3)}; o = V((rnd.random(), rnd.random())); at = t._spot(); rows = []
    for k in range(n + 1):
        f = k / n; w = width * min(1, f * 5 + .15) ** .6 * (1 - f ** 5 * .85) * (.82 if k in split else 1)
        base = foot + d * f; out = base + side * w + d.normalized() * w * .55
        rows.append([(base + up, 0, f), (out, w, f), (base - up, 0, f)])
    vs = [[t.bm.verts.new(p[0]) for p in r] for r in rows]
    for k in range(n):
        for i in (0, 1):
            f = t.bm.faces.new((vs[k][i], vs[k][i + 1], vs[k + 1][i + 1], vs[k + 1][i])); f.material_index = mat; f.smooth = True
            for l, (r, j) in zip(f.loops, ((k, i), (k, i + 1), (k + 1, i + 1), (k + 1, i))):
                u = V((rows[r][j][1] + i * (width * 1.6), rows[r][j][2] * d.length)).to_2d(); l[t.uv].uv = u + at; l[t.ph].uv = u; l[t.wr].uv = (0, 1)


def make_arrow():
    """70 cm arrow, tip towards -y: a scraped shoot, a flint point set in pitch and sinew, two half feathers."""
    t = Thing(69); n = 40; L = .67; pts = [p + V((0, .015, 0)) for p in pole(69, L, n, .0012, .0004)]; g = grown(69, .0042, .0046, n, 2)
    t.tube(pts, lambda k, a: g(k, a) * (.8 if k in (0, n) else 1), 10, 0, capmat=5); e = pts[-1]
    t.flint(flint_piece(.018, .042, .0075, 71, leaf=True, bifacial=True, n_big=9, n_small=26, angles=90, rings=20), Matrix.Translation(V((e.x, e.y - .024, e.z))) @ Matrix.Rotation(math.pi, 4, 'Z'), 2, 700)
    t.tube([V((e.x, e.y + d, e.z)) for d in (.012, .004, -.004, -.010, -.014)], lambda k, a: (.0046, .0060, .0062, .0046, .0015)[k] * (1 - .25 * abs(math.sin(a)) * k / 4), 10, 3)
    on = _on(pts, lambda k, a: .0044); t.wind(on, e.y + .040, e.y + .006, 13, .0009, 1)
    for sg in (1, -1): vane(t, V((sg * .0036, .215, 0)), V((sg * .0036, .325, 0)), V((sg, 0, 0)), .0125, 4, 5 + sg)
    t.wind(on, .222, .212, 5, .0008, 1); t.wind(on, .336, .326, 5, .0008, 1)
    return t.done("SM_Item_Arrow", [wood("H_ArrowWood", (168, 138, 98), tile=.16), cord("H_ArrowSinew", (168, 142, 104), .006, .3, .55), flint("H_ArrowFlint", (76, 69, 61)), pitch("H_ArrowPitch"),
                                    plume("H_ArrowPlume"), cut_end("H_ArrowEnd")])


def make_feather():
    """17 cm wing feather lying flat, gently curved."""
    t = Thing(70); n = 24; line = lambda f: V((.010 * math.sin(f * math.pi), -.085 + .17 * f, .006 * f * f))
    t.tube([line(k / n) for k in range(n + 1)], lambda k, a: .0016 * (1 - .75 * k / n), 7, 1)
    f0, f1 = line(.20), line(.99)
    vane(t, f0, f1, V((-1, 0, 0)), .018, 0, 21); vane(t, f0, f1, V((1, 0, .12)), .009, 0, 22)
    quill = lambda p: (line((p.y + .085) / .17) - f0.lerp(f1, (p.y - f0.y) / (f1.y - f0.y))) * V((1, 0, 1))      # follow the bend of the quill
    for v in {v for f in t.bm.faces if f.material_index == 0 for v in f.verts}: v.co += quill(v.co)
    return t.done("SM_Item_Feather", [plume("H_Plume"), wood("H_Quill", (206, 190, 160), tile=.1)])


MAKE = {"bow": ("Item_Bow", make_bow, 2048, .3), "arrow": ("Item_Arrow", make_arrow, 1024, .4), "feather": ("Item_Feather", make_feather, 512, .3)}

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]; opt = json.loads(argv[-1]) if argv[-1][0] == "{" else {}
    for key in [a for a in argv[1:] if a[0] != "{"]:
        reset_scene(); name, make, size, shine = MAKE[key]; ob = make(); string = string_of(ob)       # baking leaves only one material
        if argv[0] == "export":
            bake_set(ob, None, name, size=size, ao=True, rough=True, ao_strength=.6, max_smooth=shine)
            for l in ("photo", "wrap"): ob.data.uv_layers.remove(ob.data.uv_layers[l])
        if key == "bow":
            add_draw(ob, string)
        if argv[0] == "export": export_fbx([ob], "Items/%s_%s.fbx" % ("SK" if key == "bow" else "SM", name))
        vs = ob.data.vertices; print("DONE", key, tris(ob), [round(min(v.co[i] for v in vs), 3) for i in range(3)], [round(max(v.co[i] for v in vs), 3) for i in range(3)])
        if key == "bow" and opt.pop("drawn", 0): ob.data.shape_keys.key_blocks["Draw"].value = 1.0
        _shot(ob, "hm_%s.jpg" % key, opt)
