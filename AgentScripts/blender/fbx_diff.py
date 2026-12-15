import bpy, sys
a, b = sys.argv[sys.argv.index("--") + 1:]
def load(f):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f)
    r = {}
    for o in bpy.data.objects:
        if o.type == 'MESH':
            src = o.data.shape_keys.key_blocks[0].data if o.data.shape_keys else o.data.vertices
            r[o.name] = [o.matrix_world @ v.co for v in src]
    return r
A, B = load(a), load(b)
for n in sorted(A):
    if n in B and len(A[n]) == len(B[n]):
        print("DIFF", n, round(max((p - q).length for p, q in zip(A[n], B[n])) * 1000, 2), "mm")
