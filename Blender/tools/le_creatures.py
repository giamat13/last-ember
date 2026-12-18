"""Animals: an Ice Age mountain hare and a wolf. Loaded by le_all.py (needs le_blend / le_plants helpers and
le_arms for _capsule / U2B; le_all loads le_arms after this file, so they are looked up when called).

Each animal is a set of rigid parts (body, head, four legs, tail) that the game moves with AnimalGait, so no
skinning is needed. Points are written in UNITY space (root on the ground, +Z forward, +Y up) exactly where the
parts sit in PrototypeBuilder; each part's origin is its pivot (hip for a leg, neck for the head).

High poly per part: tapered capsules -> voxel remesh -> clumpy fur displacement -> smooth. Low poly: decimated.
All parts share one texture set, baked together in place, then the low mesh is split back into parts."""
import math
import bmesh
import bpy
from mathutils import Matrix, Vector


# ------------------------------------------------------------------ materials

def animal_fur_material(name, coat):
    """Fur coloured by height (Blender Z = Unity Y) so one material paints the whole animal: a darker back,
    tawny-grey sides, pale belly and legs, strand streaks and darker guard-hair tips."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    z = axis(nt, v, 2)
    big = noise3(nt, v, coat['scale'], 4.0)
    col = ramp(nt, big.outputs['Fac'], [(0.3, coat['side'][0]), (0.7, coat['side'][1])])
    back = mrange(nt, z, coat['back_z'][0], coat['back_z'][1], smooth=True)
    col = mixc(nt, _m(nt, 'MULTIPLY', back, coat['back_amt']), col, coat['back'])
    belly = mrange(nt, z, coat['belly_z'][0], coat['belly_z'][1], smooth=True)
    col = mixc(nt, _m(nt, 'MULTIPLY', belly, coat['belly_amt']), col, coat['belly'])
    if 'leg' in coat:  # reindeer: dark brown lower legs below the pale belly
        lg = mrange(nt, z, coat['leg_z'][0], coat['leg_z'][1], smooth=True)
        col = mixc(nt, lg, col, coat['leg'])
    if 'tip_z' in coat:  # hare: black ear tips
        tip = mrange(nt, z, coat['tip_z'], coat['tip_z'] + 0.012, smooth=True)
        col = mixc(nt, tip, col, (0.03, 0.025, 0.02))
    # strands lie along the body (Unity Z = Blender -Y): stretched noise
    strand = noise3(nt, ocoords(nt, (coat['strand'], coat['strand'] * 0.06, coat['strand'])), 1.0, 4.0, 0.7)
    col = mixc(nt, 0.55, col, strand.outputs['Fac'], 'OVERLAY')
    fine = noise3(nt, ocoords(nt, (coat['strand'] * 2.4, coat['strand'] * 0.12, coat['strand'] * 2.4)), 1.0, 2.0, 0.6)
    tips = mrange(nt, fine.outputs['Fac'], 0.62, 0.76)
    col = mixc(nt, _m(nt, 'MULTIPLY', tips, 0.45), col, (0.03, 0.026, 0.022))
    h = _m(nt, 'ADD', _m(nt, 'MULTIPLY', strand.outputs['Fac'], 0.8), _m(nt, 'MULTIPLY', fine.outputs['Fac'], 0.4))
    finish(nt, bsdf, col, 0.85, h, 1.0, coat['bump'])
    return m


def dark_material(name, col=(0.02, 0.018, 0.016), rough=0.25):
    """Nose leather, eyes and pads: near black, a little wet."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    n = noise3(nt, v, 400.0, 2.0)
    c = mixc(nt, 0.9, n.outputs['Fac'], col)
    finish(nt, bsdf, c, rough, n.outputs['Fac'], 0.2, 0.0003)
    return m


WOLF_COAT = dict(scale=8.0, side=((0.13, 0.115, 0.095), (0.3, 0.26, 0.2)), back=(0.035, 0.032, 0.03),
                 back_z=(0.66, 0.82), back_amt=0.85, belly=(0.5, 0.46, 0.39), belly_z=(0.5, 0.4),
                 belly_amt=0.6, strand=900.0, bump=0.003)
# Brown bear: dark chocolate legs and belly, lighter grizzled hump and back, coarse long guard hair.
BEAR_COAT = dict(scale=5.0, side=((0.035, 0.022, 0.014), (0.11, 0.068, 0.038)), back=(0.2, 0.135, 0.075),
                 back_z=(1.02, 1.22), back_amt=0.6, belly=(0.035, 0.024, 0.017), belly_z=(0.66, 0.38),
                 belly_amt=0.85, strand=420.0, bump=0.006)
SMILODON_COAT = dict(scale=7.0, side=((0.1, 0.055, 0.022), (0.24, 0.14, 0.06)), back=(0.055, 0.03, 0.013),
                     back_z=(0.95, 1.12), back_amt=0.5, belly=(0.4, 0.3, 0.18), belly_z=(0.62, 0.44),
                     belly_amt=0.55, strand=650.0, bump=0.004)
HARE_COAT = dict(scale=20.0, side=((0.24, 0.18, 0.12), (0.4, 0.31, 0.21)), back=(0.16, 0.12, 0.085),
                 back_z=(0.22, 0.3), back_amt=0.5, belly=(0.6, 0.55, 0.47), belly_z=(0.1, 0.06),
                 belly_amt=0.7, strand=1800.0, bump=0.0015, tip_z=0.415)


# ------------------------------------------------------------------ parts (Unity space)
# part: name -> (pivot, [capsules (a, b, (rx, ry) at a, (rx, ry) at b)], dark capsules (nose, eyes, pads))

def _leg(x, top, pts, rads, paw):
    caps = []
    for i in range(len(pts) - 1):
        caps.append((pts[i], pts[i + 1], (rads[i], rads[i]), (rads[i + 1], rads[i + 1])))
    caps.append(paw)
    return caps


def wolf_parts():
    P = {}
    P['SK_Wolf_Body'] = ((0.0, 0.62, 0.0), [
        ((0, 0.67, 0.3), (0, 0.65, -0.05), (0.16, 0.2), (0.14, 0.17)),       # chest and ribs
        ((0, 0.56, 0.24), (0, 0.6, 0.02), (0.11, 0.11), (0.1, 0.1)),         # deep brisket
        ((0, 0.66, -0.05), (0, 0.68, -0.42), (0.13, 0.15), (0.125, 0.14)),   # loins and hips
        ((0, 0.75, 0.34), (0, 0.86, 0.52), (0.115, 0.13), (0.09, 0.1)),      # neck
        ((0, 0.8, 0.4), (0, 0.76, 0.18), (0.15, 0.11), (0.13, 0.1)),         # scruff ruff
        ((0.1, 0.62, 0.3), (0.1, 0.5, 0.32), (0.07, 0.08), (0.055, 0.06)),   # shoulders
        ((-0.1, 0.62, 0.3), (-0.1, 0.5, 0.32), (0.07, 0.08), (0.055, 0.06)),
        ((0.1, 0.64, -0.34), (0.1, 0.5, -0.32), (0.075, 0.1), (0.06, 0.07)),  # thighs
        ((-0.1, 0.64, -0.34), (-0.1, 0.5, -0.32), (0.075, 0.1), (0.06, 0.07)),
    ], [])
    hx, hy, hz = 0.0, 0.82, 0.56
    H = lambda x, y, z: (hx + x, hy + y, hz + z)
    P['SK_Wolf_Head'] = ((hx, hy, hz), [
        (H(0, 0.0, -0.03), H(0, 0.01, 0.07), (0.088, 0.083), (0.08, 0.078)),     # skull
        (H(0, -0.02, 0.08), H(0, -0.035, 0.235), (0.046, 0.043), (0.028, 0.027)),  # muzzle
        (H(0, -0.06, 0.06), H(0, -0.06, 0.2), (0.03, 0.02), (0.02, 0.014)),       # jaw
        (H(0.05, -0.03, -0.02), H(0.045, -0.05, 0.04), (0.042, 0.042), (0.03, 0.03)),  # cheek ruff
        (H(-0.05, -0.03, -0.02), H(-0.045, -0.05, 0.04), (0.042, 0.042), (0.03, 0.03)),
        (H(0.05, 0.055, -0.01), H(0.07, 0.17, -0.03), (0.036, 0.02), (0.008, 0.007)),  # ears
        (H(-0.05, 0.055, -0.01), H(-0.07, 0.17, -0.03), (0.036, 0.02), (0.008, 0.007)),
    ], [
        (H(0, -0.024, 0.243), H(0, -0.026, 0.25), (0.018, 0.014), (0.016, 0.012)),  # nose
    ])
    for s in (1, -1):
        n = 'L' if s < 0 else 'R'
        fx = 0.1 * s
        P['Leg_F' + n] = ((fx, 0.52, 0.3), _leg(fx, 0.52, [(fx, 0.52, 0.3), (fx, 0.28, 0.31), (fx, 0.06, 0.32)],
                                                [0.05, 0.034, 0.025],
                                                ((fx, 0.035, 0.32), (fx, 0.03, 0.375), (0.034, 0.026), (0.03, 0.022))), [])
        P['Leg_B' + n] = ((fx, 0.55, -0.36), _leg(fx, 0.55, [(fx, 0.55, -0.36), (fx, 0.34, -0.28), (fx, 0.17, -0.41),
                                                             (fx, 0.045, -0.38)], [0.065, 0.042, 0.027, 0.024],
                                                  ((fx, 0.035, -0.375), (fx, 0.03, -0.32), (0.032, 0.025), (0.029, 0.021))), [])
    P['SK_Wolf_Tail'] = ((0.0, 0.7, -0.5), [
        ((0, 0.7, -0.5), (0, 0.56, -0.61), (0.05, 0.05), (0.07, 0.07)),
        ((0, 0.56, -0.61), (0, 0.38, -0.68), (0.07, 0.07), (0.035, 0.035)),
    ], [])
    return P


def bear_parts():
    """Brown bear (Ursus arctos), a big male: ~1.05 m at the shoulder hump, ~2 m long, plantigrade feet with
    long pale front claws, dished face, small round ears."""
    P = {}
    P['SK_Bear_Body'] = ((0.0, 0.85, 0.0), [
        ((0, 0.82, 0.45), (0, 0.84, -0.1), (0.34, 0.36), (0.36, 0.38)),      # chest and ribs
        ((0, 0.84, -0.1), (0, 0.87, -0.6), (0.36, 0.38), (0.31, 0.34)),      # belly and loins
        ((0, 1.08, 0.42), (0, 1.12, 0.2), (0.22, 0.17), (0.2, 0.15)),        # shoulder hump (digging muscle)
        ((0, 0.86, -0.55), (0, 0.8, -0.74), (0.27, 0.26), (0.18, 0.19)),     # rump, lower than the hump
        ((0, 0.95, 0.55), (0, 0.86, 0.84), (0.25, 0.27), (0.2, 0.22)),       # thick neck, carried low
        ((0.21, 0.8, 0.42), (0.21, 0.56, 0.45), (0.14, 0.17), (0.12, 0.12)), # shoulders
        ((-0.21, 0.8, 0.42), (-0.21, 0.56, 0.45), (0.14, 0.17), (0.12, 0.12)),
        ((0.2, 0.84, -0.55), (0.2, 0.56, -0.52), (0.16, 0.21), (0.12, 0.13)),  # thighs
        ((-0.2, 0.84, -0.55), (-0.2, 0.56, -0.52), (0.16, 0.21), (0.12, 0.13)),
        ((0, 0.6, 0.25), (0, 0.62, -0.4), (0.25, 0.1), (0.25, 0.1)),          # shaggy belly fringe
    ], [])
    hx, hy, hz = 0.0, 0.86, 0.93
    H = lambda x, y, z: (hx + x, hy + y, hz + z)
    P['SK_Bear_Head'] = ((hx, hy, hz), [
        (H(0, 0.02, -0.07), H(0, 0.03, 0.1), (0.2, 0.18), (0.17, 0.155)),          # broad skull
        (H(0.1, -0.03, -0.01), H(0.09, -0.05, 0.08), (0.08, 0.08), (0.06, 0.06)),   # cheek fur
        (H(-0.1, -0.03, -0.01), H(-0.09, -0.05, 0.08), (0.08, 0.08), (0.06, 0.06)),
        (H(0, -0.02, 0.12), H(0, -0.055, 0.33), (0.09, 0.085), (0.058, 0.056)),     # long muzzle
        (H(0, -0.095, 0.1), H(0, -0.09, 0.25), (0.06, 0.04), (0.04, 0.028)),       # lower jaw
        (H(0.12, 0.15, -0.05), H(0.14, 0.23, -0.06), (0.055, 0.03), (0.05, 0.028)),  # small round ears
        (H(-0.12, 0.15, -0.05), H(-0.14, 0.23, -0.06), (0.055, 0.03), (0.05, 0.028)),
    ], [
        (H(0, -0.045, 0.365), H(0, -0.05, 0.385), (0.042, 0.03), (0.034, 0.025)),     # nose, out past the fur
        (H(0.086, 0.058, 0.226), H(0.084, 0.058, 0.23), (0.016, 0.015), (0.016, 0.015)),  # eyes on the skull's face
        (H(-0.086, 0.058, 0.226), H(-0.084, 0.058, 0.23), (0.016, 0.015), (0.016, 0.015)),
    ])
    for s in (1, -1):
        n = 'L' if s < 0 else 'R'
        fx = 0.21 * s
        claws = [((fx + o, 0.04, 0.58), (fx + o * 1.1, 0.012, 0.66), (0.012, 0.01), (0.005, 0.004))
                 for o in (-0.06, -0.03, 0.0, 0.03, 0.06)]
        P['Leg_F' + n] = ((fx, 0.6, 0.45), _leg(fx, 0.6, [(fx, 0.6, 0.45), (fx, 0.32, 0.46), (fx, 0.09, 0.47)],
                                                 [0.125, 0.095, 0.08],
                                                 ((fx, 0.055, 0.45), (fx, 0.045, 0.57), (0.095, 0.055), (0.085, 0.04))), claws)
        bx = 0.2 * s
        P['Leg_B' + n] = ((bx, 0.62, -0.55), _leg(bx, 0.62, [(bx, 0.62, -0.55), (bx, 0.35, -0.49), (bx, 0.1, -0.56)],
                                                   [0.14, 0.1, 0.08],
                                                   ((bx, 0.05, -0.6), (bx, 0.042, -0.4), (0.085, 0.05), (0.08, 0.04))),
                                  [((bx + o, 0.03, -0.38), (bx + o, 0.015, -0.35), (0.01, 0.008), (0.005, 0.004))
                                   for o in (-0.05, -0.025, 0.0, 0.025, 0.05)])
    P['SK_Bear_Tail'] = ((0.0, 0.86, -0.78), [
        ((0, 0.86, -0.78), (0, 0.8, -0.86), (0.055, 0.05), (0.04, 0.035)),
    ], [])
    return P


def smilodon_parts():
    """Sabre-tooth cat (Smilodon fatalis), a big male: ~1.1 m at the shoulder, ~1.7 m long, heavy front legs, a
    back that slopes down to short hind legs, a stub of a tail, and 18 cm upper canines (the ivory part)."""
    P = {}
    P['SK_Smilodon_Body'] = ((0.0, 0.78, 0.0), [
        ((0, 0.8, 0.42), (0, 0.82, -0.05), (0.23, 0.3), (0.23, 0.3)),        # deep chest and ribs
        ((0, 0.82, -0.05), (0, 0.82, -0.5), (0.22, 0.28), (0.19, 0.24)),     # belly and loins
        ((0, 0.98, 0.4), (0, 0.96, 0.15), (0.17, 0.14), (0.16, 0.13)),       # shoulder muscle, the high point
        ((0, 0.8, -0.5), (0, 0.74, -0.68), (0.2, 0.22), (0.14, 0.15)),       # rump, lower than the shoulders
        ((0, 0.92, 0.5), (0, 0.9, 0.78), (0.2, 0.22), (0.17, 0.19)),         # thick neck
        ((0.17, 0.76, 0.42), (0.17, 0.55, 0.44), (0.12, 0.14), (0.1, 0.1)),  # shoulders
        ((-0.17, 0.76, 0.42), (-0.17, 0.55, 0.44), (0.12, 0.14), (0.1, 0.1)),
        ((0.15, 0.78, -0.5), (0.15, 0.54, -0.46), (0.14, 0.18), (0.09, 0.1)),  # thighs
        ((-0.15, 0.78, -0.5), (-0.15, 0.54, -0.46), (0.14, 0.18), (0.09, 0.1)),
    ], [])
    hx, hy, hz = 0.0, 0.88, 0.86
    H = lambda x, y, z: (hx + x, hy + y, hz + z)
    P['SK_Smilodon_Head'] = ((hx, hy, hz), [
        (H(0, 0.02, -0.08), H(0, 0.03, 0.06), (0.15, 0.14), (0.14, 0.13)),          # broad skull
        (H(0.09, -0.03, -0.02), H(0.08, -0.05, 0.07), (0.07, 0.07), (0.055, 0.055)),  # cheeks
        (H(-0.09, -0.03, -0.02), H(-0.08, -0.05, 0.07), (0.07, 0.07), (0.055, 0.055)),
        (H(0, -0.02, 0.08), H(0, -0.04, 0.22), (0.095, 0.09), (0.07, 0.065)),       # short, deep muzzle
        (H(0, -0.1, 0.06), H(0, -0.1, 0.18), (0.05, 0.03), (0.04, 0.025)),          # lower jaw
        (H(0.1, 0.12, -0.06), H(0.11, 0.18, -0.07), (0.05, 0.025), (0.04, 0.02)),   # small round ears
        (H(-0.1, 0.12, -0.06), H(-0.11, 0.18, -0.07), (0.05, 0.025), (0.04, 0.02)),
    ], [
        (H(0, -0.035, 0.235), H(0, -0.04, 0.26), (0.04, 0.03), (0.034, 0.026)),     # nose
        (H(0.078, 0.05, 0.115), H(0.076, 0.05, 0.12), (0.014, 0.013), (0.014, 0.013)),  # eyes
        (H(-0.078, 0.05, 0.115), H(-0.076, 0.05, 0.12), (0.014, 0.013), (0.014, 0.013)),
    ], [
        (H(0.05, -0.06, 0.15), H(0.055, -0.26, 0.19), (0.017, 0.013), (0.003, 0.003)),   # the sabres
        (H(-0.05, -0.06, 0.15), H(-0.055, -0.26, 0.19), (0.017, 0.013), (0.003, 0.003)),
    ])
    for s in (1, -1):
        n = 'L' if s < 0 else 'R'
        fx = 0.19 * s
        P['Leg_F' + n] = ((fx, 0.62, 0.42), _leg(fx, 0.62, [(fx, 0.62, 0.42), (fx, 0.3, 0.44), (fx, 0.07, 0.45)],
                                                  [0.088, 0.066, 0.056],
                                                  ((fx, 0.045, 0.43), (fx, 0.04, 0.52), (0.065, 0.042), (0.056, 0.032))), [])
        bx = 0.17 * s
        P['Leg_B' + n] = ((bx, 0.62, -0.5), _leg(bx, 0.62, [(bx, 0.62, -0.5), (bx, 0.36, -0.42), (bx, 0.2, -0.56), (bx, 0.05, -0.52)],
                                                  [0.1, 0.07, 0.054, 0.05],
                                                  ((bx, 0.04, -0.56), (bx, 0.035, -0.44), (0.065, 0.04), (0.06, 0.032))), [])
    P['SK_Smilodon_Tail'] = ((0.0, 0.78, -0.7), [
        ((0, 0.78, -0.7), (0, 0.62, -0.82), (0.05, 0.05), (0.04, 0.04)),
    ], [])
    return P


MAMMOTH_COAT = dict(scale=3.0, side=((0.045, 0.026, 0.015), (0.15, 0.085, 0.042)), back=(0.04, 0.025, 0.016),
                    back_z=(2.6, 3.1), back_amt=0.55, belly=(0.03, 0.02, 0.013), belly_z=(1.5, 0.7),
                    belly_amt=0.8, strand=220.0, bump=0.012)


def _smooth_curve(pts, radii, steps):
    """Catmull-Rom through the points: a smooth tube path instead of a kinked one."""
    P = [Vector(p) for p in pts]
    P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    out, rad = [], []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(steps):
            t = k / steps
            q = 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)
            out.append(tuple(q))
            rad.append(radii[i - 1] + (radii[i] - radii[i - 1]) * t)
    out.append(tuple(P[-2]))
    rad.append(radii[-1])
    return out, rad


def _mammoth_locks():
    """Long guard hair: a thick curtain down each flank and under the belly that merges into the body, with a
    ragged hem of locks (longest under the belly, shorter towards chest and rump)."""
    caps = []
    for s in (1, -1):
        caps.append(((0.66 * s, 1.68, 0.95), (0.62 * s, 1.66, -1.15), (0.3, 0.52), (0.28, 0.47)))
    caps.append(((0, 1.35, 0.85), (0, 1.38, -0.95), (0.7, 0.28), (0.6, 0.28)))
    for i in range(15):
        z = -1.1 + 0.145 * i
        end = min(1.0, abs(z + 0.05) / 1.1)
        for x in (-0.86, -0.62, -0.3, 0.0, 0.3, 0.62, 0.86):
            bottom = 1.0 + 0.35 * end * end + 0.08 * math.sin(z * 9.1 + x * 5.3)
            caps.append(((x * 0.95, 1.5, z), (x * 1.04, bottom, z + 0.05), (0.15, 0.15), (0.06, 0.06)))
    return caps


def mammoth_parts():
    """Woolly mammoth (Mammuthus primigenius), a bull: ~3.2 m at the shoulder hump, back sloping down to the hips,
    high domed skull, small ears, long hair skirt, short tail, long tusks curving out, up and in.
    Each part may carry a 4th list: ivory capsules (tusks, toenails)."""
    P = {}
    P['SK_Mammoth_Body'] = ((0.0, 2.2, 0.0), [
        ((0, 2.15, 0.9), (0, 2.05, -0.3), (0.95, 0.85), (0.95, 0.85)),     # chest and ribs
        ((0, 2.0, -0.3), (0, 1.95, -1.15), (0.95, 0.85), (0.8, 0.72)),     # belly and hips, back sloping down
        ((0, 2.85, 0.7), (0, 2.75, 0.05), (0.5, 0.4), (0.55, 0.35)),       # shoulder hump (fat store)
        ((0, 2.55, 1.1), (0, 2.5, 1.5), (0.7, 0.72), (0.6, 0.62)),         # short thick neck
        ((0.55, 2.0, 0.9), (0.55, 1.6, 0.95), (0.35, 0.45), (0.3, 0.3)),   # shoulders
        ((-0.55, 2.0, 0.9), (-0.55, 1.6, 0.95), (0.35, 0.45), (0.3, 0.3)),
        ((0.5, 1.95, -1.0), (0.5, 1.55, -0.95), (0.35, 0.5), (0.3, 0.3)),  # thighs
        ((-0.5, 1.95, -1.0), (-0.5, 1.55, -0.95), (0.35, 0.5), (0.3, 0.3)),
    ] + _mammoth_locks(), [])
    hx, hy, hz = 0.0, 2.65, 1.55
    H = lambda x, y, z: (hx + x, hy + y, hz + z)
    tusks = []
    for s in (1, -1):
        pts = [H(0.22 * s, -0.45, 0.5), (0.3 * s, 1.75, 2.3), (0.5 * s, 1.35, 2.6), (0.75 * s, 1.25, 2.95),
               (0.85 * s, 1.45, 3.25), (0.7 * s, 1.8, 3.4), (0.45 * s, 2.05, 3.35)]
        r = [0.12, 0.11, 0.1, 0.085, 0.07, 0.05, 0.025]
        pts, r = _smooth_curve(pts, r, 5)
        tusks += [(pts[i], pts[i + 1], (r[i], r[i]), (r[i + 1], r[i + 1])) for i in range(len(pts) - 1)]
    P['SK_Mammoth_Head'] = ((hx, hy, hz), [
        (H(0, 0.22, 0.05), H(0, 0.0, 0.35), (0.45, 0.42), (0.4, 0.45)),          # high domed skull
        (H(0, -0.1, 0.35), H(0, -0.45, 0.55), (0.35, 0.35), (0.25, 0.25)),       # face down to the trunk
        (H(0.22, -0.4, 0.45), H(0.22, -0.55, 0.5), (0.15, 0.15), (0.13, 0.13)),  # tusk sockets
        (H(-0.22, -0.4, 0.45), H(-0.22, -0.55, 0.5), (0.15, 0.15), (0.13, 0.13)),
        (H(0.38, 0.05, 0.15), H(0.45, -0.05, 0.05), (0.15, 0.18), (0.08, 0.1)),  # small furry ears
        (H(-0.38, 0.05, 0.15), H(-0.45, -0.05, 0.05), (0.15, 0.18), (0.08, 0.1)),
    ], [
        (H(0.3, -0.05, 0.45), H(0.3, -0.05, 0.47), (0.03, 0.03), (0.03, 0.03)),  # eyes
        (H(-0.3, -0.05, 0.45), H(-0.3, -0.05, 0.47), (0.03, 0.03), (0.03, 0.03)),
    ], tusks)
    P['SK_Mammoth_Trunk'] = ((0.0, 2.15, 2.15), [
        ((0, 2.15, 2.15), (0, 1.5, 2.32), (0.22, 0.2), (0.16, 0.15)),
        ((0, 1.5, 2.32), (0, 0.8, 2.33), (0.16, 0.15), (0.12, 0.11)),
        ((0, 0.8, 2.33), (0, 0.38, 2.18), (0.12, 0.11), (0.085, 0.08)),
    ], [
        ((0, 0.38, 2.18), (0, 0.28, 2.08), (0.08, 0.075), (0.07, 0.065)),  # bare trunk tip with its two "fingers"
    ])
    for s in (1, -1):
        n = 'L' if s < 0 else 'R'
        for side, x, top, z, rads in (('F', 0.55, 1.65, 0.95, [0.34, 0.28, 0.27]), ('B', 0.5, 1.6, -0.95, [0.36, 0.28, 0.26])):
            fx = x * s
            nails = [((fx + o, 0.08, z + 0.24), (fx + o, 0.05, z + 0.27), (0.05, 0.04), (0.04, 0.03)) for o in (-0.12, 0.0, 0.12)]
            P['Leg_%s%s' % (side, n)] = ((fx, top, z), _leg(fx, top, [(fx, top, z), (fx, 0.9, z + 0.04), (fx, 0.2, z + 0.03)], rads,
                                                         ((fx, 0.12, z + 0.03), (fx, 0.1, z + 0.1), (0.3, 0.12), (0.28, 0.1))), [], nails)
    P['SK_Mammoth_Tail'] = ((0.0, 2.15, -1.85), [
        ((0, 2.15, -1.85), (0, 1.8, -1.98), (0.09, 0.09), (0.06, 0.06)),
    ], [
        ((0, 1.8, -1.98), (0, 1.62, -2.0), (0.07, 0.07), (0.05, 0.05)),  # dark hair tuft
    ])
    return P


def hare_parts():
    P = {}
    P['SK_Hare_Body'] = ((0.0, 0.22, 0.0), [
        ((0, 0.17, 0.06), (0, 0.19, -0.09), (0.09, 0.095), (0.11, 0.115)),           # crouched body
        ((0.06, 0.17, -0.06), (0.065, 0.11, -0.12), (0.07, 0.08), (0.06, 0.065)),    # haunches, legs folded
        ((-0.06, 0.17, -0.06), (-0.065, 0.11, -0.12), (0.07, 0.08), (0.06, 0.065)),
        ((0, 0.2, 0.08), (0, 0.28, 0.14), (0.065, 0.07), (0.05, 0.055)),             # chest and neck
    ], [])
    hx, hy, hz = 0.0, 0.3, 0.15
    H = lambda x, y, z: (hx + x, hy + y, hz + z)
    P['SK_Hare_Head'] = ((hx, hy, hz), [
        (H(0, 0.0, -0.01), H(0, -0.008, 0.06), (0.046, 0.05), (0.037, 0.04)),
        (H(0, -0.014, 0.06), H(0, -0.02, 0.088), (0.027, 0.025), (0.019, 0.018)),     # muzzle
        (H(0.02, 0.035, -0.005), H(0.035, 0.145, -0.065), (0.021, 0.008), (0.013, 0.005)),  # ears
        (H(-0.02, 0.035, -0.005), H(-0.035, 0.145, -0.065), (0.021, 0.008), (0.013, 0.005)),
    ], [
        (H(0.036, 0.016, 0.028), H(0.036, 0.016, 0.03), (0.012, 0.012), (0.012, 0.012)),  # eyes
        (H(-0.036, 0.016, 0.028), H(-0.036, 0.016, 0.03), (0.012, 0.012), (0.012, 0.012)),
        (H(0, -0.012, 0.096), H(0, -0.014, 0.1), (0.006, 0.005), (0.006, 0.005)),    # nose
    ])
    for s in (1, -1):
        n = 'L' if s < 0 else 'R'
        P['Leg_F' + n] = ((0.05 * s, 0.14, 0.12), _leg(0, 0, [(0.045 * s, 0.11, 0.115), (0.045 * s, 0.06, 0.13),
                                                              (0.045 * s, 0.012, 0.135)], [0.017, 0.013, 0.011],
                                                       ((0.045 * s, 0.01, 0.13), (0.045 * s, 0.009, 0.16), (0.013, 0.009), (0.011, 0.008))), [])
        bx = 0.07 * s
        P['Leg_B' + n] = ((bx, 0.15, -0.1), _leg(0, 0, [(bx, 0.09, -0.12), (bx, 0.03, -0.155)], [0.024, 0.016],
                                                 ((bx, 0.016, -0.165), (bx, 0.012, -0.03), (0.021, 0.012), (0.017, 0.01))), [])
    P['SK_Hare_Tail'] = ((0.0, 0.25, -0.21), [
        ((0, 0.215, -0.2), (0, 0.22, -0.215), (0.03, 0.032), (0.028, 0.03)),
    ], [])
    return P


REINDEER_COAT = dict(scale=6.0, side=((0.2, 0.17, 0.13), (0.36, 0.31, 0.24)), back=(0.12, 0.095, 0.07),
                     back_z=(1.05, 1.25), back_amt=0.6, belly=(0.68, 0.64, 0.56), belly_z=(0.85, 0.7),
                     belly_amt=0.8, strand=700.0, bump=0.003, leg=(0.07, 0.05, 0.035), leg_z=(0.66, 0.52))


def _antler(H, s):
    """One antler: a long beam sweeping back and up, then forward, a flat brow tine over the face, a bez tine
    and a few tines at the top. Capsules for the antler (3rd material list)."""
    pts = [H(0.05 * s, 0.08, -0.02), H(0.15 * s, 0.3, -0.15), H(0.28 * s, 0.55, -0.2), H(0.33 * s, 0.8, -0.05),
           H(0.28 * s, 0.95, 0.15), H(0.2 * s, 1.0, 0.3)]
    r = [0.038, 0.033, 0.029, 0.025, 0.02, 0.012]
    pts, r = _smooth_curve(pts, r, 4)
    caps = [(pts[i], pts[i + 1], (r[i], r[i]), (r[i + 1], r[i + 1])) for i in range(len(pts) - 1)]
    for a, b, ra, rb in ((H(0.08 * s, 0.15, -0.06), H(0.05 * s, 0.13, 0.12), 0.016, 0.008),   # brow tine
                         (H(0.05 * s, 0.13, 0.12), H(0.03 * s, 0.07, 0.2), 0.01, 0.005),
                         (H(0.2 * s, 0.42, -0.18), H(0.22 * s, 0.56, 0.08), 0.014, 0.005),   # bez tine
                         (H(0.33 * s, 0.8, -0.05), H(0.42 * s, 0.95, -0.03), 0.012, 0.004),   # top tines
                         (H(0.28 * s, 0.95, 0.15), H(0.37 * s, 1.05, 0.24), 0.011, 0.004),
                         (H(0.31 * s, 0.88, 0.04), H(0.36 * s, 1.02, 0.05), 0.01, 0.004)):
        caps.append((a, b, (ra, ra), (rb, rb)))
    return caps


def reindeer_parts():
    """Reindeer (Rangifer tarandus), a bull: ~1.1 m at the shoulder, deep chest, pale neck mane, short tail,
    big broad hooves, long sweeping antlers (cows carry them too, smaller)."""
    P = {}
    P['SK_Reindeer_Body'] = ((0.0, 1.0, 0.0), [
        ((0, 1.0, 0.45), (0, 1.0, -0.05), (0.24, 0.3), (0.22, 0.28)),       # chest and ribs
        ((0, 1.0, -0.05), (0, 1.02, -0.55), (0.22, 0.28), (0.2, 0.25)),     # belly and hips
        ((0, 1.0, -0.55), (0, 0.95, -0.72), (0.18, 0.2), (0.12, 0.14)),     # rump
        ((0, 1.15, 0.5), (0, 1.42, 0.78), (0.13, 0.17), (0.09, 0.11)),      # neck
        ((0, 0.95, 0.55), (0, 1.18, 0.78), (0.1, 0.12), (0.07, 0.08)),      # mane under the neck
        ((0.14, 1.0, 0.42), (0.14, 0.78, 0.44), (0.08, 0.12), (0.07, 0.08)),  # shoulders
        ((-0.14, 1.0, 0.42), (-0.14, 0.78, 0.44), (0.08, 0.12), (0.07, 0.08)),
        ((0.14, 1.0, -0.55), (0.14, 0.75, -0.52), (0.09, 0.14), (0.07, 0.08)),  # thighs
        ((-0.14, 1.0, -0.55), (-0.14, 0.75, -0.52), (0.09, 0.14), (0.07, 0.08)),
    ], [])
    hx, hy, hz = 0.0, 1.45, 0.82
    H = lambda x, y, z: (hx + x, hy + y, hz + z)
    P['SK_Reindeer_Head'] = ((hx, hy, hz), [
        (H(0, 0.0, -0.03), H(0, -0.02, 0.12), (0.09, 0.1), (0.08, 0.085)),       # skull
        (H(0, -0.05, 0.12), H(0, -0.1, 0.36), (0.07, 0.075), (0.055, 0.06)),     # long muzzle
        (H(0.08, 0.05, -0.02), H(0.17, 0.08, -0.06), (0.03, 0.015), (0.015, 0.008)),  # ears
        (H(-0.08, 0.05, -0.02), H(-0.17, 0.08, -0.06), (0.03, 0.015), (0.015, 0.008)),
    ], [
        (H(0, -0.1, 0.37), H(0, -0.105, 0.385), (0.035, 0.03), (0.03, 0.025)),   # nose
        (H(0.075, 0.02, 0.1), H(0.075, 0.02, 0.105), (0.014, 0.014), (0.014, 0.014)),  # eyes
        (H(-0.075, 0.02, 0.1), H(-0.075, 0.02, 0.105), (0.014, 0.014), (0.014, 0.014)),
    ], _antler(H, 1) + _antler(H, -1))
    for s in (1, -1):
        n = 'L' if s < 0 else 'R'
        fx = 0.14 * s
        P['Leg_F' + n] = ((fx, 0.82, 0.42), _leg(fx, 0.82, [(fx, 0.82, 0.42), (fx, 0.45, 0.44), (fx, 0.12, 0.42)],
                                                [0.08, 0.046, 0.037],
                                                ((fx, 0.13, 0.42), (fx, 0.08, 0.43), (0.03, 0.03), (0.03, 0.03))),
                          [((fx, 0.05, 0.43), (fx, 0.03, 0.49), (0.04, 0.03), (0.036, 0.022))])   # broad hoof
        P['Leg_B' + n] = ((fx, 0.82, -0.55), _leg(fx, 0.82, [(fx, 0.82, -0.55), (fx, 0.55, -0.5), (fx, 0.42, -0.64),
                                                             (fx, 0.12, -0.6)], [0.09, 0.055, 0.04, 0.037],
                                                  ((fx, 0.13, -0.6), (fx, 0.08, -0.59), (0.03, 0.03), (0.03, 0.03))),
                          [((fx, 0.05, -0.6), (fx, 0.03, -0.54), (0.04, 0.03), (0.036, 0.022))])
    P['SK_Reindeer_Tail'] = ((0.0, 0.98, -0.74), [
        ((0, 0.98, -0.74), (0, 0.9, -0.8), (0.05, 0.035), (0.04, 0.03)),
    ], [])
    return P


# ------------------------------------------------------------------ build

def _caps_object(name, caps):
    bm = bmesh.new()
    for a, b, ra, rb in caps:
        _capsule(bm, a, b, ra, rb, Vector((0.0, 1.0, 0.0)) if abs(Vector(b)[1] - Vector(a)[1]) < 0.9 * (Vector(b) - Vector(a)).length
                 else Vector((0.0, 0.0, 1.0)), seg=16, cap=5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    link(ob)
    return ob


def _part_id(ob, pid):
    a = ob.data.attributes.get("part") or ob.data.attributes.new("part", 'INT', 'FACE')
    for i in range(len(ob.data.polygons)):
        a.data[i].value = pid


def build_animal(kind, voxel, fur_disp, budget, bake_size):
    reset_scene()
    parts = {"wolf": wolf_parts, "hare": hare_parts, "bear": bear_parts, "smilodon": smilodon_parts, "mammoth": mammoth_parts,
             "reindeer": reindeer_parts}[kind]()
    fur = animal_fur_material("M_tmp_Fur_" + kind,
                              {"wolf": WOLF_COAT, "hare": HARE_COAT, "bear": BEAR_COAT, "smilodon": SMILODON_COAT, "mammoth": MAMMOTH_COAT,
                               "reindeer": REINDEER_COAT}[kind])
    dark = dark_material("M_tmp_Dark_" + kind)
    ivory = dark_material("M_tmp_Ivory_" + kind, col=(0.36, 0.28, 0.19) if kind == "reindeer" else (0.46, 0.37, 0.24), rough=0.4)
    tex = noise_tex("fur_clumps_" + kind, 'CLOUDS', size=fur_disp[1])
    total_area = 0.0
    built = []
    for pid, (pname, (pivot, caps, darks, *extra)) in enumerate(parts.items()):
        hi = _caps_object(pname + "_hi", caps)
        hi.data.remesh_voxel_size = voxel
        select_only(hi)
        bpy.context.view_layer.objects.active = hi
        bpy.ops.object.voxel_remesh()
        displace(hi, tex, fur_disp[0], coords='OBJECT')
        sm = hi.modifiers.new("smooth", 'CORRECTIVE_SMOOTH')
        sm.iterations = 3
        sm.factor = 0.5
        sm.use_only_smooth = True
        apply_modifiers(hi)
        for m in (fur, dark, ivory):
            hi.data.materials.append(m)
        for idx, extra_caps in ((1, darks), (2, extra[0] if extra else [])):
            if not extra_caps:
                continue
            dk = _caps_object(pname + "_m%d" % idx, extra_caps)
            for m in (fur, dark, ivory):
                dk.data.materials.append(m)
            for p in dk.data.polygons:
                p.material_index = idx
            hi = _join([hi, dk], pname + "_hi")
        shade_smooth(hi)
        _part_id(hi, pid)
        area = sum(p.area for p in hi.data.polygons)
        total_area += area
        built.append((pname, pivot, hi, area))
    lows, highs = [], []
    for pname, pivot, hi, area in built:
        lo = duplicate(hi, pname + "_lo")
        target = max(300.0, budget * area / total_area)
        decimate(lo, min(1.0, target / max(1, tris(hi))))
        lows.append(lo)
        highs.append(hi)
    low = _join(lows, "SM_%s_low" % kind)
    high = _join(highs, "SM_%s_high" % kind)
    shade_smooth(low)
    smart_uv(low, angle=60, island_margin=0.003)
    bake_set(low, high, kind.capitalize(), size=bake_size, ao=True, rough=True, extrusion=fur_disp[0] * 2.5 + 0.003,
             max_ray=fur_disp[0] * 6 + 0.01, ao_strength=0.5, max_smooth=0.2)
    high.hide_set(True)
    high.hide_render = True
    return low, [(n, pv) for n, pv, _, _ in built]


def split_parts(low, names):
    """One object per part, origin at the part's pivot (mesh moved so the pivot is at 0)."""
    out = []
    for pid, (pname, pivot) in enumerate(names):
        ob = duplicate(low, pname)
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        lay = bm.faces.layers.int.get("part")
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[lay] != pid], context='FACES')
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
        bm.to_mesh(ob.data)
        bm.free()
        ob.data.transform(Matrix.Translation(-U2B(pivot)))
        out.append(ob)
    low.hide_set(True)
    low.hide_render = True
    return out


def make_animal(kind):
    if kind == "wolf":
        low, names = build_animal("wolf", 0.0042, (0.01, 0.035), 24000, 2048)
    elif kind == "mammoth":
        low, names = build_animal("mammoth", 0.012, (0.05, 0.12), 32000, 2048)
    elif kind == "reindeer":
        low, names = build_animal("reindeer", 0.007, (0.012, 0.04), 24000, 2048)
    elif kind == "bear":
        low, names = build_animal("bear", 0.0065, (0.03, 0.07), 28000, 2048)
    elif kind == "smilodon":
        low, names = build_animal("smilodon", 0.0055, (0.01, 0.035), 26000, 2048)
    else:
        low, names = build_animal("hare", 0.0028, (0.004, 0.015), 5000, 1024)
    parts = split_parts(low, names)
    path = export_fbx(parts, "Animals/SM_%s.fbx" % kind.capitalize())
    save_blend("SM_" + kind.capitalize())
    return parts, path, sum(tris(p) for p in parts)

