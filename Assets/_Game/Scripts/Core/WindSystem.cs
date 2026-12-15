using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>
    /// Global wind. Direction slowly drifts; strength gusts and rises with snowfall and blizzards. Used by smell (animals), temperature and audio.
    /// </summary>
    public class WindSystem : MonoBehaviour
    {
        [SerializeField] private float baseStrength = 0.4f;
        [SerializeField] private float gustStrength = 0.35f; // unused since gust levels (kept so the scene keeps loading)
        [Header("Gusts: a random one every few seconds, in three levels")]
        [SerializeField] private Vector2 gustGapSeconds = new Vector2(6f, 20f);
        [SerializeField] private Vector2 gustLengthSeconds = new Vector2(2f, 5f);
        [Tooltip("Chance of a light and of a medium gust; the rest are strong.")]
        [SerializeField] private Vector2 gustLightMediumChance = new Vector2(0.6f, 0.3f);
        [Tooltip("Added strength (min, max) for light, medium and strong gusts.")]
        [SerializeField] private Vector2 lightGust = new Vector2(0.05f, 0.15f);
        [SerializeField] private Vector2 mediumGust = new Vector2(0.2f, 0.35f);
        [SerializeField] private Vector2 strongGust = new Vector2(0.45f, 0.6f);
        [SerializeField] private float calmDip = 0.05f;
        [SerializeField] private float directionDriftDegPerMinute = 6f;
        [SerializeField] private float nightStrengthBonus = 0.15f;

        /// <summary>Horizontal unit vector the wind blows TOWARDS.</summary>
        public static Vector3 Direction { get; private set; } = Vector3.forward;
        /// <summary>0 = still, 1 = strong wind.</summary>
        public static float Strength { get; private set; } = 0.4f;

        private float heading;
        private float seed;
        private float gustStart, gustLength, gustPeak;

        private void Awake()
        {
            seed = Random.value * 100f;
            heading = Random.Range(0f, 360f);
        }

        private void Update()
        {
            float t = Time.time;
            heading += (Mathf.PerlinNoise(seed, t * 0.01f) - 0.5f) * 2f * directionDriftDegPerMinute * Time.deltaTime / 60f * 10f;
            Direction = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            float add = 0f;
            if (t >= gustStart + gustLength)
            {
                gustStart = t + Random.Range(gustGapSeconds.x, gustGapSeconds.y);
                gustLength = Random.Range(gustLengthSeconds.x, gustLengthSeconds.y);
                float roll = Random.value;
                Vector2 level = roll < gustLightMediumChance.x ? lightGust
                              : roll < gustLightMediumChance.x + gustLightMediumChance.y ? mediumGust : strongGust;
                gustPeak = Random.Range(level.x, level.y);
            }
            if (t >= gustStart) add = gustPeak * Mathf.Pow(Mathf.Sin(Mathf.PI * (t - gustStart) / gustLength), 2f);
            Strength = Mathf.Clamp01(baseStrength - calmDip + add + (GameClock.IsNight ? nightStrengthBonus : 0f)
                                     + Weather.ExtraWind);
            Shader.SetGlobalVector("_LE_Wind", new Vector4(Direction.x, Direction.z, Strength, 0f));
        }
    }
}
