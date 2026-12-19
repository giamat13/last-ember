using System;
using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>The character models and how look sliders map onto them. Loaded from Resources/CharacterArt.</summary>
    [CreateAssetMenu(menuName = "Last Ember/Character Art", fileName = "CharacterArt")]
    public class CharacterArt : ScriptableObject
    {
        [Serializable]
        public struct ShapeStrength
        {
            public string shape;
            [Min(0f)] public float strength;
            public ShapeStrength(string shape, float strength) { this.shape = shape; this.strength = strength; }
        }

        public GameObject male;
        public GameObject female;
        public RuntimeAnimatorController controller;
        [Tooltip("Hair style names, in the order the creator shows them (child SK_Hair_M_<name>).")]
        public string[] maleHair = { "short02", "long01", "braid01", "curly01" };
        public string[] femaleHair = { "long01", "ponytail01", "braid01", "bob01", "curly01" };
        public Gradient skinTint;
        [Tooltip("Multiplies the greyscale hair and brow textures.")]
        public Gradient hairTint;
        public Gradient clothesTint;
        public Texture2D[] eyeColours;
        [Tooltip("Iris colour of each eye texture, for the creator's swatches.")]
        public Color[] eyeSwatches;
        [Tooltip("Average colour of each texture, so a swatch shows tint x texture as it will look.")]
        public Color skinBase = new Color(0.85f, 0.64f, 0.52f), hairBase = new Color(0.8f, 0.8f, 0.8f), clothesBase = new Color(0.4f, 0.3f, 0.21f);
        [Tooltip("Body height at the ends of the height slider (1 = as modelled).")]
        public Vector2 heightScale = new Vector2(0.92f, 1.07f);
        [Tooltip("Head bone scale at the ends of the head size slider.")]
        public Vector2 headScale = new Vector2(0.92f, 1.08f);
        [Tooltip("Shape keys made stronger than modelled (1 = as modelled), so every slider shows a clear change.")]
        public ShapeStrength[] shapeStrength =
        {
            new ShapeStrength("Heavy", 2.5f), new ShapeStrength("Thin", 2f), new ShapeStrength("Muscular", 2f), new ShapeStrength("Old", 1.3f), new ShapeStrength("African", 0.8f), new ShapeStrength("Asian", 0.7f),
            new ShapeStrength("NoseSizeLess", 1.7f), new ShapeStrength("NoseSizeMore", 2f),
            new ShapeStrength("NoseWidthLess", 2f), new ShapeStrength("NoseWidthMore", 2.3f),
            new ShapeStrength("NoseHumpLess", 2.3f), new ShapeStrength("NoseHumpMore", 2f),
            new ShapeStrength("NoseTipLess", 1.3f), new ShapeStrength("NoseTipMore", 2.2f),
            new ShapeStrength("JawLess", 2.2f), new ShapeStrength("JawMore", 1.4f),
            new ShapeStrength("ChinLess", 1.6f), new ShapeStrength("ChinMore", 1.4f),
            new ShapeStrength("MouthWidthLess", 2f), new ShapeStrength("MouthWidthMore", 2f),
            new ShapeStrength("LipsLess", 2.2f), new ShapeStrength("LipsMore", 1.8f),
            new ShapeStrength("CheeksLess", 3f), new ShapeStrength("CheeksMore", 1.6f),
            new ShapeStrength("EarsLess", 1.8f), new ShapeStrength("EarsMore", 1.8f),
            new ShapeStrength("EarShapeLess", 2f), new ShapeStrength("NeckLess", 2.5f), new ShapeStrength("NeckMore", 2.5f),
        };
        [Tooltip("Speed (m/s) at which the walk clip plays at normal speed.")]
        [Min(0.1f)] public float walkClipSpeed = 1.4f;
        [Min(0.1f)] public float speedSmoothing = 8f;

        private static CharacterArt instance;
        public static CharacterArt Instance => instance != null ? instance : instance = Resources.Load<CharacterArt>("CharacterArt");

        public string[] HairOf(bool isFemale) => isFemale ? femaleHair : maleHair;

        public float StrengthOf(string shape)
        {
            foreach (var s in shapeStrength) if (s.shape == shape) return s.strength;
            return 1f;
        }
    }
}
