using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastEmber.Core
{
    /// <summary>
    /// The real night sky: catalogue stars, the Milky Way and the moon with its phase, all where they were in the Ice Age.
    /// Everything is drawn around the camera by shaders (one draw each); the sky turns with <see cref="SkyMath"/>.
    /// </summary>
    public class NightSky : MonoBehaviour
    {
        public struct Star { public Vector3 dir; public float mag; public float bv; }

        private TimeSettings settings;
        private float yearsAgo;
        private Renderer stars, milkyWay, moon;

        private static readonly int SkyRotId = Shader.PropertyToID("_LE_SkyRot");
        private static readonly int SkyRadiusId = Shader.PropertyToID("_LE_SkyRadius");
        private static readonly int NightId = Shader.PropertyToID("_LE_Night");
        private static readonly int MoonGlowId = Shader.PropertyToID("_LE_MoonGlow");
        private static readonly int MagLimitId = Shader.PropertyToID("_LE_MagLimit");
        private static readonly int TwinkleId = Shader.PropertyToID("_LE_Twinkle");
        private static readonly int MoonDirId = Shader.PropertyToID("_LE_MoonDir");
        private static readonly int MoonUpId = Shader.PropertyToID("_LE_MoonUp");
        private static readonly int MoonRightId = Shader.PropertyToID("_LE_MoonRight");
        private static readonly int MoonSizeId = Shader.PropertyToID("_LE_MoonSize");
        private static readonly int MoonSunId = Shader.PropertyToID("_LE_MoonSun");
        private static readonly int MoonAlphaId = Shader.PropertyToID("_LE_MoonAlpha");
        private static readonly int MoonRedId = Shader.PropertyToID("_LE_MoonRed");
        private static readonly int MoonHaloId = Shader.PropertyToID("_LE_MoonHalo");

        public void Init(TimeSettings s)
        {
            settings = s;
            var list = ParseCatalog(s.starCatalog.text, out yearsAgo);
            stars = MakeRenderer("Stars", StarMesh(list), s.starMaterial);
            milkyWay = MakeRenderer("MilkyWay", SphereMesh(48, 24), s.milkyWayMaterial);
            moon = MakeRenderer("Moon", QuadMesh(), s.moonMaterial);
        }

        /// <summary>Reads the star list: header "yearsAgo N", then "x y z vmag bv" per line (J2000 frame).</summary>
        public static List<Star> ParseCatalog(string text, out float yearsAgo)
        {
            yearsAgo = 0f;
            var list = new List<Star>(9200);
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                if (line[0] == '#')
                {
                    int i = line.IndexOf("yearsAgo ", System.StringComparison.Ordinal);
                    if (i >= 0) float.TryParse(line.Substring(i + 9).Split(' ', '.')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out yearsAgo);
                    continue;
                }
                var p = line.Split(' ');
                if (p.Length < 5) continue;
                list.Add(new Star
                {
                    dir = new Vector3(F(p[0]), F(p[1]), F(p[2])),
                    mag = F(p[3]),
                    bv = F(p[4]),
                });
            }
            return list;
        }

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || settings == null) return;

            float hour = GameClock.Hour, year = GameClock.YearFraction;
            Matrix4x4 dateToWorld = SkyMath.DateToWorld(settings.latitude, SkyMath.SiderealTime(hour, year));

            // Stars fade in through dusk; thick fog hides them.
            float night = Mathf.Clamp01((-GameClock.SunElevation + 1f) / 9f);
            float fog = Mathf.Exp(-Mathf.Max(0f, GameClock.FogDensity - settings.skyFogStart) * settings.skyFogFade);
            fog = Mathf.Lerp(fog, 1f, RareEvents.StarFall); // New Year midnight: the sky clears
            bool showStars = night * fog > 0.002f;
            stars.enabled = milkyWay.enabled = showStars;

            Shader.SetGlobalMatrix(SkyRotId, dateToWorld * SkyMath.Precession(yearsAgo));
            Shader.SetGlobalFloat(SkyRadiusId, cam.farClipPlane * 0.9f);
            Shader.SetGlobalFloat(NightId, night * fog);
            var q = QualityManager.Instance != null && QualityManager.Instance.HasProfiles ? QualityManager.Instance.Profile : null;
            // Moonlight brightens the sky: a full moon high up hides the faint stars and most of the Milky Way.
            float moonGlow = GameClock.MoonLight * (1f - 0.85f * RareEvents.MoonRed); // the eclipsed moon lights the sky far less
            Shader.SetGlobalFloat(MoonGlowId, moonGlow);
            Shader.SetGlobalFloat(MagLimitId, Mathf.Min(q != null ? q.starMagnitudeLimit : 6.5f, 6.5f - 2f * moonGlow) + settings.starFallMagnitude * RareEvents.StarFall);
            Shader.SetGlobalFloat(MoonRedId, RareEvents.MoonRed);
            Shader.SetGlobalFloat(TwinkleId, q == null || q.starTwinkle ? 1f : 0f);

            // Moon: same position as the moonlight in TimeOfDay. Its lit side faces the real sun.
            Vector3 moonDir = dateToWorld.MultiplyVector(SkyMath.EclipticToEquatorial(SkyMath.MoonLongitude(year, GameClock.MoonPhaseAngle)));
            Vector3 sunDir = dateToWorld.MultiplyVector(SkyMath.EclipticToEquatorial(SkyMath.SunLongitude(year)));
            Vector3 pole = dateToWorld.MultiplyVector(Vector3.forward);
            Vector3 up = Vector3.ProjectOnPlane(pole, moonDir).normalized; // lunar north points at the celestial pole
            moon.enabled = moonDir.y > -0.05f && fog > 0.002f;
            Shader.SetGlobalVector(MoonDirId, moonDir);
            Shader.SetGlobalVector(MoonUpId, up);
            Shader.SetGlobalVector(MoonRightId, Vector3.Cross(up, moonDir));
            float moonRadius = settings.moonAngularSize * 0.5f * Mathf.Lerp(1f, settings.rareMoonScale, RareEvents.MoonHalo);
            Shader.SetGlobalFloat(MoonSizeId, Mathf.Tan(moonRadius * Mathf.Deg2Rad));
            // x = halo strength, y = ring radius in moon radii (tangent plane)
            Shader.SetGlobalVector(MoonHaloId, new Vector4(RareEvents.MoonHalo * settings.moonHaloBrightness,
                Mathf.Tan(settings.moonHaloDegrees * Mathf.Deg2Rad) / Mathf.Tan(moonRadius * Mathf.Deg2Rad)));
            Shader.SetGlobalVector(MoonSunId, sunDir);
            Shader.SetGlobalVector(MoonAlphaId, new Vector4(Mathf.Lerp(settings.moonDayBrightness, 1f, night) * fog, night * fog));
        }

        private Renderer MakeRenderer(string objectName, Mesh mesh, Material material)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        // The shaders place everything around the camera, so the meshes must never be culled.
        private static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 1e7f);

        /// <summary>One quad per star: position = J2000 direction, uv = corner, uv2 = (magnitude, B-V, random).</summary>
        private static Mesh StarMesh(List<Star> list)
        {
            int n = list.Count;
            var pos = new Vector3[n * 4];
            var uv = new Vector2[n * 4];
            var data = new Vector3[n * 4];
            var idx = new int[n * 6];
            var rng = new System.Random(15000);
            for (int i = 0; i < n; i++)
            {
                var s = list[i];
                var d = new Vector3(s.mag, s.bv, (float)rng.NextDouble());
                for (int c = 0; c < 4; c++)
                {
                    pos[i * 4 + c] = s.dir;
                    uv[i * 4 + c] = new Vector2(c == 0 || c == 3 ? -1f : 1f, c < 2 ? -1f : 1f);
                    data[i * 4 + c] = d;
                }
                idx[i * 6] = i * 4; idx[i * 6 + 1] = i * 4 + 1; idx[i * 6 + 2] = i * 4 + 2;
                idx[i * 6 + 3] = i * 4; idx[i * 6 + 4] = i * 4 + 2; idx[i * 6 + 5] = i * 4 + 3;
            }
            var m = new Mesh { name = "NightSkyStars", indexFormat = pos.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(pos); m.SetUVs(0, uv); m.SetUVs(1, data); m.SetTriangles(idx, 0, false);
            m.bounds = Everywhere;
            return m;
        }

        private static Mesh SphereMesh(int lon, int lat)
        {
            var pos = new List<Vector3>();
            var idx = new List<int>();
            for (int y = 0; y <= lat; y++)
                for (int x = 0; x <= lon; x++)
                {
                    float th = Mathf.PI * y / lat, ph = 2f * Mathf.PI * x / lon;
                    pos.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th)));
                }
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int a = y * (lon + 1) + x, b = a + lon + 1;
                    idx.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            var m = new Mesh { name = "NightSkyDome" };
            m.SetVertices(pos); m.SetTriangles(idx, 0, false);
            m.bounds = Everywhere;
            return m;
        }

        private static Mesh QuadMesh()
        {
            var m = new Mesh { name = "NightSkyMoon" };
            m.SetVertices(new[] { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero });
            m.SetUVs(0, new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) });
            m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0, false);
            m.bounds = Everywhere;
            return m;
        }
    }
}
