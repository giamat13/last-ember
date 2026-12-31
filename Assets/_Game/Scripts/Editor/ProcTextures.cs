using System.Collections.Generic;
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Placeholder textures made from tileable noise and saved as PNG (so they can be swapped for photo textures
    /// later without touching materials). If a file with the same name already exists in ThirdParty, that one wins.
    /// </summary>
    public static class ProcTextures
    {
        public const string Folder = "Assets/_Game/Art/Textures/Generated";
        public const string ThirdPartyFolder = "Assets/_Game/Art/Textures/ThirdParty";

        public static Texture2D Make(string name, int size, Func<float, float, Color> f, bool alpha = false, int maxSize = 1024, bool clamp = false)
        {
            // A real (photo) texture dropped into ThirdParty with the same name replaces the generated one.
            foreach (var ext in new[] { ".png", ".jpg" })
            {
                var tp = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ThirdPartyFolder}/{name}{ext}");
                if (tp != null) return tp;
            }

            ProjectSetup.EnsureFolder(Folder);
            string path = $"{Folder}/{name}.png";
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = f((x + 0.5f) / size, (y + 0.5f) / size);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;
            imp.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            imp.alphaIsTransparency = alpha;
            imp.mipmapEnabled = true;
            imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.maxTextureSize = maxSize;
            imp.sRGBTexture = true;
            imp.textureCompression = TextureImporterCompression.Compressed;
            imp.anisoLevel = 2;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------- Tileable noise ----------

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 982451653;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>Value noise that wraps every <paramref name="period"/> cells (0..1 in u/v tiles).</summary>
        public static float Value(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = Smooth(x - x0), fy = Smooth(y - y0);
            int Wrap(int a) => ((a % period) + period) % period;
            float a00 = Hash(Wrap(x0), Wrap(y0), seed), a10 = Hash(Wrap(x0 + 1), Wrap(y0), seed);
            float a01 = Hash(Wrap(x0), Wrap(y0 + 1), seed), a11 = Hash(Wrap(x0 + 1), Wrap(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a00, a10, fx), Mathf.Lerp(a01, a11, fx), fy);
        }

        /// <summary>Fractal (fbm) tileable noise, roughly 0..1.</summary>
        public static float Fbm(float u, float v, int period, int seed, int octaves = 5, float gain = 0.5f)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += Value(u, v, period << o, seed + o * 31) * amp;
                norm += amp;
                amp *= gain;
            }
            return sum / norm;
        }

        /// <summary>Ridged noise (cracks), 0..1 where 1 is a crack line.</summary>
        public static float Ridge(float u, float v, int period, int seed, int octaves = 4)
        {
            float n = Fbm(u, v, period, seed, octaves);
            return 1f - Mathf.Abs(n * 2f - 1f);
        }

        /// <summary>Anisotropic fbm: different periods along u and v (bark, wood grain).</summary>
        public static float Stretched(float u, float v, int periodU, int periodV, int seed, int octaves = 4)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                int pu = periodU << o, pv = periodV << o;
                float x = u * pu, y = v * pv;
                int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
                float fx = Smooth(x - x0), fy = Smooth(y - y0);
                int Wu(int a) => ((a % pu) + pu) % pu;
                int Wv(int a) => ((a % pv) + pv) % pv;
                int s = seed + o * 17;
                float a00 = Hash(Wu(x0), Wv(y0), s), a10 = Hash(Wu(x0 + 1), Wv(y0), s);
                float a01 = Hash(Wu(x0), Wv(y0 + 1), s), a11 = Hash(Wu(x0 + 1), Wv(y0 + 1), s);
                sum += Mathf.Lerp(Mathf.Lerp(a00, a10, fx), Mathf.Lerp(a01, a11, fx), fy) * amp;
                norm += amp; amp *= 0.5f;
            }
            return sum / norm;
        }

        private static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, Mathf.Clamp01(t));

        // ---------- The game's textures ----------

        public static Texture2D GroundGrass() => Make("T_Ground_Grass", 512, (u, v) =>
        {
            float n = Fbm(u, v, 4, 11);
            float fine = Fbm(u, v, 32, 12, 3);
            var dry = new Color(0.42f, 0.40f, 0.22f);
            var green = new Color(0.25f, 0.30f, 0.13f);
            var c = Mix(green, dry, n * 1.3f - 0.2f);
            c *= 0.75f + fine * 0.45f;
            if (Value(u, v, 96, 13) > 0.86f) c *= 0.7f; // dark tufts
            c.a = 1f; return c;
        });

        public static Texture2D GroundDirt() => Make("T_Ground_Dirt", 512, (u, v) =>
        {
            float n = Fbm(u, v, 6, 21);
            float pebbles = Value(u, v, 64, 22);
            var c = Mix(new Color(0.24f, 0.19f, 0.14f), new Color(0.38f, 0.31f, 0.23f), n);
            if (pebbles > 0.8f) c = Mix(c, new Color(0.45f, 0.43f, 0.40f), (pebbles - 0.8f) * 5f);
            c *= 0.85f + Fbm(u, v, 48, 23, 2) * 0.3f;
            c.a = 1f; return c;
        });

        public static Texture2D GroundRock() => Make("T_Ground_Rock", 512, (u, v) =>
        {
            float n = Fbm(u, v, 4, 31);
            float cracks = Mathf.Pow(Ridge(u, v, 6, 32), 8f);
            var c = Mix(new Color(0.33f, 0.33f, 0.32f), new Color(0.52f, 0.51f, 0.48f), n);
            c *= 1f - cracks * 0.55f;
            float lichen = Fbm(u, v, 12, 33, 3);
            if (lichen > 0.62f) c = Mix(c, new Color(0.48f, 0.50f, 0.36f), (lichen - 0.62f) * 4f);
            c.a = 1f; return c;
        });

        public static Texture2D GroundGravel() => Make("T_Ground_Gravel", 512, (u, v) =>
        {
            float stones = Value(u, v, 48, 41);
            float shade = Fbm(u, v, 96, 42, 2);
            var c = Mix(new Color(0.30f, 0.29f, 0.27f), new Color(0.58f, 0.56f, 0.52f), stones);
            c *= 0.7f + shade * 0.5f;
            c.a = 1f; return c;
        });

        /// <summary>Wind-packed snow: bright, faintly blue in the hollows, with low ripples and a few glints.</summary>
        public static Texture2D GroundSnow() => Make("T_Ground_Snow", 512, (u, v) =>
        {
            float n = Fbm(u, v, 4, 61);
            float ripples = Mathf.Sin((u * 9f + Fbm(u, v, 3, 62) * 2.5f) * Mathf.PI * 2f) * 0.5f + 0.5f;
            var c = Mix(new Color(0.74f, 0.79f, 0.87f), new Color(0.93f, 0.94f, 0.96f), n * 0.8f + ripples * 0.25f);
            c *= 0.95f + Fbm(u, v, 64, 63, 2) * 0.08f;
            if (Value(u, v, 160, 64) > 0.97f) c = Mix(c, Color.white, 0.6f); // glints
            c.a = 1f; return c;
        });

        /// <summary>
        /// Footprints pressed into snow, one per cell of a 3 x 2 atlas (TrackKind order): wrapped human foot, reindeer
        /// hoof with dewclaws, wolf paw, hare group, bear, mammoth. Toes point up the cell (+v). Shaded hollow on alpha.
        /// </summary>
        public static Texture2D SnowPrints() => Make("T_SnowPrints", 512, (u, v) =>
        {
            int col = Mathf.Min(2, (int)(u * 3f)), row = Mathf.Min(1, (int)(v * 2f));
            float x = (u * 3f - col) * 2f - 1f, y = (v * 2f - row) * 2f - 1f;
            float E(float cx, float cy, float rx, float ry)
            {
                float dx = (x - cx) / rx, dy = (y - cy) / ry;
                return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - dx * dx - dy * dy) / 0.35f));
            }
            float d = 0f;
            switch (row * 3 + col)
            {
                case 0: // human, feet wrapped in hide: heel and ball, no toes
                    d = Mathf.Max(E(0f, -0.5f, 0.55f, 0.45f), Mathf.Max(E(0.05f, 0f, 0.5f, 0.5f), E(0.08f, 0.45f, 0.72f, 0.45f)));
                    break;
                case 1: // reindeer: two broad crescents and the dewclaws behind
                    d = Mathf.Max(Mathf.Max(E(-0.33f, 0.15f, 0.3f, 0.7f), E(0.33f, 0.15f, 0.3f, 0.7f)),
                                  Mathf.Max(E(-0.5f, -0.8f, 0.14f, 0.13f), E(0.5f, -0.8f, 0.14f, 0.13f)));
                    break;
                case 2: // wolf: pad, four toes, claw tips
                    d = Mathf.Max(E(0f, -0.4f, 0.45f, 0.32f), Mathf.Max(Mathf.Max(E(-0.2f, 0.42f, 0.2f, 0.26f), E(0.2f, 0.42f, 0.2f, 0.26f)),
                                  Mathf.Max(E(-0.55f, 0.02f, 0.18f, 0.24f), E(0.55f, 0.02f, 0.18f, 0.24f))));
                    d = Mathf.Max(d, Mathf.Max(E(-0.22f, 0.85f, 0.07f, 0.09f), E(0.22f, 0.85f, 0.07f, 0.09f)) * 0.8f);
                    break;
                case 3: // hare: the long hind feet land ahead of the small front ones
                    d = Mathf.Max(Mathf.Max(E(-0.33f, 0.4f, 0.2f, 0.5f), E(0.33f, 0.4f, 0.2f, 0.5f)),
                                  Mathf.Max(E(-0.06f, -0.4f, 0.17f, 0.18f), E(0.06f, -0.82f, 0.17f, 0.15f)));
                    break;
                case 4: // bear: wide pad and heel, five toes in an arc
                    d = Mathf.Max(E(0f, -0.15f, 0.8f, 0.42f), E(0f, -0.6f, 0.55f, 0.35f));
                    for (int i = 0; i < 5; i++)
                    {
                        float tx = -0.6f + i * 0.3f;
                        d = Mathf.Max(d, E(tx, 0.62f - Mathf.Abs(tx) * 0.3f, 0.15f, 0.17f));
                    }
                    break;
                default: // mammoth: a great round dent with cracked edges
                    d = E(0f, 0f, 0.9f, 0.9f) * (0.85f + 0.15f * Fbm(u, v, 24, 65, 3));
                    break;
            }
            var c = Mix(new Color(0.9f, 0.92f, 0.96f), new Color(0.5f, 0.58f, 0.72f), d);
            c.a = Mathf.Pow(d, 0.8f) * 0.9f;
            return c;
        }, alpha: true, maxSize: 512, clamp: true);

        public static Texture2D Rock() => Make("T_Rock", 512, (u, v) =>
        {
            float n = Fbm(u, v, 3, 51);
            float cracks = Mathf.Pow(Ridge(u, v, 5, 52), 10f);
            var c = Mix(new Color(0.36f, 0.36f, 0.35f), new Color(0.58f, 0.57f, 0.54f), n);
            c *= (1f - cracks * 0.5f) * (0.85f + Fbm(u, v, 40, 53, 2) * 0.3f);
            float lichen = Fbm(u, v, 8, 54, 3);
            if (lichen > 0.6f) c = Mix(c, new Color(0.55f, 0.56f, 0.40f), (lichen - 0.6f) * 3f);
            c.a = 1f; return c;
        });

        public static Texture2D BarkSpruce() => Make("T_Bark_Spruce", 512, (u, v) =>
        {
            float grain = Stretched(u, v, 16, 3, 61);
            float plates = Mathf.Pow(Ridge(u, v, 10, 62, 3), 6f);
            var c = Mix(new Color(0.20f, 0.15f, 0.11f), new Color(0.36f, 0.29f, 0.22f), grain);
            c *= 1f - plates * 0.5f;
            c.a = 1f; return c;
        });

        public static Texture2D Needles() => Make("T_Needles", 256, (u, v) =>
        {
            float n = Fbm(u, v, 8, 81, 4);
            float fine = Value(u, v, 64, 82);
            var c = Mix(new Color(0.07f, 0.13f, 0.08f), new Color(0.16f, 0.24f, 0.13f), n);
            c *= 0.7f + fine * 0.5f;
            c.a = 1f; return c;
        });

        public static Texture2D BirchLeaves() => Make("T_Leaves_Birch", 256, (u, v) =>
        {
            float n = Fbm(u, v, 8, 91, 4);
            float fine = Value(u, v, 48, 92);
            var c = Mix(new Color(0.22f, 0.32f, 0.12f), new Color(0.45f, 0.52f, 0.20f), n);
            c *= 0.7f + fine * 0.5f;
            c.a = 1f; return c;
        });

        public static Texture2D Wood() => Make("T_Wood", 256, (u, v) =>
        {
            float grain = Stretched(u, v, 24, 2, 101, 3);
            var c = Mix(new Color(0.38f, 0.28f, 0.18f), new Color(0.58f, 0.46f, 0.32f), grain);
            c.a = 1f; return c;
        });

        public static Texture2D Fur(string name, Color dark, Color light, int seed) => Make(name, 256, (u, v) =>
        {
            float streak = Stretched(u, v, 48, 6, seed, 3);
            float patch = Fbm(u, v, 3, seed + 5, 3);
            var c = Mix(dark, light, patch * 0.7f + streak * 0.5f - 0.1f);
            c.a = 1f; return c;
        });

        public static Texture2D Skin() => Make("T_Skin", 256, (u, v) =>
        {
            float n = Fbm(u, v, 6, 121, 3);
            var c = Mix(new Color(0.55f, 0.38f, 0.28f), new Color(0.66f, 0.47f, 0.35f), n);
            c *= 0.95f + Value(u, v, 64, 122) * 0.08f;
            c.a = 1f; return c;
        });

        /// <summary>Grass blade sprite for terrain details (alpha).</summary>
        public static Texture2D GrassBlades() => Make("T_GrassBlades", 128, (u, v) =>
        {
            float a = 0f;
            float shade = 0f;
            for (int i = 0; i < 9; i++)
            {
                float cx = 0.08f + i * 0.105f + (Hash(i, 0, 131) - 0.5f) * 0.05f;
                float h = 0.55f + Hash(i, 1, 131) * 0.45f;
                float lean = (Hash(i, 2, 131) - 0.5f) * 0.25f;
                if (v > h) continue;
                float x = cx + lean * v * v;
                float w = 0.035f * (1f - v / h) + 0.004f;
                float d = Mathf.Abs(u - x);
                if (d < w) { a = 1f; shade = Mathf.Max(shade, v / h); }
            }
            var c = Mix(new Color(0.20f, 0.24f, 0.10f), new Color(0.55f, 0.55f, 0.30f), shade);
            c.a = a; return c;
        }, alpha: true, maxSize: 128, clamp: true);

        private static float SegDist(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay, t = Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy));
            return Mathf.Sqrt((px - ax - t * dx) * (px - ax - t * dx) + (py - ay - t * dy) * (py - ay - t * dy));
        }

        /// <summary>Distance to a hand (negative inside): a palm, four fingers and a thumb, turned by an angle.</summary>
        private static float HandDist(float u, float v, float cx, float cy, float deg)
        {
            float a = -deg * Mathf.Deg2Rad, x = u - cx, y = v - cy;
            float lx = x * Mathf.Cos(a) - y * Mathf.Sin(a), ly = x * Mathf.Sin(a) + y * Mathf.Cos(a);
            float d = Mathf.Sqrt(lx * lx + ly * ly) - 0.085f;
            for (int i = 0; i < 4; i++)
            {
                float fx = -0.05f + i * 0.033f, len = 0.15f + (i == 1 || i == 2 ? 0.03f : 0f) - (i == 3 ? 0.03f : 0f);
                d = Mathf.Min(d, SegDist(lx, ly, fx, 0.04f, fx * 1.25f, 0.04f + len) - 0.015f);
            }
            return Mathf.Min(d, SegDist(lx, ly, 0.07f, -0.03f, 0.17f, 0.07f) - 0.017f);
        }

        public static readonly string[] CavePaintNames = { "Hands", "Mammoth", "Reindeer", "Hunters", "Signs", "Winter", "Wolf", "Bear", "Sabre" };

        private static Vector2[] Line(params float[] xy)
        {
            var p = new Vector2[xy.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(xy[2 * i], xy[2 * i + 1]);
            return p;
        }

        private static Vector2[] Loop(float cx, float cy, float r, float from = 0f, float to = 360f, int n = 14)
        {
            var p = new Vector2[n + 1];
            for (int i = 0; i <= n; i++) { float a = Mathf.Lerp(from, to, (float)i / n) * Mathf.Deg2Rad; p[i] = new Vector2(cx + r * Mathf.Cos(a), cy + r * Mathf.Sin(a)); }
            return p;
        }

        /// <summary>The strokes of one painting, each a polyline in 0..1 (drawn by hand: no ellipses, no straight rulers).</summary>
        private static List<Vector2[]> CavePaintStrokes(int kind)
        {
            var s = new List<Vector2[]>();
            switch (kind)
            {
                case 1: // mammoth: back and hump, belly, four legs, trunk, tusk, a few hair strokes
                    s.Add(Line(0.9f, 0.16f, 0.88f, 0.3f, 0.84f, 0.42f, 0.78f, 0.56f, 0.68f, 0.62f, 0.55f, 0.66f, 0.42f, 0.74f, 0.3f, 0.66f, 0.2f, 0.5f, 0.18f, 0.36f, 0.22f, 0.3f));
                    s.Add(Line(0.82f, 0.36f, 0.74f, 0.34f, 0.6f, 0.32f, 0.45f, 0.33f, 0.3f, 0.32f, 0.22f, 0.3f));
                    s.Add(Line(0.3f, 0.32f, 0.31f, 0.1f)); s.Add(Line(0.39f, 0.33f, 0.37f, 0.1f));
                    s.Add(Line(0.6f, 0.32f, 0.6f, 0.1f)); s.Add(Line(0.7f, 0.34f, 0.73f, 0.12f));
                    s.Add(Line(0.82f, 0.4f, 0.92f, 0.34f, 0.95f, 0.26f));
                    s.Add(Line(0.3f, 0.5f, 0.45f, 0.52f)); s.Add(Line(0.32f, 0.42f, 0.5f, 0.44f)); s.Add(Line(0.5f, 0.56f, 0.64f, 0.54f));
                    break;
                case 2: // reindeer with big antlers
                    s.Add(Line(0.25f, 0.5f, 0.4f, 0.54f, 0.6f, 0.52f, 0.66f, 0.48f, 0.74f, 0.62f, 0.8f, 0.7f, 0.88f, 0.66f, 0.9f, 0.6f));
                    s.Add(Line(0.25f, 0.5f, 0.24f, 0.42f, 0.35f, 0.38f, 0.55f, 0.38f, 0.64f, 0.42f));
                    s.Add(Line(0.3f, 0.4f, 0.28f, 0.1f)); s.Add(Line(0.36f, 0.39f, 0.38f, 0.1f));
                    s.Add(Line(0.56f, 0.38f, 0.55f, 0.1f)); s.Add(Line(0.62f, 0.4f, 0.66f, 0.1f));
                    s.Add(Line(0.8f, 0.7f, 0.77f, 0.84f, 0.7f, 0.95f)); s.Add(Line(0.77f, 0.84f, 0.84f, 0.92f));
                    s.Add(Line(0.78f, 0.78f, 0.69f, 0.82f)); s.Add(Line(0.82f, 0.7f, 0.9f, 0.82f, 0.93f, 0.94f));
                    break;
                case 3: // hunters with spears, one behind the other
                    for (int i = 0; i < 3; i++)
                    {
                        float x = 0.2f + i * 0.28f, y = i == 1 ? 0.04f : 0f;
                        s.Add(Loop(x, 0.66f + y, 0.035f, 0f, 360f, 8));
                        s.Add(Line(x, 0.62f + y, x + 0.01f, 0.4f + y));
                        s.Add(Line(x + 0.01f, 0.4f + y, x - 0.06f, 0.18f + y)); s.Add(Line(x + 0.01f, 0.4f + y, x + 0.07f, 0.2f + y));
                        s.Add(Line(x, 0.56f + y, x + 0.1f, 0.6f + y));
                        s.Add(Line(x + 0.04f, 0.22f + y, x + 0.12f, 0.58f + y, x + 0.2f, 0.92f + y));
                    }
                    break;
                case 4: // signs: rows of dots, a zigzag, a spiral, a sun
                    for (int i = 0; i < 6; i++) s.Add(Line(0.08f + i * 0.07f, 0.88f, 0.082f + i * 0.07f, 0.885f));
                    s.Add(Line(0.1f, 0.62f, 0.18f, 0.74f, 0.26f, 0.6f, 0.34f, 0.74f, 0.42f, 0.6f, 0.5f, 0.74f));
                    var sp = new Vector2[28];
                    for (int i = 0; i < sp.Length; i++) { float a = i * 0.45f, r = 0.012f + i * 0.0045f; sp[i] = new Vector2(0.75f + r * Mathf.Cos(a), 0.7f + r * Mathf.Sin(a)); }
                    s.Add(sp);
                    s.Add(Loop(0.3f, 0.3f, 0.09f, 0f, 360f, 10));
                    for (int i = 0; i < 9; i++) { float a = i * 40f * Mathf.Deg2Rad; s.Add(Line(0.3f + 0.12f * Mathf.Cos(a), 0.3f + 0.12f * Mathf.Sin(a), 0.3f + 0.19f * Mathf.Cos(a), 0.3f + 0.19f * Mathf.Sin(a))); }
                    s.Add(Line(0.6f, 0.15f, 0.64f, 0.4f)); s.Add(Line(0.68f, 0.15f, 0.71f, 0.4f)); s.Add(Line(0.76f, 0.15f, 0.78f, 0.4f)); s.Add(Line(0.58f, 0.3f, 0.82f, 0.28f));
                    break;
                case 5: // winter: a snowflake over drifts, a bare tree
                    for (int i = 0; i < 6; i++)
                    {
                        float a = (i * 60f + 5f) * Mathf.Deg2Rad;
                        s.Add(Line(0.35f, 0.65f, 0.35f + 0.22f * Mathf.Cos(a), 0.65f + 0.22f * Mathf.Sin(a)));
                        s.Add(Loop(0.35f + 0.22f * Mathf.Cos(a), 0.65f + 0.22f * Mathf.Sin(a), 0.025f, 0f, 360f, 6));
                    }
                    s.Add(Line(0.08f, 0.22f, 0.25f, 0.3f, 0.45f, 0.2f, 0.7f, 0.28f, 0.92f, 0.18f));
                    s.Add(Line(0.12f, 0.12f, 0.35f, 0.17f, 0.6f, 0.11f, 0.85f, 0.14f));
                    s.Add(Line(0.75f, 0.27f, 0.76f, 0.8f)); s.Add(Line(0.76f, 0.5f, 0.66f, 0.66f)); s.Add(Line(0.76f, 0.58f, 0.88f, 0.74f)); s.Add(Line(0.76f, 0.7f, 0.69f, 0.84f));
                    break;
                case 6: // wolf sitting by a person
                    s.Add(Line(0.62f, 0.12f, 0.6f, 0.38f, 0.66f, 0.52f, 0.68f, 0.68f, 0.62f, 0.7f, 0.54f, 0.68f, 0.55f, 0.73f, 0.66f, 0.77f, 0.7f, 0.9f, 0.74f, 0.77f, 0.78f, 0.9f, 0.8f, 0.72f, 0.84f, 0.5f, 0.86f, 0.3f, 0.82f, 0.14f, 0.62f, 0.12f));
                    s.Add(Line(0.7f, 0.13f, 0.7f, 0.42f)); s.Add(Line(0.86f, 0.18f, 0.95f, 0.22f, 0.94f, 0.36f));
                    s.Add(Loop(0.24f, 0.7f, 0.055f, 0f, 360f, 9)); s.Add(Line(0.24f, 0.64f, 0.25f, 0.38f));
                    s.Add(Line(0.25f, 0.38f, 0.16f, 0.12f)); s.Add(Line(0.25f, 0.38f, 0.34f, 0.12f)); s.Add(Line(0.24f, 0.56f, 0.4f, 0.6f, 0.53f, 0.68f));
                    break;
                case 7: // bear: heavy humped body, small round ear, short legs
                    s.Add(Line(0.12f, 0.42f, 0.18f, 0.6f, 0.34f, 0.68f, 0.5f, 0.66f, 0.62f, 0.74f, 0.7f, 0.66f, 0.8f, 0.62f, 0.92f, 0.46f, 0.9f, 0.4f, 0.78f, 0.42f, 0.72f, 0.32f));
                    s.Add(Loop(0.76f, 0.66f, 0.035f, 0f, 200f, 6));
                    s.Add(Line(0.12f, 0.42f, 0.16f, 0.3f, 0.18f, 0.12f, 0.28f, 0.12f, 0.3f, 0.3f, 0.5f, 0.32f, 0.58f, 0.3f, 0.6f, 0.12f, 0.7f, 0.12f, 0.72f, 0.32f));
                    s.Add(Line(0.82f, 0.52f, 0.83f, 0.525f));
                    break;
                case 8: // sabre-tooth cat: crouched, two long fangs, short tail
                    s.Add(Line(0.14f, 0.6f, 0.2f, 0.5f, 0.36f, 0.56f, 0.56f, 0.54f, 0.66f, 0.66f, 0.72f, 0.74f, 0.76f, 0.66f, 0.86f, 0.64f, 0.92f, 0.52f, 0.82f, 0.46f, 0.7f, 0.42f));
                    s.Add(Line(0.84f, 0.47f, 0.84f, 0.3f)); s.Add(Line(0.9f, 0.5f, 0.89f, 0.34f));
                    s.Add(Line(0.2f, 0.5f, 0.22f, 0.34f, 0.14f, 0.14f)); s.Add(Line(0.3f, 0.42f, 0.34f, 0.3f, 0.28f, 0.12f));
                    s.Add(Line(0.22f, 0.34f, 0.3f, 0.42f, 0.55f, 0.38f, 0.7f, 0.42f)); s.Add(Line(0.62f, 0.39f, 0.68f, 0.14f, 0.76f, 0.12f)); s.Add(Line(0.7f, 0.42f, 0.8f, 0.18f, 0.88f, 0.17f));
                    break;
            }
            return s;
        }

        /// <summary>
        /// Old cave paintings (#141), made to look done by hand with chalk, charcoal and ochre on rock: wobbling lines of uneven
        /// pressure, gritty edges that break up, and patches rubbed away. Kind 0 is stencilled hands (pigment blown round them).
        /// </summary>
        public static Texture2D CavePaint(int kind)
        {
            var strokes = CavePaintStrokes(kind);
            var ochre = new Color(0.55f, 0.18f, 0.09f);
            var chalk = new Color(0.9f, 0.86f, 0.75f);
            var col = kind == 0 || kind == 2 ? ochre : chalk;
            return Make("T_CavePaint_" + CavePaintNames[kind], 512, (u, v) =>
            {
                // the hand wobbles: slow drift plus a little jitter
                float wu = u + (Fbm(u, v, 4, 41 + kind, 2) - 0.5f) * 0.03f + (Value(u, v, 24, 7) - 0.5f) * 0.006f;
                float wv = v + (Fbm(u, v, 4, 59 + kind, 2) - 0.5f) * 0.03f + (Value(u, v, 24, 9) - 0.5f) * 0.006f;
                float grit = Value(u, v, 256, 13 + kind);
                float wear = Mathf.Clamp01(Fbm(u, v, 6, 31 + kind, 4) * 2.4f - 0.45f); // 0 = rubbed away
                float a;
                if (kind == 0)
                {
                    float d = Mathf.Min(HandDist(wu, wv, 0.3f, 0.32f, 15f), Mathf.Min(HandDist(wu, wv, 0.66f, 0.45f, -20f), HandDist(wu, wv, 0.45f, 0.72f, 5f)));
                    // blown pigment: a thick speckle near the hand, thinning out
                    float spray = d > 0f ? Mathf.Clamp01(1f - d / 0.08f) : 0f;
                    a = Mathf.Clamp01(spray * 1.5f - (1f - grit) * 0.9f);
                }
                else
                {
                    float d = float.MaxValue;
                    foreach (var line in strokes)
                        for (int i = 0; i < line.Length - 1; i++)
                            d = Mathf.Min(d, SegDist(wu, wv, line[i].x, line[i].y, line[i + 1].x, line[i + 1].y));
                    float width = 0.011f * (0.6f + 0.9f * Value(u, v, 10, 23 + kind)); // pressure changes along the line
                    float cover = Mathf.Clamp01(1f - d / width);
                    a = Mathf.Clamp01(cover * 1.5f - (1f - grit) * 0.75f);
                }
                return new Color(col.r, col.g, col.b, a * wear * 0.95f);
            }, alpha: true, maxSize: 512, clamp: true);
        }

        /// <summary>Soft round particle (flame, smoke).</summary>
        /// <summary>A few pale, thin cuts left by a sharp edge, fading at their ends.</summary>
        public static Texture2D Scratch() => Make("T_Scratch", 128, (u, v) =>
        {
            float a = 0f;
            for (int i = 0; i < 4; i++)
            {
                float line = 0.26f + i * 0.16f + (u - 0.5f) * (0.18f - i * 0.09f) + 0.015f * Mathf.Sin(u * 11f + i * 2f);
                float along = Mathf.Clamp01(Mathf.Sin(Mathf.InverseLerp(0.08f + i % 2 * 0.1f, 0.92f - i % 3 * 0.09f, u) * Mathf.PI) * 1.6f);
                a = Mathf.Max(a, Mathf.Clamp01(1f - Mathf.Abs(v - line) / 0.018f) * along);
            }
            return new Color(0.78f, 0.74f, 0.66f, a * 0.9f);
        }, alpha: true, maxSize: 128, clamp: true);

        public static Texture2D SoftParticle() => Make("T_ParticleSoft", 128, (u, v) =>
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            float a = Mathf.Clamp01(1f - d);
            a = a * a * (3f - 2f * a);
            a *= 0.75f + Fbm(u, v, 4, 141, 3) * 0.5f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(a));
        }, alpha: true, maxSize: 128, clamp: true);

        /// <summary>A thin bright ring on transparent: a ripple seen from above.</summary>
        public static Texture2D RippleRing() => Make("T_RippleRing", 128, (u, v) =>
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            float ring = Mathf.Exp(-Mathf.Pow((d - 0.82f) / 0.07f, 2f)) + 0.35f * Mathf.Exp(-Mathf.Pow((d - 0.62f) / 0.05f, 2f));
            return new Color(1f, 1f, 1f, Mathf.Clamp01(ring) * (0.8f + Fbm(u, v, 3, 77, 4) * 0.4f));
        }, alpha: true, maxSize: 128, clamp: true);

        /// <summary>
        /// Ripples on open water as a normal map: many small wind waves in all directions (whole wave counts per tile,
        /// so it repeats seamlessly) over a little noise. Imported as a normal map.
        /// </summary>
        public static Texture2D WaterNormal()
        {
            const int size = 512;
            var h = new float[size, size];
            var rng = new System.Random(4242);
            var waves = new List<(int kx, int ky, float amp, float phase)>();
            for (int i = 0; i < 28; i++)
            {
                float len = Mathf.Lerp(2f, 11f, (float)rng.NextDouble());
                float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                int kx = Mathf.RoundToInt(Mathf.Cos(ang) * len), ky = Mathf.RoundToInt(Mathf.Sin(ang) * len);
                if (kx == 0 && ky == 0) continue;
                waves.Add((kx, ky, 1f / Mathf.Sqrt(kx * kx + ky * ky), (float)(rng.NextDouble() * Math.PI * 2.0)));
            }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size, sum = 0f;
                    foreach (var w in waves)
                    {
                        // sharper crests, flatter troughs, as on real small waves
                        float sn = Mathf.Sin(2f * Mathf.PI * (w.kx * u + w.ky * v) + w.phase) * 0.5f + 0.5f;
                        sum += w.amp * Mathf.Pow(sn, 1.6f);
                    }
                    h[y, x] = sum * 0.02f + (Fbm(u, v, 16, 909, 3) - 0.5f) * 0.012f;
                }
            var tex = Make("T_WaterNormal", size, (u, v) =>
            {
                int x = Mathf.Min(size - 1, (int)(u * size)), y = Mathf.Min(size - 1, (int)(v * size));
                float dx = (h[y, (x + 1) % size] - h[y, (x + size - 1) % size]) * size * 0.5f;
                float dy = (h[(y + 1) % size, x] - h[(y + size - 1) % size, x]) * size * 0.5f;
                var n = new Vector3(-dx, -dy, 1f).normalized;
                return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }, maxSize: 512);
            var imp = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex));
            if (imp != null && imp.textureType != TextureImporterType.NormalMap)
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.sRGBTexture = false;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GetAssetPath(tex));
        }

        /// <summary>Foam on water: clustered bubbles and streaks, bright where foam lies thick.</summary>
        public static Texture2D WaterFoam() => Make("T_WaterFoam", 256, (u, v) =>
        {
            float clouds = Fbm(u, v, 4, 515, 4);
            float bubbles = Value(u, v, 48, 516) * 0.6f + Value(u, v, 96, 517) * 0.4f;
            float f = Mathf.Clamp01(clouds * 0.75f + bubbles * 0.45f - 0.12f);
            return new Color(f, f, f, 1f);
        }, maxSize: 256);
    }
}
