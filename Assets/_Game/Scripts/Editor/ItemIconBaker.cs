using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using LastEmber.Crafting;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Renders each item's world model into a small transparent picture for the hotbar and bag, lit from the top left
    /// like the meter icons. Long things (spear, stick) lie on the diagonal so they fill the slot.
    /// </summary>
    public static class ItemIconBaker
    {
        public const string Folder = "Assets/_Game/Art/Textures/Icons";
        private const int Size = 256;
        private const int Layer = 31;
        private static readonly Vector3 Away = new Vector3(0f, -5000f, 0f);

        public static void Bake(ItemDefinition item)
        {
            if (item == null || item.worldPrefab == null) return;
            var sprite = Bake(item.worldPrefab, item.id);
            if (sprite != null) { item.icon = sprite; EditorUtility.SetDirty(item); }
        }

        /// <summary>An item with no world model of its own (the carried wolf) gets a picture of this prefab instead.</summary>
        public static void BakeFrom(ItemDefinition item, GameObject prefab)
        {
            if (item == null || prefab == null) return;
            var sprite = Bake(prefab, item.id);
            if (sprite != null) { item.icon = sprite; EditorUtility.SetDirty(item); }
        }

        [MenuItem("Last Ember/Bake Wolf Icon")]
        public static void BakeWolfIcon()
        {
            BakeFrom(AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/_Game/Data/Items/Item_wolf_pup.asset"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/PF_WolfPup.prefab"));
            AssetDatabase.SaveAssets();
        }

        /// <summary>A picture of what each structure recipe builds (fire pit, shelter, bed...) for the recipe lists.</summary>
        public static void BakeRecipes()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:RecipeDefinition"))
            {
                var r = AssetDatabase.LoadAssetAtPath<RecipeDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                BakeRecipe(r);
            }
        }

        public static void BakeRecipe(RecipeDefinition r)
        {
            if (r == null || r.buildPrefab == null) return;
            var sprite = Bake(r.buildPrefab, "recipe_" + r.id);
            if (sprite != null) { r.icon = sprite; EditorUtility.SetDirty(r); }
        }

        private static Sprite Bake(GameObject prefab, string id)
        {
            string path = $"{Folder}/T_Icon_{id}.png";
            // Without a graphics device (-nographics) every render is a flat grey square: keep the existing icon.
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Debug.LogWarning($"No graphics device: icon for {id} not rebaked (run the build without -nographics).");
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            ProjectSetup.EnsureFolder(Folder);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.position = Away;
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;

            // Lay the longest side along X, then tilt it onto the diagonal.
            var b = Bounds(inst);
            Vector3 s = b.size;
            Quaternion lay = s.z >= s.x && s.z >= s.y ? Quaternion.Euler(0f, 90f, 0f) : s.y > s.x ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity;
            bool longItem = Mathf.Max(s.x, s.y, s.z) > 2.2f * Mid(s);
            inst.transform.rotation = (longItem ? Quaternion.Euler(0f, 0f, 38f) : Quaternion.Euler(-25f, 30f, 0f)) * lay;
            b = Bounds(inst);

            var camGo = new GameObject("IconCam");
            var cam = camGo.AddComponent<Camera>();
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.allowHDR = false; cam.allowMSAA = true;
            cam.fieldOfView = 18f;
            var dir = longItem ? new Vector3(0f, -0.25f, 1f).normalized : new Vector3(-0.35f, -0.6f, 1f).normalized;
            float radius = b.extents.magnitude;
            float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * (longItem ? 0.78f : 0.95f);
            cam.transform.position = b.center - dir * dist;
            cam.transform.rotation = Quaternion.LookRotation(dir);
            cam.nearClipPlane = 0.01f; cam.farClipPlane = dist * 3f;

            var lightGo = new GameObject("IconLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.6f; light.color = new Color(1f, 0.96f, 0.9f);
            light.cullingMask = 1 << Layer;
            light.transform.rotation = Quaternion.LookRotation(new Vector3(0.5f, -0.8f, 0.6f));
            var fillGo = new GameObject("IconFill");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.55f; fill.color = new Color(0.75f, 0.82f, 1f);
            fill.cullingMask = 1 << Layer;
            fill.transform.rotation = Quaternion.LookRotation(new Vector3(-0.6f, 0.1f, 0.8f));

            var oldAmbient = RenderSettings.ambientLight; var oldMode = RenderSettings.ambientMode;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.42f, 0.4f, 0.38f);

            // plain studio light: no air, clouds, rain or snow of the world in the picture
            Shader.SetGlobalVector("_LE_AirDensity", Vector4.zero); Shader.SetGlobalVector("_LE_Ground", Vector4.zero);
            Shader.SetGlobalTexture("_LE_CloudShade", Texture2D.whiteTexture); Shader.SetGlobalVector("_LE_CloudShadeArea", new Vector4(0f, 0f, 0f, 1f));
            Shader.SetGlobalTexture("_LE_SkyView", Texture2D.grayTexture);
            Shader.SetGlobalTexture("_LE_CloudsA", Texture2D.blackTexture); Shader.SetGlobalTexture("_LE_CloudsB", Texture2D.blackTexture);

            var rt = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);

            RenderSettings.ambientLight = oldAmbient; RenderSettings.ambientMode = oldMode;
            Object.DestroyImmediate(camGo); Object.DestroyImmediate(lightGo); Object.DestroyImmediate(fillGo); Object.DestroyImmediate(inst);

            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.maxTextureSize = Size;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static float Mid(Vector3 s)
        {
            float a = s.x, b = s.y, c = s.z;
            return Mathf.Max(Mathf.Min(a, b), Mathf.Min(Mathf.Max(a, b), c));
        }

        private static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = new Bounds(go.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in rs)
            {
                if (r is ParticleSystemRenderer) continue; // a torch's flame must not shrink the item out of the icon
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            return b;
        }
    }
}
