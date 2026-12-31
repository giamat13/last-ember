"""Jewellery (#84): a mussel shell, and the shell and tooth necklaces.

Needs le_blend.py, le_props.py, le_items.py and le_fishing.py loaded first (le_all.py does that).
The necklaces stand in the XZ plane (front = -Y) with the cord knotted 10 cm above the origin, where the
game's neck thong meets them (NeckCharm).
"""
import bpy, bmesh, math, random
from mathutils import Vector, Matrix


def shell_material(name):
    """Mussel: dark blue-brown with pale growth rings round the hinge."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    w = wave(nt, ocoords(nt, offset=(0.0, 0.0, 0.0)), 55.0, kind='RINGS', direction='SPHERICAL', distortion=1.6, detail=3.0)
    ramp = nt.nodes.new('ShaderNodeValToRGB')
    el = ramp.color_ramp.elements
    el[0].position, el[0].color = 0.0, (0.06, 0.05, 0.055, 1.0)
    el[1].position, el[1].color = 1.0, (0.2, 0.15, 0.12, 1.0)
    el.new(0.6).color = (0.09, 0.065, 0.06, 1.0)
    nt.links.new(w.outputs['Fac'], ramp.inputs['Fac'])
    nt.links.new(ramp.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = 0.3
    return m


def _shell(bm, mat, M, length=0.06, rings=10, segs=28):
    """A domed half mussel, hinge at the origin, tip along +Y, dome +Z; thin, closed underneath."""
    verts = []
    for top in (True, False):
        layer = []
        for i in range(rings + 1):
            f = i / rings
            ring = []
            for j in range(segs):
                a = j / segs * math.tau
                ex, ey = math.sin(a), (1.0 - math.cos(a)) * 0.5          # 0 at the hinge, 1 at the tip
                wid = 0.34 * math.sin(math.pi * min(ey, 0.985) ** 0.8) ** 0.7
                x = ex * wid * length * f / max(abs(ex), 0.55)
                y = (0.3 + (ey - 0.3) * f) * length
                dome = (0.2 if top else 0.15) * length * max(0.0, 1.0 - f * f)
                z = dome + (0.0015 * math.sin(f * 30.0) * (1 - f) if top else 0.0) + (0.0012 if top and f == 1 else 0.0)
                ring.append((x, y, z))
            layer.append(ring)
        verts.append(layer)
    top = [[bm.verts.new(M @ Vector(p)) for p in r] for r in verts[0][1:]]
    low = [[bm.verts.new(M @ Vector(p)) for p in r] for r in verts[1][1:-1]] + [top[-1]]
    for layer, pts, flip in ((top, verts[0], False), (low, verts[1], True)):
        c = bm.verts.new(M @ Vector(pts[0][0]))
        faces = []
        for j in range(segs):
            k = (j + 1) % segs
            faces.append((c, layer[0][k], layer[0][j]))
            for i in range(len(layer) - 1):
                faces.append((layer[i][j], layer[i][k], layer[i + 1][k], layer[i + 1][j]))
        for f in faces:
            face = bm.faces.new(tuple(reversed(f)) if flip else f)
            face.material_index = mat


def _tube(bm, mat, pts, radii, sides=8):
    """A tube along pts with a radius per point; ends capped."""
    rings = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        a = t.orthogonal().normalized() if i == 0 else (a - t * a.dot(t)).normalized()
        b = t.cross(a)
        rings.append([bm.verts.new(p + (a * math.cos(s / sides * math.tau) + b * math.sin(s / sides * math.tau)) * radii[i])
                      for s in range(sides)])
    for i in range(len(rings) - 1):
        for s in range(sides):
            k = (s + 1) % sides
            bm.faces.new((rings[i][s], rings[i][k], rings[i + 1][k], rings[i + 1][s])).material_index = mat
    bm.faces.new(tuple(reversed(rings[0]))).material_index = mat
    bm.faces.new(tuple(rings[-1])).material_index = mat


def _tooth(bm, mat, M, length=0.04):
    """A curved canine: root at the origin, point along -Z."""
    n = 10
    pts = [M @ Vector((0.0, -length * 0.28 * (k / n) ** 2, -length * k / n)) for k in range(n + 1)]
    _tube(bm, mat, pts, [length * (0.11 + 0.05 * math.sin(min(k / n * 2.2, 1.0) * math.pi)) * (1 - (k / n) ** 2.5) + 0.0004
                         for k in range(n + 1)], 10)


def _cord(u):
    """Point on the necklace cord, u = -1 (left knot) .. 0 (bottom) .. 1 (right knot)."""
    a = abs(u)
    x = math.copysign(0.062 * math.sin(a * math.pi * 0.72), u)
    return Vector((x, 0.0, -0.01 + 0.11 * a ** 2.2))


def _necklace(name, hang, mats):
    _clear(name)
    bm = bmesh.new()
    cord = [_cord(i / 20.0) for i in range(-20, 21)]
    cord[0] = cord[-1] = Vector((0.0, 0.0, 0.1))
    _tube(bm, 0, cord, [0.0016] * len(cord), 6)
    hang(bm)
    bm.normal_update()
    return _new(name, bm, mats, 40)


def item_shell():
    bm = bmesh.new()
    _shell(bm, 0, Matrix.Translation((0.0, -0.033, 0.0)), length=0.066)
    bm.normal_update()
    ob = _new("SM_Item_Shell", bm, [shell_material("SRC_Shell")], 50)
    _bake_item("Item_Shell", ob, 512, max_smooth=0.6)


def item_tooth():
    bm = bmesh.new()
    _tooth(bm, 0, Matrix.Translation((0.0, -0.022, 0.006)) @ Matrix.Rotation(math.radians(90), 4, 'X'), length=0.045)
    bm.normal_update()
    ob = _new("SM_Item_Tooth", bm, [bone_material("SRC_ToothBone")], 50)
    _bake_item("Item_Tooth", ob, 512, max_smooth=0.55)


def item_shell_necklace():
    def hang(bm):
        rnd = random.Random(84)
        for i, u in enumerate((-0.5, -0.33, -0.16, 0.0, 0.16, 0.33, 0.5)):
            L = 0.034 - 0.012 * abs(u) + rnd.uniform(-0.002, 0.002)
            # hinge on the cord, hanging down, dome to the front
            M = Matrix.Translation(_cord(u) + Vector((0.0, -0.002, 0.001))) @ Matrix.Rotation(u * -0.8, 4, 'Y') \
                @ Matrix.Rotation(math.radians(-90), 4, 'X')
            _shell(bm, 1, M, length=L, rings=6, segs=18)
    ob = _necklace("SM_Item_ShellNecklace", hang, [sinew_material("SRC_NeckCord"), shell_material("SRC_NeckShell")])
    _bake_item("Item_ShellNecklace", ob, 512, max_smooth=0.6)


def item_tooth_necklace():
    def hang(bm):
        for u in (-0.48, -0.32, -0.16, 0.0, 0.16, 0.32, 0.48):
            L = 0.046 - 0.028 * abs(u)
            _tooth(bm, 1, Matrix.Translation(_cord(u)) @ Matrix.Rotation(u * -0.8, 4, 'Y'), length=L)
    ob = _necklace("SM_Item_ToothNecklace", hang, [sinew_material("SRC_NeckCordT"), bone_material("SRC_NeckTooth")])
    _bake_item("Item_ToothNecklace", ob, 512, max_smooth=0.55)


JEWELRY = ("shell", "tooth", "shell_necklace", "tooth_necklace")
ITEMS["shell"] = item_shell
ITEMS["tooth"] = item_tooth
ITEMS["shell_necklace"] = item_shell_necklace
ITEMS["tooth_necklace"] = item_tooth_necklace
