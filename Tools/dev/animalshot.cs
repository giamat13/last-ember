// Play mode: put a hare and a wolf on the ground in front of the camera (brains off) and photograph them, no HUD.
var cam = UnityEngine.Camera.main;
string dir = System.IO.Path.GetFullPath("Screenshots");
var fwd = cam.transform.forward; fwd.y = 0f; fwd.Normalize();
var right = UnityEngine.Vector3.Cross(UnityEngine.Vector3.up, fwd);
UnityEngine.GameObject Put(string path, float dist, float side, float yaw)
{
    var pf = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);
    var p = cam.transform.position + fwd * dist + right * side + UnityEngine.Vector3.up * 50f;
    if (UnityEngine.Physics.Raycast(p, UnityEngine.Vector3.down, out var hit, 200f, ~0, UnityEngine.QueryTriggerInteraction.Ignore)) p = hit.point;
    var go = UnityEngine.Object.Instantiate(pf, p, UnityEngine.Quaternion.LookRotation(UnityEngine.Quaternion.Euler(0, yaw, 0) * fwd));
    foreach (var mb in go.GetComponentsInChildren<UnityEngine.MonoBehaviour>()) mb.enabled = false;
    var ag = go.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (ag) ag.enabled = false;
    return go;
}
var a = Put("Assets/_Game/Prefabs/Animals/PF_Wolf.prefab", 3.2f, 0.7f, 100f);
var b = Put("Assets/_Game/Prefabs/Animals/PF_Hare.prefab", 2.2f, -0.9f, -70f);
var ui = UnityEngine.Object.FindAnyObjectByType<LastEmber.UI.UIRoot>();
var hands = cam.transform.Find("Hands");
if (hands) hands.gameObject.SetActive(false);
int w = 1920, h = 1080;
var rt = new UnityEngine.RenderTexture(w, h, 24, UnityEngine.RenderTextureFormat.ARGB32, UnityEngine.RenderTextureReadWrite.sRGB);
cam.targetTexture = rt; cam.Render();
UnityEngine.RenderTexture.active = rt;
var tex = new UnityEngine.Texture2D(w, h, UnityEngine.TextureFormat.RGB24, false);
tex.ReadPixels(new UnityEngine.Rect(0, 0, w, h), 0, 0); tex.Apply();
string path = System.IO.Path.Combine(dir, "30_animals.png");
System.IO.File.WriteAllBytes(path, UnityEngine.ImageConversion.EncodeToPNG(tex));
cam.targetTexture = null; UnityEngine.RenderTexture.active = null;
UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
if (hands) hands.gameObject.SetActive(true);
UnityEngine.Object.Destroy(a); UnityEngine.Object.Destroy(b);
return path;
