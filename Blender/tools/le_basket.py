"""Coiled grass-rope basket (Items/SM_Item_Basket.fbx): one rope spiralled flat into a base, then up into the
wall, with a rope handle across the top. Uses the rope material of le_fiber.py ("rope" vertex attribute).
Origin at the middle of the bottom, so it sits on the ground when placed."""
import bpy, bmesh, math, random
from mathutils import Vector


def basket_mesh(name, seed=11, rope_r=0.011, sides=8, base_r=0.11, top_r=0.2, height=0.24, step=0.024):
    rnd = random.Random(seed)
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    layer = bm.verts.layers.float_vector.new("rope")
    pitch = 0.034

    def tube(pts, r, offset=0.0):
        frames = transport(pts)
        s, rings = 0.0, []
        for k, (p, (t, n, b)) in enumerate(zip(pts, frames)):
            if k:
                s += (p - pts[k - 1]).length
            ring = []
            for i in range(sides):
                a = TAU * i / sides
                ply = 2.0 * (a - TAU * s / (pitch * 2.0))
                rr = r * (1.0 + 0.18 * math.cos(ply)) * (1.0 + rnd.uniform(-0.03, 0.03))
                x = bm.verts.new(p + (n * math.cos(a) + b * math.sin(a)) * rr)
                x[layer] = (math.cos(ply), math.sin(ply), s + offset)
                ring.append(x)
            rings.append(ring)
        for ra, rb in zip(rings, rings[1:]):
            for i in range(sides):
                j = (i + 1) % sides
                bm.faces.new((ra[i], ra[j], rb[j], rb[i])).smooth = True
        for ring, end, flip in ((rings[0], pts[0], True), (rings[-1], pts[-1], False)):
            c = bm.verts.new(end)
            c[layer] = (1.0, 0.0, offset)
            for i in range(sides):
                j = (i + 1) % sides
                bm.faces.new((ring[j], ring[i], c) if flip else (ring[i], ring[j], c))

    d = rope_r * 2.0 * 0.92                             # coils press a little into each other
    pts, a = [], 0.0
    # flat spiral base: radius grows one rope width per turn
    r = rope_r
    while r < base_r:
        pts.append(Vector((math.cos(a) * r, math.sin(a) * r, rope_r)))
        da = min(0.5, step / max(r, 0.01))
        a += da
        r += d * da / TAU
    # wall: one rope width up per turn, flaring out to the rim
    z = rope_r
    while z < height:
        t = (z - rope_r) / (height - rope_r)
        rr = base_r + (top_r - base_r) * math.sin(t * math.pi * 0.5) + 0.004 * math.sin(a * 2.7)
        pts.append(Vector((math.cos(a) * rr, math.sin(a) * rr, z)))
        da = step / rr
        a += da
        z += d * da / TAU
    tube(pts, rope_r)
    # handle: a thicker twisted rope arching over the top, ends tucked inside the rim
    hp = []
    for k in range(41):
        t = k / 40
        x = (t - 0.5) * 2.0 * (top_r - rope_r * 1.5)
        hp.append(Vector((x, 0.006 * math.sin(t * 9.0), height + 0.17 * math.sin(t * math.pi) - 0.02)))
    tube(hp, rope_r * 0.9, 5.0)
    _clear(name)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return me


def item_basket(seed=11):
    me = basket_mesh("SM_Item_Basket", seed)
    ob = link(bpy.data.objects.new(me.name, me), collection("Items"))
    ob.data.materials.append(rope_material("SRC_Rope"))
    _bake_item("Item_Basket", ob, 1024, max_smooth=0.12, ao_strength=0.8)
    return ob


ITEMS.update({"basket": item_basket})

print("le_basket loaded")
