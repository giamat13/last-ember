using UnityEngine; using LastEmber.World;
public static class BirdMat { public static string Go() {
 foreach (var b in Object.FindObjectsByType<Bird>(FindObjectsSortMode.None)) foreach (var r in b.GetComponentsInChildren<MeshRenderer>(true)) {
  var m = new Material(r.sharedMaterial); m.SetColor("_BaseColor", new Color(0.3f,0.22f,0.15f)); r.sharedMaterials = new[]{m}; }
 return "swapped"; } }
