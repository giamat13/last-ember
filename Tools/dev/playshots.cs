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
log.Append(shot(ctx.Camera, "05_endless_first_person")).Append('\n');

var go = new UnityEngine.GameObject("ShotCam");
var cam2 = go.AddComponent<UnityEngine.Camera>();
cam2.fieldOfView = 60f; cam2.nearClipPlane = 0.3f; cam2.farClipPlane = 900f;
cam2.cullingMask = ~(1 << 9);
var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
data.renderPostProcessing = true;
UnityEngine.Vector3 sp = ctx.transform.position;
var fwd = ctx.transform.forward; fwd.y = 0f; fwd.Normalize();

go.transform.position = sp - fwd * 60f + UnityEngine.Vector3.up * 70f;
go.transform.LookAt(sp + fwd * 120f);
log.Append(shot(cam2, "06_endless_overview")).Append('\n');

UnityEngine.Vector3 rp;
if (world.TryFindNearestRiver(sp, 120f, out rp))
{
    var dirToRiver = (rp - sp); dirToRiver.y = 0f; dirToRiver.Normalize();
    var bank = rp - dirToRiver * 14f;
    bank.y = world.GroundHeight(bank) + 1.7f;
    go.transform.position = bank;
    go.transform.rotation = UnityEngine.Quaternion.LookRotation(dirToRiver + new UnityEngine.Vector3(0f, -0.12f, 0f));
    log.Append(shot(cam2, "07_endless_river")).Append('\n');
}
UnityEngine.Object.DestroyImmediate(go);
return log.ToString();
