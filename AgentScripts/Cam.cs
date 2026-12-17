using UnityEngine; using LastEmber.World; using LastEmber.Player; using LastEmber.AI;
public static class BirdCam {
 static void Shot(Vector3 at, string path) {
  var go = new GameObject("tmpcam"); var c = go.AddComponent<Camera>(); c.fieldOfView = 35; c.nearClipPlane = 0.05f;
  var ctx = PlayerContext.Local; var dir = (ctx.transform.position - at); dir.y = 0; dir.Normalize();
  go.transform.position = at + dir*0.35f + Vector3.up*0.55f; go.transform.LookAt(at + Vector3.up*0.05f);
  var rt = new RenderTexture(900,600,24); c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
  var t = new Texture2D(900,600); t.ReadPixels(new Rect(0,0,900,600),0,0); t.Apply(); System.IO.File.WriteAllBytes(path, t.EncodeToPNG());
  RenderTexture.active = null; Object.Destroy(go); Object.Destroy(rt); }
 public static string Alive() { Bird pick=null; float best=999; var p = PlayerContext.Local.transform.position;
  foreach (var b in Object.FindObjectsByType<Bird>(FindObjectsSortMode.None)) { if(!b.gameObject.activeInHierarchy||b.IsFlying) continue; float d=(b.transform.position-p).magnitude; if(d<best&&d>10){best=d;pick=b;} }
  if(pick==null) return "none"; Shot(pick.transform.position, "Screenshots/bird_alive.png"); return "ok "+best; }
 public static string Kill() { Bird pick=null; float best=999; var p = PlayerContext.Local.transform.position;
  foreach (var b in Object.FindObjectsByType<Bird>(FindObjectsSortMode.None)) { if(!b.gameObject.activeInHierarchy||b.IsFlying) continue; float d=(b.transform.position-p).magnitude; if(d<best&&d>10){best=d;pick=b;} }
  if(pick==null) return "none"; pick.TakeHit(new HitInfo{Damage=10}); Shot(pick.transform.position, "Screenshots/bird_dead.png"); return "dead " + pick.GetDisplayName(PlayerContext.Local)+" / "+pick.GetActionLabel(PlayerContext.Local); }
}
