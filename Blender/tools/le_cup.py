"""Tea cups (#28): a folded birch-bark cup sewn with string (Items/SM_Item_BarkCup.fbx) and a pinched clay cup in
three states: wet mud (SM_Item_ClayCupWet), sun-dried (SM_Item_ClayCupDry) and fired in the embers (SM_Item_ClayCup).
Loaded by le_all.py (uses le_blend, le_plants, le_items and le_ember helpers)."""
import math
import bpy
import bmesh
from mathutils import Vector, noise


def _lathe(bm, profile, seg, wobble, mat_of):
    """Revolve [(r, z), ...] round Z; wobble(a, z, r) -> radius factor. First and last points with r == 0 close
    the ends. mat_of(i) gives the material index of the band between point i and i + 1."""
    rings = []
    for r, z in profile:
        if r <= 0.0:
            rings.append([bm.verts.new((0.0, 0.0, z))])
            continue
        ring = []
        for k in range(seg):
            a = math.tau * k / seg
            rr = r * wobble(a, z, r)
            ring.append(bm.verts.new((math.cos(a) * rr, math.sin(a) * rr, z)))
        rings.append(ring)
    for i, (a, b) in enumerate(zip(rings, rings[1:])):
        for k in range(seg):
            k2 = (k + 1) % seg
            if len(a) == 1:
                f = bm.faces.new((a[0], b[k2], b[k]))
            elif len(b) == 1:
                f = bm.faces.new((a[k], a[k2], b[0]))
            else:
                f = bm.faces.new((a[k], a[k2], b[k2], b[k]))
            f.material_index = mat_of(i)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def clay_material(name, state):
    """Pinched clay with finger dents. wet: dark shiny mud; dry: pale, matt, fine cracks; fired: red-brown with dark
    fire clouds where the embers touched it."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    big = noise3(nt, v, 9.0, 4.0, 0.6)
    grit = noise3(nt, v, 160.0, 2.0, 0.6)
    dents = noise3(nt, ocoords(nt, (1.0, 1.0, 0.45)), 38.0, 2.0, 0.5)
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', dents.outputs['Fac'], 0.7), _m(nt, 'MULTIPLY', grit.outputs['Fac'], 0.2))
    if state == "wet":
        col = ramp(nt, big.outputs['Fac'], [(0.3, (0.05, 0.035, 0.022)), (0.7, (0.1, 0.072, 0.045))])
        rough = mrange(nt, big.outputs['Fac'], 0.3, 0.7, 0.28, 0.5)
    elif state == "dry":
        col = ramp(nt, big.outputs['Fac'], [(0.3, (0.2, 0.16, 0.115)), (0.7, (0.29, 0.24, 0.18))])
        cracks = vor3(nt, v, 55.0, 'DISTANCE_TO_EDGE')
        crack = mrange(nt, cracks.outputs['Distance'], 0.035, 0.0)
        crack = _m(nt, 'MULTIPLY', crack, mrange(nt, noise3(nt, v, 7.0, 2.0).outputs['Fac'], 0.45, 0.6))
        col = mixc(nt, crack, col, (0.13, 0.1, 0.075))
        h = _m(nt, 'SUBTRACT', h, _m(nt, 'MULTIPLY', crack, 0.6))
        rough = 0.92
    else:
        col = ramp(nt, big.outputs['Fac'], [(0.3, (0.2, 0.09, 0.045)), (0.7, (0.31, 0.15, 0.075))])
        cloud = mrange(nt, noise3(nt, ocoords(nt, offset=(2.3, 0.7, 1.1)), 3.0, 4.0, 0.6).outputs['Fac'], 0.46, 0.6,
                       smooth=True)
        col = mixc(nt, _m(nt, 'MULTIPLY', cloud, 0.85), col, (0.05, 0.04, 0.035))
        col = mixc(nt, _m(nt, 'MULTIPLY', mrange(nt, grit.outputs['Fac'], 0.66, 0.76), 0.5), col, (0.34, 0.24, 0.16))
        rough = 0.82
    finish(nt, bsdf, col, rough, h, 0.5, 0.0012)
    return m


def string_material(name):
    m, nt, bsdf = node_mat(name)
    n = noise3(nt, ocoords(nt), 300.0, 2.0)
    col = ramp(nt, n.outputs['Fac'], [(0.3, (0.24, 0.19, 0.12)), (0.7, (0.36, 0.29, 0.18))])
    finish(nt, bsdf, col, 0.9, n.outputs['Fac'], 0.3, 0.0005)
    return m


def item_bark_cup(seed=41):
    """Birch bark folded into a cone cup ~7.5 cm tall: 3 cm across the bottom, 8 cm across the rim, an overlap seam
    sewn with string down one side. White bark outside, tan inner bark inside."""
    _clear("SM_Item_BarkCup")
    bm = bmesh.new()
    t = 0.0025
    seam = 0.35                                     # angle of the sewn overlap

    def wobble(a, z, r):
        d = abs((a - seam + math.pi) % math.tau - math.pi)
        lap = 0.06 * max(0.0, 1.0 - d / 0.22)       # the doubled bark stands proud along the seam
        return 1.0 + lap + 0.03 * noise.noise(Vector((math.cos(a) * 2.0, math.sin(a) * 2.0, z * 40.0 + seed)))

    # outside: bottom centre, out, up to the rim; over the rim; inside down to the inner bottom centre
    profile = [(0.0, 0.0), (0.028, 0.0), (0.031, 0.012), (0.036, 0.04), (0.04, 0.072), (0.0405, 0.075),
               (0.0405 - t, 0.075), (0.04 - t, 0.072), (0.036 - t, 0.04), (0.031 - t, 0.012), (0.027 - t, t), (0.0, t)]
    _lathe(bm, profile, 40, wobble, lambda i: 0 if i < 5 else 1)
    # stitches: short string loops over the seam
    for k in range(5):
        z = 0.012 + k * 0.014
        r = 0.031 + (0.04 - 0.031) * (z - 0.012) / 0.06
        c = Vector((math.cos(seam), math.sin(seam), 0.0)) * (r * 1.07) + Vector((0.0, 0.0, z))
        res = bmesh.ops.create_cube(bm, size=1.0)
        tang = Vector((-math.sin(seam), math.cos(seam), 0.0))
        for vv in res['verts']:
            p = vv.co.copy()
            vv.co = c + tang * (p.x * 0.012) + Vector((math.cos(seam), math.sin(seam), 0.0)) * (p.y * 0.0025) \
                + Vector((0.0, 0.0, p.z * 0.0022))
        for f in {f for vv in res['verts'] for f in vv.link_faces}:
            f.material_index = 2
    ob = _new("SM_Item_BarkCup", bm, [birch_bark_material("SRC_BarkCup"), birch_bark_material("SRC_BarkCupInner", True),
                                       string_material("SRC_BarkCupString")], smooth_angle=50)
    _bake_item("Item_BarkCup", ob, 512, max_smooth=0.25)
    return ob


def _clay_cup(name, bake, state, seed=43):
    """Pinched pot ~7.5 cm tall, 8 cm wide at the belly, 6 mm walls, thick flat foot; a little lopsided."""
    _clear(name)
    bm = bmesh.new()

    def wobble(a, z, r):
        d = Vector((math.cos(a), math.sin(a), 0.0))
        return 1.0 + 0.035 * noise.noise(d * 1.3 + Vector((0.0, 0.0, z * 9.0 + seed))) \
            + 0.012 * noise.noise(d * 6.0 + Vector((0.0, 0.0, z * 60.0 + seed)))

    w = 0.006
    profile = [(0.0, 0.0), (0.027, 0.0), (0.032, 0.004), (0.039, 0.025), (0.0405, 0.045), (0.038, 0.068),
               (0.0372, 0.074), (0.0345, 0.0755), (0.0372 - w, 0.074), (0.038 - w, 0.067), (0.0405 - w, 0.045),
               (0.039 - w, 0.026), (0.031 - w, 0.012), (0.0, 0.01)]
    _lathe(bm, profile, 48, wobble, lambda i: 0)
    ob = _new(name, bm, [clay_material("SRC_" + bake, state)])
    _bake_item(bake, ob, 512, max_smooth=0.6 if state == "wet" else 0.2, ao_strength=0.6)
    return ob


def item_clay_cup_wet():
    return _clay_cup("SM_Item_ClayCupWet", "Item_ClayCupWet", "wet")


def item_clay_cup_dry():
    return _clay_cup("SM_Item_ClayCupDry", "Item_ClayCupDry", "dry")


def item_clay_cup():
    return _clay_cup("SM_Item_ClayCup", "Item_ClayCup", "fired")


ITEMS.update({"bark_cup": item_bark_cup, "mud_cup_wet": item_clay_cup_wet, "mud_cup": item_clay_cup_dry,
              "clay_cup": item_clay_cup})

print("le_cup loaded")
