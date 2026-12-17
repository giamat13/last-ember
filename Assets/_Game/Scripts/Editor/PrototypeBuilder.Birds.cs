using LastEmber.World;
using UnityEditor;
using UnityEngine;

namespace LastEmber.EditorTools
{
    /// <summary>The small ground bird of the flocks (#93). Model: Blender/tools/le_bird.py (SM_Bird.fbx: body + two wings).</summary>
    public static partial class PrototypeBuilder
    {
        private sealed class BirdKind
        {
            public string id; public float scale, weight; public bool coldOnly; public int meat, flockMin, flockMax;
            public Color back, belly, head, tail, wing, wingTip, beak, legs;
        }

        // Birds of the Ice Age steppe: ground feeders of open country, in real plumage colours.
        private static readonly BirdKind[] BirdKinds =
        {
            new BirdKind { id = "sparrow", scale = 1f, weight = 4f, meat = 1, flockMin = 4, flockMax = 8,
                back = new Color(0.42f, 0.29f, 0.18f), belly = new Color(0.80f, 0.74f, 0.63f), head = new Color(0.36f, 0.24f, 0.16f), tail = new Color(0.22f, 0.16f, 0.11f),
                wing = new Color(0.40f, 0.28f, 0.17f), wingTip = new Color(0.18f, 0.13f, 0.09f), beak = new Color(0.45f, 0.38f, 0.22f), legs = new Color(0.42f, 0.32f, 0.24f) },
            new BirdKind { id = "bunting", scale = 1.1f, weight = 3f, coldOnly = true, meat = 1, flockMin = 5, flockMax = 10, // snow bunting: white, black wing tips
                back = new Color(0.62f, 0.50f, 0.36f), belly = new Color(0.93f, 0.92f, 0.88f), head = new Color(0.92f, 0.90f, 0.85f), tail = new Color(0.12f, 0.11f, 0.10f),
                wing = new Color(0.90f, 0.89f, 0.85f), wingTip = new Color(0.08f, 0.08f, 0.08f), beak = new Color(0.55f, 0.45f, 0.15f), legs = new Color(0.10f, 0.09f, 0.08f) },
            new BirdKind { id = "thrush", scale = 1.45f, weight = 2.5f, meat = 1, flockMin = 3, flockMax = 6, // fieldfare: grey head, chestnut back, speckled breast
                back = new Color(0.38f, 0.24f, 0.14f), belly = new Color(0.82f, 0.72f, 0.52f), head = new Color(0.50f, 0.52f, 0.54f), tail = new Color(0.10f, 0.09f, 0.08f),
                wing = new Color(0.34f, 0.22f, 0.13f), wingTip = new Color(0.12f, 0.09f, 0.07f), beak = new Color(0.80f, 0.62f, 0.12f), legs = new Color(0.30f, 0.24f, 0.18f) },
            new BirdKind { id = "ptarmigan", scale = 2.1f, weight = 1.5f, coldOnly = true, meat = 2, flockMin = 2, flockMax = 5, // winter grouse, white in snow time
                back = new Color(0.80f, 0.78f, 0.72f), belly = new Color(0.94f, 0.94f, 0.92f), head = new Color(0.72f, 0.66f, 0.58f), tail = new Color(0.10f, 0.09f, 0.08f),
                wing = new Color(0.92f, 0.92f, 0.90f), wingTip = new Color(0.86f, 0.85f, 0.82f), beak = new Color(0.10f, 0.10f, 0.10f), legs = new Color(0.85f, 0.84f, 0.80f) },
            new BirdKind { id = "raven", scale = 2.7f, weight = 1f, meat = 2, flockMin = 1, flockMax = 3,
                back = new Color(0.07f, 0.07f, 0.09f), belly = new Color(0.10f, 0.10f, 0.12f), head = new Color(0.06f, 0.06f, 0.08f), tail = new Color(0.05f, 0.05f, 0.07f),
                wing = new Color(0.08f, 0.08f, 0.10f), wingTip = new Color(0.04f, 0.04f, 0.06f), beak = new Color(0.06f, 0.06f, 0.06f), legs = new Color(0.05f, 0.05f, 0.05f) },
        };

        private static GameObject[] BuildBirds(Build b) => System.Array.ConvertAll(BirdKinds, k => BuildBird(b, k));

        private static GameObject BuildBird(Build b, BirdKind kind)
        {
            // Real plumage colours as vertex colours (the FBX mesh is one part, so no per-part materials).
            const string matPath = ModelMatDir + "/M_BirdVertex.mat";
            var shader = Shader.Find("Last Ember/Hazelnut Vertex Color");
            var vm = AssetDatabase.LoadAssetAtPath<Material>(matPath) ?? BuildUtil.SaveAsset(new Material(shader), matPath);
            vm.SetColor("_BaseColor", Color.white); vm.enableInstancing = true; EditorUtility.SetDirty(vm);
            var mats = new[] { vm };
            var root = new GameObject("PF_Bird_" + kind.id);
            Tint(BlenderPart("Animals/SM_Bird.fbx", "SK_Bird_Body", "Body", root.transform, mats, false), kind.id + "_Body", p => BodyColour(p, kind));
            // wings hinge at the shoulders (the pivots written in le_bird.py)
            Transform Wing(string name, float x)
            {
                var pivot = BuildUtil.Child(name, root.transform, new Vector3(x, 0.1f, 0.012f)).transform;
                Tint(BlenderPart("Animals/SM_Bird.fbx", name, "Mesh", pivot, mats, false), kind.id + "_" + name, p => WingColour(p, kind));
                return pivot;
            }
            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.12f; col.center = new Vector3(0f, 0.08f, 0f);
            var bird = root.AddComponent<Bird>();
            BuildUtil.Set(bird, "wingLeft", Wing("Wing_L", -0.032f));
            BuildUtil.Set(bird, "wingRight", Wing("Wing_R", 0.032f));
            BuildUtil.Set(bird, "meat", b.items["raw_meat"]);
            BuildUtil.Set(bird, "meatCount", kind.meat);
            BuildUtil.Set(bird, "speciesId", kind.id);
            BuildUtil.Set(bird, "weight", kind.weight);
            BuildUtil.Set(bird, "coldOnly", kind.coldOnly);
            BuildUtil.Set(bird, "flockSize", new Vector2Int(kind.flockMin, kind.flockMax));
            root.transform.localScale = Vector3.one * kind.scale;
            BuildUtil.SetLayerRecursive(root, LayerAnimal);
            return BuildUtil.SavePrefab(root, PrefabDir + "/Animals/PF_Bird_" + kind.id + ".prefab");
        }

        // Copies the mesh with vertex colours from where each vertex sits (bird faces +z, y up, metres).
        private static void Tint(GameObject go, string name, System.Func<Vector3, Color> colour)
        {
            var filter = go.GetComponent<MeshFilter>();
            var mesh = Object.Instantiate(filter.sharedMesh);
            mesh.name = "Bird_" + name;
            var v = mesh.vertices;
            var c = new Color[v.Length];
            for (int i = 0; i < v.Length; i++) c[i] = colour(v[i]).linear;
            mesh.colors = c;
            filter.sharedMesh = BuildUtil.SaveAsset(mesh, $"{ModelMatDir}/Bird_{name}.mesh");
        }

        private static float Streak(Vector3 p) => 0.88f + 0.24f * Mathf.PerlinNoise(p.x * 160f + 7f, p.z * 90f + p.y * 40f);

        private static Color BodyColour(Vector3 p, BirdKind k)
        {
            if (p.z > 0.095f && p.y > 0.112f) return k.beak;
            if (p.y < 0.062f && Mathf.Abs(p.x) > 0.008f) return k.legs;
            if (p.y > 0.124f && Mathf.Abs(p.x) > 0.028f && p.z > 0.086f) return new Color(0.02f, 0.02f, 0.02f); // eyes
            if (p.z < -0.075f) return k.tail * Streak(p);
            if (p.z > 0.052f) return p.y < 0.115f ? Color.Lerp(k.belly, k.head, 0.4f) : k.head * Streak(p);
            if (p.y < 0.078f) return k.belly;
            return k.back * Streak(p);
        }

        private static Color WingColour(Vector3 p, BirdKind k) =>
            Color.Lerp(k.wing, k.wingTip, Mathf.Clamp01(Mathf.Abs(p.x) / 0.18f)) * Streak(p);
    }
}
