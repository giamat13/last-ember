using UnityEditor;
using UnityEngine;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Import settings for everything that comes from Blender (Blender/tools/le_*.py).
    /// Models: scale 1, no cameras/lights/materials from the FBX (materials are built by PrototypeBuilder).
    /// Textures: T_*_Normal = normal map, T_*_BaseColor = sRGB colour with smoothness in alpha.
    /// </summary>
    public class ArtImportRules : AssetPostprocessor
    {
        public const string ModelRoot = "Assets/_Game/Art/Models/";
        public const string TextureRoot = "Assets/_Game/Art/Textures/Models/";
        public const string CharacterRoot = "Assets/_Game/Art/Characters/";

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

        // Blender writes the shape key values into every human clip, which would reset the look sliders to 0 each frame.
        private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (!assetPath.StartsWith(CharacterRoot)) return;
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
                if (b.propertyName.StartsWith("blendShape.")) AnimationUtility.SetEditorCurve(clip, b, null);
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TextureRoot)) return;
            var t = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            t.mipmapEnabled = true;
            t.streamingMipmaps = true;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.anisoLevel = 2;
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
                bool coverage = name.EndsWith("_Cutout") || name.StartsWith("T_Foliage_") || name.Contains("_Billboard_");
                t.alphaIsTransparency = coverage;
                t.mipMapsPreserveCoverage = coverage;
                t.alphaTestReferenceValue = 0.5f;
            }
        }
    }
}
