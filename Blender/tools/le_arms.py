"""First-person arms: a weathered hunter's hand and forearm, a smoked-hide sleeve sewn with sinew and a wolf-fur
cuff at the wrist. Loaded by le_all.py (needs le_blend / le_plants / le_items helpers).

Built for the Unity camera rig (see PrototypeBuilder: RightArm / LeftArm). Points below are written in UNITY local
space (palm centre at the origin, fingers toward +Z, back of the hand up +Y, right thumb toward -X) and turned into
Blender space with U2B: Blender (x, y, z) = (-xu, -zu, yu), which the FBX export (forward -Z, up Y) maps back.

High-poly: bone chains with a Skin modifier, voxel-remeshed into one surface (metacarpals overlap into a palm
with tendons on the back), smoothed, nails added. Low-poly: decimated copy. Colour/roughness are baked from
object-space procedural materials on the low mesh, the normal map from the high mesh. One 2K set for both arms
(the left arm is the mirrored right one)."""
import math
import bmesh
import bpy
from mathutils import Vector


def U2B(p):
    return Vector((-p[0], -p[2], p[1]))


# ------------------------------------------------------------------ materials

def skin_material(name):
    """Sun- and wind-darkened skin: warm brown with redder patches, freckles, grime that collects in patches,
    fine creases across the fingers and pores in the bump."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    big = noise3(nt, v, 25.0, 4.0)
    col = ramp(nt, big.outputs['Fac'], [(0.3, (0.27, 0.15, 0.1)), (0.55, (0.37, 0.22, 0.15)), (0.8, (0.44, 0.28, 0.19))])
    red = noise3(nt, v, 60.0, 3.0)
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, red.outputs['Fac'], 0.5, 0.7), 0.35), col, (0.42, 0.15, 0.11))
    fr = vor3(nt, v, 700.0)
    fm = mrange(nt, fr.outputs['Distance'], 0.12, 0.04)
    col = mixc(nt, _m(nt, 'MULTIPLY', fm, 0.22), col, (0.16, 0.08, 0.05))
    dirt = noise3(nt, v, 14.0, 5.0, 0.6)
    dm = mrange(nt, dirt.outputs['Fac'], 0.55, 0.7, smooth=True)
    col = mixc(nt, _m(nt, 'MULTIPLY', dm, 0.45), col, (0.11, 0.08, 0.055))
    # creases run across the fingers: fingers lie along Blender Y
    crease = noise3(nt, ocoords(nt, (70.0, 1100.0, 70.0)), 1.0, 3.0, 0.6)
    cr = ridge(nt, crease.outputs['Fac'], 0.04)
    col = mixc(nt, _m(nt, 'MULTIPLY', cr, 0.3), col, (0.15, 0.085, 0.055))
    pore = noise3(nt, v, 1400.0, 2.0)
    rough = mrange(nt, dm, 0.0, 1.0, 0.55, 0.8)
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', pore.outputs['Fac'], 0.4), _m(nt, 'MULTIPLY', cr, -0.8))
    finish(nt, bsdf, col, rough, h, 0.5, 0.0006)
    return m


def cuff_fur_material(name):
    """Wolf fur turned out at the wrist: hair lying along the arm, grey-brown with dark guard-hair tips,
    buff underfur showing in the partings."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    strand = noise3(nt, ocoords(nt, (900.0, 35.0, 900.0)), 1.0, 4.0, 0.7)
    fine = noise3(nt, ocoords(nt, (2200.0, 80.0, 2200.0)), 1.0, 2.0, 0.6)
    big = noise3(nt, v, 30.0, 4.0)
    col = ramp(nt, big.outputs['Fac'], [(0.3, (0.1, 0.085, 0.07)), (0.55, (0.2, 0.17, 0.13)), (0.8, (0.3, 0.26, 0.2))])
    col = mixc(nt, 0.75, col, strand.outputs['Fac'], 'OVERLAY')
    tips = mrange(nt, fine.outputs['Fac'], 0.62, 0.75)
    col = mixc(nt, _m(nt, 'MULTIPLY', tips, 0.5), col, (0.03, 0.025, 0.02))
    under = mrange(nt, strand.outputs['Fac'], 0.3, 0.2)
    col = mixc(nt, _m(nt, 'MULTIPLY', under, 0.5), col, (0.42, 0.36, 0.26))
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', strand.outputs['Fac'], 0.8), _m(nt, 'MULTIPLY', fine.outputs['Fac'], 0.4))
    finish(nt, bsdf, col, 0.85, h, 1.0, 0.003)
    return m


def _limb(name, pts, radii, seg=28):
    """Closed tube with elliptical rings along a polyline (rx across, ry up), capped at both ends."""
    bm = bmesh.new()
    P = [Vector(p) for p in pts]
    rows = []
    for k, (p, (rx, ry)) in enumerate(zip(P, radii)):
        fwd = (P[min(k + 1, len(P) - 1)] - P[max(k - 1, 0)]).normalized()
        side = Vector((1.0, 0.0, 0.0))
        up = fwd.cross(side).normalized()
        side = up.cross(fwd).normalized()
        rows.append([bm.verts.new(U2B(p + side * math.cos(2 * math.pi * i / seg) * rx + up * math.sin(2 * math.pi * i / seg) * ry))
                     for i in range(seg)])
    for j in range(len(rows) - 1):
        for i in range(seg):
            bm.faces.new((rows[j][i], rows[j][(i + 1) % seg], rows[j + 1][(i + 1) % seg], rows[j + 1][i]))
    for row, p in ((rows[0], P[0]), (rows[-1], P[-1])):
        c = bm.verts.new(U2B(p))
        for i in range(seg):
            bm.faces.new((row[i], row[(i + 1) % seg], c))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    link(ob)
    return ob


def nail_material(name):
    """Thick, ridged nails: pale pinkish horn, dark dirt under the free edge."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    rid = noise3(nt, ocoords(nt, (900.0, 40.0, 900.0)), 1.0, 2.0)
    col = ramp(nt, rid.outputs['Fac'], [(0.3, (0.5, 0.37, 0.3)), (0.7, (0.62, 0.5, 0.42))])
    d = noise3(nt, v, 300.0, 3.0)
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, d.outputs['Fac'], 0.6, 0.7), 0.4), col, (0.12, 0.09, 0.065))
    finish(nt, bsdf, col, 0.4, rid.outputs['Fac'], 0.3, 0.0003)
    return m


def hide_clothing_material(name):
    """Smoked, worn hide (hair scraped off): dark brown with lighter rubbed patches, soot stains, creases, and a
    sinew seam with stitches along the underside of the sleeve."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    big = noise3(nt, v, 9.0, 5.0)
    col = ramp(nt, big.outputs['Fac'], [(0.3, (0.07, 0.045, 0.03)), (0.55, (0.13, 0.085, 0.05)), (0.8, (0.2, 0.14, 0.085))])
    rub = noise3(nt, v, 22.0, 4.0)
    rm = mrange(nt, rub.outputs['Fac'], 0.6, 0.72, smooth=True)
    col = mixc(nt, _m(nt, 'MULTIPLY', rm, 0.5), col, (0.27, 0.19, 0.12))
    soot = noise3(nt, v, 5.0, 3.0)
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, soot.outputs['Fac'], 0.55, 0.7), 0.5), col, (0.03, 0.025, 0.02))
    cre = noise3(nt, ocoords(nt, (55.0, 110.0, 55.0)), 1.0, 3.0, 0.55)
    cr = ridge(nt, cre.outputs['Fac'], 0.035)
    col = mixc(nt, _m(nt, 'MULTIPLY', cr, 0.25), col, (0.03, 0.02, 0.015))
    # seam: underside (Blender -Z), on the centre line x ~ 0
    x = axis(nt, v, 0)
    z = axis(nt, v, 2)
    on_line = _m(nt, 'MULTIPLY', mrange(nt, _m(nt, 'ABSOLUTE', x), 0.006, 0.003), mrange(nt, z, -0.07, -0.085))
    st = wave(nt, v, 70.0, 'BANDS', 'Y')
    stitch = _m(nt, 'MULTIPLY', on_line, mrange(nt, st.outputs['Fac'], 0.45, 0.7))
    col = mixc(nt, _m(nt, 'MULTIPLY', on_line, 0.6), col, (0.035, 0.025, 0.018))
    col = mixc(nt, stitch, col, (0.3, 0.24, 0.16))
    rough = mrange(nt, rm, 0.0, 1.0, 0.8, 0.55)
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', big.outputs['Fac'], 0.3), _m(nt, 'MULTIPLY', cr, -0.7))
    h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', stitch, 0.8))
    finish(nt, bsdf, col, rough, h, 0.6, 0.0015)
    return m


# ------------------------------------------------------------------ hand pose (Unity space, right hand)

FINGERS = [  # x at knuckle, knuckle z, segment lengths, radius (half the width), extra curl (deg), splay
    (-0.027, 0.066, (0.042, 0.025, 0.021), 0.0094, -6.0, -0.08),   # index
    (-0.008, 0.069, (0.046, 0.028, 0.022), 0.0097, 0.0, 0.0),      # middle
    (0.011, 0.065, (0.043, 0.026, 0.021), 0.0091, 4.0, 0.05),      # ring
    (0.028, 0.057, (0.034, 0.021, 0.018), 0.0080, 9.0, 0.12),      # little
]
CURL = (15.0, 50.0, 74.0)   # cumulative bend at the knuckle, middle and end joints
FOREARM = ([(0.016, -0.032, -0.5), (0.012, -0.026, -0.36), (0.008, -0.019, -0.24), (0.004, -0.013, -0.13),
            (0.001, -0.009, -0.06), (0.0, -0.007, -0.025)],
           [(0.036, 0.032), (0.036, 0.03), (0.033, 0.026), (0.029, 0.021), (0.027, 0.017), (0.026, 0.016)])
UP = Vector((0.0, 1.0, 0.0))


def _parts():
    """The hand as tapered capsules (a, b, (rx, ry) at a, (rx, ry) at b, up) in Unity space, fused later by a
    voxel remesh. Real sizes in metres, so a finger is as thick as a finger. Also returns the nail spots."""
    P, tips = [], []
    for fx, kz, segs, r, extra, splay in FINGERS:
        # metacarpal: the bones under the back of the hand, side by side they make the palm and its tendon ridges
        P.append(((fx * 0.55, 0.0, -0.025), (fx, 0.0, kz - 0.004), (0.011, 0.0085), (r * 1.08, r * 0.92), UP))
        p, rr = Vector((fx, 0.0, kz)), r * 1.05
        for i, L in enumerate(segs):
            a = math.radians(CURL[i] + extra * (i + 1) / 3.0)
            d = Vector((splay * (1.0 - 0.3 * i) * 0.5, -math.sin(a), math.cos(a))).normalized()
            up = Vector((0.0, math.cos(a), math.sin(a)))
            q = p + d * L
            r2 = r * (0.95 - 0.07 * i)
            P.append((tuple(p), tuple(q), (rr, rr * 0.86), (r2, r2 * 0.86), up))
            p, rr = q, r2
        tips.append((p, d, rr, a))
    # palm: a flat fill, the pad under the knuckles and the heel on the little-finger side
    P.append(((0.0, -0.008, -0.028), (0.0, -0.008, 0.042), (0.025, 0.011), (0.027, 0.011), UP))
    P.append(((-0.026, -0.009, 0.05), (0.027, -0.009, 0.044), (0.010, 0.009), (0.009, 0.008), UP))
    P.append(((0.021, -0.011, -0.024), (0.027, -0.009, 0.034), (0.012, 0.011), (0.010, 0.009), UP))
    # thumb: its fleshy muscle, then metacarpal, proximal and end segments, turned in toward the fingers
    tu = Vector((-0.55, 0.83, 0.0)).normalized()
    P.append(((-0.012, -0.013, -0.027), (-0.031, -0.014, 0.01), (0.015, 0.012), (0.012, 0.010), UP))
    th = [(-0.021, -0.010, -0.022), (-0.044, -0.016, 0.017), (-0.057, -0.024, 0.043), (-0.059, -0.034, 0.064)]
    thr = [0.0118, 0.0106, 0.0096, 0.0084]
    for i in range(3):
        P.append((th[i], th[i + 1], (thr[i], thr[i] * 0.88), (thr[i + 1], thr[i + 1] * 0.88), tu))
    d = (Vector(th[3]) - Vector(th[2])).normalized()
    tips.append((Vector(th[3]), d, thr[3], math.radians(35.0)))
    return P, tips


def _capsule(bm, a, b, ra, rb, up, seg=20, cap=6):
    """Tapered capsule with elliptical rings (rx across, ry along up) and round ends, added to bm."""
    a, b = Vector(a), Vector(b)
    fwd = (b - a).normalized()
    up = Vector(up)
    up = (up - fwd * up.dot(fwd)).normalized()
    side = fwd.cross(up).normalized()
    rings = []  # (centre, rx, ry)
    for k in range(cap, 0, -1):
        ph = math.pi / 2 * k / (cap + 1)
        rings.append((a - fwd * (math.sin(ph) * (ra[0] + ra[1]) / 2), ra[0] * math.cos(ph), ra[1] * math.cos(ph)))
    n = max(2, int((b - a).length / 0.004))
    for k in range(n + 1):
        t = k / n
        rings.append((a.lerp(b, t), ra[0] + (rb[0] - ra[0]) * t, ra[1] + (rb[1] - ra[1]) * t))
    for k in range(1, cap + 1):
        ph = math.pi / 2 * k / (cap + 1)
        rings.append((b + fwd * (math.sin(ph) * (rb[0] + rb[1]) / 2), rb[0] * math.cos(ph), rb[1] * math.cos(ph)))
    rows = []
    for c, rx, ry in rings:
        rows.append([bm.verts.new(U2B(c + side * (math.cos(2 * math.pi * i / seg) * rx)
                                      + up * (math.sin(2 * math.pi * i / seg) * ry))) for i in range(seg)])
    for j in range(len(rows) - 1):
        for i in range(seg):
            bm.faces.new((rows[j][i], rows[j][(i + 1) % seg], rows[j + 1][(i + 1) % seg], rows[j + 1][i]))
    for row, c in ((rows[0], a - fwd * (ra[0] + ra[1]) / 2), (rows[-1], b + fwd * (rb[0] + rb[1]) / 2)):
        pole = bm.verts.new(U2B(c))
        for i in range(seg):
            bm.faces.new((row[i], row[(i + 1) % seg], pole))


def _hand_object(name, parts):
    bm = bmesh.new()
    for a, b, ra, rb, up in parts:
        _capsule(bm, a, b, ra, rb, up)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    link(ob)
    return ob


def _nails(name, tips, body):
    """A curved horn plate on the back of each finger end, laid onto the finger surface (ray cast down onto
    the remeshed hand, so it neither floats nor sinks in)."""
    from mathutils.bvhtree import BVHTree
    deps = bpy.context.evaluated_depsgraph_get()
    tree = BVHTree.FromObject(body, deps)
    bm = bmesh.new()
    for tip, d, r, a in tips:
        up = Vector((0.0, math.cos(a), math.sin(a)))
        if abs(up.dot(d)) > 0.5:  # thumb: its own direction, not the finger curl
            up = (up - d * up.dot(d)).normalized()
        axis_pt = tip - d * (r * 0.3)
        hit = tree.ray_cast(U2B(axis_pt + up * 0.04), U2B(-up) - U2B(Vector((0.0, 0.0, 0.0))))
        surf = r * 1.05
        if hit[0] is not None:
            # hit is in Blender space: back to Unity space, distance from the axis point along up
            hb = hit[0]
            hu = Vector((-hb.x, hb.z, -hb.y))
            surf = (hu - axis_pt).dot(up)
        centre = axis_pt + up * (surf - r * 0.06)
        side = d.cross(up).normalized()
        w, L = r * 0.9, r * 1.15
        geom = bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=1.0)
        for vv in geom['verts']:
            lx, ly, lz = vv.co
            p = centre + side * (lx * w) + d * (ly * L) + up * (lz * r * 0.14 - (lx * lx) * r * 0.3 - (ly * ly) * r * 0.25)
            vv.co = U2B(p)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)  # the side/d/up frame can be mirrored: face outward
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    link(ob)
    shade_smooth(ob)
    return ob


def _tube(name, z0, z1, r0, r1, rings, seg, fold=0.005, seed=0.0):
    """Sleeve: a slightly sagging tube around the forearm axis with soft folds."""
    bm = bmesh.new()
    rows = []
    for j in range(rings + 1):
        t = j / rings
        z = z0 + (z1 - z0) * t
        cx, cy = 0.004 + 0.012 * t, -0.012 - 0.02 * t
        r = r0 + (r1 - r0) * t
        row = []
        for i in range(seg):
            ang = 2 * math.pi * i / seg
            f = fold * (math.sin(ang * 3 + z * 31 + seed) * 0.6 + math.sin(ang * 5 - z * 17) * 0.4)
            f += fold * 0.8 * max(0.0, -math.sin(ang)) * (0.5 + 0.5 * math.sin(z * 45 + ang))  # sag below
            rr = r + f
            row.append(bm.verts.new(U2B((cx + math.cos(ang) * rr * 1.06, cy + math.sin(ang) * rr * 0.94, z))))
        rows.append(row)
    for j in range(rings):
        for i in range(seg):
            a, b = rows[j][i], rows[j][(i + 1) % seg]
            c, d = rows[j + 1][(i + 1) % seg], rows[j + 1][i]
            bm.faces.new((a, b, c, d))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    link(ob)
    sol = ob.modifiers.new("thick", 'SOLIDIFY')
    sol.thickness = 0.004
    sol.offset = 1.0
    shade_smooth(ob)
    return ob


def _cuff(name, z, r, seg, rings, shag):
    """Wolf-fur cuff: a fat ring pushed out into lumpy tufts."""
    bm = bmesh.new()
    rows = []
    for j in range(rings):
        phi = 2 * math.pi * j / rings
        row = []
        for i in range(seg):
            ang = 2 * math.pi * i / seg
            # tufts: smooth waves plus a random push per vertex, stronger on the outside of the ring
            rnd = (math.sin(i * 12.9898 + j * 78.233) * 43758.5453) % 1.0
            wav = 0.5 + 0.5 * math.sin(ang * 9 + math.sin(ang * 4) * 2.0) * math.sin(phi * 2 + ang * 3)
            tuft = shag * (0.25 + 0.45 * wav + 0.3 * rnd) * (0.6 + 0.4 * max(0.0, math.cos(phi)))
            mr = 0.016 + tuft
            rr = r + math.cos(phi) * mr
            row.append(bm.verts.new(U2B((0.004 + math.cos(ang) * rr * 1.06, -0.012 + math.sin(ang) * rr * 0.94,
                                         z + math.sin(phi) * mr * 1.3))))
        rows.append(row)
    for j in range(rings):
        for i in range(seg):
            a, b = rows[j][i], rows[j][(i + 1) % seg]
            c, d = rows[(j + 1) % rings][(i + 1) % seg], rows[(j + 1) % rings][i]
            bm.faces.new((a, b, c, d))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    link(ob)
    shade_smooth(ob)
    return ob


def _join(objs, name):
    select_only(*objs)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    ob.data.name = name
    return ob


def _mats(ob, mats):
    ob.data.materials.clear()
    for m in mats:
        ob.data.materials.append(m)


def _set_mat(ob, index):
    for p in ob.data.polygons:
        p.material_index = index


def build_arms(bake_size=2048, voxel=0.0011):
    reset_scene()
    skin, hide, fur, nail = (skin_material("M_tmp_Skin"), hide_clothing_material("M_tmp_Hide"),
                             cuff_fur_material("M_tmp_Fur"), nail_material("M_tmp_Nail"))
    mats = [skin, hide, fur, nail]
    parts, tips = _parts()

    # --- high poly
    body = _join([_hand_object("hand_hi", parts), _limb("forearm_hi", *FOREARM)], "hand_hi")
    body.data.remesh_voxel_size = voxel
    select_only(body)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.voxel_remesh()
    sm = body.modifiers.new("smooth", 'CORRECTIVE_SMOOTH')
    sm.iterations = 6
    sm.factor = 0.6
    sm.use_only_smooth = True
    apply_modifiers(body)
    shade_smooth(body)
    _mats(body, mats); _set_mat(body, 0)
    nails = _nails("nails_hi", tips, body)
    _mats(nails, mats); _set_mat(nails, 3)
    sleeve = _tube("sleeve_hi", -0.26, -0.64, 0.058, 0.068, 40, 64)
    apply_modifiers(sleeve)
    _mats(sleeve, mats); _set_mat(sleeve, 1)
    cuff = _cuff("cuff_hi", -0.262, 0.064, 96, 16, 0.009)
    _mats(cuff, mats); _set_mat(cuff, 2)

    # --- low poly (game mesh)
    lo_body = duplicate(body, "lo_body")
    dec = lo_body.modifiers.new("dec", 'DECIMATE')
    dec.ratio = min(1.0, 8500.0 / max(1, tris(body)))
    apply_modifiers(lo_body)
    lo_nails = duplicate(nails, "lo_nails")
    lo_sleeve = _tube("lo_sleeve", -0.26, -0.64, 0.058, 0.068, 12, 22)
    apply_modifiers(lo_sleeve)
    _mats(lo_sleeve, mats); _set_mat(lo_sleeve, 1)
    lo_cuff = _cuff("lo_cuff", -0.262, 0.064, 56, 10, 0.009)
    _mats(lo_cuff, mats); _set_mat(lo_cuff, 2)
    high = _join([body, nails, sleeve, cuff], "SM_FP_Arm_R_high")
    low = _join([lo_body, lo_nails, lo_sleeve, lo_cuff], "SM_FP_Arm_R")
    shade_smooth(low)
    smart_uv(low, angle=60, island_margin=0.003)
    return low, high


def bake_arms(low, high, size=2048):
    bake_set(low, high, "FP_Arms", size=size, ao=True, rough=True, extrusion=0.006, max_ray=0.02,
             ao_strength=0.55, max_smooth=0.45)
    left = duplicate(low, "SM_FP_Arm_L")
    left.scale.x = -1.0
    apply_transform(left)  # applying a negative scale already turns the faces the right way: no flip needed
    return left


def export_arms(low, left):
    high = bpy.data.objects.get("SM_FP_Arm_R_high")
    if high:
        high.hide_set(True)
    return export_fbx([low, left], "FP/SM_FP_Arms.fbx")
