"""Ember carrier (#96) and what it is made of, like the Iceman's:
- SM_Item_BirchBark: a curled strip of white birch bark with dark lenticel dashes.
- SM_Item_TinderFungus: a hoof-shaped tinder fungus (Fomes fomentarius) cut from a birch trunk.
- SM_Item_EmberCarrier: a birch-bark cylinder sewn up the side with a fitted bark lid; the ember smoulders
  in fungus inside. Upright along Blender Z (Unity Y). Origin at the bottom centre."""
import bpy, bmesh, math, random
from mathutils import Vector


def birch_bark_material(name, inner=False):
    """White papery bark, thin dark lenticel dashes running round the trunk (along X/Y, short in Z),
    grey patches and torn curls; the inside face is warm tan."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    if inner:
        n = noise3(nt, ocoords(nt, (40.0, 40.0, 6.0)), 1.0, 4.0)
        col = ramp(nt, n.outputs['Fac'], [(0.3, (0.36, 0.22, 0.12)), (0.7, (0.5, 0.33, 0.19))])
        finish(nt, bsdf, col, 0.8, n.outputs['Fac'], 0.2, 0.0006)
        return m
    base = noise3(nt, v, 18.0, 4.0)
    white = ramp(nt, base.outputs['Fac'], [(0.35, (0.62, 0.6, 0.55)), (0.65, (0.8, 0.78, 0.73))])
    # lenticels: long in the round direction, very short up the trunk
    le = noise3(nt, ocoords(nt, (14.0, 14.0, 260.0)), 1.0, 2.0, 0.5)
    dash = mrange(nt, le.outputs['Fac'], 0.62, 0.68, smooth=True)
    col = mixc(nt, _m(nt, 'MULTIPLY', dash, 0.9), white, (0.08, 0.07, 0.06))
    gr = noise3(nt, v, 6.0, 3.0)
    grey = mrange(nt, gr.outputs['Fac'], 0.6, 0.7, smooth=True)
    col = mixc(nt, _m(nt, 'MULTIPLY', grey, 0.5), col, (0.36, 0.35, 0.32))
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', dash, -0.5), _m(nt, 'MULTIPLY', base.outputs['Fac'], 0.2))
    finish(nt, bsdf, col, 0.7, h, 0.4, 0.0008)
    return m


def fungus_material(name):
    """Hard grey crust in growth bands (dark brown-grey to pale grey), a light brown rim and pore underside."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    w = wave(nt, v, 22.0, 'BANDS', 'Z', distortion=3.0, detail=3.0)
    bands = ramp(nt, w.outputs['Fac'], [(0.2, (0.26, 0.23, 0.2)), (0.6, (0.38, 0.36, 0.33)), (0.9, (0.48, 0.46, 0.43))])
    z = axis(nt, v, 2)
    under = mrange(nt, z, 0.006, 0.0, smooth=True)  # flat underside: pale brown pores
    pores = vor3(nt, v, 900.0)
    pcol = ramp(nt, pores.outputs['Distance'], [(0.1, (0.24, 0.17, 0.11)), (0.5, (0.46, 0.36, 0.25))])
    col = mixc(nt, under, bands, pcol)
    n = noise3(nt, v, 40.0, 4.0)
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', w.outputs['Fac'], 0.25), _m(nt, 'MULTIPLY', n.outputs['Fac'], 0.3))
    finish(nt, bsdf, col, 0.9, h, 0.5, 0.001)
    return m


def item_birch_bark(seed=31):
    """A torn strip ~22 x 9 cm, curled into a loose roll, 2 mm thick; white outside, tan inside."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    nu, nv = 20, 6
    L, W, t = 0.22, 0.09, 0.002
    grid_o, grid_i = [], []
    for i in range(nu + 1):
        u = i / nu
        ang = u * 1.1 * math.pi  # curls tighter towards one end
        r = 0.035 * (1.0 - 0.45 * u)
        ro, ri = [], []
        for j in range(nv + 1):
            x = (j / nv - 0.5) * W * (1.0 + 0.08 * math.sin(u * 9 + seed))
            # ragged torn edge at the ends
            jag = rnd.uniform(-0.004, 0.004) if j in (0, nv) else 0.0
            c, s = math.cos(ang), math.sin(ang)
            o = Vector((x + jag, s * r, (1 - c) * r))
            nrm = Vector((0.0, -s, c))
            ro.append(bm.verts.new(o + nrm * t))
            ri.append(bm.verts.new(o))
        grid_o.append(ro); grid_i.append(ri)
    for i in range(nu):
        for j in range(nv):
            bm.faces.new((grid_o[i][j], grid_o[i + 1][j], grid_o[i + 1][j + 1], grid_o[i][j + 1])).material_index = 1
            bm.faces.new((grid_i[i][j + 1], grid_i[i + 1][j + 1], grid_i[i + 1][j], grid_i[i][j])).material_index = 0
    for i in range(nu):  # side edges
        for j in (0, nv):
            bm.faces.new((grid_i[i][j], grid_i[i + 1][j], grid_o[i + 1][j], grid_o[i][j]))
    for i in (0, nu):
        for j in range(nv):
            bm.faces.new((grid_o[i][j], grid_o[i][j + 1], grid_i[i][j + 1], grid_i[i][j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_BirchBark", bm, [birch_bark_material("SRC_BirchBark"), birch_bark_material("SRC_BirchBarkInner", True)])
    _bake_item("Item_BirchBark", ob, 512, max_smooth=0.2)
    return ob


def item_tinder_fungus(seed=32):
    """Hoof shape ~14 cm wide, 10 cm deep, 8 cm tall; flat back where it grew on the trunk, flat pore underside."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=16, radius=1.0)
    for vt in bm.verts:
        x, y, z = vt.co
        y = max(y, -0.15)          # flat back (Y-)
        z = max(z, -0.25)          # flat underside
        bulge = 1.0 + 0.035 * math.sin(z * 9.0) + rnd.uniform(-0.01, 0.01)  # growth ridges
        vt.co = Vector((x * 0.07 * bulge, (y + 0.15) * 0.085 * bulge, (z + 0.25) * 0.065))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
    ob = _new("SM_Item_TinderFungus", bm, [fungus_material("SRC_TinderFungus")])
    _bake_item("Item_TinderFungus", ob, 512, max_smooth=0.15)
    return ob


def item_ember_carrier(seed=33):
    """Birch-bark tube 13 cm tall, 4.5 cm radius, a bark base, a lid that fits over the top and a row of
    rope stitches up the seam."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    seg, H, R, t = 32, 0.13, 0.045, 0.003

    def tube(r0, z0, z1, rings, mat_out, mat_in, cap_bottom):
        outer, inner = [], []
        for k in range(rings + 1):
            z = z0 + (z1 - z0) * k / rings
            ro, ri = [], []
            for i in range(seg):
                a = 2 * math.pi * i / seg
                wob = 1.0 + 0.015 * math.sin(a * 3 + k + seed)
                ro.append(bm.verts.new((math.cos(a) * (r0 + t) * wob, math.sin(a) * (r0 + t) * wob, z)))
                ri.append(bm.verts.new((math.cos(a) * r0 * wob, math.sin(a) * r0 * wob, z)))
            outer.append(ro); inner.append(ri)
        for k in range(rings):
            for i in range(seg):
                j = (i + 1) % seg
                bm.faces.new((outer[k][i], outer[k][j], outer[k + 1][j], outer[k + 1][i])).material_index = mat_out
                bm.faces.new((inner[k][j], inner[k][i], inner[k + 1][i], inner[k + 1][j])).material_index = mat_in
        top = rings if not cap_bottom else 0
        rim = rings if cap_bottom else 0
        for i in range(seg):  # rim between outer and inner
            j = (i + 1) % seg
            bm.faces.new((outer[rim][j], outer[rim][i], inner[rim][i], inner[rim][j])
                         if rim == rings else (outer[rim][i], outer[rim][j], inner[rim][j], inner[rim][i])).material_index = mat_out
        _cap(bm, outer[top], Vector((0, 0, z0 if cap_bottom else z1)), mat_out)
        return outer

    tube(R, 0.0, H, 6, 0, 1, True)              # body, closed at the bottom
    tube(R + t + 0.0005, H - 0.03, H + 0.004, 2, 0, 1, False)  # lid sleeve, closed at the top
    # stitches up the seam (rope material): small loops over the body's side
    layer = bm.verts.layers.float_vector.new("rope")
    stitch_faces = []
    for k in range(7):
        z = 0.012 + k * 0.012
        a0 = -0.07
        pts = [Vector((math.cos(a0 + d) * (R + t + 0.0012), math.sin(a0 + d) * (R + t + 0.0012), z + 0.004 * d / 0.14))
               for d in (0.0, 0.07, 0.14)]
        stitch_faces += _rope_tube(bm, layer, pts, 0.0012, 5, rnd, offset=k)
    for f in stitch_faces:
        f.material_index = 2
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_EmberCarrier", bm, [birch_bark_material("SRC_BirchBark"), birch_bark_material("SRC_BirchBarkInner", True),
                                          rope_material("SRC_Rope")])
    data = ob.data.attributes["rope"].data
    for item in data:
        if item.vector.length < 1e-6:
            item.vector = (1.0, 0.0, 0.5)
    _bake_item("Item_EmberCarrier", ob, 512, max_smooth=0.2)
    return ob


ITEMS.update({"birch_bark": item_birch_bark, "tinder_fungus": item_tinder_fungus, "ember_carrier": item_ember_carrier})

print("le_ember loaded")
