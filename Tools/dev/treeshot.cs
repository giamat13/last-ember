// Play mode: close-ups of the nearest spruce, pine and birch on the terrain, plus a forest view.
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

// nearest terrain tree of each kind (prototype order: Spruce_A, Pine_A, Birch_A, Spruce_B, Pine_B, Birch_B)
var best = new UnityEngine.Vector3[3];
var bestD = new float[] { 1e9f, 1e9f, 1e9f };
int total = 0;
foreach (var t in UnityEngine.Terrain.activeTerrains)
{
    var td = t.terrainData;
    foreach (var ti in td.treeInstances)
    {
        total++;
        if (ti.prototypeIndex < 0 || ti.prototypeIndex > 2) continue;   // the big ones
        var wp = UnityEngine.Vector3.Scale(ti.position, td.size) + t.transform.position;
        float d = (wp - sp).sqrMagnitude;
        if (d < bestD[ti.prototypeIndex]) { bestD[ti.prototypeIndex] = d; best[ti.prototypeIndex] = wp; }
    }
}
log.Append("trees on terrain: " + total + "\n");

var go = new UnityEngine.GameObject("ShotCam");
var cam2 = go.AddComponent<UnityEngine.Camera>();
cam2.fieldOfView = 60f; cam2.nearClipPlane = 0.3f; cam2.farClipPlane = 900f;
cam2.cullingMask = ~(1 << 9);
var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
data.renderPostProcessing = true;
string[] names = { "spruce", "pine", "birch" };
float[] dist = { 13f, 15f, 11f };
float[] look = { 5f, 7f, 4.5f };
for (int i = 0; i < 3; i++)
{
    if (bestD[i] > 1e8f) { log.Append(names[i] + ": none\n"); continue; }
    var tp = best[i];
    var away = sp - tp; away.y = 0f;
    if (away.sqrMagnitude < 0.01f) away = UnityEngine.Vector3.back;
    away.Normalize();
    var cp = tp + away * dist[i];
    cp.y = world.GroundHeight(cp) + 1.7f;
    go.transform.position = cp;
    go.transform.LookAt(tp + UnityEngine.Vector3.up * look[i]);
    log.Append(shot(cam2, "10_tree_" + names[i])).Append(" at " + UnityEngine.Mathf.Sqrt(bestD[i]).ToString("0") + " m\n");
}
// forest view from the player's eyes
log.Append(shot(ctx.Camera, "11_forest_first_person")).Append('\n');
UnityEngine.Object.DestroyImmediate(go);
return log.ToString();
