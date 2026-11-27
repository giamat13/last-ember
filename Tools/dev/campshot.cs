// Play mode: the nearest campfire from standing height and from a crouch, as the player would see it.
string dir = System.IO.Path.GetFullPath("Screenshots");
System.IO.Directory.CreateDirectory(dir);
var log = new System.Text.StringBuilder();
System.Func<UnityEngine.Camera, string, string> shot = (cam, name) =>
{
    int w = 1600, h = 900;
    var rt = new UnityEngine.RenderTexture(w, h, 24, UnityEngine.RenderTextureFormat.ARGB32, UnityEngine.RenderTextureReadWrite.sRGB);
    var prev = cam.targetTexture;
    cam.targetTexture = rt;
    cam.Render();
    UnityEngine.RenderTexture.active = rt;
    var tex = new UnityEngine.Texture2D(w, h, UnityEngine.TextureFormat.RGB24, false);
    tex.ReadPixels(new UnityEngine.Rect(0, 0, w, h), 0, 0); tex.Apply();
    string path = System.IO.Path.Combine(dir, name + ".png");
    System.IO.File.WriteAllBytes(path, UnityEngine.ImageConversion.EncodeToPNG(tex));
    cam.targetTexture = prev; UnityEngine.RenderTexture.active = null;
    UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
    return path;
};
var world = LastEmber.World.WorldStreamer.Instance;
var ctx = LastEmber.Player.PlayerContext.Local;
var sp = ctx.transform.position;
LastEmber.Building.Campfire best = null; float bd = 1e9f;
foreach (var f in UnityEngine.Object.FindObjectsByType<LastEmber.Building.Campfire>(UnityEngine.FindObjectsSortMode.None))
{
    float d = (f.transform.position - sp).sqrMagnitude;
    if (d < bd) { bd = d; best = f; }
}
UnityEngine.GameObject spawned = null;
if (best == null)
{
    var pf = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/_Game/Prefabs/Structures/PF_Campfire.prefab");
    if (pf == null) return "no campfire prefab";
    var fwd = ctx.transform.forward; fwd.y = 0f; fwd.Normalize();
    var p = sp + fwd * 3f; p.y = world.GroundHeight(p);
    spawned = UnityEngine.Object.Instantiate(pf, p, UnityEngine.Quaternion.identity);
    best = spawned.GetComponent<LastEmber.Building.Campfire>();
    typeof(LastEmber.Building.Campfire).GetMethod("SetLit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
        .Invoke(best, new object[] { true, true });
    return "spawned a lit campfire; run again in a few seconds to shoot it";
}
var tp = best.transform.position;
var away = sp - tp; away.y = 0f;
if (away.sqrMagnitude < 0.01f) away = UnityEngine.Vector3.back;
away.Normalize();
var go = new UnityEngine.GameObject("ShotCam");
var cam = go.AddComponent<UnityEngine.Camera>();
cam.fieldOfView = 55f; cam.nearClipPlane = 0.03f; cam.farClipPlane = 600f;
cam.cullingMask = ~(1 << 9);
go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
float[] dist = { 2.2f, 1.1f };
float[] camH = { 1.55f, 0.75f };
string[] names = { "23_campfire_ingame", "24_campfire_close_ingame" };
for (int i = 0; i < 2; i++)
{
    var cp = tp + away * dist[i];
    cp.y = world.GroundHeight(cp) + camH[i];
    go.transform.position = cp;
    go.transform.LookAt(tp + UnityEngine.Vector3.up * 0.1f);
    log.Append(shot(cam, names[i])).Append('\n');
}
UnityEngine.Object.DestroyImmediate(go);
return log.ToString() + "fire at " + UnityEngine.Mathf.Sqrt(bd).ToString("0.0") + " m";
