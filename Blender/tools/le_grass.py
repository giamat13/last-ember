"""Grass tuft texture for the terrain grass (Unity detail grass, billboard mode: same cost as before, also on Low).
Cold steppe grass of the late Ice Age: tussocks of thin blades, green at the base and dry straw at the tips, a few
seed heads. Rendered in Blender, orthographic, on a transparent background, to T_GrassClump.png.
Loaded by le_all.py."""
import math
import os
import random
import bpy
import bmesh
from mathutils import Vector


def _grass_material():
    m = bpy.data.materials.get("M_tmp_GrassBlade") or bpy.data.materials.new("M_tmp_GrassBlade")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    attr = nt.nodes.new('ShaderNodeAttribute')
    attr.attribute_name = "Col"
    nt.links.new(attr.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = 0.7
    nt.links.new(bsdf.outputs['BSDF'], out.inputs['Surface'])
    return m


def _lerp(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def build_grass_tuft(seed=7, blades=70):
    """Narrow roots that fan out, so the bottom of the billboard is sparse and blends with the ground."""
    reset_scene()
    rnd = random.Random(seed)
    bm = bmesh.new()
    col = bm.loops.layers.color.new("Col")
    base_c, mid_c, dry_c = (0.13, 0.15, 0.05), (0.24, 0.28, 0.1), (0.55, 0.47, 0.25)
    clumps = [(-0.2, 0.85), (0.03, 1.0), (0.24, 0.75)]
    for k in range(blades):
        cx, ch = clumps[k % len(clumps)]
        x0 = cx + rnd.gauss(0.0, 0.025)
        h = ch * rnd.uniform(0.45, 0.95)
        lean = rnd.gauss(0.0, 0.28) + (x0 - cx) * 6.0
        bend = rnd.uniform(0.1, 0.5) * (1 if lean >= 0 else -1)
        w0 = rnd.uniform(0.004, 0.0075)
        dry = rnd.uniform(0.25, 1.0)          # how far down the straw colour reaches
        tint = rnd.uniform(-0.04, 0.04)
        depth = rnd.uniform(-0.2, 0.2)        # in front of / behind, for overlap order only
        segs = 9
        left, right = [], []
        for s in range(segs + 1):
            t = s / segs
            ang = lean * t + bend * t * t
            x = x0 + math.sin(ang) * h * t * 0.9
            z = math.cos(ang * 0.6) * h * t
            w = w0 * (1.0 - t ** 1.6) + 0.0006
            c = _lerp(base_c, mid_c, min(1.0, t * 2.2))
            c = _lerp(c, dry_c, max(0.0, (t - (1.0 - dry)) / max(0.05, dry)) * 0.9)
            c = (max(0, c[0] + tint), max(0, c[1] + tint * 0.6), max(0, c[2]))
            left.append((bm.verts.new((x - w, depth, z)), c))
            right.append((bm.verts.new((x + w, depth, z)), c))
        for s in range(segs):
            f = bm.faces.new((left[s][0], right[s][0], right[s + 1][0], left[s + 1][0]))
            for loop, cc in zip(f.loops, (left[s][1], right[s][1], right[s + 1][1], left[s + 1][1])):
                loop[col] = (cc[0], cc[1], cc[2], 1.0)
        # a seed head on some of the tall blades: a thin spike of little grains
        if h > 0.6 * ch and rnd.random() < 0.3:
            tip = left[-1][0].co.copy()
            for g in range(7):
                gp = tip + Vector((rnd.gauss(0, 0.004), 0, -g * 0.012))
                gv = [bm.verts.new(gp + Vector(o)) for o in ((-0.006, -0.01, 0), (0.006, -0.01, 0), (0, -0.01, 0.014), (0, -0.01, -0.012))]
                f = bm.faces.new((gv[0], gv[3], gv[1], gv[2]))
                for loop in f.loops:
                    loop[col] = (0.42, 0.34, 0.17, 1.0)
    me = bpy.data.meshes.new("grass_tuft")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("grass_tuft", me)
    link(ob)
    ob.data.materials.append(_grass_material())
    return ob


def grass_blade_texture(path=None, w=64, h=256):
    """Colour strip for the 3D tuft: v = up the blade (dark base -> green -> straw tip), u = how far down the straw reaches."""
    img = bpy.data.images.new("T_GrassBlade_BaseColor", w, h, alpha=False)
    rnd = random.Random(3)
    base_c, mid_c, dry_c = (0.11, 0.13, 0.045), (0.23, 0.27, 0.09), (0.56, 0.48, 0.26)
    px = []
    for y in range(h):
        t = y / (h - 1)
        for x in range(w):
            dry = 0.2 + 0.8 * x / (w - 1)
            c = _lerp(base_c, mid_c, min(1.0, t * 2.0))
            c = _lerp(c, dry_c, max(0.0, (t - (1.0 - dry)) / max(0.05, dry)) * 0.9)
            n = 1.0 + (rnd.random() - 0.5) * 0.06                       # faint streaks along the blade
            px += [c[0] * n, c[1] * n, c[2] * n, 1.0]
    img.pixels = px
    img.filepath_raw = path or os.path.join(MODEL_DIR, "..", "Textures", "Models", "T_GrassBlade_BaseColor.png")
    img.file_format = 'PNG'
    img.save()
    return img


def build_grass_mesh(seed=11, blades=48, segs=4, radius=0.45, clumps=3):
    """Real 3D grass patch for the detail grass (GPU instanced): a few tussocks whose blades fan out in every
    direction plus loose single blades, spread over a disc so neighbouring patches merge into a meadow.
    About 770 triangles. Normals lean up so the patch is lit softly like a mass of grass, not like flat cards."""
    reset_scene()
    rnd = random.Random(seed)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    up = Vector((0, 0, 1))
    centres = []
    for _ in range(clumps):
        a, r = rnd.uniform(0, 2 * math.pi), radius * math.sqrt(rnd.uniform(0.0, 0.6))
        centres.append(Vector((math.cos(a) * r, math.sin(a) * r, 0)))
    for k in range(blades):
        yaw = rnd.uniform(0, 2 * math.pi)
        d = Vector((math.cos(yaw), math.sin(yaw), 0))
        side = Vector((-d.y, d.x, 0))
        if rnd.random() < 0.8:
            root = centres[k % clumps] + d * rnd.uniform(0.0, 0.05)
        else:                                   # a loose blade somewhere in the patch
            a, r = rnd.uniform(0, 2 * math.pi), radius * math.sqrt(rnd.random())
            root = Vector((math.cos(a) * r, math.sin(a) * r, 0))
        h = rnd.uniform(0.3, 0.6) * (1.15 if rnd.random() < 0.25 else 1.0)
        lean = rnd.uniform(0.15, 0.6)
        w0 = rnd.uniform(0.006, 0.011)
        twist = rnd.uniform(-0.6, 0.6)
        u = rnd.uniform(0.03, 0.97)
        pts = []
        for s in range(segs + 1):
            t = s / segs
            p = root + d * (math.sin(lean * t) * h * t * 0.9 + lean * lean * h * t ** 3 * 0.35) + up * (h * t * (1.0 - 0.3 * lean * t * t))
            w = w0 * (1.0 - t ** 1.4) + 0.0005
            sd = (side * math.cos(twist * t) + d * math.sin(twist * t)).normalized()
            pts.append((p - sd * w, p + sd * w, t))
        # two single-sided sheets back to back: both sides get the same up-leaning normals (no black backs,
        # no double-sided shader needed)
        for flip in (False, True):
            rows = [(bm.verts.new(a), bm.verts.new(b), t) for a, b, t in pts]
            for s in range(segs):
                a, b = rows[s], rows[s + 1]
                quad = [(a[0], (u - 0.01, a[2])), (a[1], (u + 0.01, a[2])), (b[1], (u + 0.01, b[2])), (b[0], (u - 0.01, b[2]))]
                if flip:
                    quad.reverse()
                f = bm.faces.new([q[0] for q in quad])
                for loop, q in zip(f.loops, quad):
                    loop[uvl].uv = q[1]
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new("SM_GrassTuft")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("SM_GrassTuft", me)
    link(ob)
    # soft "grass mass" normals: mostly up, a bit outwards from the tuft centre
    cn = []
    for loop in me.loops:
        co = me.vertices[loop.vertex_index].co
        out = Vector((co.x, co.y, 0))
        n = (up * 0.8 + (out.normalized() * 0.35 if out.length > 1e-4 else Vector())).normalized()
        cn.append(n)
    me.normals_split_custom_set(cn)
    mat = bpy.data.materials.new("M_GrassTuft")
    me.materials.append(mat)
    return ob


def make_grass_mesh():
    ob = build_grass_mesh()
    grass_blade_texture()
    path = export_fbx([ob], "Plants/SM_GrassTuft.fbx")
    return path, len(ob.data.polygons)


def render_grass_tuft(size=512, samples=48):
    """Orthographic shot from the front, transparent background, soft light from the front and above."""
    sc = bpy.context.scene
    cam_d = bpy.data.cameras.new("grass_cam")
    cam_d.type = 'ORTHO'
    cam_d.ortho_scale = 1.12
    cam = bpy.data.objects.new("grass_cam", cam_d)
    sc.collection.objects.link(cam)
    cam.location = (0.0, -3.0, 0.56)          # bottom of the frame = the ground line
    cam.rotation_euler = (math.radians(90), 0.0, 0.0)
    sc.camera = cam
    sun_d = bpy.data.lights.new("grass_sun", 'SUN')
    sun_d.energy = 3.0
    sun = bpy.data.objects.new("grass_sun", sun_d)
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(60), 0.0, math.radians(-20))
    world = sc.world or bpy.data.worlds.new("World")
    sc.world = world
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs['Color'].default_value = (0.6, 0.65, 0.7, 1.0)
    bg.inputs['Strength'].default_value = 0.8
    try:
        sc.render.engine = 'CYCLES'
    except TypeError:
        pass
    sc.cycles.samples = samples
    sc.render.film_transparent = True
    sc.render.resolution_x = size
    sc.render.resolution_y = size
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGBA'
    try:
        sc.view_settings.view_transform = 'Standard'
    except TypeError:
        pass
    path = bpy.path.abspath(r"c:\Users\furst\code\last-ember\Assets\_Game\Art\Textures\Models\T_GrassClump.png")
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return path
