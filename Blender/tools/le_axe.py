"""Stone axe (#40) and dried sinew (#37). Loaded by le_all.py after le_items / le_fishing (uses their helpers)."""


def item_stone_axe(seed=31):
    """A 0.6 m wooden haft (along +y) with a knapped flint head set across its top and bound with sinew."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 14
    pts = [Vector((math.sin(k * 0.45) * 0.005, -0.32 + 0.6 * k / n, 0.0)) for k in range(n + 1)]
    radii = [0.0185 - 0.0025 * min(1.0, k / 4.0) + 0.004 * max(0.0, (k - 10) / 4.0) for k in range(n + 1)]  # butt knob, swell under the head
    emit_log(bm, uvl, pts, radii, 12, 0, rnd)
    top = Vector((pts[-1].x, 0.215, 0.0))

    def band(pts_, r):
        emit_tube(bm, uvl, pts_, lambda k, a: r * (1.0 + 0.12 * math.sin(k * 2.1)), 6, 1)

    for j in range(5):  # wraps under and over the head
        for y in (-0.075 + 0.0065 * j, 0.049 + 0.0065 * j):
            band([top + Vector((0.0215 * math.cos(t / 14 * TAU), y + 0.002 * t / 14, 0.0215 * math.sin(t / 14 * TAU))) for t in range(15)], 0.0033)
    for s in (-1.0, 1.0):  # the cross binding over both faces of the head
        for d in (-1.0, 1.0):
            band([top + Vector((s * (0.02 + 0.006 * math.sin(t / 8 * math.pi)), d * (-0.06 + 0.12 * t / 8), -0.022 + 0.044 * t / 8)) for t in range(9)], 0.0032)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    # the head: long axis across the haft, cutting edge towards +z
    head = flint_piece(0.045, 0.085, 0.017, seed + 3, leaf=False, bifacial=True, n_big=9, n_small=34, angles=64, rings=10)
    bmesh.ops.rotate(head, verts=head.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))
    bmesh.ops.rotate(head, verts=head.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'Z'))
    bmesh.ops.translate(head, verts=head.verts, vec=top + Vector((0.0, 0.0, 0.035)))
    hm = bpy.data.meshes.new("tmp_head")
    head.to_mesh(hm)
    head.free()
    hob = link(bpy.data.objects.new("tmp_head", hm), collection("Items"))
    for p in hob.data.polygons:
        p.material_index = 2
    ob = _new("SM_Item_StoneAxe", bm, [shaft_material("SRC_AxeHaft"), sinew_material("SRC_AxeSinew", -9.0, 9.0),
                                       flint_material("SRC_AxeFlint", cortex_y=10.0)])
    for m in ob.data.materials:
        hob.data.materials.append(m)
    select_only(ob, hob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.join()
    select_only(ob)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(30), keep_sharp_edges=False)
    _bake_item("Item_StoneAxe", ob, 2048, max_smooth=0.6)
    return ob


def item_sinew(seed=32):
    """A small bundle of dried sinew: a dozen flat-ish strands, tied once in the middle."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 14
    for i in range(14):
        a, rr = rnd.uniform(0.0, TAU), math.sqrt(rnd.random()) * 0.012
        x, z, ph, ln = math.cos(a) * rr, math.sin(a) * rr, rnd.uniform(0.0, TAU), rnd.uniform(0.07, 0.095)
        pts = []
        for k in range(n + 1):
            t = 2.0 * k / n - 1.0
            spread = 0.45 + 1.3 * t * t  # pinched at the tie, fanning out at the ends
            pts.append(Vector((x * spread + 0.002 * math.sin(k * 0.7 + ph), t * ln, z * spread * 0.7 + 0.0015 * math.cos(k * 0.9 + ph))))
        emit_tube(bm, uvl, pts, lambda k, _a: 0.0024 * max(0.25, 1.0 - abs(2.0 * k / n - 1.0) ** 3), 6, 0)
    for j in range(3):
        ring = [Vector((0.009 * math.cos(t / 12 * TAU), -0.005 + 0.005 * j + 0.001 * t / 12, 0.007 * math.sin(t / 12 * TAU))) for t in range(13)]
        emit_tube(bm, uvl, ring, lambda k, _a: 0.0022, 6, 0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_Sinew", bm, [sinew_material("SRC_SinewBundle", -9.0, 9.0)])
    _bake_item("Item_Sinew", ob, 512, max_smooth=0.45)
    return ob


ITEMS.update({"stone_axe": item_stone_axe, "sinew": item_sinew})
print("le_axe loaded")


def item_log(seed=33):
    """A 1.1 m length of trunk (along +y), bark round it and pale chopped wood at both ends."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 8
    pts = [Vector((math.sin(k * 0.8) * 0.006, -0.55 + 1.1 * k / n, 0.0)) for k in range(n + 1)]
    emit_tube(bm, uvl, pts, lambda k, a: 0.085 * (1.0 + 0.07 * math.sin(a * 3.0 + k * 0.4) + rnd.uniform(-0.025, 0.025)), 16, 0)
    vs = list(bm.verts)
    _cap(bm, vs[:16], pts[0] + Vector((0.0, -0.02, 0.0)), 1)
    _cap(bm, vs[-16:], pts[-1] + Vector((0.0, 0.025, 0.0)), 1)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_Log", bm, [stick_material("SRC_LogBark"), shaft_material("SRC_LogWood")], 45)
    _bake_item("Item_Log", ob, 1024, max_smooth=0.2)
    return ob


ITEMS["log"] = item_log
