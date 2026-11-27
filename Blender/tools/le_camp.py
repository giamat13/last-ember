"""Campfire: a ring of soot-blackened river stones around a bed of ash, a burnt-down teepee of branches charred to
crocodile-skin charcoal at the middle, twigs and charcoal bits in the ash, and a separate mound of embers whose
glowing cracks are baked to an emission map (the game scales its glow with the fire's strength).

Needs le_blend, le_plants, le_props and le_items loaded first (le_all.py does that).
Origin = middle of the fire on the ground, Z up. -> Props/SM_Campfire.fbx with SM_Campfire and SM_Campfire_Embers.
"""
import bpy, bmesh, math, random
from mathutils import Vector, Matrix, noise

PIT_R = 0.5          # radius of the stone ring (stone centres)
ASH_R = 0.53         # ground disc radius: its edge hides under the stones


# ================================================================= node helpers

def radial(nt, vec):
    """Distance from the fire's vertical axis (object space)."""
    m = nt.nodes.new('ShaderNodeVectorMath'); m.operation = 'MULTIPLY'
    nt.links.new(vec, m.inputs[0]); m.inputs[1].default_value = (1.0, 1.0, 0.0)
    ln = nt.nodes.new('ShaderNodeVectorMath'); ln.operation = 'LENGTH'
    nt.links.new(m.outputs[0], ln.inputs[0])
    return ln.outputs['Value']


def polar(nt, vec, scale):
    """(distance from the axis, angle x 0.3 m, height), scaled: the branches lie roughly radially, so noise
    stretched along the first axis runs along their length (bark fissures, wood grain)."""
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(vec, sep.inputs[0])
    ang = _m(nt, 'MULTIPLY', _m(nt, 'ARCTAN2', sep.outputs[1], sep.outputs[0]), 0.3)
    cb = nt.nodes.new('ShaderNodeCombineXYZ')
    nt.links.new(radial(nt, vec), cb.inputs[0])
    nt.links.new(ang, cb.inputs[1])
    nt.links.new(sep.outputs[2], cb.inputs[2])
    mp = nt.nodes.new('ShaderNodeMapping')
    mp.inputs['Scale'].default_value = scale
    nt.links.new(cb.outputs[0], mp.inputs['Vector'])
    return mp.outputs['Vector']


def normal_z(nt):
    g = nt.nodes.new('ShaderNodeNewGeometry')
    return axis(nt, g.outputs['Normal'], 2)


def wobble(nt, val, vec, scale, amount):
    """val + (noise - 0.5) * amount: ragged borders instead of perfect circles."""
    n = noise3(nt, vec, scale, 4.0)
    return _m(nt, 'ADD', val, _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', n.outputs['Fac'], 0.5), amount))


def ground_z(r):
    """Height of the ash bed above the ground: a shallow hollow with a low heap of ash in the middle.
    It stays above z = 0 so the terrain does not cover it; only its rim dips under the stones."""
    return 0.012 - 0.006 * (1.0 - (r / ASH_R) ** 2) + 0.02 * math.exp(-(r / 0.15) ** 2)


# ================================================================= materials

def pit_stone_material(name):
    """Fire-ring stones: grey sandstone cobbles, black soot on the faces toward the fire and low down,
    a dusting of pale ash on their tops."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    big = noise3(nt, v, 5.0, 6.0)
    col = ramp(nt, big.outputs['Fac'], [(0.3, (0.055, 0.053, 0.05)), (0.5, (0.095, 0.092, 0.086)), (0.7, (0.14, 0.134, 0.124))])
    tint = noise3(nt, v, 2.2, 2.0)
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, tint.outputs['Fac'], 0.4, 0.62), 0.75), col, (0.11, 0.085, 0.06))
    t2 = noise3(nt, ocoords(nt, offset=(3.0, 1.0, 0.0)), 2.5, 2.0)
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, t2.outputs['Fac'], 0.55, 0.68), 0.6), col, (0.045, 0.047, 0.05))
    gr = vor3(nt, v, 300.0)
    g = bw(nt, gr.outputs['Color'])
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, g, 0.12, 0.06), 0.6), col, (0.07, 0.068, 0.064))
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, g, 0.9, 0.96), 0.5), col, (0.36, 0.35, 0.33))
    vein = ridge(nt, noise3(nt, v, 2.5, 2.0).outputs['Fac'], 0.006)
    col = mixc(nt, _m(nt, 'MULTIPLY', vein, 0.35), col, (0.3, 0.29, 0.27))
    # soot: the side facing the fire, strongest low down
    rr = wobble(nt, radial(nt, v), v, 9.0, 0.12)
    z = axis(nt, v, 2)
    soot = _m(nt, 'MULTIPLY', mrange(nt, rr, 0.47, 0.6, 1.0, 0.0, smooth=True), mrange(nt, z, 0.0, 0.16, 1.0, 0.75))
    sn = noise3(nt, v, 40.0, 3.0)
    soot = _m(nt, 'MULTIPLY', soot, mrange(nt, sn.outputs['Fac'], 0.3, 0.55, 0.75, 1.0))
    col = mixc(nt, soot, col, (0.012, 0.011, 0.01))
    # pale ash dust settled on the tops
    dn = noise3(nt, v, 14.0, 3.0)
    dust = _m(nt, 'MULTIPLY', mrange(nt, normal_z(nt), 0.55, 0.95), mrange(nt, dn.outputs['Fac'], 0.45, 0.62))
    col = mixc(nt, _m(nt, 'MULTIPLY', dust, 0.55), col, (0.27, 0.26, 0.25))
    rough = _m(nt, 'ADD', 0.68, _m(nt, 'MULTIPLY', _m(nt, 'ADD', soot, dust), 0.12))
    fine = noise3(nt, v, 160.0, 2.0)
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', fine.outputs['Fac'], 0.25), _m(nt, 'MULTIPLY', g, 0.06))
    finish(nt, bsdf, col, rough, h, 0.35, 0.002)
    return m


def charred_wood_material(name):
    """Branches burnt from the middle out: bark on the outer ends, scorched black toward the fire, then
    silvery charcoal split into crocodile-skin blocks, with a skin of white ash at the very centre."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    rr = wobble(nt, radial(nt, v), v, 6.0, 0.1)
    burn = mrange(nt, rr, 0.12, 0.23, 1.0, 0.0, smooth=True)
    scorch = mrange(nt, rr, 0.19, 0.3, 1.0, 0.0, smooth=True)
    tip = mrange(nt, rr, 0.03, 0.1, 1.0, 0.0, smooth=True)
    # bark
    # pine bark: long reddish-brown plates split by dark fissures running along the branch
    pv = polar(nt, v, (6.0, 70.0, 70.0))
    bk = noise3(nt, pv, 1.0, 5.0, 0.6)
    bcol = ramp(nt, bk.outputs['Fac'], [(0.3, (0.07, 0.04, 0.022)), (0.6, (0.12, 0.07, 0.04)), (0.8, (0.17, 0.105, 0.06))])
    fis = noise3(nt, pv, 0.6, 3.0, 0.5)
    bcr = _m(nt, 'MAXIMUM', ridge(nt, fis.outputs['Fac'], 0.05),
             ridge(nt, noise3(nt, polar(nt, v, (3.0, 40.0, 40.0)), 1.0, 2.0).outputs['Fac'], 0.03))
    bcol = mixc(nt, _m(nt, 'MULTIPLY', bcr, 0.9), bcol, (0.016, 0.011, 0.008))
    flake = mrange(nt, noise3(nt, v, 18.0, 3.0).outputs['Fac'], 0.6, 0.66, smooth=True)
    bcol = mixc(nt, _m(nt, 'MULTIPLY', flake, 0.7), bcol, (0.22, 0.12, 0.06))
    lich = mrange(nt, noise3(nt, v, 12.0, 5.0, 0.6).outputs['Fac'], 0.62, 0.68, smooth=True)
    bcol = mixc(nt, _m(nt, 'MULTIPLY', lich, 0.6), bcol, (0.2, 0.21, 0.17))
    bcol = mixc(nt, _m(nt, 'MULTIPLY', scorch, 0.85), bcol, (0.018, 0.014, 0.011))
    # charcoal
    cv = vor3(nt, v, 55.0, 'DISTANCE_TO_EDGE')
    crack = mrange(nt, cv.outputs['Distance'], 0.0, 0.05, 1.0, 0.0, smooth=True)
    cn = noise3(nt, v, 120.0, 3.0)
    ccol = ramp(nt, cn.outputs['Fac'], [(0.3, (0.012, 0.011, 0.011)), (0.7, (0.04, 0.038, 0.037))])
    ccol = mixc(nt, crack, ccol, (0.003, 0.003, 0.003))
    col = mixc(nt, burn, bcol, ccol)
    an = noise3(nt, v, 60.0, 4.0)
    acol = ramp(nt, an.outputs['Fac'], [(0.35, (0.18, 0.175, 0.17)), (0.65, (0.36, 0.35, 0.34))])
    ash = _m(nt, 'MULTIPLY', tip, mrange(nt, noise3(nt, v, 25.0, 3.0).outputs['Fac'], 0.35, 0.55))
    col = mixc(nt, ash, col, acol)
    rough = _m(nt, 'ADD', mrange(nt, burn, 0.0, 1.0, 0.82, 0.5), _m(nt, 'MULTIPLY', ash, 0.4))
    h = _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', 1.0, crack), burn)
    h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', bk.outputs['Fac'], _m(nt, 'MULTIPLY', bcr, 0.6)),
                                              _m(nt, 'SUBTRACT', 1.0, burn)))
    finish(nt, bsdf, col, rough, h, 0.6, 0.003)
    return m


def ash_material(name):
    """The fire bed: pale grey ash heaped in the middle with charcoal flecks, a black scorched band,
    and burnt soil going under the stones."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    rr = wobble(nt, radial(nt, v), v, 4.0, 0.14)
    a = noise3(nt, v, 30.0, 5.0, 0.6)
    ash = ramp(nt, a.outputs['Fac'], [(0.3, (0.13, 0.125, 0.12)), (0.55, (0.25, 0.24, 0.23)), (0.8, (0.35, 0.34, 0.33))])
    soil = ramp(nt, noise3(nt, v, 20.0, 4.0).outputs['Fac'], [(0.3, (0.03, 0.023, 0.017)), (0.7, (0.065, 0.048, 0.033))])
    col = mixc(nt, mrange(nt, rr, 0.2, 0.36, smooth=True), ash, (0.024, 0.021, 0.019))
    col = mixc(nt, mrange(nt, rr, 0.4, 0.52, smooth=True), col, soil)
    fl = vor3(nt, v, 90.0)
    fleck = mrange(nt, bw(nt, fl.outputs['Color']), 0.86, 0.9)
    col = mixc(nt, _m(nt, 'MULTIPLY', fleck, 0.9), col, (0.01, 0.009, 0.009))
    wh = mrange(nt, bw(nt, fl.outputs['Color']), 0.06, 0.02)
    col = mixc(nt, _m(nt, 'MULTIPLY', _m(nt, 'MULTIPLY', wh, mrange(nt, rr, 0.3, 0.15)), 0.7), col, (0.5, 0.49, 0.47))
    rough = 0.92
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', a.outputs['Fac'], 0.5), _m(nt, 'MULTIPLY', fleck, 0.3))
    finish(nt, bsdf, col, rough, h, 0.5, 0.004)
    return m


def ember_material(name):
    """Embers: charcoal lumps under a patchy grey ash skin, glowing along their cracks and wherever the ash has
    fallen off; hotter (yellower) in the middle. The glow goes to Emission (baked to a map)."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    rr = wobble(nt, radial(nt, v), v, 12.0, 0.05)
    heat = mrange(nt, rr, 0.04, 0.2, 1.0, 0.3, smooth=True)
    cv = vor3(nt, v, 80.0, 'DISTANCE_TO_EDGE')
    crack = mrange(nt, cv.outputs['Distance'], 0.0, 0.035, 1.0, 0.0, smooth=True)
    cn = noise3(nt, v, 120.0, 3.0)
    ccol = ramp(nt, cn.outputs['Fac'], [(0.3, (0.012, 0.011, 0.011)), (0.7, (0.03, 0.028, 0.027))])
    skin = mrange(nt, noise3(nt, v, 30.0, 4.0).outputs['Fac'], 0.42, 0.56, smooth=True)
    col = mixc(nt, skin, ccol, (0.2, 0.195, 0.19))
    col = mixc(nt, _m(nt, 'MULTIPLY', crack, 0.8), col, (0.006, 0.005, 0.005))
    glow = _m(nt, 'ADD', _m(nt, 'MULTIPLY', crack, _m(nt, 'SUBTRACT', 1.0, _m(nt, 'MULTIPLY', skin, 0.85))),
              _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', 1.0, skin), 0.1), clamp=True)
    glow = _m(nt, 'MULTIPLY', glow, heat)
    gcol = mixc(nt, heat, (1.0, 0.55, 0.35), (1.0, 0.9, 0.7))
    emis = mixc(nt, glow, (0.0, 0.0, 0.0), gcol)
    nt.links.new(emis, inp(bsdf, 'Emission Color', 'Emission'))
    try:
        inp(bsdf, 'Emission Strength').default_value = 1.0
    except KeyError:
        pass
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', _m(nt, 'SUBTRACT', 1.0, crack), 0.6), _m(nt, 'MULTIPLY', skin, 0.2))
    finish(nt, bsdf, col, 0.75, h, 0.6, 0.002)
    return m


# ================================================================= meshes

def ash_bed(seed, rings=14, seg=56):
    bm = bmesh.new()
    off = Vector((seed * 1.3, seed * 0.7, 0.0))
    c = bm.verts.new((0.0, 0.0, ground_z(0.0)))
    prev = None
    for k in range(1, rings + 1):
        r = ASH_R * (k / rings) ** 1.2
        ring = []
        for j in range(seg):
            a = math.tau * j / seg
            p = Vector((math.cos(a) * r, math.sin(a) * r, 0.0))
            z = ground_z(r) + noise.noise(p * 9.0 + off) * 0.004 + noise.noise(p * 30.0 + off) * 0.0015
            if k == rings:
                z = -0.006
            ring.append(bm.verts.new((p.x, p.y, z)))
        for j in range(seg):
            jn = (j + 1) % seg
            bm.faces.new((c, ring[j], ring[jn]) if prev is None else (prev[j], ring[j], ring[jn], prev[jn]))
        prev = ring
    return bm


def ring_stones(seed, n=13):
    rnd = random.Random(seed)
    out = []
    for i in range(n):
        az = math.tau * (i + rnd.uniform(-0.15, 0.15)) / n
        sx = rnd.uniform(0.085, 0.12)        # along the ring
        sy = rnd.uniform(0.06, 0.085)        # across
        sz = rnd.uniform(0.05, 0.08)
        bm = cobble((sx, sy, sz), seed * 31 + i, subdiv=4)
        rot = Matrix.Rotation(az + math.pi / 2 + rnd.uniform(-0.25, 0.25), 4, 'Z') @ \
            Matrix.Rotation(rnd.uniform(-0.12, 0.12), 4, 'X') @ Matrix.Rotation(rnd.uniform(-0.12, 0.12), 4, 'Y')
        r = PIT_R + rnd.uniform(-0.025, 0.025)
        loc = Matrix.Translation((math.cos(az) * r, math.sin(az) * r, sz * 0.32))
        bmesh.ops.transform(bm, matrix=loc @ rot, verts=bm.verts)
        out.append(bm)
    return out


def _log_path(a, b, bend, n, rnd):
    side = (b - a).cross(Vector((0.0, 0.0, 1.0)))
    side = side.normalized() if side.length > 1e-6 else Vector((1.0, 0.0, 0.0))
    pts = []
    for k in range(n):
        f = k / (n - 1)
        pts.append(a.lerp(b, f) + side * (math.sin(f * math.pi) * bend + rnd.uniform(-0.004, 0.004)))
    return pts


def charred_logs(seed):
    """A burnt-down teepee: five branches lying in from the ring, burnt ends leaning together in the middle;
    one branch fallen across; twigs and charcoal bits in the ash."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    for i in range(5):
        az = math.tau * (i + rnd.uniform(-0.12, 0.12)) / 5
        r0 = rnd.uniform(0.022, 0.05)
        ro = rnd.uniform(0.33, 0.4)
        a = Vector((math.cos(az) * ro, math.sin(az) * ro, ground_z(ro) + r0 * 0.9))
        ai = az + rnd.uniform(-0.5, 0.5)
        ri = rnd.uniform(0.03, 0.07)
        b = Vector((math.cos(ai) * ri, math.sin(ai) * ri, rnd.uniform(0.13, 0.21)))
        pts = _log_path(a, b, rnd.uniform(-0.03, 0.03), 8, rnd)
        radii = [r0 * (1.0 - 0.75 * max(0.0, (k / 7 - 0.35) / 0.65) ** 1.2) for k in range(8)]
        emit_log(bm, uvl, pts, radii, 9, 0, rnd, caps=(True, True))
    # one branch fallen across the bed, burnt through in the middle (two pieces)
    az = rnd.uniform(0, math.tau)
    d = Vector((math.cos(az), math.sin(az), 0.0))
    r0 = 0.032
    for sgn in (-1, 1):
        a = d * (0.36 * sgn)
        b = d * (0.06 * sgn) + d.cross(Vector((0, 0, 1))) * 0.03
        a.z = ground_z(0.36) + r0 * 0.9
        b.z = ground_z(0.06) + r0 * 0.5
        pts = _log_path(a, b, 0.01, 6, rnd)
        emit_log(bm, uvl, pts, [r0 * (1.0 - 0.5 * (k / 5) ** 2) for k in range(6)], 8, 0, rnd, caps=(True, True))
    # twigs
    for _ in range(9):
        r = rnd.uniform(0.12, 0.38)
        az = rnd.uniform(0, math.tau)
        c = Vector((math.cos(az) * r, math.sin(az) * r, 0.0))
        tw = rnd.uniform(0, math.tau)
        L = rnd.uniform(0.08, 0.18)
        t = Vector((math.cos(tw), math.sin(tw), 0.0))
        rr = rnd.uniform(0.005, 0.009)
        pts = [c + t * (L * (k / 3 - 0.5)) for k in range(4)]
        for p in pts:
            p.z = ground_z(p.length) + rr * 0.8
        emit_log(bm, uvl, pts, [rr, rr * 0.9, rr * 0.8, rr * 0.6], 5, 0, rnd, caps=(True, True))
    # charcoal bits
    for i in range(12):
        r = rnd.uniform(0.1, 0.36)
        az = rnd.uniform(0, math.tau)
        s = rnd.uniform(0.012, 0.026)
        cb = cobble((s, s * rnd.uniform(0.6, 0.9), s * 0.55), seed * 7 + i, subdiv=2)
        bmesh.ops.transform(cb, matrix=Matrix.Translation((math.cos(az) * r, math.sin(az) * r, ground_z(r) + s * 0.2)) @
                            Matrix.Rotation(rnd.uniform(0, math.tau), 4, 'Z'), verts=cb.verts)
        me = bpy.data.meshes.new("_tmp_cb")
        cb.to_mesh(me)
        cb.free()
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    return bm


def ember_mound(seed, n=34):
    rnd = random.Random(seed)
    placed = []
    tries = 0
    while len(placed) < n and tries < 3000:
        tries += 1
        s = rnd.uniform(0.014, 0.034)
        r = 0.21 * math.sqrt(rnd.random())
        az = rnd.uniform(0, math.tau)
        c = Vector((math.cos(az) * r, math.sin(az) * r, 0.0))
        if all((c - q).length > (s + sq) * 0.7 for q, sq in placed):
            placed.append((c, s))
    bm = bmesh.new()
    for i, (c, s) in enumerate(placed):
        sz = s * rnd.uniform(0.45, 0.7)
        cb = cobble((s, s * rnd.uniform(0.55, 0.9), sz), seed * 13 + i, subdiv=2)
        for vt in cb.verts:                              # chip it: charcoal breaks into blocky facets
            vt.co.z = max(vt.co.z, -sz * 0.35)
            vt.co.x = max(min(vt.co.x, s * 0.8), -s * 0.85)
        m = Matrix.Translation((c.x, c.y, ground_z(c.length) + sz * 0.25)) @ Matrix.Rotation(rnd.uniform(0, math.tau), 4, 'Z')
        bmesh.ops.transform(cb, matrix=m, verts=cb.verts)
        me = bpy.data.meshes.new("_tmp_em")
        cb.to_mesh(me)
        cb.free()
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    return bm


# ================================================================= build

def _obj(name, bm, mat, smooth=True):
    _clear(name)
    ob = mesh_object(name, bm, collection("Props"))
    ob.data.materials.append(mat)
    if smooth:
        shade_smooth(ob)
    return ob


def ember_glow_preview(ob, emis_img, strength=6.0):
    """Blender preview only: feed the baked emission map back into the baked material."""
    m = ob.data.materials[0]
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = emis_img
    mul = mixc(nt, 1.0, t.outputs['Color'], (1.0, 0.35, 0.08), 'MULTIPLY')
    nt.links.new(mul, inp(bsdf, 'Emission Color', 'Emission'))
    inp(bsdf, 'Emission Strength').default_value = strength


def build_campfire(seed=21, size=2048):
    """-> Props/SM_Campfire.fbx (SM_Campfire, SM_Campfire_Embers). Returns triangle counts and size."""
    _clear("SM_Campfire")
    _clear("tmp_")
    m_stone = pit_stone_material("SRC_PitStone")
    m_wood = charred_wood_material("SRC_CharredWood")
    m_ash = ash_material("SRC_Ash")
    m_ember = ember_material("SRC_Embers")
    parts = [_obj("tmp_ash", ash_bed(seed), m_ash)]
    for i, sb in enumerate(ring_stones(seed)):
        ob = _obj("tmp_stone_%d" % i, sb, m_stone)
        decimate(ob, 0.4)
        parts.append(ob)
    parts.append(_obj("tmp_logs", charred_logs(seed), m_wood))
    select_only(*parts)
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    pit = parts[0]
    pit.name = pit.data.name = "SM_Campfire"
    shade_smooth(pit)
    smart_uv(pit, angle=55, margin=0.004)
    bake_set(pit, None, "Campfire", size=size, ao=True, rough=True, ao_strength=0.75, max_smooth=0.4)

    emb = _obj("SM_Campfire_Embers", ember_mound(seed), m_ember, smooth=False)
    select_only(emb)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35), keep_sharp_edges=False)
    smart_uv(emb, angle=55, margin=0.006)
    emis = new_image("T_Campfire_Embers_Emission", 512)
    bake(emb, None, 'EMIT', emis)
    save_png(emis, emis.name)
    bake_set(emb, None, "Campfire_Embers", size=512, ao=True, rough=True, ao_strength=0.5, max_smooth=0.35)
    export_fbx([pit, emb], "Props/SM_Campfire.fbx")
    ember_glow_preview(emb, emis)
    return {"tris": (tris(pit), tris(emb)), "size": tuple(round(d, 2) for d in pit.dimensions)}


print("le_camp loaded")
