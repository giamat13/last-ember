"""Fishing and tier-4 hand items: grass string, bone, bone fish hook, fishing rod, stone-tipped spear.
Loaded by le_all.py after le_items / le_fiber (uses their helpers)."""


def bone_material(name):
    """Fresh-scraped long bone: ivory with yellowed grain, dirty pores and darker joint ends."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    g = noise3(nt, ocoords(nt, (60.0, 4.0, 60.0)), 1.0, 5.0, 0.6)
    col = ramp(nt, g.outputs['Fac'], [(0.35, (0.42, 0.35, 0.24)), (0.65, (0.62, 0.54, 0.4))])
    pores = vor3(nt, v, 260.0)
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, pores.outputs['Distance'], 0.08, 0.02), 0.6), col, (0.25, 0.19, 0.12))
    dirt = noise3(nt, v, 14.0, 4.0)
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, dirt.outputs['Fac'], 0.55, 0.7, smooth=True), 0.5), col, (0.3, 0.22, 0.13))
    h = _m(nt, 'ADD', g.outputs['Fac'], _m(nt, 'MULTIPLY', pores.outputs['Distance'], 0.5))
    finish(nt, bsdf, col, 0.72, h, 0.4, 0.0008)
    return m


def item_string(seed=11):
    """A small hank of thin twisted grass string - clearly thinner than the rope."""
    me = rope_mesh("SM_Item_String", seed, turns=4.0, coil_r=0.045, rope_r=0.0022, pitch=0.009, sides=6)
    ob = link(bpy.data.objects.new(me.name, me), collection("Items"))
    ob.data.materials.append(rope_material("SRC_String"))
    _bake_item("Item_String", ob, 512, max_smooth=0.12, ao_strength=0.65)
    return ob


def _bone_radius(k, n, r):
    """Shaft radius with knobbly epiphyses swelling at both ends."""
    t = k / n
    return r * (1.0 + 0.9 * max(0.0, 1.0 - t / 0.14) ** 2 + 0.75 * max(0.0, (t - 0.86) / 0.14) ** 2)


def item_bone(seed=12):
    """A split-off leg bone of a hare/wolf, ~17 cm, gently curved, knobbly ends."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 18
    pts = [Vector((math.sin(k / n * math.pi) * 0.008, 0.085 - 0.17 * k / n, 0.0)) for k in range(n + 1)]
    emit_tube(bm, uvl, pts, lambda k, a: _bone_radius(k, n, 0.0085) * (1.0 + 0.12 * math.cos(2 * a + k * 0.3)), 12, 0)
    vs = list(bm.verts)
    _cap(bm, vs[:12], pts[0] + Vector((0.0, 0.009, 0.0)), 0)
    _cap(bm, vs[-12:], pts[-1] - Vector((0.0, 0.009, 0.0)), 0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_Bone", bm, [bone_material("SRC_Bone")], 40)
    _bake_item("Item_Bone", ob, 512, max_smooth=0.45)
    return ob


def _hook_points(scale=1.0, origin=Vector((0.0, 0.0, 0.0))):
    """A J-shaped gorge hook: straight shank with an eye knob at the top (+y), bend and barbless point."""
    pts = [Vector((0.0004 * (6 - k) / 6, 0.028 - 0.03 * k / 6, 0.0)) for k in range(7)]  # tiny lean: perp() fails on an exact axis
    for k in range(1, 9):
        a = math.pi * k / 8
        pts.append(Vector((0.0085 - 0.0085 * math.cos(a), -0.002 - 0.0085 * math.sin(a), 0.0)))
    pts.append(Vector((0.017, 0.006, 0.0)))
    pts.append(Vector((0.0155, 0.012, 0.0)))
    return [origin + p * scale for p in pts]


def emit_hook(bm, uvl, scale, origin, mat):
    pts = _hook_points(scale, origin)
    n = len(pts) - 1
    r = 0.0022 * scale
    emit_tube(bm, uvl, pts, lambda k, a: r * (1.35 if k == 0 else 1.0) * (1.0 - 0.75 * max(0.0, (k - (n - 2)) / 2.0)), 8, mat)
    n0 = len(bm.verts) - 8
    bm.verts.ensure_lookup_table()
    _cap(bm, list(bm.verts)[n0:], pts[-1] + (pts[-1] - pts[-2]).normalized() * r * 0.8, mat)
    bm.verts.ensure_lookup_table()
    _cap(bm, list(bm.verts)[n0 - n * 8:n0 - n * 8 + 8], pts[0] + Vector((0.0, r, 0.0)), mat)


def item_bone_hook(seed=13):
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    emit_hook(bm, uvl, 1.0, Vector((0.0, 0.0, 0.0)), 0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_BoneHook", bm, [bone_material("SRC_Bone")], 40)
    _bake_item("Item_BoneHook", ob, 512, max_smooth=0.45)
    return ob


def item_fishing_rod(seed=14):
    """A 2.2 m whippy willow branch, butt at the origin pointing +y, a grass string tied at the tip
    hanging 0.35 m with a bone hook. In play the cast line is a LineRenderer from the tip (empty 'RodTip')."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 24
    L = 2.2
    pts = [Vector((math.sin(k * 0.6) * 0.004, L * k / n, -0.09 * (k / n) ** 2.2)) for k in range(n + 1)]
    emit_log(bm, uvl, pts, [0.016 - 0.0125 * (k / n) ** 0.8 for k in range(n + 1)], 10, 0, rnd)
    tip = pts[-1]
    # string knotted at the tip; the spare line is wound on the rod above the grip, the hook stuck in the
    # wrap. When cast, the game draws the line from the tip (the vertex farthest from the butt).
    knot = [tip + Vector((0.0, -0.025 + 0.025 * k / 4, 0.0)) for k in range(5)]
    emit_tube(bm, uvl, knot, lambda k, a: 0.0042 + 0.0006 * (k % 2), 8, 1)
    coil = [pts[0] + Vector((0.0, 0.42 + 0.09 * k / 6, 0.0)) for k in range(7)]
    emit_tube(bm, uvl, coil, lambda k, a: 0.0185 + 0.0012 * (k % 2), 10, 1)
    emit_hook(bm, uvl, 0.8, Vector((0.012, 0.47, 0.012)), 2)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_FishingRod", bm, [stick_material("SRC_RodWood"), rope_material("SRC_String"), bone_material("SRC_Bone")])
    _bake_item("Item_FishingRod", ob, 1024, max_smooth=0.2)
    return ob


def item_stone_spear(seed=16):
    """Tier 4: the spear shaft with a longer, finer pressure-flaked flint point, lashed with grass rope."""
    return item_spear(seed, "SM_Item_StoneSpear", (0.024, 0.09, 0.009), rope_material("SRC_Lash"))


ITEMS.update({"string": item_string, "bone": item_bone, "bone_hook": item_bone_hook,
              "fishing_rod": item_fishing_rod, "stone_spear": item_stone_spear})

print("le_fishing loaded")
