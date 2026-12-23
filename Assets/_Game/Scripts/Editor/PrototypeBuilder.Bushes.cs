using LastEmber.Crafting;
using LastEmber.World;
using UnityEditor;
using UnityEngine;

namespace LastEmber.EditorTools
{
    /// <summary>Rebuilds only the low bushes and the nettle (#101: three detail levels), and gives the mammoths a vital spot (#51).</summary>
    public static partial class PrototypeBuilder
    {
        public static void BuildBushesOnly()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            var b = new Build { db = db };
            foreach (var it in db.items) if (it != null) b.items[it.id] = it;
            BuildBush(b);
            BuildNettle(b);
            foreach (var f in FruitPlants)
                if (f.kind == FruitKinds.Raspberry || f.kind == FruitKinds.Blackberry) FruitPlant(b, f);
            foreach (var name in new[] { "PF_Mammoth", "PF_WhiteMammoth" }) AddMammothVitalSpot($"{PrefabDir}/Animals/{name}.prefab");
            AssetDatabase.SaveAssets();
        }

        private static void AddMammothVitalSpot(string path)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == MammothHead && t.Find("VitalSpot") == null)
                {
                    MammothVitalSpot(t);
                    BuildUtil.SetLayerRecursive(t.gameObject, LayerAnimal);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    break;
                }
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
