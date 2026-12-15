import bpy, sys
a = sys.argv[sys.argv.index("--") + 1:]
for f in a:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f)
    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
    bones = arm.data.bones
    print("FBX", f.split('/')[-2], arm.name, len(bones), "hips", tuple(round(x, 4) for x in (arm.matrix_world @ bones[0].head_local)), bones[0].name,
          "head", tuple(round(x, 4) for x in (arm.matrix_world @ bones["head"].head_local)) if "head" in bones else "-")
    for o in sorted(bpy.data.objects, key=lambda o: o.name):
        if o.type == 'MESH':
            bb = [o.matrix_world @ __import__('mathutils').Vector(c) for c in o.bound_box]
            print("  ", o.name, len(o.data.vertices), round(max(v.z for v in bb), 3), [m.name for m in o.data.materials], len(o.data.shape_keys.key_blocks) if o.data.shape_keys else 0, o.matrix_world.to_scale().x)
