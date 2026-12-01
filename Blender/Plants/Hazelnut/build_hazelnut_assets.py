import bpy, zipfile, os, tempfile
from mathutils import Vector
ROOT=os.path.abspath('.')
SRC=os.path.join(tempfile.gettempdir(),'last_ember_hazelnut_source')
OUT=os.path.join(ROOT,'Assets','_Game','Art','Models','Plants','Hazelnut')
ITEM_OUT=os.path.join(ROOT,'Assets','_Game','Art','Models','Items')
os.makedirs(SRC,exist_ok=True); os.makedirs(OUT,exist_ok=True); os.makedirs(ITEM_OUT,exist_ok=True)
with zipfile.ZipFile(os.path.join(ROOT,'hazelnut_plant_two_variants.zip')) as z: z.extractall(SRC)
with zipfile.ZipFile(os.path.join(ROOT,'Hazelnut_Realistic_Unity_Package.zip')) as z: z.extractall(SRC)
def clear():
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
def export_selection(path):
    bpy.ops.object.select_all(action='DESELECT')
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active=meshes[0] if meshes else None
    if len(meshes)>1: bpy.ops.object.join()
    bpy.context.view_layer.objects.active.name=os.path.splitext(os.path.basename(path))[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, bake_space_transform=False,
        object_types={'MESH'}, axis_forward='-Z', axis_up='Y', path_mode='COPY', embed_textures=True,
        add_leaf_bones=False, use_mesh_modifiers=True, mesh_smooth_type='FACE')
    for o in bpy.context.scene.objects:
        if o.type=='MESH': print('EXPORTED',os.path.basename(path),o.name,len(o.data.polygons),'polygons')
# plant variants, simplified into repeated-instance LODs
for variant in ('with_nuts','without_nuts'):
    clear()
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC,f'hazelnut_plant_{variant}.glb'))
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
    print('VARIANT',variant,'objects',[(o.name,len(o.data.polygons)) for o in meshes])
    # plant mesh originally Z-up. decimation preserves per-part materials and vertex-colour shading.
    for lod,ratio in enumerate((0.055,0.018,0.006)):
        clear()
        bpy.ops.import_scene.gltf(filepath=os.path.join(SRC,f'hazelnut_plant_{variant}.glb'))
        for o in [x for x in bpy.context.scene.objects if x.type=='MESH']:
            # Fine leaf veins add a large number of detached triangles and disappear at gameplay distance.
            if o.name == 'Leaf vein network':
                bpy.data.objects.remove(o, do_unlink=True)
                continue
            mod=o.modifiers.new('Hazel LOD reduction','DECIMATE'); mod.ratio=ratio
            bpy.context.view_layer.objects.active=o; bpy.ops.object.modifier_apply(modifier=mod.name)
        # One named mesh per exported LOD keeps the editor prefab builder deterministic.
        export_selection(os.path.join(OUT,f'SM_Hazelnut_{"WithNuts" if variant=="with_nuts" else "WithoutNuts"}_LOD{lod}.fbx'))
# a portable harvestable nut from the realistic OBJ, reduced for a small inventory/world pickup mesh
clear()
bpy.ops.wm.obj_import(filepath=os.path.join(SRC,'Hazelnut_Realistic.obj'))
for o in [x for x in bpy.context.scene.objects if x.type=='MESH']:
    o.name='SM_Item_Hazelnut'
    o.scale=(0.015,0.015,0.015)
    bpy.context.view_layer.objects.active=o
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    mod=o.modifiers.new('Inventory nut reduction','DECIMATE'); mod.ratio=0.025
    bpy.context.view_layer.objects.active=o; bpy.ops.object.modifier_apply(modifier=mod.name)
export_selection(os.path.join(ITEM_OUT,'SM_Item_Hazelnut.fbx'))
# Render a clean visual check of the furnished plant in Blender.
clear(); bpy.ops.import_scene.gltf(filepath=os.path.join(SRC,'hazelnut_plant_with_nuts.glb'))
scene=bpy.context.scene; scene.render.engine='CYCLES'; scene.cycles.samples=24
scene.render.resolution_x=900; scene.render.resolution_y=900; scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'; scene.render.filepath=os.path.join(ROOT,'Screenshots','Hazelnut_Plant_Check.png')
scene.world.color=(0.12,0.12,0.12)
# ortho camera from front quarter looking at 1.35 m
bpy.ops.object.camera_add(location=(4.1,-6.5,3.4)); cam=bpy.context.object; cam.name='Hazel Check Camera'
direction=Vector((0,0,1.35))-cam.location; cam.rotation_euler=direction.to_track_quat('-Z','Y').to_euler(); cam.data.type='ORTHO'; cam.data.ortho_scale=4.2; scene.camera=cam
for loc,power,size in [((1,-4,6),850,4),((-4,-1,3),500,3),((2,4,4),700,3)]:
    bpy.ops.object.light_add(type='AREA',location=loc); l=bpy.context.object; l.data.energy=power; l.data.shape='DISK'; l.data.size=size; l.rotation_euler=(Vector((0,0,1.3))-l.location).to_track_quat('-Z','Y').to_euler()
scene.view_settings.view_transform='AgX'; bpy.ops.render.render(write_still=True)



