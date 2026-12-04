"""Fur bed: a low mound of dry grass bedding with a wolf pelt spread over it, fur side up.

Needs le_blend, le_plants, le_items, le_props, le_camp and le_creatures loaded first (le_all.py does that).
Origin = middle of the bed on the ground, Z up, long side along Y (Unity Z). -> Props/SM_FurBed.fbx, LOD0/1/2.
"""
import bpy, bmesh, math, random

BED_LEN, BED_WID, BED_H = 2.0, 1.05, 0.12
PELT_COAT = dict(scale=7.0, side=((0.07, 0.045, 0.025), (0.26, 0.18, 0.1)), back=(0.05, 0.045, 0.04),
                 back_z=(0.9, 1.0), back_amt=0.0, belly=(0.5, 0.46, 0.39), belly_z=(0.9, 0.8),
                 belly_amt=0.0, strand=160.0, bump=0.008)


def straw_material(name):
    """Dry grass bedding: pale straw with darker damp stems and long blade streaks."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    big = noise3(nt, v, 6.0, 3.0)
    col = ramp(nt, big.outputs['Fac'], [(0.35, (0.12, 0.1, 0.045)), (0.65, (0.3, 0.24, 0.11))])
    streak = noise3(nt, ocoords(nt, (140.0, 5.0, 140.0)), 1.0, 4.0, 0.75)
    col = mixc(nt, 0.9, col, streak.outputs['Fac'], 'OVERLAY')
    green = mrange(nt, noise3(nt, v, 9.0, 2.0).outputs['Fac'], 0.55, 0.7)
    col = mixc(nt, _m(nt, 'MULTIPLY', green, 0.35), col, (0.12, 0.13, 0.05))
    dark = mrange(nt, noise3(nt, v, 18.0, 2.0).outputs['Fac'], 0.6, 0.72)
    col = mixc(nt, _m(nt, 'MULTIPLY', dark, 0.5), col, (0.1, 0.09, 0.05))
    finish(nt, bsdf, col, 0.9, streak.outputs['Fac'], 1.0, 0.012)
    return m


def _bed_height(x, y, rnd_off):
    """Mound height at (x, y): flat-topped, falling off to the edge, lumpy."""
    ex, ey = abs(x) / (BED_WID / 2), abs(y) / (BED_LEN / 2)
    r = (ex ** 4 + ey ** 4) ** 0.25
    body = max(0.0, 1.0 - max(0.0, r - 0.55) / 0.45)
    body = body * body * (3 - 2 * body)
    lump = 0.012 * math.sin(x * 9 + rnd_off) * math.cos(y * 7 - rnd_off)
    return BED_H * body + lump * body - 0.02 * (1 - body)


def _grid(nx, ny, w, l):
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=nx, y_segments=ny, size=0.5)
    for vt in bm.verts:
        vt.co.x *= w
        vt.co.y *= l
    return bm


def build_fur_bed(seed=3, tex=1024):
    """Returns triangle counts per LOD and the size."""
    _clear("SM_FurBed")
    _clear("tmp_bed")
    rnd = random.Random(seed)
    off = rnd.uniform(0, 6)
    # bedding: a grid shaped into a mound whose rim sinks into the ground
    bm = _grid(34, 60, BED_WID * 1.08, BED_LEN * 1.06)
    for vt in bm.verts:
        vt.co.z = _bed_height(vt.co.x, vt.co.y, off) + rnd.uniform(-0.004, 0.004)
    bedding = _obj("tmp_bed_grass", bm, straw_material("SRC_BedStraw"))
    # pelt: a ragged hide shape draped over the mound, turned a little, one corner folded back
    pw, pl = BED_WID * 0.82, BED_LEN * 0.78
    bm = _grid(26, 44, pw, pl)
    turn = math.radians(rnd.uniform(-6, 6))
    for vt in bm.verts:
        u, w = vt.co.x / (pw / 2), vt.co.y / (pl / 2)  # -1..1
        du, dw = u * math.sqrt(max(0.0, 1 - w * w / 2)), w * math.sqrt(max(0.0, 1 - u * u / 2))  # square -> disc
        a = math.atan2(dw, du)
        # four leg flaps on the diagonals, a ragged wavy rim
        edge = 0.9 + 0.16 * abs(math.sin(2 * a)) ** 4 + 0.04 * math.sin(a * 7 + off) + 0.02 * math.sin(a * 17 - off)
        x, y = du * edge * pw / 2, dw * edge * pl / 2
        cx = x * math.cos(turn) - y * math.sin(turn)
        cy = x * math.sin(turn) + y * math.cos(turn) + 0.05
        z = _bed_height(cx, cy, off) + 0.012
        if cx > pw * 0.25 and cy < -pl * 0.25:  # folded corner lifts a little
            z += 0.03 * min(1.0, (cx - pw * 0.25) / 0.12)
        vt.co = (cx, cy, z)
    pelt = _obj("tmp_bed_pelt", bm, animal_fur_material("SRC_BedPelt", PELT_COAT))
    sol = pelt.modifiers.new("solid", 'SOLIDIFY')
    sol.thickness = 0.012
    sol.offset = 1.0
    apply_modifiers(pelt)
    select_only(bedding, pelt)
    bedding.select_set(True); pelt.select_set(True)
    bpy.context.view_layer.objects.active = bedding
    bpy.ops.object.join()
    lo = bedding
    lo.name = lo.data.name = "SM_FurBed_LOD0"
    decimate(lo, min(1.0, 4500 / max(1, tris(lo))))
    shade_smooth(lo)
    smart_uv(lo, angle=55, margin=0.004)
    bake_set(lo, None, "FurBed", size=tex, ao=True, rough=True, ao_strength=0.6, max_smooth=0.35)
    l1 = duplicate(lo, "SM_FurBed_LOD1"); decimate(l1, 0.4)
    l2 = duplicate(lo, "SM_FurBed_LOD2"); decimate(l2, 0.12)
    export_fbx([lo, l1, l2], "Props/SM_FurBed.fbx")
    return {"tris": (tris(lo), tris(l1), tris(l2)), "size": tuple(round(d, 2) for d in lo.dimensions)}


def bed_shot(path):
    """A quick look at LOD0 on the neutral stage."""
    stage()
    hide_except(bpy.data.objects["SM_FurBed_LOD0"])
    cam = bpy.data.objects.get("LE_BedCam") or link(bpy.data.objects.new("LE_BedCam", bpy.data.cameras.new("LE_BedCam")))
    cam.location = (1.9, -2.1, 1.5)
    cam.rotation_euler = (math.radians(62), 0, math.radians(42))
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 800, 600
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


print("le_bed loaded")
