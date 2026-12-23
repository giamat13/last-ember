using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>
    /// Everything one graphics level changes beyond Unity's own quality level (which picks the URP asset).
    /// One asset per level: Low / Medium / High / Ultra.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Ember/Quality Profile", fileName = "Quality_")]
    public class QualityProfile : ScriptableObject
    {
        public string levelName = "Low";

        [Header("Rendering")]
        [Range(0.5f, 1f)] public float renderScale = 0.8f;
        [Tooltip("A slow computer may lower the sharpness down to this share. High and Ultra stay sharp.")]
        [Range(0.4f, 1f)] public float minAdaptiveScale = 0.6f;
        public float shadowDistance = 25f;
        public bool postProcessing;
        public int antiAliasing = 0;
        [Tooltip("Pixel lights (campfires) shading per object.")]
        public int additionalLights = 2;

        [Header("World")]
        public float viewDistance = 250f;
        [Range(0f, 1f)] public float grassDensity = 0.25f;
        public float grassDistance = 35f;
        public float treeDistance = 250f;
        public float treeBillboardStart = 50f;
        [Tooltip("Beyond the real trees every tree is a picture, up to this far (m); farther away forests are one rough green cover.")]
        public float farTreeDistance = 900f;
        [Tooltip("How far the simple land beyond the view distance reaches (m).")]
        public float horizon = 4000f;
        public float terrainPixelError = 12f;
        [Tooltip("Shadows from trees and rocks (off on Low).")]
        public bool vegetationShadows;
        public float lodBias = 0.7f;

        [Header("Advanced shaders (a switch of its own: mirrors in water, sunlight in the air, glow)")]
        [Tooltip("On until the player decides.")]
        public bool advancedShaders;
        [Tooltip("Looks per pixel for sunlight in the air (SunShafts.shader).")]
        public int sunShaftSteps = 14;
        [Tooltip("Shadows reach at least this far, or the light in the air has nothing to be cut by (m).")]
        public float advancedShadowDistance = 60f;
        public UnityEngine.Rendering.VolumeProfile advancedLook;

        [Header("Effects")]
        [Range(0f, 1f)] public float particleAmount = 0.5f;
        [Tooltip("Width of the picture the clouds are drawn into (pixels).")]
        public int cloudSize = 1024;
        [Tooltip("Faintest star drawn (magnitude; 6.5 = everything the eye sees on a dark night).")]
        public float starMagnitudeLimit = 6.5f;
        [Tooltip("Stars twinkle (shimmer near the horizon).")]
        public bool starTwinkle = true;
        [Tooltip("Water detail (#18): the camera keeps a depth picture so water shows its true depth and foams around rocks.")]
        public bool waterDetail = true;
    }
}
