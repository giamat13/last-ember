using UnityEditor;
using UnityEngine;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Import settings for everything that comes from Blender (Blender/tools/le_*.py).
    /// Models: scale 1, no cameras/lights/materials from the FBX (materials are built by PrototypeBuilder).
    /// Textures: T_*_Normal = normal map, T_*_BaseColor = sRGB colour with smoothness in alpha.
    /// Photo-scanned nature (NatureRoots): T_*_Color = colour (alpha = coverage in a png), T_*_Shape = plain numbers.
    /// </summary>
    public class ArtImportRules : AssetPostprocessor
    {
        public const string ModelRoot = "Assets/_Game/Art/Models/";
        public const string TextureRoot = "Assets/_Game/Art/Textures/Models/";
        public const string CharacterRoot = "Assets/_Game/Art/Characters/";
        private static readonly string[] NatureRoots =
        {
            "Assets/_Game/Art/Textures/Trees/", "Assets/_Game/Art/Textures/Plants/", "Assets/_Game/Art/Textures/Rocks/",
        };

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelRoot)) return;
            var m = (ModelImporter)assetImporter;
            bool skinned = System.IO.Path.GetFileName(assetPath).StartsWith("SK_");
            m.globalScale = 1f;
            m.useFileScale = true;
            m.importCameras = false;
            m.importLights = false;
            m.importVisibility = false;
            m.importBlendShapes = skinned;
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.CalculateMikk;
            m.meshCompression = ModelImporterMeshCompression.Off;
            // fish meshes are re-skinned by the builder (SkinFish), which needs their vertices; a handprint bends onto a rock's real surface (RarePrizes)
            string file = System.IO.Path.GetFileName(assetPath);
            m.isReadable = file.StartsWith("SM_Fish_") || file.StartsWith("SM_Rock_");
            m.addCollider = false;
            if (skinned && assetPath.Contains("/Animals/"))
            {
                // rigged animals (#35): legacy clips, played by AnimalAnimator through an Animation component
                m.animationType = ModelImporterAnimationType.Legacy;
                m.importAnimation = true;
            }
            if (!skinned)
            {
                m.animationType = ModelImporterAnimationType.None;
                m.importAnimation = false;
            }
        }

        // The hand-made plants have no vertex colours, and "Last Ember/Plant" reads them: r = light that gets in, g = height (wind).
        // localToWorld, not relative to root: the same for a turned node below it, and still y up when the root itself is turned.
        private void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(ModelRoot + "Plants/")) return;
            var parts = root.GetComponentsInChildren<MeshFilter>(true);
            // one top for the whole file, so LODs, bloom, fruit and stubble move together
            float top = 0f, reach = 0f;
            foreach (var f in parts)
                foreach (var v in f.sharedMesh.vertices)
                {
                    var p = f.transform.localToWorldMatrix.MultiplyPoint3x4(v);
                    top = Mathf.Max(top, p.y);
                    reach = Mathf.Max(reach, new Vector2(p.x, p.z).magnitude);
                }
            top = Mathf.Max(top, 1e-4f); reach = Mathf.Max(reach, 1e-4f);
            foreach (var f in parts)
            {
                var mesh = f.sharedMesh;
                if (mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color)) continue;
                var vertices = mesh.vertices;
                var colors = new Color[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    var p = f.transform.localToWorldMatrix.MultiplyPoint3x4(vertices[i]);
                    float g = Mathf.Clamp01(p.y / top);
                    float r = Mathf.Clamp(0.35f + 0.65f * (0.6f * g + 0.6f * new Vector2(p.x, p.z).magnitude / reach), 0.3f, 1f);
                    colors[i] = new Color(r, g, 0.5f, 1f);
                }
                mesh.colors = colors;
            }
        }

        // Blender writes the shape key values into every human clip, which would reset the look sliders to 0 each frame.
        private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (!assetPath.StartsWith(CharacterRoot)) return;
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
                if (b.propertyName.StartsWith("blendShape.")) AnimationUtility.SetEditorCurve(clip, b, null);
        }

        private void NatureTexture(string name)
        {
            var t = (TextureImporter)assetImporter;
            bool cut = assetPath.EndsWith(".png");      // twigs and plants on an empty sheet; bark and rock are jpg and repeat
            t.sRGBTexture = name.EndsWith("_Color");
            t.mipmapEnabled = true; t.streamingMipmaps = true;
            t.filterMode = FilterMode.Trilinear; t.anisoLevel = cut ? 2 : 4;
            t.wrapMode = cut ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.maxTextureSize = name.StartsWith("T_Rock_") ? 4096 : 2048;     // all rocks share one sheet
            t.alphaIsTransparency = false;              // the colours already run past the edges
            t.mipMapsPreserveCoverage = cut && name.EndsWith("_Color"); t.alphaTestReferenceValue = 0.4f;
        }

        private void OnPreprocessTexture()
        {
            // the far trees' pictures get their settings from FarTreeBaker
            if (System.Array.Exists(NatureRoots, assetPath.StartsWith) && !assetPath.Contains("T_FarTrees_"))
                NatureTexture(System.IO.Path.GetFileNameWithoutExtension(assetPath));
            if (!assetPath.StartsWith(TextureRoot)) return;
            var t = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            t.mipmapEnabled = true;
            t.streamingMipmaps = true;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.anisoLevel = 2;
            t.ignoreMipmapLimit = name.StartsWith("T_FP_Arms");     // always right in front of the eye: sharp on Low too
            if (name.EndsWith("_Normal"))
            {
                t.textureType = TextureImporterType.NormalMap;
                t.sRGBTexture = false;
            }
            else if (name.EndsWith("_Roughness") || name.EndsWith("_Mask"))
            {
                t.textureType = TextureImporterType.Default;
                t.sRGBTexture = false;
            }
            else
            {
                t.textureType = TextureImporterType.Default;
                t.sRGBTexture = true;
                t.alphaSource = TextureImporterAlphaSource.FromInput;
                // Foliage cards and tree billboards: alpha is coverage. Keep it in the far mip levels too,
                // or distant crowns turn thin and see-through.
                bool coverage = name.EndsWith("_Cutout") || name.StartsWith("T_Foliage_") || name.StartsWith("T_Fur_Strands") || name.Contains("_Billboard_");
                t.alphaIsTransparency = coverage;
                t.mipMapsPreserveCoverage = coverage;
                t.alphaTestReferenceValue = 0.5f;
            }
        }
    }
}
