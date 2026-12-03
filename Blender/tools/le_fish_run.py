import os, traceback
T = r"c:\Users\furst\code\last-ember\Blender\tools"
for f in ("le_blend.py", "le_plants.py", "le_items.py", "le_props.py", "le_fish.py"):
    exec(open(os.path.join(T, f), encoding="utf-8-sig").read(), globals())
try:
    reset_scene()
    print("FISHRESULT", build_fish())
except Exception:
    traceback.print_exc()
