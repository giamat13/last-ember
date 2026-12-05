"""Reindeer antler and the bone / antler tools (#82, #137): antler, bone awl, bone needle, antler pick.
Loaded by le_all.py after le_fishing (uses bone_material, rope_material, stick_material, emit_tube, _cap)."""


def antler_material(name):
    """Shed antler: grey-brown, ridged along its length, pale worn tips."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    g = noise3(nt, ocoords(nt, (90.0, 6.0, 90.0)), 1.0, 5.0, 0.65)
    col = ramp(nt, g.outputs['Fac'], [(0.35, (0.2, 0.15, 0.1)), (0.65, (0.38, 0.3, 0.21))])
    dirt = noise3(nt, v, 10.0, 4.0)
    col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, dirt.outputs['Fac'], 0.55, 0.7, smooth=True), 0.5), col, (0.55, 0.5, 0.42))
    finish(nt, bsdf, col, 0.7, g.outputs['Fac'], 0.6, 0.0012)
    return m


def _capped_tube(bm, uvl, pts, rfn, sides, mat):
    n0 = len(bm.verts)
    emit_tube(bm, uvl, pts, rfn, sides, mat)
    bm.verts.ensure_lookup_table()
    vs = list(bm.verts)[n0:]
    _cap(bm, vs[:sides], pts[0] - (pts[1] - pts[0]).normalized() * rfn(0, 0.0) * 0.5, mat)
    _cap(bm, vs[-sides:], pts[-1] + (pts[-1] - pts[-2]).normalized() * rfn(len(pts) - 1, 0.0) * 0.6, mat)


def _antler_mesh(bm, uvl, scale, origin, mat, seed):
    """A beam ~0.7 m (along +y) with a brow tine near the burr and three tines up top, slightly curved."""
    rnd = random.Random(seed)
    n = 16
    L = 0.7 * scale
    beam = [origin + Vector((math.sin(k / n * 2.4) * 0.09 * scale, L * k / n, math.sin(k / n * math.pi) * 0.05 * scale))
            for k in range(n + 1)]
    _capped_tube(bm, uvl, beam, lambda k, a: (0.024 - 0.014 * k / n) * scale * (1.0 + 0.08 * math.cos(3 * a + k)), 10, mat)
    for at, dirv, ln, r in ((0.08, (0.0, 0.25, 1.0), 0.2, 0.013), (0.7, (-1.0, 0.6, 0.2), 0.12, 0.01),
                            (0.85, (1.0, 0.8, 0.0), 0.1, 0.009), (0.95, (-0.6, 0.9, 0.6), 0.08, 0.008)):
        k = int(at * n)
        d = Vector(dirv).normalized()
        m_ = 5
        tine = [beam[k] + (d * (ln * i / m_) + Vector((0, 0, 0.01 * math.sin(i + rnd.random())))) * scale for i in range(m_ + 1)]
        _capped_tube(bm, uvl, tine, lambda i, a, r=r: r * scale * (1.0 - 0.6 * i / m_), 8, mat)
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context='VERTS')


def item_antler(seed=21):
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    _antler_mesh(bm, uvl, 1.0, Vector((0.0, -0.35, 0.0)), 0, seed)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_Antler", bm, [antler_material("SRC_Antler")], 40)
    _bake_item("Item_Antler", ob, 1024, max_smooth=0.4)
    return ob


def item_bone_awl(seed=22):
    """A bone splinter ~12 cm: knobbly joint end as the grip, scraped down to a sharp point."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 14
    pts = [Vector((0.002 * math.sin(k * 0.7), 0.06 - 0.12 * k / n, 0.0)) for k in range(n + 1)]
    _capped_tube(bm, uvl, pts, lambda k, a: (0.0075 * (1.0 + 0.8 * max(0.0, 1.0 - k / 3.0) ** 2) * (1.0 - 0.85 * (k / n) ** 1.6))
                 * (1.0 + 0.1 * math.cos(2 * a)), 10, 0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_BoneAwl", bm, [bone_material("SRC_Bone")], 40)
    _bake_item("Item_BoneAwl", ob, 512, max_smooth=0.45)
    return ob


def item_bone_needle(seed=23):
    """A fine polished needle ~7 cm with a bored eye (a flattened, pinched head)."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 12
    pts = [Vector((0.0004 * k / n, 0.035 - 0.07 * k / n, 0.0)) for k in range(n + 1)]
    _capped_tube(bm, uvl, pts, lambda k, a: 0.0018 * (1.0 - 0.8 * (k / n) ** 2) * (1.0 + (0.6 if k < 2 else 0.0) * abs(math.cos(a))), 8, 0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_BoneNeedle", bm, [bone_material("SRC_Bone")], 40)
    _bake_item("Item_BoneNeedle", ob, 512, max_smooth=0.6)
    return ob


def item_antler_pick(seed=24):
    """A 0.55 m stick handle (along +y) with a heavy antler tine lashed across its top with rope."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 10
    handle = [Vector((math.sin(k * 0.5) * 0.004, -0.3 + 0.55 * k / n, 0.0)) for k in range(n + 1)]
    emit_log(bm, uvl, handle, [0.017 - 0.002 * k / n for k in range(n + 1)], 10, 0, rnd)
    top = handle[-1] + Vector((0.0, -0.03, 0.0))
    m_ = 8
    head = [top + Vector((0.0, 0.025 * math.sin(i / m_ * math.pi), -0.12 + 0.3 * i / m_)) for i in range(m_ + 1)]
    _capped_tube(bm, uvl, head, lambda i, a: 0.024 * (1.0 - 0.8 * max(0.0, (i - 3) / (m_ - 3)) ** 1.3), 10, 1)
    for j in range(3):  # three turns of rope crossing the joint
        ring = [top + Vector((0.026 * math.cos(t / 10 * TAU), -0.015 + 0.012 * j + 0.004 * t / 10, 0.026 * math.sin(t / 10 * TAU)))
                for t in range(11)]
        emit_tube(bm, uvl, ring, lambda k, a: 0.0045, 6, 2)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_AntlerPick", bm, [stick_material("SRC_PickHandle"), antler_material("SRC_Antler"), rope_material("SRC_Lash")])
    _bake_item("Item_AntlerPick", ob, 1024, max_smooth=0.2)
    return ob


ITEMS.update({"antler": item_antler, "bone_awl": item_bone_awl, "bone_needle": item_bone_needle,
              "antler_pick": item_antler_pick})

print("le_antler loaded")
