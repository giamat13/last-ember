"""Small ground bird for #93 (flocks that fly off when you come close): SM_Bird.fbx.
Three rigid parts, each with its origin at its pivot: SK_Bird_Body (feet on the ground, +Z forward), Wing_L and Wing_R
hinged at the shoulders (the game folds/flaps them by rolling around Z). Points are in UNITY space like le_creatures.py.
Run after le_blend.py, le_arms.py:  make_bird()"""
import math
import bmesh
import bpy
from mathutils import Matrix, Vector

BIRD_PLUMAGE = (0.30, 0.25, 0.19, 1.0)
BIRD_BELLY = (0.78, 0.74, 0.66, 1.0)
BIRD_DARK = (0.04, 0.035, 0.03, 1.0)
SHOULDER = (0.032, 0.1, 0.012)


def _flat_mat(name, col, rough=0.9):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = col
    b.inputs['Roughness'].default_value = rough
    return m


def _caps(name, caps, mat_index, seg=12, cap=3):
    bm = bmesh.new()
    for a, b, ra, rb in caps:
        _capsule(bm, a, b, ra, rb, Vector((0.0, 1.0, 0.0)), seg=seg, cap=cap)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = mesh_object(name, bm)
    for p in ob.data.polygons:
        p.material_index = mat_index
    return ob


def _wing(side):
    """A flat cambered wing: wide near the body, narrowing to the tip, a little thickness. Origin at the shoulder."""
    s = side
    sx, sy, sz = SHOULDER
    bm = bmesh.new()
    rows = 7
    grid = []
    for i in range(rows):
        t = i / (rows - 1)
        x = sx + 0.2 * t * s
        chord = 0.095 * (1.0 - 0.62 * t ** 1.4)
        front = sz + 0.03 - 0.022 * t
        pts = []
        for k, (zf, camber) in enumerate(((0.0, 0.0), (0.5, 0.007), (1.0, 0.0))):
            pts.append(bm.verts.new(U2B((x, sy + camber - 0.012 * t * t, front - chord * zf))))
        grid.append(pts)
    for i in range(rows - 1):
        for k in range(2):
            q = [grid[i][k], grid[i + 1][k], grid[i + 1][k + 1], grid[i][k + 1]]
            bm.faces.new(q if s > 0 else q[::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = mesh_object("Wing_R" if s > 0 else "Wing_L", bm)
    mod = ob.modifiers.new("solid", 'SOLIDIFY')
    mod.thickness = 0.004
    mod.offset = 0.0
    select_only(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier="solid")
    for p in ob.data.polygons:
        p.material_index = 0
    return ob


def bird_parts():
    body = [
        ((0, 0.083, -0.055), (0, 0.098, 0.045), (0.04, 0.043), (0.046, 0.05)),   # plump body
        ((0, 0.12, 0.05), (0, 0.128, 0.078), (0.03, 0.03), (0.026, 0.027)),      # head
        ((0, 0.09, -0.06), (0, 0.075, -0.15), (0.022, 0.004), (0.026, 0.003)),   # tail
    ]
    belly = [((0, 0.075, -0.03), (0, 0.078, 0.045), (0.036, 0.034), (0.04, 0.036))]
    dark = [
        ((0, 0.124, 0.102), (0, 0.121, 0.118), (0.011, 0.008), (0.002, 0.002)),   # beak
        ((0.016, 0.055, 0.0), (0.016, 0.004, 0.006), (0.004, 0.004), (0.004, 0.004)),  # legs
        ((-0.016, 0.055, 0.0), (-0.016, 0.004, 0.006), (0.004, 0.004), (0.004, 0.004)),
        ((0.032, 0.13, 0.092), (0.033, 0.13, 0.094), (0.004, 0.004), (0.004, 0.004)),  # eyes
        ((-0.032, 0.13, 0.092), (-0.033, 0.13, 0.094), (0.004, 0.004), (0.004, 0.004)),
    ]
    return body, belly, dark


def make_bird():
    reset_scene()
    mats = [_flat_mat("M_tmp_BirdPlumage", BIRD_PLUMAGE), _flat_mat("M_tmp_BirdBelly", BIRD_BELLY),
            _flat_mat("M_tmp_BirdDark", BIRD_DARK, 0.5)]
    body, belly, dark = bird_parts()
    b = _join([_caps("b0", body, 0), _caps("b1", belly, 1), _caps("b2", dark, 2)], "SK_Bird_Body")
    wl, wr = _wing(-1), _wing(1)
    parts = [(b, (0.0, 0.0, 0.0)), (wl, (-SHOULDER[0], SHOULDER[1], SHOULDER[2])), (wr, (SHOULDER[0], SHOULDER[1], SHOULDER[2]))]
    out = []
    for ob, pivot in parts:
        _mats(ob, mats)
        shade_smooth(ob)
        ob.data.transform(Matrix.Translation(-U2B(pivot)))
        out.append(ob)
    path = export_fbx(out, "Animals/SM_Bird.fbx")
    save_blend("SM_Bird")
    return out, path, sum(len(o.data.polygons) * 2 for o in out)
