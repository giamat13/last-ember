"""First-person arms from the MakeHuman (CC0) body in Blender/Characters/Humans.blend: real anatomy, photo skin tone,
sharp skin relief (creases at the joints, the fine net of lines, veins, pores), dirt, nails, a hide sleeve and a wolf-fur cuff
made of real tufts. Same names, origin and axes as le_arms.py, so everything the hands hold still fits.

blender -b -Y --python Blender/tools/le_hands.py -- [look|export] [bake size]"""
import math, os, sys
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
exec(open(os.path.join(HERE, "le_all.py")).read(), globals())
exec(open(os.path.join(HERE, "le_photo.py")).read(), globals())
REPO = os.path.dirname(os.path.dirname(HERE))
SHOTS = os.path.join(REPO, "Tools", "dev", "gfx", "shots")
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

PALM = 0.069          # palm centre to the middle knuckle, as in le_arms.py
FINGER = {"index": -0.10, "middle": 0.0, "ring": 0.06, "pinky": 0.15}   # sideways lean (Unity x)
RELAXED = {"index": (12, 46, 68), "middle": (17, 55, 79), "ring": (20, 60, 84), "pinky": (24, 62, 86)}   # total bend of each bone
FIST = {"index": (32, 122, 180), "middle": (34, 126, 186), "ring": (38, 128, 190), "pinky": (44, 130, 192)}
THUMB_RELAXED = [(-0.50, -0.22, 0.84), (-0.27, -0.27, 0.92), (-0.06, -0.38, 0.92)]
THUMB_FIST = [(-0.42, -0.62, 0.66), (0.10, -0.62, 0.78), (0.55, -0.45, 0.70)]
FOREARM_DIR = Vector((0.012, -0.03, -0.42)).normalized()
WRIST_YAW = {"relaxed": 0.0, "fist": -20.0}
# lines drawn on the hand (rest pose, Blender x toward the thumb, y toward the wrist): the three palm folds, three veins on the back
PALM_LINES = [[(.045, -.043), (.022, -.036), (.008, -.012), (.004, .018), (.011, .045)],
              [(.042, -.042), (.012, -.031), (-.016, -.013), (-.038, .004)],
              [(-.045, -.034), (-.017, -.042), (.004, -.051), (.018, -.068)]]
VEINS = [[(.024, -.060), (.013, -.032), (.012, .0), (.021, .045), (.023, .12), (.010, .30)],
         [(-.006, -.062), (-.008, -.034), (.004, -.012), (.013, .006), (.020, .045)],
         [(-.026, -.055), (-.021, -.022), (-.011, .02), (-.019, .08), (-.010, .20), (-.016, .30)]]


def _body():
    path = os.path.join(REPO, "Blender", "Characters", "Humans.blend")
    with bpy.data.libraries.load(path) as (src, dst):
        dst.objects = ["Human", "Human.rig"]
    h, rig = dst.objects
    link(h); link(rig)
    for m in list(h.modifiers):
        h.modifiers.remove(m)
    # the mixed body shape becomes the plain mesh
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(h.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    names = [g.name for g in h.vertex_groups]
    arm = bpy.data.objects.new("arm", me); link(arm)
    arm.matrix_world = h.matrix_world
    for n in names:
        if n not in arm.vertex_groups:
            arm.vertex_groups.new(name=n)
    bpy.data.objects.remove(h)
    # into hand space: fingers -Y, thumb +X, back of the hand +Z, origin in the palm
    b, W = rig.data.bones, rig.matrix_world
    wrist, mid, ind, pin = (W @ b[n].head_local for n in ("hand_r", "middle_01_r", "index_01_r", "pinky_01_r"))
    F = (mid - wrist).normalized()
    T = (ind - pin); T = (T - F * T.dot(F)).normalized()
    U = F.cross(T)
    R = Matrix((T, -F, U))
    M = Matrix.Translation(Vector((0, -PALM, 0)) - R @ mid) @ R.to_4x4()
    for o in (rig, arm):
        o.data.transform(M @ o.matrix_world); o.matrix_world = Matrix()
    rig.data.pose_position = 'REST'; bpy.context.view_layer.update()   # the pose is cached: make it read the moved bones
    rig.data.pose_position = 'POSE'; bpy.context.view_layer.update()
    # keep the right arm below the elbow, body skin only
    body = arm.vertex_groups["body"].index
    ok = {g.index for g in arm.vertex_groups if g.name.endswith("_r")}
    keep = set()
    for v in me.vertices:
        w = {g.group: g.weight for g in v.groups}
        if body in w and sum(x for k, x in w.items() if k in ok) > 0.6 and v.co.y < 0.285 and abs(v.co.x) < 0.2 and abs(v.co.z) < 0.2:
            keep.add(v.index)
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.index not in keep], context='VERTS')
    bm.to_mesh(me); bm.free()
    me.materials.clear()
    me.uv_layers.active.name = "photo"        # where the body's skin picture lies; the game atlas is a second layout
    me.uv_layers.new(name="UVMap", do_init=True); me.uv_layers.active = me.uv_layers["UVMap"]
    return arm, rig


def _attributes(arm, rig):
    """Smooth coordinates for the skin material, taken in the rest pose:
    fco.x = joints passed along the finger (0 knuckle, 1, 2, 3 tip), fco.y = -1 palm side .. 1 back, fco.z = across (-1..1)
    fin = how much this is a finger; rest = position in the rest pose."""
    me, B = arm.data, rig.data.bones
    n = len(me.vertices)
    co = np.empty(n * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    gi = {g.name: g.index for g in arm.vertex_groups}
    wt = {k: np.zeros(n) for k in gi}
    inv = {i: k for k, i in gi.items()}
    for v in me.vertices:
        for g in v.groups:
            wt[inv[g.group]][v.index] = g.weight
    fco = np.zeros((n, 3)); fin = np.zeros(n)
    fco[:, 1] = np.clip(co[:, 2] / 0.014, -1, 1)
    for f in ("index", "middle", "ring", "pinky", "thumb"):
        w = sum(wt["%s_0%d_r" % (f, i)] for i in ((2, 3) if f == "thumb" else (1, 2, 3)))
        me_ = (w > 0.5) & (w >= fin)
        if f == "thumb":
            pts = [B["thumb_01_r"].head_local, B["thumb_02_r"].head_local, B["thumb_03_r"].head_local]
        else:
            pts = [B["%s_0%d_r" % (f, i)].head_local for i in (1, 2, 3)]
        last = np.array(pts[2]); d = last - np.array(pts[1]); d /= np.linalg.norm(d)
        tip = last + d * max(0.012, ((co[me_] - last) @ d).max())
        P = [np.array(p) for p in pts] + [tip]
        best = np.full(n, 1e9); q = np.zeros(n); off = np.zeros((n, 3)); ax = np.zeros((n, 3))
        for i in range(3):
            a, e = P[i], P[i + 1]; L = np.linalg.norm(e - a); u = (e - a) / L
            t = np.clip(((co - a) @ u) / L, 0, 1); o = co - (a + np.outer(t * L, u)); dist = np.linalg.norm(o, axis=1)
            s = dist < best
            best[s] = dist[s]; q[s] = i + t[s]; off[s] = o[s]; ax[s] = u
        up = np.array((0.90, -0.1, 0.45) if f == "thumb" else (0.0, 0.0, 1.0))
        up = up - ax * (ax @ up)[:, None]; up /= np.maximum(np.linalg.norm(up, axis=1), 1e-6)[:, None]
        side = np.cross(ax, up)
        r = np.maximum(best, 1e-5)
        fco[me_, 0] = q[me_]; fco[me_, 1] = ((off * up).sum(1) / r)[me_]; fco[me_, 2] = ((off * side).sum(1) / r)[me_]
        fin = np.where(me_, w, fin)
    for name, kind, data in (("rest", 'FLOAT_VECTOR', co), ("fco", 'FLOAT_VECTOR', fco)):
        me.attributes.new(name, kind, 'POINT').data.foreach_set("vector", data.astype(np.float32).ravel())
    me.attributes.new("fin", 'FLOAT', 'POINT').data.foreach_set("value", fin.astype(np.float32))


def _pose(rig, kind):
    bends = RELAXED if kind == "relaxed" else FIST
    thumb = THUMB_RELAXED if kind == "relaxed" else THUMB_FIST
    pb = rig.pose.bones
    for p in pb:
        p.matrix_basis = Matrix()
    U = lambda d: U2B(Vector(d).normalized())
    yaw = Matrix.Rotation(math.radians(-WRIST_YAW[kind]), 3, 'Z')

    def aim(name, d, up=None):
        """Turn a bone (with its children) so it points along d; up = where its back should face."""
        bpy.context.view_layer.update()
        p = pb[name]; m = p.matrix.copy(); r = m.to_3x3()
        kids = [c for c in p.children if c.name.split("_")[0] == name.split("_")[0]]
        rest = rig.data.bones[name]
        end = kids[0].bone.head_local if kids else rest.tail_local
        ax0 = (end - rest.head_local).normalized()
        cur = (r @ rest.matrix_local.to_3x3().inverted()) @ ax0
        if up is None:
            q = cur.rotation_difference(d).to_matrix()
        else:
            u0 = Vector((0, 0, 1)); u0 = (u0 - ax0 * ax0.dot(u0)).normalized()
            u0 = (r @ rest.matrix_local.to_3x3().inverted()) @ u0
            u1 = (up - d * d.dot(up)).normalized()
            q = Matrix((d, u1, d.cross(u1))).transposed() @ Matrix((cur, u0, cur.cross(u0)))
        p.matrix = Matrix.Translation(m.translation) @ (q @ r).to_4x4()
        bpy.context.view_layer.update()

    # the forearm: seen from the wrist it runs back along FOREARM_DIR; the hand itself stays where it is
    hand0 = pb["hand_r"].matrix.copy()
    aim("lowerarm_r", U(-FOREARM_DIR))
    shift = hand0.translation - pb["hand_r"].matrix.translation
    low = pb["lowerarm_r"]; low.matrix = Matrix.Translation(shift) @ low.matrix
    bpy.context.view_layer.update()
    pb["hand_r"].matrix = Matrix.Translation(hand0.translation) @ (yaw @ hand0.to_3x3()).to_4x4()
    for f, lean in FINGER.items():
        for i in range(3):
            a = math.radians(bends[f][i])
            k = lean * (1.0 - 0.3 * i) * (1.0 if kind == "relaxed" else 0.25)
            aim("%s_0%d_r" % (f, i + 1), yaw @ U((k, -math.sin(a), math.cos(a))), yaw @ U((0, math.cos(a), math.sin(a))))
    for i, d in enumerate(thumb):
        aim("thumb_0%d_r" % (i + 1), yaw @ U(d))


def _posed(arm, rig, kind, name, levels):
    _pose(rig, kind)
    o = duplicate(arm, name)
    a = o.modifiers.new("a", 'ARMATURE'); a.object = rig; a.use_deform_preserve_volume = True
    c = o.modifiers.new("c", 'CORRECTIVE_SMOOTH'); c.iterations = 12; c.factor = 0.5; c.smooth_type = 'LENGTH_WEIGHTED'
    s = o.modifiers.new("s", 'SUBSURF'); s.levels = s.render_levels = levels; s.uv_smooth = 'PRESERVE_BOUNDARIES'
    apply_modifiers(o)
    o.vertex_groups.clear()
    shade_smooth(o)
    return o


def _attr(nt, name):
    a = nt.nodes.new('ShaderNodeAttribute'); a.attribute_name = name
    return a


def skin_photo_material(name):
    m, nt, bsdf = node_mat(name)
    A, S, M_ = (lambda a, b: _m(nt, 'ADD', a, b)), (lambda a, b: _m(nt, 'SUBTRACT', a, b)), (lambda a, b: _m(nt, 'MULTIPLY', a, b))
    rest = _attr(nt, "rest").outputs['Vector']
    sep = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(_attr(nt, "fco").outputs['Vector'], sep.inputs[0])
    q, dors, across = sep.outputs
    fin = _attr(nt, "fin").outputs['Fac']
    def mapped(scale, warp=0.0):
        mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = scale
        nt.links.new(rest, mp.inputs['Vector']); return mp.outputs['Vector']
    img = nt.nodes.new('ShaderNodeTexImage')
    img.image = bpy.data.images.load(os.path.join(REPO, "Assets/_Game/Art/Characters/T_Skin_Male.png"))
    uv = nt.nodes.new('ShaderNodeUVMap'); uv.uv_map = "photo"; nt.links.new(uv.outputs[0], img.inputs[0])
    back = mrange(nt, dors, -0.25, 0.35, smooth=True)
    notfin = S(1.0, fin)
    # nail: a rounded plate on the back of the last bone
    n1 = nt.nodes.new('ShaderNodeCombineXYZ')
    nt.links.new(M_(S(q, 2.77), 4.6), n1.inputs[0]); nt.links.new(M_(across, 1.32), n1.inputs[1])
    sq = nt.nodes.new('ShaderNodeVectorMath'); sq.operation = 'MULTIPLY'; nt.links.new(n1.outputs[0], sq.inputs[0]); nt.links.new(n1.outputs[0], sq.inputs[1])
    ln = nt.nodes.new('ShaderNodeVectorMath'); ln.operation = 'LENGTH'; nt.links.new(sq.outputs[0], ln.inputs[0])
    nd = _m(nt, 'SQRT', ln.outputs['Value'])          # a rounded rectangle, like a nail
    onback = M_(mrange(nt, dors, 0.1, 0.3), mrange(nt, fin, 0.8, 0.95))
    nail = M_(mrange(nt, nd, 1.0, 0.93, smooth=True), onback)
    fold = M_(M_(mrange(nt, nd, 0.93, 1.0), mrange(nt, nd, 1.25, 1.0)), onback)       # dirt line round the nail
    free = M_(nail, mrange(nt, q, 2.915, 2.94))                                       # free edge
    skin = S(1.0, nail)
    # joint creases: a few wavy lines across, each side of a joint; deep single ones on the palm side
    wob = noise3(nt, rest, 260.0, 3.0)
    qw = A(q, M_(S(wob.outputs['Fac'], 0.5), 0.10))
    dj = lambda k: _m(nt, 'ABSOLUTE', S(qw, float(k)))
    near = A(mrange(nt, dj(1), 0.26, 0.05, smooth=True), mrange(nt, dj(2), 0.24, 0.04, smooth=True))
    lines = _m(nt, 'ABSOLUTE', _m(nt, 'SINE', M_(qw, 58.0)))
    lines = mrange(nt, lines, 0.45, 0.0, smooth=True)
    brk = mrange(nt, noise3(nt, rest, 420.0, 2.0).outputs['Fac'], 0.38, 0.55)
    joint = M_(M_(M_(near, lines), M_(brk, fin)), back)
    under = M_(M_(A(mrange(nt, dj(1), 0.035, 0.0, smooth=True), mrange(nt, dj(2), 0.035, 0.0, smooth=True)), S(1.0, back)), M_(fin, mrange(nt, noise3(nt, rest, 190.0, 2.0).outputs['Fac'], 0.35, 0.6)))
    # the net of fine lines, coarser on the back of the hand
    wv = nt.nodes.new('ShaderNodeVectorMath'); wv.operation = 'ADD'
    wn = noise3(nt, rest, 330.0, 2.0); sc_ = nt.nodes.new('ShaderNodeVectorMath'); sc_.operation = 'SCALE'
    nt.links.new(wn.outputs['Color'], sc_.inputs[0]); sc_.inputs['Scale'].default_value = 0.0016
    mp = mapped((1.0, 1.35, 1.0)); nt.links.new(mp, wv.inputs[0]); nt.links.new(sc_.outputs[0], wv.inputs[1])
    cell = vor3(nt, wv.outputs[0], 680.0, 'DISTANCE_TO_EDGE')
    net = mrange(nt, cell.outputs['Distance'], 0.0, 0.16, 1.0, 0.0, smooth=True)
    fine = vor3(nt, wv.outputs[0], 1500.0, 'DISTANCE_TO_EDGE')
    net2 = mrange(nt, fine.outputs['Distance'], 0.0, 0.2, 1.0, 0.0, smooth=True)
    # the folds of the palm and wrist, and the veins on the back
    ys = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(rest, ys.inputs[0]); y = ys.outputs[1]
    wl = M_(S(noise3(nt, rest, 70.0, 3.0).outputs['Fac'], 0.5), 0.010)
    wv2 = nt.nodes.new('ShaderNodeCombineXYZ'); nt.links.new(ys.outputs[0], wv2.inputs[0]); nt.links.new(y, wv2.inputs[1])
    def vec(op, a, b=None, scale=None):
        n = nt.nodes.new('ShaderNodeVectorMath'); n.operation = op
        for k, x in enumerate((a, b)):
            if x is not None:
                if hasattr(x, "is_output"): nt.links.new(x, n.inputs[k])
                else: n.inputs[k].default_value = x
        if scale is not None: nt.links.new(scale, n.inputs['Scale'])
        return n.outputs['Value'] if op in ('DOT_PRODUCT', 'LENGTH') else n.outputs[0]
    def lines_of(lines, width):
        dist = 1.0
        for pts in lines:
            for a, b in zip(pts[:-1], pts[1:]):
                a, b = Vector((*a, 0)), Vector((*b, 0)); L = (b - a).length; d = (b - a) / L
                o = vec('SUBTRACT', wv2.outputs[0], tuple(a))
                t = _m(nt, 'MINIMUM', _m(nt, 'MAXIMUM', vec('DOT_PRODUCT', o, tuple(d)), 0.0), L)
                dist = _m(nt, 'MINIMUM', vec('LENGTH', vec('SUBTRACT', o, vec('SCALE', tuple(d), None, t))), dist)
        return mrange(nt, _m(nt, 'ABSOLUTE', A(dist, M_(wl, 0.35))), 0.0, width, 1.0, 0.0, smooth=True)
    onpalm = M_(M_(S(1.0, back), notfin), mrange(nt, y, 0.052, 0.040))
    wrist = A(mrange(nt, _m(nt, 'ABSOLUTE', S(A(y, wl), 0.047)), 0.0, 0.0011, 1.0, 0.0, smooth=True),
              mrange(nt, _m(nt, 'ABSOLUTE', S(A(y, wl), 0.055)), 0.0, 0.0009, 0.7, 0.0, smooth=True))
    pl = A(M_(lines_of(PALM_LINES, 0.0010), onpalm), M_(wrist, S(1.0, back)))
    small = ridge(nt, noise3(nt, mapped((90.0, 60.0, 30.0)), 1.0, 2.0, 0.5).outputs['Fac'], 0.012)
    pl = _m(nt, 'MINIMUM', A(pl, M_(M_(small, onpalm), 0.35)), 1.0)
    vein = M_(M_(lines_of(VEINS, 0.0034), back), M_(notfin, mrange(nt, noise3(nt, rest, 28.0, 1.0).outputs['Fac'], 0.32, 0.55)))
    scar = ridge(nt, noise3(nt, mapped((30.0, 60.0, 40.0)), 1.0, 0.5).outputs['Fac'], 0.006)
    scar = M_(scar, mrange(nt, noise3(nt, rest, 34.0, 1.0).outputs['Fac'], 0.62, 0.68))
    # ---- colour: photo skin, darkened by sun and wind, redder over the joints and finger tips
    gm = nt.nodes.new('ShaderNodeGamma'); gm.inputs['Gamma'].default_value = 1.0; nt.links.new(img.outputs['Color'], gm.inputs[0])
    col = mixc(nt, 1.0, gm.outputs[0], (0.46, 0.47, 0.46), 'MULTIPLY')
    blot = noise3(nt, rest, 55.0, 4.0)
    col = mixc(nt, M_(mrange(nt, blot.outputs['Fac'], 0.45, 0.72, smooth=True), 0.22), col, (0.28, 0.13, 0.095))
    col = mixc(nt, M_(mrange(nt, noise3(nt, rest, 38.0, 4.0).outputs['Fac'], 0.5, 0.75, smooth=True), 0.25), col, (0.25, 0.165, 0.11))
    red = M_(M_(near, fin), 0.38)
    tip = M_(mrange(nt, q, 2.5, 3.0), M_(fin, 0.30))
    col = mixc(nt, A(red, tip), col, (0.27, 0.115, 0.085))
    col = mixc(nt, M_(vein, 0.07), col, (0.13, 0.12, 0.11))
    fr = vor3(nt, rest, 210.0); frm = mrange(nt, fr.outputs['Distance'], 0.16, 0.06, smooth=True)
    col = mixc(nt, M_(M_(frm, back), M_(mrange(nt, blot.outputs['Fac'], 0.42, 0.6), 0.4)), col, (0.11, 0.055, 0.035))
    col = mixc(nt, M_(S(1.0, back), 0.25), col, (0.36, 0.22, 0.165))
    # dirt sits in every line, and in patches of dust and soot
    grime = mrange(nt, noise3(nt, rest, 21.0, 6.0, 0.65).outputs['Fac'], 0.50, 0.70, smooth=True)
    inline = A(A(M_(joint, 0.45), M_(under, 0.26)), A(M_(net, A(0.10, M_(grime, 0.26))), M_(pl, 0.22)))
    col = mixc(nt, _m(nt, 'MINIMUM', inline, 0.85), col, (0.055, 0.034, 0.024))
    speck = mrange(nt, noise3(nt, rest, 700.0, 3.0, 0.7).outputs['Fac'], 0.50, 0.66)
    col = mixc(nt, M_(grime, A(0.22, M_(speck, 0.35))), col, (0.075, 0.052, 0.036))
    col = mixc(nt, M_(scar, 0.5), col, (0.50, 0.33, 0.26))
    # forearm hair: short dark strokes along the arm
    hw = nt.nodes.new('ShaderNodeVectorMath'); hw.operation = 'ADD'
    hs = nt.nodes.new('ShaderNodeVectorMath'); hs.operation = 'SCALE'; hs.inputs['Scale'].default_value = 1.6
    nt.links.new(noise3(nt, rest, 60.0, 2.0).outputs['Color'], hs.inputs[0])
    nt.links.new(mapped((1050.0, 95.0, 1050.0)), hw.inputs[0]); nt.links.new(hs.outputs[0], hw.inputs[1])
    hair = mrange(nt, vor3(nt, hw.outputs[0], 1.0).outputs['Distance'], 0.23, 0.12)
    hair = M_(M_(hair, mrange(nt, ys.outputs[1], 0.02, 0.10, smooth=True)), A(0.25, M_(back, 0.75)))
    col = mixc(nt, M_(hair, 0.55), col, (0.045, 0.026, 0.017))
    # nail
    rid = noise3(nt, mapped((1500.0, 60.0, 1500.0)), 1.0, 2.0)
    ncol = ramp(nt, rid.outputs['Fac'], [(0.3, (0.30, 0.17, 0.12)), (0.7, (0.42, 0.26, 0.19))])
    ncol = mixc(nt, M_(mrange(nt, q, 2.64, 2.59), 0.4), ncol, (0.50, 0.37, 0.30))
    ncol = mixc(nt, M_(free, 0.9), ncol, (0.07, 0.05, 0.035))
    ncol = mixc(nt, M_(grime, 0.4), ncol, (0.12, 0.08, 0.055))
    col = mixc(nt, nail, col, ncol)
    col = mixc(nt, M_(fold, 0.7), col, (0.07, 0.035, 0.025))
    # ---- relief in units of 1 mm
    pore = noise3(nt, rest, 2600.0, 2.0)
    h = M_(joint, -0.55)
    h = A(h, M_(under, -0.5)); h = A(h, M_(pl, -0.40)); h = A(h, M_(net, -0.085)); h = A(h, M_(net2, -0.035))
    h = A(h, M_(pore.outputs['Fac'], 0.05)); h = A(h, M_(vein, 0.7)); h = A(h, M_(scar, 0.12)); h = A(h, M_(hair, 0.03))
    h = M_(h, skin)
    h = A(h, A(M_(nail, A(0.18, M_(rid.outputs['Fac'], 0.05))), M_(fold, -0.30)))
    rough = A(0.52, M_(grime, 0.2)); rough = A(rough, M_(net, 0.08)); rough = A(rough, M_(S(1.0, back), 0.05))
    rough = A(M_(rough, skin), M_(nail, 0.36))
    finish(nt, bsdf, col, rough, h, 1.0, 0.001)
    return m


def sleeve_material(name):
    """Smoke-tanned hide: a leather scan, rubbed lighter on the folds, sooty in patches."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    c, ro, h = photo(nt, "leather_brown", 0.22)
    col = mixc(nt, 1.0, c, (0.85, 1.05, 1.35), 'MULTIPLY')
    big = noise3(nt, v, 9.0, 6.0, 0.6)
    col = mixc(nt, mrange(nt, big.outputs['Fac'], 0.48, 0.72, 0.0, 0.55, smooth=True), col, (0.25, 0.155, 0.085))
    col = mixc(nt, mrange(nt, noise3(nt, v, 6.0, 6.0, 0.65).outputs['Fac'], 0.52, 0.72, 0.0, 0.7, smooth=True), col, (0.035, 0.025, 0.018))
    cr = ridge(nt, noise3(nt, ocoords(nt, (40.0, 95.0, 40.0)), 1.0, 4.0, 0.6).outputs['Fac'], 0.05)
    col = mixc(nt, _m(nt, 'MULTIPLY', cr, 0.25), col, (0.03, 0.02, 0.013))
    hh = _m(nt, 'ADD', _m(nt, 'MULTIPLY', h, 0.5), _m(nt, 'ADD', _m(nt, 'MULTIPLY', cr, -0.7), _m(nt, 'MULTIPLY', big.outputs['Fac'], 2.0)))
    finish(nt, bsdf, col, 0.72, hh, 1.0, 0.001)
    return m


def cuff_material(name):
    """The skin and short wool under the locks."""
    m, nt, bsdf = node_mat(name)
    n = noise3(nt, ocoords(nt, (900.0, 60.0, 900.0)), 1.0, 4.0, 0.7)
    finish(nt, bsdf, ramp(nt, n.outputs['Fac'], [(0.3, (0.035, 0.026, 0.019)), (0.7, (0.15, 0.115, 0.08))]), 0.9, n.outputs['Fac'], 1.0, 0.002)
    return m


def fur_material(name="M_Fur_Strands"):
    """Locks of hair painted by Tools/make_fur_strands.py, cut out by their alpha."""
    m, nt, bsdf = node_mat(name)
    im = nt.nodes.new('ShaderNodeTexImage'); im.image = bpy.data.images.load(os.path.join(REPO, "Assets/_Game/Art/Textures/Models/T_Fur_Strands_BaseColor.png"))
    nt.links.new(im.outputs[0], inp(bsdf, 'Base Color')); nt.links.new(im.outputs[1], inp(bsdf, 'Alpha')); inp(bsdf, 'Roughness').default_value = 0.8
    return m


def _fur(z, r, count, seed=3):
    """Curved cards with locks of hair all round the cuff: most fall over the hand, the ones behind fall back over the sleeve.
    Normals point out of the cuff, so it is lit as one soft roll of fur."""
    rnd = np.random.RandomState(seed)
    bm = bmesh.new(); uv = bm.loops.layers.uv.new("UVMap"); normals = []
    for k in range(count):
        a = 2 * math.pi * (k * 0.618034 % 1.0); ph = rnd.uniform(-1.7, 1.9); t = math.sin(ph)
        rad = Vector((math.cos(a) * 1.06, math.sin(a) * 0.94, 0.0)); side = Vector((-math.sin(a), math.cos(a), 0.0))
        out = (rad * math.cos(ph) + Vector((0, 0, t))).normalized()
        root = Vector((0.004, -0.012, z)) + rad * (r + math.cos(ph) * 0.011) + Vector((0, 0, t * 0.016))
        way = 1.0 if ph > -1.0 + rnd.uniform(-0.25, 0.25) else -1.0
        L = rnd.uniform(0.036, 0.056); w = rnd.uniform(0.006, 0.0095)
        d0 = (out * 0.75 + Vector((0, 0, way)) * 0.8 + side * rnd.uniform(-0.3, 0.3)).normalized()
        d1 = (Vector((0, 0, way)) - rad * rnd.uniform(0.0, 0.35) + side * rnd.uniform(-0.35, 0.35)).normalized()
        tw = (side + rad * rnd.uniform(-0.35, 0.35)).normalized()
        c = rnd.randint(0, 8); p, rows = root, []
        for i in range(4):
            u = i / 3
            rows.append([(bm.verts.new(U2B(p + tw * w * s)), ((c + 0.5 + s * 0.46) / 8, 0.01 + 0.95 * u)) for s in (-1, 1)])
            normals += [(out + d0.lerp(d1, u) * 0.25).normalized()] * 2
            p = p + d0.lerp(d1, (u + 0.17) ** 0.8) * L / 3
        for A, B in zip(rows[:-1], rows[1:]):
            q = [A[0], A[1], B[1], B[0]]
            f = bm.faces.new([v for v, _ in q])
            for l, (_, x) in zip(f.loops, q):
                l[uv].uv = x
            f.normal_update()
            if f.normal.dot(U2B(out)) < 0:
                f.normal_flip()
    me = bpy.data.meshes.new("fur"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("fur", me); link(o); shade_smooth(o)
    me.normals_split_custom_set_from_vertices([U2B(n) for n in normals])
    return o


def _layout(low):
    """The hand gets most of the atlas (about 4 pixels a millimetre), then the forearm, the sleeve and the skin under the fur."""
    me = low.data; uv = me.uv_layers["UVMap"].data
    n = len(me.loops); a = np.empty(n * 2, np.float32); uv.foreach_get("uv", a); a = a.reshape(-1, 2)
    mat = np.empty(len(me.polygons), np.int32); me.polygons.foreach_get("material_index", mat)
    tot = np.empty(len(me.polygons), np.int32); me.polygons.foreach_get("loop_total", tot); lm = np.repeat(mat, tot)
    lm = np.where((lm == 0) & (a[:, 1] > 0.5), 3, lm)          # the body's layout has the hand low and the forearm high
    for k, (x0, y0, x1, y1) in {0: (0, 0, .64, .62), 3: (0, .625, .64, 1), 1: (.645, 0, 1, .66), 2: (.645, .665, 1, 1)}.items():
        s = lm == k; p = a[s]; lo, hi = p.min(0), p.max(0)
        a[s] = (p - lo) / (hi - lo) * (np.array((x1 - x0, y1 - y0)) - 0.012) + np.array((x0, y0)) + 0.006
    uv.foreach_set("uv", a.ravel())


def _render(name, objs, frm, at, lens=55, extra=()):
    sc = bpy.context.scene
    hide_except(*objs, *extra)
    cam = bpy.data.objects.get("cam") or link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam")))
    cam.hide_render = False; sc.camera = cam; cam.data.lens = lens; cam.data.clip_start = 0.01
    cam.location = U2B(frm); cam.rotation_euler = (U2B(at) - U2B(frm)).to_track_quat('-Z', 'Y').to_euler()
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.use_denoising = True
    sc.view_settings.view_transform = 'AgX' if False else sc.view_settings.view_transform
    sc.render.resolution_x, sc.render.resolution_y = 900, 700; sc.render.image_settings.file_format = 'JPEG'
    sc.render.filepath = os.path.join(SHOTS, name); bpy.ops.render.render(write_still=True)


def build(kind, arm, rig, mats, name):
    hand = _posed(arm, rig, kind, name + "_hand", 1)
    _mats(hand, mats); _set_mat(hand, 0)
    yaw = 0.0
    sleeve = _tube(name + "_sleeve", -0.26, -0.64, 0.056, 0.066, 16, 32); apply_modifiers(sleeve)
    smart_uv(sleeve, angle=80); sleeve.data.uv_layers[0].name = "UVMap"; _mats(sleeve, mats); _set_mat(sleeve, 1)
    cuff = _cuff(name + "_cuff", -0.262, 0.056, 40, 8, 0.003)
    smart_uv(cuff, angle=80); cuff.data.uv_layers[0].name = "UVMap"; _mats(cuff, mats); _set_mat(cuff, 2)
    low = _join([hand, sleeve, cuff], name)
    _layout(low)
    return low


if __name__ == "__main__":
    what = argv[0] if argv else "look"; size = int(argv[1]) if len(argv) > 1 else 2048
    reset_scene()
    arm, rig = _body(); _attributes(arm, rig)
    mats = [skin_photo_material("M_tmp_Skin"), sleeve_material("M_tmp_Hide"), cuff_material("M_tmp_Fur")]
    stage(3.5, ground=False)
    stick = None
    if what == "look":
        a = build("relaxed", arm, rig, mats, "A"); b = build("fist", arm, rig, mats, "B"); fur = _fur(-0.262, 0.060, 420)
        fur.data.materials.append(fur_material())
        bpy.ops.mesh.primitive_cylinder_add(radius=0.014, depth=0.7)
        stick = bpy.context.object; d = U2B(Vector((-0.94, 0, -0.342)).normalized())
        stick.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); stick.location = U2B((0.0, -0.034, 0.091))
        print("TRIS", tris(a), tris(fur))
        for v in a.data.vertices[:1]: pass
        cams = [(a, (-0.12, 0.30, -0.22), (0.0, -0.01, 0.03), 55), (a, (-0.10, -0.34, 0.10), (0.0, -0.01, 0.03), 55), (a, (-0.10, 0.16, 0.24), (-0.02, -0.02, 0.10), 55),
                (a, (-0.18, 0.175, -0.35), (0.0, -0.03, 0.05), 24), (b, (-0.12, 0.30, -0.22), (0.0, -0.01, 0.03), 55), (b, (-0.30, -0.12, 0.22), (0.0, -0.02, 0.05), 55)]
        for i, (o, frm, at, lens) in enumerate(cams):
            _render("hn%d.jpg" % (i + 1), [o, fur] + ([stick] if o is b else []), frm, at, lens)
    else:
        a = build("relaxed", arm, rig, mats, "SM_FP_Arm_R"); fist = build("fist", arm, rig, mats, "SM_FP_Arm_R_Torch")
        out = bake_set(a, None, "FP_Arms", size=size, ao=True, rough=True, ao_strength=0.35, max_smooth=0.6)
        mat, hair = a.data.materials[0], fur_material()
        for o in (a, fist):
            name = o.name; fur = _fur(-0.262, 0.060, 420); o.data.materials.clear(); o.data.materials.append(mat); fur.data.materials.append(hair)
            _set_mat(o, 0)
            for extra in [x.name for x in o.data.uv_layers if x.name != "UVMap"]:
                o.data.uv_layers.remove(o.data.uv_layers[extra])
            for extra in [x.name for x in o.data.attributes if x.name in ("rest", "fco", "fin")]:
                o.data.attributes.remove(o.data.attributes[extra])
            j = _join([o, fur], name)
        a, fist = bpy.data.objects["SM_FP_Arm_R"], bpy.data.objects["SM_FP_Arm_R_Torch"]
        left = duplicate(a, "SM_FP_Arm_L"); left.scale.x = -1.0; apply_transform(left)
        print("TRIS", tris(a), tris(fist))
        export_fbx([a, left], "FP/SM_FP_Arms.fbx"); export_fbx([fist], "FP/SM_FP_Arm_R_Torch.fbx")
        for i, (o, frm, at, lens) in enumerate([(a, (-0.12, 0.30, -0.22), (0.0, -0.01, 0.03), 55), (a, (-0.10, 0.16, 0.24), (-0.02, -0.02, 0.10), 55),
                                                (a, (-0.18, 0.175, -0.35), (0.0, -0.03, -0.08), 30), (fist, (-0.18, 0.175, -0.35), (0.0, -0.03, 0.02), 35)]):
            _render("he%d.jpg" % (i + 1), [o], frm, at, lens)
