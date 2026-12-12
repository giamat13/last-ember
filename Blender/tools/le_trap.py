"""Traps (#69): digging stick, hare snare, covered pit. Loaded by le_all.py after le_items (uses its helpers). Z is up."""


def _plain(name, dark, light, scale=14.0, rough=0.95):
    """A noisy two-tone material, enough to bake earth and dry grass from."""
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    noise_n = nt.nodes.new("ShaderNodeTexNoise")
    noise_n.inputs["Scale"].default_value = scale
    noise_n.inputs["Detail"].default_value = 8.0
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.35, (*dark, 1.0)
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.68, (*light, 1.0)
    coord = nt.nodes.new("ShaderNodeTexCoord")
    nt.links.new(coord.outputs["Object"], noise_n.inputs["Vector"])
    nt.links.new(noise_n.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = rough
    return m


def item_digging_stick(seed=61):
    """A 0.9 m stick (along +y), its front end scraped to a blunt chisel point."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 18
    pts = [Vector((math.sin(k * 0.35) * 0.006, -0.45 + 0.9 * k / n, 0.0)) for k in range(n + 1)]
    radii = [0.019 if k < n - 3 else 0.019 * (n - k) / 3 + 0.003 for k in range(n + 1)]
    emit_log(bm, uvl, pts, radii, 10, 0, rnd)
    for f in bm.faces:
        if f.calc_center_median().y > 0.30:
            f.material_index = 1  # bare wood where it was scraped
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Item_DiggingStick", bm, [stick_material("SRC_DigBark"), shaft_material("SRC_DigWood")], 45)
    _bake_item("Item_DiggingStick", ob, 512, max_smooth=0.25)
    return ob


def prop_snare(seed=62):
    """A notched stake in the ground and a cord running to a noose held open at hare-head height."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    emit_log(bm, uvl, [Vector((-0.26, 0.0, -0.03 + 0.31 * k / 5)) for k in range(6)], [0.022, 0.022, 0.021, 0.02, 0.018, 0.014], 8, 0, rnd)
    emit_log(bm, uvl, [Vector((0.135, 0.0, -0.02 + 0.2 * k / 3)) for k in range(4)], [0.008, 0.007, 0.006, 0.004], 6, 0, rnd)
    noose = [Vector((0.02 + 0.11 * math.cos(t / 24 * TAU), 0.006 * math.sin(t / 8 * TAU), 0.135 + 0.11 * math.sin(t / 24 * TAU))) for t in range(25)]
    emit_tube(bm, uvl, noose, lambda k, _a: 0.0045, 5, 1)
    lead = [Vector((-0.26, 0.0, 0.2)).lerp(Vector((-0.09, 0.0, 0.135)), k / 8) + Vector((0.0, 0.0, -0.02 * math.sin(k / 8 * math.pi))) for k in range(9)]
    emit_tube(bm, uvl, lead, lambda k, _a: 0.0045, 5, 1)
    emit_tube(bm, uvl, [Vector((0.13, 0.0, 0.17)), Vector((0.13, 0.0, 0.245)), noose[6]], lambda k, _a: 0.0025, 5, 1)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_Snare", bm, [stick_material("SRC_SnareStake"), sinew_material("SRC_SnareCord", -9.0, 9.0)], 45)
    _bake_item("Snare", ob, 512, max_smooth=0.2)
    export_fbx([ob], "Props/SM_Snare.fbx")
    return ob


def prop_pit_cover(seed=63):
    """Thin branches laid across a 3.2 m hole, strewn with dry grass."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    R = 1.6
    for i in range(18):
        along_x = i % 2 == 0
        off = -R * 0.9 + 1.8 * R * (i // 2) / 8 + rnd.uniform(-0.06, 0.06)
        half = math.sqrt(max(0.1, R * R - off * off)) * rnd.uniform(0.95, 1.08)
        z = 0.05 if along_x else 0.075
        pts = []
        for k in range(7):
            t = -half + 2 * half * k / 6
            w = off + rnd.uniform(-0.035, 0.035)
            pts.append(Vector((t, w, z) if along_x else (w, t, z)))
        emit_log(bm, uvl, pts, [0.028 - 0.002 * k for k in range(7)], 7, 0, rnd)
    for i in range(520):
        a, rr = rnd.uniform(0, TAU), math.sqrt(rnd.random()) * R
        c = Vector((math.cos(a) * rr, math.sin(a) * rr, 0.095 + rnd.uniform(0.0, 0.04)))
        d = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), 0.0)).normalized() * rnd.uniform(0.12, 0.26)
        emit_tube(bm, uvl, [c - d, c + Vector((0, 0, rnd.uniform(0.0, 0.035))), c + d], lambda k, _a: 0.009 if k == 1 else 0.002, 3, 1)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_PitCover", bm, [stick_material("SRC_PitBranch"), _plain("SRC_PitGrass", (0.13, 0.09, 0.03), (0.42, 0.32, 0.12), 3.0)], 45)
    _bake_item("PitCover", ob, 1024, max_smooth=0.15)
    export_fbx([ob], "Props/SM_PitCover.fbx")
    return ob


def prop_pit_hole(seed=64):
    """The dug pit: a dark opening with a low, lumpy bank of earth round it (the ground itself is not cut)."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    seg = 48
    profile = [(0.0, 0.012, 1), (0.9, 0.014, 1), (1.4, 0.02, 1), (1.55, 0.06, 0), (1.68, 0.17, 0), (1.85, 0.2, 0), (2.05, 0.09, 0), (2.25, -0.02, 0)]
    rings = []
    for r, z, _m in profile[1:]:
        ring = []
        for j in range(seg):
            a = j / seg * TAU
            lump = noise.noise(Vector((math.cos(a) * 3 + r * 2, math.sin(a) * 3, seed)))
            bank = 1.0 if r > 1.45 else 0.0
            rr = r * (1.0 + 0.07 * lump * (0.4 + bank))
            ring.append(bm.verts.new((math.cos(a) * rr, math.sin(a) * rr, z + 0.07 * lump * bank * max(0.0, z) / 0.2)))
        rings.append(ring)
    mid = bm.verts.new((0.0, 0.0, 0.012))
    for j in range(seg):
        k = (j + 1) % seg
        bm.faces.new((mid, rings[0][j], rings[0][k])).material_index = 1
        for i in range(len(rings) - 1):
            bm.faces.new((rings[i][j], rings[i + 1][j], rings[i + 1][k], rings[i][k])).material_index = profile[i + 2][2]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _new("SM_PitHole", bm, [_plain("SRC_PitEarth", (0.045, 0.025, 0.012), (0.17, 0.11, 0.06), 6.0),
                                 _plain("SRC_PitDark", (0.0015, 0.001, 0.0007), (0.012, 0.008, 0.005), 3.0, 1.0)])
    _bake_item("PitHole", ob, 1024, max_smooth=0.1)
    export_fbx([ob], "Props/SM_PitHole.fbx")
    return ob


def build_traps():
    stick = item_digging_stick()
    export_fbx([stick], "Items/SM_Item_DiggingStick.fbx")
    obs = [stick, prop_snare(), prop_pit_cover(), prop_pit_hole()]
    return {o.name: tris(o) for o in obs}


def trap_shot(path, name, dist):
    stage()
    hide_except(bpy.data.objects[name])
    cam = bpy.data.objects.get("LE_TrapCam") or link(bpy.data.objects.new("LE_TrapCam", bpy.data.cameras.new("LE_TrapCam")))
    cam.location = (dist * 0.55, -dist * 0.75, dist * 0.6)
    cam.rotation_euler = (math.radians(57), 0, math.radians(36))
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 640, 480
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


ITEMS["digging_stick"] = item_digging_stick
print("le_trap loaded")
