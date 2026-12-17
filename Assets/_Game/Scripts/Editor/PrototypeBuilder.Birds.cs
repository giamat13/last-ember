using LastEmber.World;
using UnityEngine;

namespace LastEmber.EditorTools
{
    /// <summary>The small ground bird of the flocks (#93). Model: Blender/tools/le_bird.py (SM_Bird.fbx: body + two wings).</summary>
    public static partial class PrototypeBuilder
    {
        private static GameObject BuildBird()
        {
            var mats = new[]
            {
                BuildUtil.LitMaterial($"{ModelMatDir}/M_BirdPlumage.mat", new Color(0.30f, 0.25f, 0.19f), null, 0.1f),
                BuildUtil.LitMaterial($"{ModelMatDir}/M_BirdBelly.mat", new Color(0.78f, 0.74f, 0.66f), null, 0.1f),
                BuildUtil.LitMaterial($"{ModelMatDir}/M_BirdDark.mat", new Color(0.04f, 0.035f, 0.03f), null, 0.3f),
            };
            var root = new GameObject("PF_Bird");
            BlenderPart("Animals/SM_Bird.fbx", "SK_Bird_Body", "Body", root.transform, mats, false);
            // wings hinge at the shoulders (the pivots written in le_bird.py)
            Transform Wing(string name, float x)
            {
                var pivot = BuildUtil.Child(name, root.transform, new Vector3(x, 0.1f, 0.012f)).transform;
                BlenderPart("Animals/SM_Bird.fbx", name, "Mesh", pivot, mats, false);
                return pivot;
            }
            var bird = root.AddComponent<Bird>();
            BuildUtil.Set(bird, "wingLeft", Wing("Wing_L", -0.032f));
            BuildUtil.Set(bird, "wingRight", Wing("Wing_R", 0.032f));
            return BuildUtil.SavePrefab(root, PrefabDir + "/Animals/PF_Bird.prefab");
        }
    }
}
