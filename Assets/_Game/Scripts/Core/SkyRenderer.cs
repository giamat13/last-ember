using UnityEngine;
using UnityEngine.Rendering;

namespace LastEmber.Core
{
    /// <summary>
    /// Draws the sky: a small picture of the clear sky every frame (also the colour of haze and of the sky in water), and
    /// thick clouds a strip at a time, blended from one finished picture to the next, so they cost little on any computer.
    /// </summary>
    public class SkyRenderer : MonoBehaviour
    {
        private const int ViewSize = 128, ShadeSize = 256, ShadeEvery = 6;

        private TimeSettings settings;
        private Material maps;
        private RenderTexture view, shade;
        private readonly RenderTexture[] clouds = new RenderTexture[3]; // older, newer, being drawn
        private readonly Vector2[] drawnAt = new Vector2[3];
        private int strip, frame;
        private bool ready;
        private double lastHours = double.NaN;
        private float lastOvercast;
        private Vector2 blown;

        /// <summary>Sunlight left where the player stands: 1 in the open, less in the shade of a cloud.</summary>
        public float Shade { get; private set; } = 1f;
        private float shadeNow = 1f;

        public void Init(TimeSettings s)
        {
            settings = s;
            maps = new Material(s.atmosphere.maps) { hideFlags = HideFlags.DontSave };
        }

        private void OnDestroy()
        {
            Release(ref view); Release(ref shade);
            for (int i = 0; i < clouds.Length; i++) Release(ref clouds[i]);
            if (maps != null) DestroyImmediate(maps);
        }

        private static void Release(ref RenderTexture t) { if (t != null) { t.Release(); DestroyImmediate(t); t = null; } }

        /// <summary>Makes the picture when it is missing or its size changed. True if its old content is gone.</summary>
        private static bool Fit(ref RenderTexture t, string label, int size, RenderTextureFormat format, bool mips)
        {
            if (t != null && t.width == size) return !t.IsCreated() && t.Create();
            Release(ref t);
            t = new RenderTexture(size, size, 0, format, RenderTextureReadWrite.Linear)
            {
                name = label, useMipMap = mips, autoGenerateMips = false, hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp, filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear,
            };
            t.Create();
            return true;
        }

        private void Draw(RenderTexture target, int pass, int fromRow = 0, int rows = 0)
        {
            var before = RenderTexture.active;
            Graphics.SetRenderTarget(target);
            GL.Viewport(new Rect(0, fromRow, target.width, rows > 0 ? rows : target.height));
            maps.SetPass(pass);
            Graphics.DrawProceduralNow(MeshTopology.Triangles, 3);
            RenderTexture.active = before;
        }

        /// <summary>Draws the sky for this moment. Called by TimeOfDay whenever the light changes (every frame).</summary>
        public void Show(in OutdoorLight o, float daylight)
        {
            if (maps == null) return;
            var a = settings.atmosphere;
            var profile = QualityManager.Instance != null && QualityManager.Instance.HasProfiles ? QualityManager.Instance.Profile : null;
            int size = profile != null ? profile.cloudSize : 1024, strips = settings.cloudStrips;
            bool lost = Fit(ref view, "Sky", ViewSize, RenderTextureFormat.ARGBHalf, false) | Fit(ref shade, "Cloud Shade", ShadeSize, RenderTextureFormat.R8, false);
            for (int i = 0; i < 3; i++) lost |= Fit(ref clouds[i], "Clouds", size, RenderTextureFormat.ARGBHalf, true);

            float dt = Application.isPlaying ? Time.deltaTime : 0f;
            var wind = WindSystem.Direction;
            blown += new Vector2(wind.x, wind.z) * (settings.cloudSpeed * (0.5f + WindSystem.Strength) * dt);
            var cam = Camera.main;
            Vector2 eye = cam != null ? new Vector2(cam.transform.position.x, cam.transform.position.z) : Vector2.zero;
            // wraps at a length where the clouds' pattern repeats, so the numbers stay small
            Vector2 stand = eye - blown;

            // a jump in time or weather: draw everything at once
            double hours = GameClock.TotalHours;
            if (lost || !ready || System.Math.Abs(hours - lastHours) > 0.2 || Mathf.Abs(o.overcast - lastOvercast) > 0.1f) ready = false;
            lastHours = hours; lastOvercast = o.overcast;

            // ---- the clear sky ----
            maps.SetTexture("_LE_Air", a.air); maps.SetTexture("_LE_Haze", a.haze); maps.SetTexture("_LE_CloudNoise", a.cloudNoise);
            maps.SetVector("_LE_AirSize", new Vector4(a.air.width, a.air.height, a.air.depth));
            Vector4 sunTo = o.sunDir; sunTo.w = o.sunPower;
            Shader.SetGlobalVector("_LE_SunTo", sunTo);
            Shader.SetGlobalVector("_LE_SunDisc", o.sun * daylight);
            maps.SetVector("_LE_MoonTo", o.moonDir);
            maps.SetVector("_LE_MoonPower", o.moonPower);
            maps.SetVector("_LE_NightSky", o.night);
            Vector4 closed = o.overcastSky; closed.w = o.overcast;
            maps.SetVector("_LE_OvercastSky", closed);
            Shader.SetGlobalVector("_LE_CloudMix", new Vector4(ready ? (float)strip / strips : 1f, daylight));
            Draw(view, 0);
            Shader.SetGlobalTexture("_LE_SkyView", view);

            // ---- the clouds: lit by the sun, and by the moon at night ----
            bool night = o.sunDir.y < -0.07f;
            Vector3 light = night ? o.moonDir : o.sunDir;
            // they stand high: the sun sets later there, and is less red
            Color lit = night ? o.moonPower : SkyAtmosphere.Read(a.sun, o.sunDir.y + 0.022f) * o.sunPower;
            float cover = Mathf.Lerp(Cover(hours), 1f, Mathf.InverseLerp(0.1f, 0.6f, o.overcast));
            maps.SetVector("_LE_CloudSun", lit * Mathf.PI);
            maps.SetVector("_LE_CloudLight", light);
            maps.SetVector("_LE_CloudAbove", (o.skyLight + o.night) * 0.9f);
            maps.SetVector("_LE_CloudBelow", o.landLight * 0.8f + (o.skyLight + o.night) * 0.25f);
            maps.SetVector("_LE_Cloud", new Vector4(cover, settings.cloudHeights.x, settings.cloudHeights.y, settings.cloudDensity));
            maps.SetVector("_LE_CloudAir", settings.clearAir * 1.3f);

            if (!ready)
            {
                for (int i = 0; i < 2; i++) DrawClouds(i, stand, 0, size, i);
                strip = 0; ready = true;
                Shader.SetGlobalVector("_LE_CloudMix", new Vector4(0f, daylight));
            }
            int from = size * strip / strips, to = size * (strip + 1) / strips;
            if (strip == 0) drawnAt[2] = stand;
            DrawClouds(2, drawnAt[2], from, to - from, frame / strips);
            if (++strip == strips)
            {
                strip = 0;
                clouds[2].GenerateMips();
                (clouds[0], clouds[1], clouds[2]) = (clouds[1], clouds[2], clouds[0]);
                (drawnAt[0], drawnAt[1], drawnAt[2]) = (drawnAt[1], drawnAt[2], drawnAt[0]);
                Shader.SetGlobalVector("_LE_CloudMix", new Vector4(0f, daylight));
            }
            Shader.SetGlobalTexture("_LE_CloudsA", clouds[0]); Shader.SetGlobalTexture("_LE_CloudsB", clouds[1]);
            float height = Mathf.Lerp(settings.cloudHeights.x, settings.cloudHeights.y, 0.3f);
            Vector2 sa = (stand - drawnAt[0]) / height, sb = (stand - drawnAt[1]) / height;
            Shader.SetGlobalVector("_LE_CloudShift", new Vector4(sa.x, sa.y, sb.x, sb.y));

            // ---- their shade on the land ----
            if (frame % ShadeEvery == 0 || lost)
            {
                maps.SetVector("_LE_CloudOrigin", new Vector4(stand.x, stand.y, 1f / ShadeSize));
                maps.SetVector("_LE_ShadeSize", new Vector4(1f / ShadeSize, settings.cloudShadeWidth,
                    (1f - Mathf.Clamp01(o.overcast * 2f)) * Mathf.InverseLerp(0.03f, 0.12f, light.y) * settings.cloudShade));
                Draw(shade, 2);
                shadeCentre = eye;
                if (Application.isPlaying && SystemInfo.supportsAsyncGPUReadback)
                    AsyncGPUReadback.Request(shade, 0, ShadeSize / 2, 1, ShadeSize / 2, 1, 0, 1, r => { if (!r.hasError) shadeNow = r.GetData<byte>()[0] / 255f; });
            }
            Shade = Mathf.MoveTowards(Shade, shadeNow, dt * 0.5f);
            Shader.SetGlobalTexture("_LE_CloudShade", shade);
            Shader.SetGlobalVector("_LE_CloudShadeArea", new Vector4(shadeCentre.x, shadeCentre.y, 1f / settings.cloudShadeWidth, Shade));
            frame++;
        }

        private Vector2 shadeCentre;

        private void DrawClouds(int picture, Vector2 stand, int fromRow, int rows, int grain)
        {
            drawnAt[picture] = stand;
            maps.SetVector("_LE_CloudOrigin", new Vector4(stand.x, stand.y, 1f / clouds[picture].width, grain % 64));
            Draw(clouds[picture], 1, fromRow, rows);
            if (rows == clouds[picture].height) clouds[picture].GenerateMips();
        }

        /// <summary>How cloudy a fair day is: drifts through the hours, the same for everyone in the world.</summary>
        private float Cover(double hours)
        {
            float n = Mathf.PerlinNoise((float)(hours * settings.cloudChangePerHour % 1000.0), GameSession.Seed % 997 * 0.37f);
            return Mathf.Lerp(settings.fairClouds.x, settings.fairClouds.y, Mathf.InverseLerp(0.25f, 0.75f, n));
        }
    }
}
