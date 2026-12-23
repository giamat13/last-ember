using System.Text;
using LastEmber.Core;
using LastEmber.EditorTools;
using UnityEngine;

/// <summary>Bakes the sky and prints a few numbers to compare with the real sky.</summary>
public static class SkyBake
{
    public static string Run()
    {
        var w = System.Diagnostics.Stopwatch.StartNew();
        var a = SkyAtmosphereBaker.Bake();
        return $"baked in {w.ElapsedMilliseconds} ms\n" + Table(a);
    }

    private static string Table(SkyAtmosphere a)
    {
        var b = new StringBuilder();
        foreach (float deg in new[] { -12f, -6f, -4f, -2f, -1f, 0f, 1f, 2f, 5f, 10f, 20f, 35f, 50f, 90f })
        {
            float s = Mathf.Sin(deg * Mathf.Deg2Rad);
            Color sun = SkyAtmosphere.Read(a.sun, s), up = SkyAtmosphere.Read(a.up, s), side = SkyAtmosphere.Read(a.side, s);
            var light = new Vector3(Mathf.Sqrt(1f - s * s), s, 0f);
            Color hs = a.Horizon(Vector3.right, light), hb = a.Horizon(Vector3.left, light), hq = a.Horizon(Vector3.forward, light);
            string F(Color c) => $"({c.r:0.0000} {c.g:0.0000} {c.b:0.0000})";
            b.AppendLine($"{deg,4}: sun {F(sun)} up {F(up)} side {F(side)} hz sunward {F(hs)} quarter {F(hq)} away {F(hb)}");
        }
        return b.ToString();
    }
}
