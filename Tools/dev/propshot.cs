// Play mode: close-ups of the nearest berry bush and dead-branch pile (by prefab name), as the player would see them.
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
UnityEngine.Vector3 sp = ctx.transform.position;
string[] keys = { "BerryBush", "Deadwood" };
string[] names = { "14_bush_ingame", "15_deadwood_ingame" };
float[] dist = { 2.0f, 2.2f };
float[] camH = { 1.45f, 1.5f };
float[] lookH = { 0.3f, 0.05f };
var go = new UnityEngine.GameObject("ShotCam");
var cam2 = go.AddComponent<UnityEngine.Camera>();
cam2.fieldOfView = 60f; cam2.nearClipPlane = 0.05f; cam2.farClipPlane = 600f;
cam2.cullingMask = ~(1 << 9);
go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
var all = UnityEngine.Object.FindObjectsByType<UnityEngine.LODGroup>(UnityEngine.FindObjectsSortMode.None);
for (int i = 0; i < keys.Length; i++)
{
    UnityEngine.Transform best = null; float bd = 1e9f;
    foreach (var g in all)
    {
        if (!g.gameObject.activeInHierarchy || !g.name.Contains(keys[i])) continue;
        float d = (g.transform.position - sp).sqrMagnitude;
        if (d < bd) { bd = d; best = g.transform; }
    }
    if (best == null) { log.Append(keys[i] + ": none\n"); continue; }
    var tp = best.position;
    var away = sp - tp; away.y = 0f;
    if (away.sqrMagnitude < 0.01f) away = UnityEngine.Vector3.back;
    away.Normalize();
    var cp = tp + away * dist[i];
    cp.y = world.GroundHeight(cp) + camH[i];
    go.transform.position = cp;
    go.transform.LookAt(tp + UnityEngine.Vector3.up * lookH[i]);
    log.Append(shot(cam2, names[i])).Append(" at " + UnityEngine.Mathf.Sqrt(bd).ToString("0") + " m\n");
}
UnityEngine.Object.DestroyImmediate(go);
return log.ToString();
