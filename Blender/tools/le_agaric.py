"""Fly agaric (Amanita muscaria) for the vision mushroom: grows under birch and spruce in late summer and autumn.
- Plants/SM_Flower_FlyAgaric.fbx: a little leaf litter (_LOD0.._LOD2) and a cluster of three mushrooms
  (_Bloom_LOD0.._LOD2: an open cap, a dome and a button), same layout as the flowers of le_bog.py so the
  mushrooms can be hidden once picked.
- Items/SM_Item_FlyAgaric.fbx: one picked mushroom lying on its side.
All share one baked texture, T_Flower_FlyAgaric_*. Loaded by le_all.py (after le_bog.py)."""
import bpy, bmesh, math, random
from mathutils import Vector, Matrix


def agaric_cap_material(name):
    """Scarlet cap with orange patches, white wart flecks (a voronoi of small dots), a slight gloss."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    red = ramp(nt, noise3(nt, v, 30.0, 3.0).outputs['Fac'], [(0.3, (0.42, 0.02, 0.01)), (0.55, (0.6, 0.05, 0.02)), (0.85, (0.72, 0.2, 0.03))])
    col = red
    wv = vor3(nt, v, 75.0)
    wart = mrange(nt, wv.outputs['Distance'], 0.22, 0.12, smooth=True)
    sel = mrange(nt, noise3(nt, v, 14.0, 2.0).outputs['Fac'], 0.35, 0.5)
    wart = _m(nt, 'MULTIPLY', wart, sel)
    col = mixc(nt, wart, col, (0.86, 0.84, 0.74))
    h = _m(nt, 'MULTIPLY', wart, 0.8)
    finish(nt, bsdf, col, 0.45, h, 0.6, 0.0012)
    return m


def agaric_stem_material(name):
    """Off-white stem and skirt, faintly scaly, browner towards the bulb."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    n = noise3(nt, ocoords(nt, (60.0, 60.0, 12.0)), 1.0, 3.0)
    col = ramp(nt, n.outputs['Fac'], [(0.3, (0.7, 0.66, 0.56)), (0.7, (0.84, 0.81, 0.72))])
    finish(nt, bsdf, col, 0.75, n.outputs['Fac'], 0.3, 0.0008)
    return m


def litter_material(name):
    """Brown leaf litter and moss."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    n = noise3(nt, v, 25.0, 4.0)
    col = ramp(nt, n.outputs['Fac'], [(0.3, (0.12, 0.09, 0.05)), (0.55, (0.22, 0.15, 0.07)), (0.75, (0.16, 0.2, 0.07))])
    finish(nt, bsdf, col, 0.9, n.outputs['Fac'], 0.4, 0.002)
    return m


def _revolve(bm, profile, seg, mat, at, tilt=Vector((0, 0, 1)), wob=0.0, rnd=None):
    """Surface of revolution of profile [(r, z)...] about tilt, placed at 'at'. Ends with r=0 are closed points."""
    rot = Vector((0, 0, 1)).rotation_difference(tilt.normalized()).to_matrix()
    rings = []
    for r, z in profile:
        if r <= 1e-5:
            rings.append([bm.verts.new(at + rot @ Vector((0, 0, z)))])
            continue
        ring = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            rr = r * (1.0 + (wob * math.sin(a * 3 + (rnd.random() * 6 if rnd else 0)) if wob else 0.0))
            ring.append(bm.verts.new(at + rot @ Vector((math.cos(a) * rr, math.sin(a) * rr, z))))
        rings.append(ring)
    faces = []
    for a, b in zip(rings, rings[1:]):
        if len(a) == 1:
            for i in range(seg):
                faces.append(bm.faces.new((a[0], b[(i + 1) % seg], b[i])))
        elif len(b) == 1:
            for i in range(seg):
                faces.append(bm.faces.new((a[i], a[(i + 1) % seg], b[0])))
        else:
            for i in range(seg):
                j = (i + 1) % seg
                faces.append(bm.faces.new((a[i], a[j], b[j], b[i])))
    for f in faces:
        f.material_index = mat
        f.smooth = True
    return faces


def _mushroom(bm, at, height, cap_r, open01, tilt, rnd, seg=20):
    """Stem with a bulb and a hanging skirt, cap from a closed dome (open01=0) to a flat plate (1)."""
    # stem: bulb at the foot, thin under the cap
    sr = cap_r * 0.22
    stem = [(0.0, 0.0), (sr * 1.5, 0.005), (sr * 1.6, height * 0.12), (sr * 1.05, height * 0.3), (sr, height * 0.95), (0.0, height * 0.96)]
    _revolve(bm, stem, seg // 2, 1, at, tilt)
    # skirt (annulus) hanging from the top of the stem
    if open01 > 0.3:
        sk = [(sr * 1.02, height * 0.85), (sr * 1.9, height * 0.78), (sr * 2.0, height * 0.72), (sr * 1.02, height * 0.8)]
        _revolve(bm, sk, seg // 2, 1, at, tilt)
    # cap: underside (gills, stem material) then the dome
    dome = 0.85 - 0.55 * open01
    top = height + cap_r * dome
    prof = [(0.0, height * 0.97), (cap_r * 0.95, height + cap_r * 0.02 - cap_r * 0.15 * (1 - open01))]
    gills = _revolve(bm, prof, seg, 1, at, tilt)
    capp = [(cap_r * 0.95, height + cap_r * 0.02 - cap_r * 0.15 * (1 - open01))]
    for k in range(1, 7):
        t = k / 6
        a = t * math.pi / 2
        capp.append((cap_r * math.cos(a) * (1 + 0.04 * (1 - t)), height + cap_r * dome * math.sin(a)))
    capp[-1] = (0.0, top)
    _revolve(bm, capp, seg, 0, at, tilt, wob=0.03, rnd=rnd)
    # a few raised warts on top
    rot = Vector((0, 0, 1)).rotation_difference(tilt.normalized()).to_matrix()
    for _ in range(int(6 + 10 * cap_r / 0.06)):
        a, t = rnd.uniform(0, 2 * math.pi), math.sqrt(rnd.uniform(0.05, 0.85))
        ang = (1 - t) * math.pi / 2
        p = Vector((math.cos(a) * cap_r * math.cos(ang), math.sin(a) * cap_r * math.cos(ang), height + cap_r * dome * math.sin(ang)))
        nrm = Vector((math.cos(a) * math.cos(ang), math.sin(a) * math.cos(ang), math.sin(ang) / max(dome, 0.2))).normalized()
        w = cap_r * rnd.uniform(0.05, 0.08)
        _revolve(bm, [(0.0, -w * 0.2), (w, 0.0), (w * 0.6, w * 0.4), (0.0, w * 0.5)], 5, 2, at + rot @ p, rot @ nrm)


def _litter(bm, rnd, n=7, R=0.16):
    """Fallen leaves: small bent quads flat on the ground."""
    for _ in range(n):
        a, r = rnd.uniform(0, 2 * math.pi), R * math.sqrt(rnd.random())
        c = Vector((math.cos(a) * r, math.sin(a) * r, 0.004))
        yaw = rnd.uniform(0, math.pi)
        d, s = Vector((math.cos(yaw), math.sin(yaw), 0)), Vector((-math.sin(yaw), math.cos(yaw), 0))
        L, W = rnd.uniform(0.03, 0.05), rnd.uniform(0.015, 0.025)
        vs = [bm.verts.new(c + d * L), bm.verts.new(c + s * W + Vector((0, 0, 0.004))), bm.verts.new(c - d * L), bm.verts.new(c - s * W + Vector((0, 0, 0.004)))]
        bm.faces.new(vs).material_index = 3


def build_fly_agaric(seed=71):
    rnd = random.Random(seed)
    mats = [agaric_cap_material("SRC_AgaricCap"), agaric_stem_material("SRC_AgaricStem"),
            agaric_stem_material("SRC_AgaricWart"), litter_material("SRC_Litter")]
    bm = bmesh.new()
    part = bm.faces.layers.int.new("part")  # 1 = litter, 2 = the big mushroom (the bake leaves one material)
    # three of different ages, leaning a little; the first is the one that becomes the picked item
    for k, (at, h, r, o, tilt) in enumerate(((Vector((0.0, 0.0, 0.0)), 0.15, 0.065, 0.9, Vector((0.05, 0.02, 1))),
                                            (Vector((0.09, 0.05, 0.0)), 0.1, 0.045, 0.4, Vector((0.12, 0.05, 1))),
                                            (Vector((-0.06, 0.07, 0.0)), 0.035, 0.03, 0.0, Vector((-0.1, 0.06, 1))))):
        n0 = len(bm.faces)
        _mushroom(bm, at, h, r, o, tilt, rnd)
        if k == 0:
            bm.faces.ensure_lookup_table()
            for i in range(n0, len(bm.faces)):
                bm.faces[i][part] = 2
    n0 = len(bm.faces)
    _litter(bm, rnd)
    bm.faces.ensure_lookup_table()
    for i in range(n0, len(bm.faces)):
        bm.faces[i][part] = 1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    _clear("SM_FlyAgaric_Bake")
    ob = mesh_object("SM_FlyAgaric_Bake", bm, collection("Props"))
    for m in mats:
        ob.data.materials.append(m)
    shade_smooth(ob)
    _bake_item("Flower_FlyAgaric", ob, 512, max_smooth=0.4, ao_strength=0.5)
    baked = ob.data.materials[0]
    # split: litter (material 3) is the plant that stays; mushrooms are the bloom that is picked
    coll = collection("Props")
    objs = []
    for lod, ratio in enumerate((1.0, 0.45, 0.2)):
        for suffix, litter in (("", True), ("_Bloom", False)):
            name = "SM_Flower_FlyAgaric%s_LOD%d" % (suffix, lod)
            _clear(name)
            me = ob.data.copy()
            o = bpy.data.objects.new(name, me)
            coll.objects.link(o)
            b2 = bmesh.new(); b2.from_mesh(me)
            lay = b2.faces.layers.int["part"]
            bmesh.ops.delete(b2, geom=[f for f in b2.faces if (f[lay] == 1) != litter], context='FACES')
            b2.to_mesh(me); b2.free()
            me.materials.clear(); me.materials.append(baked)
            if ratio < 1.0 and suffix == "_Bloom":
                decimate(o, ratio)
            objs.append(o)
    export_fbx(objs, "Plants/SM_Flower_FlyAgaric.fbx")
    # the picked one: the big open mushroom, lying on its side
    _clear("SM_Item_Flower_FlyAgaric")
    me = ob.data.copy()
    it = bpy.data.objects.new("SM_Item_Flower_FlyAgaric", me)
    collection("Items").objects.link(it)
    b3 = bmesh.new(); b3.from_mesh(me)
    lay = b3.faces.layers.int["part"]
    bmesh.ops.delete(b3, geom=[f for f in b3.faces if f[lay] != 2], context='FACES')
    bmesh.ops.rotate(b3, verts=b3.verts, cent=Vector((0, 0, 0)), matrix=Matrix.Rotation(math.radians(80), 3, 'X'))
    zmin = min(v.co.z for v in b3.verts)
    for v in b3.verts:
        v.co.z -= zmin
    b3.to_mesh(me); b3.free()
    me.materials.clear(); me.materials.append(baked)
    export_fbx([it], "Items/SM_Item_Flower_FlyAgaric.fbx")
    ob.hide_set(True); ob.hide_render = True
    return {o.name: tris(o) for o in objs + [it]}


print("le_agaric loaded")
