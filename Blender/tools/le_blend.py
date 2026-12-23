"""Last Ember Blender helpers.

Run inside Blender:  exec(open(r"<repo>/Blender/tools/le_blend.py").read())
Rules (CLAUDE.md): 1 unit = 1 m, SM_/SK_/T_/M_ names, _LOD0/1/2, FBX Forward -Z Up Y, transforms applied.
Workflow per model: build a detailed high-poly + procedural material -> make a game mesh (LOD0)
-> unwrap -> bake colour / normal / roughness (+AO) from the high-poly -> LOD1/LOD2 by decimation
-> screenshot check -> FBX + PNG textures into Assets/_Game/Art.
"""
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix, noise

ROOT = r"c:\Users\furst\code\last-ember"
BLEND_DIR = os.path.join(ROOT, "Blender")
MODEL_DIR = os.path.join(ROOT, "Assets", "_Game", "Art", "Models")
TEX_DIR = os.path.join(ROOT, "Assets", "_Game", "Art", "Textures", "Models")
SHOT_DIR = os.path.join(ROOT, "Screenshots", "Models")
for _d in (BLEND_DIR, MODEL_DIR, TEX_DIR, SHOT_DIR):
    os.makedirs(_d, exist_ok=True)


# ---------------------------------------------------------------- scene

def reset_scene():
    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.textures,
                 bpy.data.curves, bpy.data.armatures, bpy.data.actions, bpy.data.node_groups):
        for b in list(coll):
            if b.users == 0:
                coll.remove(b)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 1.0
    return sc


def collection(name):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(c)
    return c


def link(obj, coll=None):
    (coll or bpy.context.scene.collection).objects.link(obj)
    return obj


def mesh_object(name, bm=None, coll=None):
    me = bpy.data.meshes.new(name)
    if bm is not None:
        bm.to_mesh(me)
        bm.free()
    ob = bpy.data.objects.new(name, me)
    return link(ob, coll)


def select_only(*objs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]


def apply_modifiers(obj):
    select_only(obj)
    dg = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(ev)
    old = obj.data
    obj.modifiers.clear()
    obj.data = me
    if old.users == 0:
        bpy.data.meshes.remove(old)
    return obj


def apply_transform(obj):
    select_only(obj)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)


def tris(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


def shade_smooth(obj, angle=None):
    for p in obj.data.polygons:
        p.use_smooth = True
    if angle is not None:
        try:
            select_only(obj)
            bpy.ops.object.shade_auto_smooth(angle=math.radians(angle))
        except Exception:
            pass


def duplicate(obj, name, coll=None):
    o = obj.copy()
    o.data = obj.data.copy()
    o.name = name
    o.data.name = name
    o.modifiers.clear() if False else None
    return link(o, coll)


def decimate(obj, ratio):
    m = obj.modifiers.new("Decimate", 'DECIMATE')
    m.ratio = ratio
    m.use_collapse_triangulate = True
    return apply_modifiers(obj)


def displace(obj, tex, strength, mid=0.5, coords='LOCAL', direction='NORMAL'):
    m = obj.modifiers.new("Displace", 'DISPLACE')
    m.texture = tex
    m.strength = strength
    m.mid_level = mid
    m.texture_coords = coords
    m.direction = direction
    return m


def noise_tex(name, kind='VORONOI', size=0.5, **kw):
    t = bpy.data.textures.new(name, kind)
    t.noise_scale = size
    for k, v in kw.items():
        setattr(t, k, v)
    return t


# ---------------------------------------------------------------- materials

def node_mat(name):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    out.location = (900, 0)
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    bsdf.location = (600, 0)
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    return m, nt, bsdf


def inp(node, *names):
    for n in names:
        if n in node.inputs:
            return node.inputs[n]
    raise KeyError(names)


def baked_material(name, color_img, normal_img=None, rough_img=None, alpha=False):
    m, nt, bsdf = node_mat(name)
    tc = nt.nodes.new('ShaderNodeTexImage'); tc.image = color_img; tc.location = (0, 300)
    nt.links.new(tc.outputs['Color'], inp(bsdf, 'Base Color'))
    if not alpha:
        color_img.alpha_mode = 'CHANNEL_PACKED'     # alpha holds smoothness, not coverage: don't darken the colour
    if alpha:
        nt.links.new(tc.outputs['Alpha'], inp(bsdf, 'Alpha'))
        try:
            m.surface_render_method = 'DITHERED'
        except Exception:
            pass
    if rough_img:
        tr = nt.nodes.new('ShaderNodeTexImage'); tr.image = rough_img; tr.location = (0, 0)
        tr.image.colorspace_settings.name = 'Non-Color'
        nt.links.new(tr.outputs['Color'], inp(bsdf, 'Roughness'))
    if normal_img:
        tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = normal_img; tn.location = (0, -300)
        tn.image.colorspace_settings.name = 'Non-Color'
        nm = nt.nodes.new('ShaderNodeNormalMap'); nm.location = (300, -300)
        nt.links.new(tn.outputs['Color'], nm.inputs['Color'])
        nt.links.new(nm.outputs['Normal'], inp(bsdf, 'Normal'))
    return m


# ---------------------------------------------------------------- uv + bake

def smart_uv(obj, angle=66, margin=0.004, island_margin=None):
    select_only(obj)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=island_margin or margin,
                             scale_to_bounds=False)
    try:
        bpy.ops.uv.pack_islands(margin=margin, rotate=True)
    except Exception:
        pass
    bpy.ops.object.mode_set(mode='OBJECT')


def new_image(name, size, alpha=False, non_color=False, color=(0.5, 0.5, 0.5, 1.0)):
    img = bpy.data.images.get(name)
    if img is not None:
        bpy.data.images.remove(img)
    w, h = (size, size) if isinstance(size, int) else size
    img = bpy.data.images.new(name, w, h, alpha=alpha, float_buffer=False)
    img.generated_color = color
    if non_color:
        img.colorspace_settings.name = 'Non-Color'
    return img


def _cycles(samples=8):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    try:
        sc.cycles.use_denoising = False
    except Exception:
        pass
    return sc


def _target_node(obj, img):
    """Put an active image node holding img into every material of obj (bake target)."""
    nodes = []
    for slot in obj.material_slots:
        m = slot.material
        nt = m.node_tree
        n = nt.nodes.get("__bake__") or nt.nodes.new('ShaderNodeTexImage')
        n.name = "__bake__"
        n.image = img
        n.location = (-400, -600)
        nt.nodes.active = n
        nodes.append((nt, n))
    return nodes


def bake(low, high, kind, img, extrusion=0.03, max_ray=0.0, samples=8, margin=16):
    """kind: DIFFUSE (colour only), NORMAL (tangent), ROUGHNESS, AO, EMIT."""
    sc = _cycles(samples)
    b = sc.render.bake
    b.use_selected_to_active = high is not None
    b.cage_extrusion = extrusion
    b.max_ray_distance = max_ray
    b.margin = margin
    try:
        b.margin_type = 'EXTEND'
    except Exception:
        pass
    b.use_clear = True
    b.target = 'IMAGE_TEXTURES'
    if kind == 'DIFFUSE':
        b.use_pass_direct = False
        b.use_pass_indirect = False
        b.use_pass_color = True
    if kind == 'NORMAL':
        b.normal_space = 'TANGENT'
    nodes = _target_node(low, img)
    # Only the high-poly may be seen by bake rays (AO/shadows): hide everything else, make the low-poly invisible.
    keep = {low.name, high.name if high else ""}
    hidden = [o for o in bpy.data.objects if o.name not in keep and not o.hide_render]
    for o in hidden:
        o.hide_render = True
    vis = {a: getattr(low, a) for a in ("visible_diffuse", "visible_glossy", "visible_shadow", "visible_transmission")}
    if high is not None:
        for a in vis:
            setattr(low, a, False)
    if high is not None:
        select_only(low, high)
        high.select_set(True)
        bpy.context.view_layer.objects.active = low
    else:
        select_only(low)
    try:
        bpy.ops.object.bake(type=kind)
    finally:
        for nt, n in nodes:
            nt.nodes.remove(n)
        for o in hidden:
            o.hide_render = False
        for a, v in vis.items():
            setattr(low, a, v)
    return img


BAKE_DIR = os.path.join(BLEND_DIR, "bakes")   # working maps that the game does not need (roughness)


def pack_smoothness(col, rough, max_smooth=0.3):
    """Unity URP Lit reads smoothness from the base colour alpha: alpha = 1 - roughness.
    One texture instead of two (cheaper on weak PCs). Clamped so empty UV space (roughness 0)
    does not make far mips shiny. Raise max_smooth for wet or polished things."""
    import numpy as np
    n = col.size[0] * col.size[1] * 4
    c = np.empty(n, dtype=np.float32); col.pixels.foreach_get(c)
    r = np.empty(n, dtype=np.float32); rough.pixels.foreach_get(r)
    c[3::4] = np.clip(1.0 - r[0::4], 0.0, max_smooth)
    col.pixels.foreach_set(c)


def save_png(img, name, folder=None):
    os.makedirs(folder or TEX_DIR, exist_ok=True)
    path = os.path.join(folder or TEX_DIR, name + ".png")
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    return path


def bake_set(low, high, base, size=1024, ao=True, rough=True, extrusion=0.03, max_ray=0.0, ao_strength=0.6,
             color_from_low=True, max_smooth=0.3):
    """Bake colour (x AO), normal, roughness from high to low and give low the baked material.
    Returns dict of images."""
    col = new_image("T_%s_BaseColor" % base, size, alpha=True)
    # Procedural materials work in object space, so colour and roughness are baked straight on the game mesh
    # (no ray misses on sharp edges). Only the normal map needs the high-poly.
    bake(low, None if color_from_low else high, 'DIFFUSE', col, extrusion, max_ray)
    if ao:
        aoi = new_image("tmp_ao", size)
        # AO from the game mesh itself: selected-to-active AO turns black where cage rays graze sharp edges
        bake(low, None, 'AO', aoi, extrusion, max_ray, samples=32)
        import numpy as np
        n = col.size[0] * col.size[1] * 4
        px = np.empty(n, dtype=np.float32); col.pixels.foreach_get(px)
        ap = np.empty(n, dtype=np.float32); aoi.pixels.foreach_get(ap)
        a = 1.0 - ao_strength * (1.0 - ap[0::4])
        for c in range(3):
            px[c::4] *= a
        col.pixels.foreach_set(px)
        bpy.data.images.remove(aoi)
    nor = new_image("T_%s_Normal" % base, size, non_color=True, color=(0.5, 0.5, 1.0, 1.0))
    bake(low, high, 'NORMAL', nor, extrusion, max_ray)
    out = {"color": col, "normal": nor}
    if rough:
        r = new_image("T_%s_Roughness" % base, size, non_color=True)
        bake(low, None if color_from_low else high, 'ROUGHNESS', r, extrusion, max_ray)
        out["rough"] = r
        pack_smoothness(col, r, max_smooth)
    for k, im in out.items():
        save_png(im, im.name, BAKE_DIR if k == "rough" else None)
    m = baked_material("M_" + base, out["color"], out["normal"], out.get("rough"))
    low.data.materials.clear()
    low.data.materials.append(m)
    return out


# ---------------------------------------------------------------- export

def export_fbx(objs, rel_path, colors="SRGB"):
    """rel_path like 'Rocks/SM_Rock_Large_A.fbx' under Assets/_Game/Art/Models. colors="LINEAR": vertex colours are plain numbers for a shader."""
    path = os.path.join(MODEL_DIR, rel_path)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    select_only(*objs)
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=True, axis_forward='-Z', axis_up='Y', colors_type=colors, object_types={'MESH', 'ARMATURE', 'EMPTY'},
        use_mesh_modifiers=True, mesh_smooth_type='FACE', use_tspace=True, add_leaf_bones=False,
        bake_anim=any(o.type == 'ARMATURE' for o in objs), path_mode='STRIP', embed_textures=False)
    return path


def save_blend(name):
    path = os.path.join(BLEND_DIR, name + ".blend")
    bpy.ops.wm.save_as_mainfile(filepath=path, check_existing=False, copy=True)
    return path


# ---------------------------------------------------------------- look-dev stage

def stage(sun_strength=3.5, ground=True, size=6.0):
    """A neutral outdoor-ish stage for screenshots."""
    sc = bpy.context.scene
    w = sc.world or bpy.data.worlds.new("World")
    sc.world = w
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs[0].default_value = (0.55, 0.62, 0.72, 1)
    bg.inputs[1].default_value = 0.9
    sun = bpy.data.objects.get("LE_Sun")
    if sun is None:
        ld = bpy.data.lights.new("LE_Sun", 'SUN')
        ld.energy = sun_strength
        ld.angle = math.radians(3)
        sun = link(bpy.data.objects.new("LE_Sun", ld))
        sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(35))
    if ground and bpy.data.objects.get("LE_Ground") is None:
        bm = bmesh.new()
        bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=size)
        g = mesh_object("LE_Ground", bm)
        m, nt, bsdf = node_mat("M_LE_Ground")
        inp(bsdf, 'Base Color').default_value = (0.16, 0.14, 0.11, 1)
        inp(bsdf, 'Roughness').default_value = 0.95
        g.data.materials.append(m)
    return sun


def hide_except(*keep):
    names = {o.name for o in keep} | {"LE_Sun", "LE_Ground"}
    for o in bpy.data.objects:
        o.hide_set(o.name not in names)
        o.hide_render = o.name not in names


print("le_blend loaded")
