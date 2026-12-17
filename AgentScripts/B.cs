using UnityEngine; using UnityEditor;
public static class BB { public static string Go() { var m = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Models/Animals/SM_Bird.fbx"); string s="";
 foreach (var f in m.GetComponentsInChildren<MeshFilter>(true)) s += f.name+" rot="+f.transform.localRotation.eulerAngles+" scl="+f.transform.localScale+" b="+f.sharedMesh.bounds.min.ToString("F3")+f.sharedMesh.bounds.max.ToString("F3")+" | ";
 return s; } }
