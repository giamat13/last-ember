"""Christmas figurine (gift on Christmas morning): a reindeer carved from mammoth ivory and a little ivory fir tree on
a carved wooden base. "CHRISTMAS" is cut into the front of the base and filled with red ochre; under it a smooth sunken
panel takes the year, written in Unity (YearPlaque) so it is right every year. Faces Blender -Y (Unity +Z).
Items/SM_Item_ChristmasFigurine.fbx. Loaded by le_all.py (uses le_blend and le_items helpers)."""
import math
import bpy
import bmesh
from mathutils import Vector, Matrix

XMAS_BASE = (0.14, 0.075, 0.034)     # width, depth, height (m)
XMAS_TEXT_Z = 0.0225                # centre height of the carved word on the front
XMAS_YEAR_Z = 0.0095                # centre height of the sunken year panel


def ivory_material(name):
    """Mammoth ivory: warm cream, fine growth lines along the tusk, yellowed in the hollows, polished by handling."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    lines = wave(nt, ocoords(nt, (1.0, 1.0, 1.0)), 140.0, 'RINGS', 'Z', 4.0, 2.0)
    big = noise3(nt, v, 14.0, 4.0, 0.6)
    col = ramp(nt, big.outputs['Fac'], [(0.3, (0.62, 0.53, 0.38)), (0.7, (0.8, 0.72, 0.56))])
    col = mixc(nt, _m(nt, 'MULTIPLY', lines.outputs['Fac'], 0.18), col, (0.5, 0.4, 0.27))
    finish(nt, bsdf, col, 0.42, lines.outputs['Fac'], 0.2, 0.0004)
    return m


def base_wood_material(name):
    """Pine root wood, oiled dark with fat and smoke: tight grain along X, knife facets."""
    m, nt, bsdf = node_mat(name)
    grain = wave(nt, ocoords(nt, (0.3, 1.0, 1.0)), 45.0, 'BANDS', 'Z', 7.0, 3.0)
    big = noise3(nt, ocoords(nt), 10.0, 4.0, 0.6)
    col = ramp(nt, grain.outputs['Fac'], [(0.25, (0.09, 0.05, 0.028)), (0.75, (0.2, 0.12, 0.065))])
    col = mixc(nt, _m(nt, 'MULTIPLY', big.outputs['Fac'], 0.35), col, (0.05, 0.03, 0.018))
    finish(nt, bsdf, col, 0.5, grain.outputs['Fac'], 0.35, 0.0006)
    return m


def ochre_material(name):
    """Red ochre rubbed into the cuts with fat."""
    m, nt, bsdf = node_mat(name)
    n = noise3(nt, ocoords(nt), 400.0, 2.0)
    col = ramp(nt, n.outputs['Fac'], [(0.3, (0.38, 0.06, 0.03)), (0.7, (0.55, 0.12, 0.05))])
    finish(nt, bsdf, col, 0.75, n.outputs['Fac'], 0.2, 0.0002)
    return m


def _skin_object(name, verts, edges, radii, root=0, levels=2):
    """A smooth carved form from a stick skeleton (skin modifier, then subdivided)."""
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, edges, [])
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.modifiers.new("Skin", 'SKIN')
    for i, r in enumerate(radii):
        sv = me.skin_vertices[0].data[i]
        sv.radius = r if isinstance(r, tuple) else (r, r)
        sv.use_root = i == root
    sub = ob.modifiers.new("Sub", 'SUBSURF')
    sub.levels = levels
    sub.render_levels = levels
    apply_modifiers(ob)
    return ob


def _reindeer():
    """Standing reindeer ~9 cm tall, facing -Y, head up, big branching antlers (male, Christmas-card proud)."""
    s = 1.0
    V = [
        (0, 0.024, 0.044), (0, 0.0, 0.045), (0, -0.024, 0.047),        # 0-2 spine: rump, middle, withers
        (0, -0.033, 0.058), (0, -0.038, 0.067),                          # 3-4 neck
        (0, -0.047, 0.071), (0, -0.058, 0.066),                          # 5-6 head, muzzle
        (0.009, -0.022, 0.026), (0.009, -0.024, 0.0),                    # 7-8 front right leg
        (-0.009, -0.02, 0.026), (-0.009, -0.03, 0.0),                    # 9-10 front left leg (a step forward)
        (0.01, 0.022, 0.026), (0.009, 0.026, 0.0),                       # 11-12 hind right
        (-0.01, 0.022, 0.026), (-0.009, 0.018, 0.0),                     # 13-14 hind left
        (0, 0.035, 0.047),                                               # 15 tail
        (0, -0.03, 0.04),                                                # 16 chest ruff
    ]
    E = [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (2, 7), (7, 8), (2, 9), (9, 10), (0, 11), (11, 12),
         (0, 13), (13, 14), (0, 15), (2, 16)]
    R = [(0.0135, 0.015), (0.014, 0.016), (0.0125, 0.0155), 0.0085, 0.007, 0.0072, 0.0048,
         0.0045, 0.0024, 0.0045, 0.0024, 0.006, 0.0025, 0.006, 0.0025, 0.0035, 0.0085]
    body = _skin_object("Xmas_Reindeer", [Vector(v) * s for v in V], E, R, levels=1)
    parts = [body]
    # antlers: a beam sweeping back and up from each side of the head, three tines and a brow tine forward
    for side in (1, -1):
        beam = [(0.006 * side, -0.046, 0.076), (0.016 * side, -0.042, 0.088), (0.024 * side, -0.036, 0.102),
                (0.026 * side, -0.028, 0.116), (0.022 * side, -0.024, 0.128)]
        verts = list(beam)
        edges = [(i, i + 1) for i in range(len(beam) - 1)]
        tines = [(1, (0.012 * side, -0.058, 0.092)), (2, (0.032 * side, -0.046, 0.112)),
                 (3, (0.036 * side, -0.032, 0.13)), (3, (0.02 * side, -0.04, 0.134))]
        for at, tip in tines:
            verts.append(tip)
            edges.append((at, len(verts) - 1))
        radii = [0.0022, 0.0019, 0.0016, 0.0014, 0.0009] + [0.0008] * len(tines)
        parts.append(_skin_object("Xmas_Antler", [Vector(v) for v in verts], edges, radii, levels=1))
    # ears and a nose bead
    for side in (1, -1):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=1.0)
        for vv in bm.verts:
            vv.co = Vector((vv.co.x * 0.0018, vv.co.y * 0.0012, vv.co.z * 0.005))
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(0.9 * side, 3, 'Y'))
        bmesh.ops.translate(bm, verts=bm.verts, vec=(0.008 * side, -0.043, 0.077))
        parts.append(mesh_object("Xmas_Ear", bm))
    return parts


def _fir_tree(x, y):
    """A small carved fir, ~7.5 cm: four stacked drooping tiers with knife-notched edges, a stub trunk and a star knob."""
    bm = bmesh.new()
    seg = 24
    tiers = [(0.012, 0.024, 0.02), (0.03, 0.02, 0.017), (0.045, 0.015, 0.014), (0.058, 0.01, 0.012)]
    bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=0.0035, radius2=0.003, depth=0.014,
                          matrix=Matrix.Translation((0, 0, 0.007)))
    for z0, r, h in tiers:
        ring = []
        for k in range(seg):
            a = math.tau * k / seg
            notch = 0.82 if k % 2 else 1.0                           # notched carved edge
            ring.append(bm.verts.new((math.cos(a) * r * notch, math.sin(a) * r * notch, z0)))
        tip = bm.verts.new((0, 0, z0 + h))
        under = bm.verts.new((0, 0, z0 + 0.003))
        for k in range(seg):
            bm.faces.new((ring[k], ring[(k + 1) % seg], tip))
            bm.faces.new((ring[(k + 1) % seg], ring[k], under))
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.0035, matrix=Matrix.Translation((0, 0, 0.072)))
    bmesh.ops.translate(bm, verts=bm.verts, vec=(x, y, XMAS_BASE[2]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return mesh_object("Xmas_Tree", bm)


def _base():
    """Oval-cornered slab with a bevelled top edge; the front face is flat for the lettering."""
    w, d, h = XMAS_BASE
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * w, v.co.y * d, (v.co.z + 0.5) * h))
    ob = mesh_object("Xmas_Base", bm)
    bev = ob.modifiers.new("Bevel", 'BEVEL')
    bev.width = 0.004
    bev.segments = 4
    bev.limit_method = 'ANGLE'
    apply_modifiers(ob)
    return ob


def _cut(target, cutter):
    mod = target.modifiers.new("Cut", 'BOOLEAN')
    mod.operation = 'DIFFERENCE'
    mod.object = cutter
    mod.solver = 'EXACT'
    mod.material_mode = 'TRANSFER'
    select_only(target)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(cutter)


def _word_cutter(word, z, height, depth):
    """Raised block letters as a mesh, standing out of the front face so a boolean carves them in."""
    curve = bpy.data.curves.new("XmasWord", 'FONT')
    curve.body = word
    curve.align_x = 'CENTER'
    curve.align_y = 'CENTER'
    curve.size = height
    curve.extrude = depth
    curve.space_character = 1.12
    curve.font = bpy.data.fonts.load(r"C:\Windows\Fonts\georgiab.ttf", check_existing=True)
    ob = bpy.data.objects.new("XmasWord", curve)
    bpy.context.scene.collection.objects.link(ob)
    ob.rotation_euler = (math.radians(90), 0, 0)                        # stand up, readable from -Y
    ob.location = (0, -XMAS_BASE[1] / 2, z)
    select_only(ob)
    bpy.ops.object.convert(target='MESH')
    apply_transform(ob)
    ob.data.materials.clear()
    ob.data.materials.append(ochre_material("SRC_XmasOchre"))
    return ob


def item_christmas_figurine():
    name = "SM_Item_ChristmasFigurine"
    _clear(name)
    wood, ivory = base_wood_material("SRC_XmasWood"), ivory_material("SRC_XmasIvory")
    base = _base()
    base.data.materials.append(wood)
    _cut(base, _word_cutter("CHRISTMAS", XMAS_TEXT_Z, 0.0125, 0.0024))
    # the sunken year panel: a shallow rounded recess, plain so the Unity text reads cleanly
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * 0.056, v.co.y * 0.003 - XMAS_BASE[1] / 2, v.co.z * 0.0105 + XMAS_YEAR_Z))
    panel = mesh_object("XmasPanel", bm)
    pb = panel.modifiers.new("Bevel", 'BEVEL')
    pb.width = 0.002
    pb.segments = 3
    apply_modifiers(panel)
    panel.data.materials.append(wood)
    _cut(base, panel)
    figures = _reindeer() + [_fir_tree(0.047, 0.014)]
    for f in figures:
        f.data.materials.clear()
        f.data.materials.append(ivory)
        if f.name.startswith("Xmas_Reindeer") or f.name.startswith("Xmas_Antler") or f.name.startswith("Xmas_Ear"):
            f.location = (-0.016, 0.006, XMAS_BASE[2])
            f.rotation_euler = (0, 0, math.radians(-62))
            apply_transform(f)
    select_only(base, *figures)
    bpy.context.view_layer.objects.active = base
    bpy.ops.object.join()
    ob = base
    ob.name = ob.data.name = name
    for c in list(ob.users_collection):
        c.objects.unlink(ob)
    collection("Items").objects.link(ob)
    select_only(ob)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40), keep_sharp_edges=False)
    ob.modifiers.new("Tri", 'TRIANGULATE')                               # the lettering makes n-gons: no tangents
    apply_modifiers(ob)
    _bake_item("Item_ChristmasFigurine", ob, 1024, max_smooth=0.45, ao_strength=0.7)
    return ob


ITEMS.update({"christmas_figurine": item_christmas_figurine})

print("le_xmas loaded")
