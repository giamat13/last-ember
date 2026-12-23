using UnityEditor;
using UnityEngine;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    public static partial class PrototypeBuilder
    {
        /// <summary>Reeds and pondweed from Blender (le_lake.py) for the lake biome, put into the world settings.</summary>
        public static void BuildLakePlants(WorldGenSettings s)
        {
            s.reedsPrefab = LakePlant("Reeds", new[] { 0.12f, 0.04f, 0.01f }, true);
            s.pondweedPrefab = LakePlant("Pondweed", new[] { 0.1f, 0.035f, 0.012f }, false);
            EditorUtility.SetDirty(s);
        }

        /// <summary>For batch mode (-executeMethod): lake plants into the default world settings only.</summary>
        public static void BuildLakePlantsOnly()
        {
            var s = AssetDatabase.LoadAssetAtPath<WorldGenSettings>("Assets/_Game/Data/World/WG_Default.asset");
            BuildLakePlants(s);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Walk-through plant: three LODs, no collider (reeds bend away, weed is soft).</summary>
        private static GameObject LakePlant(string name, float[] lodHeights, bool shadows)
        {
            string fbx = $"Plants/SM_{name}.fbx";
            var root = new GameObject("PF_" + name);
            // pondweed is under water: no wind there
            var mats = new[] { name == "Reeds" ? WildMaterial(name, 0.35f) : BlenderMaterial(name) };
            var lods = new Renderer[3][];
            for (int l = 0; l < 3; l++)
                lods[l] = new[] { BlenderPart(fbx, $"_LOD{l}", $"SM_{name}_LOD{l}", root.transform, mats, shadows && l == 0).GetComponent<Renderer>() };
            BuildUtil.AddLods(root, lods, lodHeights);
            return BuildUtil.SavePrefab(root, PrefabDir + "/World/PF_" + name + ".prefab");
        }
    }
}
