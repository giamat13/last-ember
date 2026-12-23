"""The rocks of the game out of scanned ones (Poly Haven rock_moss_set_02, CC0).

blender -b -Y --python Blender/tools/le_boulders.py -- [textures] [check]
Models -> Art/Models/Rocks/SM_Rock_*.fbx, textures (one pair for all rocks) -> Art/Textures/Rocks/T_Rock_{Color,Shape}.jpg
Vertex colour: r = sky light that gets in, g = 0 (rocks do not move). Shape: normal x, normal y (OpenGL), light in the cracks.
"""
import bpy, sys, os, math
import numpy as np
from mathutils import Euler, Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import le_trees as T
import le_blend as L

SCAN = T.SCANS + "/rock_moss_set_02"
TEX = T.ROOT + "/Assets/_Game/Art/Textures/Rocks"
# scan, turned by (degrees), size in the game (m), part under the ground (m), triangles of the three levels of detail
ROCKS = {
    "Large_A": ("rock11", (0, 0, 0), (2.45, 1.92, 1.58), 0.16, (4600, 1300, 420)),
    "Slab_A": ("rock10", (0, 0, 0), (3.10, 2.18, 0.82), 0.18, (4200, 1200, 400)),
    "Tall_A": ("rock07", (0, -90, 0), (1.15, 1.45, 2.45), 0.16, (4200, 1200, 400)),
    "Angular_A": ("rock13", (0, 0, 0), (2.10, 1.55, 1.62), 0.14, (4600, 1300, 420)),
    "Medium_A": ("rock08", (0, 0, 0), (1.28, 1.08, 0.76), 0.12, (2600, 750, 240)),
    "Small_A": ("rock12", (0, 0, 0), (0.60, 0.55, 0.38), 0.12, (900, 320, 110)),
}


def textures():
    def load(name):
        im = bpy.data.images.load(f"{SCAN}/textures/{name}")
        im.colorspace_settings.name = "Non-Color"
        a = np.empty(im.size[0] * im.size[1] * 4, "f"); im.pixels.foreach_get(a)
        return a.reshape(im.size[1], im.size[0], 4)

    def blur(a, r):
        for ax in (0, 1, 0, 1):
            p = np.cumsum(np.pad(a, [(r + 1, r) if k == ax else (0, 0) for k in (0, 1)], "edge"), ax, dtype="d")
            a = (np.take(p, range(2 * r + 1, p.shape[ax]), ax) - np.take(p, range(0, p.shape[ax] - 2 * r - 1), ax)) / (2 * r + 1)
        return a.astype("f")

    c, n = load("rock_moss_set_02_diff_4k.jpg"), load("rock_moss_set_02_nor_gl_4k.exr")
    g = c[..., :3] @ np.array((0.3, 0.6, 0.1), "f")
    n[..., 2] = np.clip(0.8 + (g - blur(g, 12)) * 2.2, 0.25, 1)
    os.makedirs(TEX, exist_ok=True)
    for name, a in (("Color", c), ("Shape", n)):
        a[..., 3] = 1
        out = bpy.data.images.new(name, a.shape[1], a.shape[0]); out.colorspace_settings.name = "Non-Color"
        out.pixels.foreach_set(np.clip(a, 0, 1).ravel()); out.filepath_raw = f"{TEX}/T_Rock_{name}.jpg"; out.file_format = "JPEG"; out.save(quality=93)


def shade(o):
    """Sky light at every point: rays up and outwards that meet neither the rock nor the ground."""
    me = o.data
    tree = BVHTree.FromPolygons([v.co for v in me.vertices], [p.vertices for p in me.polygons])
    rays = [Vector((math.cos(i * 2.39996) * math.sqrt(1 - z * z), math.sin(i * 2.39996) * math.sqrt(1 - z * z), z)) for i in range(48) for z in [(i + 0.5) / 48 * 1.6 - 0.6]]
    sky = np.zeros(len(me.vertices), "f")
    for v in me.vertices:
        near = [r for r in rays if r.dot(v.normal) > 0.05]
        # what hits the ground still brings a little light back
        got = sum(r.dot(v.normal) * (0 if tree.ray_cast(v.co + v.normal * 0.01, r)[0] else 1 if r.z > 0 else 0.35) for r in near)
        sky[v.index] = got / max(sum(r.dot(v.normal) for r in near), 1e-4)
    at = np.empty(len(me.loops), "i"); me.loops.foreach_get("vertex_index", at)
    c = np.zeros((len(at), 4), "f"); c[:, 0] = np.clip(0.15 + 0.85 * sky[at], 0, 1); c[:, 3] = 1
    me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER").data.foreach_set("color", c.ravel())


def make(name, mat):
    scan, turn, size, sunk, faces = ROCKS[name]
    with bpy.data.libraries.load(f"{SCAN}/rock_moss_set_02.blend", link=False) as (s, d):
        d.objects = [n for n in s.objects if n.endswith(scan)]
    src, out = d.objects[0], []
    me = src.data
    me.transform(Euler([math.radians(a) for a in turn]).to_matrix().to_4x4())
    co = np.empty(len(me.vertices) * 3, "f"); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    lo, hi = co.min(0), co.max(0)
    co = (co - (lo + hi) / 2) / (hi - lo) * size + (0, 0, size[2] / 2 - sunk)
    me.vertices.foreach_set("co", co.astype("f").ravel()); me.update()
    me.materials.clear(); me.materials.append(mat)
    for i, count in enumerate(faces):
        o = bpy.data.objects.new(f"SM_Rock_{name}_LOD{i}", me.copy())
        bpy.context.scene.collection.objects.link(o)
        o.modifiers.new("t", "TRIANGULATE")
        k = o.modifiers.new("d", "DECIMATE"); k.ratio = count / sum(len(p.vertices) - 2 for p in me.polygons)
        done = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        o.modifiers.clear(); o.data = done
        done.attributes.remove(done.attributes["custom_normal"]) if "custom_normal" in done.attributes else None
        done.polygons.foreach_set("use_smooth", np.ones(len(done.polygons), bool)); done.update()
        shade(o)
        print(f"{o.name}: triangles {len(done.polygons)}, size {tuple(round(q, 2) for q in o.dimensions)}")
        out.append(o)
    L.export_fbx(out, f"Rocks/SM_Rock_{name}.fbx", "LINEAR")
    return out


def check(rocks):
    sc = bpy.context.scene
    x = 0
    for lods in rocks:
        for i, o in enumerate(lods):
            o.location = (x + ROCKS[o.name[8:-5]][2][0] / 2, i * 3.2, 0)
        x += ROCKS[lods[0].name[8:-5]][2][0] + 0.35
    for e in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try: sc.render.engine = e; break
        except TypeError: pass
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    b = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND"); b.inputs[0].default_value = (0.55, 0.62, 0.72, 1); b.inputs[1].default_value = 0.8
    s = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); s.data.energy = 3.5; s.rotation_euler = (0.8, 0.2, 0.7); sc.collection.objects.link(s)
    bpy.ops.mesh.primitive_plane_add(size=80)
    c = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(c); sc.camera = c
    c.data.type = "ORTHO"; c.data.ortho_scale = x + 0.5
    t = math.radians(28); c.location = Vector((x / 2, 3.2, 0.6)) + Vector((0, -math.cos(t), math.sin(t))) * 40; c.rotation_euler = (math.pi / 2 - t, 0, 0)
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x = 1600; sc.render.resolution_y = 760; sc.render.filepath = T.WORK + "/shots/rocks.png"
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    what = sys.argv[sys.argv.index("--") + 1:]
    if "textures" in what:
        textures()
    L.reset_scene()
    mat = T.show_material(TEX + "/T_Rock_Color.jpg")
    rocks = [make(n, mat) for n in ROCKS]
    if "check" in what:
        check(rocks)
