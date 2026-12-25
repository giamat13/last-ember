"""Trade clips for people: handshake, handing things over, showing the wolf, a nod.

Run in Humans.blend (background is fine):
  blender -b Blender/Characters/Humans.blend --python Blender/tools/human_trade_anim.py -- [preview <dir>] [export]
Every clip starts and ends standing with loose arms, so they can follow each other. Poses are written in body space
(right, up, forward in metres) for the palms, hips, torso, head and fingers; the arms and legs are solved to them.
The meeting point is M ahead (two people stand twice that apart). In the game TradeShow moves the palms the last
centimetres together, for bodies of another height.
"""
import bpy, math, os, sys
from mathutils import Vector, Matrix, Quaternion

FPS = 30
RIG = "Human.rig"
FINGERS = ("index", "middle", "ring", "pinky")


def P(r, u, f):
    """Right, up, forward of the body -> the rig's space (it looks along -Y, its right is -X)."""
    return Vector((-r, -f, u))


# ---------------------------------------------------------------- keys

class Track:
    """Smooth, no overshoot (monotone cubic) through (frame, value...) keys."""
    def __init__(self, *keys):
        self.f = [k[0] for k in keys]
        self.v = [tuple(k[1:]) for k in keys]

    def __call__(self, frame):
        f, v = self.f, self.v
        if frame <= f[0]: return v[0]
        if frame >= f[-1]: return v[-1]
        i = max(k for k in range(len(f) - 1) if f[k] <= frame)
        h = f[i + 1] - f[i]
        t = (frame - f[i]) / h
        out = []
        for c in range(len(v[0])):
            d = [(v[k + 1][c] - v[k][c]) / (f[k + 1] - f[k]) for k in range(len(f) - 1)]
            def m(k):
                if k == 0 or k == len(f) - 1: return 0.0
                a, b = d[k - 1], d[k]
                return 0.0 if a * b <= 0 else 2 * a * b / (a + b)
            m0, m1, p0, p1 = m(i), m(i + 1), v[i][c], v[i + 1][c]
            out.append((2*t**3 - 3*t**2 + 1) * p0 + (t**3 - 2*t**2 + t) * h * m0 + (-2*t**3 + 3*t**2) * p1 + (t**3 - t**2) * h * m1)
        return tuple(out)


ZERO = Track((0, 0.0))
DOWN, UP, AHEAD, LEFT, RIGHT = (0, -1, 0), (0, 1, 0), (0, 0, 1), (-1, 0, 0), (1, 0, 0)
M = 0.52        # how far ahead the hands meet
LOOSE = 0.18    # fingers of a hand that does nothing


def rest(frame, side=1):
    """The arm hangs loose at the side."""
    return (frame, (.275 * side, .82, .0), (-.04 * side, -1, .08), (-.25 * side, .1, 1))


class Hand:
    """keys: (frame, (r,u,f), fingers (r,u,f), thumb (r,u,f)); grip: (frame, 0 open .. 1 fist)."""
    def __init__(self, keys, grip):
        self.at = Track(*[(k[0],) + k[1] for k in keys])
        self.fingers = Track(*[(k[0],) + k[2] for k in keys])
        self.thumb = Track(*[(k[0],) + k[3] for k in keys])
        self.grip = Track(*grip)


LOOSE_R, LOOSE_L = Hand([rest(0)], [(0, LOOSE)]), Hand([rest(0, -1)], [(0, LOOSE)])


# ---------------------------------------------------------------- the clips
# Two people doing business, not a couple: one hand, short and firm, straight backs, eyes on the hands and the things.

SHAKE = dict(frames=50,
    # one foot forward into the shake and back out of it
    hips=Track((0, 0, 0, 0), (7, .012, -.003, -.010), (16, .004, -.008, .028), (34, .0, -.007, .026), (45, 0, 0, 0), (50, 0, 0, 0)),
    torso=Track((0, 0, 0, 0), (7, -2, 6, 1), (16, 4, -13, -1), (21, 5, -12, -1), (26, 3.5, -13, -1), (34, 4, -12, 0), (45, 0, 0, 0), (50, 0, 0, 0)),
    head=Track((0, 0, 0, 0), (12, 5, 0, 0), (22, 2, 0, 0), (30, -2, 0, 0), (35, 7, 0, 0), (41, -1, 0, 0), (50, 0, 0, 0)),
    shoulder_r=Track((0, 0, 0), (7, 2, -4), (16, 4, 15), (34, 3, 14), (46, 0, 0), (50, 0, 0)), shoulder_l=ZERO,
    right=Hand([
        rest(0),
        (6, (.30, .92, .02), (.05, -.8, .55), (-.1, .5, .85)),         # a little back first
        (12, (.12, 1.12, .37), (-.10, .02, 1), (.1, 1, 0)),
        (16, (.0, 1.205, M), (-.02, .16, 1), UP),                       # palms meet, with a clap
        (20, (.0, 1.110, M), (-.02, -.04, 1), UP),                      # two firm pumps
        (24, (.0, 1.215, M), (-.02, .20, 1), UP),
        (28, (.0, 1.125, M), (-.02, .0, 1), UP),
        (32, (.0, 1.175, M), (-.02, .10, 1), UP),
        (34, (.0, 1.175, M - .005), (-.02, .10, 1), UP),
        (40, (.13, 1.05, .32), (-.05, -.35, 1), (-.1, 1, .2)),
        rest(48), rest(50)],
        [(0, LOOSE), (9, -.2), (15, -.15), (18, .8), (33, .78), (37, -.05), (46, LOOSE), (50, LOOSE)]),
    left=LOOSE_L,
)

# One hand gives, the other takes. Give and Take below use one arm of it.
SWAP = dict(frames=66,
    hips=Track((0, 0, 0, 0), (10, .018, -.022, -.01), (26, -.004, -.004, .024), (32, -.004, -.008, .024), (44, -.012, -.004, 0), (54, -.016, -.014, -.008), (66, 0, 0, 0)),
    torso=Track((0, 0, 0, 0), (10, 7, 13, 5), (18, 3, 4, 1), (26, 3, 0, 0), (32, 4, 0, 0), (42, 1, -3, -1), (54, 5, -11, -4), (66, 0, 0, 0)),
    head=Track((0, 0, 0, 0), (8, 16, 14, 2), (17, 4, 4, 0), (26, 4, 0, 0), (33, 6, 0, 0), (43, 9, -8, -3), (53, 14, -10, -2), (66, 0, 0, 0)),
    shoulder_r=Track((0, 0, 0), (10, -4, -6), (24, 5, 14), (32, 3, 14), (46, 0, 0), (66, 0, 0)),
    shoulder_l=Track((0, 0, 0), (12, 0, 0), (26, 2, 13), (34, 1, 11), (46, 1, 3), (54, -3, -5), (66, 0, 0)),
    right=Hand([
        rest(0),
        (7, (.25, .95, -.03), (-.1, -.9, .25), (-.1, .25, .9)),        # into the bag at the hip
        (11, (.23, .915, -.01), (-.2, -.95, .1), (-.2, .1, .9)),
        (17, (.25, 1.07, .17), (-.05, -.15, 1), (-.75, .65, .1)),       # out and up in an arc
        (23, (.18, 1.255, .43), (0, .22, 1), (-1, .2, 0)),
        (28, (.16, 1.205, M), (0, .06, 1), LEFT),                       # laid onto the open palm
        (32, (.16, 1.195, M), (0, .02, 1), LEFT),
        (37, (.18, 1.235, M - .06), (0, .20, 1), (-.95, .3, 0)),
        (45, (.25, 1.03, .21), (0, -.45, .9), (-.7, .6, .3)),
        rest(56), rest(66)],
        [(0, LOOSE), (6, -.1), (12, .6), (28, .55), (32, .35), (36, -.2), (46, .1), (56, LOOSE), (66, LOOSE)]),
    left=Hand([
        rest(0, -1), rest(11, -1),
        (20, (-.19, 1.05, .36), (.05, .0, 1), (-1, .1, 0)),
        (26, (-.16, 1.165, M), (.02, .08, 1), LEFT),                    # waits, palm up
        (31, (-.16, 1.130, M), (.02, -.02, 1), LEFT),                   # the weight lands
        (35, (-.16, 1.155, M - .015), (.02, .08, 1), LEFT),
        (43, (-.11, 1.180, .29), (.35, .28, .9), (-.9, .35, .1)),       # a look at it
        (51, (-.24, .99, .02), (.15, -.75, .6), (-.35, .5, .8)),
        (55, (-.23, .925, -.01), (.2, -.95, .1), (.2, .1, .9)),         # into the bag
        rest(66, -1)],
        [(0, LOOSE), (11, LOOSE), (20, -.1), (30, -.05), (36, .45), (50, .45), (55, .1), (66, LOOSE)]),
)

# Done: a short nod.
NOD = dict(frames=30,
    hips=Track((0, 0, 0, 0), (30, 0, 0, 0)),
    torso=Track((0, 0, 0, 0), (5, -1.5, 0, 0), (12, 3.5, 0, 0), (21, 0, 0, 0), (30, 0, 0, 0)),
    head=Track((0, 0, 0, 0), (5, -5, 0, 0), (12, 15, 0, 0), (21, -1, 0, 0), (30, 0, 0, 0)),
    shoulder_r=ZERO, shoulder_l=ZERO, right=LOOSE_R, left=LOOSE_L,
)

# "It is yours": the arm opens towards the wolf (the game turns it to where the wolf stands).
WOLF = dict(frames=57,
    hips=Track((0, 0, 0, 0), (14, .02, -.004, .0), (38, .02, -.004, .0), (57, 0, 0, 0)),
    torso=Track((0, 0, 0, 0), (8, 2, -5, 0), (18, 1, 11, 3), (38, 1, 10, 3), (57, 0, 0, 0)),
    head=Track((0, 0, 0, 0)),
    shoulder_r=Track((0, 0, 0), (17, 6, 4), (38, 5, 4), (57, 0, 0)), shoulder_l=ZERO,
    right=Hand([
        rest(0),
        (9, (.10, 1.10, .28), (-.2, .1, 1), (.4, 1, 0)),
        (18, (.42, 1.20, .42), (.55, .05, .85), (.8, .3, -.5)),
        (24, (.44, 1.17, .42), (.55, -.05, .85), (.8, .2, -.5)),
        (38, (.44, 1.18, .42), (.55, .0, .85), (.8, .2, -.5)),
        (48, (.35, .98, .20), (.2, -.6, .8), (.3, .4, .7)),
        rest(57)],
        [(0, LOOSE), (12, -.1), (20, -.1), (40, -.05), (57, LOOSE)]),
    left=LOOSE_L,
)

CLIPS = {"TradeShake": SHAKE, "TradeSwap": SWAP, "TradeGive": dict(SWAP, left=LOOSE_L), "TradeTake": dict(SWAP, right=LOOSE_R),
         "TradeWolf": WOLF, "TradeNod": NOD}


# ---------------------------------------------------------------- posing

class Poser:
    def __init__(self, rig):
        self.rig, self.pb = rig, rig.pose.bones
        rig.animation_data_create()
        idle = bpy.data.actions["Idle"]
        self.use(idle)
        bpy.context.scene.frame_set(0)
        self.base = {b.name: b.matrix_basis.copy() for b in self.pb}
        self.feet = {s: self.pb["foot_" + s].matrix.copy() for s in "lr"}
        rig.animation_data.action = None
        for b in self.pb: b.rotation_mode = 'QUATERNION'

    def use(self, action):
        ad = self.rig.animation_data
        ad.action = action
        if hasattr(ad, "action_slot") and ad.action_slot is None and action.slots: ad.action_slot = action.slots[0]

    def update(self): bpy.context.view_layer.update()

    def turn(self, name, q):
        b = self.pb[name]
        h = b.head.copy()
        b.matrix = Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ b.matrix
        self.update()

    def euler(self, name, pitch, yaw, roll):
        """Degrees: pitch bends forward, yaw turns to its right, roll leans to its right."""
        q = Quaternion((0, 0, 1), -math.radians(yaw)) @ Quaternion((1, 0, 0), math.radians(pitch)) @ Quaternion((0, 1, 0), -math.radians(roll))
        self.turn(name, q)

    def frame_of(self, s):
        hand, mid = self.pb["hand_" + s].head, self.pb["middle_01_" + s].head
        f = (mid - hand)
        half = f.length * 0.5
        return hand.copy(), half, basis(f, self.pb["index_01_" + s].head - self.pb["pinky_01_" + s].head)

    def palm(self, s):
        hand, half, m = self.frame_of(s)
        return hand + m.col[0] * half + out(s, m) * 0.022, m

    def two_bone(self, upper, lower, tip, target, hang):
        u, l, t = self.pb[upper], self.pb[lower], self.pb[tip]
        s, e, h = u.head.copy(), l.head.copy(), t.head.copy()
        a, b = (e - s).length, (h - e).length
        to = target - s
        d = min(max(to.length, abs(a - b) + 0.01), (a + b) * 0.997)
        to.normalize()
        flat = lambda v: (v - to * v.dot(to)).normalized()
        bend = flat(hang)
        c = max(-1, min(1, (a * a + d * d - b * b) / (2 * a * d)))
        elbow = s + to * (a * c) + bend * (a * math.sqrt(1 - c * c))
        self.turn(upper, (e - s).rotation_difference(elbow - s))
        l, t = self.pb[lower], self.pb[tip]
        self.turn(lower, (t.head - l.head).rotation_difference(s + to * d - l.head))

    def arm(self, s, hand, f):
        _, now = self.palm(s)
        m = basis(P(*hand.fingers(f - 1)), P(*hand.thumb(f - 1)))   # the wrist drags a frame behind
        _, half, _ = self.frame_of(s)
        wrist = P(*hand.at(f)) - out(s, m) * 0.022 - m.col[0] * half
        turned = (m @ now.transposed()) @ self.pb["hand_" + s].matrix.to_3x3()
        side = 0.45 if s == "r" else -0.45
        self.two_bone("upperarm_" + s, "lowerarm_" + s, "hand_" + s, wrist, P(side, -1, -.35))
        # half of the wrist's roll in the forearm
        hb = self.pb["hand_" + s]
        diff = (turned @ hb.matrix.to_3x3().transposed()).to_quaternion()
        axis = (hb.head - self.pb["lowerarm_" + s].head).normalized()
        roll = 2 * math.atan2(Vector((diff.x, diff.y, diff.z)).dot(axis), diff.w)
        roll = (roll + math.pi) % (2 * math.pi) - math.pi
        self.turn("lowerarm_" + s, Quaternion(axis, roll * 0.5))
        hb = self.pb["hand_" + s]
        head = hb.head.copy()
        hb.matrix = Matrix.Translation(head) @ turned.to_4x4()
        self.update()
        # fingers, each a frame after the one before
        for i, name in enumerate(FINGERS):
            g = hand.grip(f - 1 - i * 0.7)[0]
            faces = out(s, self.frame_of(s)[2])
            for j, deg in enumerate((46 + 5 * i, 58, 34)):
                b = self.pb["%s_0%d_%s" % (name, j + 1, s)]
                axis = (b.tail - b.head).cross(faces)
                if axis.length > 1e-6: self.turn(b.name, Quaternion(axis.normalized(), math.radians(deg * g)))
        g = hand.grip(f - 1)[0]
        faces = out(s, self.frame_of(s)[2])
        for j, deg in enumerate((10, 20, 24)):
            b = self.pb["thumb_0%d_%s" % (j + 1, s)]
            axis = (b.tail - b.head).cross(faces)
            if axis.length > 1e-6: self.turn(b.name, Quaternion(axis.normalized(), math.radians(deg * g)))

    def pose(self, c, f):
        for b in self.pb: b.matrix_basis = self.base[b.name]
        self.update()
        pel = self.pb["pelvis"]
        r, u, a = c["hips"](f)
        pel.matrix = Matrix.Translation(P(r, u, a)) @ pel.matrix
        self.update()
        pitch, yaw, roll = c["torso"](f)
        self.euler("pelvis", pitch * .25, yaw * .3, roll * .2)
        breath = math.sin(f / c["frames"] * math.pi) * math.sin(f / 30 * math.pi * 1.1) * 0.8
        for n, k in (("spine_01", .2), ("spine_02", .25), ("spine_03", .3)):
            self.euler(n, pitch * k - breath * (n == "spine_03"), yaw * k * 0.95, roll * k)
        hp, hy, hr = c["head"](f)
        # the head stays level while the body bends, then does its own
        self.euler("neck_01", hp * .4 - pitch * .35, hy * .4 - yaw * .4, hr * .4)
        self.euler("head", hp * .6 - pitch * .35, hy * .6 - yaw * .4, hr * .6)
        for s in "lr":
            up, fwd = (list(c["shoulder_" + s](f)) + [0, 0])[:2]
            sign = 1 if s == "r" else -1
            self.turn("clavicle_" + s, Quaternion((0, 0, 1), math.radians(fwd) * sign) @ Quaternion((0, 1, 0), math.radians(up) * sign))
        for s in "lr":
            foot = self.feet[s]
            self.two_bone("thigh_" + s, "calf_" + s, "foot_" + s, foot.translation, P(.12 if s == "r" else -.12, 0, 1))
            self.pb["foot_" + s].matrix = foot
            self.update()
        for s, k in (("r", "right"), ("l", "left")):
            self.arm(s, c[k], f)


def basis(fingers, thumb):
    x = fingers.normalized()
    y = (thumb - x * thumb.dot(x)).normalized()
    return Matrix((x, y, x.cross(y))).transposed()


def out(s, m):
    """Out of the palm: ahead x up is to its right in this space, so the left palm; the right one is the other way."""
    return m.col[2] if s == "l" else -m.col[2]


def make(name, c, poser):
    old = bpy.data.actions.get(name)
    if old: bpy.data.actions.remove(old)
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    poses = []
    poser.rig.animation_data.action = None
    for f in range(c["frames"] + 1):
        poser.pose(c, f)
        poses.append({b.name: b.matrix_basis.copy() for b in poser.pb})
    poser.rig.animation_data.action = act
    last = {}
    for f, pose in enumerate(poses):
        for b in poser.pb:
            loc, q, _ = pose[b.name].decompose()
            if b.name in last and last[b.name].dot(q) < 0: q.negate()
            last[b.name] = q
            b.rotation_quaternion = q
            b.keyframe_insert("rotation_quaternion", frame=f, group=b.name)
            if b.name == "pelvis":
                b.location = loc
                b.keyframe_insert("location", frame=f, group=b.name)
    return act


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    rig = bpy.data.objects[RIG]
    bpy.context.scene.render.fps = FPS
    hidden = [o for o in bpy.data.objects if o.type == 'MESH']
    states = {o.name: o.hide_viewport for o in hidden}
    for o in hidden: o.hide_viewport = True   # solving poses needs no skin
    poser = Poser(rig)
    only = args[args.index("only") + 1].split(",") if "only" in args else list(CLIPS)
    acts = {n: make(n, CLIPS[n], poser) for n in only}
    for o in hidden: o.hide_viewport = states[o.name]
    print("CLIPS", {n: tuple(a.frame_range) for n, a in acts.items()})
    if "preview" in args: preview(rig, acts, args[args.index("preview") + 1])
    if "save" in args: bpy.ops.wm.save_as_mainfile(filepath=args[args.index("save") + 1])
    if "export" in args: export(rig, args[args.index("export") + 1])


def export(rig, path):
    for a in list(bpy.data.actions):
        if a.name not in CLIPS: bpy.data.actions.remove(a)
    bpy.ops.object.select_all(action='DESELECT')
    rig.hide_viewport = False
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    rig.location = (0, 0, 0)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False,
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', bake_space_transform=False,
                             bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)


def preview(rig, acts, folder):
    """Both people in the pose, a strip per clip."""
    sc = bpy.context.scene
    show = {"SK_Human_Male", "SK_Eyes_M", "SK_Brows_M", "SK_Hair_M_long01", "SK_Lashes_M"}
    other = rig.copy()
    sc.collection.objects.link(other)
    other.location = (0, -2 * M, 0)
    other.rotation_mode = 'XYZ'
    other.rotation_euler = (0, 0, math.pi)
    for o in [o for o in bpy.data.objects if o.type == 'MESH']:
        o.hide_render = o.name not in show
        o.hide_viewport = o.hide_render
        if o.name in show:
            o.hide_set(False)
            m = o.copy()
            sc.collection.objects.link(m)
            m.parent = other
            for mod in m.modifiers:
                if mod.type == 'ARMATURE': mod.object = other
            m.hide_render = False
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'TEXTURE'
    sc.display.shading.show_cavity = True
    cam = bpy.data.objects.new("TradeCam", bpy.data.cameras.new("TradeCam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    views = {"side": ((-2.3, -0.475, 1.35), (0, -0.475, 1.12), 42), "eye": ((0, -0.02, 1.62), (0, -0.7, 1.2), 24), "hands": ((-0.75, -0.95, 1.55), (0, -0.475, 1.17), 45)}
    sc.render.resolution_x, sc.render.resolution_y = 480, 480
    sc.render.film_transparent = False
    os.makedirs(folder, exist_ok=True)
    pair = {"TradeGive": "TradeTake"}
    want = os.environ.get("VIEWS", "side").split(",")
    for n, act in acts.items():
        if n == "TradeTake": continue
        for r, a in ((rig, act), (other, bpy.data.actions.get(pair.get(n, n), act))):
            if r.animation_data is None: r.animation_data_create()
            r.animation_data.action = a
            if r.animation_data.action_slot is None: r.animation_data.action_slot = a.slots[0]
        step = int(os.environ.get("STEP", "8"))
        for f in range(0, CLIPS[n]["frames"] + 1, step):
            sc.frame_set(f)
            for v in want:
                pos, look, lens = views[v]
                for o in bpy.data.objects:   # through their own eyes there is no head
                    if o.name.startswith(("SK_Eyes_M", "SK_Hair_M_long01", "SK_Brows_M", "SK_Lashes_M")) and o.parent == rig: o.hide_render = v == "eye"
                cam.location = pos
                cam.rotation_euler = (Vector(look) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()
                cam.data.lens = lens
                cam.data.clip_start = 0.12 if v == "eye" else 0.05
                sc.render.filepath = os.path.join(folder, "%s_%s_%03d.png" % (n, v, f))
                bpy.ops.render.render(write_still=True)


main()
