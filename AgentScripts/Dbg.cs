using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using LastEmber.Crafting;
using LastEmber.Player;

// Preview of #164: the first-person hands making each recipe at a few points of the work (edit mode, no play).
public static class Dbg
{
    static Transform FindDeep(Transform t, string n) { if (t.name == n) return t; foreach (Transform c in t) { var r = FindDeep(c, n); if (r) return r; } return null; }

    public static string Run(string ids, string stagesCsv, string outName, float phase, string pose)
    {
        var recipes = ids.Split(',');
        var stages = stagesCsv.Split(',').Select(float.Parse).ToArray();
        const int W = 400, H = 250; string dbgs = "";
        var sheet = new Texture2D(W * stages.Length, H * recipes.Length, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave };
        for (int ri = 0; ri < recipes.Length; ri++)
        for (int si = 0; si < stages.Length; si++)
        {
            var r = AssetDatabase.LoadAssetAtPath<RecipeDefinition>($"Assets/_Game/Data/Recipes/Recipe_{recipes[ri]}.asset");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/PF_Player.prefab"));
            var cam = player.GetComponentInChildren<Camera>();
            var hands = player.GetComponentInChildren<FirstPersonHands>();
            var shapes = (WorkShape[])typeof(FirstPersonHands).GetField("workShapes", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(hands);
            var elbow = (Vector3)typeof(FirstPersonHands).GetField("elbow", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(hands);
            var shape = shapes.First(s => s.motion == r.motion);
            if (!string.IsNullOrEmpty(pose))
            {
                var f = pose.Split(',').Select(float.Parse).ToArray();
                shape.rightPose = new Vector3(f[0], f[1], f[2]); shape.rightPoseEuler = new Vector3(f[3], f[4], f[5]);
                shape.leftPose = new Vector3(f[6], f[7], f[8]); shape.leftPoseEuler = new Vector3(f[9], f[10], f[11]);
            }
            float stroke = shape.blow ? FirstPersonHands.Blow(phase, 0.3f, 0.5f, 0.5f) : Mathf.Sin(phase * Mathf.PI * 2f);
            float loop = shape.blow ? 0f : Mathf.Cos(phase * Mathf.PI * 2f);
            void PoseArm(Transform arm, Vector3 off, Vector3 eul)
            {
                var rest = arm.localPosition; var restRot = arm.localRotation;
                var rot = Quaternion.Euler(eul) * restRot;
                arm.localRotation = rot;
                arm.localPosition = rest + off + restRot * elbow - rot * elbow;
            }
            var ra = FindDeep(player.transform, "RightArm"); var la = FindDeep(player.transform, "LeftArm");
            PoseArm(ra, shape.rightPose + shape.rightStroke * stroke + shape.rightCircle * loop, shape.rightPoseEuler + shape.rightStrokeEuler * stroke);
            PoseArm(la, shape.leftPose + shape.leftStroke * stroke, shape.leftPoseEuler + shape.leftStrokeEuler * stroke);
            var anchors = new[] { FindDeep(player.transform, "LeftHandAnchor"), FindDeep(player.transform, "HandAnchor") };
            float k = stages[si];
            foreach (var p in r.pieces)
            {
                float t = p.Local(k);
                if (t < 0f || p.model == null) continue;
                var anchor = anchors[p.hand == CraftHand.Left ? 0 : 1];
                var go = (GameObject)Object.Instantiate(p.model, anchor);
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
                foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
                go.transform.localRotation = Quaternion.Euler(p.euler); go.transform.localScale = Vector3.one * p.scale; go.transform.localPosition = Vector3.zero;
                var place = p.position;
                if (HeldItemPose.TryLocalBounds(go.transform, anchor, out var b)) place -= b.center;
                if (!string.IsNullOrEmpty(p.part)) foreach (Transform ch in go.transform) ch.gameObject.SetActive(ch.name == p.part);
                go.transform.localPosition = place + p.comeFrom * p.Away(t);
                if (p.reveal) { var axis = go.transform.TransformDirection(p.revealAxis); foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) new MeshReveal(mf, axis).Show(p.Revealed(t)); }
                if (p.carve) foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>()) for (int i = 0; i < s.sharedMesh.blendShapeCount; i++) s.SetBlendShapeWeight(i, 100f * (1f - t));
                // a skinned mesh is not skinned until the player loop runs: bake it for this still
                foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var baked = new Mesh(); s.BakeMesh(baked, true);
                    s.gameObject.AddComponent<MeshFilter>().sharedMesh = baked; s.gameObject.AddComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials; s.enabled = false;
                }
            }
            foreach (var rr in player.GetComponentsInChildren<Renderer>()) if (rr.name.Contains("Mesh") || rr.transform.parent.name.Contains("Craft")) dbgs += rr.name + " " + rr.gameObject.activeInHierarchy + " " + rr.enabled + " " + cam.transform.InverseTransformPoint(rr.bounds.center).ToString("F2") + " ext " + rr.bounds.extents.ToString("F2") + " | ";
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.3f; sun.transform.rotation = Quaternion.Euler(35f, 160f, 0f);
            RenderSettings.ambientLight = new Color(0.5f, 0.5f, 0.52f);
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.66f); cam.cullingMask = ~0;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            sheet.SetPixels(si * W, (recipes.Length - 1 - ri) * H, W, H, tex.GetPixels());
            RenderTexture.active = null;
        }
        Directory.CreateDirectory("Screenshots/Craft");
        File.WriteAllBytes($"Screenshots/Craft/{outName}.png", sheet.EncodeToPNG());
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        return dbgs;
    }
}
