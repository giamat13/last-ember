# The hide pack left where you died. Run: blender --background --python AgentScripts/blender/dropped_pack.py
import bpy, math, os
from mathutils import Vector, noise

bpy.ops.wm.read_factory_settings(use_empty=True)

def mat(name, rgb):
    m = bpy.data.materials.new(name); m.diffuse_color = (*rgb, 1); return m
hide, cord = mat("M_PackHide", (0.23, 0.13, 0.06)), mat("M_PackCord", (0.5, 0.38, 0.2))

def obj(name, verts, faces, m):
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.materials.append(m)
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for p in me.polygons: p.use_smooth = True
    return o

# a sagging sack: flat where it rests, gathered into a neck, with a ruffled mouth; creases run up to the tie
N = 40
profile = [(0.001,0.0),(0.17,0.004),(0.245,0.04),(0.26,0.10),(0.235,0.17),(0.17,0.23),(0.09,0.27),(0.055,0.295),(0.075,0.33),(0.115,0.355),(0.095,0.36),(0.02,0.32)]
verts = []
for i, (r, z) in enumerate(profile):
    for j in range(N):
        a = j / N * math.tau
        fold = 1 + 0.09 * math.sin(a * 11 + z * 6) * min(1, z / 0.25) + 0.16 * noise.noise(Vector((math.cos(a) * 2.2, math.sin(a) * 2.2, z * 9)))
        ruffle = 0.028 * math.sin(a * 6) if i >= 8 and i < 11 else 0
        lean = 0.35 * max(0, z - 0.15) # the neck flops to one side
        verts.append((r * fold * math.cos(a) * 1.12 + lean * 0.6, r * fold * math.sin(a), max(0, z + ruffle)))
faces = [(i*N+j, i*N+(j+1)%N, (i+1)*N+(j+1)%N, (i+1)*N+j) for i in range(len(profile)-1) for j in range(N)]
parts = [obj("SM_DroppedPack", verts, faces, hide)]

def torus(name, center, R, r, tilt=0):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=36, minor_segments=8, location=center, rotation=(0, tilt, 0))
    o = bpy.context.object; o.data.materials.append(cord); parts.append(o)
torus("tie", (0.085, 0, 0.29), 0.068, 0.012, 0.3)
torus("tie2", (0.087, 0, 0.305), 0.070, 0.009, 0.25)
for side in (-1, 1): # the loose ends of the cord
    pts = [(0.13, side*0.03, 0.29), (0.2, side*0.07, 0.24), (0.27, side*0.1, 0.14), (0.33, side*0.09, 0.012)]
    cu = bpy.data.curves.new("end", "CURVE"); cu.dimensions = "3D"; cu.bevel_depth = 0.008; cu.bevel_resolution = 1; cu.resolution_u = 6
    s = cu.splines.new("BEZIER"); s.bezier_points.add(len(pts)-1)
    for p, co in zip(s.bezier_points, pts): p.co = co; p.handle_left_type = p.handle_right_type = "AUTO"
    o = bpy.data.objects.new("end", cu); bpy.context.collection.objects.link(o); cu.materials.append(cord); parts.append(o)

bpy.ops.object.select_all(action="DESELECT")
for o in parts: o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.convert(target="MESH")
bpy.ops.object.join()
o = bpy.context.object; o.name = "SM_DroppedPack"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
o.data.calc_loop_triangles(); print("tris", len(o.data.loop_triangles))
out = os.path.abspath("Assets/_Game/Art/Resources/SM_DroppedPack.fbx")
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, apply_unit_scale=True, bake_space_transform=True, axis_forward="-Z", axis_up="Y", path_mode="STRIP")

# a look at it
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); bpy.context.collection.objects.link(cam)
cam.location = (0.75, -0.95, 0.65); cam.rotation_euler = (Vector((0.05, 0, 0.15)) - cam.location).to_track_quat("-Z", "Y").to_euler(); cam.data.lens = 55
s = bpy.context.scene; s.camera = cam; s.render.engine = "BLENDER_WORKBENCH"; s.display.shading.color_type = "MATERIAL"; s.display.shading.show_cavity = True
s.render.resolution_x, s.render.resolution_y = 800, 500; s.render.filepath = os.path.abspath("Tools/dev/gfx/site/pack.png")
bpy.ops.render.render(write_still=True)
