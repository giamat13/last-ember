"""Makes the loading screen's pictures from art that is already in the game (python Tools/make_loading_art.py):
the flame flipbook in fire colours, and the cave paintings with the moment each point is painted.

T_LoadPaint_*: R,G,B = the paint's colour, A = when it is painted (1 first, near 0 last; 0 = no paint).
"""
import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage

ART = 'Assets/_Game/Art/Textures/'
OUT = 'Assets/_Game/Art/Resources/Loading/'


def flames():
    cells, size = 8, 128
    sheet = Image.open(ART + 'Fire/T_Flames_Sheet.png').split()[1].resize((cells * size, cells * size), Image.LANCZOS)
    core = np.asarray(sheet, float) / 255
    soft = np.zeros_like(core)
    for y in range(cells):  # each frame on its own: a blur over the sheet would leak between frames
        for x in range(cells):
            s = np.s_[y * size:(y + 1) * size, x * size:(x + 1) * size]
            soft[s] = ndimage.gaussian_filter(core[s], 3.2, mode='constant')
    up = 1 - (np.arange(cells * size) % size) / size  # 1 = the top of a frame
    heat = np.clip(soft * 1.15 - up[:, None] * 0.45, 0, 1)
    stops = np.array([0, .3, .65, 1])
    ramp = np.array([[150, 22, 2], [255, 92, 10], [255, 178, 48], [255, 240, 190]], float)
    rgb = np.stack([np.interp(heat, stops, ramp[:, i]) for i in range(3)], -1)
    alpha = np.clip(core * 0.75 + soft * 0.5, 0, 1)
    floor = np.clip((np.arange(cells * size) % size) / size * -8 + 7.4, 0, 1)  # no hard line at the foot
    Image.fromarray(np.dstack([rgb, alpha * floor[:, None] * 255]).astype(np.uint8), 'RGBA').save(OUT + 'T_LoadFlames.png')


def painting(name):
    a = np.asarray(Image.open(ART + 'Generated/T_CavePaint_%s.png' % name).convert('RGBA'), float)
    alpha = a[..., 3] / 255
    solid = ndimage.binary_dilation(alpha > 0.12, iterations=3)
    labels, count = ndimage.label(solid, np.ones((3, 3)))
    parts = [(np.where(labels == i)[1].min(), i) for i in range(1, count + 1)]
    when, clock = np.zeros(alpha.shape), 0
    for _, i in sorted(parts):  # line after line from the left, each followed from its left end
        mask = labels == i
        ys, xs = np.where(mask)
        front = np.zeros_like(mask)
        start = xs.argmin()
        front[ys[start], xs[start]] = True
        step = 0
        while front.any() and step < 4000:
            grown = ndimage.binary_dilation(front, np.ones((3, 3)), mask=mask)
            when[grown & (when == 0)] = clock + step + 1
            if (grown == front).all(): break
            front, step = grown, step + 1
        clock += step
    order = np.where(solid, 1 - when / max(1, when.max()) * 0.9, 0)
    rgb = a[..., :3] * alpha[..., None]  # the paint's strength is in the colour: alpha is taken by the time
    Image.fromarray(np.dstack([rgb, order * 255]).astype(np.uint8), 'RGBA').save(OUT + 'T_LoadPaint_%s.png' % name)


if __name__ == '__main__':
    import os
    os.makedirs(OUT, exist_ok=True)
    flames()
    for n in ('Hands', 'Hunters', 'Mammoth', 'Reindeer', 'Signs'): painting(n)
