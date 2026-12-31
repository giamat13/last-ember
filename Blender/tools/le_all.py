import os as _os
_T = r"c:\Users\furst\code\last-ember\Blender\tools"
for _f in ("le_blend.py", "le_rocks.py", "le_plants.py", "le_props.py", "le_items.py", "le_camp.py", "le_creatures.py", "le_arms.py", "le_grass.py", "le_fiber.py", "le_mud.py", "le_fishing.py", "le_basket.py", "le_torch.py", "le_ember.py", "le_lake.py", "le_cairn.py", "le_bed.py", "le_shelter.py", "le_bog.py", "le_agaric.py", "le_mushrooms.py", "le_antler.py", "le_axe.py", "le_trap.py", "le_craft.py", "le_cup.py", "le_xmas.py", "le_rare.py", "le_jewelry.py"):
    _p = _os.path.join(_T, _f)
    if _os.path.exists(_p):
        exec(open(_p, encoding="utf-8-sig").read(), globals())
