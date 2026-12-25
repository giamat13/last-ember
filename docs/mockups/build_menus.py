# Puts icons and backgrounds inside menus.src.html (-> menus.html, one file).
# "shots" also photographs every screen with headless Chrome into one contact sheet (menus_sheet.jpg).
import base64, io, json, pathlib, re, subprocess, sys, tempfile, urllib.parse
from PIL import Image
here = pathlib.Path(__file__).resolve().parent
root = here.parents[1]
def uri(path, size, fmt):
    im = Image.open(path)
    im.thumbnail((size, size))
    if fmt == "JPEG": im = im.convert("RGB")
    b = io.BytesIO(); im.save(b, fmt, quality=80)
    return f"data:image/{fmt.lower()};base64," + base64.b64encode(b.getvalue()).decode()

html = (here / "menus.src.html").read_text(encoding="utf-8")
html = html.replace("/*MORE*/", (here / "menus.more.js").read_text(encoding="utf-8"))
icons = {p.stem[7:]: uri(p, 160, "PNG") for p in (root / "Assets/_Game/Art/Textures/Icons").glob("T_Icon_*.png")
         if re.search(rf"\b{p.stem[7:]}\b", html)}
bgs = {}
for name in set(re.findall(r"'(\w+)','(?:left|full|low)'", html)) | {"friends", "tribe", "campfire"}:
    found = [p for p in (root / f"site/img/{name}.jpg", root / f"Tools/dev/gfx/site/{name}.png",
                         root / f"Tools/dev/gfx/site/loading_winter_night.png") if p.exists()]
    bgs[name] = uri(found[0], 1600, "JPEG")
out = here / "menus.html"
out.write_text(html.replace("/*ICONS*/{}", json.dumps(icons)).replace("/*BGS*/{}", json.dumps(bgs)), encoding="utf-8")
print(len(icons), "icons,", len(bgs), "backgrounds")

if "shots" in sys.argv:
    chrome = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
    names = re.findall(r"^(?:'([^'\n]+)'|\"([^\"\n]+)\"):\['", html, re.M)
    names = [a or b for a, b in names]
    tmp = pathlib.Path(tempfile.mkdtemp())
    for i, n in enumerate(names):
        png = tmp / f"{i:02}.png"
        subprocess.run([chrome, "--headless=new", "--disable-gpu", "--hide-scrollbars", f"--user-data-dir={tmp/'profile'}",
                        "--window-size=1600,900", "--virtual-time-budget=1500", f"--screenshot={png}",
                        out.as_uri() + "?shot#" + urllib.parse.quote(n)], capture_output=True, timeout=60)
    w, h, cols = 640, 360, 4
    sheet = Image.new("RGB", (w * cols, h * ((len(names) + cols - 1) // cols)), "black")
    for i in range(len(names)):
        sheet.paste(Image.open(tmp / f"{i:02}.png").convert("RGB").resize((w, h)), ((i % cols) * w, (i // cols) * h))
    sheet.save(here / "menus_sheet.jpg", quality=85)
    print(len(names), "screens")
