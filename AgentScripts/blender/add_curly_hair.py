# Adds curly hair SK_Hair_M_curly01 / SK_Hair_F_curly01: a thin scalp shell plus ~1000 thin short ringlets in layers (tight coiled tubes).
# Top: voluminous and upright. Fringe: falls on the forehead. Sides: stop above the ear. Back: tapers to the nape.
# Fitted to the neutral (Basis) skin; run before human_proxy_shapes.py (shape keys + FBX export). Safe to rerun.
# Texture: Assets/_Game/Art/Characters/T_Hair_curly01.png (make_curly_hair_texture.py).
import bpy, os, random, math
from mathutils import Vector, kdtree

TEX = os.path.abspath(os.path.join(os.path.dirname(bpy.data.filepath), "..", "..", "Assets", "_Game", "Art", "Characters", "T_Hair_curly01.png"))
SIDES, PER_TURN, MAX_CURLS, SPACING = 3, 5, 1000, 0.0068

mat = bpy.data.materials.get("Human.curly01") or bpy.data.materials.new("Human.curly01")
mat.use_nodes = True
tex = next((n for n in mat.node_tree.nodes if n.type == 'TEX_IMAGE'), None) or mat.node_tree.nodes.new("ShaderNodeTexImage")
tex.image = bpy.data.images.load(TEX, check_existing=True); tex.image.reload()
bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
mat.node_tree.links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"])

for sex in ("M", "F"):
    name = f"SK_Hair_{sex}_curly01"
    if name in bpy.data.objects: bpy.data.objects.remove(bpy.data.objects[name])
    sk = bpy.data.objects["SK_Human_Male" if sex == "M" else "SK_Human_Female"]
    ref = bpy.data.objects[f"SK_Hair_{sex}_long01"]
    W = sk.matrix_world
    me0 = sk.data
    skpos = [W @ v.co for v in me0.vertices]
    skn = [(W.to_3x3() @ v.normal).normalized() for v in me0.vertices]
    zhi = max(p.z for p in skpos)
    top = [p for p in skpos if p.z > zhi - 0.10]
    cy = sum(p.y for p in top) / len(top)   # head centre; the face looks towards -Y

    def region(p):
        d = zhi - p.z
        if p.y < cy - 0.02:                       # front of the head
            if d < 0.015: return "top"
            return "fringe" if d < 0.04 else None
        if abs(p.x) > 0.055 and 0.085 < d < 0.125 and cy - 0.05 < p.y < cy + 0.035: return None  # the ear stays free
        if abs(p.x) > 0.05 and d < 0.075: return "side"
        if p.y > cy and d < 0.13: return "back"
        return "top" if d < 0.05 else None

    reg = [region(p) for p in skpos]
    # scalp shell: the skin's own faces over the hair area, lifted 4 mm
    verts, faces, uvs, used = [], [], {}, {}
    for poly in me0.polygons:
        if all(reg[i] for i in poly.vertices):
            f = []
            for i in poly.vertices:
                if i not in used: used[i] = len(verts); verts.append(skpos[i] + skn[i] * 0.004); uvs[len(verts) - 1] = (0.5, 0.5)
                f.append(used[i])
            faces.append(f)
    shell_faces = len(faces)

    # curls
    random.seed(11 if sex == "M" else 12)
    # candidate roots: scalp vertices plus face centres (the skin is too coarse for dense curls)
    cpos = [skpos[i] for i in range(len(skpos)) if reg[i]]
    cnor = [skn[i] for i in range(len(skpos)) if reg[i]]
    creg = [reg[i] for i in range(len(skpos)) if reg[i]]
    for poly in me0.polygons:
        if all(reg[i] for i in poly.vertices):
            vs = list(poly.vertices)
            for _ in range(8):  # random points on the face
                w = [random.random() for _ in vs]; tw = sum(w)
                cpos.append(sum((skpos[i] * (wi / tw) for i, wi in zip(vs, w)), Vector()))
                cnor.append(sum((skn[i] * wi for i, wi in zip(vs, w)), Vector()).normalized())
                creg.append(reg[vs[0]])
    cand = list(range(len(cpos)))
    random.shuffle(cand)
    # layered roots (some coils sit higher, for volume); spacing is checked in 3D with a grid hash
    lift = {i: cnor[i] * random.uniform(0.0, 0.030 if creg[i] == "top" else 0.015) for i in cand}
    grid, picks = {}, []
    cell = lambda q: (int(q.x // SPACING), int(q.y // SPACING), int(q.z // SPACING))
    for i in cand:
        q = cpos[i] + lift[i]; c = cell(q)
        near = (grid.get((c[0] + a, c[1] + b2, c[2] + e), ()) for a in (-1, 0, 1) for b2 in (-1, 0, 1) for e in (-1, 0, 1))
        if any((q - r).length < SPACING for g in near for r in g): continue
        grid.setdefault(c, []).append(q)
        picks.append(i)
        if len(picks) >= MAX_CURLS: break
    down = Vector((0, 0, -1)); fwd = Vector((0, -1, 0))
    for i in picks:
        n, r = cnor[i], creg[i]
        P = cpos[i] + lift[i]
        if r == "top": d, L = n * 0.85 + down * 0.15, random.uniform(0.050, 0.070)
        elif r == "fringe": d, L = n * 0.2 + fwd * 0.3 + down * 0.9, random.uniform(0.030, 0.040)
        elif r == "side": d, L = n * 0.65 + down * 0.35, random.uniform(0.030, 0.040)
        else: d, L = n * 0.6 + down * 0.4, random.uniform(0.040, 0.060)
        d = (d + Vector((random.uniform(-.5, .5), random.uniform(-.5, .5), random.uniform(-.3, .3)))).normalized()
        axis = Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-1, 1)))
        u = d.cross(axis).normalized(); v = d.cross(u)
        # a ringlet: a tight coil (small pitch, wide radius) so it reads as round loops, not a wave
        Rh = random.uniform(0.0055, 0.0085); turns = random.uniform(1.3, 1.8); r0 = random.uniform(0.0012, 0.0018); ph = random.uniform(0, 6.28)
        L = min(L, turns * 0.010)
        samples = int(turns * PER_TURN) + 1
        centers = []
        for k in range(samples):
            t = k / (samples - 1)
            a = ph + turns * 6.2832 * t
            ramp = min(1.0, t * 4)  # the root grows out of the scalp before it coils
            centers.append(P + d * (L * t) + (u * math.cos(a) + v * math.sin(a)) * (Rh * ramp) - (u * math.cos(ph) + v * math.sin(ph)) * 0)
        base = len(verts)
        for k, C in enumerate(centers):
            t = k / (samples - 1)
            T = (centers[min(k + 1, samples - 1)] - centers[max(k - 1, 0)]).normalized()
            w1 = (d - T * d.dot(T)); w1 = w1.normalized() if w1.length > 1e-5 else u; w2 = T.cross(w1)
            rad = r0 * (1.0 - 0.4 * t)
            for j in range(SIDES):
                ang = 6.2832 * j / SIDES
                verts.append(C + (w1 * math.cos(ang) + w2 * math.sin(ang)) * rad)
                uvs[len(verts) - 1] = (0.5 + 0.5 * math.cos(ang), 0.05 + 0.9 * t)
        for k in range(samples - 1):
            for j in range(SIDES):
                a0, a1 = base + k * SIDES + j, base + k * SIDES + (j + 1) % SIDES
                faces.append([a0, a1, a1 + SIDES, a0 + SIDES])
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(p) for p in verts], [], faces)
    uvl = me.uv_layers.new(name="UVMap")
    for loop in me.loops: uvl.data[loop.index].uv = uvs[loop.vertex_index]
    me.materials.append(mat)
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    o.parent = ref.parent
    # weights: each vertex copies the groups of the nearest vertex of the long01 hair
    for g in ref.vertex_groups: o.vertex_groups.new(name=g.name)
    tree = kdtree.KDTree(len(ref.data.vertices))
    for i, v in enumerate(ref.data.vertices): tree.insert(ref.matrix_world @ v.co, i)
    tree.balance()
    for i, p in enumerate(verts):
        _, j, _ = tree.find(p)
        for ge in ref.data.vertices[j].groups:
            o.vertex_groups[ref.vertex_groups[ge.group].name].add([i], ge.weight, 'REPLACE')
    md = o.modifiers.new("Armature", 'ARMATURE'); md.object = ref.parent
    print("CURLY", name, "curls", len(picks), "verts", len(verts), "faces", len(faces))
