using UnityEditor;
using UnityEngine;
using LastEmber.Crafting;

namespace LastEmber.EditorTools
{
    /// <summary>The carried wolf (the bag item "Your wolf"): a model of the pup so it shows in your hand.</summary>
    public static partial class PrototypeBuilder
    {
        private const string WolfItemAsset = "Assets/_Game/Data/Items/Item_wolf_pup.asset";
        private const string PupPrefabAsset = "Assets/_Game/Prefabs/Animals/PF_WolfPup.prefab";

        /// <summary>The pup without its brain, agent and colliders. Dropped, it only lives a moment: the spawner puts the real pup back.</summary>
        private static void BuildWolfItemPrefab(ItemDefinition item, GameObject pup)
        {
            var go = Object.Instantiate(pup);
            go.name = "PF_Item_wolf_pup";
            foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0; // not an animal any more

            var bounds = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                if (!(r is ParticleSystemRenderer)) bounds.Encapsulate(r.bounds);
            float scale = Mathf.Max(0.01f, go.transform.lossyScale.x);
            var box = go.AddComponent<BoxCollider>();
            box.center = (bounds.center - go.transform.position) / scale;
            box.size = bounds.size / scale;
            var wi = go.AddComponent<LastEmber.World.WorldItem>();
            wi.item = item; wi.count = 1;

            item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_wolf_pup.prefab");
            item.heldPosition = new Vector3(0f, -0.12f, 0.2f);
            EditorUtility.SetDirty(item);
        }

        [MenuItem("Last Ember/Build Wolf Item")]
        public static void BuildWolfItem()
        {
            BuildWolfItemPrefab(AssetDatabase.LoadAssetAtPath<ItemDefinition>(WolfItemAsset), AssetDatabase.LoadAssetAtPath<GameObject>(PupPrefabAsset));
            AssetDatabase.SaveAssets();
        }
    }
}
