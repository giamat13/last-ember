"""Bark for the trees out of scans (CC0): Poly Haven pine_bark, sakura_bark, bark_willow and the bark of fir_tree_01.

python -I Tools/make_bark_textures.py <folder with textures> <folder with models> Assets/_Game/Art/Textures/Trees
Colour: colour with a part of the occlusion baked in. Shape: normal x, normal y (OpenGL), light that gets in.
Everything stays tileable. No birch scan is free, so birch is made of parts: the stripes of cherry bark turned to
black on white, and cracked black scars from the pine.
"""
import sys
import numpy as np
from PIL import Image, ImageFilter

SIZE = 1024
textures, models, target = sys.argv[1:4]


def load(path, mode="RGB"):
    return np.asarray(Image.open(path).convert(mode).resize((SIZE, SIZE), Image.LANCZOS), np.float32) / 255.0


def grey(c):
    return (c * (0.2126, 0.7152, 0.0722)).sum(-1)


def blur(a, r):
    """Tileable blur of one channel."""
    im = Image.fromarray(np.tile(np.clip(a, 0, 1) * 255, (3, 3)).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))
    return np.asarray(im, np.float32)[SIZE:2 * SIZE, SIZE:2 * SIZE] / 255.0


def smooth(lo, hi, x):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def save(name, colour, normal, light):
    shape = np.dstack((normal[..., :2], light))
    for kind, a in (("Color", np.clip(colour, 0, 0.9) ** (1 / 2.2)), ("Shape", shape)):
        Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(f"{target}/T_Bark_{name}_{kind}.jpg", quality=93, subsampling=0)
    print(name, "mean linear", np.round(colour.mean((0, 1)), 3).tolist())


# pine: old bark near the ground is grey brown, only the cracks stay reddish (the game tints it orange higher up)
c = load(f"{textures}/pine_bark/c.jpg") ** 2.2
ao, pine_n = load(f"{textures}/pine_bark/a.jpg", "L"), load(f"{textures}/pine_bark/n.jpg")
g = grey(c)[..., None]
pine = (g + (c - g) * 0.45) * 1.35 * (0.45 + 0.55 * ao[..., None])
save("Pine", pine, pine_n, ao)

# spruce: the scan is dark and purple; real bark is grey brown. The big stains would show as a pattern: taken out
n = load(f"{models}/fir_tree_01/textures/fir_tree_01_bark_nor_gl_1k.png")
c = load(f"{models}/fir_tree_01/textures/fir_tree_01_bark_diff_1k.png") ** 2.2
h = load(f"{models}/fir_tree_01/textures/fir_tree_01_bark_disp_1k.png", "L")
g = grey(c)
light = np.clip(0.5 + (h - blur(h, 14)) * 5.0, 0, 1)
even = g / (blur(g / g.max(), 60) * g.max() + 1e-3)
tint = c / (g[..., None] + 1e-3)
tint = 1 + (tint - tint.mean((0, 1))) * 0.7
spruce = np.array((0.150, 0.122, 0.100)) * np.clip(tint, 0.6, 1.5) * (even * (0.55 + 0.7 * light))[..., None]
save("Spruce", spruce, 0.5 + (n - 0.5) * 1.5, 0.35 + 0.65 * light)

# willow: deep crossing cracks, grey brown
c = load(f"{textures}/bark_willow/c.jpg") ** 2.2
ao = load(f"{textures}/bark_willow/a.jpg", "L")
g = grey(c)[..., None]
willow = (g + (c - g) * 0.6) * (0.45 + 0.55 * ao[..., None])
save("Willow", willow * 0.14 / grey(willow).mean(), load(f"{textures}/bark_willow/n.jpg"), ao)
ao = load(f"{textures}/pine_bark/a.jpg", "L")

# birch
rng = np.random.default_rng(4)
yy, xx = np.mgrid[0:SIZE, 0:SIZE] / SIZE


def noise(cells, octaves=4):
    """Tileable noise, 0..1."""
    total, amp = np.zeros((SIZE, SIZE), np.float32), 1.0
    for o in range(octaves):
        k = cells * 2 ** o
        small = np.tile(rng.random((k, k), np.float32), (3, 3))
        big = np.asarray(Image.fromarray(small).resize((3 * SIZE, 3 * SIZE), Image.BICUBIC))[SIZE:2 * SIZE, SIZE:2 * SIZE]
        total, amp = total + big * amp, amp * 0.5
    return (total - total.min()) / (total.max() - total.min())


def marks(count, wide, thick, wobble):
    """Flat marks across the trunk with pointed ends; wobble breaks up the outline."""
    out = np.zeros((SIZE, SIZE), np.float32)
    for _ in range(count):
        y, x, w = rng.random(), rng.random(), rng.uniform(*wide)
        t = w * rng.uniform(*thick)
        dx = ((xx - x + 0.5) % 1 - 0.5) / w
        dy = ((yy - y + 0.5) % 1 - 0.5) / t
        out = np.maximum(out, 1 - np.abs(dx) ** 1.4 - np.abs(dy) + wobble * (1 - np.abs(dx)).clip(0, 1))
    return out


s = grey(load(f"{textures}/sakura_bark/c.jpg"))
fine = np.clip((s - blur(s, 5)) * 7.0, 0, 1) * smooth(0.35, 0.75, noise(3))          # hair-thin stripes, here and there
rough = grey(pine) / grey(pine).max()
break_up = (noise(24, 5) - 0.5) * 2.2 + (rough - 0.3) * 0.8
stripe = smooth(0.25, 0.6, marks(90, (0.012, 0.055), (0.05, 0.09), break_up * 0.5))
scar = smooth(0.2, 0.55, marks(12, (0.04, 0.15), (0.35, 0.75), break_up * 1.5))
halo = blur(scar, 16)
white = np.array((0.60, 0.575, 0.525)) * (0.80 + 0.30 * noise(5) + 0.5 * (blur(s, 2) - blur(s, 30)))[..., None]
white *= 1 - (smooth(0.55, 0.95, noise(3)) * 0.7 + halo * 0.8)[..., None] * (0.22, 0.32, 0.42)   # stained
white *= (1 - 0.55 * fine)[..., None]
dark = np.maximum(stripe * 0.85, scar)[..., None]
black = np.array((0.050, 0.044, 0.039)) * (0.45 + 2.6 * rough * (0.4 + 0.6 * ao))[..., None]
birch = white * (1 - dark) + black * dark
bn = 0.5 + (load(f"{textures}/sakura_bark/n.jpg") - 0.5) * 0.7
bn = bn * (1 - scar[..., None]) + pine_n * scar[..., None]
save("Birch", birch, bn, np.clip(1 - 0.3 * fine - 0.3 * stripe - 0.6 * scar * (1 - ao), 0, 1))
