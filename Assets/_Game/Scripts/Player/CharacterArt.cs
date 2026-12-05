using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>The character models and how look sliders map onto them. Loaded from Resources/CharacterArt.</summary>
    [CreateAssetMenu(menuName = "Last Ember/Character Art", fileName = "CharacterArt")]
    public class CharacterArt : ScriptableObject
    {
        public GameObject male;
        public GameObject female;
        public RuntimeAnimatorController controller;
        [Tooltip("Hair style names, in the order the creator cycles them (child SK_Hair_M_<name>).")]
        public string[] maleHair = { "short02", "long01", "braid01" };
        public string[] femaleHair = { "long01", "ponytail01", "braid01", "bob01" };
        public Gradient skinTint;
        public Gradient hairTint;
        public Gradient clothesTint;
        public Texture2D[] eyeColours;
        [Tooltip("Body height at the ends of the height slider (1 = as modelled).")]
        public Vector2 heightScale = new Vector2(0.92f, 1.07f);
        [Tooltip("Speed (m/s) at which the walk clip plays at normal speed.")]
        [Min(0.1f)] public float walkClipSpeed = 1.4f;
        [Min(0.1f)] public float speedSmoothing = 8f;

        private static CharacterArt instance;
        public static CharacterArt Instance => instance != null ? instance : instance = Resources.Load<CharacterArt>("CharacterArt");

        public string[] HairOf(bool isFemale) => isFemale ? femaleHair : maleHair;
    }
}
