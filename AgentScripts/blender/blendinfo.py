import bpy
print("TEXTS", [t.name for t in bpy.data.texts])
for c in bpy.data.collections: print("COL", c.name, [o.name for o in c.objects][:20])
for o in bpy.data.objects:
    sk = len(o.data.shape_keys.key_blocks) if o.type=='MESH' and o.data.shape_keys else 0
    print("OBJ", o.name, o.type, o.parent.name if o.parent else None, sk, [m.type for m in o.modifiers])
