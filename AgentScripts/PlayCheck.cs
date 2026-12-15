using System.Threading.Tasks;
using UnityEngine;
using LastEmber.Player;
using LastEmber.World;

// #154 in play mode: put the player in a river and measure how far the current carries them.
public static class PlayCheck
{
    public static async Task<string> Drift(float x, float z, float y, float seconds)
    {
        float t0 = Time.realtimeSinceStartup;
        while ((PlayerContext.Local == null || WorldStreamer.Instance == null || RiverWater.FlowTest == null) && Time.realtimeSinceStartup - t0 < 60f) await Task.Delay(200);
        var ctx = PlayerContext.Local;
        if (ctx == null) return "no player";
        var motor = ctx.Motor;
        if (x == 0 && z == 0)
        {
            // fastest river water among the loaded chunks around the player
            var c = motor.transform.position; float best = 0f;
            for (float dz = -250; dz <= 250; dz += 3) for (float dx = -250; dx <= 250; dx += 3)
            {
                var p = new Vector3(c.x + dx, RiverWater.Level - 0.5f, c.z + dz);
                float s = RiverWater.FlowAt(p).magnitude;
                if (s > best) { best = s; x = p.x; z = p.z; }
            }
            if (best == 0f) return "no river near " + c;
            y = RiverWater.Level - 0.3f;
        }
        motor.Teleport(new Vector3(x, y, z));
        await Task.Delay(1500);
        var a = motor.transform.position;
        var flow = RiverWater.FlowAt(a);
        float g0 = Time.time;
        await Task.Delay((int)(seconds * 1000));
        var b = motor.transform.position;
        float dt = Time.time - g0;
        var d = b - a; d.y = 0;
        return $"timeScale {Time.timeScale} inWater {motor.InWater} depth {motor.WaterDepth:F2} flow {flow} ({flow.magnitude:F2} m/s) moved {d} in {dt:F2}s game = {d.magnitude / Mathf.Max(dt, 0.01f):F2} m/s, dir dot {Vector3.Dot(d.normalized, flow.normalized):F2}";
    }

    public static async Task<string> Bank()
    {
        var motor = PlayerContext.Local.Motor;
        var c = motor.transform.position; float best = 0f; Vector3 river = c;
        for (float dz = -200; dz <= 200; dz += 3) for (float dx = -200; dx <= 200; dx += 3)
        {
            var p = new Vector3(c.x + dx, RiverWater.Level - 0.5f, c.z + dz);
            float s = RiverWater.FlowAt(p).magnitude;
            if (s > best) { best = s; river = p; }
        }
        var f = RiverWater.FlowAt(river).normalized;
        var across = Vector3.Cross(Vector3.up, f);
        Vector3 stand = river;
        for (float d = 2; d < 40; d += 0.5f)
        {
            var q = river + across * d;
            if (Physics.Raycast(new Vector3(q.x, 200, q.z), Vector3.down, out var hit, 400) && hit.point.y > RiverWater.Level + 0.4f) { stand = hit.point + Vector3.up * 0.2f; break; }
        }
        foreach (var cc in Object.FindObjectsByType<LastEmber.UI.CharacterCreator>(FindObjectsSortMode.None)) cc.gameObject.SetActive(false);
        motor.Teleport(stand);
        var look = (river + f * 10f) - stand; look.y = 0;
        motor.transform.rotation = Quaternion.LookRotation(look);
        PlayerContext.Local.GetComponent<PlayerLook>().Pitch = 14f;
        await Task.Delay(2500);
        return $"river {river} speed {best:F2} stand {stand}";
    }
}
