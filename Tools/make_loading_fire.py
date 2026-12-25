# The loading screen's campfire: cold and burning stills of SM_Campfire. blender -b -P Tools/make_loading_fire.py (run from the project folder)
import bpy, math, os
from mathutils import Vector
P=os.getcwd().replace('\\','/')+'/'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=P+'Assets/_Game/Art/Models/Props/SM_Campfire.fbx')
T=P+'Assets/_Game/Art/Textures/Models/T_Campfire_'
embers=[]
for o in list(bpy.data.objects):
    if o.type!='MESH': continue
    print('OBJ',o.name,[round(x,2) for x in o.dimensions],[m.name if m else None for m in o.data.materials])
    if 'LOD1' in o.name or 'LOD2' in o.name: o.hide_render=True; continue
    for i,m in enumerate(o.data.materials):
        e='Ember' in m.name or 'Ember' in o.name
        n=bpy.data.materials.new(m.name+'_n'); n.use_nodes=True; t=n.node_tree
        b=next(x for x in t.nodes if x.type=='BSDF_PRINCIPLED')
        def tex(s,data=False):
            f=T+('Embers_' if e else '')+s+'.png'
            q=t.nodes.new('ShaderNodeTexImage'); q.image=bpy.data.images.load(f)
            if data: q.image.colorspace_settings.name='Non-Color'
            return q
        t.links.new(tex('BaseColor').outputs[0],b.inputs['Base Color'])
        nm=t.nodes.new('ShaderNodeNormalMap'); t.links.new(tex('Normal',True).outputs[0],nm.inputs['Color']); t.links.new(nm.outputs[0],b.inputs['Normal'])
        b.inputs['Roughness'].default_value=.9
        if e:
            mx=t.nodes.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs[0].default_value=1
            t.links.new(tex('Emission').outputs[0],mx.inputs[6]); mx.inputs[7].default_value=(1,.17,.02,1); t.links.new(mx.outputs[2],b.inputs['Emission Color']); embers.append(b)
        o.data.materials[i]=n
sc=bpy.context.scene
sc.render.engine='CYCLES'; sc.cycles.samples=48; sc.cycles.use_denoising=True
sc.render.film_transparent=True; sc.render.resolution_x=1024; sc.render.resolution_y=512
sc.render.threads_mode='FIXED'; sc.render.threads=6
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True
bg=next(x for x in w.node_tree.nodes if x.type=='BACKGROUND'); bg.inputs[0].default_value=(.35,.45,.7,1)
c=bpy.data.cameras.new('c'); co=bpy.data.objects.new('c',c); sc.collection.objects.link(co); sc.camera=co; c.lens=92
a=math.radians(13); d=3.6; co.location=(0,-d*math.cos(a),d*math.sin(a)+.1)
co.rotation_euler=(Vector((0,0,.16))-co.location).to_track_quat('-Z','Y').to_euler()
l=bpy.data.lights.new('f','POINT'); l.color=(1,.42,.12); l.shadow_soft_size=.15; lo=bpy.data.objects.new('f',l); lo.location=(0,0,.45); sc.collection.objects.link(lo)
for name,em,li,bgs in (('cold',.8,.6,2.2),('hot',5,55,1.6)):
    for b in embers: b.inputs['Emission Strength'].default_value=em
    l.energy=li; bg.inputs[1].default_value=bgs
    sc.render.filepath=P+'Assets/_Game/Art/Resources/Loading/T_LoadFire_%s.png'%name.capitalize(); bpy.ops.render.render(write_still=True)
