// Play mode: lays every item prefab on the ground next to the player and photographs them as the player would see them.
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
string[] ids = { "hide", "spear", "stick", "stone", "sharp_stone", "berries", "raw_meat", "cooked_meat" };
var fwd = ctx.transform.forward; fwd.y = 0f; fwd.Normalize();
var right = UnityEngine.Vector3.Cross(UnityEngine.Vector3.up, fwd);
var basePos = ctx.transform.position + fwd * 2.2f;
var spawned = new System.Collections.Generic.List<UnityEngine.GameObject>();
// Two rows: the big things behind, the small ones in front.
UnityEngine.Vector3[] offs =
{
    -right * 0.55f + fwd * 0.35f, right * 0.2f + fwd * 0.45f, right * 0.35f + fwd * 0.1f,
    -right * 0.6f - fwd * 0.3f, -right * 0.3f - fwd * 0.3f, -right * 0.02f - fwd * 0.32f, right * 0.28f - fwd * 0.32f, right * 0.58f - fwd * 0.3f,
};
float[] yaw = { 10f, 75f, 100f, 0f, 30f, 0f, 20f, -15f };
for (int i = 0; i < ids.Length; i++)
{
    var pf = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>($"Assets/_Game/Prefabs/Items/PF_Item_{ids[i]}.prefab");
    if (pf == null) { log.Append(ids[i] + ": no prefab\n"); continue; }
    var p = basePos + offs[i];
    var go = UnityEngine.Object.Instantiate(pf);
    foreach (var rb in go.GetComponentsInChildren<UnityEngine.Rigidbody>()) rb.isKinematic = true;
    var r = go.GetComponentInChildren<UnityEngine.Renderer>();
    go.transform.rotation = UnityEngine.Quaternion.LookRotation(fwd) * UnityEngine.Quaternion.Euler(0f, yaw[i], 0f);
    go.transform.position = p;
    float lift = go.transform.position.y - r.bounds.min.y;
    p.y = world.GroundHeight(p) + lift;
    go.transform.position = p;
    spawned.Add(go);
}
var camGo = new UnityEngine.GameObject("ShotCam");
var cam = camGo.AddComponent<UnityEngine.Camera>();
cam.fieldOfView = 45f; cam.nearClipPlane = 0.03f; cam.farClipPlane = 600f;
cam.cullingMask = ~(1 << 9);
camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
var cp = basePos - fwd * 1.0f;
cp.y = world.GroundHeight(cp) + 1.25f;
camGo.transform.position = cp;
camGo.transform.LookAt(new UnityEngine.Vector3(basePos.x, world.GroundHeight(basePos) + 0.05f, basePos.z));
log.Append(shot(cam, "19_items_ingame")).Append('\n');
// Close-up from crouching height.
cp = basePos - fwd * 0.55f + right * 0.05f;
cp.y = world.GroundHeight(cp) + 0.55f;
camGo.transform.position = cp;
camGo.transform.LookAt(new UnityEngine.Vector3(basePos.x, world.GroundHeight(basePos) + 0.02f, basePos.z) - fwd * 0.2f);
log.Append(shot(cam, "20_items_closeup_ingame")).Append('\n');
UnityEngine.Object.DestroyImmediate(camGo);
foreach (var g in spawned) UnityEngine.Object.DestroyImmediate(g);
return log.ToString();
