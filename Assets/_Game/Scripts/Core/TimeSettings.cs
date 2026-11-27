using UnityEngine;

namespace LastEmber.Core
{
    [CreateAssetMenu(menuName = "Last Ember/Time Settings", fileName = "TimeSettings")]
    public class TimeSettings : ScriptableObject
    {
        [Tooltip("Real minutes for one full game day (design: 48).")]
        public float realMinutesPerDay = 48f;
        [Tooltip("Hour the game starts at.")]
        [Range(0, 24)] public float startHour = 9f;
        [Tooltip("Sunrise hour. Day lasts from sunrise to sunset.")]
        [Range(0, 24)] public float sunriseHour = 6f;
        [Range(0, 24)] public float sunsetHour = 21f;
        [Tooltip("Days per season (design: 6).")]
        public int daysPerSeason = 6;

        [Header("Light")]
        public Gradient sunColor;
        public AnimationCurve sunIntensity = AnimationCurve.Linear(0, 0, 1, 1);
        public Gradient ambientSky;
        public Gradient ambientEquator;
        public Gradient ambientGround;
        public Gradient fogColor;
        public AnimationCurve fogDensity = AnimationCurve.Constant(0, 1, 0.004f);
        [Tooltip("Fog is at least this / view distance thick, so the edge of the drawn world fades out (3 = about 5% left).")]
        public float fogEdgeFade = 3f;
        [Tooltip("Moonlight intensity at full moon.")]
        public float moonMaxIntensity = 0.08f;
        public Color moonColor = new Color(0.55f, 0.65f, 0.9f);

        public float GameHoursPerRealSecond => 24f / Mathf.Max(0.01f, realMinutesPerDay * 60f);
    }
}
