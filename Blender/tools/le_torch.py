"""Torch (Items/SM_Item_Torch.fbx): a straight stick with a bundle of dry grass bound to its head by two rope wraps.
Stick bark from le_items.py, grass and wraps use the rope material of le_fiber.py ("rope" vertex attribute).
Long item: lies along Y with the burning head at -Y (Unity +Z, forward). Origin in the middle of the mesh."""
import bpy, bmesh, math, random
from mathutils import Vector


def _rope_tube(bm, layer, pts, r, sides, rnd, offset=0.0, pitch=0.034, ply_amp=0.18):
    frames = transport(pts)
    s, rings = 0.0, []
    for k, (p, (t, n, b)) in enumerate(zip(pts, frames)):
        if k:
            s += (p - pts[k - 1]).length
        ring = []
        for i in range(sides):
            a = TAU * i / sides
            ply = 2.0 * (a - TAU * s / (pitch * 2.0))
            rr = r * (1.0 + ply_amp * math.cos(ply)) * (1.0 + rnd.uniform(-0.04, 0.04))
            x = bm.verts.new(p + (n * math.cos(a) + b * math.sin(a)) * rr)
            x[layer] = (math.cos(ply), math.sin(ply), s + offset)
            ring.append(x)
        rings.append(ring)
    faces = []
    for ra, rb in zip(rings, rings[1:]):
        for i in range(sides):
            j = (i + 1) % sides
            f = bm.faces.new((ra[i], ra[j], rb[j], rb[i]))
            f.smooth = True
            faces.append(f)
    for ring, end, flip in ((rings[0], pts[0], True), (rings[-1], pts[-1], False)):
        c = bm.verts.new(end)
        c[layer] = (1.0, 0.0, offset)
        for i in range(sides):
            j = (i + 1) % sides
            faces.append(bm.faces.new((ring[j], ring[i], c) if flip else (ring[i], ring[j], c)))
    return faces


def item_torch(seed=21):
    rnd = random.Random(seed)
    # the stick: same bark as the hand stick, straighter and a little thicker
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n = 14
    L = 0.62
    pts = [Vector((noise.noise(Vector((k * 0.3, seed, 0.0))) * 0.004, L / 2 - L * k / n, 0.0)) for k in range(n + 1)]
    emit_log(bm, uvl, pts, [0.016 + 0.003 * k / n for k in range(n + 1)], 10, 0, rnd)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # the head: grass strands laid along the stick around its end, bulging in the middle, two wraps of rope
    layer = bm.verts.layers.float_vector.new("rope")
    head0, head1 = -L / 2 + 0.17, -L / 2 - 0.02
    grass_faces = []
    for s_ in range(14):
        a0 = TAU * s_ / 14 + rnd.uniform(-0.15, 0.15)
        rr = 0.03 + rnd.uniform(-0.004, 0.004)
        line = []
        for k in range(9):
            t = k / 8
            y = head0 + (head1 - head0) * t
            bulge = 0.55 + 0.45 * math.sin(t * math.pi)
            a = a0 + t * 0.6
            line.append(Vector((math.cos(a) * rr * bulge, y, math.sin(a) * rr * bulge)))
        grass_faces += _rope_tube(bm, layer, line, 0.0085, 6, rnd, offset=s_ * 1.7, pitch=0.02, ply_amp=0.12)
    for yw, r in ((head0 - 0.02, 0.026), (head0 - 0.1, 0.032)):
        ring = [Vector((math.cos(TAU * k / 24) * r, yw + 0.006 * math.sin(TAU * k / 24 * 2.0), math.sin(TAU * k / 24) * r))
                for k in range(25)]
        grass_faces += _rope_tube(bm, layer, ring, 0.0045, 6, rnd, offset=9.0)
    for f in grass_faces:
        f.material_index = 1
    ob = _new("SM_Item_Torch", bm, [stick_material("SRC_Stick"), rope_material("SRC_Rope")])
    data = ob.data.attributes["rope"].data
    for item in data:
        if item.vector.length < 1e-6:
            item.vector = (1.0, 0.0, 0.5)
    _bake_item("Item_Torch", ob, 512, max_smooth=0.15, ao_strength=0.6)
    return ob


ITEMS.update({"torch": item_torch})

print("le_torch loaded")
