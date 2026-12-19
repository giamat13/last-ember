# Greyscale strand texture for T_Hair_curly01 (tinted by the hair colour in game). Plain python (Pillow, numpy).
# v runs along a curl: dark at the root, lighter at the tip (sun-bleached look in the reference photos).
import numpy as np
from PIL import Image, ImageFilter
n = 512
u, v = np.meshgrid(np.linspace(0, 1, n), np.linspace(0, 1, n))
rng = np.random.default_rng(3)
fine = np.asarray(Image.fromarray((rng.normal(128, 50, (n, n))).clip(0, 255).astype('uint8')).resize((n // 8, n)).resize((n, n))).astype(float) - 128
g = 70 + 95 * v + fine * 0.5 + 18 * np.sin(2 * np.pi * u * 9)
g[n // 2 - 8:n // 2 + 8, n // 2 - 8:n // 2 + 8] = 80  # the scalp shell's patch: dark, so the gaps read as dense hair
g = g.clip(30, 235)
Image.fromarray(np.dstack([g, g, g, np.full((n, n), 255)]).astype('uint8'), 'RGBA').save("Assets/_Game/Art/Characters/T_Hair_curly01.png")
