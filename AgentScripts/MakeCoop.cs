using UnityEngine;
using UnityEditor;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
var cc = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/PF_Player.prefab").GetComponent<CharacterController>();
string log = $"cc center {cc.center} h {cc.height} r {cc.radius}\n";
System.IO.Directory.CreateDirectory("Assets/_Game/Prefabs/Net");

// Placeholder body until the real human model exists (listed in PROGRESS placeholders).
var avatar = new GameObject("PF_CoopPlayer");
avatar.AddComponent<NetworkObject>();
var nt = avatar.AddComponent<NetworkTransform>();
nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
nt.SyncRotAngleX = nt.SyncRotAngleZ = false;
var body = new GameObject("Body"); body.transform.SetParent(avatar.transform, false);
var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Prefabs/Net/M_CoopPlaceholder.mat");
if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); mat.color = new Color(0.42f, 0.31f, 0.22f); AssetDatabase.CreateAsset(mat, "Assets/_Game/Prefabs/Net/M_CoopPlaceholder.mat"); }
void Part(PrimitiveType t, string n, Vector3 pos, Vector3 scale) {
  var g = GameObject.CreatePrimitive(t); g.name = n; Object.DestroyImmediate(g.GetComponent<Collider>());
  g.transform.SetParent(body.transform, false); g.transform.localPosition = pos; g.transform.localScale = scale;
  g.GetComponent<MeshRenderer>().sharedMaterial = mat; }
Part(PrimitiveType.Capsule, "Torso", new Vector3(0, 0.8f, 0), new Vector3(0.45f, 0.75f, 0.3f));
Part(PrimitiveType.Sphere, "Head", new Vector3(0, 1.58f, 0.02f), new Vector3(0.24f, 0.27f, 0.25f));
var ca = avatar.AddComponent<LastEmber.Net.CoopAvatar>();
var so = new SerializedObject(ca); so.FindProperty("body").objectReferenceValue = body; so.ApplyModifiedPropertiesWithoutUndo();
var avatarPrefab = PrefabUtility.SaveAsPrefabAsset(avatar, "Assets/_Game/Prefabs/Net/PF_CoopPlayer.prefab");
Object.DestroyImmediate(avatar);

var coop = new GameObject("PF_Coop");
var utp = coop.AddComponent<UnityTransport>();
var nm = coop.AddComponent<NetworkManager>();
nm.NetworkConfig = new NetworkConfig { NetworkTransport = utp, PlayerPrefab = avatarPrefab, EnableSceneManagement = false };
coop.AddComponent<LastEmber.Net.CoopSession>();
var coopPrefab = PrefabUtility.SaveAsPrefabAsset(coop, "Assets/_Game/Prefabs/Net/PF_Coop.prefab");
Object.DestroyImmediate(coop);

var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Game/Scenes/MainMenu.unity");
var menu = Object.FindFirstObjectByType<LastEmber.UI.MainMenuUI>();
var mso = new SerializedObject(menu); mso.FindProperty("coopPrefab").objectReferenceValue = coopPrefab.GetComponent<LastEmber.Net.CoopSession>(); mso.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
AssetDatabase.SaveAssets();
log += $"avatar hash {avatarPrefab.GetComponent<NetworkObject>().PrefabIdHash} menu set {menu != null}";
return log;
