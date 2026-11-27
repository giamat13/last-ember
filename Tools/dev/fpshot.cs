// Play mode: photograph the first-person view without the HUD (to judge the arms and the held item).
var cam = UnityEngine.Camera.main;
string dir = System.IO.Path.GetFullPath("Screenshots");
int w = 1920, h = 1080;
var rt = new UnityEngine.RenderTexture(w, h, 24, UnityEngine.RenderTextureFormat.ARGB32, UnityEngine.RenderTextureReadWrite.sRGB);
var prev = cam.targetTexture;
cam.targetTexture = rt; cam.Render();
UnityEngine.RenderTexture.active = rt;
var tex = new UnityEngine.Texture2D(w, h, UnityEngine.TextureFormat.RGB24, false);
tex.ReadPixels(new UnityEngine.Rect(0, 0, w, h), 0, 0); tex.Apply();
string path = System.IO.Path.Combine(dir, "29_fp_arms.png");
System.IO.File.WriteAllBytes(path, UnityEngine.ImageConversion.EncodeToPNG(tex));
cam.targetTexture = prev; UnityEngine.RenderTexture.active = null;
UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
return path;
