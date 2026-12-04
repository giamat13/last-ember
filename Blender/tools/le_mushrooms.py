"""Many wild mushrooms of the late Ice Age forests and meadows, each with its own shape and colours, so that
look-alikes (red sickener / fly agaric, white destroying angel / puffball, orange webcap / chanterelle) really
look alike. Same layout as le_agaric.py:
- Plants/SM_Flower_<Kind>.fbx: ground litter (_LOD0.._LOD2) and the cluster (_Bloom_LOD0.._LOD2, hidden once picked).
- Items/SM_Item_Flower_<Kind>.fbx: the biggest one, picked, lying on its side.
One baked texture each, T_Flower_<Kind>_*. Uses _revolve and _litter from le_agaric.py (loaded before this)."""
import bpy, bmesh, math, random
from mathutils import Vector, Matrix


def shroom_mat(name, cols, rough=0.6, pattern=None, pcol=(0.9, 0.88, 0.8), scale=30.0, amount=0.5):
    """Noise-mottled base colour (3 stops) plus an optional pattern:
    flecks (small dark dots), scales (torn patches), bands (concentric zones), streaks (radial fibres), net (a raised mesh)."""
    m, nt, bsdf = node_mat(name)
    v = ocoords(nt)
    n = noise3(nt, v, scale, 3.0)
    col = ramp(nt, n.outputs['Fac'], [(0.3, cols[0]), (0.55, cols[1]), (0.8, cols[2])])
    h = _m(nt, 'MULTIPLY', n.outputs['Fac'], 0.3)
    if pattern in ('flecks', 'scales'):
        big = pattern == 'scales'
        vv = vor3(nt, v, 60.0 if big else 260.0)
        p = mrange(nt, vv.outputs['Distance'], 0.3 if big else 0.18, 0.12 if big else 0.06, smooth=True)
        p = _m(nt, 'MULTIPLY', p, amount)
        col = mixc(nt, p, col, pcol)
        h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', p, 0.6))
    elif pattern == 'bands':
        w = wave(nt, v, 90.0, 'RINGS', 'Z', distortion=2.0, detail=2.0)
        p = _m(nt, 'MULTIPLY', mrange(nt, w.outputs['Fac'], 0.4, 0.8, smooth=True), amount)
        col = mixc(nt, p, col, pcol)
    elif pattern == 'streaks':
        s = noise3(nt, ocoords(nt, (8.0, 8.0, 1.0)), 30.0, 2.0)
        p = _m(nt, 'MULTIPLY', mrange(nt, s.outputs['Fac'], 0.45, 0.65, smooth=True), amount)
        col = mixc(nt, p, col, pcol)
    elif pattern == 'net':
        vv = vor3(nt, v, 140.0, 'DISTANCE_TO_EDGE')
        p = _m(nt, 'MULTIPLY', mrange(nt, vv.outputs['Distance'], 0.06, 0.0, smooth=True), amount)
        col = mixc(nt, p, col, pcol)
        h = _m(nt, 'ADD', h, _m(nt, 'MULTIPLY', p, 0.5))
    finish(nt, bsdf, col, rough, h, 0.5, 0.0008)
    return m


def _cap_profile(kind, R, h, open01, cone):
    """(top, underside) profiles [(r, z)...] for a cap of radius R whose underside meets the stem at height h."""
    if kind == 'dome':
        dome = 0.85 - 0.55 * open01
        rim = h + R * 0.02 - R * 0.15 * (1 - open01)
        top = [(R * 0.95, rim)] + [(R * math.cos(t * math.pi / 2) * (1 + 0.04 * (1 - t)), h + R * dome * math.sin(t * math.pi / 2))
                                   for t in (k / 6 for k in range(1, 6))] + [(0.0, h + R * dome)]
        under = [(0.0, h * 0.97), (R * 0.95, rim)]
    elif kind == 'bun':  # boletes: thick, cushion-shaped, a flat pore layer underneath
        top = [(R * 0.97, h + 0.03 * R), (R * 1.02, h + 0.18 * R), (R * 0.95, h + 0.42 * R), (R * 0.72, h + 0.62 * R),
               (R * 0.38, h + 0.74 * R), (0.0, h + 0.77 * R)]
        under = [(0.0, h - 0.02 * R), (R * 0.6, h - 0.04 * R), (R * 0.97, h + 0.03 * R)]
    elif kind == 'funnel':  # chanterelle, milkcaps: rim up, a dip in the middle, gills running down the stem
        top = [(R, h + 0.16 * R), (R * 0.85, h + 0.22 * R), (R * 0.55, h + 0.14 * R), (R * 0.25, h + 0.06 * R), (0.0, h + 0.04 * R)]
        under = [(0.0, h * 0.7), (R * 0.3, h * 0.8), (R * 0.7, h + 0.02 * R), (R, h + 0.16 * R)]
    elif kind == 'cone':  # liberty cap, webcap: pointed bell
        top = [(R, h - 0.05 * R), (R * 0.9, h + 0.35 * cone * R), (R * 0.65, h + 0.75 * cone * R), (R * 0.35, h + 1.0 * cone * R),
               (R * 0.1, h + 1.12 * cone * R), (0.0, h + 1.15 * cone * R)]
        under = [(0.0, h * 0.97), (R, h - 0.05 * R)]
    elif kind == 'umbo':  # parasol: a wide flat plate with a bump in the middle
        top = [(R, h - 0.03 * R), (R * 0.8, h + 0.07 * R), (R * 0.45, h + 0.15 * R), (R * 0.2, h + 0.22 * R), (R * 0.08, h + 0.28 * R), (0.0, h + 0.29 * R)]
        under = [(0.0, h * 0.98), (R, h - 0.03 * R)]
    elif kind == 'bell':  # shaggy ink cap: a tall cylinder hanging down round the stem
        top = [(R * 0.85, h - 1.6 * R), (R, h - 1.0 * R), (R, h - 0.1 * R), (R * 0.8, h + 0.45 * R), (R * 0.4, h + 0.72 * R), (0.0, h + 0.78 * R)]
        under = [(0.0, h * 0.97), (R * 0.85, h - 1.6 * R)]
    elif kind == 'morel':  # pitted egg-shaped head sitting straight on the stem
        top = [(R * 0.75, h - 0.1 * R), (R * 0.95, h + 0.5 * R), (R * 0.9, h + 1.2 * R), (R * 0.65, h + 1.8 * R), (R * 0.3, h + 2.2 * R), (0.0, h + 2.3 * R)]
        under = [(0.0, h * 0.97), (R * 0.75, h - 0.1 * R)]
    else:
        raise ValueError(kind)
    return top, under


def _shroom(bm, at, sp, size, age, tilt, rnd, seg=16):
    """One mushroom of species sp, size times its full size, age 0 (button) .. 1 (fully open).
    Materials: 0 cap, 1 stem, 2 underside, 4 wart/volva (white)."""
    R, H = sp['cap'] * size, sp['height'] * size
    if sp['shape'] == 'ball':  # puffball: no stem, a pear-shaped ball
        prof = [(0.0, 0.0), (R * 0.45, 0.0), (R * 0.82, R * 0.25), (R, R * 0.62), (R * 0.92, R * 1.0), (R * 0.6, R * 1.25), (0.0, R * 1.32)]
        _revolve(bm, prof, seg, 0, at, tilt, wob=0.04, rnd=rnd)
        return
    sr = R * sp.get('stem', 0.22)
    b, mid, flare = sp.get('bulb', 1.5), sp.get('mid', 1.05), sp.get('flare', 1.0)
    stem = [(0.0, 0.0), (sr * b, 0.004), (sr * b, H * 0.12), (sr * mid, H * 0.35), (sr * flare, H * 0.95), (0.0, H * 0.96)]
    _revolve(bm, stem, max(6, seg // 2), 1, at, tilt)
    if sp.get('volva'):
        _revolve(bm, [(sr * b * 1.05, 0.0), (sr * b * 1.35, H * 0.05), (sr * b * 1.25, H * 0.13), (sr * b * 1.02, H * 0.09)],
                 max(6, seg // 2), 4, at, tilt, wob=0.08, rnd=rnd)
    if sp.get('skirt') and age > 0.3:
        _revolve(bm, [(sr * 1.02, H * 0.85), (sr * 1.9, H * 0.78), (sr * 2.0, H * 0.72), (sr * 1.02, H * 0.8)], max(6, seg // 2), 4, at, tilt)
    top, under = _cap_profile(sp['shape'], R, H, age, sp.get('cone', 1.0))
    _revolve(bm, under, seg, 2, at, tilt)
    _revolve(bm, top, seg, 0, at, tilt, wob=sp.get('wob', 0.03), rnd=rnd)
    if sp.get('warts'):  # white flecks of veil on the cap (panther, blusher)
        rot = Vector((0, 0, 1)).rotation_difference(tilt.normalized()).to_matrix()
        dome = 0.85 - 0.55 * age
        for _ in range(int(8 + 10 * R / 0.06)):
            a, t = rnd.uniform(0, 2 * math.pi), math.sqrt(rnd.uniform(0.05, 0.85))
            ang = (1 - t) * math.pi / 2
            p = Vector((math.cos(a) * R * math.cos(ang), math.sin(a) * R * math.cos(ang), H + R * dome * math.sin(ang)))
            nrm = Vector((math.cos(a) * math.cos(ang), math.sin(a) * math.cos(ang), math.sin(ang) / max(dome, 0.2))).normalized()
            w = R * rnd.uniform(0.04, 0.07)
            _revolve(bm, [(0.0, -w * 0.2), (w, 0.0), (w * 0.6, w * 0.35), (0.0, w * 0.45)], 5, 4, at + rot @ p, rot @ nrm)


# kind: shape, sizes (m), colours (cap 3 stops, stem 3 stops, underside 3 stops), patterns, cluster layout
SPECIES = {
    "Porcini": dict(shape='bun', cap=0.07, height=0.09, stem=0.5, bulb=1.5, mid=1.35, flare=0.85,
                    capc=[(0.3, 0.17, 0.08), (0.42, 0.26, 0.12), (0.5, 0.33, 0.17)], rough=0.55,
                    stemc=[(0.72, 0.66, 0.5), (0.8, 0.75, 0.6), (0.85, 0.8, 0.66)], stemp='net', stempc=(0.92, 0.9, 0.82),
                    underc=[(0.78, 0.74, 0.5), (0.82, 0.78, 0.52), (0.86, 0.82, 0.58)]),
    "BirchBolete": dict(shape='bun', cap=0.05, height=0.12, stem=0.32, bulb=1.25, mid=1.1, flare=0.9,
                        capc=[(0.32, 0.24, 0.16), (0.4, 0.31, 0.21), (0.46, 0.37, 0.26)], rough=0.6,
                        stemc=[(0.75, 0.73, 0.68), (0.82, 0.8, 0.76), (0.86, 0.84, 0.8)], stemp='flecks', stempc=(0.1, 0.09, 0.08), stempa=0.9,
                        underc=[(0.7, 0.67, 0.6), (0.76, 0.73, 0.66), (0.8, 0.77, 0.7)]),
    "Chanterelle": dict(shape='funnel', cap=0.035, height=0.045, stem=0.35, bulb=0.9, mid=1.0, flare=1.7, wob=0.09,
                        capc=[(0.8, 0.5, 0.06), (0.88, 0.6, 0.1), (0.92, 0.68, 0.18)], rough=0.6,
                        stemc=[(0.82, 0.55, 0.1), (0.88, 0.62, 0.15), (0.9, 0.68, 0.2)],
                        underc=[(0.85, 0.57, 0.1), (0.9, 0.64, 0.16), (0.92, 0.7, 0.22)]),
    "Hedgehog": dict(shape='dome', cap=0.05, height=0.05, stem=0.35, bulb=1.2, wob=0.08,
                     capc=[(0.72, 0.52, 0.32), (0.8, 0.6, 0.4), (0.86, 0.68, 0.48)], rough=0.75,
                     stemc=[(0.82, 0.74, 0.62), (0.87, 0.8, 0.68), (0.9, 0.84, 0.74)],
                     underc=[(0.86, 0.72, 0.52), (0.9, 0.78, 0.58), (0.93, 0.82, 0.64)], underp='flecks', underpc=(0.7, 0.55, 0.36)),
    "SaffronMilkcap": dict(shape='funnel', cap=0.05, height=0.05, stem=0.3, bulb=0.95, flare=1.3, wob=0.05,
                           capc=[(0.75, 0.38, 0.12), (0.82, 0.45, 0.15), (0.86, 0.52, 0.2)], rough=0.5,
                           capp='bands', cappc=(0.55, 0.22, 0.06), cappa=0.6,
                           stemc=[(0.8, 0.45, 0.18), (0.85, 0.52, 0.22), (0.88, 0.58, 0.28)], stemp='flecks', stempc=(0.6, 0.25, 0.08), stempa=0.6,
                           underc=[(0.85, 0.48, 0.16), (0.88, 0.55, 0.2), (0.9, 0.6, 0.25)]),
    "Parasol": dict(shape='umbo', cap=0.11, height=0.22, stem=0.08, bulb=2.4, mid=1.0, skirt=True, wob=0.04,
                    capc=[(0.8, 0.74, 0.62), (0.85, 0.8, 0.7), (0.88, 0.84, 0.75)], rough=0.8,
                    capp='scales', cappc=(0.42, 0.3, 0.2), cappa=0.9,
                    stemc=[(0.7, 0.62, 0.5), (0.78, 0.7, 0.58), (0.84, 0.78, 0.66)], stemp='bands', stempc=(0.4, 0.3, 0.2), stempa=0.6,
                    underc=[(0.9, 0.87, 0.8), (0.92, 0.9, 0.84), (0.95, 0.93, 0.88)]),
    "Puffball": dict(shape='ball', cap=0.07, height=0.0, wob=0.05,
                     capc=[(0.84, 0.82, 0.75), (0.9, 0.88, 0.82), (0.94, 0.92, 0.87)], rough=0.85,
                     capp='flecks', cappc=(0.7, 0.66, 0.56), cappa=0.4,
                     stemc=[(0.8, 0.8, 0.8)] * 3, underc=[(0.8, 0.8, 0.8)] * 3),
    "Sickener": dict(shape='dome', cap=0.045, height=0.06, stem=0.28, bulb=1.1, mid=1.05,
                     capc=[(0.62, 0.03, 0.04), (0.76, 0.06, 0.06), (0.84, 0.14, 0.1)], rough=0.3,
                     stemc=[(0.88, 0.87, 0.84), (0.92, 0.91, 0.88), (0.95, 0.94, 0.92)],
                     underc=[(0.9, 0.88, 0.82), (0.93, 0.91, 0.86), (0.95, 0.93, 0.89)]),
    "WoollyMilkcap": dict(shape='funnel', cap=0.045, height=0.045, stem=0.3, bulb=0.95, flare=1.3, wob=0.06,
                          capc=[(0.82, 0.55, 0.48), (0.87, 0.62, 0.55), (0.9, 0.7, 0.62)], rough=0.85,
                          capp='bands', cappc=(0.72, 0.38, 0.32), cappa=0.5,
                          stemc=[(0.86, 0.72, 0.66), (0.9, 0.78, 0.72), (0.92, 0.82, 0.76)],
                          underc=[(0.9, 0.78, 0.7), (0.92, 0.82, 0.74), (0.94, 0.85, 0.78)]),
    "DeathCap": dict(shape='dome', cap=0.055, height=0.1, stem=0.24, bulb=1.6, skirt=True, volva=True,
                     capc=[(0.48, 0.5, 0.3), (0.56, 0.58, 0.36), (0.64, 0.64, 0.42)], rough=0.4,
                     capp='streaks', cappc=(0.38, 0.4, 0.22), cappa=0.5,
                     stemc=[(0.86, 0.87, 0.82), (0.9, 0.91, 0.86), (0.93, 0.94, 0.9)],
                     underc=[(0.9, 0.9, 0.86), (0.93, 0.93, 0.9), (0.95, 0.95, 0.92)]),
    "DestroyingAngel": dict(shape='dome', cap=0.045, height=0.11, stem=0.22, bulb=1.6, skirt=True, volva=True,
                            capc=[(0.88, 0.88, 0.85), (0.93, 0.93, 0.9), (0.96, 0.96, 0.94)], rough=0.35,
                            stemc=[(0.88, 0.88, 0.85), (0.92, 0.92, 0.9), (0.95, 0.95, 0.93)], stemp='streaks', stempc=(0.8, 0.8, 0.76), stempa=0.4,
                            underc=[(0.92, 0.92, 0.9), (0.94, 0.94, 0.92), (0.96, 0.96, 0.94)]),
    "DeadlyWebcap": dict(shape='cone', cap=0.035, height=0.08, stem=0.3, bulb=1.2, cone=0.75, wob=0.05,
                         capc=[(0.5, 0.25, 0.08), (0.6, 0.32, 0.1), (0.68, 0.4, 0.14)], rough=0.7,
                         capp='streaks', cappc=(0.42, 0.2, 0.06), cappa=0.5,
                         stemc=[(0.72, 0.55, 0.3), (0.78, 0.6, 0.35), (0.82, 0.66, 0.4)], stemp='bands', stempc=(0.6, 0.28, 0.1), stempa=0.5,
                         underc=[(0.5, 0.28, 0.12), (0.56, 0.32, 0.14), (0.62, 0.36, 0.16)]),
    "LibertyCap": dict(shape='cone', cap=0.009, height=0.07, stem=0.18, bulb=1.0, mid=1.0, cone=1.6, wob=0.02,
                       capc=[(0.52, 0.42, 0.26), (0.6, 0.5, 0.32), (0.68, 0.58, 0.4)], rough=0.4,
                       stemc=[(0.72, 0.66, 0.54), (0.78, 0.72, 0.6), (0.82, 0.77, 0.66)],
                       underc=[(0.35, 0.28, 0.22), (0.4, 0.32, 0.26), (0.45, 0.36, 0.3)], count=7, spread=0.07),
    "FieldMushroom": dict(shape='dome', cap=0.045, height=0.05, stem=0.3, bulb=1.0, skirt=True,
                          capc=[(0.86, 0.84, 0.8), (0.9, 0.88, 0.84), (0.93, 0.91, 0.88)], rough=0.6,
                          stemc=[(0.86, 0.85, 0.82), (0.9, 0.89, 0.86), (0.93, 0.92, 0.9)],
                          underc=[(0.55, 0.35, 0.3), (0.62, 0.4, 0.36), (0.7, 0.48, 0.42)]),
    "YellowStainer": dict(shape='dome', cap=0.05, height=0.07, stem=0.3, bulb=1.5, skirt=True,
                          capc=[(0.84, 0.82, 0.74), (0.9, 0.88, 0.8), (0.93, 0.9, 0.82)], rough=0.6,
                          capp='streaks', cappc=(0.86, 0.78, 0.4), cappa=0.5,
                          stemc=[(0.86, 0.85, 0.8), (0.9, 0.89, 0.85), (0.92, 0.88, 0.7)],
                          underc=[(0.55, 0.48, 0.46), (0.6, 0.52, 0.5), (0.66, 0.58, 0.55)]),
    "ShaggyInkCap": dict(shape='bell', cap=0.025, height=0.16, stem=0.4, bulb=1.2, wob=0.04,
                         capc=[(0.86, 0.85, 0.82), (0.9, 0.89, 0.86), (0.94, 0.93, 0.9)], rough=0.85,
                         capp='scales', cappc=(0.55, 0.45, 0.35), cappa=0.7,
                         stemc=[(0.88, 0.87, 0.84), (0.92, 0.91, 0.88), (0.95, 0.94, 0.92)],
                         underc=[(0.2, 0.18, 0.18), (0.3, 0.28, 0.27), (0.4, 0.38, 0.36)]),
    "Morel": dict(shape='morel', cap=0.022, height=0.04, stem=0.75, bulb=1.2, wob=0.06,
                  capc=[(0.42, 0.34, 0.22), (0.5, 0.4, 0.27), (0.58, 0.48, 0.32)], rough=0.85,
                  capp='net', cappc=(0.15, 0.11, 0.07), cappa=0.9,
                  stemc=[(0.82, 0.76, 0.62), (0.86, 0.8, 0.68), (0.9, 0.85, 0.74)],
                  underc=[(0.8, 0.75, 0.62)] * 3),
    "OrangeBirchBolete": dict(shape='bun', cap=0.06, height=0.13, stem=0.3, bulb=1.25, mid=1.1, flare=0.9,
                              capc=[(0.72, 0.32, 0.08), (0.8, 0.4, 0.12), (0.86, 0.48, 0.16)], rough=0.6,
                              stemc=[(0.78, 0.76, 0.72), (0.84, 0.82, 0.78), (0.88, 0.86, 0.82)], stemp='flecks', stempc=(0.08, 0.07, 0.06), stempa=0.9,
                              underc=[(0.72, 0.68, 0.6), (0.76, 0.72, 0.64), (0.8, 0.76, 0.68)]),
    "SlipperyJack": dict(shape='bun', cap=0.055, height=0.06, stem=0.3, bulb=1.0, skirt=True,
                         capc=[(0.3, 0.2, 0.1), (0.38, 0.26, 0.13), (0.45, 0.32, 0.17)], rough=0.15,
                         stemc=[(0.82, 0.76, 0.5), (0.86, 0.8, 0.56), (0.88, 0.84, 0.62)], stemp='flecks', stempc=(0.5, 0.4, 0.2), stempa=0.5,
                         underc=[(0.8, 0.72, 0.3), (0.84, 0.76, 0.34), (0.88, 0.8, 0.4)]),
    "WoodBlewit": dict(shape='dome', cap=0.05, height=0.06, stem=0.32, bulb=1.4, wob=0.06,
                       capc=[(0.45, 0.35, 0.5), (0.52, 0.42, 0.56), (0.6, 0.5, 0.6)], rough=0.45,
                       stemc=[(0.58, 0.48, 0.66), (0.64, 0.54, 0.7), (0.7, 0.6, 0.74)], stemp='streaks', stempc=(0.8, 0.75, 0.82), stempa=0.4,
                       underc=[(0.6, 0.5, 0.68), (0.66, 0.56, 0.72), (0.72, 0.62, 0.76)]),
    "BitterBolete": dict(shape='bun', cap=0.065, height=0.09, stem=0.45, bulb=1.4, mid=1.3, flare=0.85,
                         capc=[(0.42, 0.3, 0.18), (0.5, 0.37, 0.23), (0.56, 0.43, 0.28)], rough=0.6,
                         stemc=[(0.66, 0.56, 0.42), (0.72, 0.62, 0.48), (0.76, 0.68, 0.54)], stemp='net', stempc=(0.35, 0.25, 0.15), stempa=0.8,
                         underc=[(0.8, 0.66, 0.64), (0.84, 0.7, 0.68), (0.87, 0.74, 0.72)]),
    "DevilsBolete": dict(shape='bun', cap=0.08, height=0.08, stem=0.55, bulb=1.6, mid=1.45, flare=0.8,
                         capc=[(0.72, 0.72, 0.66), (0.78, 0.78, 0.72), (0.83, 0.82, 0.77)], rough=0.6,
                         stemc=[(0.75, 0.2, 0.12), (0.82, 0.3, 0.16), (0.86, 0.55, 0.2)], stemp='net', stempc=(0.6, 0.06, 0.05), stempa=0.9,
                         underc=[(0.65, 0.08, 0.05), (0.75, 0.14, 0.08), (0.82, 0.22, 0.1)]),
    "PantherCap": dict(shape='dome', cap=0.05, height=0.09, stem=0.24, bulb=1.6, skirt=True, volva=True, warts=True,
                       capc=[(0.3, 0.2, 0.12), (0.38, 0.26, 0.16), (0.46, 0.33, 0.2)], rough=0.4,
                       stemc=[(0.88, 0.87, 0.84), (0.92, 0.91, 0.88), (0.95, 0.94, 0.92)],
                       underc=[(0.9, 0.9, 0.86), (0.93, 0.93, 0.9), (0.95, 0.95, 0.92)]),
    "Blusher": dict(shape='dome', cap=0.06, height=0.1, stem=0.26, bulb=1.6, skirt=True, warts=True,
                    capc=[(0.5, 0.34, 0.28), (0.6, 0.42, 0.34), (0.68, 0.5, 0.42)], rough=0.5,
                    stemc=[(0.8, 0.68, 0.64), (0.86, 0.75, 0.7), (0.9, 0.8, 0.76)],
                    underc=[(0.9, 0.88, 0.84), (0.93, 0.91, 0.87), (0.95, 0.93, 0.9)]),
    "HoneyFungus": dict(shape='dome', cap=0.035, height=0.08, stem=0.22, bulb=1.0, skirt=True, count=9, spread=0.09,
                        capc=[(0.62, 0.45, 0.18), (0.7, 0.52, 0.22), (0.78, 0.6, 0.28)], rough=0.5,
                        capp='flecks', cappc=(0.35, 0.25, 0.12), cappa=0.5,
                        stemc=[(0.7, 0.6, 0.42), (0.76, 0.66, 0.48), (0.82, 0.74, 0.56)],
                        underc=[(0.86, 0.8, 0.66), (0.9, 0.84, 0.7), (0.92, 0.87, 0.74)]),
    "SulphurTuft": dict(shape='dome', cap=0.025, height=0.06, stem=0.2, bulb=1.0, count=11, spread=0.07,
                        capc=[(0.8, 0.72, 0.15), (0.86, 0.78, 0.2), (0.75, 0.5, 0.12)], rough=0.45,
                        stemc=[(0.82, 0.76, 0.3), (0.86, 0.8, 0.36), (0.88, 0.82, 0.4)],
                        underc=[(0.45, 0.5, 0.2), (0.52, 0.56, 0.24), (0.6, 0.6, 0.28)]),
    "FuneralBell": dict(shape='dome', cap=0.02, height=0.05, stem=0.22, bulb=1.0, skirt=True, count=7, spread=0.06,
                        capc=[(0.45, 0.28, 0.1), (0.55, 0.35, 0.14), (0.65, 0.45, 0.2)], rough=0.35,
                        stemc=[(0.5, 0.36, 0.22), (0.58, 0.44, 0.28), (0.66, 0.52, 0.34)], stemp='streaks', stempc=(0.82, 0.78, 0.7), stempa=0.4,
                        underc=[(0.55, 0.38, 0.2), (0.6, 0.42, 0.24), (0.66, 0.48, 0.28)]),
    "AmethystDeceiver": dict(shape='dome', cap=0.018, height=0.05, stem=0.22, bulb=1.0, count=5, spread=0.07, wob=0.06,
                             capc=[(0.38, 0.18, 0.5), (0.45, 0.22, 0.58), (0.52, 0.28, 0.64)], rough=0.6,
                             stemc=[(0.42, 0.22, 0.52), (0.48, 0.26, 0.58), (0.54, 0.32, 0.62)], stemp='streaks', stempc=(0.7, 0.6, 0.75), stempa=0.4,
                             underc=[(0.45, 0.22, 0.56), (0.5, 0.26, 0.6), (0.55, 0.3, 0.64)]),
    "FoolsFunnel": dict(shape='funnel', cap=0.03, height=0.035, stem=0.3, bulb=1.0, flare=1.3, count=5, spread=0.08,
                        capc=[(0.82, 0.8, 0.76), (0.87, 0.85, 0.82), (0.9, 0.88, 0.85)], rough=0.6,
                        stemc=[(0.84, 0.82, 0.78), (0.88, 0.86, 0.82), (0.9, 0.88, 0.85)],
                        underc=[(0.88, 0.85, 0.8), (0.9, 0.88, 0.83), (0.92, 0.9, 0.86)]),
    "BrownRollrim": dict(shape='funnel', cap=0.06, height=0.06, stem=0.28, bulb=1.0, flare=1.4, wob=0.05,
                         capc=[(0.4, 0.28, 0.16), (0.48, 0.35, 0.2), (0.55, 0.42, 0.25)], rough=0.4,
                         stemc=[(0.5, 0.4, 0.28), (0.56, 0.45, 0.32), (0.6, 0.5, 0.36)],
                         underc=[(0.6, 0.48, 0.3), (0.66, 0.54, 0.34), (0.72, 0.6, 0.4)]),
    "CharcoalBurner": dict(shape='dome', cap=0.06, height=0.07, stem=0.3, bulb=1.1,
                           capc=[(0.36, 0.32, 0.42), (0.42, 0.42, 0.38), (0.5, 0.46, 0.5)], rough=0.4,
                           capp='bands', cappc=(0.35, 0.42, 0.3), cappa=0.4,
                           stemc=[(0.88, 0.87, 0.84), (0.92, 0.91, 0.88), (0.95, 0.94, 0.92)],
                           underc=[(0.9, 0.88, 0.84), (0.93, 0.91, 0.87), (0.95, 0.93, 0.9)]),
}


def build_mushroom(kind, seed=0):
    sp = SPECIES[kind]
    rnd = random.Random(sum(map(ord, kind)) * 31 + seed)
    mats = [shroom_mat("SRC_%s_Cap" % kind, sp['capc'], sp['rough'], sp.get('capp'), sp.get('cappc', (0.9, 0.9, 0.85)), amount=sp.get('cappa', 0.5)),
            shroom_mat("SRC_%s_Stem" % kind, sp['stemc'], 0.7, sp.get('stemp'), sp.get('stempc', (0.9, 0.9, 0.85)), amount=sp.get('stempa', 0.5)),
            shroom_mat("SRC_%s_Under" % kind, sp['underc'], 0.8, sp.get('underp'), sp.get('underpc', (0.9, 0.9, 0.85)), scale=60.0),
            litter_material("SRC_Litter"),
            shroom_mat("SRC_%s_White" % kind, [(0.84, 0.83, 0.78), (0.9, 0.89, 0.85), (0.93, 0.92, 0.89)], 0.7)]
    bm = bmesh.new()
    part = bm.faces.layers.int.new("part")  # 1 = litter, 2 = the big one (the bake leaves one material)
    count, spread = sp.get('count', 3), sp.get('spread', sp['cap'] * 2.6)
    for k in range(count):
        if k == 0:
            at, size, age = Vector((0, 0, 0)), 1.0, 0.9
        else:
            a = rnd.uniform(0, 2 * math.pi)
            at = Vector((math.cos(a), math.sin(a), 0)) * spread * rnd.uniform(0.6, 1.0)
            size, age = rnd.uniform(0.45, 0.8), rnd.uniform(0.0, 0.6)
        tilt = Vector((rnd.uniform(-0.1, 0.1), rnd.uniform(-0.1, 0.1), 1))
        n0 = len(bm.faces)
        _shroom(bm, at, sp, size, age, tilt, rnd)
        if k == 0:
            bm.faces.ensure_lookup_table()
            for i in range(n0, len(bm.faces)):
                bm.faces[i][part] = 2
    n0 = len(bm.faces)
    _litter(bm, rnd, R=max(0.12, spread * 1.6))
    bm.faces.ensure_lookup_table()
    for i in range(n0, len(bm.faces)):
        bm.faces[i][part] = 1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    src = "SM_%s_Bake" % kind
    _clear(src)
    ob = mesh_object(src, bm, collection("Props"))
    for m in mats:
        ob.data.materials.append(m)
    shade_smooth(ob)
    _bake_item("Flower_" + kind, ob, 512, max_smooth=0.4, ao_strength=0.5)
    baked = ob.data.materials[0]
    coll = collection("Props")
    objs = []
    for lod, ratio in enumerate((1.0, 0.45, 0.2)):
        for suffix, litter in (("", True), ("_Bloom", False)):
            name = "SM_Flower_%s%s_LOD%d" % (kind, suffix, lod)
            _clear(name)
            me = ob.data.copy()
            o = bpy.data.objects.new(name, me)
            coll.objects.link(o)
            b2 = bmesh.new(); b2.from_mesh(me)
            lay = b2.faces.layers.int["part"]
            bmesh.ops.delete(b2, geom=[f for f in b2.faces if (f[lay] == 1) != litter], context='FACES')
            b2.to_mesh(me); b2.free()
            me.materials.clear(); me.materials.append(baked)
            if ratio < 1.0 and suffix == "_Bloom":
                decimate(o, ratio)
            objs.append(o)
    export_fbx(objs, "Plants/SM_Flower_%s.fbx" % kind)
    item = "SM_Item_Flower_" + kind
    _clear(item)
    me = ob.data.copy()
    it = bpy.data.objects.new(item, me)
    collection("Items").objects.link(it)
    b3 = bmesh.new(); b3.from_mesh(me)
    lay = b3.faces.layers.int["part"]
    bmesh.ops.delete(b3, geom=[f for f in b3.faces if f[lay] != 2], context='FACES')
    if sp['shape'] != 'ball':
        bmesh.ops.rotate(b3, verts=b3.verts, cent=Vector((0, 0, 0)), matrix=Matrix.Rotation(math.radians(80), 3, 'X'))
    zmin = min(v.co.z for v in b3.verts)
    for v in b3.verts:
        v.co.z -= zmin
    b3.to_mesh(me); b3.free()
    me.materials.clear(); me.materials.append(baked)
    export_fbx([it], "Items/%s.fbx" % item)
    ob.hide_set(True); ob.hide_render = True
    return {o.name: tris(o) for o in objs[:2] + [it]}


print("le_mushrooms loaded")
