import bpy, addon_utils
addon_utils.enable("addon", default_set=True, persistent=True)
def _go():
    try:
        bpy.ops.blendermcp.start_server()
    except Exception as e:
        print("MCP start failed:", e)
    return None
bpy.app.timers.register(_go, first_interval=4.0)
