using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastEmber.EditorTools
{
    /// <summary>Rare prizes (RarePrizes.cs): the New Year meteorite and its crater, the moon amulet, the eclipse
    /// handprints and the hearth stones. Models from Blender/tools/le_rare.py.</summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>Data step: the prize items, and the rarity of the legends' prizes (the figurine's is set where it is made).</summary>
        private static void BuildRareItems(Build b)
        {
            ItemDefinition Prize(string id, string name, float kg, Color icon, Rarity rarity, string text)
            {
                var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
                it.id = id; it.displayName = name; it.category = ItemCategory.Material; it.weightKg = kg; it.maxStack = 1;
                it.iconColor = icon; it.damage = 1f; it.heldPosition = Vector3.zero; it.rarity = rarity; it.description = text;
                b.items[id] = it;
                return it;
            }
            var meteorite = Prize("meteorite", "Star stone", 2.4f, new Color(0.22f, 0.16f, 0.12f), Rarity.VeryRare,
                "Fell burning from the sky as one year turned into the next. Laid by a fire, it burns hotter and longer.");
            meteorite.standsUpright = true; meteorite.flameproof = true;
            var amulet = Prize("moon_amulet", "Moon amulet", 0.03f, new Color(0.9f, 0.88f, 0.8f), Rarity.Rare,
                "A wolf brought it on the night both moons were full. Worn on the neck, wolves wait longer to attack at night.");
            amulet.clothingSlot = ClothingSlot.Neck;
            b.items["white_hide"].rarity = Rarity.VeryRare;
            b.items["old_bear_claw"].rarity = Rarity.VeryRare;
            foreach (var id in new[] { "meteorite", "moon_amulet", "white_hide", "old_bear_claw" })
                EditorUtility.SetDirty(b.items[id]);
        }

        private static void BuildRareItemPrefabs(Build b)
        {
            GameObject Prefab(string id, string model, Material mat)
            {
                var item = b.items[id];
                var go = new GameObject("PF_Item_" + id);
                var part = BlenderPart($"Items/{model}.fbx", model, "Mesh", go.transform, new[] { mat }, false);
                var bounds = LocalBounds(part);
                var c = go.AddComponent<BoxCollider>();
                c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
                var wi = go.AddComponent<World.WorldItem>();
                wi.item = item; wi.count = 1;
                return go;
            }

            // the meteorite: warm cracks glow (emission map), iron glints, and it warms a fire it lies by
            var stoneMat = BlenderMaterial("Item_Meteorite");
            stoneMat.SetFloat("_Metallic", 0.5f);
            stoneMat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelTexDir}/T_Item_Meteorite_Emission.png"));
            stoneMat.EnableKeyword("_EMISSION");
            stoneMat.SetColor("_EmissionColor", new Color(1f, 0.42f, 0.12f) * 1.6f);
            stoneMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(stoneMat);
            var met = Prefab("meteorite", "SM_Item_Meteorite", stoneMat);
            met.AddComponent<FireStone>();
            AddScratchedYears(met);
            b.items["meteorite"].worldPrefab = BuildUtil.SavePrefab(met, $"{PrefabDir}/Items/PF_Item_meteorite.prefab");
            EditorUtility.SetDirty(b.items["meteorite"]);

            var boneMat = BlenderMaterial("Item_MoonAmulet");
            boneMat.SetFloat("_Smoothness", 0.35f); // its colour map has no smoothness in alpha
            EditorUtility.SetDirty(boneMat);
            var amulet = Prefab("moon_amulet", "SM_Item_MoonAmulet", boneMat);
            // the carved side to -Z: the icon camera and the neck (NeckCharm) both look at -Z
            var disc = amulet.GetComponentInChildren<MeshFilter>().transform;
            disc.localRotation = Quaternion.Euler(0f, 180f, 0f) * disc.localRotation;
            var discBounds = LocalBounds(disc.gameObject);
            var box = amulet.GetComponent<BoxCollider>();
            box.center = discBounds.center; box.size = Vector3.Max(discBounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
            b.items["moon_amulet"].worldPrefab = BuildUtil.SavePrefab(amulet, $"{PrefabDir}/Items/PF_Item_moon_amulet.prefab");
            EditorUtility.SetDirty(b.items["moon_amulet"]);
        }

        /// <summary>"2026" struck out and "2027" under it, scratched into the meteorite's flat (knapped) face.</summary>
        private static void AddScratchedYears(GameObject root)
        {
            var part = root.GetComponentInChildren<MeshFilter>();
            var verts = part.sharedMesh.vertices;
            var m = Matrix4x4.TRS(part.transform.localPosition, part.transform.localRotation, part.transform.localScale);
            float zMin = float.MaxValue, zMax = float.MinValue;
            foreach (var v in verts) { var p = m.MultiplyPoint3x4(v); zMin = Mathf.Min(zMin, p.z); zMax = Mathf.Max(zMax, p.z); }
            // the face is the flat side: more vertices lie exactly on it than on the round side
            int onMin = 0, onMax = 0;
            Vector3 sumMin = Vector3.zero, sumMax = Vector3.zero;
            foreach (var v in verts)
            {
                var p = m.MultiplyPoint3x4(v);
                if (p.z < zMin + 0.0012f) { onMin++; sumMin += p; }
                if (p.z > zMax - 0.0012f) { onMax++; sumMax += p; }
            }
            float side = onMax > onMin ? 1f : -1f;
            var centre = side > 0f ? sumMax / Mathf.Max(1, onMax) : sumMin / Mathf.Max(1, onMin);
            Debug.Log($"Meteorite: flat face on the {(side > 0f ? "+Z" : "-Z")} side ({onMin}/{onMax} vertices)");
            var go = new GameObject("Years");
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(centre.x, centre.y, (side > 0f ? zMax : zMin) + side * 0.0006f);
            go.transform.localRotation = side > 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            var text = go.AddComponent<TMPro.TextMeshPro>();
            text.text = "";
            text.fontSize = 0.2f;
            text.lineSpacing = -12f;
            text.alignment = TMPro.TextAlignmentOptions.Center;
            text.characterSpacing = 6f;
            text.color = new Color(0.82f, 0.78f, 0.7f);          // pale scratches in the grey stone
            text.rectTransform.sizeDelta = new Vector2(0.1f, 0.06f);
            text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            var plaque = root.AddComponent<World.YearPlaque>();
            plaque.text = text;
            plaque.format = "<s>{1}</s>\n{0}";
        }

        /// <summary>The polished black stones a fire earns, one per 100 unbroken days, around its ring.</summary>
        private static void AddHearthStones(GameObject root, GameObject pit)
        {
            const string fbx = "Props/SM_Prop_HearthStone.fbx";
            var glossy = BlenderMaterial("Prop_HearthStone");
            glossy.SetFloat("_Smoothness", 1f);
            EditorUtility.SetDirty(glossy);
            string dullPath = $"{ModelMatDir}/M_Prop_HearthStone_Dull.mat";
            var dull = AssetDatabase.LoadAssetAtPath<Material>(dullPath);
            if (dull == null) dull = BuildUtil.SaveAsset(new Material(glossy), dullPath);
            dull.CopyPropertiesFromMaterial(glossy);
            dull.SetFloat("_Smoothness", 0.28f);                 // the fire went out: the gloss is gone
            dull.SetColor("_BaseColor", new Color(1.25f, 1.22f, 1.2f));
            EditorUtility.SetDirty(dull);
            const float stoneScale = 1.5f; // big enough to read as something kept, next to the pit's own stones
            float ring = LocalBounds(pit).extents.x + 0.09f;
            var stones = new Renderer[5];
            for (int i = 0; i < stones.Length; i++)
            {
                float a = (200f + i * 34f) * Mathf.Deg2Rad;          // a row along the side you sit at
                var s = BlenderPart(fbx, "SM_Prop_HearthStone", "HearthStone" + i, root.transform, new[] { glossy }, true);
                s.transform.localPosition = new Vector3(Mathf.Sin(a) * ring, 0f, Mathf.Cos(a) * ring);
                s.transform.localRotation = Quaternion.Euler(0f, i * 71f + 20f, 0f);
                s.transform.localScale *= stoneScale;
                stones[i] = s.GetComponent<Renderer>();
                stones[i].enabled = false;
            }
            var hs = root.AddComponent<HearthStones>();
            BuildUtil.Set(hs, "stones", stones);
            BuildUtil.Set(hs, "glossy", glossy);
            BuildUtil.Set(hs, "dull", dull);
        }

        /// <summary>World step: the prize director on the systems object, with the crater and handprint marks.</summary>
        private static void AddRarePrizes(Build b, GameObject systems)
        {
            // the crater: smoking for a day and a half after it fell, a low box to stand on
            var crater = new GameObject("PF_Rare_Crater");
            BlenderPart("Props/SM_Rare_Crater.fbx", "SM_Rare_Crater", "Crater", crater.transform, new[] { BlenderMaterial("Rare_Crater") }, true);
            var box = crater.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.06f, 0f); box.size = new Vector3(3.4f, 0.16f, 3.4f);
            var smoke = Particles(crater.transform, "Smoke", new Vector3(0f, 0.15f, 0f), b.mats["Smoke"], 40, ps =>
            {
                var m = ps.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
                m.startColor = new Color(0.32f, 0.3f, 0.28f, 0.22f);
                m.gravityModifier = -0.03f;
                m.playOnAwake = false;
                var e = ps.emission; e.rateOverTime = 3f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.4f; sh.rotation = new Vector3(-90f, 0f, 0f);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, 2.8f));
                var c = ps.colorOverLifetime; c.enabled = true; c.color = FadeGradient(new Color(0.35f, 0.33f, 0.3f), new Color(0.6f, 0.6f, 0.62f));
                Smoke(ps);
            });
            var mark = crater.AddComponent<RareMark>();
            BuildUtil.Set(mark, "nameKey", "rare.crater");
            mark.Rarity = Rarity.VeryRare;
            BuildUtil.Set(mark, "smoke", smoke);
            var craterPrefab = BuildUtil.SavePrefab(crater, $"{PrefabDir}/World/PF_Rare_Crater.prefab");

            GameObject Hand(string name, string tex, float size, string key, Rarity rarity)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "PF_Rare_" + name;
                Object.DestroyImmediate(go.GetComponent<MeshCollider>());
                go.transform.localScale = Vector3.one * size;
                var col = go.AddComponent<BoxCollider>();
                col.size = new Vector3(0.8f, 0.8f, 0.05f);
                var r = go.GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                var paint = BuildUtil.TransparentMaterial($"{ModelMatDir}/M_Rare_{name}.mat", BuildUtil.Lit, new Color(1.45f, 1.3f, 1.25f), false, // ochre stays readable in the rock's shade
                    AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelTexDir}/T_Rare_{name}_BaseColor.png"), 0.1f);
                // matte paint: no shine or sky reflection where the paint is clear (URP keeps them at alpha 0 otherwise, a grey veil)
                paint.SetFloat("_BlendModePreserveSpecular", 0f);
                paint.SetFloat("_SpecularHighlights", 0f); paint.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                paint.SetFloat("_EnvironmentReflections", 0f); paint.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                BuildUtil.MakeTransparent(paint, false);
                EditorUtility.SetDirty(paint);
                r.sharedMaterial = paint;
                var rm = go.AddComponent<RareMark>();
                BuildUtil.Set(rm, "nameKey", key);
                rm.Rarity = rarity;
                return BuildUtil.SavePrefab(go, $"{PrefabDir}/World/PF_Rare_{name}.prefab");
            }
            var hand = Hand("Hand", "Hand", 0.32f, "rare.hand", Rarity.VeryRare);
            var pair = Hand("Hand2", "Hand2", 0.62f, "rare.hand2", Rarity.Legendary);

            var rare = systems.AddComponent<RarePrizes>();
            BuildUtil.Set(rare, "craterPrefab", craterPrefab);
            BuildUtil.Set(rare, "handPrefab", hand);
            BuildUtil.Set(rare, "handPairPrefab", pair);
            BuildUtil.Set(rare, "streakMaterial", BuildUtil.TransparentMaterial(MatDir + "/M_RareStreak.mat", BuildUtil.ParticlesUnlit,
                Color.white, true, b.tex["particle"]));
        }
    }
}
