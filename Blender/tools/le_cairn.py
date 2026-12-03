"""Cairn: a waist-low pile of flat, water-worn stones a traveller stacks to find the way back.

Needs le_blend, le_items and le_props loaded first (le_all.py does that).
Origin = middle of the pile on the ground, Z up. -> Props/SM_Cairn.fbx with SM_Cairn_LOD0/1/2.
"""
import bpy, bmesh, math, random
from mathutils import Matrix

# (half width, half depth, half height) per stone, bottom to top
CAIRN_STONES = [(0.24, 0.2, 0.09), (0.2, 0.16, 0.085), (0.16, 0.13, 0.075), (0.12, 0.1, 0.065), (0.085, 0.07, 0.06)]


def build_cairn(seed=7, tex=1024):
    """Returns triangle counts per LOD and the size."""
    _clear("SM_Cairn")
    _clear("tmp_cairn")
    rnd = random.Random(seed)
    mat = cobble_material("SRC_CairnStone")
    parts, top = [], 0.0
    for i, size in enumerate(CAIRN_STONES):
        bm = cobble(size, seed * 17 + i, subdiv=4)
        tilt = Matrix.Rotation(rnd.uniform(-0.08, 0.08), 4, 'X') @ Matrix.Rotation(rnd.uniform(-0.08, 0.08), 4, 'Y')
        turn = Matrix.Rotation(rnd.uniform(0, math.tau), 4, 'Z')
        # cobble's flat underside sits at -0.55 x height; settle each stone a little into the one below
        z = top + 0.55 * size[2] - (0.02 if i else 0.03)
        move = Matrix.Translation((rnd.uniform(-0.02, 0.02), rnd.uniform(-0.02, 0.02), z))
        bmesh.ops.transform(bm, matrix=move @ turn @ tilt, verts=bm.verts)
        top = max(v.co.z for v in bm.verts)
        parts.append(_obj("tmp_cairn_%d" % i, bm, mat))
    # two wedge stones packed against the base
    for j, az in enumerate((rnd.uniform(0, math.pi), rnd.uniform(math.pi, math.tau))):
        s = (0.07, 0.055, 0.045)
        bm = cobble(s, seed * 29 + j, subdiv=3)
        bmesh.ops.transform(bm, matrix=Matrix.Translation((math.cos(az) * 0.25, math.sin(az) * 0.22, 0.0)) @
                            Matrix.Rotation(az, 4, 'Z'), verts=bm.verts)
        parts.append(_obj("tmp_cairn_w%d" % j, bm, mat))
    select_only(*parts)
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    lo = parts[0]
    lo.name = lo.data.name = "SM_Cairn_LOD0"
    decimate(lo, min(1.0, 3500 / max(1, tris(lo))))
    shade_smooth(lo)
    smart_uv(lo, angle=55, margin=0.004)
    bake_set(lo, None, "Cairn", size=tex, ao=True, rough=True, ao_strength=0.7, max_smooth=0.35)
    l1 = duplicate(lo, "SM_Cairn_LOD1"); decimate(l1, 0.4)
    l2 = duplicate(lo, "SM_Cairn_LOD2"); decimate(l2, 0.12)
    export_fbx([lo, l1, l2], "Props/SM_Cairn.fbx")
    return {"tris": (tris(lo), tris(l1), tris(l2)), "size": tuple(round(d, 2) for d in lo.dimensions)}


def cairn_shot(path):
    """A quick look at LOD0 on the neutral stage."""
    stage()
    hide_except(bpy.data.objects["SM_Cairn_LOD0"])
    cam = bpy.data.objects.get("LE_CairnCam") or link(bpy.data.objects.new("LE_CairnCam", bpy.data.cameras.new("LE_CairnCam")))
    cam.location = (1.1, -1.3, 0.75)
    cam.rotation_euler = (math.radians(74), 0, math.radians(40))
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 800, 800
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


print("le_cairn loaded")
