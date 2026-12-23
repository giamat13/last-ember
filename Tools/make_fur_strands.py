"""Paints Assets/_Game/Art/Textures/Models/T_Fur_Strands_BaseColor.png + _Normal.png: 8 locks of hair side by side (root at the
bottom), every hair drawn on its own, clumped at the tips. Used on cut-out cards (cuffs, fur edges). python -I Tools/make_fur_strands.py"""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
import os
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets/_Game/Art/Textures/Models")
N, SS, LOCKS = 1024, 3, 8
rnd = np.random.RandomState(5)
W = N * SS
img = Image.new("RGBA", (W, W), (0, 0, 0, 0)); nor = Image.new("RGB", (W, W), (128, 128, 255))
d, dn = ImageDraw.Draw(img), ImageDraw.Draw(nor)
cell = W / LOCKS
root, mid, tip = np.array((168, 146, 116.)), np.array((118, 95, 72.)), np.array((38, 30, 25.))
for k in range(LOCKS):
    c = (k + .5) * cell; tone = rnd.uniform(.82, 1.12)
    clumps = [(c + rnd.uniform(-.26, .26) * cell, rnd.uniform(.72, .97)) for _ in range(5)]
    n = 300
    for i in range(n):
        depth = i / n                                   # later hairs lie on top: brighter
        x0 = c + rnd.uniform(-.40, .40) * cell
        cx, ch = clumps[np.argmin([abs(x0 - a) + rnd.uniform(0, .12) * cell for a, _ in clumps])]
        guard = rnd.rand() < .22                          # long dark guard hairs, short pale wool
        L = ch * (rnd.uniform(.85, 1.0) if guard else rnd.uniform(.45, .82)) * W
        x1 = cx + (x0 - cx) * rnd.uniform(.1, .5) + rnd.normal(0, .03) * cell
        bow = rnd.normal(0, .05) * cell; t = np.linspace(0, 1, 26)
        xs = np.clip(x0 + (x1 - x0) * t ** 1.5 + bow * np.sin(t * 3.1), c - .47 * cell, c + .47 * cell); ys = W - t * L
        sh = tone * (.42 + .62 * depth) * rnd.uniform(.85, 1.15); wd = rnd.uniform(1.6, 2.8) * SS
        side = rnd.uniform(-1, 1)
        for a in range(25):
            u = t[a] * (L / W) / ch; q = min(1, u * (1.15 if guard else .8))
            col = root + (mid - root) * q * 2 if q < .5 else mid + (tip - mid) * (q * 2 - 1)
            col = np.clip(col * sh * (.55 + .45 * min(1, t[a] * 4)), 0, 255).astype(int)
            w = max(1, int(round(wd * (1 - t[a] ** 3 * .75))))
            seg = [(xs[a], ys[a]), (xs[a + 1], ys[a + 1])]
            d.line(seg, fill=(*col, 255), width=w); dn.line(seg, fill=(int(128 + 50 * side), 128, 235), width=w)
img = img.resize((N, N), Image.LANCZOS); a = np.array(img).astype(float)
# colour spreads under the clear parts, so far away the edges do not turn black
rgb = np.array(img.convert("RGB")).astype(float); al = a[..., 3:] / 255; acc = rgb * al; w = al.copy()
for r in (2, 6, 18, 50):
    b = np.stack([np.array(Image.fromarray(np.clip(acc[..., i], 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(float(r)))) for i in range(3)], -1).astype(float)
    bw = np.array(Image.fromarray((w[..., 0] * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(float(r)))).astype(float)[..., None] / 255
    fill = b / np.maximum(bw, 1e-3); hole = (w < .5) & (bw > .02)
    acc = np.where(hole, fill, acc); w = np.where(hole, 1, w)
out = np.dstack([np.where(al > .5, rgb, np.clip(acc, 0, 255)), a[..., 3]]).astype(np.uint8)
Image.fromarray(out, "RGBA").save(os.path.join(OUT, "T_Fur_Strands_BaseColor.png"))
# the same locks without a colour of their own (mean 50% linear light): animals tint them through the points of the mesh
g = (out[..., :3] / 255.) ** 2.2 @ np.array((.3, .6, .1)); al = out[..., 3] / 255.; k = np.ones(49) / 49; blur = lambda x: np.apply_along_axis(np.convolve, 1, np.apply_along_axis(np.convolve, 0, x, k, 'same'), k, 'same')
local = blur(g * al) / np.maximum(blur(al), 1e-3); up = 1 - np.arange(N)[:, None] / N                       # up: 0 root, 1 tip
g = np.clip(.5 * (g / np.maximum(local, 1e-3)) ** .75 * (1.04 - .3 * up), .08, 1) ** (1 / 2.2) * 255                    # as bright all along: the lock melts into the coat below it
start = np.repeat(rnd.uniform(0, .20, N // 3 + 1), 3)[:N][None]; al = al * np.clip((up - start) * 40, 0, 1)                # hairs begin at different heights, no straight edge
Image.fromarray(np.dstack([g, g, g, al * 255]).astype(np.uint8), "RGBA").save(os.path.join(OUT, "T_Fur_Cards_BaseColor.png"))
nor.resize((N, N), Image.LANCZOS).save(os.path.join(OUT, "T_Fur_Strands_Normal.png"))
nor.resize((N, N), Image.LANCZOS).save(os.path.join(OUT, "T_Fur_Cards_Normal.png"))
assert .2 < (a[..., 3] > 128).mean() < .9
