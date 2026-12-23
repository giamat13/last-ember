"""Second batch of real-surface things: cordage, coiled basket, stones, the campfire. Uses the kit of le_handmade.py.
blender -b -Y --python Blender/tools/le_handmade2.py -- <look|export> rope [...]"""
import os, sys
_H2 = os.path.dirname(os.path.abspath(__file__))
exec(open(os.path.join(_H2, "le_handmade.py")).read().split('\nif __name__')[0], globals())


def rope_skin(name, tint, plies, lay, relief, dirt=.35, fine=500.0, hairs=1.0):
    """Laid cordage: `plies` strands turning once in `lay` metres, each of parallel fibres."""
    m, nt, bsdf = node_mat(name); uv = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(_uvn(nt, "photo"), uv.inputs[0])
    wr = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(_uvn(nt, "wrap"), wr.inputs[0]); v = uv.outputs[1]
    ph = _m(nt, 'ADD', _m(nt, 'MULTIPLY', wr.outputs[0], float(plies)), _m(nt, 'DIVIDE', v, lay / plies))
    tw = _m(nt, 'ABSOLUTE', _m(nt, 'SINE', _m(nt, 'MULTIPLY', ph, math.pi)))
    c0, _, _ = scan(nt, "straw", .22, tint, 1.0)
    cb = nt.nodes.new('ShaderNodeCombineXYZ'); nt.links.new(_m(nt, 'MULTIPLY', ph, 7.0), cb.inputs[0]); nt.links.new(_m(nt, 'MULTIPLY', v, .5 / lay), cb.inputs[1])
    f = nt.nodes.new('ShaderNodeTexNoise'); f.inputs['Scale'].default_value = 2.6; f.inputs['Detail'].default_value = 8.0; f.inputs['Roughness'].default_value = .7; nt.links.new(cb.outputs[0], f.inputs['Vector'])
    c = _vm(nt, 'MULTIPLY', mixc(nt, .35, (*_lin(tint), 1), c0), mixc(nt, mrange(nt, f.outputs['Fac'], .32, .68), (.42, .40, .36, 1), (1.65, 1.62, 1.55, 1)))
    c = mixc(nt, mrange(nt, tw, 0., .5, .8, 0., smooth=True), c, (*_lin((40, 30, 20)), 1)); c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 22., .42, .72), dirt), c, (*_lin((70, 54, 38)), 1))
    finish_skin(nt, bsdf, c, .88, tw, relief, ((f.outputs['Fac'], relief * .35), (noise3(nt, ocoords(nt), fine, 2.).outputs['Fac'], .15))); return m


def _coil(t, seed, turns, R, r, sides, step, wraps, hairs, lobes, lay):
    rnd = t.rnd; n = int(TAU * R * turns / step)
    def at(a):
        q = a / (TAU * turns); rr = R + R * .11 * math.sin(a * 1.37 + .8) + R * .05 * math.sin(a * 3.1)
        return Vector((math.cos(a) * rr + R * .07 * math.sin(a * .9), math.sin(a) * rr, r + max(0., q * turns - .3) * r * 1.25 + r * .35 * math.sin(a * 2.3 + 1)))
    pts = [at(TAU * turns * k / n) for k in range(n + 1)]; last = pts[-1]; d = (pts[-1] - pts[-2]).normalized(); out = Vector((last.x, last.y, 0)).normalized()
    for k in range(1, 15):
        q = k / 14; p = last + d * R * 1.2 * q + out * R * .67 * q * q; p.z = r + (last.z - r) * max(0., 1 - q * 1.6); pts.append(p)
    N = len(pts) - 1; end = lambda k: min(1., .5 + min(k, N - k) * .2)
    t.tube(pts, lambda k, a: r * end(k) * (1 + .13 * math.cos(lobes * a + lobes * TAU * k * step / lay)), sides, 0, cut=.25)
    a0 = 2.2; mid = at(a0); ra = Vector((math.cos(a0), math.sin(a0), 0)); al = Vector((-ra.y, ra.x, 0)); ce = Vector((mid.x, mid.y, r * 2.3)); m = int(wraps * 18)
    t.tube([ce + ra * math.cos(TAU * wraps * k / m) * r * 3.2 + Vector((0, 0, math.sin(TAU * wraps * k / m) * r * 2.9)) + al * (k / m - .5) * r * 5.5 for k in range(m + 1)],
           lambda k, a: r * .62 * (1 + .1 * math.cos(2 * a + k * .8)), max(5, sides - 2), 0, cut=.25)
    fr = transport(pts)
    for i in range(hairs):                                       # loose fibre ends; a brush of them at both cut ends
        k = rnd.choice((0, N)) if i < hairs // 5 else rnd.randrange(N); p, (tt, nn, b) = pts[k], fr[k]; a = rnd.uniform(0, TAU); o = nn * math.cos(a) + b * math.sin(a); s = rnd.choice((-1, 1)) if k not in (0, N) else (-1 if k == 0 else 1)
        base = p + o * r * (.9 if k not in (0, N) else .3); tip = base + (o * rnd.uniform(.2, .7) + tt * s).normalized() * r * rnd.uniform(1.4, 3.6)
        if tip.z < .0005: continue
        t.tube([base, (base + tip) / 2 + o * r * .15, tip], lambda kk, _a: r * .055 * (1.2 - .5 * kk), 3, 0, caps=(False, False), cut=1)


def make_rope():
    t = Thing(3); _coil(t, 3, 3.0, .082, .0072, 10, .0066, 3.5, 170, 3, .056)
    return t.done("SM_Item_Rope", [rope_skin("H_Rope", (142, 118, 80), 3, .056, 2.4)], 80)


def make_string():
    t = Thing(11); _coil(t, 11, 4.0, .045, .0022, 6, .0052, 3.5, 90, 2, .016)
    return t.done("SM_Item_String", [rope_skin("H_String", (146, 124, 88), 2, .016, .8)], 80)


def make_sinew():
    t = Thing(32); rnd = t.rnd; n = 12
    for i in range(24):
        a, rr, ph, ln = rnd.uniform(0, TAU), math.sqrt(rnd.random()) * .012, rnd.uniform(0, TAU), rnd.uniform(.066, .093); fl = rnd.uniform(0, math.pi); w = rnd.uniform(.0011, .0024); path = []
        for k in range(n + 1):
            q = 2 * k / n - 1; sp = .45 + 1.3 * q * q; path.append(Vector((math.cos(a) * rr * sp + .0025 * math.sin(k * .7 + ph), q * ln, math.sin(a) * rr * sp * .7 + .0018 * math.cos(k * .9 + ph))))
        t.tube(path, lambda k, b: w * max(.2, 1 - abs(2 * k / n - 1) ** 4) * (.45 + .75 * abs(math.cos(b - fl))), 6, 0, cut=1)
    t.wind(lambda y: (Vector((0, y, 0)), .0068), -.007, .006, 5, .0016, 0, sides=5, step=12)
    return t.done("SM_Item_Sinew", [rope_skin("H_Sinew", (176, 152, 114), 1, .30, .45, dirt=.25, fine=900.)], 80)


def basket_skin(name):
    """Coiled basketry: a bundle of grass, bound every centimetre by a flat split of root that also catches the coil below."""
    m, nt, bsdf = node_mat(name); c, r, h = scan(nt, "straw", .26, (140, 120, 80), 1.3); uv = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(_uvn(nt, "photo"), uv.inputs[0])
    wr = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(_uvn(nt, "wrap"), wr.inputs[0]); wob = _m(nt, 'MULTIPLY', noise3(nt, ocoords(nt), 35., 2.).outputs['Fac'], .55)
    s = _m(nt, 'FRACT', _m(nt, 'ADD', _m(nt, 'ADD', _m(nt, 'DIVIDE', uv.outputs[1], .0125), wr.outputs[0]), wob)); d = _m(nt, 'ABSOLUTE', _m(nt, 'SUBTRACT', s, .5))        # 0 in the middle of a binding
    band = mrange(nt, d, .20, .25, 1., 0., smooth=True); edge = mrange(nt, _m(nt, 'ABSOLUTE', _m(nt, 'SUBTRACT', d, .24)), 0., .06, 1., 0., smooth=True)
    cb = nt.nodes.new('ShaderNodeCombineXYZ'); nt.links.new(_m(nt, 'MULTIPLY', d, 30.), cb.inputs[0]); nt.links.new(_m(nt, 'MULTIPLY', wr.outputs[0], 2.), cb.inputs[1]); nt.links.new(_m(nt, 'MULTIPLY', uv.outputs[1], 7.), cb.inputs[2])
    g = nt.nodes.new('ShaderNodeTexNoise'); g.inputs['Scale'].default_value = 1.4; g.inputs['Detail'].default_value = 6.; nt.links.new(cb.outputs[0], g.inputs['Vector'])
    bc = mixc(nt, mrange(nt, g.outputs['Fac'], .3, .7), (*_lin((92, 62, 38)), 1), (*_lin((158, 122, 80)), 1)); bc = mixc(nt, noise3(nt, ocoords(nt), 14., 3.).outputs['Fac'], bc, _vm(nt, 'MULTIPLY', bc, .55))
    c = mixc(nt, band, c, bc); c = mixc(nt, _m(nt, 'MULTIPLY', edge, .75), c, (*_lin((38, 28, 18)), 1)); c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 9., .42, .72), .4), c, (*_lin((74, 58, 40)), 1))
    finish_skin(nt, bsdf, c, mixc(nt, band, (.9, .9, .9, 1), (.62, .62, .62, 1)), h, 1.6, ((_m(nt, 'MULTIPLY', band, _m(nt, 'SUBTRACT', 1., _m(nt, 'MULTIPLY', d, .8))), 1.6), (g.outputs['Fac'], .25))); return m


def make_basket():
    t = Thing(11); r = .011; base, top, H, step = .11, .2, .24, .036; d = r * 1.62; pts, a, rr = [], 0., r
    while rr < base:
        pts.append(Vector((math.cos(a) * rr, math.sin(a) * rr, r))); da = min(.5, step / max(rr, .01)); a += da; rr += d * da / TAU
    z = r
    while z < H:
        q = (z - r) / (H - r); R = base + (top - base) * math.sin(q * math.pi / 2) + .004 * math.sin(a * 2.7) + .003 * noise.noise(Vector((math.cos(a) * 2, math.sin(a) * 2, z * 30)))
        pts.append(Vector((math.cos(a) * R, math.sin(a) * R, z + .0015 * math.sin(a * 5.3)))); da = step / R; a += da; z += d * da / TAU / math.sqrt(1 + ((top - base) * math.cos(q * math.pi / 2) * math.pi / 2 / (H - r)) ** 2)
    N = len(pts) - 1; t.tube(pts, lambda k, b: r * (1 + .05 * math.sin(k * 1.3 + b * 2)) * min(1., .3 + (N - k) * .12), 7, 0, cut=.45)
    hp = [Vector(((k / 40 - .5) * 2 * (top - r * 1.5), .006 * math.sin(k / 40 * 9), H + .17 * math.sin(k / 40 * math.pi) - .02)) for k in range(41)]
    t.tube(hp, lambda k, b: r * .9 * (1 + .1 * math.cos(3 * b + k * 1.1)), 9, 1, cut=.45)
    return t.done("SM_Item_Basket", [basket_skin("H_Basket"), rope_skin("H_BasketRope", (134, 110, 74), 3, .07, 2.2)], 80)


def stone_skin(name, tints=((122, 117, 110), (134, 116, 92)), tile=.45, vary=2.2, soot=None, box=True):
    """River stone; colour wanders between two kinds of rock. soot = (radius black, radius clean) round the origin."""
    m, nt, bsdf = node_mat(name); c, r, h = scan(nt, "stone_grey", tile, tints[0], 1.15, box=True); c2, r2, h2 = scan(nt, "stone_warm", tile * 1.3, tints[1], 1.1, box=True)
    if vary is None: k, vary = 0.18, 9.
    else: k = mrange(nt, noise3(nt, ocoords(nt), vary, 1.).outputs['Fac'], .47, .53, smooth=True); c, r, h = mixc(nt, k, c, c2), mixc(nt, k, r, r2), mixc(nt, k, h, h2)
    c = _vm(nt, 'MULTIPLY', c, mixc(nt, noise3(nt, ocoords(nt), vary * 1.7, 0.).outputs['Fac'], (.6, .6, .6, 1), (1.4, 1.4, 1.4, 1))); ro = mrange(nt, r, .2, .9, .62, .95)
    if soot:
        s = _m(nt, 'ADD', mrange(nt, radial(nt, ocoords(nt)), soot[0], soot[1], 1., 0.), _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', noise3(nt, ocoords(nt), 16., 5.).outputs['Fac'], .5), .9))
        c = mixc(nt, mrange(nt, s, .35, .85, 0., .9, smooth=True), c, (*_lin((30, 27, 25)), 1)); up = mrange(nt, normal_z(nt), .3, .9)
        c = mixc(nt, _m(nt, 'MULTIPLY', _m(nt, 'MULTIPLY', up, mrange(nt, s, .5, .8)), spotty(nt, 24., .45, .62)), c, (*_lin((150, 145, 138)), 1))           # ash settled on top
        c = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, axis(nt, ocoords(nt), 2), .035, .0), .7), c, (*_lin((58, 46, 34)), 1))
    finish_skin(nt, bsdf, c, ro, h, 1.2, ((noise3(nt, ocoords(nt), 230., 5.).outputs['Fac'], .6),)); return m


def make_stone():
    t = Thing(6); t.flint(cobble((.05, .04, .03), 6, 5), Matrix(), 0, 1800); t.stone = -1
    return t.done("SM_Item_Stone", [stone_skin("H_Stone", ((112, 106, 98), (112, 98, 80)), .5, None)], 60)


def make_sharp_stone():
    t = Thing(9); t.flint(flint_piece(.032, .05, .017, 9, n_big=8, n_small=34, angles=170, rings=36), Matrix.Diagonal((1, 1, .72, 1)), 0, 2400)
    return t.done("SM_Item_SharpStone", [flint("H_Flake", (76, 71, 64), cortex=(1, .022, .05))])


# ---------------------------------------------------------------- campfire

def char_mix(nt, c, ro, h, burn):
    """Wood where burn is 0; brown, then black and cracked into blocks, then dusted with ash towards 1. Returns colour, roughness, blocks."""
    cc, _, hc = scan(nt, "bark_oak", .22, (40, 37, 35), 1.25); cv = vor3(nt, ocoords(nt), 75., 'DISTANCE_TO_EDGE'); blocks = mrange(nt, cv.outputs['Distance'], 0., .10, 0., 1., smooth=True)
    b = _m(nt, 'ADD', burn, _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', noise3(nt, ocoords(nt), 24., 5.).outputs['Fac'], .5), .55))
    c = mixc(nt, mrange(nt, b, .12, .36, 0., .8, smooth=True), c, (*_lin((58, 38, 24)), 1)); k = mrange(nt, b, .30, .46, smooth=True); c = mixc(nt, k, c, _vm(nt, 'MULTIPLY', cc, mixc(nt, blocks, (.25, .25, .25, 1), (1.2, 1.2, 1.2, 1))))
    ash = _m(nt, 'MULTIPLY', _m(nt, 'MULTIPLY', mrange(nt, b, .6, .85), mrange(nt, normal_z(nt), -.1, .7)), mrange(nt, noise3(nt, ocoords(nt), 60., 6., .7).outputs['Fac'], .42, .62)); c = mixc(nt, _m(nt, 'MULTIPLY', ash, .85), c, (*_lin((172, 168, 161)), 1))
    return c, mixc(nt, k, ro, (.7, .7, .7, 1)), mixc(nt, k, h, _m(nt, 'ADD', _m(nt, 'MULTIPLY', hc, .5), blocks)), k


def burnt_branch(name):
    m, nt, bsdf = node_mat(name); c, r, h = scan(nt, "bark_stick", .45, (100, 82, 66), 1.1); burn = mrange(nt, radial(nt, ocoords(nt)), .40, .10)
    c, ro, h2, _ = char_mix(nt, c, mrange(nt, r, .2, .9, .75, .95), h, burn); finish_skin(nt, bsdf, c, ro, h2, 2.2, ((noise3(nt, ocoords(nt), 300., 4.).outputs['Fac'], .5),)); return m


def ash_skin(name):
    m, nt, bsdf = node_mat(name); p = ocoords(nt); rr = radial(nt, p); c0, r0, h0 = scan(nt, "charcoal", .55, (74, 64, 54), 1.1, box=True); fine = noise3(nt, p, 90., 8., .72).outputs['Fac']; big = noise3(nt, p, 9., 6., .62).outputs['Fac']
    a = mixc(nt, mrange(nt, fine, .3, .72), (*_lin((104, 99, 93)), 1), (*_lin((188, 183, 175)), 1)); cover = _m(nt, 'ADD', mrange(nt, rr, .50, .16, 0., 1.), _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', big, .5), 1.5)); c = mixc(nt, mrange(nt, cover, .30, .62, smooth=True), c0, a)
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 55., .56, .62, 4.), .9), c, (*_lin((28, 26, 25)), 1)); c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 5., .5, .68, 5.), .65), c, (*_lin((48, 43, 39)), 1))
    finish_skin(nt, bsdf, c, .97, big, 9., ((h0, 3.), (fine, 2.2), (spotty(nt, 55., .56, .62, 4.), 2.))); return m


def ember_skin(name, glow=True):
    m, nt, bsdf = node_mat(name); p = ocoords(nt); cc, _, h = scan(nt, "bark_oak", .12, (38, 35, 33), 1.2, box=True); cv = vor3(nt, p, 95., 'DISTANCE_TO_EDGE'); crack = mrange(nt, cv.outputs['Distance'], 0., .09, 1., 0., smooth=True)
    fine = noise3(nt, p, 130., 6., .7).outputs['Fac']; up = mrange(nt, normal_z(nt), .0, .9); ash = _m(nt, 'MULTIPLY', up, mrange(nt, noise3(nt, p, 38., 5.).outputs['Fac'], .40, .60, smooth=True))
    c = mixc(nt, _m(nt, 'MULTIPLY', ash, .85), cc, mixc(nt, fine, (*_lin((120, 115, 108)), 1), (*_lin((196, 191, 184)), 1))); heat = _m(nt, 'ADD', mrange(nt, radial(nt, p), .02, .23, 1., .25), _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', noise3(nt, p, 14., 3.).outputs['Fac'], .5), 1.2))
    g = _m(nt, 'MAXIMUM', crack, _m(nt, 'MULTIPLY', mrange(nt, normal_z(nt), .55, -.25), .75)); g = _m(nt, 'MULTIPLY', _m(nt, 'MULTIPLY', g, _m(nt, 'SUBTRACT', 1.15, ash)), _m(nt, 'MAXIMUM', heat, 0.)); g = _m(nt, 'MULTIPLY', g, mrange(nt, fine, .25, .7, .5, 1.2))
    nt.links.new(mixc(nt, _m(nt, 'MINIMUM', g, 1.), (0, 0, 0, 1), mixc(nt, heat, (1., .5, .3, 1), (1., .92, .7, 1))), inp(bsdf, 'Emission Color', 'Emission')); inp(bsdf, 'Emission Strength').default_value = 1.
    finish_skin(nt, bsdf, c, .9, h, 1.5, ((_m(nt, 'SUBTRACT', 1., crack), 1.5), (fine, .6))); return m


def make_campfire():
    t = Thing(21); t.pack = 'AABB'; rnd = t.rnd; bed = ash_bed(21, 18, 64); bmesh.ops.recalc_face_normals(bed, faces=bed.faces); t.flint(bed, Matrix(), 0, 99999)
    n = 12; az = 0.
    for i in range(n):                                                   # every stone its own shape and size, some split by the heat, set into the ground
        az = TAU * (i + rnd.uniform(-.18, .18)) / n; s = Vector((rnd.uniform(.085, .128), rnd.uniform(.062, .092), rnd.uniform(.052, .092))); st = cobble(s, 700 + i * 7, 5); cut = [(Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, .8))).normalized(), rnd.uniform(.62, .86)) for _ in range(rnd.choice((2, 3, 4)))]
        for v in st.verts:                                               # broken faces
            q = Vector((v.co.x / s.x, v.co.y / s.y, v.co.z / s.z))
            for d, lim in cut:
                e = q.dot(d) - lim
                if e > 0: q -= d * e * .88
            v.co = Vector((q.x * s.x, q.y * s.y, q.z * s.z)) * (1 + .035 * noise.noise(v.co * 28.) + .015 * noise.noise(v.co * 70.))
        R = PIT_R + rnd.uniform(-.03, .03); M = Matrix.Translation((math.cos(az) * R, math.sin(az) * R, s.z * rnd.uniform(.25, .5))) @ Matrix.Rotation(az + math.pi / 2 + rnd.uniform(-.4, .4), 4, 'Z') @ Matrix.Rotation(rnd.uniform(-.2, .2), 4, 'X') @ Matrix.Rotation(rnd.uniform(-.2, .2), 4, 'Y')
        t.flint(st, M, 1, 520)
    t.stone = -1
    def branch(a, b, r0, r1, m, sides, bend, seed):
        up = (b - a).cross(Vector((0, 0, 1))).normalized(); g = grown(seed, r0, r1, m, 3); P = [a.lerp(b, k / m) + up * bend * math.sin(k / m * math.pi) + Vector((noise.noise(Vector((k * .5, seed, 0))), noise.noise(Vector((k * .5, seed, 5))), noise.noise(Vector((k * .5, seed, 9))))) * r0 * .35 for k in range(m + 1)]
        def rad(k, x):
            f = k / m; q = max(0., (f - .45) / .55); return g(k, x) * (1 - .5 * q ** 1.5) * (1 + .22 * q * noise.noise(Vector((math.cos(x) * 2.2, math.sin(x) * 2.2, k * 1.1 + seed)))) * (.88 if k == 0 else .55 if k == m else 1)
        t.tube(P, rad, sides, 2, cut=.5, capmat=2, bulge=.004)
    for i in range(7):
        A = TAU * (i + rnd.uniform(-.2, .2)) / 7; r0 = rnd.choice((.021, .026, .032, .040, .046)); ro = rnd.uniform(.36, .47); ai = A + rnd.uniform(-.6, .6); ri = rnd.uniform(.02, .06)
        branch(Vector((math.cos(A) * ro, math.sin(A) * ro, ground_z(ro) + r0 * rnd.uniform(.9, 1.5))), Vector((-math.cos(ai) * ri, -math.sin(ai) * ri, rnd.uniform(.12, .185))), r0, r0 * .85, 14, 11, rnd.uniform(-.03, .03), 50 + i)
    for sg, L, r0 in ((1, .40, .036), (-1, .37, .030)):
        A = .7; d = Vector((math.cos(A), math.sin(A), 0)); a = d * L * sg; b = d * .05 * sg + Vector((-d.y, d.x, 0)) * .035 * sg; a.z = ground_z(L) + r0; b.z = ground_z(.05) + r0 * .6; branch(a, b, r0, r0 * .9, 12, 11, .012, 80 + sg)
    for i in range(16):
        R, A, tw, L, r0 = rnd.uniform(.10, .42), rnd.uniform(0, TAU), rnd.uniform(0, TAU), rnd.uniform(.07, .2), rnd.uniform(.0035, .008); c = Vector((math.cos(A) * R, math.sin(A) * R, 0)); d = Vector((math.cos(tw), math.sin(tw), 0)); a, b = c - d * L / 2, c + d * L / 2; a.z = ground_z(a.length) + r0; b.z = ground_z(b.length) + r0; branch(a, b, r0, r0 * .7, 5, 6, .006, 100 + i)
    for i in range(26):                                                   # lumps of dead charcoal in the ash
        R, A, s = rnd.uniform(.08, .40), rnd.uniform(0, TAU), rnd.uniform(.009, .024); _lump(t, Vector((math.cos(A) * R, math.sin(A) * R, ground_z(R) + s * .25)), s, 3, 60, 300 + i)
    t.stone = -1
    pit = t.done("SM_Campfire", [ash_skin("H_Ash"), stone_skin("H_PitStone", soot=(.40, .62)), burnt_branch("H_Burnt"), ember_skin("H_DeadCoal")], 50)
    e = Thing(22); e.pack = 'AABB'; r2 = e.rnd; put = []
    for i in range(4000):
        if len(put) >= 72: break
        s = r2.uniform(.010, .030); R = .215 * math.sqrt(r2.random()); A = r2.uniform(0, TAU); c = Vector((math.cos(A) * R, math.sin(A) * R, 0))
        if all((c - q).length > (s + z) * .62 for q, z in put): put.append((c, s)); _lump(e, Vector((c.x, c.y, ground_z(R) + s * .3)), s, 0, 72, 500 + i)
    e.stone = -1; emb = e.done("SM_Campfire_Embers", [ember_skin("H_Ember")], 40)
    return pit, emb


_LUMPS = {}


def _lump(t, at, s, mat, n, seed):
    """A piece of charcoal: blocky, split along the grain. Six shapes, made once and turned about."""
    r = random.Random(seed); key = (seed % 6, n)
    if key not in _LUMPS:
        q = random.Random(seed % 6); b = cobble((1, q.uniform(.55, .85), q.uniform(.5, .75)), seed % 6, 3); lim = (q.uniform(.6, .8), q.uniform(.35, .55), q.uniform(.3, .45))
        for v in b.verts:
            for i in range(3): v.co[i] = max(-lim[i], min(lim[i], v.co[i])) + (v.co[i] * .08)
        one = Thing(seed); one.flint(b, Matrix(), 0, n); one.bm.verts.index_update()
        _LUMPS[key] = ([v.co.copy() for v in one.bm.verts], [([l.vert.index for l in f.loops], [l[one.ph].uv.copy() for l in f.loops]) for f in one.bm.faces]); one.bm.free()
    vs, fs = _LUMPS[key]; m = Matrix.Translation(at) @ Matrix.Rotation(r.uniform(0, TAU), 4, 'Z') @ Matrix.Rotation(r.uniform(-.4, .4), 4, 'X') @ Matrix.Diagonal((s, s * r.uniform(.8, 1.2), s * r.uniform(.8, 1.2), 1))
    nv = [t.bm.verts.new(m @ v) for v in vs]; spot = t._spot(); t.stone = mat
    for idx, uvs in fs:
        f = t.bm.faces.new([nv[i] for i in idx]); f.material_index = mat; f.smooth = True
        for l, uv in zip(f.loops, uvs): l[t.uv].uv = uv * s + spot; l[t.ph].uv = uv * s; l[t.wr].uv = (0, 1)


def export_campfire():
    pit, emb = make_campfire(); bake_set(pit, None, "Campfire", size=2048, ao=True, rough=True, ao_strength=.8, max_smooth=.35)
    im = new_image("T_Campfire_Embers_Emission", 1024); bake(emb, None, 'EMIT', im); save_png(im, im.name); bake_set(emb, None, "Campfire_Embers", size=1024, ao=True, rough=True, ao_strength=.5, max_smooth=.2)
    for o in (pit, emb):
        for l in ("photo", "wrap"): o.data.uv_layers.remove(o.data.uv_layers[l])
    export_fbx([pit, emb], "Props/SM_Campfire.fbx"); return pit, emb


MAKE = {"rope": ("Item_Rope", make_rope, 2048, .2), "string": ("Item_String", make_string, 1024, .2), "sinew": ("Item_Sinew", make_sinew, 1024, .45), "basket": ("Item_Basket", make_basket, 2048, .3),
        "stone": ("Item_Stone", make_stone, 1024, .35), "sharp_stone": ("Item_SharpStone", make_sharp_stone, 1024, .7), "campfire": ("Campfire", make_campfire, 2048, .3)}

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]; opt = json.loads(argv[-1]) if argv[-1][0] == "{" else {}
    for key in [a for a in argv[1:] if a[0] != "{"]:
        reset_scene(); name, make, size, shine = MAKE[key]
        if key == "campfire":
            pit, emb = export_campfire() if argv[0] == "export" else make_campfire(); print("DONE", name, tris(pit), tris(emb), [round(x, 3) for x in pit.dimensions])
            _shot(pit, "hm_campfire.jpg", opt); emb.hide_render = False; emb.hide_set(False); bpy.context.scene.render.filepath = bpy.context.scene.render.filepath.replace("hm_campfire", "hm_campfire2"); bpy.ops.render.render(write_still=True); continue
        ob = make()
        if argv[0] == "export":
            bake_set(ob, None, name, size=size, ao=True, rough=True, ao_strength=.6, max_smooth=shine)
            for l in ("photo", "wrap"): ob.data.uv_layers.remove(ob.data.uv_layers[l])
            export_fbx([ob], "Items/SM_%s.fbx" % name)
        print("DONE", name, tris(ob), [round(x, 3) for x in ob.bound_box[0]], [round(x, 3) for x in ob.bound_box[6]]); _shot(ob, "hm_%s.jpg" % key, opt)
