"""Animals: an Ice Age mountain hare and a wolf. Loaded by le_all.py (needs le_blend / le_plants helpers and
le_arms for _capsule / U2B; le_all loads le_arms after this file, so they are looked up when called).

Each animal is a set of rigid parts (body, head, four legs, tail) that the game moves with AnimalGait, so no
skinning is needed. Points are written in UNITY space (root on the ground, +Z forward, +Y up) exactly where the
parts sit in PrototypeBuilder; each part's origin is its pivot (hip for a leg, neck for the head).

High poly per part: tapered capsules -> voxel remesh -> clumpy fur displacement -> smooth. Low poly: decimated.
All parts share one texture set, baked together in place, then the low mesh is split back into parts."""
import math
import bmesh
import bpy
from mathutils import Matrix, Vector


# ------------------------------------------------------------------ materials

def animal_fur_material(name, coat):
    """Fur coloured by height (Blender Z = Unity Y) so one material paints the whole animal: a darker back,
    tawny-grey sides, pale belly and legs, strand streaks and darker guard-hair tips."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    z = axis(nt, v, 2)
    big = noise3(nt, v, coat['scale'], 4.0)
    col = ramp(nt, big.outputs['Fac'], [(0.3, coat['side'][0]), (0.7, coat['side'][1])])
    back = mrange(nt, z, coat['back_z'][0], coat['back_z'][1], smooth=True)
    col = mixc(nt, _m(nt, 'MULTIPLY', back, coat['back_amt']), col, coat['back'])
    belly = mrange(nt, z, coat['belly_z'][0], coat['belly_z'][1], smooth=True)
    col = mixc(nt, _m(nt, 'MULTIPLY', belly, coat['belly_amt']), col, coat['belly'])
    if 'tip_z' in coat:  # hare: black ear tips
        tip = mrange(nt, z, coat['tip_z'], coat['tip_z'] + 0.012, smooth=True)
        col = mixc(nt, tip, col, (0.03, 0.025, 0.02))
    # strands lie along the body (Unity Z = Blender -Y): stretched noise
    strand = noise3(nt, ocoords(nt, (coat['strand'], coat['strand'] * 0.06, coat['strand'])), 1.0, 4.0, 0.7)
    col = mixc(nt, 0.55, col, strand.outputs['Fac'], 'OVERLAY')
    fine = noise3(nt, ocoords(nt, (coat['strand'] * 2.4, coat['strand'] * 0.12, coat['strand'] * 2.4)), 1.0, 2.0, 0.6)
    tips = mrange(nt, fine.outputs['Fac'], 0.62, 0.76)
    col = mixc(nt, _m(nt, 'MULTIPLY', tips, 0.45), col, (0.03, 0.026, 0.022))
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', strand.outputs['Fac'], 0.8), _m(nt, 'MULTIPLY', fine.outputs['Fac'], 0.4))
    finish(nt, bsdf, col, 0.85, h, 1.0, coat['bump'])
    return m


def dark_material(name, col=(0.02, 0.018, 0.016), rough=0.25):
    """Nose leather, eyes and pads: near black, a little wet."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    n = noise3(nt, v, 400.0, 2.0)
    c = mixc(nt, 0.9, n.outputs['Fac'], col)
    finish(nt, bsdf, c, rough, n.outputs['Fac'], 0.2, 0.0003)
    return m


WOLF_COAT = dict(scale=8.0, side=((0.13, 0.115, 0.095), (0.3, 0.26, 0.2)), back=(0.035, 0.032, 0.03),
                 back_z=(0.66, 0.82), back_amt=0.85, belly=(0.5, 0.46, 0.39), belly_z=(0.5, 0.4),
                 belly_amt=0.6, strand=900.0, bump=0.003)
HARE_COAT = dict(scale=20.0, side=((0.24, 0.18, 0.12), (0.4, 0.31, 0.21)), back=(0.16, 0.12, 0.085),
                 back_z=(0.22, 0.3), back_amt=0.5, belly=(0.6, 0.55, 0.47), belly_z=(0.1, 0.06),
                 belly_amt=0.7, strand=1800.0, bump=0.0015, tip_z=0.415)


# ------------------------------------------------------------------ parts (Unity space)
# part: name -> (pivot, [capsules (a, b, (rx, ry) at a, (rx, ry) at b)], dark capsules (nose, eyes, pads))

def _leg(x, top, pts, rads, paw):
    caps = []
    for i in range(len(pts) - 1):
        caps.append((pts[i], pts[i + 1], (rads[i], rads[i]), (rads[i + 1], rads[i + 1])))
    caps.append(paw)
    return caps


def wolf_parts():
    P = {}
    P['SK_Wolf_Body'] = ((0.0, 0.62, 0.0), [
        ((0, 0.67, 0.3), (0, 0.65, -0.05), (0.16, 0.2), (0.14, 0.17)),       # chest and ribs
        ((0, 0.56, 0.24), (0, 0.6, 0.02), (0.11, 0.11), (0.1, 0.1)),         # deep brisket
        ((0, 0.66, -0.05), (0, 0.68, -0.42), (0.13, 0.15), (0.125, 0.14)),   # loins and hips
        ((0, 0.75, 0.34), (0, 0.86, 0.52), (0.115, 0.13), (0.09, 0.1)),      # neck
        ((0, 0.8, 0.4), (0, 0.76, 0.18), (0.15, 0.11), (0.13, 0.1)),         # scruff ruff
        ((0.1, 0.62, 0.3), (0.1, 0.5, 0.32), (0.07, 0.08), (0.055, 0.06)),   # shoulders
        ((-0.1, 0.62, 0.3), (-0.1, 0.5, 0.32), (0.07, 0.08), (0.055, 0.06)),
        ((0.1, 0.64, -0.34), (0.1, 0.5, -0.32), (0.075, 0.1), (0.06, 0.07)),  # thighs
        ((-0.1, 0.64, -0.34), (-0.1, 0.5, -0.32), (0.075, 0.1), (0.06, 0.07)),
    ], [])
    hx, hy, hz = 0.0, 0.82, 0.56
    H = lambda x, y, z: (hx + x, hy + y, hz + z)
    P['SK_Wolf_Head'] = ((hx, hy, hz), [
        (H(0, 0.0, -0.03), H(0, 0.01, 0.07), (0.088, 0.083), (0.08, 0.078)),     # skull
        (H(0, -0.02, 0.08), H(0, -0.035, 0.235), (0.046, 0.043), (0.028, 0.027)),  # muzzle
        (H(0, -0.06, 0.06), H(0, -0.06, 0.2), (0.03, 0.02), (0.02, 0.014)),       # jaw
        (H(0.05, -0.03, -0.02), H(0.045, -0.05, 0.04), (0.042, 0.042), (0.03, 0.03)),  # cheek ruff
        (H(-0.05, -0.03, -0.02), H(-0.045, -0.05, 0.04), (0.042, 0.042), (0.03, 0.03)),
        (H(0.05, 0.055, -0.01), H(0.07, 0.17, -0.03), (0.036, 0.02), (0.008, 0.007)),  # ears
        (H(-0.05, 0.055, -0.01), H(-0.07, 0.17, -0.03), (0.036, 0.02), (0.008, 0.007)),
    ], [
        (H(0, -0.024, 0.243), H(0, -0.026, 0.25), (0.018, 0.014), (0.016, 0.012)),  # nose
    ])
    for s in (1, -1):
        n = 'L' if s < 0 else 'R'
        fx = 0.1 * s
        P['Leg_F' + n] = ((fx, 0.52, 0.3), _leg(fx, 0.52, [(fx, 0.52, 0.3), (fx, 0.28, 0.31), (fx, 0.06, 0.32)],
                                                [0.05, 0.034, 0.025],
                                                ((fx, 0.035, 0.32), (fx, 0.03, 0.375), (0.034, 0.026), (0.03, 0.022))), [])
        P['Leg_B' + n] = ((fx, 0.55, -0.36), _leg(fx, 0.55, [(fx, 0.55, -0.36), (fx, 0.34, -0.28), (fx, 0.17, -0.41),
                                                             (fx, 0.045, -0.38)], [0.065, 0.042, 0.027, 0.024],
                                                  ((fx, 0.035, -0.375), (fx, 0.03, -0.32), (0.032, 0.025), (0.029, 0.021))), [])
    P['SK_Wolf_Tail'] = ((0.0, 0.7, -0.5), [
        ((0, 0.7, -0.5), (0, 0.56, -0.61), (0.05, 0.05), (0.07, 0.07)),
        ((0, 0.56, -0.61), (0, 0.38, -0.68), (0.07, 0.07), (0.035, 0.035)),
    ], [])
    return P


def hare_parts():
    P = {}
    P['SK_Hare_Body'] = ((0.0, 0.22, 0.0), [
        ((0, 0.17, 0.06), (0, 0.19, -0.09), (0.09, 0.095), (0.11, 0.115)),           # crouched body
        ((0.06, 0.17, -0.06), (0.065, 0.11, -0.12), (0.07, 0.08), (0.06, 0.065)),    # haunches, legs folded
        ((-0.06, 0.17, -0.06), (-0.065, 0.11, -0.12), (0.07, 0.08), (0.06, 0.065)),
        ((0, 0.2, 0.08), (0, 0.28, 0.14), (0.065, 0.07), (0.05, 0.055)),             # chest and neck
    ], [])
    hx, hy, hz = 0.0, 0.3, 0.15
    H = lambda x, y, z: (hx + x, hy + y, hz + z)
    P['SK_Hare_Head'] = ((hx, hy, hz), [
        (H(0, 0.0, -0.01), H(0, -0.008, 0.06), (0.046, 0.05), (0.037, 0.04)),
        (H(0, -0.014, 0.06), H(0, -0.02, 0.088), (0.027, 0.025), (0.019, 0.018)),     # muzzle
        (H(0.02, 0.035, -0.005), H(0.035, 0.145, -0.065), (0.021, 0.008), (0.013, 0.005)),  # ears
        (H(-0.02, 0.035, -0.005), H(-0.035, 0.145, -0.065), (0.021, 0.008), (0.013, 0.005)),
    ], [
        (H(0.036, 0.016, 0.028), H(0.036, 0.016, 0.03), (0.012, 0.012), (0.012, 0.012)),  # eyes
        (H(-0.036, 0.016, 0.028), H(-0.036, 0.016, 0.03), (0.012, 0.012), (0.012, 0.012)),
        (H(0, -0.012, 0.096), H(0, -0.014, 0.1), (0.006, 0.005), (0.006, 0.005)),    # nose
    ])
    for s in (1, -1):
        n = 'L' if s < 0 else 'R'
        P['Leg_F' + n] = ((0.05 * s, 0.14, 0.12), _leg(0, 0, [(0.045 * s, 0.11, 0.115), (0.045 * s, 0.06, 0.13),
                                                              (0.045 * s, 0.012, 0.135)], [0.017, 0.013, 0.011],
                                                       ((0.045 * s, 0.01, 0.13), (0.045 * s, 0.009, 0.16), (0.013, 0.009), (0.011, 0.008))), [])
        bx = 0.07 * s
        P['Leg_B' + n] = ((bx, 0.15, -0.1), _leg(0, 0, [(bx, 0.09, -0.12), (bx, 0.03, -0.155)], [0.024, 0.016],
                                                 ((bx, 0.016, -0.165), (bx, 0.012, -0.03), (0.021, 0.012), (0.017, 0.01))), [])
    P['SK_Hare_Tail'] = ((0.0, 0.25, -0.21), [
        ((0, 0.215, -0.2), (0, 0.22, -0.215), (0.03, 0.032), (0.028, 0.03)),
    ], [])
    return P


# ------------------------------------------------------------------ build

def _caps_object(name, caps):
    bm = bmesh.new()
    for a, b, ra, rb in caps:
        _capsule(bm, a, b, ra, rb, Vector((0.0, 1.0, 0.0)) if abs(Vector(b)[1] - Vector(a)[1]) < 0.9 * (Vector(b) - Vector(a)).length
                 else Vector((0.0, 0.0, 1.0)), seg=16, cap=5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    link(ob)
    return ob


def _part_id(ob, pid):
    a = ob.data.attributes.get("part") or ob.data.attributes.new("part", 'INT', 'FACE')
    for i in range(len(ob.data.polygons)):
        a.data[i].value = pid


def build_animal(kind, voxel, fur_disp, budget, bake_size):
    reset_scene()
    parts = wolf_parts() if kind == "wolf" else hare_parts()
    fur = animal_fur_material("M_tmp_Fur_" + kind, WOLF_COAT if kind == "wolf" else HARE_COAT)
    dark = dark_material("M_tmp_Dark_" + kind)
    tex = noise_tex("fur_clumps_" + kind, 'CLOUDS', size=fur_disp[1])
    total_area = 0.0
    built = []
    for pid, (pname, (pivot, caps, darks)) in enumerate(parts.items()):
        hi = _caps_object(pname + "_hi", caps)
        hi.data.remesh_voxel_size = voxel
        select_only(hi)
        bpy.context.view_layer.objects.active = hi
        bpy.ops.object.voxel_remesh()
        displace(hi, tex, fur_disp[0], coords='OBJECT')
        sm = hi.modifiers.new("smooth", 'CORRECTIVE_SMOOTH')
        sm.iterations = 3
        sm.factor = 0.5
        sm.use_only_smooth = True
        apply_modifiers(hi)
        hi.data.materials.append(fur)
        hi.data.materials.append(dark)
        if darks:
            dk = _caps_object(pname + "_dark", darks)
            dk.data.materials.append(fur)
            dk.data.materials.append(dark)
            for p in dk.data.polygons:
                p.material_index = 1
            hi = _join([hi, dk], pname + "_hi")
        shade_smooth(hi)
        _part_id(hi, pid)
        area = sum(p.area for p in hi.data.polygons)
        total_area += area
        built.append((pname, pivot, hi, area))
    lows, highs = [], []
    for pname, pivot, hi, area in built:
        lo = duplicate(hi, pname + "_lo")
        target = max(300.0, budget * area / total_area)
        decimate(lo, min(1.0, target / max(1, tris(hi))))
        lows.append(lo)
        highs.append(hi)
    low = _join(lows, "SM_%s_low" % kind)
    high = _join(highs, "SM_%s_high" % kind)
    shade_smooth(low)
    smart_uv(low, angle=60, island_margin=0.003)
    bake_set(low, high, kind.capitalize(), size=bake_size, ao=True, rough=True, extrusion=fur_disp[0] * 2.5 + 0.003,
             max_ray=fur_disp[0] * 6 + 0.01, ao_strength=0.5, max_smooth=0.2)
    high.hide_set(True)
    high.hide_render = True
    return low, [(n, pv) for n, pv, _, _ in built]


def split_parts(low, names):
    """One object per part, origin at the part's pivot (mesh moved so the pivot is at 0)."""
    out = []
    for pid, (pname, pivot) in enumerate(names):
        ob = duplicate(low, pname)
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        lay = bm.faces.layers.int.get("part")
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[lay] != pid], context='FACES')
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
        bm.to_mesh(ob.data)
        bm.free()
        ob.data.transform(Matrix.Translation(-U2B(pivot)))
        out.append(ob)
    low.hide_set(True)
    low.hide_render = True
    return out


def make_animal(kind):
    if kind == "wolf":
        low, names = build_animal("wolf", 0.0042, (0.01, 0.035), 24000, 2048)
    else:
        low, names = build_animal("hare", 0.0028, (0.004, 0.015), 5000, 1024)
    parts = split_parts(low, names)
    path = export_fbx(parts, "Animals/SM_%s.fbx" % kind.capitalize())
    save_blend("SM_" + kind.capitalize())
    return parts, path, sum(tris(p) for p in parts)

