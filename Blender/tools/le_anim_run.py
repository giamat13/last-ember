"""blender -b Blender/SM_<Kind>.blend --python Blender/tools/le_anim_run.py -- <kind> [reel]"""
import os, sys, traceback
T = r"c:\Users\furst\code\last-ember\Blender\tools"
for f in ("le_blend.py", "le_arms.py", "le_creatures.py", "le_anim.py"):
    exec(open(os.path.join(T, f), encoding="utf-8-sig").read(), globals())
args = sys.argv[sys.argv.index("--") + 1:]
kind = args[0]
try:
    arm, mesh = build_rig(kind, globals()[kind + "_parts"])
    acts = make_clips(kind, arm)
    print("ANIMRESULT", export_rig(kind, arm, mesh), len(mesh.data.polygons))
    save_blend("SK_" + kind.capitalize())
    if "reel" in args:
        stage(ground=True)
        showreel(kind, arm, acts, os.path.join(ROOT, "Screenshots", "Anim", kind))
except Exception:
    traceback.print_exc()
    sys.exit(1)
