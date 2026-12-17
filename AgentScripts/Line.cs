using UnityEngine; using LastEmber.World; using LastEmber.Player;
public static class BirdLine { public static string Go() {
 var ctx = PlayerContext.Local; var f = Object.FindFirstObjectByType<BirdFlocks>();
 var kinds = (Bird[])typeof(BirdFlocks).GetField("kinds", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(f);
 var fw = ctx.Camera.transform.forward; fw.y=0; fw.Normalize(); var right = Vector3.Cross(Vector3.up, fw);
 var origin = ctx.transform.position + fw*40f + Vector3.up*3f; // away from the player, in the air, no grass
 for (int i=0;i<kinds.Length;i++) { var b = Object.Instantiate(kinds[i]); b.Perch(origin + right*(i-2)*0.45f, 180f+25f); b.enabled=false; }
 var go = new GameObject("tmpcam"); var c = go.AddComponent<Camera>(); c.fieldOfView = 30; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.55f,0.65f,0.75f);
 go.transform.position = origin - fw*2.2f + Vector3.up*0.35f; go.transform.LookAt(origin + Vector3.up*0.15f);
 var rt = new RenderTexture(1200,500,24); c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
 var t = new Texture2D(1200,500); t.ReadPixels(new Rect(0,0,1200,500),0,0); t.Apply(); System.IO.File.WriteAllBytes("Screenshots/bird_kinds.png", t.EncodeToPNG());
 RenderTexture.active=null; Object.Destroy(go); return "ok "+kinds.Length; } }
