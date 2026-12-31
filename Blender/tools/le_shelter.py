"""Branch lean-to shelter (#49) and the leaves item.

A ridge pole on two forked posts, branches leaning from it to the ground behind, thatched with spruce boughs and
birch twigs, a bed of leaves on the floor. Uses the tree atlases (no new bake): slot 0 Bark_Spruce, slot 1
Foliage_Spruce, slot 2 Foliage_Birch. Needs le_blend and le_plants loaded first (le_all.py does that).
Origin = middle of the front edge on the ground, Z up, opening towards -Y, roof slopes down to +Y.
-> Structures/SM_LeanTo.fbx (LOD0/1/2) and Items/SM_Item_Leaves.fbx.
"""
import bpy, bmesh, math, random, os
from mathutils import Vector

LT_W, LT_H, LT_D = 3.2, 1.8, 2.4          # ridge length, ridge height, how far back the roof meets the ground
LT_TEX = r"c:\Users\furst\code\last-ember\Assets\_Game\Art\Textures\Models"
LT_MATS = ("Bark_Spruce", "Foliage_Spruce", "Foliage_Birch")


def _lt_material(name):
    """Preview material from the Unity textures (the real ones are assigned in Unity)."""
    m = bpy.data.materials.get("M_" + name)
    if m is not None:
        return m
    m = bpy.data.materials.new("M_" + name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(os.path.join(LT_TEX, "T_%s_BaseColor.png" % name), check_existing=True)
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    if name.startswith("Foliage"):
        nt.links.new(tex.outputs['Alpha'], bsdf.inputs['Alpha'])
        try:
            m.surface_render_method = 'DITHERED'
        except Exception:
            pass
    bsdf.inputs['Roughness'].default_value = 0.85
    return m


def _card(bm, uvl, p, down, across, w, h, variant, mat, fold, up_hint):
    """A foliage card hanging from p along `down` (twig base at the top, like on the tree)."""
    n = across.cross(down).normalized()
    if n.dot(up_hint) < 0:   # turn the face (winding) itself towards the light, not only the offset
        across, n = -across, -n
    u0, u1 = variant / 2, (variant + 1) / 2
    if fold:
        base = [p - across * w / 2, p + n * w * 0.12, p + across * w / 2]
        us = (u0, (u0 + u1) / 2, u1)
    else:
        base = [p - across * w / 2, p + across * w / 2]
        us = (u0, u1)
    vb = [bm.verts.new(q) for q in base]
    vt = [bm.verts.new(q + down * h + n * 0.03 * h) for q in base]
    for i in range(len(base) - 1):
        f = bm.faces.new((vb[i], vb[i + 1], vt[i + 1], vt[i]))
        f.material_index = mat
        f.smooth = True
        for l, uv in zip(f.loops, ((us[i], 0), (us[i + 1], 0), (us[i + 1], 1), (us[i], 1))):
            l[uvl].uv = uv


def _pole(bm, uvl, a, b, r0, r1, sides, segs, rnd, bend=0.03):
    """A slightly crooked branch from a to b, thinner towards b."""
    pts = []
    side = (b - a).cross(Vector((0, 0, 1)))
    side = side.normalized() if side.length > 1e-4 else Vector((1, 0, 0))
    k = rnd.uniform(-1, 1) * bend * (b - a).length
    for i in range(segs + 1):
        t = i / segs
        pts.append(a.lerp(b, t) + side * math.sin(t * math.pi) * k + Vector((0, 0, rnd.uniform(-0.01, 0.01))))
    radii = [r0 + (r1 - r0) * i / segs for i in range(segs + 1)]
    emit_tube(bm, uvl, pts, lambda i, ang: radii[i], sides, 0, tile=0.5)


def lean_to_mesh(name, lod, seed=5):
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    sides = (6, 4, 3)[lod]
    segs = (4, 2, 1)[lod]
    ridge_z = LT_H
    # two forked posts at the front, a little splayed, the fork stub holding the ridge
    for sx in (-1, 1):
        foot = Vector((sx * (LT_W / 2 - 0.25), -0.05, -0.15))
        top = Vector((sx * (LT_W / 2 - 0.3), 0.0, ridge_z + 0.12))
        _pole(bm, uvl, foot, top, 0.045, 0.035, sides, segs, rnd, 0.01)
        if lod < 2:
            fork = top + Vector((sx * 0.12, -0.03, 0.2))
            _pole(bm, uvl, top - Vector((0, 0, 0.12)), fork, 0.03, 0.018, sides, 1, rnd, 0.0)
    # ridge pole lying in the forks
    _pole(bm, uvl, Vector((-LT_W / 2 - 0.1, 0.02, ridge_z + 0.02)), Vector((LT_W / 2 + 0.1, 0.02, ridge_z - 0.03)),
          0.05, 0.04, sides, segs + 1, rnd, 0.02)
    # rafters: branches leaning on the ridge, butt in the ground behind, tip sticking up past the ridge
    n_raft = (11, 8, 5)[lod]
    for i in range(n_raft):
        x = -LT_W / 2 + 0.12 + (LT_W - 0.24) * i / (n_raft - 1) + rnd.uniform(-0.05, 0.05)
        butt = Vector((x + rnd.uniform(-0.1, 0.1), LT_D + rnd.uniform(-0.1, 0.1), -0.05))
        rest = Vector((x, 0.05, ridge_z + 0.05))
        tip = rest + (rest - butt).normalized() * rnd.uniform(0.12, 0.3)
        _pole(bm, uvl, butt, tip, rnd.uniform(0.028, 0.036), 0.014, sides, segs, rnd)
    # a few branches leaning against each open side, so the ends are half closed
    if lod < 2:
        for sx in (-1, 1):
            for j in range(3):
                t = (j + 1) / 4
                top = Vector((sx * (LT_W / 2 - 0.05), 0.15 + t * 0.4, ridge_z * (1 - t * 0.6)))
                foot = Vector((sx * (LT_W / 2 + 0.35), top.y + rnd.uniform(-0.2, 0.2), -0.05))
                _pole(bm, uvl, foot, top, 0.022, 0.012, sides, 1, rnd)
    # thatch: rows of boughs from the ridge down to the ground, overlapping like shingles, tips pointing down
    slope = Vector((0, LT_D, -ridge_z))
    slope_len = slope.length
    down = slope.normalized()
    across = Vector((1, 0, 0))
    roof_n = across.cross(down).normalized()
    if roof_n.z < 0:
        roof_n = -roof_n
    keep = (1.0, 0.55, 0.3)[lod]
    scale = (1.45, 1.75, 2.2)[lod]
    w, h = CARD_W * scale, CARD_H * scale
    rows = max(2, int(slope_len / (h * (0.28, 0.4, 0.55)[lod])))
    cols = max(3, int(LT_W / (w * (0.38, 0.5, 0.7)[lod])))
    top = Vector((0, 0.0, ridge_z + 0.1))
    for layer in range((3, 2, 1)[lod]):
        for r in range(rows):
            for c in range(cols):
                first = layer == 0 and r == 0 and c < 2   # every LOD keeps both foliage slots (Unity maps slots by order)
                if rnd.random() > keep and not first:
                    continue
                s = (r / max(1, rows - 1)) * (slope_len - h * 0.55) + rnd.uniform(-0.05, 0.05)
                x = -LT_W / 2 + w * 0.3 + (LT_W - w * 0.6) * (c + 0.5 * ((r + layer) % 2)) / cols + rnd.uniform(-0.06, 0.06)
                p = top + down * s + Vector((x, 0, 0)) + roof_n * (0.05 + 0.035 * layer + rnd.uniform(0, 0.02))
                roll = math.radians(rnd.uniform(-22, 22))
                d = (down * math.cos(roll) + across * math.sin(roll)).normalized()
                a = roof_n.cross(d).normalized()
                birch = (c == 0) if first else rnd.random() < 0.3
                _card(bm, uvl, p, d, a, w * rnd.uniform(0.9, 1.1), h * rnd.uniform(0.9, 1.1), rnd.randrange(2),
                      2 if birch else 1, lod == 0, roof_n)
    # bed of leaves on the floor under the roof
    for i in range((12, 6, 0)[lod]):
        p = Vector((rnd.uniform(-LT_W / 2 + 0.3, LT_W / 2 - 0.3), rnd.uniform(0.3, LT_D * 0.65), 0.02 + i * 0.002))
        a = rnd.uniform(0, math.tau)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        _card(bm, uvl, p, d, Vector((0, 0, 1)).cross(d), CARD_W * 1.3, CARD_H * 1.3, rnd.randrange(2),
              2 if rnd.random() < 0.6 else 1, False, Vector((0, 0, 1)))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for mn in LT_MATS:
        me.materials.append(_lt_material(mn))
    return me


def _clear_named(prefix):
    for o in list(bpy.data.objects):
        if o.name.startswith(prefix):
            bpy.data.objects.remove(o, do_unlink=True)
    for me in list(bpy.data.meshes):
        if me.name.startswith(prefix) and me.users == 0:
            bpy.data.meshes.remove(me)


def build_lean_to():
    _clear_named("SM_LeanTo")
    objs = [link(bpy.data.objects.new("SM_LeanTo_LOD%d" % l, lean_to_mesh("SM_LeanTo_LOD%d" % l, l))) for l in range(3)]
    export_fbx(objs, "Structures/SM_LeanTo.fbx")
    for o in objs[1:]:
        o.hide_set(True)
        o.hide_render = True
    return {"tris": [tris(o) for o in objs], "size": tuple(round(d, 2) for d in objs[0].dimensions)}


def build_leaves_item(seed=11):
    """A loose handful of leafy twigs: a few birch cards crossed over each other."""
    _clear_named("SM_Item_Leaves")
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    for i in range(5):
        a = math.radians(rnd.uniform(-35, 35))
        d = Vector((math.sin(a), math.cos(a), 0.0))
        p = Vector((rnd.uniform(-0.02, 0.02), -0.13, 0.01 + i * 0.006))
        _card(bm, uvl, p, d, Vector((0, 0, 1)).cross(d), CARD_W * 0.55, CARD_H * 0.5, i % 2, 0, i % 2 == 0,
              Vector((0, 0, 1)))
    me = bpy.data.meshes.new("SM_Item_Leaves")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(_lt_material("Foliage_Birch"))
    o = link(bpy.data.objects.new("SM_Item_Leaves", me))
    export_fbx([o], "Items/SM_Item_Leaves.fbx")
    return {"tris": tris(o), "size": tuple(round(d, 2) for d in o.dimensions)}


def lean_to_shot(path, name="SM_LeanTo_LOD0", loc=(2.6, -3.6, 1.6)):
    stage()
    hide_except(bpy.data.objects[name])
    cam = bpy.data.objects.get("LE_LtCam") or link(bpy.data.objects.new("LE_LtCam", bpy.data.cameras.new("LE_LtCam")))
    cam.location = loc
    target = bpy.data.objects[name].matrix_world @ (sum((Vector(c) for c in bpy.data.objects[name].bound_box), Vector()) / 8)
    cam.rotation_euler = (target - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 800, 600
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def hide_tent_mesh(name, lod, seed=7):
    """Hide tent (#72): six poles tied at the top, hides stretched round them, the door towards -Y."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    sides, segs = (6, 4, 3)[lod], (3, 2, 1)[lod]
    base_r, top, cover_h, door = 1.55, 2.15, 1.9, math.radians(27)
    n = 6
    angles = [-math.pi / 2 + math.tau * (i + 0.5) / n for i in range(n)]   # the door sits between two poles
    for a in angles:
        out = Vector((math.cos(a), math.sin(a), 0))
        foot = out * (base_r + 0.04) + Vector((0, 0, -0.1))
        cross = Vector((0, 0, top)) + Vector((rnd.uniform(-0.03, 0.03), rnd.uniform(-0.03, 0.03), 0))
        tip = cross + (cross - foot).normalized() * rnd.uniform(0.25, 0.45)
        _pole(bm, uvl, foot, tip, 0.04, 0.02, sides, segs + 1, rnd, 0.008)
    cols, rows = (6, 3, 1)[lod], (6, 3, 1)[lod]     # per wall between two poles

    def point(i, u, v):
        a = angles[i] + u * math.tau / n
        sag = math.sin(u * math.pi)
        # between poles the hide is straight (a chord) and hangs in a little
        p0 = Vector((math.cos(angles[i]), math.sin(angles[i]), 0))
        p1 = Vector((math.cos(angles[i] + math.tau / n), math.sin(angles[i] + math.tau / n), 0))
        flat = p0.lerp(p1, u).length
        r = base_r * (1 - v * cover_h / top) * (flat - 0.035 * sag * math.sin(v * math.pi))
        return Vector((math.cos(a) * r, math.sin(a) * r, v * cover_h + (0.02 * sag if v == 0 else 0)))

    for i in range(n):
        front = i == n - 1                     # the wall that straddles -Y holds the door
        tone = rnd.uniform(0, 1)
        for c in range(cols):
            u0, u1 = c / cols, (c + 1) / cols
            for r in range(rows):
                v0, v1 = r / rows, (r + 1) / rows
                q = [point(i, u0, v0), point(i, u1, v0), point(i, u1, v1), point(i, u0, v1)]
                mid = sum(q, Vector()) / 4
                if front and mid.z < 1.35 and abs(math.atan2(mid.x, -mid.y)) < door:
                    continue
                # only the bare leather strip at the top of the hide texture, the fur is turned in
                lo, hi = (0.82, 0.98) if r % 2 == 0 else (0.98, 0.82)
                uv = [(u0 / 2 + tone, lo), (u1 / 2 + tone, lo), (u1 / 2 + tone, hi), (u0 / 2 + tone, hi)]
                for inside in (False, True):   # two skins: the hide is seen from within too
                    pts = [p * 0.985 if inside else p for p in q]
                    order = (3, 2, 1, 0) if inside else (0, 1, 2, 3)
                    f = bm.faces.new([bm.verts.new(pts[k]) for k in order])
                    f.material_index = 1
                    f.smooth = False
                    for l, k in zip(f.loops, order):
                        l[uvl].uv = uv[k]
    # the lashing where the poles cross
    if lod < 2:
        for k in range(3):
            z = top - 0.1 + k * 0.035
            ring = [Vector((math.cos(t) * 0.085, math.sin(t) * 0.085, z)) for t in (math.tau * j / 8 for j in range(9))]
            emit_tube(bm, uvl, ring, lambda i, ang: 0.016, 4, 0, tile=0.3)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for mn in ("Bark_Spruce", "Item_Hide"):
        me.materials.append(_lt_material(mn))
    return me


def build_hide_tent():
    _clear_named("SM_HideTent")
    objs = [link(bpy.data.objects.new("SM_HideTent_LOD%d" % l, hide_tent_mesh("SM_HideTent_LOD%d" % l, l))) for l in range(3)]
    export_fbx(objs, "Structures/SM_HideTent.fbx")
    for o in objs[1:]:
        o.hide_set(True)
        o.hide_render = True
    return {"tris": [tris(o) for o in objs], "size": tuple(round(d, 2) for d in objs[0].dimensions)}


print("le_shelter loaded")
