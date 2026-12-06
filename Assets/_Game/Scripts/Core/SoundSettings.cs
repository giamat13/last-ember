using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>
    /// The sound groups the player can set on the settings screen. The master volume is AudioListener.volume.
    /// Values are saved in PlayerPrefs and read once at start.
    /// </summary>
    public static class SoundSettings
    {
        private const string EffectsKey = "le.effects";
        private const string AmbienceKey = "le.ambience";
        private const string MusicKey = "le.music";

        /// <summary>Scales one-shot sounds: breathing, footsteps, hits, crafting, and the fire's crackle.</summary>
        public static float Effects { get; private set; } = 1f;

        /// <summary>Scales the long background sounds: wind, the river and the night.</summary>
        public static float Ambience { get; private set; } = 1f;

        /// <summary>Scales the rare music moments (first fire, mammoth hunt).</summary>
        public static float Music { get; private set; } = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load()
        {
            Effects = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, 1f));
            Ambience = Mathf.Clamp01(PlayerPrefs.GetFloat(AmbienceKey, 1f));
            Music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
        }

        public static void SetEffects(float value)
        {
            Effects = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(EffectsKey, Effects);
        }

        public static void SetMusic(float value)
        {
            Music = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicKey, Music);
        }

        public static void SetAmbience(float value)
        {
            Ambience = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(AmbienceKey, Ambience);
        }
    }
}
