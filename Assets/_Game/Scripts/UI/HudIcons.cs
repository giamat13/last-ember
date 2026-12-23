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

        /// <summary>The sign on a touch button ("touch.use"...).</summary>
        public static Sprite Touch(string button) => Get(button, false, TouchShapes[button], (x, y) => new Color(0.97f, 0.93f, 0.84f));

        private static readonly Dictionary<string, Func<float, float, bool>> TouchShapes = new Dictionary<string, Func<float, float, bool>>
        {
            // a fist, its fingers parted by thin gaps
            ["touch.use"] = (x, y) => (Mathf.Abs(x) < 0.68f && y > 0f && y < 0.62f && Mathf.Abs(Mathf.Repeat(x + 0.68f, 0.34f) - 0.17f) < 0.14f)
                                      || Line(x, y, -0.5f, -0.18f, 0.3f, -0.18f, 0.15f) || (Mathf.Abs(x) < 0.5f && y > -0.85f && y < -0.4f),
            // an open hand
            ["touch.act"] = (x, y) => Line(x, y, -0.2f, -0.45f, 0.2f, -0.45f, 0.36f) || Line(x, y, -0.42f, -0.2f, -0.5f, 0.45f, 0.11f)
                                      || Line(x, y, -0.15f, -0.1f, -0.18f, 0.75f, 0.11f) || Line(x, y, 0.14f, -0.1f, 0.15f, 0.72f, 0.11f)
                                      || Line(x, y, 0.42f, -0.2f, 0.47f, 0.5f, 0.11f) || Line(x, y, 0.4f, -0.5f, 0.82f, -0.05f, 0.12f),
            ["touch.aim"] = (x, y) => Mathf.Abs(Len(x, y) - 0.6f) < 0.08f || Len(x, y) < 0.12f
                                      || (Mathf.Min(Mathf.Abs(x), Mathf.Abs(y)) < 0.07f && Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) is > 0.4f and < 0.92f),
            ["touch.jump"] = (x, y) => Chevron(x, y - 0.25f) || Chevron(x, y + 0.4f),
            // someone bent low
            ["touch.sneak"] = (x, y) => Len(x - 0.55f, y - 0.4f) < 0.21f || Line(x, y, 0.22f, 0.22f, -0.45f, 0.05f, 0.17f)
                                        || Line(x, y, -0.45f, 0f, 0.02f, -0.35f, 0.14f) || Line(x, y, 0.02f, -0.35f, -0.25f, -0.75f, 0.12f)
                                        || Line(x, y, -0.25f, -0.77f, 0.02f, -0.77f, 0.1f) || Line(x, y, 0.22f, 0.15f, 0.45f, -0.3f, 0.09f),
            // a pouch tied at the neck
            ["touch.bag"] = (x, y) => Sq(x / 0.74f) + Sq((y + 0.28f) / 0.58f) < 1f || (y > 0.36f && y < 0.8f && Mathf.Abs(x) < 0.2f + (y - 0.36f) * 0.7f)
                                      || Line(x, y, -0.32f, 0.28f, 0.32f, 0.28f, 0.07f),
            // a stone axe
            ["touch.craft"] = (x, y) => Line(x, y, -0.6f, -0.75f, 0.42f, 0.55f, 0.09f)
                                        || (Mathf.Abs((x - 0.32f) * 0.62f + (y - 0.42f) * 0.79f) < 0.17f + 0.22f * Mathf.Max(0f, (x - 0.32f) * -0.79f + (y - 0.42f) * 0.62f)
                                            && Mathf.Abs((x - 0.32f) * -0.79f + (y - 0.42f) * 0.62f - 0.12f) < 0.45f),
            ["touch.more"] = (x, y) => Mathf.Abs(x) < 0.7f && (Mathf.Abs(y) < 0.11f || Mathf.Abs(Mathf.Abs(y) - 0.48f) < 0.11f),
            // things that lead to other things
            ["touch.tree"] = (x, y) => Len(x, y - 0.6f) < 0.24f || Len(x + 0.6f, y + 0.55f) < 0.24f || Len(x - 0.6f, y + 0.55f) < 0.24f || Len(x, y + 0.55f) < 0.24f
                                       || Line(x, y, 0f, 0.5f, 0f, -0.5f, 0.06f) || Line(x, y, 0f, 0.4f, -0.6f, -0.5f, 0.06f) || Line(x, y, 0f, 0.4f, 0.6f, -0.5f, 0.06f),
            ["touch.skills"] = InStar,
            ["touch.view"] = (x, y) => Mathf.Abs(y) < 0.52f * (1f - Sq(x / 0.9f)) && (Len(x, y) > 0.33f || Len(x, y) < 0.18f),
            ["touch.menu"] = (x, y) => Len(x, y) > 0.24f && Len(x, y) < (Mathf.Cos(Mathf.Atan2(y, x) * 8f) > 0f ? 0.82f : 0.6f),
            ["touch.turn"] = (x, y) => (Mathf.Abs(Len(x, y) - 0.58f) < 0.1f && !(x > 0f && y > 0f && y > x * 0.4f))
                                       || (x > -0.05f && x < 0.45f && Mathf.Abs(y - 0.58f) < (0.45f - x) * 0.66f),
            // two pieces pulled from each other
            ["touch.apart"] = (x, y) => Mathf.Abs(y) < 0.5f && Mathf.Abs(x) < 0.85f && Mathf.Abs(x - (Mathf.Repeat(y * 2f, 1f) - 0.5f) * 0.3f) > 0.2f,
            ["touch.call"] = (x, y) => (x > -0.8f && x < 0.05f && Mathf.Abs(y) < 0.2f + Mathf.Max(0f, x + 0.45f) * 0.8f)
                                       || (x > 0.2f && Mathf.Abs(y) < x + 0.1f && (Mathf.Abs(Len(x, y) - 0.45f) < 0.07f || Mathf.Abs(Len(x, y) - 0.78f) < 0.07f)),
            // a paw print
            ["touch.wolf"] = (x, y) => Sq(x / 0.42f) + Sq((y + 0.35f) / 0.36f) < 1f || Oval(Mathf.Abs(x) - 0.22f, y - 0.5f) || Oval(Mathf.Abs(x) - 0.62f, y - 0.12f),
            ["touch.close"] = (x, y) => Line(x, y, -0.55f, -0.55f, 0.55f, 0.55f, 0.13f) || Line(x, y, -0.55f, 0.55f, 0.55f, -0.55f, 0.13f),
        };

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
        private static float Len(float x, float y) => Mathf.Sqrt(x * x + y * y);
        private static bool Oval(float x, float y) => Sq(x / 0.16f) + Sq(y / 0.24f) < 1f;
        private static bool Chevron(float x, float y) => Mathf.Abs(x) < 0.62f && Mathf.Abs(y - 0.25f + Mathf.Abs(x) * 0.85f) < 0.16f;

        /// <summary>Within r of the line from a to b.</summary>
        private static bool Line(float x, float y, float ax, float ay, float bx, float by, float r)
        {
            float dx = bx - ax, dy = by - ay;
            float t = Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy));
            return Sq(x - ax - dx * t) + Sq(y - ay - dy * t) < r * r;
        }

        private static bool InStar(float x, float y)
        {
            const float fifth = Mathf.PI * 0.4f, outer = 0.9f, inner = 0.4f;
            float a = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(x, y) + fifth / 2f, fifth) - fifth / 2f), r = Len(x, y);
            // the edge from a tip (outer, 0) to the notch beside it (inner, 36 degrees)
            float px = r * Mathf.Cos(a), py = r * Mathf.Sin(a), nx = inner * Mathf.Cos(fifth / 2f), ny = inner * Mathf.Sin(fifth / 2f);
            return (outer - px) * ny - py * (outer - nx) > 0f;
        }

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
