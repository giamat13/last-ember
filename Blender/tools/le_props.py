"""Small world props of the late Ice Age: bilberry bush (with berries that can be picked) and a pile of dead branches.

Needs le_blend.py and le_plants.py loaded first (le_all.py does that).

Bilberry bush (Vaccinium myrtillus, common in the late-glacial birch and pine woods):
  - a real sprig with every leaf modelled, baked onto two foliage cards (same pipeline as the tree foliage),
  - green ridged stems from a seeded plan, cards along them, card normals following the dome of the bush,
  - the berries are a separate mesh (SM_Bush_Bilberry_Berries) so the game can hide them once picked.
Dead branches: seven weathered branches with stubs and broken ends lying in a heap, plus a few thin twigs.
"""
import bpy, bmesh, math, os, random
import numpy as np
from mathutils import Vector, Quaternion, noise


# ================================================================= stem and dead-wood surfaces

def bark_bilberry(name):
    """Bilberry stem: green, with 5 sharp ridges running along it, a few reddish-brown older patches.
    Mapped once around a thin stem, so u = around the stem (ridges), v = along it."""
    m, nt, bsdf = node_mat(name)
    v, w = torus(nt, stretch=(1.0, 3.0))
    tc = nt.nodes.new('ShaderNodeTexCoord')
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(tc.outputs['UV'], sep.inputs[0])
    ridge = _m(nt, 'ABSOLUTE', _m(nt, 'SINE', _m(nt, 'MULTIPLY', sep.outputs[0], TAU * 5.0)))
    ridge = _m(nt, 'POWER', ridge, 0.6)
    big = noise4(nt, v, w, 2.0, 4.0)
    col = ramp(nt, big.outputs['Fac'], [(0.3, (0.05, 0.1, 0.025)), (0.55, (0.08, 0.15, 0.035)), (0.8, (0.11, 0.18, 0.045))])
    old = mrange(nt, noise4(nt, v, w, 1.4, 3.0).outputs['Fac'], 0.58, 0.66, smooth=True)
    col = mixc(nt, _m(nt, 'MULTIPLY', old, 0.75), col, (0.16, 0.085, 0.04))
    col = mixc(nt, _m(nt, 'MULTIPLY', ridge, 0.35), col, (0.17, 0.24, 0.08))
    fine = noise4(nt, v, w, 40.0, 3.0)
    col = mixc(nt, 0.15, col, fine.outputs['Fac'], 'OVERLAY')
    rough = mrange(nt, ridge, 0.0, 1.0, 0.75, 0.55)
    h = _m(nt, 'ADD', ridge, _m(nt, 'MULTIPLY', fine.outputs['Fac'], 0.1))
    finish(nt, bsdf, col, rough, h, 0.6, 0.004)
    return m


def bark_deadwood(name):
    """Dead branch: bark mostly gone, silver-grey weathered wood with long grain cracks, dark bark remnants
    with small scales, lichen. One tile is wrapped once around a 3-8 cm branch."""
    m, nt, bsdf = node_mat(name)
    v, w = torus(nt)
    vg, wg = torus(nt, stretch=(1.0, 7.0))
    vgw, wgw = warp4(nt, vg, wg, 4.0, 0.08)
    grain = noise4(nt, vgw, wgw, 28.0, 4.0, 0.6)
    streak = noise4(nt, vgw, wgw, 9.0, 3.0)
    cn = noise4(nt, vgw, wgw, 5.0, 2.0, 0.5)
    rid = _m(nt, 'ABSOLUTE', _m(nt, 'SUBTRACT', cn.outputs['Fac'], 0.5))
    crack = mrange(nt, rid, 0.0, 0.022, 1.0, 0.0, smooth=True)
    wood = ramp(nt, streak.outputs['Fac'], [(0.3, (0.07, 0.064, 0.055)), (0.55, (0.11, 0.1, 0.086)), (0.8, (0.15, 0.14, 0.12))])
    wood = mixc(nt, 0.35, wood, grain.outputs['Fac'], 'OVERLAY')
    stain = noise4(nt, v, w, 3.0, 5.0)
    wood = mixc(nt, mrange(nt, stain.outputs['Fac'], 0.55, 0.75), wood, (0.05, 0.042, 0.032))
    wood = mixc(nt, crack, wood, (0.015, 0.012, 0.01))
    vb, wb = warp4(nt, v, w, 3.0, 0.15)
    bn = noise4(nt, vb, wb, 2.2, 6.0, 0.62)
    bark = mrange(nt, bn.outputs['Fac'], 0.48, 0.52, smooth=True)
    sc = vor4(nt, v, w, 40.0)
    sce = vor4(nt, v, w, 40.0, 'DISTANCE_TO_EDGE')
    bcol = ramp(nt, bw(nt, sc.outputs['Color']), [(0.2, (0.04, 0.031, 0.025)), (0.8, (0.08, 0.06, 0.045))])
    bcol = mixc(nt, mrange(nt, sce.outputs['Distance'], 0.0, 0.05, 1.0, 0.0), bcol, (0.02, 0.016, 0.013))
    col = mixc(nt, bark, wood, bcol)
    col, lich = _lichen(nt, v, w, col, 0.6)
    rough = _m(nt, 'ADD', 0.72, _m(nt, 'MULTIPLY', bark, 0.18))
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', grain.outputs['Fac'], 0.35), _m(nt, 'MULTIPLY', crack, -0.7))
    h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', bark, 0.45))
    h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', lich, 0.12))
    finish(nt, bsdf, col, rough, h, 0.8, 0.006)
    return m


BARKS["Bilberry"] = bark_bilberry
BARKS["Deadwood"] = bark_deadwood


# ================================================================= bilberry sprig (baked onto foliage cards)

def bilberry_sprig(g, rnd, dense=False):
    """Bilberry shoot, modelled ~2.2x life size so it fills a card: green angular zig-zag stem, alternate
    side shoots, small ovate finely toothed leaves on very short stalks, a few reddish leaves."""
    L = 0.55
    stem_c = (0.07, 0.13, 0.03, 1.0)
    greens = ((0.08, 0.18, 0.03), (0.1, 0.21, 0.035), (0.12, 0.23, 0.045), (0.07, 0.15, 0.03))
    nodes = 8
    stem = [Vector(((0.01 if i % 2 else -0.01) * (i > 0), L * i / nodes, 0.0)) for i in range(nodes + 1)]
    g_tube(g, stem, [0.0042 * (1 - 0.55 * i / nodes) for i in range(nodes + 1)], 4, stem_c)
    shoots = [stem]
    ks = range(1, 8) if dense else (2, 3, 4, 5, 6)
    for k in ks:
        p, t = point_tangent(stem, L * k / nodes)
        sd = 1 if k % 2 else -1
        d = (Quaternion(UP, sd * math.radians(rnd.uniform(35, 55))) @ t).normalized()
        ln = L * rnd.uniform(0.25, 0.4) * (1.0 - 0.07 * k)
        sh = [p + d * ln * i / 3 + Vector((0.005 * sd * (i % 2), 0, 0)) for i in range(4)]
        g_tube(g, sh, [0.0026, 0.0022, 0.0017, 0.0012], 4, stem_c)
        shoots.append(sh)
    for sh in shoots:
        total = polylen(sh)
        s, sd = 0.03, 1
        while s < total:
            p, t = point_tangent(sh, s)
            side = t.cross(UP).normalized()
            pd = (t * 0.55 + side * sd).normalized()
            pet = p + pd * 0.008
            g_tube(g, [p, pet], [0.0012, 0.001], 3, stem_c)
            ld = (pd + Vector((rnd.uniform(-0.15, 0.15), rnd.uniform(0.0, 0.25), 0))).normalized()
            upv = (UP + Vector((rnd.uniform(-0.4, 0.4), rnd.uniform(-0.4, 0.4), 0))).normalized()
            f = s / total
            size = rnd.uniform(0.052, 0.072) * (0.62 if f > 0.85 else 1.0) * (0.9 if dense else 1.0)
            c = rnd.choice(greens)
            x = rnd.random()
            if x < 0.07:
                c = (0.24, 0.09, 0.04)          # reddish leaf
            elif x < 0.11:
                c = (0.2, 0.2, 0.05)            # yellowing leaf
            g_leaf(g, pet, ld, upv, size, size * 0.6, _vary(c, rnd, 0.12), rnd, teeth=14)
            sd = -sd
            s += rnd.uniform(0.035, 0.05) * (0.85 if dense else 1.0)


FOLIAGE["Bilberry"] = (lambda g, r: bilberry_sprig(g, r, False), lambda g, r: bilberry_sprig(g, r, True))


# ================================================================= berry texture + mesh

def make_berry_texture(name="Berries_Bilberry", size=128, seed=5):
    """Bilberry skin, written directly (no bake): blue-black with a patchy dusty-blue bloom, the round crown at
    the bottom (v = 0) and the stalk scar at the top (v = 1). Values are sRGB. Alpha = smoothness."""
    rng = np.random.default_rng(seed)

    def smooth_noise(sigma):
        f = np.fft.fft2(rng.standard_normal((size, size)))
        ky = np.fft.fftfreq(size)[:, None]
        kx = np.fft.fftfreq(size)[None, :]
        f *= np.exp(-(kx ** 2 + ky ** 2) * (sigma ** 2) * 20.0)
        n = np.real(np.fft.ifft2(f))
        return (n - n.min()) / (n.max() - n.min())

    v = (np.arange(size)[:, None] + 0.5) / size * np.ones((1, size))
    bloom = np.clip((smooth_noise(6.0) * 0.7 + smooth_noise(1.5) * 0.3 - 0.25) * 1.6, 0.0, 1.0)
    dark = np.array([0.09, 0.1, 0.17])
    dusty = np.array([0.42, 0.48, 0.62])
    col = dark + (dusty - dark) * (bloom[..., None] * 0.85)
    crown_ring = ((v > 0.035) & (v < 0.1))[..., None]
    col = np.where(crown_ring, col * 0.45, col)
    crown_mid = (v <= 0.035)[..., None]
    col = np.where(crown_mid, np.array([0.2, 0.14, 0.17]), col)
    scar = (v > 0.95)[..., None]
    col = np.where(scar, np.array([0.22, 0.2, 0.12]), col)
    smooth = 0.5 - 0.32 * bloom
    img = new_image("T_%s_BaseColor" % name, size, alpha=True)
    img.pixels.foreach_set(np.concatenate([col, smooth[..., None]], axis=2).astype(np.float32).ravel())
    save_png(img, img.name)
    return baked_material("M_" + name, img)


def berry_mesh(name, berries, seg=6, rings=4):
    """One small UV sphere per berry: (centre, radius, tilt quaternion, stalk base). Poles: v=0 bottom (crown),
    v=1 top. A thin 3-sided stalk joins the top of the berry to its twig (UVs on the stalk-coloured band)."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    for c, r, q, base in berries:
        tip = c + q @ Vector((0.0, 0.0, r * 0.9))
        d = (tip - base).normalized()
        n = perp(d)
        b = d.cross(n)
        ring0 = [bm.verts.new(base + (n * math.cos(TAU * i / 3) + b * math.sin(TAU * i / 3)) * 0.0009) for i in range(3)]
        ring1 = [bm.verts.new(tip + (n * math.cos(TAU * i / 3) + b * math.sin(TAU * i / 3)) * 0.0007) for i in range(3)]
        for i in range(3):
            j = (i + 1) % 3
            f = bm.faces.new((ring0[i], ring0[j], ring1[j], ring1[i]))
            f.smooth = True
            for l, uv in zip(f.loops, ((i / 3, 0.965), ((i + 1) / 3, 0.965), ((i + 1) / 3, 0.985), (i / 3, 0.985))):
                l[uvl].uv = uv
        def P(x, y, z):
            return c + q @ Vector((x, y, z * 1.06)) * r
        bot = bm.verts.new(P(0, 0, -1))
        top = bm.verts.new(P(0, 0, 1))
        ringsv = []
        for i in range(1, rings):
            th = math.pi * i / rings - math.pi / 2
            ringsv.append([bm.verts.new(P(math.cos(TAU * j / seg) * math.cos(th), math.sin(TAU * j / seg) * math.cos(th),
                                          math.sin(th))) for j in range(seg)])
        vs = [i / rings for i in range(rings + 1)]

        def face(verts, uvs):
            f = bm.faces.new(verts)
            f.smooth = True
            for l, uv in zip(f.loops, uvs):
                l[uvl].uv = uv

        for j in range(seg):
            k = (j + 1) % seg
            u0, u1 = j / seg, (j + 1) / seg
            face((bot, ringsv[0][k], ringsv[0][j]), ((u0 + 0.5 / seg, 0.0), (u1, vs[1]), (u0, vs[1])))
            for i in range(len(ringsv) - 1):
                face((ringsv[i][j], ringsv[i][k], ringsv[i + 1][k], ringsv[i + 1][j]),
                     ((u0, vs[i + 1]), (u1, vs[i + 1]), (u1, vs[i + 2]), (u0, vs[i + 2])))
            face((ringsv[-1][j], ringsv[-1][k], top), ((u0, vs[-2]), (u1, vs[-2]), (u0 + 0.5 / seg, 1.0)))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return me


# ================================================================= bush plan + mesh

BUSH_CARD = 0.45          # bush card size relative to the baked sprig (the sprig is modelled ~2.2x life size)


class _Crown:
    """Stand-in for a tree Plan in crown_normal(): normals point out of a squashed dome."""

    def __init__(self, c, squash):
        self.center = (c, squash)


def bush_plan(seed, n_stems=24, height=0.5, spread=0.3, max_berries=110):
    """Dense mound: many near-upright stems from the rootstock, each with branches angled up and out,
    leaf cards from low down to the tips, berries on short stalks on the outside of the mound."""
    rnd = random.Random(seed)
    limbs, cards, berries = [], [], []

    def outward(p):
        o = Vector((p.x, p.y, 0.0))
        return o.normalized() if o.length > 1e-3 else Vector((1.0, 0.0, 0.0))

    def add_cards(pts, L, start, step, scale):
        s = start
        while s < L:
            p, t = point_tangent(pts, s)
            o = outward(p)
            y = (t * 0.35 + UP * 0.5 + o * 0.3 + Vector((rnd.uniform(-0.35, 0.35), rnd.uniform(-0.35, 0.35),
                                                          rnd.uniform(-0.1, 0.2)))).normalized()
            x = y.cross(UP)
            x = x.normalized() if x.length > 1e-3 else Vector((1.0, 0.0, 0.0))
            x = Quaternion(y, rnd.uniform(0.0, math.pi)) @ x
            low = 1.0 + 0.25 * max(0.0, 1.0 - p.z / 0.15)          # a little larger near the ground: no bare stems
            sz = BUSH_CARD * scale * low * rnd.uniform(0.8, 1.1)
            cards.append(Card(p - y * CARD_H * sz * 0.15, x, y, CARD_W * sz, CARD_H * sz, rnd.randrange(2), rnd.random()))
            s += step * rnd.uniform(0.8, 1.25)

    spots = []                                                       # (stalk base, direction outward)

    def add_berry_spots(pts, L, count):
        for _ in range(count):
            p, t = point_tangent(pts, L * rnd.uniform(0.45, 1.0))
            if Vector((p.x, p.y, 0)).length < 0.16 and p.z < 0.38:   # deep inside the mound: never seen
                continue
            spots.append((p, outward(p)))

    for i in range(n_stems):
        a = TAU * i / n_stems + rnd.uniform(-0.25, 0.25)
        r0 = math.sqrt(rnd.random()) * spread
        p0 = Vector((math.cos(a) * r0, math.sin(a) * r0, -0.02))
        az = a + rnd.uniform(-0.5, 0.5)
        L = rnd.uniform(0.8, 1.05) * height * (1.0 - 0.55 * r0 / spread)
        p_bot = math.radians(rnd.uniform(72, 86))
        p_top = math.radians(rnd.uniform(52, 70))
        pts = branch_path(p0, az, lambda f, a0=p_bot, a1=p_top: a0 + (a1 - a0) * f, L, 6, 0.15, rnd)
        limbs.append(Limb(pts, taper(rnd.uniform(0.0035, 0.0048), 6, 0.3), 1, 0))
        add_cards(pts, L, L * 0.12, 0.065, 1.0)
        add_berry_spots(pts, L, rnd.randint(1, 3))
        for k in range(rnd.randint(3, 5)):
            f = rnd.uniform(0.2, 0.8)
            p, t = point_tangent(pts, L * f)
            baz = az + rnd.choice((-1, 1)) * rnd.uniform(0.5, 1.3)
            bl = rnd.uniform(0.14, 0.28) * (1.0 - 0.45 * f)
            pitch = math.radians(rnd.uniform(35, 60))
            bp = branch_path(p, baz, lambda q, pt=pitch: pt * (1 - 0.25 * q), bl, 4, 0.2, rnd)
            limbs.append(Limb(bp, taper(0.0022, 4, 0.4), 2, 0))
            add_cards(bp, bl, bl * 0.1, 0.06, 0.9)
            add_berry_spots(bp, bl, rnd.randint(1, 2))
    rnd.shuffle(spots)
    for p, o in spots[:max_berries]:
        d = (o * rnd.uniform(0.3, 0.8) - UP + Vector((rnd.uniform(-0.4, 0.4), rnd.uniform(-0.4, 0.4), 0))).normalized()
        r = rnd.uniform(0.0058, 0.0072)
        stalk = rnd.uniform(0.008, 0.016)
        p = p + o * rnd.uniform(0.01, 0.03)
        c = p + d * (stalk + r)
        q = UP.rotation_difference(-d)          # the berry's top (stalk scar) faces the stalk
        berries.append((c, r, q, p))
    return limbs, cards, berries


def bush_mesh(name, limbs, cards, lod, crown):
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    for L in limbs:
        if lod and L.level > 1:
            continue
        lp, lr = (L.pts, L.radii) if lod == 0 else (_lod_list(L.pts, 1), _lod_list(L.radii, 1))
        emit_tube(bm, uvl, lp, lambda k, a, lr=lr: lr[k], (4 if L.level == 1 else 3) if lod == 0 else 3, 0)
    keep, scale = ((1.0, 1.0), (0.45, 1.35), (0.16, 2.1))[lod]
    custom = {}
    for c in cards:
        if c.rank > keep:
            continue
        verts, fn = emit_card(bm, uvl, c, scale, lod == 0 and c.rank < 0.5, 1, 2)
        for v in verts:
            custom[v] = crown_normal(crown, v.co, fn)
    bm.verts.index_update()
    by_index = {v.index: n for v, n in custom.items()}
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.normals_split_custom_set_from_vertices(
        [tuple(by_index[i]) if i in by_index else tuple(v.normal) for i, v in enumerate(me.vertices)])
    return me


def _clear(prefix):
    for o in list(bpy.data.objects):
        if o.name.startswith(prefix):
            bpy.data.objects.remove(o, do_unlink=True)
    for me in list(bpy.data.meshes):
        if me.name.startswith(prefix) and me.users == 0:
            bpy.data.meshes.remove(me)


def build_bush(seed=12, bake_textures=True):
    """-> Plants/SM_Bush_Bilberry.fbx with _LOD0, _LOD1, _LOD2 and _Berries."""
    name = "SM_Bush_Bilberry"
    if bake_textures or "M_Bark_Bilberry" not in bpy.data.materials:
        make_bark("Bilberry", 256)
    if bake_textures or "M_Foliage_Bilberry" not in bpy.data.materials:
        make_foliage("Bilberry", 1024, seed=21)
    if bake_textures or "M_Berries_Bilberry" not in bpy.data.materials:
        make_berry_texture()
    _clear(name)
    limbs, cards, berries = bush_plan(seed)
    crown = _Crown(Vector((0.0, 0.0, 0.05)), 1.25)
    coll = collection("Props")
    objs = []
    for lod in range(3):
        me = bush_mesh("%s_LOD%d" % (name, lod), limbs, cards, lod, crown)
        me.materials.append(bpy.data.materials["M_Bark_Bilberry"])
        me.materials.append(bpy.data.materials["M_Foliage_Bilberry"])
        objs.append(link(bpy.data.objects.new(me.name, me), coll))
    bme = berry_mesh(name + "_Berries", berries)
    bme.materials.append(bpy.data.materials["M_Berries_Bilberry"])
    objs.append(link(bpy.data.objects.new(bme.name, bme), coll))
    export_fbx(objs, "Plants/%s.fbx" % name)
    for o in objs[1:3]:
        o.hide_set(True)
        o.hide_render = True
    return {"tris": [tris(o) for o in objs], "cards": len(cards), "berries": len(berries),
            "size": tuple(round(d, 2) for d in objs[0].dimensions)}


# ================================================================= dead branches

def emit_log(bm, uvl, pts, radii, sides, mat, rnd, caps=(True, True)):
    """Branch tube with jagged broken ends (a cap fan whose centre sticks out like splintered wood)."""
    circ = TAU * sum(radii) / len(radii)
    v_rate = 1.0 / max(circ, 1e-3)
    rings, s = [], 0.0
    frames = transport(pts)
    for k, (p, (t, n, b)) in enumerate(zip(pts, frames)):
        if k:
            s += (p - pts[k - 1]).length
        end = k in (0, len(pts) - 1)
        ring = []
        for i in range(sides):
            a = TAU * i / sides
            rr = radii[k] * (1.0 + rnd.uniform(-0.08, 0.08))
            q = p + (n * math.cos(a) + b * math.sin(a)) * rr
            if end:
                q += t * (radii[k] * rnd.uniform(-0.7, 0.7))
            ring.append(bm.verts.new(q))
        rings.append((ring, s * v_rate))
    for k in range(len(rings) - 1):
        (r0, v0), (r1, v1) = rings[k], rings[k + 1]
        for i in range(sides):
            j = (i + 1) % sides
            f = bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
            f.material_index = mat
            f.smooth = True
            for l, uv in zip(f.loops, ((i / sides, v0), ((i + 1) / sides, v0), ((i + 1) / sides, v1), (i / sides, v1))):
                l[uvl].uv = uv
    for which, (ring, _) in ((0, rings[0]), (1, rings[-1])):
        if not caps[which]:
            continue
        p, (t, n, b) = (pts[0], frames[0]) if which == 0 else (pts[-1], frames[-1])
        out = t * (-1 if which == 0 else 1)
        c = bm.verts.new(p + out * radii[0 if which == 0 else -1] * rnd.uniform(-0.1, 0.4))
        for i in range(sides):
            j = (i + 1) % sides
            f = bm.faces.new((ring[i], ring[j], c) if which else (ring[j], ring[i], c))
            f.material_index = mat
            f.smooth = False
            for l, uv in zip(f.loops, ((0.02 + 0.04 * i / sides, 0.02), (0.02 + 0.04 * j / sides, 0.02), (0.04, 0.08))):
                l[uvl].uv = uv


def deadwood_plan(seed):
    rnd = random.Random(seed)
    logs = []          # (pts, radii, level)
    n = 7
    for i in range(n):
        L = rnd.uniform(0.75, 1.3)
        r = rnd.uniform(0.02, 0.036)
        az = i * 2.4 + rnd.uniform(-0.3, 0.3)
        d = Vector((math.cos(az), math.sin(az), 0.0))
        c = Vector((rnd.uniform(-0.12, 0.12), rnd.uniform(-0.12, 0.12), 0.0))
        za = r * 0.75
        zb = r + min(0.028 * i, 0.15) * rnd.uniform(0.6, 1.0)
        if rnd.random() < 0.5:
            za, zb = zb, za
        a, b = c - d * L / 2, c + d * L / 2
        side = d.cross(UP)
        bend = rnd.uniform(-0.06, 0.06)
        pts = []
        for k in range(6):
            f = k / 5
            p = a.lerp(b, f) + side * (math.sin(f * math.pi) * bend + rnd.uniform(-0.01, 0.01))
            p.z = za + (zb - za) * f
            pts.append(p)
        radii = [r * (1.0 - 0.4 * k / 5) for k in range(6)]
        logs.append((pts, radii, 1))
        for _ in range(rnd.randint(1, 3)):
            s = rnd.uniform(0.2, 0.85) * L
            p, t = point_tangent(pts, s)
            k = min(int(s / L * 5), 5)
            sd = rnd.choice((-1, 1))
            dd = (t * rnd.uniform(0.3, 0.8) + side * sd + UP * rnd.uniform(0.2, 0.9)).normalized()
            sl = rnd.uniform(0.05, 0.2)
            sr = radii[k] * rnd.uniform(0.35, 0.5)
            logs.append(([p - dd * sr, p + dd * sl * 0.5, p + dd * sl], [sr, sr * 0.8, sr * 0.6], 2))
    for _ in range(5):
        L = rnd.uniform(0.3, 0.6)
        az = rnd.uniform(0, TAU)
        d = Vector((math.cos(az), math.sin(az), 0.0))
        c = Vector((rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3), 0.0))
        r = rnd.uniform(0.007, 0.011)
        z0, z1 = r, r + rnd.uniform(0.0, 0.08)
        pts = [c + d * (L * (k / 3 - 0.5)) + Vector((0, 0, z0 + (z1 - z0) * k / 3)) +
               d.cross(UP) * rnd.uniform(-0.015, 0.015) for k in range(4)]
        logs.append((pts, [r, r * 0.9, r * 0.75, r * 0.55], 3))
    return logs


def deadwood_mesh(name, logs, lod, seed):
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    for pts, radii, level in logs:
        if lod and level > 1:
            continue
        sides = (8, 5, 4)[level - 1] if lod == 0 else 5
        p, r = (pts, radii) if lod == 0 else (_lod_list(pts, 1), _lod_list(radii, 1))
        emit_log(bm, uvl, p, r, sides, 0, rnd, caps=(level == 1, True))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return me


def build_deadwood(seed=8, bake_textures=True):
    """-> Props/SM_Deadwood.fbx with _LOD0, _LOD1."""
    name = "SM_Deadwood"
    if bake_textures or "M_Bark_Deadwood" not in bpy.data.materials:
        make_bark("Deadwood", 512)
    _clear(name)
    logs = deadwood_plan(seed)
    coll = collection("Props")
    objs = []
    for lod in range(2):
        me = deadwood_mesh("%s_LOD%d" % (name, lod), logs, lod, seed)
        me.materials.append(bpy.data.materials["M_Bark_Deadwood"])
        objs.append(link(bpy.data.objects.new(me.name, me), coll))
    export_fbx(objs, "Props/%s.fbx" % name)
    objs[1].hide_set(True)
    objs[1].hide_render = True
    return {"tris": [tris(o) for o in objs], "pieces": len(logs), "size": tuple(round(d, 2) for d in objs[0].dimensions)}


# ================================================================= look-dev shot

def beauty_shot(objs, path, cam_dist=2.2, cam_h=1.0, look_h=None, lens=50, res=(1280, 800), samples=48, az=-35,
                target=None):
    """Cycles render of objs on the stage ground (everything else hidden), camera aimed at their middle."""
    sc = bpy.context.scene
    stage()
    keep = {o.name for o in objs} | {"LE_Sun", "LE_Ground"}
    was = {o.name: (o.hide_get(), o.hide_render) for o in sc.objects}
    for o in sc.objects:
        hide = o.name not in keep and o.type in ('MESH', 'LIGHT')
        o.hide_render = hide
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    ctr = sum(pts, Vector()) / len(pts)
    if look_h is not None:
        ctr.z = look_h
    if target is not None:
        ctr = Vector(target)
    cam = bpy.data.objects.get("LE_Prop_Cam") or link(bpy.data.objects.new("LE_Prop_Cam", bpy.data.cameras.new("LE_Prop_Cam")))
    cam.data.lens = lens
    a = math.radians(az)
    cam.location = ctr + Vector((math.sin(a) * cam_dist, -math.cos(a) * cam_dist, 0.0))
    cam.location.z = cam_h
    cam.rotation_euler = (ctr - cam.location).to_track_quat('-Z', 'Y').to_euler()
    prev = (sc.camera, sc.render.resolution_x, sc.render.resolution_y, sc.render.filepath, sc.render.film_transparent)
    sc.camera = cam
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = samples
    try:
        sc.cycles.use_denoising = True
    except Exception:
        pass
    sc.cycles.transparent_max_bounces = 24
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = False
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGB'
    sc.render.filepath = path
    try:
        bpy.ops.render.render(write_still=True)
    finally:
        sc.camera, sc.render.resolution_x, sc.render.resolution_y, sc.render.filepath, sc.render.film_transparent = prev
        for o in sc.objects:
            if o.name in was:
                o.hide_render = was[o.name][1]
    return path


print("le_props loaded")
