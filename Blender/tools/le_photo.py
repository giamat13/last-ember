"""Photo materials (CC0 scans in Tools/dev/gfx/tex/lib, see CREDITS.md) for baking: projected from the sides in object space, so any
model gets real surface detail without new UVs."""
import csv, os
import bpy

_LIB = os.path.join(os.path.dirname(BLEND_DIR), "Tools", "dev", "gfx", "tex", "lib")


def _lib_rows():
    with open(os.path.join(_LIB, "lib.tsv"), encoding="utf-8") as f:
        return {r["kind"]: r for r in csv.DictReader(f, delimiter="\t")}


def _photo_image(kind, suffix, color=False):
    p = os.path.join(_LIB, "%s_%s.jpg" % (kind, suffix))
    if not os.path.exists(p):
        return None
    im = bpy.data.images.load(p, check_existing=True)
    if not color:
        im.colorspace_settings.name = 'Non-Color'
    return im


def photo(nt, kind, tile, vec=None, rot=(0.0, 0.0, 0.0)):
    """(colour, roughness, height 0..1) of a scan; tile = metres of the model that one picture covers."""
    if vec is None:
        vec = nt.nodes.new('ShaderNodeTexCoord').outputs['Object']
    mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (1.0 / tile,) * 3; mp.inputs['Rotation'].default_value = rot
    nt.links.new(vec, mp.inputs['Vector'])
    out = []
    for suffix in ("C", "R", "H"):
        im = _photo_image(kind, suffix, suffix == "C")
        if im is None:
            out.append(None); continue
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = im; n.projection = 'BOX'; n.projection_blend = 0.35
        nt.links.new(mp.outputs[0], n.inputs[0]); out.append(n.outputs['Color'])
    c, r, h = out
    if h is None:
        h = bw(nt, c)
    return c, r if r is not None else 0.8, h
