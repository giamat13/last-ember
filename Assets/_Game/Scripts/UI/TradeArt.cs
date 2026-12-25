using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.UI
{
    /// <summary>Pictures of the swap window made in code: the two skins things are laid on.</summary>
    public static class TradeArt
    {
        private static Sprite hide;

        /// <summary>An uneven skin with a stitched inner edge, 610 x 360.</summary>
        public static Sprite Hide => hide != null ? hide : hide = MakeHide();

        private static Sprite MakeHide()
        {
            const int w = 610, h = 360;
            // the edge: start, then pairs of (pull, end) of soft curves
            var outer = Curve(38, 40, 96, 6, 160, 28, 300, 4, 446, 24, 540, 0, 588, 44, 566, 100, 592, 170, 604, 240, 570, 278, 594, 330, 548, 348,
                486, 322, 420, 342, 300, 356, 180, 338, 96, 362, 44, 336, 52, 292, 24, 256, 4, 180, 30, 124, 6, 80, 38, 40);
            var inner = Curve(62, 62, 180, 40, 305, 46, 440, 38, 552, 58, 540, 160, 558, 240, 540, 310, 520, 318, 340, 330, 90, 314, 44, 220, 56, 160, 66, 104, 62, 62);
            var edge = new Color(0.18f, 0.125f, 0.075f);
            var rim = new Color(0.42f, 0.29f, 0.175f);
            var middle = new Color(0.355f, 0.245f, 0.15f);
            var stitch = new Color(0.79f, 0.66f, 0.47f);
            var px = new Color32[w * h];
            var cuts = new List<float>();
            var cutsIn = new List<float>();
            for (int y = 0; y < h; y++)
            {
                Cuts(outer, y + 0.5f, cuts);
                Cuts(inner, y + 0.5f, cutsIn);
                for (int i = 0; i + 1 < cuts.Count; i += 2)
                    for (int x = Mathf.Max(0, Mathf.RoundToInt(cuts[i])); x < Mathf.Min(w, Mathf.RoundToInt(cuts[i + 1])); x++)
                    {
                        float grain = (Mathf.PerlinNoise(x * 0.04f, y * 0.04f) - 0.5f) * 0.09f;
                        var c = Inside(cutsIn, x + 0.5f) ? middle : rim;
                        px[(h - 1 - y) * w + x] = new Color(c.r + grain, c.g + grain * 0.8f, c.b + grain * 0.6f, 1f);
                    }
            }
            Stroke(px, w, h, outer, 3f, edge, 0f);
            Stroke(px, w, h, inner, 1.3f, stitch, 10f);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }

        private static List<Vector2> Curve(params float[] p)
        {
            var line = new List<Vector2>();
            var from = new Vector2(p[0], p[1]);
            for (int i = 2; i + 3 < p.Length; i += 4)
            {
                Vector2 pull = new Vector2(p[i], p[i + 1]), to = new Vector2(p[i + 2], p[i + 3]);
                for (int s = 0; s < 16; s++)
                {
                    float t = s / 16f;
                    line.Add(Vector2.Lerp(Vector2.Lerp(from, pull, t), Vector2.Lerp(pull, to, t), t));
                }
                from = to;
            }
            line.Add(from);
            return line;
        }

        /// <summary>Where the row at <paramref name="y"/> crosses the closed line, left to right.</summary>
        private static void Cuts(List<Vector2> line, float y, List<float> cuts)
        {
            cuts.Clear();
            for (int i = 0; i < line.Count; i++)
            {
                Vector2 a = line[i], b = line[(i + 1) % line.Count];
                if (a.y <= y != b.y <= y) cuts.Add(a.x + (y - a.y) / (b.y - a.y) * (b.x - a.x));
            }
            cuts.Sort();
        }

        private static bool Inside(List<float> cuts, float x)
        {
            for (int i = 0; i + 1 < cuts.Count; i += 2) if (x >= cuts[i] && x < cuts[i + 1]) return true;
            return false;
        }

        private static void Stroke(Color32[] px, int w, int h, List<Vector2> line, float radius, Color color, float dash)
        {
            float run = 0f;
            for (int i = 0; i + 1 < line.Count; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                float length = Vector2.Distance(a, b);
                for (float d = 0f; d < length; d += 0.7f, run += 0.7f)
                {
                    if (dash > 0f && run % (dash * 2f) > dash) continue;
                    var p = Vector2.Lerp(a, b, d / length);
                    for (int y = Mathf.FloorToInt(p.y - radius); y <= p.y + radius; y++)
                    for (int x = Mathf.FloorToInt(p.x - radius); x <= p.x + radius; x++)
                        if (x >= 0 && x < w && y >= 0 && y < h && (new Vector2(x + 0.5f, y + 0.5f) - p).sqrMagnitude <= radius * radius)
                            px[(h - 1 - y) * w + x] = color;
                }
            }
        }
    }
}
