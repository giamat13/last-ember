using UnityEditor; using UnityEngine; using System.Text; using System.Linq;
public static class Inspect {
  public static string Run() {
    var sb = new StringBuilder();
    string[] ids = {"antler_pick","basket","bone_awl","bone_hook","bone_needle","digging_stick","ember_carrier","fishing_rod","rope","sharp_stone","spear","splint","stone_axe","stone_spear","string","torch","stick","stone","grass","bone","antler","birch_bark","tinder_fungus","sinew","hide"};
    foreach (var id in ids) {
      var it = AssetDatabase.LoadAssetAtPath<LastEmber.Crafting.ItemDefinition>($"Assets/_Game/Data/Items/Item_{id}.asset");
      sb.Append($"{id}: held p{it.heldPosition} e{it.heldEuler} s{it.heldScale} | ");
      foreach (var mf in it.worldPrefab.GetComponentsInChildren<MeshFilter>(true)) {
        var m = mf.sharedMesh; var mr = mf.GetComponent<MeshRenderer>();
        sb.Append($"[{mf.name} {m.name} sub{m.subMeshCount} tri{m.triangles.Length/3} b{m.bounds.size.ToString("F3")} lp{mf.transform.localPosition} le{mf.transform.localEulerAngles} ls{mf.transform.localScale.x:F2} mats:{string.Join(",", mr.sharedMaterials.Select(x=>x?x.name:"-"))}] ");
      }
      sb.AppendLine();
    }
    return sb.ToString();
  }
}
