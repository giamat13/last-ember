// Play mode: counts sticks, stones and small rocks near the player, picks one rock up, takes screenshots.
string dir = System.IO.Path.GetFullPath("Screenshots");
System.IO.Directory.CreateDirectory(dir);
var log = new System.Text.StringBuilder();
var ctx = LastEmber.Player.PlayerContext.Local;
var world = LastEmber.World.WorldStreamer.Instance;
var sp = ctx.transform.position;
var items = UnityEngine.Object.FindObjectsByType<LastEmber.World.WorldItem>(UnityEngine.FindObjectsSortMode.None);
var rocks = items.Where(i => i.GetComponent<LastEmber.World.SurfaceTag>() != null)
    .OrderBy(i => (i.transform.position - sp).sqrMagnitude).ToArray();
log.Append("sticks=" + items.Count(i => i.item.id == "stick")
    + " stones=" + items.Count(i => i.item.id == "stone" && i.GetComponent<LastEmber.World.SurfaceTag>() == null)
    + " small rocks=" + rocks.Length + "\n");
System.Action<UnityEngine.Vector3, UnityEngine.Vector3, string> shot = (from, at, name) =>
{
    var go = new UnityEngine.GameObject("ShotCam");
    var cam = go.AddComponent<UnityEngine.Camera>();
    cam.fieldOfView = 60f; cam.nearClipPlane = 0.03f; cam.farClipPlane = 600f;
    cam.cullingMask = ~(1 << 9);
    go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
    go.transform.position = from; go.transform.LookAt(at);
    int w = 1600, h = 900;
    var rt = new UnityEngine.RenderTexture(w, h, 24, UnityEngine.RenderTextureFormat.ARGB32, UnityEngine.RenderTextureReadWrite.sRGB);
    cam.targetTexture = rt; cam.Render(); UnityEngine.RenderTexture.active = rt;
    var tex = new UnityEngine.Texture2D(w, h, UnityEngine.TextureFormat.RGB24, false);
    tex.ReadPixels(new UnityEngine.Rect(0, 0, w, h), 0, 0); tex.Apply();
    var path = System.IO.Path.Combine(dir, name + ".png");
    System.IO.File.WriteAllBytes(path, UnityEngine.ImageConversion.EncodeToPNG(tex));
    cam.targetTexture = null; UnityEngine.RenderTexture.active = null;
    UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(go);
    log.Append(path).Append('\n');
};
var eye = sp + UnityEngine.Vector3.up * 1.6f;
var fwd = ctx.transform.forward; fwd.y = 0f; fwd.Normalize();
shot(eye, sp + fwd * 5f, "30_sticks_stones_ahead");
// The stone with the most neighbours: the best view of a stony patch.
var loose = items.Where(i => i.item.id == "stone" && i.GetComponent<LastEmber.World.SurfaceTag>() == null).ToArray();
if (loose.Length > 0)
{
    var best = loose.OrderByDescending(a => loose.Count(b => (a.transform.position - b.transform.position).sqrMagnitude < 25f)).First().transform.position;
    var from = best - fwd * 3f; from.y = world.GroundHeight(from) + 1.6f;
    shot(from, best, "31_stony_patch");
}
var tree = items.Where(i => i.item.id == "stick").OrderByDescending(i => (i.transform.position - sp).sqrMagnitude < 900f ? items.Count(b => b.item.id == "stick" && (b.transform.position - i.transform.position).sqrMagnitude < 16f) : 0).FirstOrDefault();
if (tree != null)
{
    var from = tree.transform.position - fwd * 3.5f; from.y = world.GroundHeight(from) + 1.6f;
    shot(from, tree.transform.position, "32_sticks_under_trees");
}
if (rocks.Length > 0)
{
    var r = rocks[0];
    var at = r.transform.position;
    var from = at - fwd * 2f; from.y = world.GroundHeight(from) + 1.4f;
    shot(from, at, "33_small_rock");
    int before = ctx.Bag.Inventory.Count(r.item);
    r.Interact(ctx);
    log.Append("rock pickup: stones " + before + " -> " + ctx.Bag.Inventory.Count(r.item) + "\n");
}
return log.ToString();
