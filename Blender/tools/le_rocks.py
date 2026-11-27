"""Rocks: detailed high-poly sculpt (fractured planes + 3 noise layers) with a procedural granite/lichen/moss
material, baked onto a 1-5k triangle game mesh with LOD0/1/2."""
import bpy, bmesh, math, random
from mathutils import Vector, noise


def rock_material(name, seed):
    m, nt, bsdf = node_mat(name)
    N = nt.nodes.new
    L = nt.links.new
    tc = N('ShaderNodeTexCoord'); tc.location = (-1800, 0)
    mp = N('ShaderNodeMapping'); mp.location = (-1600, 0)
    mp.inputs['Location'].default_value = (seed * 3.7, seed * 1.3, seed * 2.1)
    L(tc.outputs['Object'], mp.inputs['Vector'])
    geo = N('ShaderNodeNewGeometry'); geo.location = (-1600, -500)
    sep = N('ShaderNodeSeparateXYZ'); sep.location = (-1400, -500)
    L(geo.outputs['Normal'], sep.inputs[0])

    # base granite: big colour drift + fine mineral grains
    n1 = N('ShaderNodeTexNoise'); n1.location = (-1300, 300)
    n1.inputs['Scale'].default_value = 1.6; n1.inputs['Detail'].default_value = 8; n1.inputs['Roughness'].default_value = 0.6
    L(mp.outputs[0], n1.inputs['Vector'])
    r1 = N('ShaderNodeValToRGB'); r1.location = (-1100, 300)
    e = r1.color_ramp.elements
    e[0].position = 0.3; e[0].color = (0.07, 0.068, 0.066, 1)
    e[1].position = 0.75; e[1].color = (0.26, 0.25, 0.235, 1)
    mid = e.new(0.52); mid.color = (0.14, 0.135, 0.128, 1)
    L(n1.outputs['Fac'], r1.inputs['Fac'])

    grains = N('ShaderNodeTexVoronoi'); grains.location = (-1300, 0)
    grains.inputs['Scale'].default_value = 140.0
    L(mp.outputs[0], grains.inputs['Vector'])
    gr = N('ShaderNodeValToRGB'); gr.location = (-1100, 0)
    gr.color_ramp.elements[0].position = 0.0; gr.color_ramp.elements[0].color = (0.05, 0.05, 0.05, 1)
    gr.color_ramp.elements[1].position = 0.55; gr.color_ramp.elements[1].color = (0.75, 0.74, 0.7, 1)
    L(grains.outputs['Distance'], gr.inputs['Fac'])
    mixg = N('ShaderNodeMix'); mixg.data_type = 'RGBA'; mixg.blend_type = 'OVERLAY'; mixg.location = (-850, 200)
    mixg.inputs['Factor'].default_value = 0.18
    L(r1.outputs['Color'], mixg.inputs[6]); L(gr.outputs['Color'], mixg.inputs[7])

    # cracks: few, thin, wandering lines (voronoi edges on noise-warped coordinates, masked to ~1/3 of the rock)
    warp = N('ShaderNodeTexNoise'); warp.location = (-1500, -250)
    warp.inputs['Scale'].default_value = 2.5; warp.inputs['Detail'].default_value = 4
    L(mp.outputs[0], warp.inputs['Vector'])
    wmix = N('ShaderNodeMix'); wmix.data_type = 'VECTOR'; wmix.location = (-1400, -250)
    wmix.inputs['Factor'].default_value = 0.35
    L(mp.outputs[0], wmix.inputs[4]); L(warp.outputs['Color'], wmix.inputs[5])
    cr = N('ShaderNodeTexVoronoi'); cr.location = (-1300, -250)
    cr.feature = 'DISTANCE_TO_EDGE'; cr.inputs['Scale'].default_value = 1.7
    L(wmix.outputs[1], cr.inputs['Vector'])
    crm = N('ShaderNodeTexNoise'); crm.location = (-1300, -420)
    crm.inputs['Scale'].default_value = 1.3
    L(mp.outputs[0], crm.inputs['Vector'])
    crmr = N('ShaderNodeMapRange'); crmr.location = (-1150, -420)
    crmr.inputs['From Min'].default_value = 0.5; crmr.inputs['From Max'].default_value = 0.56
    crmr.inputs['To Min'].default_value = 1.0; crmr.inputs['To Max'].default_value = 0.0
    L(crm.outputs['Fac'], crmr.inputs['Value'])
    cadd = N('ShaderNodeMath'); cadd.operation = 'ADD'; cadd.use_clamp = True; cadd.location = (-1150, -250)
    L(cr.outputs['Distance'], cadd.inputs[0]); L(crmr.outputs[0], cadd.inputs[1])
    crr = N('ShaderNodeValToRGB'); crr.location = (-1000, -250)
    crr.color_ramp.elements[0].position = 0.0; crr.color_ramp.elements[0].color = (0.3, 0.3, 0.3, 1)
    crr.color_ramp.elements[1].position = 0.012; crr.color_ramp.elements[1].color = (1, 1, 1, 1)
    L(cadd.outputs[0], crr.inputs['Fac'])
    mulc = N('ShaderNodeMix'); mulc.data_type = 'RGBA'; mulc.blend_type = 'MULTIPLY'; mulc.location = (-650, 150)
    mulc.inputs['Factor'].default_value = 1.0
    L(mixg.outputs[2], mulc.inputs[6]); L(crr.outputs['Color'], mulc.inputs[7])

    # lichen patches (pale grey-green and rust orange) on upper faces
    ln = N('ShaderNodeTexNoise'); ln.location = (-1300, -700)
    ln.inputs['Scale'].default_value = 4.5; ln.inputs['Detail'].default_value = 10; ln.inputs['Roughness'].default_value = 0.7
    L(mp.outputs[0], ln.inputs['Vector'])
    lmask = N('ShaderNodeMapRange'); lmask.location = (-1100, -700)
    lmask.inputs['From Min'].default_value = 0.6; lmask.inputs['From Max'].default_value = 0.64
    L(ln.outputs['Fac'], lmask.inputs['Value'])
    up = N('ShaderNodeMapRange'); up.location = (-1200, -950)
    up.inputs['From Min'].default_value = -0.1; up.inputs['From Max'].default_value = 0.6
    L(sep.outputs['Z'], up.inputs['Value'])
    lm2 = N('ShaderNodeMath'); lm2.operation = 'MULTIPLY'; lm2.location = (-900, -750)
    L(lmask.outputs[0], lm2.inputs[0]); L(up.outputs[0], lm2.inputs[1])
    lcol = N('ShaderNodeValToRGB'); lcol.location = (-900, -450)
    lcol.color_ramp.elements[0].position = 0.45; lcol.color_ramp.elements[0].color = (0.30, 0.32, 0.22, 1)
    lcol.color_ramp.elements[1].position = 0.7; lcol.color_ramp.elements[1].color = (0.42, 0.26, 0.09, 1)
    L(ln.outputs['Color'], lcol.inputs['Fac'])
    mixl = N('ShaderNodeMix'); mixl.data_type = 'RGBA'; mixl.location = (-450, 100)
    L(lm2.outputs[0], mixl.inputs['Factor']); L(mulc.outputs[2], mixl.inputs[6]); L(lcol.outputs['Color'], mixl.inputs[7])

    # moss on the flattest tops
    mn = N('ShaderNodeTexNoise'); mn.location = (-1300, -1200)
    mn.inputs['Scale'].default_value = 2.2; mn.inputs['Detail'].default_value = 6
    L(mp.outputs[0], mn.inputs['Vector'])
    top = N('ShaderNodeMapRange'); top.location = (-1100, -1200)
    top.inputs['From Min'].default_value = 0.75; top.inputs['From Max'].default_value = 0.92
    L(sep.outputs['Z'], top.inputs['Value'])
    mm = N('ShaderNodeMath'); mm.operation = 'MULTIPLY'; mm.location = (-900, -1150)
    L(top.outputs[0], mm.inputs[0]); L(mn.outputs['Fac'], mm.inputs[1])
    mm2 = N('ShaderNodeMapRange'); mm2.location = (-700, -1150)
    mm2.inputs['From Min'].default_value = 0.3; mm2.inputs['From Max'].default_value = 0.5
    L(mm.outputs[0], mm2.inputs['Value'])
    mixm = N('ShaderNodeMix'); mixm.data_type = 'RGBA'; mixm.location = (-250, 50)
    mixm.inputs[7].default_value = (0.06, 0.09, 0.03, 1)
    L(mm2.outputs[0], mixm.inputs['Factor']); L(mixl.outputs[2], mixm.inputs[6])

    # damp dirt near the ground line
    oz = N('ShaderNodeSeparateXYZ'); oz.location = (-1400, -1450)
    L(tc.outputs['Object'], oz.inputs[0])
    dz = N('ShaderNodeMapRange'); dz.location = (-1200, -1450)
    dz.inputs['From Min'].default_value = 0.25; dz.inputs['From Max'].default_value = -0.05
    L(oz.outputs['Z'], dz.inputs['Value'])
    mixd = N('ShaderNodeMix'); mixd.data_type = 'RGBA'; mixd.blend_type = 'MULTIPLY'; mixd.location = (-50, 50)
    mixd.inputs[7].default_value = (0.55, 0.45, 0.33, 1)
    L(dz.outputs[0], mixd.inputs['Factor']); L(mixm.outputs[2], mixd.inputs[6])
    L(mixd.outputs[2], inp(bsdf, 'Base Color'))

    # roughness
    rr = N('ShaderNodeMapRange'); rr.location = (200, -300)
    rr.inputs['To Min'].default_value = 0.78; rr.inputs['To Max'].default_value = 0.95
    L(n1.outputs['Fac'], rr.inputs['Value'])
    L(rr.outputs[0], inp(bsdf, 'Roughness'))

    # micro bump (pits + grains) so the baked normal map carries fine detail
    bn = N('ShaderNodeTexNoise'); bn.location = (-200, -700)
    bn.inputs['Scale'].default_value = 60; bn.inputs['Detail'].default_value = 12
    L(mp.outputs[0], bn.inputs['Vector'])
    bump = N('ShaderNodeBump'); bump.location = (300, -600)
    bump.inputs['Strength'].default_value = 0.35; bump.inputs['Distance'].default_value = 0.01
    L(bn.outputs['Fac'], bump.inputs['Height'])
    bump2 = N('ShaderNodeBump'); bump2.location = (450, -600)
    bump2.inputs['Strength'].default_value = 0.6; bump2.inputs['Distance'].default_value = 0.02
    L(crr.outputs['Color'], bump2.inputs['Height']); L(bump.outputs['Normal'], bump2.inputs['Normal'])
    L(bump2.outputs['Normal'], inp(bsdf, 'Normal'))
    return m


def rock_high(name, seed, size=(1.4, 1.0, 0.8), facets=7, chunk=0.28, sink=0.12, subdiv=6):
    random.seed(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
    sx, sy, sz = size
    # fracture planes: clamp everything beyond a random plane onto it -> flat broken faces with sharp edges
    planes = []
    for i in range(facets):
        d = Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-0.3, 1))).normalized()
        planes.append((d, random.uniform(0.6, 0.85)))
    for v in bm.verts:
        p = v.co.copy()
        # large lumpy shape first, then the flat fracture planes on top (no folds)
        p += p.normalized() * noise.noise(p * 0.9 + Vector((seed, seed * 2, 0))) * chunk
        p.x *= sx; p.y *= sy; p.z *= sz
        for d, off in planes:
            off *= math.sqrt((sx * d.x) ** 2 + (sy * d.y) ** 2 + (sz * d.z) ** 2)
            h = p.dot(d)
            if h > off:
                p -= d * (h - off)
        v.co = p
    # flat, slightly sunk base
    zmin = min(v.co.z for v in bm.verts)
    base = zmin + sz * 0.35
    for v in bm.verts:
        if v.co.z < base:
            v.co.z = base + (v.co.z - base) * 0.08
    for v in bm.verts:
        v.co.z -= base + sink
    ob = mesh_object(name, bm)
    # even voxel topology: removes the squashed triangles on the planes and chips the sharp edges a little
    rm = ob.modifiers.new("Remesh", 'REMESH')
    rm.mode = 'VOXEL'
    rm.voxel_size = max(size) * 0.011
    apply_modifiers(ob)
    # medium + fine detail layers
    t1 = noise_tex(name + "_v", 'VORONOI', 0.6, distance_metric='DISTANCE')
    displace(ob, t1, -0.04, mid=0.0)
    t2 = noise_tex(name + "_c", 'CLOUDS', 0.22, noise_depth=5, noise_basis='VORONOI_F2_F1')
    displace(ob, t2, 0.05)
    t3 = noise_tex(name + "_f", 'CLOUDS', 0.035, noise_depth=2)
    displace(ob, t3, 0.012)
    apply_modifiers(ob)
    shade_smooth(ob)
    ob.data.materials.append(rock_material("M_tmp_" + name, seed))
    return ob


def tint_material(m, tint):
    """Multiply the final base colour by tint so every rock type has its own stone colour."""
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    bc = inp(bsdf, 'Base Color')
    src = bc.links[0].from_socket
    mx = nt.nodes.new('ShaderNodeMix'); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'
    mx.inputs['Factor'].default_value = 1.0
    mx.inputs[7].default_value = (*tint, 1.0)
    nt.links.new(src, mx.inputs[6]); nt.links.new(mx.outputs[2], bc)


def make_rock(name, seed, size, tri_target=3000, tex=1024, facets=7, chunk=0.2, tint=(1, 1, 1), subdiv=7):
    """name like 'Rock_Large_A' -> SM_Rock_Large_A_LOD0/1/2 + T_Rock_Large_A_* textures + FBX."""
    base = "SM_" + name
    hi = rock_high(base + "_HI", seed, size, facets, chunk, subdiv=subdiv)
    tint_material(hi.data.materials[0], tint)
    lo = duplicate(hi, base + "_LOD0")
    decimate(lo, min(1.0, tri_target / max(1, tris(hi))))
    # hard edges exactly where the UV seams are, so the baked normal map has no dark bands on sharp ridges
    select_only(lo)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(50), keep_sharp_edges=False)
    smart_uv(lo, angle=50, margin=0.006)
    ext = max(0.04, 0.05 * max(size))
    bake_set(lo, hi, name, size=tex, extrusion=ext, max_ray=0.0, ao=False)
    l1 = duplicate(lo, base + "_LOD1"); decimate(l1, 0.45)
    l2 = duplicate(lo, base + "_LOD2"); decimate(l2, 0.15)
    hi.hide_set(True); hi.hide_render = True
    export_fbx([lo, l1, l2], "Rocks/%s.fbx" % base)
    return hi, lo, l1, l2


ROCKS = [
    # name, seed, size, LOD0 tris, texture, fracture planes, lumpiness, stone tint
    ("Rock_Large_A", 3, (1.4, 1.05, 0.85), 3200, 1024, 9, 0.2, (1.0, 1.0, 1.0)),
    ("Rock_Slab_A", 11, (1.8, 1.25, 0.42), 3000, 1024, 6, 0.14, (1.08, 1.0, 0.9)),
    ("Rock_Tall_A", 17, (0.75, 0.65, 1.7), 3000, 1024, 10, 0.16, (0.9, 0.93, 1.0)),
    ("Rock_Angular_A", 23, (1.15, 1.25, 1.0), 3200, 1024, 13, 0.12, (0.95, 0.92, 0.88)),
    ("Rock_Medium_A", 31, (0.7, 0.55, 0.48), 1600, 512, 8, 0.18, (1.05, 1.02, 0.97)),
    ("Rock_Small_A", 41, (0.36, 0.3, 0.24), 700, 512, 7, 0.2, (0.88, 0.88, 0.9)),
]
# where each rock stands in the line-up shot
ROCK_SHOT = {"Rock_Large_A": (-3.2, 1.2, 20), "Rock_Slab_A": (0.6, 2.6, -15), "Rock_Tall_A": (3.6, 1.6, 40),
             "Rock_Angular_A": (-0.6, -0.8, 70), "Rock_Medium_A": (2.4, -1.4, 10), "Rock_Small_A": (1.0, -2.6, 0)}


def build_rocks(names):
    import time
    for spec in ROCKS:
        if spec[0] not in names:
            continue
        t0 = time.time()
        name, seed, size, tt, tex, fac, ch, tint = spec
        for o in list(bpy.data.objects):
            if o.name.startswith("SM_" + name + "_"):
                bpy.data.objects.remove(o, do_unlink=True)
        hi, lo, l1, l2 = make_rock(name, seed, size, tt, tex, fac, ch, tint, subdiv=7 if size[0] > 0.5 else 6)
        x, y, rot = ROCK_SHOT[name]
        for o in (lo, l1, l2):
            o.location = (x, y, 0); o.rotation_euler.z = math.radians(rot)
        for o in (l1, l2):
            o.hide_set(True); o.hide_render = True
        print(name, tris(lo), tris(l1), tris(l2), tuple(round(d, 2) for d in lo.dimensions), round(time.time() - t0, 1), "s")


print("le_rocks loaded")
