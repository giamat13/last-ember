// Play mode: photograph the game view WITH the HUD. Sets the body meters to mixed values and fires one of each
// message kind first. Run twice: the first run sets things up, the second (a second later) takes the shot.
var ctx = LastEmber.Player.PlayerContext.Local;
var m = ctx.Vitals.Model;
string dir = System.IO.Path.GetFullPath("Screenshots");
System.IO.Directory.CreateDirectory(dir);
var flag = System.IO.Path.Combine(dir, ".hudshot_ready");
if (!System.IO.File.Exists(flag))
{
    var inv = ctx.Bag.Inventory;
    foreach (var id in new[] { "spear", "sharp_stone", "stick", "stone", "berries", "cooked_meat" })
    {
        var def = UnityEditor.AssetDatabase.LoadAssetAtPath<LastEmber.Crafting.ItemDefinition>($"Assets/_Game/Data/Items/Item_{id}.asset");
        if (def != null) inv.Add(def, id == "stick" ? 4 : id == "berries" ? 7 : 1, 0.0);
    }
    LastEmber.Core.GameEvents.InventoryChanged();
    m.Health = 85f; m.Hunger = 45f; m.Thirst = 72f; m.Warmth = 18f; m.Stamina = 55f;
    LastEmber.Core.GameEvents.Message("Crafted a sharp stone");
    LastEmber.Core.GameEvents.Message("Night is falling", LastEmber.Core.MessageKind.Ambient);
    LastEmber.Core.GameEvents.Message("You need a stick", LastEmber.Core.MessageKind.Denied);
    LastEmber.Core.GameEvents.Message("", LastEmber.Core.MessageKind.WarnCold);
    System.IO.File.WriteAllText(flag, "1");
    return "set up; run again to shoot";
}
System.IO.File.Delete(flag);
var cam = UnityEngine.Camera.main;
var canvases = UnityEngine.Object.FindObjectsByType<UnityEngine.Canvas>(UnityEngine.FindObjectsSortMode.None);
var changed = new System.Collections.Generic.List<UnityEngine.Canvas>();
foreach (var c in canvases)
    if (c.isRootCanvas && c.renderMode == UnityEngine.RenderMode.ScreenSpaceOverlay && c.gameObject.activeInHierarchy)
    { c.renderMode = UnityEngine.RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 0.15f; changed.Add(c); }
int w = 1920, h = 1080;
var rt = new UnityEngine.RenderTexture(w, h, 24, UnityEngine.RenderTextureFormat.ARGB32, UnityEngine.RenderTextureReadWrite.sRGB);
var prev = cam.targetTexture;
cam.targetTexture = rt;
UnityEngine.Canvas.ForceUpdateCanvases();
cam.Render();
UnityEngine.RenderTexture.active = rt;
var tex = new UnityEngine.Texture2D(w, h, UnityEngine.TextureFormat.RGB24, false);
tex.ReadPixels(new UnityEngine.Rect(0, 0, w, h), 0, 0); tex.Apply();
string path = System.IO.Path.Combine(dir, "25_hud_ingame.png");
System.IO.File.WriteAllBytes(path, UnityEngine.ImageConversion.EncodeToPNG(tex));
cam.targetTexture = prev; UnityEngine.RenderTexture.active = null;
UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
foreach (var c in changed) c.renderMode = UnityEngine.RenderMode.ScreenSpaceOverlay;
return path + " canvases=" + changed.Count;

