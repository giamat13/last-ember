"""Packs Poly Haven ground scans (CC0) into the two 3x3 sheets that Unity slices into texture arrays.

python -I Tools/make_ground_textures.py <folder with <scan>/{c,n,r,h,a}.jpg> Assets/_Game/Art/Textures/Ground
Colour sheet: colour with a part of the occlusion baked in. Shape sheet: normal x, normal y (OpenGL), height.
The order of SLICES is the order the shader Last Ember/Terrain and GroundLook.cs count on.
"""
import sys
import numpy as np
from PIL import Image

SIZE = 1024
# name, colourfulness, brightness, occlusion kept, relief strength
SLICES = [
    ("forrest_ground_01", 0.80, 0.92, 0.8, 1.0),   # 0 grass
    ("brown_mud_dry", 0.80, 0.95, 0.8, 1.0),       # 1 earth
    ("aerial_rocks_02", 0.62, 1.00, 0.9, 1.0),     # 2 rock
    ("ganges_river_pebbles", 0.85, 0.90, 0.9, 1.0),  # 3 gravel
    ("snow_02", 0.40, 1.42, 0.2, 0.7),             # 4 snow
    ("forest_leaves_02", 0.62, 0.90, 0.8, 1.0),    # 5 mossy litter
    ("forest_leaves_04", 0.58, 0.88, 0.8, 1.0),    # 6 needle and leaf litter
    ("brown_mud_02", 0.80, 0.90, 0.8, 1.0),        # 7 wet mud
    ("aerial_grass_rock", 0.60, 1.00, 0.7, 1.0),   # 8 tundra moss
]


def load(folder, scan, short, mode):
    im = Image.open(f"{folder}/{scan}/{short}.jpg").convert(mode)
    return np.asarray(im.resize((SIZE, SIZE), Image.LANCZOS), np.float32) / 255.0


def patches(target):
    """Tiling noise for ground patches, wind and leaves: R wide patches, G other wide patches, B fine grain, A ridges."""
    n, rng = 256, np.random.default_rng(15000)

    def layer(f):
        g = rng.random((f, f))
        t = np.arange(n) * f / n
        i = t.astype(int)
        u = t - i
        u = u * u * (3 - 2 * u)
        a, b = g[np.ix_(i, i)], g[np.ix_(i, (i + 1) % f)]
        c, d = g[np.ix_((i + 1) % f, i)], g[np.ix_((i + 1) % f, (i + 1) % f)]
        return (a * (1 - u)[None] + b * u[None]) * (1 - u)[:, None] + (c * (1 - u)[None] + d * u[None]) * u[:, None]

    def fbm(f, octaves, p=0.5):
        return sum(layer(f * 2 ** k) * p ** k for k in range(octaves))

    def norm(a):
        lo, hi = np.percentile(a, (1, 99))
        return np.clip((a - lo) / (hi - lo), 0, 1)

    r, g, b = norm(fbm(4, 6)), norm(fbm(4, 6)), norm(fbm(32, 3, 0.7))
    a = norm(1 - abs(fbm(6, 5) - fbm(6, 5).mean()) * 2)
    Image.fromarray((np.dstack([r, g, b, a]) * 255 + 0.5).astype(np.uint8), "RGBA").save(f"{target}/T_Patches.png")


def main(source, target):
    colour = np.zeros((SIZE * 3, SIZE * 3, 3), np.float32)
    shape = np.zeros_like(colour)
    for i, (scan, chroma, gain, ao, relief) in enumerate(SLICES):
        c = load(source, scan, "c", "RGB") ** 2.2
        if scan == "snow_02":  # the dark hollows would repeat like stamps
            c = np.maximum(c, np.median(c) * 0.86)
        c *= 1.0 - ao * (1.0 - load(source, scan, "a", "L"))[..., None]
        grey = (c * (0.2126, 0.7152, 0.0722)).sum(-1, keepdims=True)
        c = np.clip((grey + (c - grey) * chroma) * gain, 0, 0.92) ** (1 / 2.2)
        n = load(source, scan, "n", "RGB")
        h = load(source, scan, "h", "L")
        lo, hi = np.percentile(h, (1, 99))
        y, x = i // 3 * SIZE, i % 3 * SIZE
        colour[y:y + SIZE, x:x + SIZE] = c
        shape[y:y + SIZE, x:x + SIZE, :2] = 0.5 + (n[..., :2] - 0.5) * relief
        shape[y:y + SIZE, x:x + SIZE, 2] = np.clip((h - lo) / max(hi - lo, 1e-3), 0, 1)
        print(i, scan, "mean linear", np.round((c ** 2.2).mean((0, 1)), 3).tolist())
    for name, a in (("T_Ground_Color", colour), ("T_Ground_Shape", shape)):
        Image.fromarray((a * 255 + 0.5).astype(np.uint8)).save(f"{target}/{name}.jpg", quality=94, subsampling=0)
    patches(target)


main(sys.argv[1], sys.argv[2])
