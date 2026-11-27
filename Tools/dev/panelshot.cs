// Play mode: photograph the bag, the ideas (crafting) panel and the pause menu, one at a time, with the HUD.
var cam = UnityEngine.Camera.main;
string dir = System.IO.Path.GetFullPath("Screenshots");
var root = UnityEngine.Object.FindAnyObjectByType<LastEmber.UI.UIRoot>();
var canvas = root.GetComponentInChildren<UnityEngine.Canvas>(true).rootCanvas;
canvas.renderMode = UnityEngine.RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 0.15f;
UnityEngine.GameObject[] panels = {
    canvas.GetComponentInChildren<LastEmber.UI.InventoryPanel>(true).gameObject,
    canvas.GetComponentInChildren<LastEmber.UI.CraftingPanel>(true).gameObject,
    canvas.GetComponentInChildren<LastEmber.UI.PauseMenu>(true).gameObject };
string[] names = { "26_bag", "27_ideas", "28_pause" };
var log = new System.Text.StringBuilder();
var bagInv = LastEmber.Player.PlayerContext.Local.Bag.Inventory;
if (bagInv.TotalWeight < 0.01f)
{
    foreach (var id in new[] { "spear", "sharp_stone", "stick", "stone", "berries", "cooked_meat", "hide" })
    {
        var def = UnityEditor.AssetDatabase.LoadAssetAtPath<LastEmber.Crafting.ItemDefinition>($"Assets/_Game/Data/Items/Item_{id}.asset");
        if (def != null) bagInv.Add(def, id == "stick" ? 4 : id == "berries" ? 7 : id == "stone" ? 3 : 1, 0.0);
    }
    LastEmber.Core.GameEvents.InventoryChanged();
}
int w = 1920, h = 1080;
for (int i = 0; i < panels.Length; i++)
{
    foreach (var p in panels) p.SetActive(false);
    panels[i].SetActive(true);
    if (i == 0) // pick the spear so the detail card shows
        typeof(LastEmber.UI.InventoryPanel).GetMethod("Click", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .Invoke(panels[0].GetComponent<LastEmber.UI.InventoryPanel>(), new object[] { 0 });
    UnityEngine.Canvas.ForceUpdateCanvases();
    var rt = new UnityEngine.RenderTexture(w, h, 24, UnityEngine.RenderTextureFormat.ARGB32, UnityEngine.RenderTextureReadWrite.sRGB);
    cam.targetTexture = rt; cam.Render();
    UnityEngine.RenderTexture.active = rt;
    var tex = new UnityEngine.Texture2D(w, h, UnityEngine.TextureFormat.RGB24, false);
    tex.ReadPixels(new UnityEngine.Rect(0, 0, w, h), 0, 0); tex.Apply();
    string path = System.IO.Path.Combine(dir, names[i] + ".png");
    System.IO.File.WriteAllBytes(path, UnityEngine.ImageConversion.EncodeToPNG(tex));
    cam.targetTexture = null; UnityEngine.RenderTexture.active = null;
    UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
    log.Append(path).Append('\n');
}
foreach (var p in panels) p.SetActive(false);
canvas.renderMode = UnityEngine.RenderMode.ScreenSpaceOverlay;
return log.ToString();

