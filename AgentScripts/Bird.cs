using UnityEngine; using LastEmber.World; using LastEmber.Player;
public static class BirdShot { public static string Go() {
 var ctx = PlayerContext.Local; if (ctx==null) return "no player";
 var f = Object.FindObjectOfType<BirdFlocks>(); var fw = ctx.Camera.transform.forward; fw.y=0; fw.Normalize();
 f.TrySpawnDebug(ctx.transform.position + fw*16f, out var e); return "ok "+e+" birds="+Object.FindObjectsOfType<Bird>().Length; } }
