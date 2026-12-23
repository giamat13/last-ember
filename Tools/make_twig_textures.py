"""Packs the twig pictures of Blender/tools/le_trees.py (twigs) and the spruce twig photo of the scan into the game's textures.

python -I Tools/make_twig_textures.py Tools/dev/gfx Assets/_Game/Art/Textures/Trees
T_Twigs_<kind>_Color: colour, alpha = twig. T_Twigs_<kind>_Shape: normal x, normal y (OpenGL), leaf number (0 = wood or needles).
Colour bleeds out over the empty parts, or small mip levels would get dark edges.
"""
import json
import sys
import numpy as np
from PIL import Image

work, target, what = sys.argv[1:4]


def bleed(colour, alpha):
    """Fills empty pixels with the colour of the nearest ones: averages of ever bigger blocks, seen from small to big."""
    levels, c, a = [], colour * alpha[..., None], alpha
    while True:
        levels.append((c, a))
        if min(a.shape) <= 1:
            break
        c = (c[::2, ::2] + c[1::2, ::2] + c[::2, 1::2] + c[1::2, 1::2]) / 4
        a = (a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]) / 4
    c, a = levels[-1]
    out = c / np.maximum(a, 1e-6)[..., None]
    for c, a in levels[-2::-1]:
        out = out.repeat(2, 0).repeat(2, 1)
        k = np.clip(a * 4, 0, 1)[..., None]
        out = out * (1 - k) + c / np.maximum(a, 1e-6)[..., None] * k
    return out


def save(name, colour, normal, leaf, alpha):
    """colour linear; normal 0..1 with z towards the viewer."""
    flip = normal[..., 2:3] < 0.5
    normal = np.where(flip, 1 - normal, normal)
    solid = (alpha > 0.5).astype(np.float32)
    colour, normal, leaf = bleed(colour, alpha), bleed(normal, solid), bleed(leaf[..., None], solid)
    c = np.dstack((np.clip(colour, 0, 1) ** (1 / 2.2), alpha))
    s = np.dstack((normal[..., :2], np.where(solid[..., None] > 0, leaf, leaf)))
    for kind, a in (("Color", c), ("Shape", s)):
        Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(f"{target}/T_{name}_{kind}.png")
    m = alpha > 0.5
    print(name, "covered %.2f" % m.mean(), "mean linear", np.round(colour[m].mean(0), 3).tolist())


def load(path, mode="RGBA", size=None):
    im = Image.open(path).convert(mode)
    return np.asarray(im.resize(size, Image.LANCZOS) if size else im, np.float32) / 255.0


def trees():
    # spruce: the photo of the scan as it is
    f = f"{work}/models/fir_tree_01/2k/fir_tree_01_twig_"
    c = load(f + "diff_2k.png", "RGB") ** 2.2
    save("Twigs_Spruce", c * 1.35, load(f + "nor_gl_2k.png", "RGB"), np.zeros(c.shape[:2], np.float32), load(f + "alpha_2k.png", "L"))

    # pine and birch: the pictures, drawn twice as big, on their sheets
    for name, s in json.load(open(f"{work}/tex/twigs/sheets.json")).items():
        w, h = s["size"]
        colour, normal, leaf, alpha = (np.zeros((h, w) + k, np.float32) for k in ((3,), (3,), (), ()))
        for shot, x0, x1, y0, y1, px, py in s["shots"]:
            size = (round((x1 - x0) * s["ppm"]), round((y1 - y0) * s["ppm"]))
            file = f"{work}/tex/twigs/{'pine_' + shot if name == 'Pine' else shot}"
            # averages by coverage, so that nothing empty mixes in
            c, n, l = (load(f"{file}_{k}.png") for k in ("color", "normal", "leaf"))
            a = c[..., 3]
            small = lambda q: q[:size[1] * 2, :size[0] * 2].reshape(size[1], 2, size[0], 2, -1).mean((1, 3))
            cover = small(a[..., None])
            at = (slice(py, py + size[1]), slice(px, px + size[0]))
            colour[at] = small(c[..., :3] ** 2.2 * a[..., None]) / np.maximum(cover, 1e-4)
            normal[at] = small(n[..., :3] * a[..., None]) / np.maximum(cover, 1e-4)
            leaf[at] = l[::2, ::2, 0][:size[1], :size[0]]
            alpha[at] = cover[..., 0]
        if name == "Pine":  # the scan has many dry needles; ours is greener
            colour = colour * (0.86, 1.18, 1.25)
        elif name == "Willow":  # greyer and more silver than birch
            colour = np.where(leaf[..., None] > 0.1, colour * (0.44, 0.42, 0.78) * (0.65 + 0.6 * leaf[..., None]), colour)
        else:               # the leaf photo was lit from behind: darker, and no two leaves the same
            colour = np.where(leaf[..., None] > 0.1, colour * (0.40, 0.42, 0.50) * (0.65 + 0.6 * leaf[..., None]), colour)
        save("Twigs_" + name, colour, normal, leaf, alpha)


def plants():
    """Strips of grass: every strip gets the colour of the ground it grows on, so that far grass melts into it."""
    s = json.load(open(f"{work}/tex/plants/sheet.json"))
    n = s["size"]
    colour, normal, leaf, alpha = (np.zeros((n, n) + k, np.float32) for k in ((3,), (3,), (), ()))
    mean = {"meadow": (0.130, 0.135, 0.054), "turf": (0.122, 0.130, 0.050), "steppe": (0.160, 0.146, 0.066), "sedge": (0.128, 0.128, 0.056),
            "shrub": (0.095, 0.125, 0.045)}
    for name, (px, py, w, h) in s["at"].items():
        c, d, l, o = (load(f"{work}/tex/plants/{name}_{k}.png") for k in ("color", "normal", "leaf", "open"))
        small = lambda q: q[:h * 2, :w * 2].reshape(h, 2, w, 2, -1).mean((1, 3))
        a = c[..., 3:]
        cover = small(a)
        over = np.maximum(cover, 1e-4)
        k = small(c[..., :3] ** 2.2 * (0.3 + 0.7 * np.clip(o[..., :1] * 1.3, 0, 1)) * a) / over
        solid = cover[..., 0] > 0.5
        k *= np.array(mean[name.split("_")[0]]) / k[solid].mean(0)
        at = (slice(py, py + h), slice(px, px + w))
        # the camera looks along +y: picture x = world x, picture y = world z, towards the viewer = -y
        v = small(d[..., :3] * a) / over
        colour[at], normal[at], alpha[at] = k, np.dstack((v[..., 0], v[..., 2], 1 - v[..., 1])), np.clip(cover[..., 0] * 1.15, 0, 1)
        leaf[at] = l[::2, ::2, 0][:h, :w]
    save("Meadow", colour, normal, leaf, alpha)

    # the plants that stay models: four scans on one sheet; no two kinds lose their leaves on the same day
    half = 1024
    for i, (name, number, tint) in enumerate(zip(s["scans"], (0.50, 0.62, 0.55, 0.42), ((1.0, 1.0, 1.6), (0.9, 0.95, 1.0), (0.9, 0.95, 1.0), (0.95, 0.95, 1.0)))):
        at = (slice(i // 2 * half, i // 2 * half + half), slice(i % 2 * half, i % 2 * half + half))
        f = f"{work}/models/{name}/textures/{name}"
        colour[at] = load(f + "_diff_1k.jpg", "RGB") ** 2.2 * tint
        alpha[at] = load(f + "_alpha_1k.png", "L")
        normal[at] = load(f"{work}/tex/plants/{name}_normal.png", "RGB")
        leaf[at] = number
    save("Herbs", colour, normal, leaf, alpha)


{"trees": trees, "plants": plants, "none": lambda: None}[what]()    # none: only the helpers are needed
