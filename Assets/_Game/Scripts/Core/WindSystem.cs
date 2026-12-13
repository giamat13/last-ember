using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>
    /// Global wind. Direction slowly drifts; strength gusts and rises with snowfall and blizzards. Used by smell (animals), temperature and audio.
    /// </summary>
    public class WindSystem : MonoBehaviour
    {
        [SerializeField] private float baseStrength = 0.4f;
        [SerializeField] private float gustStrength = 0.35f;
        [SerializeField] private float directionDriftDegPerMinute = 6f;
        [SerializeField] private float nightStrengthBonus = 0.15f;

        /// <summary>Horizontal unit vector the wind blows TOWARDS.</summary>
        public static Vector3 Direction { get; private set; } = Vector3.forward;
        /// <summary>0 = still, 1 = strong wind.</summary>
        public static float Strength { get; private set; } = 0.4f;

        private float heading;
        private float seed;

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
            float gust = Mathf.PerlinNoise(seed + 7f, t * 0.15f);
            Strength = Mathf.Clamp01(baseStrength + (gust - 0.4f) * gustStrength + (GameClock.IsNight ? nightStrengthBonus : 0f)
                                     + Weather.ExtraWind);
            Shader.SetGlobalVector("_LE_Wind", new Vector4(Direction.x, Direction.z, Strength, 0f));
        }
    }
}
