using System.Linq; using System.Reflection; using UnityEditor; using UnityEngine; using LastEmber.Player;
public static class Axes {
  static Transform F(Transform t, string n) { if (t.name == n) return t; foreach (Transform c in t) { var r = F(c, n); if (r) return r; } return null; }
  public static string Run(string pose) {
    var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/PF_Player.prefab"));
    var cam = player.GetComponentInChildren<Camera>().transform;
    var hands = player.GetComponentInChildren<FirstPersonHands>();
    var elbow = (Vector3)typeof(FirstPersonHands).GetField("elbow", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(hands);
    var f = pose.Split(',').Select(float.Parse).ToArray();
    void P(Transform arm, Vector3 off, Vector3 eul) { var rest = arm.localPosition; var rr = arm.localRotation; var rot = Quaternion.Euler(eul) * rr; arm.localRotation = rot; arm.localPosition = rest + off + rr * elbow - rot * elbow; }
    P(F(player.transform,"RightArm"), new Vector3(f[0],f[1],f[2]), new Vector3(f[3],f[4],f[5]));
    P(F(player.transform,"LeftArm"), new Vector3(f[6],f[7],f[8]), new Vector3(f[9],f[10],f[11]));
    string s = "";
    foreach (var n in new[]{"HandAnchor","LeftHandAnchor"}) { var a = F(player.transform, n);
      s += $"{n} pos {cam.InverseTransformPoint(a.position).ToString("F3")} right {cam.InverseTransformDirection(a.right).ToString("F2")} up {cam.InverseTransformDirection(a.up).ToString("F2")} fwd {cam.InverseTransformDirection(a.forward).ToString("F2")}\n"; }
    if (f.Length > 12) { var a = F(player.transform, "LeftHandAnchor");
      foreach (var k in new[]{12, 15}) { if (f.Length < k + 3) break; var dirCam = new Vector3(f[k],f[k+1],f[k+2]).normalized;
        var w = cam.TransformDirection(dirCam); var local = Quaternion.Inverse(a.rotation) * Quaternion.LookRotation(w, cam.up);
        s += $"dir {dirCam.ToString("F2")} -> local euler {local.eulerAngles.ToString("F1")} localDir {a.InverseTransformDirection(w).ToString("F3")}\n"; } }
    Object.DestroyImmediate(player); return s;
  }
}
