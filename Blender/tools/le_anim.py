"""Animal rigs and clips (#35). Run after le_blend.py, le_arms.py and le_creatures.py, inside SM_<Kind>.blend.

The animal's rigid parts (from make_animal) are joined into one skinned mesh: each part's vertices are 100% weighted
to a bone at the part's pivot (the same joints AnimalGait used to swing). Clips: Idle, Walk, Run, Eat, Attack
(predators), Death. Poses are written in world axes (pitch about X, yaw about Z, roll about Y) and converted to
bone space, so they don't depend on bone rolls.
"""
import bpy, math, os
from mathutils import Vector, Matrix, Quaternion

FPS = 30

# Per kind: stride feel. swing = leg swing degrees, bob = body bob metres, walk/run = loop frames.
ANIM_TUNING = {
    "wolf": dict(swing=26, run_swing=46, bob=0.02, run_bob=0.05, walk=30, run=15, drop=0.45, eat_dip=55, attack=True),
    "hare": dict(swing=30, run_swing=55, bob=0.02, run_bob=0.05, walk=18, run=10, drop=0.45, eat_dip=35, attack=False, hop=True),
    "reindeer": dict(swing=24, run_swing=44, bob=0.02, run_bob=0.05, walk=32, run=16, drop=0.5, eat_dip=60, attack=False),
    "bear": dict(swing=22, run_swing=36, bob=0.02, run_bob=0.045, walk=40, run=18, drop=0.4, eat_dip=45, attack=True),
    "smilodon": dict(swing=24, run_swing=40, bob=0.025, run_bob=0.05, walk=34, run=15, drop=0.45, eat_dip=50, attack=True),
    "mammoth": dict(swing=16, run_swing=26, bob=0.015, run_bob=0.035, walk=48, run=26, drop=0.4, eat_dip=22, attack=True),
}
_SCALE = 1.0  # offsets in the clips are written for a wolf (body pivot 0.62 m); scaled to each animal


def _bone_dirs(name):
    if name.endswith("_Trunk"):
        return Vector((0, -0.1, -0.5))
    if name.endswith("_Body"):
        return Vector((0, -0.3, 0))
    if name.endswith("_Head"):
        return Vector((0, -0.18, 0))
    if name.endswith("_Tail"):
        return Vector((0, 0.2, -0.15))
    return Vector((0, 0, -0.35))  # legs


def build_rig(kind, parts_fn):
    """Armature + one skinned mesh from the part objects in the open SM_<Kind>.blend."""
    pivots = {pn: U2B(pv) for pn, (pv, *_rest) in parts_fn().items()}
    parts = [bpy.data.objects[pn] for pn in pivots]
    arm_data = bpy.data.armatures.new("SK_%s_Rig" % kind.capitalize())
    arm = bpy.data.objects.new("SK_%s_Rig" % kind.capitalize(), arm_data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    body_name = next(n for n in pivots if n.endswith("_Body"))
    for pn, p in pivots.items():
        b = arm_data.edit_bones.new(pn)
        b.head = p
        b.tail = p + _bone_dirs(pn) * max(0.3, pivots[body_name].z / 0.62)
        b.roll = 0.0
    for pn in pivots:
        if pn != body_name:  # the trunk hangs from the head, everything else from the body
            parent = pn.replace("_Trunk", "_Head") if pn.endswith("_Trunk") else body_name
            arm_data.edit_bones[pn].parent = arm_data.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')

    for ob in parts:  # meshes were moved so the pivot is at 0; put them back in place
        ob.hide_set(False)
        ob.hide_render = False
        ob.location = pivots[ob.name]
        vg = ob.vertex_groups.new(name=ob.name)
        vg.add(range(len(ob.data.vertices)), 1.0, 'REPLACE')
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for ob in parts:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.join()
    mesh = bpy.context.view_layer.objects.active
    mesh.name = mesh.data.name = "SK_%s" % kind.capitalize()
    mesh.parent = arm
    mod = mesh.modifiers.new("Armature", 'ARMATURE')
    mod.object = arm
    return arm, mesh


def _world_to_bone(arm, bone):
    return arm.data.bones[bone].matrix_local.to_3x3().normalized()


def _pose(arm, frame, pose):
    """pose: {bone: (pitch, yaw, roll, (dx, dy, dz))} in degrees / metres, world axes (+pitch = head down / foot back)."""
    for bone, v in pose.items():
        pitch, yaw, roll = v[0], v[1], v[2]
        off = (Vector(v[3]) if len(v) > 3 else Vector()) * _SCALE
        m = _world_to_bone(arm, bone)
        q = (Matrix.Rotation(math.radians(yaw), 3, 'Z') @ Matrix.Rotation(math.radians(roll), 3, 'Y')
             @ Matrix.Rotation(math.radians(pitch), 3, 'X'))
        pb = arm.pose.bones[bone]
        pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = (m.inverted() @ q @ m).to_quaternion()
        pb.location = m.inverted() @ off
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        pb.keyframe_insert("location", frame=frame)


def _action(arm, name, keys, cyclic):
    """keys: [(frame, pose)]. Every bone is keyed at every key so clips never leak into each other."""
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    arm.animation_data_create()
    arm.animation_data.action = act
    bones = [b.name for b in arm.data.bones]
    for f, pose in keys:
        full = {b: (0, 0, 0, (0, 0, 0)) for b in bones}
        full.update(pose)
        _pose(arm, f, full)
    act.frame_range = (keys[0][0], keys[-1][0])
    act.use_frame_range = True
    act.use_cyclic = cyclic
    return act


def make_clips(kind, arm):
    global _SCALE
    t = ANIM_TUNING[kind]
    _SCALE = arm.data.bones["SK_%s_Body" % kind.capitalize()].head_local.z / 0.62
    K = kind.capitalize()
    B, H, T = "SK_%s_Body" % K, "SK_%s_Head" % K, "SK_%s_Tail" % K
    FL, FR, BL, BR = "Leg_FL", "Leg_FR", "Leg_BL", "Leg_BR"
    acts = {}

    # Idle: breathing, a slow look around, tail sway.
    acts["Idle"] = _action(arm, "Idle", [
        (0, {B: (0, 0, 0, (0, 0, 0)), H: (0, 0, 0), T: (0, 0, 0)}),
        (30, {B: (0, 0, 0, (0, 0, 0.006)), H: (-4, 14, 0), T: (0, 8, 0)}),
        (60, {B: (0, 0, 0, (0, 0, 0)), H: (2, -10, 0), T: (0, -8, 0)}),
        (90, {B: (0, 0, 0, (0, 0, 0.006)), H: (0, 0, 0), T: (0, 5, 0)}),
        (120, {B: (0, 0, 0, (0, 0, 0)), H: (0, 0, 0), T: (0, 0, 0)}),
    ], True)

    # Walk: diagonal pairs swing together.
    n, a, bob = t["walk"], t["swing"], t["bob"]
    def walk(f, s):
        return (f, {FL: (-a * s, 0, 0), BR: (-a * s, 0, 0), FR: (a * s, 0, 0), BL: (a * s, 0, 0),
                    B: (0, 0, 1.5 * s, (0, 0, 0)), H: (2 * s, 0, 0), T: (0, 6 * s, 0)})
    def walk_mid(f):
        return (f, {B: (0, 0, 0, (0, 0, bob))})
    if t.get("hop"):  # hares hop: both front legs, then both back legs
        acts["Walk"] = _action(arm, "Walk", [
            (0, {FL: (-a, 0, 0), FR: (-a, 0, 0), BL: (a, 0, 0), BR: (a, 0, 0), B: (-4, 0, 0, (0, 0, 0))}),
            (n // 2, {FL: (a, 0, 0), FR: (a, 0, 0), BL: (-a, 0, 0), BR: (-a, 0, 0), B: (4, 0, 0, (0, 0, bob * 2)), H: (-4, 0, 0)}),
            (n, {FL: (-a, 0, 0), FR: (-a, 0, 0), BL: (a, 0, 0), BR: (a, 0, 0), B: (-4, 0, 0, (0, 0, 0))}),
        ], True)
    else:
        acts["Walk"] = _action(arm, "Walk", [walk(0, 1), walk_mid(n // 4), walk(n // 2, -1), walk_mid(3 * n // 4), walk(n, 1)], True)

    # Run: a gallop; front pair then back pair, the back arches and stretches.
    n, a, bob = t["run"], t["run_swing"], t["run_bob"]
    acts["Run"] = _action(arm, "Run", [
        (0, {FL: (-a, 0, 0), FR: (-a * 0.8, 0, 0), BL: (a * 0.9, 0, 0), BR: (a, 0, 0), B: (-5, 0, 0, (0, 0, bob)), H: (-6, 0, 0), T: (-15, 0, 0)}),
        (n // 2, {FL: (a, 0, 0), FR: (a * 0.9, 0, 0), BL: (-a * 0.8, 0, 0), BR: (-a, 0, 0), B: (6, 0, 0, (0, 0, 0)), H: (8, 0, 0), T: (10, 0, 0)}),
        (n, {FL: (-a, 0, 0), FR: (-a * 0.8, 0, 0), BL: (a * 0.9, 0, 0), BR: (a, 0, 0), B: (-5, 0, 0, (0, 0, bob)), H: (-6, 0, 0), T: (-15, 0, 0)}),
    ], True)

    # Eat: head down, chewing nods, front lowered.
    d = t["eat_dip"]
    down = {B: (7, 0, 0, (0, 0, -0.04)), FL: (-7, 0, 0), FR: (-7, 0, 0), BL: (-7, 0, 0), BR: (-7, 0, 0)}
    acts["Eat"] = _action(arm, "Eat", [
        (0, dict(down, **{H: (d, 0, 0), T: (0, 4, 0)})),
        (12, dict(down, **{H: (d + 8, 4, 0)})),
        (24, dict(down, **{H: (d, 0, 0), T: (0, -4, 0)})),
        (36, dict(down, **{H: (d + 8, -4, 0)})),
        (48, dict(down, **{H: (d - 4, 0, 0)})),
        (60, dict(down, **{H: (d, 0, 0), T: (0, 4, 0)})),
    ], True)
    R = "SK_%s_Trunk" % K
    if R in arm.data.bones:  # the mammoth pulls grass with its trunk instead of dipping its head
        trunk = [(0, 10, 0), (25, -15, 0), (40, 10, 0), (15, 20, 0), (5, 0, 0), (0, 10, 0)]
        arm.animation_data.action = acts["Eat"]
        for f, tp in zip((0, 12, 24, 36, 48, 60), trunk):
            _pose(arm, f, {R: tp})

    if t["attack"]:
        # Attack: crouch back, lunge forward with the head up, bite down, recover.
        acts["Attack"] = _action(arm, "Attack", [
            (0, {}),
            (7, {B: (4, 0, 0, (0, 0.06, -0.07)), H: (-12, 0, 0), FL: (10, 0, 0), FR: (10, 0, 0), BL: (-20, 0, 0), BR: (-20, 0, 0), T: (-20, 0, 0)}),
            (12, {B: (-10, 0, 0, (0, -0.28, 0.08)), H: (-25, 0, 0), FL: (-45, 0, 0), FR: (-40, 0, 0), BL: (35, 0, 0), BR: (35, 0, 0), T: (-25, 0, 0)}),
            (15, {B: (4, 0, 0, (0, -0.3, 0.0)), H: (22, 0, 0), FL: (-20, 0, 0), FR: (-20, 0, 0), BL: (20, 0, 0), BR: (20, 0, 0), T: (-15, 0, 0)}),
            (26, {}),
        ], False)

    # Death: legs buckle, rolls onto its side, head goes limp. Holds the last frame.
    drop = t["drop"]
    acts["Death"] = _action(arm, "Death", [
        (0, {}),
        (8, {B: (8, 0, 6, (0, 0, -0.08)), H: (-15, 0, 0), FL: (25, 0, 0), FR: (30, 0, 0), BL: (-10, 0, 0), BR: (-10, 0, 0)}),
        (20, {B: (5, 0, 70, (0, 0, -drop * 0.7)), H: (10, 15, 0), FL: (10, 0, 0), FR: (15, 0, 0), BL: (-15, 0, 0), BR: (-20, 0, 0), T: (0, 20, 0)}),
        (28, {B: (0, 0, 92, (0, 0, -drop)), H: (25, 30, 0), FL: (-10, 0, 0), FR: (5, 0, 0), BL: (-25, 0, 0), BR: (-15, 0, 0), T: (0, 25, 0)}),
        (40, {B: (0, 0, 90, (0, 0, -drop)), H: (30, 32, 0), FL: (-8, 0, 0), FR: (8, 0, 0), BL: (-22, 0, 0), BR: (-12, 0, 0), T: (0, 28, 0)}),
    ], False)
    arm.animation_data.action = None
    return acts


def export_rig(kind, arm, mesh):
    """SK_<Kind>.fbx: armature, skinned mesh and every clip (Unity imports them as legacy clips)."""
    arm.animation_data.action = None
    for t in list(arm.animation_data.nla_tracks):
        arm.animation_data.nla_tracks.remove(t)
    path = os.path.join(MODEL_DIR, "Animals", "SK_%s.fbx" % kind.capitalize())
    for o in bpy.context.selected_objects:
        o.select_set(False)
    arm.select_set(True)
    for m in mesh if isinstance(mesh, list) else [mesh]:
        m.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=False, axis_forward='-Z', axis_up='Y', object_types={'MESH', 'ARMATURE'}, colors_type='LINEAR',
        use_mesh_modifiers=False, mesh_smooth_type='FACE', use_tspace=True, add_leaf_bones=False,
        primary_bone_axis='Y', secondary_bone_axis='X', use_armature_deform_only=True,
        bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode='STRIP', embed_textures=False)
    return path


def showreel(kind, arm, acts, out_dir, res=(960, 540)):
    # camera and label are laid out for a wolf (~1.3 m long); bigger animals get everything scaled up so they stay in frame
    mesh = next(c for c in arm.children if c.type == 'MESH')
    k = max(1.0, max(mesh.dimensions.x, mesh.dimensions.y) / 1.3)
    """Plays each clip a few times in a row with its name on screen; renders PNG frames to out_dir."""
    sc = bpy.context.scene
    order = [("Idle", 1), ("Walk", 3), ("Run", 5), ("Eat", 2), ("Attack", 3), ("Death", 1)]
    track = arm.animation_data.nla_tracks.new()
    start = 1
    labels = []
    for name, reps in order:
        if name not in acts:
            continue
        act = acts[name]
        length = int(act.frame_range[1] - act.frame_range[0])
        strip = track.strips.new(name, start, act)
        strip.repeat = reps
        span = length * reps + (30 if name == "Death" else 0)
        if name == "Death":
            strip.extrapolation = 'HOLD_FORWARD'
        labels.append((name, start, start + span))
        start += span
    sc.frame_start, sc.frame_end = 1, start - 1
    sc.render.fps = FPS
    for name, a, b in labels:
        cu = bpy.data.curves.new("Label_" + name, 'FONT')
        cu.body = name
        cu.size = 0.16
        tx = bpy.data.objects.new("Label_" + name, cu)
        sc.collection.objects.link(tx)
        tx.location = (1.2 * k, 0.3 * k, 1.05 * k)
        tx.rotation_euler = (math.radians(90), 0, math.radians(90))
        tx.scale = (k, k, k)
        mat = bpy.data.materials.new("Label_" + name)
        mat.diffuse_color = (1, 1, 1, 1)
        tx.data.materials.append(mat)
        for f, hide in ((1, True), (a, False), (b, True)):
            tx.hide_render = hide
            tx.keyframe_insert("hide_render", frame=f)
    cam = bpy.data.objects.new("ReelCam", bpy.data.cameras.new("ReelCam"))
    sc.collection.objects.link(cam)
    cam.data.lens = 40
    cam.location = (3.6 * k, -1.2 * k, 1.0 * k)
    cam.rotation_euler = (math.radians(82), 0, math.radians(72))
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = res
    for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            sc.render.engine = eng
            break
        except TypeError:
            pass
    sc.render.image_settings.file_format = 'PNG'
    sc.render.filepath = os.path.join(out_dir, "f_")
    if os.environ.get("REEL_TEST"): sc.frame_start, sc.frame_end = 40, 42
    print("REEL engine", sc.render.engine, sc.frame_end, flush=True)
    bpy.ops.render.render(animation=True)
    return sc.frame_end
