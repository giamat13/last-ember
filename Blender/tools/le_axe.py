"""Stone axe (#40) and dried sinew (#37). Loaded by le_all.py after le_items / le_fishing (uses their helpers)."""


def item_stone_axe(seed=31):
    """A 0.6 m curved haft (along +y), a knapped flint blade flaring to its edge (+z), bound with sinew, a wrapped grip."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 24
    pts = [Vector((math.sin(k * 0.45) * 0.003, -0.32 + 0.6 * k / n, -0.022 * math.sin(math.pi * k / n))) for k in range(n + 1)]

    def rad(k):
        t = k / n
        return 0.0168 - 0.002 * min(1.0, t * 4) + 0.0045 * max(0.0, (t - 0.68) / 0.32) + 0.004 * max(0.0, 1 - t * 14)

    emit_log(bm, uvl, pts, [rad(k) for k in range(n + 1)], 14, 0, rnd)
    top = Vector((pts[-4].x, 0.212, pts[-4].z))

    def haft_at(y):
        k = max(0.0, min(n - 1e-3, (y + 0.32) / 0.6 * n))
        i = int(k)
        return pts[i].lerp(pts[i + 1], k - i), rad(k)

    def wrap(y0, y1, turns, thick, mat, off=0.001):
        steps = int(turns * 10)
        path = []
        for i in range(steps + 1):
            t = i / steps
            y = y0 + (y1 - y0) * t
            c, r = haft_at(y)
            a = t * turns * TAU
            path.append(Vector((c.x + math.cos(a) * (r + off), y, c.z + math.sin(a) * (r + off))))
        emit_tube(bm, uvl, path, lambda k, _a: thick * (1.0 + 0.12 * math.sin(k * 1.7)), 5, mat)

    wrap(0.136, 0.168, 5, 0.0032, 1)  # sinew under the head
    wrap(0.252, 0.277, 4, 0.0032, 1)  # and above it
    for s in (-1.0, 1.0):  # two strands crossing each face of the head
        for d in (-1.0, 1.0):
            path = []
            for i in range(9):
                t = i / 8
                y = top.y + d * (-0.055 + 0.11 * t)
                c, r = haft_at(min(y, 0.279))
                path.append(Vector((c.x + s * (r + 0.001 + 0.004 * math.sin(t * math.pi)), y, c.z - 0.019 + 0.038 * t)))
            emit_tube(bm, uvl, path, lambda k, _a: 0.0030, 5, 1)
    wrap(-0.285, -0.17, 13, 0.0036, 3, 0.0006)  # leather grip
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    head = flint_piece(0.045, 0.082, 0.019, 41, leaf=False, bifacial=True, n_big=11, n_small=46, angles=56, rings=9)
    for v in head.verts:  # a narrow poll, a flaring blade that thins to a sharp edge (+y before turning)
        t = max(0.0, min(1.0, (v.co.y + 0.082) / 0.164))
        v.co.x *= 0.55 + 0.75 * t * t + 0.05 * t
        v.co.z *= 1.15 - 0.85 * t ** 2.2
    bmesh.ops.rotate(head, verts=head.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))
    bmesh.ops.rotate(head, verts=head.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'Z'))
    bmesh.ops.translate(head, verts=head.verts, vec=top + Vector((0.0, 0.0, 0.034)))
    for v in head.verts:
        v.co.z = top.z + 0.02 + (v.co.z - top.z - 0.02) * 1.12
        v.co.y = top.y + (v.co.y - top.y) * 1.18
    hm = bpy.data.meshes.new("tmp_head")
    head.to_mesh(hm)
    head.free()
    hob = link(bpy.data.objects.new("tmp_head", hm), collection("Items"))
    for p in hob.data.polygons:
        p.material_index = 2
    ob = _new("SM_Item_StoneAxe", bm, [shaft_material("SRC_AxeHaft"), sinew_material("SRC_AxeSinew", -9.0, 9.0),
                                       flint_material("SRC_AxeFlint", cortex_y=10.0), leather_material("SRC_AxeGrip")])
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


def item_fat(seed=34):
    """A lump of raw suet, about 11 cm: knobbly, pale cream, faintly pink, waxy."""
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_icosphere(bm, subdivisions=4, radius=1.0)
    for v in bm.verts:
        d = v.co.normalized()
        r = 1.0 + 0.35 * noise.noise(d * 1.7 + Vector((seed, 0.0, 0.0))) + 0.14 * noise.noise(d * 5.0)
        v.co = Vector((d.x * 0.055 * r, d.y * 0.042 * r, d.z * 0.03 * r))
    m, nt, bsdf = node_mat("SRC_Fat")
    p = ocoords(nt)
    n = noise3(nt, p, 45.0, 4.0)
    col = ramp(nt, n.outputs['Fac'], [(0.3, (0.55, 0.3, 0.22)), (0.45, (0.72, 0.6, 0.4)), (0.75, (0.85, 0.77, 0.58))])
    finish(nt, bsdf, col, 0.42, noise3(nt, p, 130.0, 3.0).outputs['Fac'], 0.6, 0.002)
    ob = _new("SM_Item_Fat", bm, [m])
    _bake_item("Item_Fat", ob, 512, max_smooth=0.6)
    return ob


ITEMS.update({"stone_axe": item_stone_axe, "sinew": item_sinew, "fat": item_fat})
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
