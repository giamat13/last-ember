"""Craft stage models (#164): pieces seen in the hands while an item is being made.

SM_Craft_FlintCore: the hand stone after the first flakes are struck off it - the game's river cobble
(SM_Item_Stone, its own UVs and baked texture) with three conchoidal flake scars cut into it. The scars are
material 2 and map into the flint flake's texture (T_Item_SharpStone), so fresh flint shows where the cortex
is broken. Run with le_all.py loaded (export_fbx, MODEL_DIR).
"""
import bpy, bmesh, math, os
from mathutils import Vector, noise


def _import_item(name):
    path = os.path.join(MODEL_DIR, "Items", name + ".fbx")
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path, axis_forward='-Z', axis_up='Y')
    ob = [o for o in bpy.data.objects if o not in before and o.type == 'MESH'][0]
    for o in [o for o in bpy.data.objects if o not in before and o is not ob]:
        bpy.data.objects.remove(o)
    ob.parent = None
    return ob


def craft_flint_core():
    for o in [o for o in bpy.data.objects if o.name.startswith("SM_Craft_FlintCore")]:
        bpy.data.objects.remove(o)
    src = _import_item("SM_Item_Stone")
    bpy.context.view_layer.objects.active = src
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    src.name = "SM_Craft_FlintCore"
    src.data.name = "SM_Craft_FlintCore"
    src.data.materials.clear()
    src.data.materials.append(bpy.data.materials.get("M_Item_Stone") or bpy.data.materials.new("M_Item_Stone"))
    flint = bpy.data.materials.get("M_Craft_Flint") or bpy.data.materials.new("M_Craft_Flint")
    flint.diffuse_color = (0.32, 0.3, 0.28, 1.0)
    src.data.materials.append(flint)

    bm = bmesh.new()
    bm.from_mesh(src.data)
    uv = bm.loops.layers.uv.active
    dims = Vector(src.dimensions)
    # three blows from different sides, each taking off a flake: plane point (share of the half size) and normal
    blows = [(Vector((0.72, 0.1, 0.4)), Vector((0.85, 0.15, 0.5))),
             (Vector((-0.2, 0.75, 0.3)), Vector((-0.25, 0.9, 0.35))),
             (Vector((0.2, -0.55, 0.62)), Vector((0.2, -0.6, 0.78)))]
    for i, (p, nrm) in enumerate(blows):
        nrm = nrm.normalized()
        co = Vector((p.x * dims.x * 0.5, p.y * dims.y * 0.5, p.z * dims.z * 0.5))
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        res = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=nrm, clear_outer=True)
        cut = [e for e in res['geom_cut'] if isinstance(e, bmesh.types.BMEdge)]
        if not cut:
            continue
        filled = bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=cut)
        faces = [f for f in filled['geom'] if isinstance(f, bmesh.types.BMFace)]
        # subdivide the scar so it can be hollowed: a flake leaves a shallow bowl with ripple rings
        edges = list({e for f in faces for e in f.edges if all(len(l.face.verts) and l.face in faces for l in e.link_loops)})
        sub = bmesh.ops.subdivide_edges(bm, edges=edges, cuts=3, use_grid_fill=True)
        faces = list({f for v in sub['geom_inner'] if isinstance(v, bmesh.types.BMVert) for f in v.link_faces} | set(f for f in faces if f.is_valid))
        faces = [f for f in faces if f.is_valid and abs(f.normal.normalized().dot(nrm)) > 0.95]
        verts = {v for f in faces for v in f.verts}
        rim = {v for v in verts if any(f not in faces for f in v.link_faces)}
        centre = sum((v.co for v in rim), Vector()) / max(1, len(rim))
        radius = max((v.co - centre).length for v in rim) if rim else 0.01
        for f in faces:
            for e in f.edges:
                if any(l.face not in faces for l in e.link_loops):
                    e.smooth = False        # a broken edge is sharp: no shading across it
        for v in verts - rim:
            d = (v.co - centre).length / radius
            depth = 0.0028 * (1.0 - d * d) + 0.0004 * math.sin(d * 14.0 + i)   # bowl plus the ripple rings
            v.co -= nrm * depth
        # planar UVs into the middle of the flake's texture
        tang = nrm.orthogonal().normalized()
        bit = nrm.cross(tang)
        for f in faces:
            f.material_index = 1
            f.smooth = False
            for l in f.loops:
                d = l.vert.co - centre
                l[uv].uv = (0.5 + d.dot(tang) * 6.0, 0.5 + d.dot(bit) * 6.0)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])   # tangents need tris/quads
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(src.data)
    bm.free()
    src.data.update()
    return src


def build_craft():
    ob = craft_flint_core()
    export_fbx([ob], "Items/SM_Craft_FlintCore.fbx")
    return ob.name, len(ob.data.polygons), tuple(round(d, 3) for d in ob.dimensions)


print("le_craft loaded")
