# Puts the game's icons and a camp picture inside trade.src.html, so the mockup opens as one file.
import base64, io, pathlib
from PIL import Image
root = pathlib.Path(__file__).resolve().parents[2]
def uri(path, size, fmt):
    im = Image.open(path)
    im.thumbnail((size, size))
    if fmt == "JPEG": im = im.convert("RGB")
    b = io.BytesIO(); im.save(b, fmt)
    return f"data:image/{fmt.lower()};base64," + base64.b64encode(b.getvalue()).decode()
html = (root / "docs/mockups/trade.src.html").read_text(encoding="utf-8")
icons = {p.stem[7:]: uri(p, 128, "PNG") for p in (root / "Assets/_Game/Art/Textures/Icons").glob("T_Icon_*.png")
         if f"'{p.stem[7:]}'" in html}
missing = [i for i in __import__("re").findall(r"i:'(\w+)'", html) if i not in icons]
assert not missing, missing
html = html.replace("/*ICONS*/{}", repr(icons)).replace("BACKDROP", uri(root / "site/img/tribe.jpg", 1600, "JPEG"))
(root / "docs/mockups/trade.html").write_text(html, encoding="utf-8")
print(len(icons), "icons")
