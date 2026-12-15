using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.UI
{
    /// <summary>
    /// Small painted icons for the body meters: heart, meat on the bone, water drop, flame, footprint.
    /// Each one is drawn once at start-up from a shape test with soft edges, a dark outline, top light and a
    /// shadowed bottom, so they read clearly on snow and on dark forest alike. "Empty" versions are a dark hollow.
    /// </summary>
    public static class HudIcons
    {
        private const int Size = 64;
        private const int Samples = 4;     // supersampling per axis, for smooth edges
        private const float Outline = 3.2f; // outline width in pixels

        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Heart(bool empty) => Get("heart", empty, InHeart, (x, y) => new Color(0.86f, 0.13f, 0.14f));
        public static Sprite Meat(bool empty) => Get("meat", empty, InMeat, MeatColor);
        public static Sprite Drop(bool empty) => Get("drop", empty, InDrop, (x, y) => new Color(0.3f, 0.62f, 0.95f));
        public static Sprite Flame(bool empty) => Get("flame", empty, InFlame, FlameColor);
        public static Sprite Moon(bool empty) => Get("moon", empty, InMoon, (x, y) => new Color(0.82f, 0.8f, 0.95f));
        public static Sprite Arrow() => Get("arrow", false, InArrow, (x, y) => new Color(0.96f, 0.92f, 0.82f));
        public static Sprite Foot(bool empty) => Get("foot", empty, InFoot, (x, y) => new Color(0.9f, 0.86f, 0.76f));

        // ---------- Shapes, in -1..1 with y up ----------

        // An arrow head pointing up (a heard call's direction, #97).
        private static bool InArrow(float x, float y) => y > -0.7f && y < 0.8f && Mathf.Abs(x) < (0.8f - y) * 0.55f && !(y < -0.2f && Mathf.Abs(x) < (-0.2f - y) * 0.9f);

        // Crescent: a round moon with a second circle bitten out of its right side.
        private static bool InMoon(float x, float y) => Sq(x) + Sq(y) < Sq(0.85f) && Sq(x - 0.42f) + Sq(y - 0.22f) > Sq(0.68f);

        private static bool InHeart(float x, float y)
        {
            // Two round lobes and a point, the classic heart curve.
            float px = x * 1.18f, py = y * 1.18f + 0.18f;
            float a = px * px + py * py - 1f;
            return a * a * a - px * px * py * py * py < 0f;
        }

        private static bool InMeat(float x, float y)
        {
            // Drumstick: a round lump of meat at the top left, a bone running to the bottom right with a knuckle.
            float mx = x + 0.22f, my = y - 0.2f;
            float rx = mx * 0.8f + my * 0.6f, ry = -mx * 0.6f + my * 0.8f;
            if (rx * rx / 0.46f + ry * ry / 0.3f < 1f) return true;
            float t = Mathf.Clamp01(((x - 0.05f) - (y + 0.05f)) / (2f * 0.57f));
            float bx = Mathf.Lerp(0.05f, 0.62f, t), by = Mathf.Lerp(-0.05f, -0.62f, t);
            if (Sq(x - bx) + Sq(y - by) < Sq(0.11f)) return true;
            return Sq(x - 0.54f) + Sq(y + 0.74f) < Sq(0.15f) || Sq(x - 0.74f) + Sq(y + 0.54f) < Sq(0.15f);
        }

        private static Color MeatColor(float x, float y)
        {
            float mx = x + 0.22f, my = y - 0.2f;
            float rx = mx * 0.8f + my * 0.6f, ry = -mx * 0.6f + my * 0.8f;
            bool meat = rx * rx / 0.46f + ry * ry / 0.3f < 1f;
            return meat ? new Color(0.72f, 0.33f, 0.2f) : new Color(0.93f, 0.9f, 0.82f);
        }

        private static bool InDrop(float x, float y)
        {
            float cy = -0.28f, r = 0.56f;
            if (Sq(x) + Sq(y - cy) < r * r) return true;
            if (y < cy || y > 0.92f) return false;
            float k = (y - cy) / (0.92f - cy);
            return Mathf.Abs(x) < r * Mathf.Pow(1f - k, 1.35f) * Mathf.Sqrt(1f - k * 0.2f);
        }

        private static bool InFlame(float x, float y)
        {
            float cy = -0.35f, r = 0.55f;
            float wx = x - Mathf.Sin((y + 1f) * 3.2f) * 0.09f * Mathf.Clamp01(y + 0.4f);
            if (Sq(wx) + Sq(y - cy) < r * r) return true;
            if (y < cy || y > 0.95f) return false;
            float k = (y - cy) / (0.95f - cy);
            return Mathf.Abs(wx) < r * Mathf.Pow(1f - k, 1.1f);
        }

        private static Color FlameColor(float x, float y)
        {
            // Hot yellow core low in the middle, orange body, red tip.
            float core = Mathf.Clamp01(1f - (Sq(x * 1.9f) + Sq((y + 0.35f) * 1.5f)));
            var c = Color.Lerp(new Color(0.95f, 0.36f, 0.08f), new Color(1f, 0.6f, 0.12f), Mathf.Clamp01(0.6f - y * 0.5f));
            return Color.Lerp(c, new Color(1f, 0.92f, 0.5f), core);
        }

        private static bool InFoot(float x, float y)
        {
            // Bare foot: a sole bent slightly in, five toes along the top.
            float sx = x + 0.12f * (y + 0.2f) - 0.04f, sy = y + 0.22f;
            if (Sq(sx / 0.36f) + Sq(sy / 0.62f) < 1f) return true;
            float[] tx = { -0.2f, 0.02f, 0.2f, 0.34f, 0.44f };
            float[] ty = { 0.6f, 0.68f, 0.63f, 0.53f, 0.4f };
            float[] tr = { 0.15f, 0.11f, 0.1f, 0.09f, 0.08f };
            for (int i = 0; i < 5; i++)
                if (Sq(x - tx[i] + 0.06f) + Sq(y - ty[i]) < tr[i] * tr[i]) return true;
            return false;
        }

        private static float Sq(float v) => v * v;

        // ---------- Painter ----------

        private static Sprite Get(string id, bool empty, Func<float, float, bool> inside, Func<float, float, Color> color)
        {
            string key = id + (empty ? "_empty" : "");
            if (cache.TryGetValue(key, out var s) && s != null) return s;

            // Coverage of the shape per pixel.
            var cov = new float[Size * Size];
            for (int py = 0; py < Size; py++)
                for (int px = 0; px < Size; px++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < Samples; sy++)
                        for (int sx = 0; sx < Samples; sx++)
                        {
                            float u = (px + (sx + 0.5f) / Samples) / Size * 2f - 1f;
                            float v = (py + (sy + 0.5f) / Samples) / Size * 2f - 1f;
                            if (inside(u * 1.12f, v * 1.12f)) hit++;
                        }
                    cov[py * Size + px] = hit / (float)(Samples * Samples);
                }

            // Outline: the shape grown by a few pixels.
            int r = Mathf.CeilToInt(Outline);
            var px32 = new Color32[Size * Size];
            for (int py = 0; py < Size; py++)
                for (int px = 0; px < Size; px++)
                {
                    float grown = 0f;
                    for (int oy = -r; oy <= r; oy++)
                        for (int ox = -r; ox <= r; ox++)
                        {
                            int qx = px + ox, qy = py + oy;
                            if (qx < 0 || qy < 0 || qx >= Size || qy >= Size) continue;
                            float d = Mathf.Sqrt(ox * ox + oy * oy);
                            if (d > Outline + 0.5f) continue;
                            grown = Mathf.Max(grown, cov[qy * Size + qx] * Mathf.Clamp01(Outline + 0.5f - d));
                        }
                    float c = cov[py * Size + px];
                    float u = (px + 0.5f) / Size * 2f - 1f, v = (py + 0.5f) / Size * 2f - 1f;
                    Color fill;
                    if (empty) fill = new Color(0.08f, 0.07f, 0.06f, 0.55f);
                    else
                    {
                        fill = color(u * 1.12f, v * 1.12f);
                        // Light from the top left, a small glossy spot, a darker bottom.
                        float light = 0.78f + 0.32f * Mathf.Clamp01(v * 0.6f - u * 0.3f + 0.5f);
                        fill = new Color(fill.r * light, fill.g * light, fill.b * light, 1f);
                        float gloss = Mathf.Clamp01(1f - (Sq((u + 0.32f) * 4.5f) + Sq((v - 0.3f) * 4.5f)));
                        fill = Color.Lerp(fill, Color.white, gloss * 0.55f);
                    }
                    var outline = new Color(0.04f, 0.03f, 0.03f, 0.9f * grown);
                    // Fill over outline.
                    float a = fill.a * c + outline.a * (1f - fill.a * c);
                    Color o = a > 0f ? (fill * (fill.a * c) + outline * (outline.a * (1f - fill.a * c))) / a : Color.clear;
                    o.a = a;
                    px32[py * Size + px] = o;
                }

            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Icon_" + key };
            tex.SetPixels32(px32);
            tex.Apply(true, true);
            s = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            s.name = key;
            cache[key] = s;
            return s;
        }
    }
}
