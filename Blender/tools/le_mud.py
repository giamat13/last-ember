"""River bank mud: the patch the player digs (Props/SM_MudBank.fbx) and the clod in hand (Items/SM_Item_Mud.fbx).
Loaded by le_all.py (uses le_blend, le_plants and le_items helpers)."""
import math
import random
import bpy
import bmesh
from mathutils import Vector, noise

MUD_TILE = 1.2               # metres covered by one repeat of T_Mud (planar UVs on the bank)


def mud_material(name):
    """Silty river mud: dark wet patches that shine, paler drying crust, grit and a few small pebbles."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    big = noise3(nt, v, 5.0, 5.0, 0.6)
    col = ramp(nt, big.outputs['Fac'], [(0.3, (0.028, 0.018, 0.010)), (0.5, (0.060, 0.040, 0.022)),
                                        (0.72, (0.115, 0.080, 0.046))])
    wet = mrange(nt, noise3(nt, ocoords(nt, offset=(3.1, 1.7, 0.4)), 4.0, 3.0).outputs['Fac'], 0.56, 0.40, smooth=True)
    col = mixc(nt, _m(nt, 'MULTIPLY', wet, 0.6), col, (0.018, 0.012, 0.007))
    grit = noise3(nt, v, 130.0, 2.0, 0.6)
    col = mixc(nt, mrange(nt, grit.outputs['Fac'], 0.62, 0.74), col, (0.11, 0.082, 0.052))
    peb = vor3(nt, v, 38.0)
    sel = mrange(nt, noise3(nt, v, 11.0, 2.0).outputs['Fac'], 0.60, 0.66)
    stone = _m(nt, 'MULTIPLY', mrange(nt, peb.outputs['Distance'], 0.34, 0.24), sel)
    col = mixc(nt, stone, col, (0.085, 0.072, 0.056))
    rough = _m(nt, 'SUBTRACT', 0.85, _m(nt, 'MULTIPLY', wet, 0.57))
    lumps = noise3(nt, v, 22.0, 4.0, 0.6)
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', lumps.outputs['Fac'], 0.8), _m(nt, 'MULTIPLY', grit.outputs['Fac'], 0.15))
    h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', stone, 0.35))
    finish(nt, bsdf, col, rough, h, 0.8, 0.012)
    return m


def make_mud_texture(size=1024):
    """Bake the mud onto a flat square: T_Mud_BaseColor (smoothness in alpha) and T_Mud_Normal."""
    _clear("tmp_mud_tile")
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    s = MUD_TILE / 2
    f = bm.faces.new([bm.verts.new(p) for p in ((-s, -s, 0), (s, -s, 0), (s, s, 0), (-s, s, 0))])
    for loop, uv in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
        loop[uvl].uv = uv
    ob = mesh_object("tmp_mud_tile", bm)
    ob.data.materials.append(mud_material("SRC_Mud"))
    bake_set(ob, None, "Mud", size=size, ao=False, rough=True, max_smooth=0.72)
    bpy.data.objects.remove(ob, do_unlink=True)
    return bpy.data.materials["M_Mud"]


def _lumpy(x, y, seed, scale):
    return noise.fractal(Vector((x * scale, y * scale, seed * 1.37)), 1.0, 2.0, 3)


def _disc(name, rings, seg, radius, height, seed, mat, coll):
    """A polar grid: height(r01, x, y) over an irregular outline, planar UVs."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")

    def vert(r01, a):
        edge = 1.0 + 0.22 * noise.noise(Vector((math.cos(a) * 1.7, math.sin(a) * 1.7, seed)))
        x, y = math.cos(a) * radius * edge * r01, math.sin(a) * radius * edge * r01
        return bm.verts.new((x, y, height(r01, x, y)))

    centre = vert(0.0, 0.0)
    grid = [[vert((k / rings) ** 0.85, TAU * i / seg) for i in range(seg)] for k in range(1, rings + 1)]
    faces = [bm.faces.new((centre, grid[0][i], grid[0][(i + 1) % seg])) for i in range(seg)]
    for a, b in zip(grid, grid[1:]):
        faces += [bm.faces.new((a[i], b[i], b[(i + 1) % seg], a[(i + 1) % seg])) for i in range(seg)]
    for f in faces:
        f.smooth = True
        for loop in f.loops:
            loop[uvl].uv = (loop.vert.co.x / MUD_TILE + 0.5, loop.vert.co.y / MUD_TILE + 0.5)
    _clear(name)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    return link(bpy.data.objects.new(name, me), coll)


def build_mudbank(seed=6, bake_textures=True):
    """-> Props/SM_MudBank.fbx: _LOD0, _LOD1 (the heaped mud that is dug away) and _Base (the churned patch)."""
    name = "SM_MudBank"
    mat = bpy.data.materials.get("M_Mud")
    if bake_textures or mat is None:
        mat = make_mud_texture()
    coll = collection("Props")
    rnd = random.Random(seed)
    # a few overlapping slumps of mud, with the grooves that fingers or water leave
    lumps = [(0.0, 0.0, 0.27, 0.13)] + [(rnd.uniform(-0.17, 0.17), rnd.uniform(-0.17, 0.17),
                                         rnd.uniform(0.1, 0.17), rnd.uniform(0.07, 0.12)) for _ in range(4)]

    def heap(r01, x, y):
        h = 0.0
        for cx, cy, r, top in lumps:
            q = ((x - cx) ** 2 + (y - cy) ** 2) / (r * r)
            if q < 1.0:
                h = max(h, top * (1.0 - q) ** 0.7)
        h *= 1.0 + 0.42 * _lumpy(x, y, seed, 9.0)
        h += 0.022 * _lumpy(x, y, seed + 5, 19.0) * min(1.0, h * 22.0)
        groove = max(0.0, 1.0 - abs(math.sin((x * 0.8 + y * 0.6) * 38.0 + 1.5 * _lumpy(x, y, seed + 3, 4.0))) * 2.6)
        h -= groove * 0.016 * min(1.0, h * 18.0)
        return h - 0.015 * r01 ** 4

    def base(r01, x, y):
        z = 0.014 + 0.014 * _lumpy(x, y, seed + 8, 7.0) + 0.006 * _lumpy(x, y, seed + 9, 21.0)
        return z * (1.0 - r01 ** 3) - 0.05 * r01 ** 6

    objs = [_disc(name + "_LOD0", 18, 48, 0.4, heap, seed, mat, coll),
            _disc(name + "_LOD1", 7, 18, 0.4, heap, seed, mat, coll),
            _disc(name + "_Base", 10, 64, 0.58, base, seed + 1, mat, coll)]
    export_fbx(objs, "Props/%s.fbx" % name)
    objs[1].hide_set(True)
    objs[1].hide_render = True
    return {"tris": [tris(o) for o in objs], "size": tuple(round(d, 2) for d in objs[0].dimensions)}


def item_mud(seed=12):
    """A double handful of mud: a squashed lumpy clod with finger grooves, flat where it rests."""
    _clear("SM_Item_Mud")
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=5, radius=1.0)
    for v in bm.verts:
        d = v.co.normalized()
        k = 1.0 + 0.22 * noise.fractal(d * 1.6 + Vector((seed, 0, 0)), 1.0, 2.0, 3) + 0.05 * noise.noise(d * 7.0)
        for off in (-0.45, 0.0, 0.45):                     # three finger prints across the top
            g = max(0.0, 1.0 - abs(d.x - off - 0.12 * d.y) / 0.13)
            k -= 0.1 * g * g * max(0.0, d.z)
        p = Vector((d.x * 0.078, d.y * 0.062, d.z * 0.046)) * k
        if p.z < -0.026:
            p.z = -0.026 + (p.z + 0.026) * 0.15
        p.z += 0.028
        v.co = p
    ob = _new("SM_Item_Mud", bm, [mud_material("SRC_Mud_Item")])
    _bake_item("Item_Mud", ob, 512, max_smooth=0.72, ao_strength=0.55)
    return ob


ITEMS.update({"mud": item_mud})

print("le_mud loaded")
