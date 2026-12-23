using System.Threading.Tasks;
using LastEmber.Core;
using UnityEditor;
using UnityEngine;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Works out how sunlight scatters in the air (Rayleigh, Mie, ozone, light bounced many times; method and constants from
    /// Hillaire 2020, "A Scalable and Production Ready Sky and Atmosphere Rendering Technique", and Bruneton 2017) and saves it for the game,
    /// so playing costs only a texture read.
    /// </summary>
    public static class SkyAtmosphereBaker
    {
        public const string AssetPath = "Assets/_Game/Data/Sky/SkyAtmosphere.asset";

        // kilometres; scattering per kilometre at sea level
        private const double Ground = 6360, Top = 6460;
        private const float EyeHeight = 0.15f;
        private const float HazePerKm = 0.02f, HazeWhite = 0.92f, GroundAlbedo = 0.25f; // clear, slightly dusty air

        // Real light is a whole spectrum: working in three colours turns twilight purple. The sky is worked out for 15
        // wavelengths, three at a time, and only then turned into red, green and blue.
        private const int Bands = 5, FirstWave = 400, WaveStep = 20;
        private static Vector3 airScatter, ozone, hazeOut;
        /// <summary>How much ozone swallows from 400 nm on, every 20 nm (1e-25 m2), and molecules per kilometre and m2 at its thickest (1e25).</summary>
        private static readonly float[] OzoneAt = { 0.0001f, 0.0008f, 0.0055f, 0.0158f, 0.0367f, 0.0775f, 0.148f, 0.2139f, 0.3091f, 0.4266f, 0.5019f, 0.374f, 0.2662f, 0.1852f, 0.1209f };
        private const float OzoneThick = 5.37e-3f;

        private const int Az = 24, El = 48, Sun = 64, TransH = 48, TransMu = 192, MultiH = 16, MultiMu = 48;
        private static Vector3[] trans, multi;

        [MenuItem("Tools/Last Ember/Bake Sky")]
        public static SkyAtmosphere Bake()
        {
            var sum = new Color[7][];
            var white = Vector3.zero;
            var bands = new Vector3[Bands][];
            for (int b = 0; b < Bands; b++)
            {
                bands[b] = new Vector3[3];
                for (int i = 0; i < 3; i++) { bands[b][i] = Seen(FirstWave + WaveStep * (b * 3 + i)); white += bands[b][i]; }
            }
            SkyAtmosphere a = null;
            for (int b = 0; b < Bands; b++)
            {
                for (int i = 0; i < 3; i++)
                {
                    float um = (FirstWave + WaveStep * (b * 3 + i)) / 1000f;
                    airScatter[i] = 1.24062e-3f / (um * um * um * um);
                    hazeOut[i] = HazePerKm * Mathf.Pow(um / 0.55f, -1.2f);
                    ozone[i] = OzoneAt[b * 3 + i] * OzoneThick;
                }
                a = BakeBand(out var air, out var haze);
                var parts = new[] { a.sun, a.up, a.side, a.horizonAir, a.horizonHaze, air, haze };
                for (int k = 0; k < parts.Length; k++)
                {
                    sum[k] ??= new Color[parts[k].Length];
                    for (int i = 0; i < parts[k].Length; i++)
                    {
                        Color c = parts[k][i];
                        Vector3 rgb = Div(bands[b][0] * c.r + bands[b][1] * c.g + bands[b][2] * c.b, white);
                        sum[k][i] += new Color(rgb.x, rgb.y, rgb.z, 0f);
                    }
                }
            }
            // a screen cannot show the purest sunset reds: bring every colour a little towards grey, as film does
            foreach (var part in sum) for (int i = 0; i < part.Length; i++)
            {
                Color c = part[i]; float grey = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                c = Color.LerpUnclamped(c, new Color(grey, grey, grey), 0.08f);
                part[i] = new Color(Mathf.Max(0f, c.r), Mathf.Max(0f, c.g), Mathf.Max(0f, c.b), 1f);
            }
            a.sun = sum[0]; a.up = sum[1]; a.side = sum[2]; a.horizonAir = sum[3]; a.horizonHaze = sum[4];
            a.air = Volume("SkyAir", sum[5]); a.haze = Volume("SkyHaze", sum[6]);
            return Save(a);
        }

        /// <summary>What sunlight of one wavelength adds to red, green and blue (CIE 1931 eye, fit by Wyman 2013; sun as a 5778 K body).</summary>
        private static Vector3 Seen(float nm)
        {
            float G(float peak, float low, float high) { float t = (nm - peak) * (nm < peak ? low : high); return Mathf.Exp(-0.5f * t * t); }
            float x = 0.362f * G(442f, 0.0624f, 0.0374f) + 1.056f * G(599.8f, 0.0264f, 0.0323f) - 0.065f * G(501.1f, 0.049f, 0.0382f);
            float y = 0.821f * G(568.8f, 0.0213f, 0.0247f) + 0.286f * G(530.9f, 0.0613f, 0.0322f);
            float z = 1.217f * G(437f, 0.0845f, 0.0278f) + 0.681f * G(459f, 0.0385f, 0.0725f);
            float um = nm / 1000f, light = 1f / (Mathf.Pow(um, 5f) * (Mathf.Exp(14388f / (um * 1000f * 5.778f)) - 1f));
            return new Vector3(3.2406f * x - 1.5372f * y - 0.4986f * z, -0.9689f * x + 1.8758f * y + 0.0415f * z, 0.0557f * x - 0.204f * y + 1.057f * z) * light;
        }

        private static SkyAtmosphere BakeBand(out Color[] airOut, out Color[] hazeOut)
        {
            BakeTransmittance();
            BakeMulti();
            var air = new Vector3[Az * El * Sun]; var haze = new Vector3[Az * El * Sun];
            var a = ScriptableObject.CreateInstance<SkyAtmosphere>();
            a.sun = new Color[Sun]; a.up = new Color[Sun]; a.side = new Color[Sun];
            a.horizonAir = new Color[Sun * a.horizonColumns]; a.horizonHaze = new Color[Sun * a.horizonColumns];
            int columns = a.horizonColumns;
            Parallel.For(0, Sun, k =>
            {
                float s = SkyAtmosphere.SinFromCoord(k / (Sun - 1f));
                if (s < -0.36f) return; // far below the horizon: no light left
                Vector3 up = Vector3.zero, side = Vector3.zero;
                for (int j = 0; j < El; j++)
                {
                    float v = j / (El - 1f), sinV = v * v;
                    for (int i = 0; i < Az; i++)
                    {
                        March(sinV, Mathf.Cos(Mathf.PI * i / (Az - 1f)), s, out var ra, out var rh);
                        air[(k * El + j) * Az + i] = ra; haze[(k * El + j) * Az + i] = rh;
                    }
                }
                // light on the ground and on upright things: the sky added up over half a sphere
                const int stepsEl = 32, stepsAz = 48;
                for (int j = 0; j < stepsEl; j++)
                {
                    float e = (j + 0.5f) / stepsEl * Mathf.PI / 2f, sinV = Mathf.Sin(e), cosV = Mathf.Cos(e);
                    for (int i = 0; i < stepsAz; i++)
                    {
                        float phi = (i + 0.5f) / stepsAz * Mathf.PI;
                        float cosAngle = sinV * s + cosV * Mathf.Sqrt(Mathf.Max(0f, 1f - s * s)) * Mathf.Cos(phi);
                        Vector3 L = Look(air, k, phi, sinV) + Look(haze, k, phi, sinV) * SkyAtmosphere.Glow(cosAngle);
                        float solid = cosV * (Mathf.PI / 2f / stepsEl) * (2f * Mathf.PI / stepsAz);
                        up += L * (solid * sinV / Mathf.PI);
                        side += L * (solid * cosV / Mathf.PI / Mathf.PI);
                    }
                }
                a.up[k] = C(up); a.side[k] = C(side);
                // the disc is half a degree wide: it goes down behind the horizon little by little
                float disc = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.012f, 0.006f, s));
                a.sun[k] = C(Transmittance(EyeHeight, Mathf.Max(s, 0.0005f)) * disc);
                for (int i = 0; i < columns; i++)
                {
                    float phi = Mathf.PI * i / (columns - 1f);
                    a.horizonAir[k * columns + i] = C(Look(air, k, phi, 0.02f));
                    a.horizonHaze[k * columns + i] = C(Look(haze, k, phi, 0.02f));
                }
            });

            airOut = System.Array.ConvertAll(air, C); hazeOut = System.Array.ConvertAll(haze, C);
            return a;
        }

        private static SkyAtmosphere Save(SkyAtmosphere a)
        {
            ProjectSetup.EnsureFolder("Assets/_Game/Data/Sky");
            a.cloudNoise = CloudNoise(96);
            a.maps = Shader.Find("Hidden/Last Ember/Sky Maps");
            // keep the asset's identity when baking again: settings and scenes point at it
            var old = AssetDatabase.LoadAssetAtPath<SkyAtmosphere>(AssetPath);
            if (old != null)
            {
                foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(AssetPath)) if (sub is Texture3D) Object.DestroyImmediate(sub, true);
                EditorUtility.CopySerialized(a, old);
                Object.DestroyImmediate(a);
                a = old;
                a.name = "SkyAtmosphere";
            }
            else AssetDatabase.CreateAsset(a, AssetPath);
            foreach (var t in new[] { a.air, a.haze, a.cloudNoise }) AssetDatabase.AddObjectToAsset(t, a);
            EditorUtility.SetDirty(a);
            AssetDatabase.SaveAssets();
            trans = multi = null;
            return a;
        }

        private static Color C(Vector3 v) => new Color(v.x, v.y, v.z, 1f);
        private static Vector3 Mul(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        private static Vector3 Div(Vector3 a, Vector3 b) => new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);
        private static Vector3 Exp(Vector3 v) => new Vector3(Mathf.Exp(v.x), Mathf.Exp(v.y), Mathf.Exp(v.z));

        private static void Medium(float h, out Vector3 air, out Vector3 haze, out Vector3 extinction)
        {
            air = airScatter * Mathf.Exp(-h / 8f);
            float m = Mathf.Exp(-h / 1.2f);
            haze = hazeOut * (HazeWhite * m);
            extinction = air + hazeOut * m + ozone * Mathf.Max(0f, 1f - Mathf.Abs(h - 25f) / 15f);
        }

        private static float ToTop(double r, double mu) => (float)(-r * mu + System.Math.Sqrt(System.Math.Max(0, r * r * (mu * mu - 1) + Top * Top)));
        private static float ToGround(double r, double mu)
        {
            double d = r * r * (mu * mu - 1) + Ground * Ground;
            return mu < 0 && d >= 0 ? (float)(-r * mu - System.Math.Sqrt(d)) : -1f;
        }
        private static float HorizonMu(float h) { double x = Ground / (Ground + h); return -(float)System.Math.Sqrt(System.Math.Max(0, 1 - x * x)); }

        // light left after the way out of the air, by height and angle (angle measured from that height's own horizon)
        private static void BakeTransmittance()
        {
            trans = new Vector3[TransH * TransMu];
            Parallel.For(0, TransH, j =>
            {
                float y = j / (TransH - 1f), h = y * y * 100f, low = HorizonMu(h);
                for (int i = 0; i < TransMu; i++)
                {
                    float x = i / (TransMu - 1f), mu = low + (1f - low) * x * x;
                    double r = Ground + h; float t = ToTop(r, mu);
                    const int n = 200; Vector3 depth = Vector3.zero;
                    for (int k = 0; k < n; k++)
                    {
                        double a = (k + 0.5) / n; double d = t * a * a; float dt = (float)(t * 2 * a / n);
                        Medium((float)(System.Math.Sqrt(r * r + d * d + 2 * r * d * mu) - Ground), out _, out _, out var e);
                        depth += e * dt;
                    }
                    trans[j * TransMu + i] = Exp(-depth);
                }
            });
        }

        private static Vector3 Transmittance(float h, float mu)
        {
            h = Mathf.Clamp(h, 0f, 100f);
            float low = HorizonMu(h);
            if (mu < low - 0.004f) return Vector3.zero;                                     // the planet is in the way
            float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(low - 0.004f, low + 0.004f, mu));
            float x = Mathf.Sqrt(Mathf.Clamp01((mu - low) / (1f - low))) * (TransMu - 1), y = Mathf.Sqrt(h / 100f) * (TransH - 1);
            int i = Mathf.Min((int)x, TransMu - 2), j = Mathf.Min((int)y, TransH - 2);
            var a = Vector3.Lerp(trans[j * TransMu + i], trans[j * TransMu + i + 1], x - i);
            var b = Vector3.Lerp(trans[(j + 1) * TransMu + i], trans[(j + 1) * TransMu + i + 1], x - i);
            return Vector3.Lerp(a, b, y - j) * edge;
        }

        // light that has bounced in the air twice or more, the same in all directions
        private static void BakeMulti()
        {
            multi = new Vector3[MultiH * MultiMu];
            Parallel.For(0, MultiH, j =>
            {
                float y = j / (MultiH - 1f), h = Mathf.Max(0.01f, y * y * 100f);
                for (int i = 0; i < MultiMu; i++)
                {
                    float mus = SkyAtmosphere.SinFromCoord(i / (MultiMu - 1f)), sins = Mathf.Sqrt(Mathf.Max(0f, 1f - mus * mus));
                    Vector3 second = Vector3.zero, factor = Vector3.zero;
                    const int nt = 12, np = 12, steps = 24;
                    for (int a = 0; a < nt; a++) for (int b = 0; b < np; b++)
                    {
                        float mu = 1f - 2f * (a + 0.5f) / nt, sin = Mathf.Sqrt(1f - mu * mu);
                        float cosSun = mu * mus + sin * sins * Mathf.Cos(2f * Mathf.PI * (b + 0.5f) / np);
                        double r = Ground + h; float g = ToGround(r, mu), t = g > 0f ? g : ToTop(r, mu), dt = t / steps;
                        Vector3 T = Vector3.one, L = Vector3.zero, F = Vector3.zero;
                        for (int k = 0; k < steps; k++)
                        {
                            double d = (k + 0.5) * dt, rr = System.Math.Sqrt(r * r + d * d + 2 * r * d * mu);
                            Medium((float)(rr - Ground), out var sa, out var sh, out var ext);
                            Vector3 sc = sa + sh, seg = Exp(-ext * dt), whole = Div(Vector3.one - seg, ext);
                            L += Mul(T, Mul(Mul(sc, Transmittance((float)(rr - Ground), (float)((r * mus + d * cosSun) / rr))), whole)) / (4f * Mathf.PI);
                            F += Mul(T, Mul(sc, whole));
                            T = Mul(T, seg);
                        }
                        if (g > 0f)
                        {
                            float ms = (float)((r * mus + t * cosSun) / Ground);
                            L += Mul(T, Transmittance(0f, ms)) * (Mathf.Max(0f, ms) * GroundAlbedo / Mathf.PI);
                        }
                        second += L / (nt * np); factor += F / (nt * np);
                    }
                    multi[j * MultiMu + i] = Div(second, Vector3.one - factor);
                }
            });
        }

        private static Vector3 Multi(float h, float mus)
        {
            float x = SkyAtmosphere.SunCoord(mus) * (MultiMu - 1), y = Mathf.Sqrt(Mathf.Clamp01(h / 100f)) * (MultiH - 1);
            int i = Mathf.Clamp((int)x, 0, MultiMu - 2), j = Mathf.Min((int)y, MultiH - 2);
            var a = Vector3.Lerp(multi[j * MultiMu + i], multi[j * MultiMu + i + 1], x - i);
            var b = Vector3.Lerp(multi[(j + 1) * MultiMu + i], multi[(j + 1) * MultiMu + i + 1], x - i);
            return Vector3.Lerp(a, b, y - j);
        }

        /// <summary>Follows one line of sight out of the air and adds up the light scattered into it.</summary>
        private static void March(float sinV, float cosPhi, float s, out Vector3 air, out Vector3 haze)
        {
            const int n = 64;
            double r = Ground + EyeHeight;
            float cosAngle = sinV * s + Mathf.Sqrt(1f - sinV * sinV) * Mathf.Sqrt(Mathf.Max(0f, 1f - s * s)) * cosPhi;
            float phase = 3f / (16f * Mathf.PI) * (1f + cosAngle * cosAngle), t = ToTop(r, sinV);
            Vector3 T = Vector3.one; air = haze = Vector3.zero;
            for (int k = 0; k < n; k++)
            {
                double a = (k + 0.5) / n, d = t * a * a; float dt = (float)(t * 2 * a / n);
                double rr = System.Math.Sqrt(r * r + d * d + 2 * r * d * sinV); float h = (float)(rr - Ground);
                Medium(h, out var sa, out var sh, out var ext);
                float mus = (float)((r * s + d * cosAngle) / rr);
                Vector3 light = Transmittance(h, mus), seg = Exp(-ext * dt), whole = Mul(T, Div(Vector3.one - seg, ext));
                air += Mul(whole, Mul(sa, light) * phase + Mul(sa + sh, Multi(h, mus)));
                haze += Mul(whole, Mul(light, sh));
                T = Mul(T, seg);
            }
        }

        private static Vector3 Look(Vector3[] table, int k, float phi, float sinV)
        {
            float x = phi / Mathf.PI * (Az - 1), y = Mathf.Sqrt(sinV) * (El - 1);
            int i = Mathf.Min((int)x, Az - 2), j = Mathf.Min((int)y, El - 2), o = k * El * Az;
            var a = Vector3.Lerp(table[o + j * Az + i], table[o + j * Az + i + 1], x - i);
            var b = Vector3.Lerp(table[o + (j + 1) * Az + i], table[o + (j + 1) * Az + i + 1], x - i);
            return Vector3.Lerp(a, b, y - j);
        }

        private static Texture3D Volume(string name, Color[] data)
        {
            var t = new Texture3D(Az, El, Sun, TextureFormat.RGBAHalf, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.SetPixels(data); t.Apply(false, true);
            return t;
        }

        // ---------- Clouds ----------

        /// <summary>Tileable billows (puffy cells joined by soft noise) and finer wisps.</summary>
        private static Texture3D CloudNoise(int n)
        {
            var px = new Color32[n * n * n];
            Parallel.For(0, n, z =>
            {
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    var p = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) / n;
                    float soft = Soft(p, 4, 1) * 0.55f + Soft(p, 8, 2) * 0.3f + Soft(p, 16, 3) * 0.15f;           // about 0..1
                    float puffs = Cells(p, 5, 4) * 0.6f + Cells(p, 10, 5) * 0.28f + Cells(p, 20, 6) * 0.12f;
                    float billow = Mathf.Clamp01(Mathf.InverseLerp(-0.35f, 1f, soft * 1.25f - 0.12f - (1f - puffs) * 0.75f));
                    float wisps = Cells(p, 8, 7) * 0.55f + Cells(p, 16, 8) * 0.3f + Cells(p, 32, 9) * 0.15f;
                    px[(z * n + y) * n + x] = new Color32((byte)(billow * 255f), (byte)(Mathf.Clamp01(wisps) * 255f), 0, 255);
                }
            });
            // stretch the billows over the whole 0..1 range
            int lo = 255, hi = 0; foreach (var c in px) { lo = Mathf.Min(lo, c.r); hi = Mathf.Max(hi, c.r); }
            for (int i = 0; i < px.Length; i++) px[i].r = (byte)((px[i].r - lo) * 255 / Mathf.Max(1, hi - lo));
            var t = new Texture3D(n, n, n, TextureFormat.RG16, true) { name = "CloudNoise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        private static uint Hash(int x, int y, int z, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177 + seed * 974711);
            h = (h ^ (h >> 13)) * 1274126177u; return h ^ (h >> 16);
        }
        private static int Wrap(int v, int n) => ((v % n) + n) % n;

        private static float Soft(Vector3 p, int cells, int seed)
        {
            p *= cells; int X = Mathf.FloorToInt(p.x), Y = Mathf.FloorToInt(p.y), Z = Mathf.FloorToInt(p.z);
            float fx = p.x - X, fy = p.y - Y, fz = p.z - Z;
            float V(int a, int b, int c) => (Hash(Wrap(X + a, cells), Wrap(Y + b, cells), Wrap(Z + c, cells), seed) & 0xffff) / 65535f;
            float S(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
            float u = S(fx), v = S(fy), w = S(fz);
            float a0 = Mathf.Lerp(Mathf.Lerp(V(0, 0, 0), V(1, 0, 0), u), Mathf.Lerp(V(0, 1, 0), V(1, 1, 0), u), v);
            float a1 = Mathf.Lerp(Mathf.Lerp(V(0, 0, 1), V(1, 0, 1), u), Mathf.Lerp(V(0, 1, 1), V(1, 1, 1), u), v);
            return Mathf.Lerp(a0, a1, w);
        }

        /// <summary>1 in the middle of a cell, 0 between cells.</summary>
        private static float Cells(Vector3 p, int cells, int seed)
        {
            p *= cells; int X = Mathf.FloorToInt(p.x), Y = Mathf.FloorToInt(p.y), Z = Mathf.FloorToInt(p.z);
            float best = 9f;
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) for (int c = -1; c <= 1; c++)
            {
                uint h = Hash(Wrap(X + a, cells), Wrap(Y + b, cells), Wrap(Z + c, cells), seed);
                var q = new Vector3(X + a + (h & 1023) / 1023f, Y + b + ((h >> 10) & 1023) / 1023f, Z + c + ((h >> 20) & 1023) / 1023f) - p;
                best = Mathf.Min(best, q.sqrMagnitude);
            }
            return 1f - Mathf.Clamp01(Mathf.Sqrt(best));
        }
    }
}
