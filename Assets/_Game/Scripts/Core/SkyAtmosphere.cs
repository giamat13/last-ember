using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>
    /// The light of a clear sky for every height of the sun, worked out once in the Editor (SkyAtmosphereBaker): air, haze
    /// and ozone scatter sunlight as they do on Earth. All values are per unit of sunlight above the air, so the sun, the
    /// sky, the blue of the shadows and the haze far away always belong together. Shaders read the two textures
    /// (LEAtmosphere.hlsl), scripts read the small tables.
    /// </summary>
    [PreferBinarySerialization]
    public class SkyAtmosphere : ScriptableObject
    {
        /// <summary>How strongly haze throws light forward: the glow around the sun. Same number in LEAtmosphere.hlsl.</summary>
        public const float HazeG = 0.76f;

        [Tooltip("Light from clean air, and light scattered more than once. x = angle from the sun, y = height in the sky, z = height of the sun.")]
        public Texture3D air;
        [Tooltip("Light from haze, before its glow round the sun is applied.")]
        public Texture3D haze;
        [Tooltip("Tileable cloud shapes: r = billows, g = fine wisps.")]
        public Texture3D cloudNoise;

        [Tooltip("Shader that draws the pictures of the sky (SkyRenderer).")]
        public Shader maps;

        [Tooltip("Sunlight that reaches the ground, by height of the sun.")]
        public Color[] sun;
        [Tooltip("Sky light on the ground (a surface facing up).")]
        public Color[] up;
        [Tooltip("Sky light on an upright surface (its sky half).")]
        public Color[] side;
        [Tooltip("Sky just above the horizon: rows by height of the sun, columns by angle from the sun.")]
        public Color[] horizonAir, horizonHaze;
        public int horizonColumns = 16;

        /// <summary>Place (0 to 1) of a sun height in the tables: finest around sunrise and sunset.</summary>
        public static float SunCoord(float sinElevation) =>
            0.5f + 0.5f * Mathf.Sign(sinElevation) * Mathf.Sqrt(Mathf.Abs(sinElevation));

        public static float SinFromCoord(float w)
        {
            float s = w * 2f - 1f;
            return Mathf.Sign(s) * s * s;
        }

        public static Color Read(Color[] table, float sinElevation)
        {
            float x = SunCoord(sinElevation) * (table.Length - 1);
            int i = Mathf.Clamp((int)x, 0, table.Length - 2);
            return Color.LerpUnclamped(table[i], table[i + 1], x - i);
        }

        /// <summary>Colour of the clear sky just above the horizon in this direction (per unit of light).</summary>
        public Color Horizon(Vector3 view, Vector3 light)
        {
            Vector2 v = new Vector2(view.x, view.z).normalized, l = new Vector2(light.x, light.z).normalized;
            float cos = Mathf.Clamp(Vector2.Dot(v, l), -1f, 1f);
            float x = Mathf.Acos(cos) / Mathf.PI * (horizonColumns - 1);
            int i = Mathf.Clamp((int)x, 0, horizonColumns - 2);
            float y = SunCoord(light.y) * (horizonAir.Length / horizonColumns - 1);
            int j = Mathf.Clamp((int)y, 0, horizonAir.Length / horizonColumns - 2);
            Color At(Color[] t)
            {
                Color a = Color.LerpUnclamped(t[j * horizonColumns + i], t[j * horizonColumns + i + 1], x - i);
                Color b = Color.LerpUnclamped(t[(j + 1) * horizonColumns + i], t[(j + 1) * horizonColumns + i + 1], x - i);
                return Color.LerpUnclamped(a, b, y - j);
            }
            float cosAngle = cos * Mathf.Sqrt(Mathf.Max(0f, 1f - light.y * light.y));
            return At(horizonAir) + At(horizonHaze) * Glow(cosAngle);
        }

        /// <summary>Share of light that haze sends at this angle from the sun (Henyey-Greenstein).</summary>
        public static float Glow(float cosAngle)
        {
            const float g2 = HazeG * HazeG;
            return (1f - g2) / (4f * Mathf.PI * Mathf.Pow(1f + g2 - 2f * HazeG * cosAngle, 1.5f));
        }
    }
}
