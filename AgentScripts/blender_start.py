import bpy, addon_utils
for name in ("blender_mcp", "addon"):
    try: addon_utils.enable(name, default_set=True, persistent=True)
    except Exception as e: print("enable", name, e)
def start():
    for op in ("start_server", "connect"):
        for ns in ("blendermcp", "mcp_for_blender", "mcpforblender"):
            try:
                getattr(getattr(bpy.ops, ns), op)(); print("started", ns, op); return None
            except Exception as e: pass
    return None
bpy.app.timers.register(start, first_interval=4.0)
