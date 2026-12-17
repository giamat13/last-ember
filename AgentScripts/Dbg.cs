using UnityEngine; using LastEmber.World; using LastEmber.Player;
public static class BirdDbg { public static string Go() {
 var ctx = PlayerContext.Local; var cam = ctx.Camera; string s="";
 foreach (var b in Object.FindObjectsByType<Bird>(FindObjectsSortMode.None)) { if(!b.gameObject.activeInHierarchy) continue;
  var v = cam.WorldToViewportPoint(b.transform.position); s += $"[{b.transform.position.x-ctx.transform.position.x:0},{b.transform.position.y-ctx.transform.position.y:0.0},{b.transform.position.z-ctx.transform.position.z:0} vp {v.x:0.00},{v.y:0.00},{v.z:0} fly={b.IsFlying}] "; }
 return s; } }
