using UnityEditor;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Crafting;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Legendary animals (#79): a white mammoth and an old scarred brown bear, one of each per world.
    /// Each is a bigger, tougher copy of its kind and leaves a prize that exists only once in the world.
    /// No sabre-tooth: there were none in Ice-Age Europe 15,000 years ago (and no cave bear: gone ~24,000 years ago).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>Data step: the two prizes (so the item database lists them).</summary>
        private static void BuildLegendItems(Build b)
        {
            ItemDefinition Prize(string id, string name, float kg, Color color)
            {
                var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
                it.id = id; it.displayName = name; it.category = ItemCategory.Material;
                it.weightKg = kg; it.maxStack = 1; it.iconColor = color; it.damage = 1f; it.heldPosition = Vector3.zero;
                it.description = "There is only one in the world."; it.isSkin = id == "white_hide";
                b.items[id] = it;
                return it;
            }
            Prize("white_hide", "White mammoth hide", 9f, new Color(0.9f, 0.88f, 0.82f));
            Prize("old_bear_claw", "Old bear's claw", 0.1f, new Color(0.25f, 0.2f, 0.16f));
        }

        /// <summary>A copy of a baked material with its colour map taken off, so the fur shows the given colour (white cannot come from tinting brown).</summary>
        private static Material Recoloured(Material source, string name, Color color)
        {
            var m = new Material(source);
            m.SetTexture("_BaseMap", null);
            m.SetColor("_BaseColor", color);
            return BuildUtil.SaveAsset(m, $"{ModelMatDir}/M_{name}.mat");
        }

        /// <summary>Item step: the prizes lying on the ground.</summary>
        private static void BuildLegendItemPrefabs(Build b)
        {
            void Ground(string id, string fbx, string mesh, Material mat, float scale)
            {
                var item = b.items[id];
                var go = new GameObject("PF_Item_" + id);
                var part = BlenderPart(fbx, mesh, "Mesh", go.transform, new[] { mat }, false);
                part.transform.localScale *= scale;
                var bounds = LocalBounds(part);
                var c = go.AddComponent<BoxCollider>();
                c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
                var wi = go.AddComponent<LastEmber.World.WorldItem>();
                wi.item = item; wi.count = 1;
                item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_{id}.prefab");
                EditorUtility.SetDirty(item);
            }
            Ground("white_hide", "Items/SM_Item_Hide.fbx", "SM_Item_Hide", Recoloured(BuiltMaterial("Item_Hide"), "Item_WhiteHide", new Color(0.92f, 0.9f, 0.84f)), 1.8f);
            Ground("old_bear_claw", "Items/SM_Item_Bone.fbx", "SM_Item_Bone", Tinted("Item_Bone", "Item_OldBearClaw", new Color(0.45f, 0.38f, 0.3f)), 1.5f);
        }

        /// <summary>A legend's definition: its kind's, stronger, with the prize added to what butchering gives.</summary>
        private static AnimalDefinition LegendDefinition(Build b, AnimalDefinition kind, string id, string name, float health, float damage, string prize)
        {
            var d = BuildUtil.LoadOrCreate<AnimalDefinition>($"{DataDir}/Animals/Animal_{id}.asset");
            EditorUtility.CopySerialized(kind, d);
            d.name = "Animal_" + id;
            d.id = id; d.displayName = name; d.health = health; d.attackDamage = damage;
            var drops = new System.Collections.Generic.List<ItemAmount>(kind.drops) { new ItemAmount { item = b.items[prize], count = 1 } };
            d.drops = drops.ToArray();
            d.coldSeasonDrops = new ItemAmount[0];
            EditorUtility.SetDirty(d);
            return d;
        }

        /// <summary>The mammoth's own coat with the brown taken out (Tools/make_white_mammoth.py).</summary>
        private static Material WhiteMammothFur() => BuildUtil.BakedMaterial($"{ModelMatDir}/M_WhiteMammoth.mat",
            AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelTexDir}/T_WhiteMammoth_BaseColor.png"),
            AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelTexDir}/T_Mammoth_Normal.png"), 1f, false);

        private static Material WhiteMammothLocks() => FurCards("Fur_Cards_White", new Color(0.9f, 0.88f, 0.82f));

        /// <summary>A copy of a kind's prefab: its own definition, size and fur.</summary>
        private static GameObject LegendPrefab(GameObject kind, AnimalDefinition def, string name, float scale, Material fur, System.Action<GameObject> extra = null, Material locks = null)
        {
            var root = Object.Instantiate(kind);
            root.name = "PF_" + name;
            BuildUtil.Set(root.GetComponent<AnimalBrain>(), "definition", def);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue; // the on-fire effect keeps its own look
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = i == 0 ? fur : locks != null ? locks : mats[i]; // locks: the loose hair, a material of its own
                r.sharedMaterials = mats;
            }
            extra?.Invoke(root);
            root.transform.localScale = Vector3.one * scale; // bigger animal, bigger snow prints (SnowTracks uses the scale)
            return BuildUtil.SavePrefab(root, $"{PrefabDir}/Animals/PF_{name}.prefab");
        }

        /// <summary>Three pale claw scars lying flat on the left side of the bear's face (thin strips laid onto the fur, found by casting at the head mesh).</summary>
        private static void AddScars(GameObject bear)
        {
            Transform head = null;
            foreach (var t in bear.GetComponentsInChildren<Transform>(true)) if (t.name == "SK_Bear_Head_Socket") head = t;
            var skin = bear.GetComponentInChildren<SkinnedMeshRenderer>();
            if (head == null || skin == null) { Debug.LogWarning("[LastEmber] Old bear: no head for the scars"); return; }
            // the rigged bear is one skinned mesh: cast at a still copy of it, around the head
            var posed = new Mesh();
            skin.BakeMesh(posed, true);
            var probe = skin.gameObject.AddComponent<MeshCollider>();
            probe.sharedMesh = posed;
            var mat = Recoloured(BlenderMaterial("Bear"), "BearScar", new Color(0.55f, 0.42f, 0.38f));
            var bounds = new Bounds(head.position + bear.transform.forward * 0.15f, new Vector3(0.45f, 0.4f, 0.4f));
            for (int i = 0; i < 3; i++)
            {
                // aim from the left at the cheek, a little apart each, like one swipe of a paw
                var from = new Vector3(bounds.min.x - 0.5f, bounds.center.y + 0.05f - i * 0.035f, bounds.center.z + 0.03f + i * 0.015f);
                if (!probe.Raycast(new Ray(from, Vector3.right), out var hit, 2f)) continue;
                var scar = GameObject.CreatePrimitive(PrimitiveType.Quad);
                scar.name = "Scar_" + i;
                Object.DestroyImmediate(scar.GetComponent<Collider>());
                scar.GetComponent<Renderer>().sharedMaterial = mat;
                scar.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var along = Vector3.ProjectOnPlane(Quaternion.Euler(-35f, 0f, 0f) * Vector3.forward, hit.normal).normalized;
                scar.transform.SetPositionAndRotation(hit.point + hit.normal * 0.004f, Quaternion.LookRotation(-hit.normal, along));
                scar.transform.localScale = new Vector3(0.012f, 0.13f, 1f);
                scar.transform.SetParent(head, true);
            }
            Object.DestroyImmediate(probe);
            Object.DestroyImmediate(posed);
        }

        /// <summary>Animal step, after the bear and mammoth: the two legends for the spawner.</summary>
        private static AnimalBrain[] BuildLegends(Build b)
        {
            var mammothKind = AssetDatabase.LoadAssetAtPath<AnimalDefinition>(DataDir + "/Animals/Animal_Mammoth.asset");
            var white = LegendDefinition(b, mammothKind, "white_mammoth", "White mammoth", 2400f, 80f, "white_hide");
            var whitePrefab = LegendPrefab(b.mammothPrefab, white, "WhiteMammoth", 1.2f, WhiteMammothFur(), locks: WhiteMammothLocks());

            var oldBear = LegendDefinition(b, b.bear, "old_bear", "Old scarred bear", 280f, 45f, "old_bear_claw");
            oldBear.hurtSound = "roar";
            var greyFur = Tinted("Bear", "OldBear", new Color(1.25f, 1.2f, 1.12f)); // greying with age
            var bearPrefab = LegendPrefab(b.bearPrefab, oldBear, "OldBear", 1.25f, greyFur, AddScars);
            return new[] { whitePrefab.GetComponent<AnimalBrain>(), bearPrefab.GetComponent<AnimalBrain>() };
        }
    }
}
