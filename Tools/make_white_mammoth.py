"""T_WhiteMammoth_BaseColor.png: the mammoth's own baked coat with the brown taken out, so every hair stays. Run after le_beasts.py rig mammoth.
python -I Tools/make_white_mammoth.py"""
import os
import numpy as np
from PIL import Image
T = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets/_Game/Art/Textures/Models/T_%s_BaseColor.png")
a = np.asarray(Image.open(T % "Mammoth").convert("RGBA")).astype(np.float32) / 255; g = a[..., :3] ** 2.2 @ np.array((.3, .59, .11))
v = np.clip((g / np.percentile(g[g > .004], 88)) ** .42, 0, 1.12)[..., None] * np.array((.80, .765, .68))                     # .42: dark skin and eyes stay darker than hair
out = np.concatenate([np.clip(v, 0, 1) ** (1 / 2.2), a[..., 3:]], 2); assert .3 < v.mean() < .9
Image.fromarray((out * 255).astype(np.uint8), "RGBA").save(T % "WhiteMammoth")
