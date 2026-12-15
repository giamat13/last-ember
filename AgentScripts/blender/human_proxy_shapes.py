# Gives eyes, brows, lashes, hair and cloak the body's shape keys, so they follow every look slider.
# Then exports SK_Human_Male/Female.fbx (out dir = first arg after --).
import bpy, sys
from mathutils import Vector, kdtree
out = sys.argv[sys.argv.index("--") + 1]
save = "--save" in sys.argv

def islands(me):
    parent = list(range(len(me.vertices)))
    def find(i):
        while parent[i] != i: parent[i] = parent[parent[i]]; i = parent[i]
        return i
    for e in me.edges:
        a, b = find(e.vertices[0]), find(e.vertices[1])
        if a != b: parent[a] = b
    groups = {}
    for i in range(len(me.vertices)): groups.setdefault(find(i), []).append(i)
    return list(groups.values())

for sex, body_name in (("M", "SK_Human_Male"), ("F", "SK_Human_Female")):
    body = bpy.data.objects[body_name]
    rig = body.parent
    keys = body.data.shape_keys.key_blocks
    basis = keys[0]
    bw = body.matrix_world
    pos = [bw @ v.co for v in basis.data]
    tree = kdtree.KDTree(len(pos))
    for i, p in enumerate(pos): tree.insert(p, i)
    tree.balance()
    proxies = [o for o in bpy.data.objects if o.type == 'MESH' and o.parent == rig and o.name.startswith("SK_") and o != body]
    for o in proxies:
        me = o.data
        if me.shape_keys:  # rerun: start clean
            o.shape_key_clear()
        o.shape_key_add(name="Basis", from_mix=False)
        ow = o.matrix_world
        inv = ow.inverted().to_3x3()
        world = [ow @ v.co for v in me.vertices]
        rigid = o.name.startswith("SK_Eyes_")
        # Each vertex follows the nearest body vertices; an eyeball moves as one piece with its socket.
        if rigid:
            groups = islands(me)
            near = {}
            for g in groups:
                c = sum((world[i] for i in g), Vector()) / len(g)
                n = tree.find_n(c, 40)
                for i in g: near[i] = [(idx, 1.0) for _, idx, _ in n]
        else:
            near = {}
            for i, p in enumerate(world):
                n = tree.find_n(p, 4)
                near[i] = [(idx, 1.0 / max(d, 1e-4)) for _, idx, d in n]
        made = 0
        for k in keys[1:]:
            delta_body = [bw.to_3x3() @ (k.data[i].co - basis.data[i].co) for i in range(len(basis.data))]
            deltas = []
            biggest = 0.0
            for i in range(len(me.vertices)):
                tot = sum(w for _, w in near[i])
                d = sum((delta_body[idx] * w for idx, w in near[i]), Vector()) / tot
                deltas.append(d)
                biggest = max(biggest, d.length)
            if biggest < 0.0005: continue
            sk = o.shape_key_add(name=k.name, from_mix=False)
            for i, v in enumerate(me.vertices):
                sk.data[i].co = v.co + inv @ deltas[i]
            made += 1
        print("PROXY", o.name, "keys", made)
    for ob in bpy.data.objects: ob.select_set(False)
    rig.select_set(True)
    body.select_set(True)
    for o in proxies: o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    path = f"{out}/SK_Human_{'Male' if sex == 'M' else 'Female'}.fbx"
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
        axis_forward='-Z', axis_up='Y', use_mesh_modifiers=False, add_leaf_bones=False, bake_anim=False,
        mesh_smooth_type='FACE', use_armature_deform_only=False, primary_bone_axis='Y', secondary_bone_axis='X')
    print("EXPORTED", path)
if save: bpy.ops.wm.save_mainfile()
