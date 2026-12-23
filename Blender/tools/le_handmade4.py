"""Hand-made batch 4: hearth stone, cairn, pit cover, mud bank, deadwood, meat, pyrite, meteorite, amulet, figurine.
"Skins" keep the game mesh and UVs and only repaint it; the rest are rebuilt with the same names and size.
   blender -b -Y --python Blender/tools/le_handmade4.py -- look|export <keys> [{"at":[x,y,z],"zoom":1.5}]"""
import os
__file__ = os.path.abspath(__file__)
_here, _main4 = os.path.dirname(__file__), __name__
__name__ = "le_parts"
exec(open(os.path.join(_here, "le_handmade3.py"), encoding="utf-8").read())
__name__ = _main4
OLD = os.path.join(REPO, "Tools", "dev", "gfx", "old")


def load(fbx, obj=""):
    """The object as it is in the game, transforms applied."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(MODEL_DIR, fbx))
    new = [o for o in bpy.data.objects if o not in before]
    ob = next(o for o in new if o.type == 'MESH' and o.name.endswith(obj))
    ob.data.transform(ob.matrix_world); ob.parent = None; ob.matrix_world = Matrix()
    for o in new:
        if o != ob: bpy.data.objects.remove(o)
    return ob


def old_tex(nt, name, kind="BaseColor"):
    im = bpy.data.images.load(os.path.join(OLD, "T_%s_%s.png" % (name, kind)), check_existing=True)
    if kind != "BaseColor": im.colorspace_settings.name = 'Non-Color'
    n = nt.nodes.new('ShaderNodeTexImage'); n.image = im; return n.outputs[0]


def bright(nt, col):
    x, y, z = _sep(nt, col); return _m(nt, 'MULTIPLY', _m(nt, 'ADD', _m(nt, 'ADD', x, y), z), 1 / 3)


def xyz(nt): return _sep(nt, ocoords(nt))


def over(nt, v, lo, hi): return mrange(nt, v, lo, hi, 0.0, 1.0, smooth=True)


def ragged(nt, v, scale, amount): return _m(nt, 'ADD', v, _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', fine(nt, scale), .5), amount))


# ---------------------------------------------------------------- skins (same mesh, same UVs)

def skin_hearth():
    m, nt, bsdf = node_mat("H4_Hearth")
    c, r, h = scan(nt, "stone_cave", .09, (40, 37, 38), .7, box=True)
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 60.0, .5, .7), .5), c, _c((72, 62, 56)))
    vein = over(nt, bright(nt, old_tex(nt, "Prop_HearthStone")), .12, .3)
    q, _, _ = scan(nt, "stone_warm", .05, (212, 204, 190), .8, box=True)
    c = mixc(nt, vein, c, q)
    finish_skin(nt, bsdf, c, mixc(nt, vein, (.16,) * 3 + (1,), (.45,) * 3 + (1,)), h, .25, ((fine(nt, 500.0), .03),))
    return "Props/SM_Prop_HearthStone.fbx", "", "Prop_HearthStone", [m], 512, .9, .4


def skin_cairn():
    m, nt, bsdf = node_mat("H4_Cairn")
    c, r, h = scan(nt, "stone_grey", .35, (128, 122, 110), 1.1, box=True)
    c2, _, _ = scan(nt, "stone_warm", .5, (138, 120, 98), 1.0, box=True)
    c = mixc(nt, spotty(nt, 7.0, .45, .6, 2.0), c, c2)                                        # stones from different places
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 16.0, .56, .62, 8.0), .85), c, _c((168, 172, 148)))   # crusted lichen
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 26.0, .62, .66, 8.0), .8), c, _c((170, 126, 52)))
    moss, _, mh = scan(nt, "moss", .25, (72, 84, 40), 1.0, box=True)
    x, y, z = xyz(nt)
    low = _m(nt, 'MULTIPLY', over(nt, ragged(nt, z, 22.0, .24), .09, -.02), spotty(nt, 24.0, .38, .56))
    c = mixc(nt, low, c, moss)
    finish_skin(nt, bsdf, c, .92, h, 3.0, ((fine(nt, 160.0), .5),))
    return "Props/SM_Cairn.fbx", "LOD0", "Cairn", [m], 1024, .3, .7


def skin_meteorite():
    m, nt, bsdf = node_mat("H4_Meteor")
    c, r, h = scan(nt, "stone_cave", .12, (62, 52, 46), 1.1, box=True)
    rust = spotty(nt, 30.0, .46, .64, 7.0)
    c = mixc(nt, _m(nt, 'MULTIPLY', rust, .75), c, _c((122, 68, 34)))
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 200.0, .66, .72), .9), c, _c((168, 160, 148)))   # bare iron flecks
    finish_skin(nt, bsdf, c, mixc(nt, rust, (.42,) * 3 + (1,), (.85,) * 3 + (1,)), h, 1.5, ((fine(nt, 260.0), .25),))
    return "Items/SM_Item_Meteorite.fbx", "", "Item_Meteorite", [m], 1024, .55, .6


def ivory(nt, detail):
    """Old mammoth ivory: cream to honey, crossing growth lines, fine cracks. `detail` multiplies (engraving, shading)."""
    c, _, h = scan(nt, "bone", .10, (206, 186, 146), .8, box=True)
    x, y, z = xyz(nt)
    a = _m(nt, 'SINE', _m(nt, 'MULTIPLY', ragged(nt, _m(nt, 'ADD', x, z), 60.0, .006), TAU / .0055))
    b = _m(nt, 'SINE', _m(nt, 'MULTIPLY', ragged(nt, _m(nt, 'SUBTRACT', x, z), 60.0, .006), TAU / .0068))
    c = mixc(nt, _m(nt, 'MULTIPLY', over(nt, _m(nt, 'MULTIPLY', a, b), .2, .8), .35), c, _c((168, 138, 98)))
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 30.0, .5, .75), .55), c, _c((162, 122, 74)))
    crack = over(nt, _m(nt, 'ABSOLUTE', _m(nt, 'SUBTRACT', noise3(nt, ocoords(nt, (2.0, 2.0, .35)), 70.0, 2.0).outputs['Fac'], .5)), .006, 0.0)
    c = mixc(nt, _m(nt, 'MULTIPLY', crack, .22), c, _c((120, 94, 66)))
    return _vm(nt, 'MULTIPLY', c, detail), h, crack


def skin_amulet():
    m, nt, bsdf = node_mat("H4_Amulet")
    lum = bright(nt, old_tex(nt, "Item_MoonAmulet"))
    carve = mrange(nt, lum, .06, .36, .16, 1.0, smooth=True)                                      # ochre rubbed into the cut lines
    cb = nt.nodes.new('ShaderNodeCombineXYZ'); nt.links.new(carve, cb.inputs[0]); nt.links.new(_m(nt, 'POWER', carve, 1.25), cb.inputs[1]); nt.links.new(_m(nt, 'POWER', carve, 1.5), cb.inputs[2])
    c, h, crack = ivory(nt, cb.outputs[0])
    finish_skin(nt, bsdf, c, .42, _m(nt, 'SUBTRACT', carve, _m(nt, 'MULTIPLY', crack, .3)), .5)
    return "Items/SM_Item_MoonAmulet.fbx", "", "Item_MoonAmulet", [m], 1024, .5, .35


def skin_figurine():
    me = load("Items/SM_Item_ChristmasFigurine.fbx").data
    area = {}
    for p in me.polygons:                                                                         # the top of the wooden base
        if p.normal.z > .99 and .015 < p.center.z < .07: k = round(p.center.z, 4); area[k] = area.get(k, 0) + p.area
    top = max(area, key=area.get)
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    m, nt, bsdf = node_mat("H4_Figurine")
    x, y, z = xyz(nt)
    up = over(nt, z, top + .0002, top + .0012)
    c, h, crack = ivory(nt, (1, 1, 1))
    w, wr, wh = scan(nt, "wood_dark", .16, (88, 58, 36), 1.0, box=True)
    finish_skin(nt, bsdf, mixc(nt, up, w, c), mixc(nt, up, (.6,) * 3 + (1,), (.4,) * 3 + (1,)), mixc(nt, up, wh, h), .4)
    print("base top", top)
    return "Items/SM_Item_ChristmasFigurine.fbx", "", "Item_ChristmasFigurine", [m], 1024, .45, .7


def skin(key, export):
    fbx, obj, name, mats, size, shine, ao = SKINS[key]()
    ob = load(fbx, obj); me = ob.data
    me.materials.clear(); me.materials.append(mats[0])
    for p in me.polygons: p.material_index = 0
    if export: bake_set(ob, None, name, size=size, ao=True, rough=True, ao_strength=ao, max_smooth=shine)
    return name, ob


# ---------------------------------------------------------------- meat

def meat_mesh():
    t = Thing(71); n = 44
    # rings from the middle of the underside, round the side, to the middle of the top: (reach, height 0..1)
    prof = [(0, .02), (.3, .0), (.6, .02), (.84, .08), (.95, .2), (1.0, .42), (.98, .64), (.92, .82), (.8, .93), (.6, .99), (.38, .94), (.18, 1.0), (0, .97)]
    rows = []
    for k, (r, h) in enumerate(prof):
        if r == 0: rows.append([V((0, 0, h * .054))]); continue
        row = []
        for i in range(n):
            a = TAU * i / n
            w = 1 + .16 * noise.noise(V((math.cos(a) * 1.6, math.sin(a) * 1.6, 2))) + .05 * noise.noise(V((math.cos(a) * 6, math.sin(a) * 6, h * 3)))
            x, y = math.copysign(abs(math.cos(a)) ** .75, math.cos(a)) * .071 * r * w, math.copysign(abs(math.sin(a)) ** .85, math.sin(a)) * .057 * r * w
            z = h * .054 * (1 + .14 * noise.noise(V((x * 30, y * 30, 5)))) - .007 * math.exp(-((y - .006 - .25 * x) / .009) ** 2) * (h > .7)   # a seam between two muscles
            z += .0016 * noise.noise(V((x * 25, y * 170, 9))) * (h > .15)                        # fibres
            row.append(V((x, y, z)))
        rows.append(row)
    for s, e, flat in ((0, 4, True), (4, 7, False), (7, len(rows) - 1, True)):
        grid(t, rows[s:e + 1], 0, flat=flat)
    bmesh.ops.remove_doubles(t.bm, verts=t.bm.verts, dist=1e-6)
    blank, _, _ = node_mat("H4_Blank")
    ob = t.done("SM_Item_Meat", [blank], angle=75)
    fit(ob, (-.08, -.06, -.019), (.063, .055, .035))
    return ob


def meat_skin(cooked):
    m, nt, bsdf = node_mat("H4_Meat" + ("C" if cooked else "R"))
    x, y, z = xyz(nt)
    wavy = ragged(nt, _m(nt, 'ADD', y, _m(nt, 'MULTIPLY', x, -.2)), 28.0, .016)
    fibre = noise3(nt, ocoords(nt, (.09, 1.0, 1.0)), 420.0, 3.0).outputs['Fac']                   # long along x
    bundle = noise3(nt, ocoords(nt, (.14, 1.0, 1.0)), 130.0, 2.0).outputs['Fac']
    fat = over(nt, ragged(nt, wavy, 110.0, .007), .030, .035)
    marble = _m(nt, 'MULTIPLY', over(nt, _m(nt, 'ABSOLUTE', _m(nt, 'SUBTRACT', noise3(nt, ocoords(nt, (.35, 1.0, 1.0)), 85.0, 3.0).outputs['Fac'], .5)), .016, 0.0),
                over(nt, fine(nt, 30.0), .52, .66))
    seam = over(nt, _m(nt, 'ABSOLUTE', ragged(nt, _m(nt, 'SUBTRACT', y, _m(nt, 'ADD', .002, _m(nt, 'MULTIPLY', x, .25))), 90.0, .006)), .0019, .0005)
    white = _m(nt, 'MAXIMUM', marble, seam)
    skin_ = spotty(nt, 34.0, .5, .68, 5.0)                                                        # membrane
    if not cooked:
        c = mixc(nt, over(nt, bundle, .38, .64), _c((88, 14, 18)), _c((140, 32, 34)))
        c = mixc(nt, _m(nt, 'MULTIPLY', over(nt, fibre, .52, .68), .7), c, _c((170, 62, 56)))
        c = mixc(nt, _m(nt, 'MULTIPLY', skin_, .4), c, _c((184, 132, 128)))
        c = mixc(nt, _m(nt, 'MULTIPLY', white, .85), c, _c((206, 176, 160)))
        fc = mixc(nt, spotty(nt, 70.0, .42, .66), _c((226, 208, 176)), _c((206, 166, 140)))
        rough = mixc(nt, fat, mixc(nt, skin_, (.34,) * 3 + (1,), (.48,) * 3 + (1,)), (.5,) * 3 + (1,))
    else:
        c = mixc(nt, over(nt, bundle, .38, .64), _c((86, 46, 24)), _c((134, 78, 40)))
        c = mixc(nt, _m(nt, 'MULTIPLY', over(nt, fibre, .52, .7), .5), c, _c((160, 104, 62)))
        c = mixc(nt, _m(nt, 'MULTIPLY', white, .5), c, _c((172, 124, 72)))
        rim = over(nt, ragged(nt, _m(nt, 'SQRT', _m(nt, 'ADD', _m(nt, 'POWER', _m(nt, 'ADD', x, .0085), 2.0), _m(nt, 'MULTIPLY', _m(nt, 'POWER', _m(nt, 'ADD', y, .0025), 2.0), 1.55))), 40.0, .03), .040, .070)
        c = mixc(nt, _m(nt, 'MULTIPLY', rim, .85), c, _c((42, 22, 12)))
        c = mixc(nt, spotty(nt, 38.0, .53, .66, 6.0), c, _c((34, 18, 10)))                        # charred patches
        c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 130.0, .52, .64, 4.0), .6), c, _c((58, 32, 16)))   # crust
        fc = mixc(nt, spotty(nt, 55.0, .42, .66), _c((188, 134, 60)), _c((120, 66, 28)))
        rough = mixc(nt, fat, (.62,) * 3 + (1,), (.33,) * 3 + (1,))
    c = mixc(nt, fat, c, fc)
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', fibre, _m(nt, 'SUBTRACT', 1.0, fat)), _m(nt, 'MULTIPLY', bundle, .6))
    finish_skin(nt, bsdf, c, rough, h, 1.4 if cooked else 1.0, ((fine(nt, 300.0), .25 if cooked else .08),))
    return m


def meat(export):
    ob = meat_mesh()
    cooked = ob.copy(); cooked.data = ob.data.copy(); link(cooked); cooked.name = "cooked"
    for o, m in ((ob, meat_skin(False)), (cooked, meat_skin(True))):
        o.data.materials[0] = m
    if export:
        hide_except(ob); bake_set(ob, None, "Meat_Raw", size=1024, ao=True, rough=True, ao_strength=.4, max_smooth=.52)
        cooked.hide_render = False; cooked.hide_set(False); hide_except(cooked)
        bake_set(cooked, None, "Meat_Cooked", size=1024, ao=True, rough=True, ao_strength=.5, max_smooth=.7)
        ob.hide_render = False; ob.hide_set(False); hide_except(ob)
        strip(ob); export_fbx([ob], "Items/SM_Item_Meat.fbx")
    return "Meat_Raw", ob, cooked


def strip(ob):
    for l in [u.name for u in ob.data.uv_layers if u.name in ("photo", "wrap")]: ob.data.uv_layers.remove(ob.data.uv_layers[l])


# ---------------------------------------------------------------- pyrite

def make_pyrite():
    t = Thing(72); rnd = random.Random(72)
    lump_into(t, (0, 0, -.001), (.038, .030, .016), 3, 4, 0, (.3, .14))
    spots = [(-.018, -.006, .013, .0115), (.004, .004, .016, .0135), (.022, -.008, .009, .0085), (-.004, -.020, .008, .0075), (.016, .016, .009, .009),
             (-.022, .014, .007, .0080), (-.006, .012, .019, .0070), (.010, -.012, .016, .0065), (.030, .006, .004, .0055), (-.031, -.004, .004, .0060)]
    for x, y, z, s in spots:
        b = bmesh.new(); bmesh.ops.create_cube(b, size=s * 2)
        bmesh.ops.bevel(b, geom=b.edges[:], offset=s * .07, segments=1, affect='EDGES')
        mx = Matrix.Translation((x, y, z)) @ Matrix.Rotation(rnd.uniform(-.6, .6), 4, 'X') @ Matrix.Rotation(rnd.uniform(-.6, .6), 4, 'Y') @ Matrix.Rotation(rnd.uniform(0, TAU), 4, 'Z')
        nv = {v.index: t.bm.verts.new(mx @ v.co) for v in b.verts}; at = t._spot()
        for f in b.faces:
            g = t.bm.faces.new([nv[v.index] for v in f.verts]); g.material_index = 1
            for l, src in zip(g.loops, f.loops):
                q = src.vert.co; u = V((q.x, q.y)) if abs(f.normal.z) > .7 else (V((q.x, q.z)) if abs(f.normal.y) > .7 else V((q.y, q.z)))
                l[t.uv].uv = u + at; l[t.ph].uv = u; l[t.wr].uv = (0, 1)
        b.free()
    rock, nt, bsdf = node_mat("H4_PyriteRock")
    c, r, h = scan(nt, "stone_grey", .08, (78, 74, 70), 1.2, box=True)
    c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 420.0, .64, .7), .9), c, _c((186, 156, 92)))
    finish_skin(nt, bsdf, c, .85, h, 1.2)
    brass, nt, bsdf = node_mat("H4_Brass")
    stri = noise3(nt, ocoords(nt, (.06, 1.0, .06)), 2200.0, 1.0).outputs['Fac']                     # the fine grooves pyrite faces carry
    c = mixc(nt, over(nt, stri, .3, .72), _c((148, 124, 72)), _c((180, 158, 100)))
    c = mixc(nt, spotty(nt, 45.0, .4, .66, 4.0), c, _c((160, 134, 76)))
    tarnish = spotty(nt, 60.0, .52, .68, 6.0)
    c = mixc(nt, _m(nt, 'MULTIPLY', tarnish, .7), c, _c((104, 80, 48)))
    finish_skin(nt, bsdf, c, mixc(nt, tarnish, (.26,) * 3 + (1,), (.55,) * 3 + (1,)), stri, .12)
    ob = t.done("SM_Item_Pyrite", [rock, brass], angle=30)
    fit(ob, (-.042, -.034, -.017), (.041, .034, .031))
    return "Item_Pyrite", ob, "Items/SM_Item_Pyrite.fbx", 512, .75, .6


# ---------------------------------------------------------------- deadwood

def make_deadwood():
    """The same pile (le_props' layout), but crooked, knotted branches with torn pale ends."""
    t = Thing(73); rnd = random.Random(73)
    for i, (pts, radii, level) in enumerate(deadwood_plan(8)):
        m = {1: 16, 2: 5, 3: 8}[level]; sides = {1: 9, 2: 6, 3: 5}[level]
        path, rs = [], []
        for k in range(m + 1):
            u = k / m * (len(pts) - 1); j = min(int(u), len(pts) - 2); f = u - j
            j0, j3 = max(j - 1, 0), min(j + 2, len(pts) - 1)
            p = pts[j].lerp(pts[j + 1], f)
            amp = radii[0] * (.55 if level < 3 else .9)
            p = p + V((noise.noise(V((u * 2.3, i, 1))), noise.noise(V((u * 2.3, i, 2))), noise.noise(V((u * 2.3, i, 3))) * .4)) * amp * (0 if k in (0, m) else 1)
            path.append(p); rs.append(radii[j] + (radii[j + 1] - radii[j]) * f)
        g = [rs[k] * (1 + .12 * noise.noise(V((k * .8, i, 7))) + (.3 if rnd.random() < .08 else 0)) for k in range(m + 1)]
        rad = lambda k, a, g=g, i=i: g[k] * (1 + .10 * noise.noise(V((math.cos(a) * 2.5, math.sin(a) * 2.5, k * .7 + i))))
        rings = t.tube(path, rad, sides, 0, capmat=1, bulge=.004 if level == 1 else .0)
        for ring, end, way in ((rings[0], path[0], path[0] - path[1]), (rings[-1], path[-1], path[-1] - path[-2])):   # snapped, not sawn
            d = way.normalized()
            for v in ring: v.co += d * rnd.uniform(-.6, 1.4) * (v.co - end).length
    wood_, pale = bark("H4_Dead", tint=(116, 100, 84), bare=.45, lichen=.45), cut_end("H4_DeadEnd", tint=(160, 134, 100))
    ob = t.done("SM_Deadwood_LOD0", [wood_, pale], angle=55)
    fit(ob, (-.544, -.574, -.008), (.491, .679, .186))
    return "Bark_Deadwood", ob, "Props/SM_Deadwood.fbx", 2048, .25, .7


# ---------------------------------------------------------------- pit cover

def make_pit_cover():
    t = Thing(74); rnd = random.Random(74); R = 1.72

    def card(pts, mat, shade):
        """A flat leaf or blade seen from above: a fan, facing up."""
        vs = [t.bm.verts.new(p) for p in pts]; f = t.bm.faces.new(vs); f.material_index = mat; at = t._spot()
        f.normal_update()
        if f.normal.z < 0: f.normal_flip()
        c = sum(pts, V((0, 0, 0))) / len(pts)
        for l in f.loops:
            d = l.vert.co - c; l[t.uv].uv = V((d.x, d.y)) + at; l[t.ph].uv = (d.x + shade, d.y); l[t.wr].uv = (0, 1)

    for i in range(22):                                                                          # the branches laid across the hole, two ways
        a = (0.15 if i % 2 else 1.7) + rnd.uniform(-.35, .35); off = (i // 2 - 5) * .29 + rnd.uniform(-.08, .08)
        d, s = V((math.cos(a), math.sin(a), 0)), V((-math.sin(a), math.cos(a), 0))
        half = math.sqrt(max(.2, (R - .06) ** 2 - off * off)) * rnd.uniform(.9, 1.04)
        m = 11; z = .045 + .018 * (i % 2); r0 = rnd.uniform(.016, .030)
        path = [s * (off + .06 * noise.noise(V((k * .45, i, 1)))) + d * (half * (2 * k / m - 1)) + V((0, 0, z + .012 * noise.noise(V((k * .6, i, 2))))) for k in range(m + 1)]
        g = grown(100 + i, r0, r0 * .55, m, 3)
        t.tube(path, g, 6, 0, capmat=1, bulge=.006)

    def spot(spread):
        a, r = rnd.uniform(0, TAU), math.sqrt(rnd.random()) * spread
        return V((math.cos(a) * r, math.sin(a) * r, 0))

    for i in range(30):                                                                          # litter heaped over them: overlapping flat clumps
        c = spot(R - .5) if i else V((0, 0, 0)); rr = rnd.uniform(.3, .55) if i else 1.05; m = 11
        z = .064 + i * .0009
        ring = [c + V((math.cos(TAU * k / m) * rr * rnd.uniform(.6, 1.15), math.sin(TAU * k / m) * rr * rnd.uniform(.6, 1.15), z + rnd.uniform(-.008, .008))) for k in range(m)]
        card(ring, 2, rnd.uniform(0, 3))
    for i in range(700):                                                                         # fallen leaves
        c = spot(R - .08) + V((0, 0, rnd.uniform(.082, .135))); a = rnd.uniform(0, TAU); L = rnd.uniform(.045, .085); w = L * rnd.uniform(.5, .7)
        d, s = V((math.cos(a), math.sin(a), rnd.uniform(-.25, .25))), V((-math.sin(a), math.cos(a), rnd.uniform(-.25, .25)))
        card([c - d * L, c - d * L * .35 + s * w * .9, c + d * L * .35 + s * w * .7, c + d * L, c + d * L * .35 - s * w * .7, c - d * L * .35 - s * w * .9],
             3 + rnd.randrange(2), rnd.uniform(0, 3))
    for i in range(520):                                                                         # dry grass thrown on top
        c = spot(R - .2) + V((0, 0, rnd.uniform(.10, .155))); a = rnd.uniform(0, TAU) if i % 3 else rnd.uniform(.3, 1.0); L = rnd.uniform(.14, .32); w = rnd.uniform(.004, .008)
        d, s = V((math.cos(a), math.sin(a), 0)), V((-math.sin(a), math.cos(a), 0))
        bend = V((0, 0, rnd.uniform(0, .022)))
        card([c - d * L / 2 - s * w, c + bend - s * w, c + d * L / 2, c + bend + s * w, c - d * L / 2 + s * w], 5, rnd.uniform(0, 3))

    mats = [bark("H4_PitBranch", tint=(98, 78, 60), bare=.25, lichen=.2), cut_end("H4_PitEnd")]
    m, nt, bsdf = node_mat("H4_PitLitter")
    c, r, h = scan(nt, "straw", .55, (112, 92, 58), 1.2, box=True)
    c = mixc(nt, spotty(nt, 5.0, .45, .62), c, _c((66, 48, 30))); c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 26.0, .55, .64), .9), c, _c((44, 32, 20)))
    finish_skin(nt, bsdf, c, .95, h, 8.0); mats.append(m)
    for name, a, b in (("H4_LeafBrown", (134, 90, 46), (90, 58, 32)), ("H4_LeafOchre", (160, 130, 62), (104, 96, 46)), ("H4_Blade", (186, 164, 108), (128, 116, 68))):
        m, nt, bsdf = node_mat(name)
        c = mixc(nt, spotty(nt, 7.0, .4, .62, 2.0), _c(a), _c(b)); c = mixc(nt, _m(nt, 'MULTIPLY', spotty(nt, 55.0, .55, .68), .6), c, _c((66, 42, 24)))
        finish_skin(nt, bsdf, c, .85, fine(nt, 90.0), 3.0); mats.append(m)
    t.pack = 'AABB'
    ob = t.done("SM_PitCover", mats, angle=40)
    fit(ob, (-1.694, -1.763, .023), (1.703, 1.765, .178))
    return "PitCover", ob, "Props/SM_PitCover.fbx", 2048, .2, .6


# ---------------------------------------------------------------- mud bank (its UVs are a tiling square)

def mud_bank(export):
    def arr(kind, sfx):
        im = _photo_image(kind, sfx, sfx == "C"); return _pixels(im).copy(), im.size[0]
    c, n = arr("clay", "C"); nm, _ = arr("clay", "N")
    lum = c[..., :3].mean(-1, keepdims=True); ratio = lum / lum.mean()
    damp = np.roll(lum, (n // 3, n // 5), (0, 1)) / lum.mean()                                    # broad darker, wetter patches
    for _ in range(4):
        for ax in (0, 1): damp = sum(np.roll(damp, s, ax) for s in range(-24, 25, 4)) / 13
    d = np.clip((1.0 - damp) * 9 + .35, 0, 1)
    base = np.array((86, 64, 45), np.float32) / 255
    out = np.ones((n, n, 4), np.float32)
    out[..., :3] = np.clip(base * np.clip(ratio, .4, 1.9) ** .9 * (1 - .32 * d), 0, 1)
    out[..., 3] = (.14 + .22 * d)[..., 0]                                                         # smoothness: just damp
    images = []
    for suffix, a, alpha in (("BaseColor", out, True), ("Normal", nm, False)):
        im = bpy.data.images.new("T_Mud_" + suffix, n, n, alpha=alpha)
        if suffix == "Normal": im.colorspace_settings.name = 'Non-Color'
        im.pixels.foreach_set(a.ravel()); im.update()
        if n != 1024: im.scale(1024, 1024)
        if export: save_png(im, im.name)
        im.alpha_mode = 'CHANNEL_PACKED'                                                       # alpha is smoothness, not see-through
        images.append(im)
    ob = load("Props/SM_MudBank.fbx", "LOD0")
    m, nt, bsdf = node_mat("H4_MudShow"); tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = images[0]
    nt.links.new(tx.outputs[0], inp(bsdf, 'Base Color')); inp(bsdf, 'Roughness').default_value = .7
    ob.data.materials.clear(); ob.data.materials.append(m)
    return "Mud", ob


SKINS = {"hearth": skin_hearth, "cairn": skin_cairn, "meteorite": skin_meteorite, "amulet": skin_amulet, "figurine": skin_figurine}
BUILDS = {"pyrite": make_pyrite, "deadwood": make_deadwood, "pit_cover": make_pit_cover}

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]; opt = json.loads(argv[-1]) if argv[-1][0] == "{" else {}
    export = argv[0] == "export"
    for key in [a for a in argv[1:] if a[0] != "{"]:
        reset_scene(); second = None
        if key in SKINS: name, ob = skin(key, export)
        elif key == "meat": name, ob, second = meat(export)
        elif key == "mud_bank": name, ob = mud_bank(export)
        else:
            name, ob, fbx, size, shine, ao = BUILDS[key]()
            if export:
                bake_set(ob, None, name, size=size, ao=True, rough=True, ao_strength=ao, max_smooth=shine); strip(ob)
                if key == "deadwood":
                    lod = ob.copy(); lod.data = ob.data.copy(); link(lod); lod.name = "SM_Deadwood_LOD1"; lod.data.name = lod.name
                    select_only(lod); md = lod.modifiers.new("d", 'DECIMATE'); md.ratio = .18; bpy.ops.object.modifier_apply(modifier="d")
                    export_fbx([ob, lod], fbx); lod.hide_render = True; print("LOD1", tris(lod))
                else: export_fbx([ob], fbx)
        co = [v.co for v in ob.data.vertices]
        print("DONE", name, ob.name, tris(ob), [round(min(p[i] for p in co), 3) for i in range(3)], [round(max(p[i] for p in co), 3) for i in range(3)])
        for o in [x for x in bpy.context.scene.objects if x.type == 'MESH' and x != ob]: o.hide_render = True
        if "turn" in opt: ob.data.transform(Matrix.Rotation(math.radians(opt["turn"]), 4, "Z")); ob.data.update()
        _shot(ob, "hm_%s.jpg" % key, opt)
        if second:
            ob.hide_render = True; second.hide_render = False; second.hide_set(False); _shot(second, "hm_%s2.jpg" % key, opt)
