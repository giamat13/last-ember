# Run Blender with: blender.exe --python Tools/dev/blender_mcp_start.py
# Turns on the BlenderMCP addon and starts its server a few seconds after startup, so Claude can drive Blender.
import addon_utils
import bpy

addon_utils.enable("addon", default_set=True, persistent=True)


def _start():
    try:
        bpy.ops.blendermcp.start_server()
    except Exception as e:  # noqa: BLE001 - keep Blender running even if the server is already up
        print("BlenderMCP start:", e)
    return None


bpy.app.timers.register(_start, first_interval=3.0)
