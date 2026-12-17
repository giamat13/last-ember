import os, sys, traceback
T = r"c:\Users\furst\code\last-ember\Blender\tools"
for f in ("le_blend.py", "le_arms.py", "le_creatures.py", "le_anim.py"):
    exec(open(os.path.join(T, f), encoding="utf-8-sig").read(), globals())
try:
    arm, mesh = build_rig("wolf", wolf_parts)
    acts = make_clips("wolf", arm)
    save_blend("SK_Wolf")
    stage(ground=True)
    n = showreel("wolf", arm, acts, os.path.join(ROOT, "Screenshots", "Anim", "wolf"))
    print("ANIMRESULT frames", n)
except Exception:
    traceback.print_exc()
    sys.exit(1)
