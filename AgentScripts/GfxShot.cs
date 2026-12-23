using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.World;

// Fixed photo spots for before/after pictures of the graphics (world "Look Test", seed 777, started by SoloStart.cs).
// Renders through the player's own camera (hands visible, no HUD), so every effect the player sees is in the picture.
public static class GfxShot
{
    const string Dir = "c:/Users/furst/code/last-ember/Tools/dev/gfx/shots/";

    public static async Task<string> Ready()
    {
        float t0 = Time.realtimeSinceStartup;
        while ((PlayerContext.Local == null || WorldStreamer.Instance == null || WorldStreamer.Instance.Noise == null) && Time.realtimeSinceStartup - t0 < 50f) await Task.Delay(200);
        if (PlayerContext.Local == null) return "no player";
        foreach (var cc in Object.FindObjectsByType<LastEmber.UI.CharacterCreator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            typeof(LastEmber.UI.CharacterCreator).GetMethod("Finish", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(cc, null);
        Time.timeScale = 1f;
        QualityManager.Instance.Adaptive = false;
        return "ready at " + PlayerContext.Local.transform.position + " level " + QualityManager.Instance.Level;
    }

    /// <summary>Nearest place of every biome from the start, plus river banks: x, z, height, slope.</summary>
    public static string Spots()
    {
        var n = WorldStreamer.Instance.Noise; var s = "";
        foreach (Biome b in System.Enum.GetValues(typeof(Biome)))
            s += n.FindNearestBiome(0, 0, b, 12000f, out Vector2 at) ? $"{b}: {at.x:F0},{at.y:F0} h {n.Height(at.x, at.y):F1}\n" : b + ": none\n";
        return s + "water " + WorldStreamer.Instance.Settings.waterLevel;
    }

    public static async Task<string> Go(float x, float z, float yaw, float pitch)
    {
        var ctx = PlayerContext.Local; var w = WorldStreamer.Instance;
        float y = Mathf.Max(w.Noise.Height(x, z), w.Settings.waterLevel) + 1.2f;
        ctx.Motor.Teleport(new Vector3(x, y, z));
        ctx.transform.rotation = Quaternion.Euler(0, yaw, 0);
        ctx.GetComponent<PlayerLook>().Pitch = pitch;
        await Task.Delay(5000);
        ctx.transform.rotation = Quaternion.Euler(0, yaw, 0);
        ctx.GetComponent<PlayerLook>().Pitch = pitch;
        return ctx.transform.position + " fps " + (1f / Time.smoothDeltaTime).ToString("F0");
    }

    /// <summary>season 0-3 (Season), hour, WeatherOverride name, snow in cm (-1 = weather decides).</summary>
    public static async Task<string> Env(int season, float hour, string weather, float snowCm)
    {
        var clock = Object.FindAnyObjectByType<TimeOfDay>();
        int per = System.Math.Max(1, GameClock.DaysPerSeason), day = GameClock.Day;
        while ((int)GameClock.SeasonAt(day * 24.0 + hour) != season || (day + GameClock.StartSeasonDayOffset) % per < per / 2) day++;
        clock.SetTime(day * 24.0 + hour);
        Weather.Override = (WeatherOverride)System.Enum.Parse(typeof(WeatherOverride), weather, true);
        Weather.ForcedDepth = snowCm < 0f ? (float?)null : snowCm / 100f;
        Settle(Weather.Override);
        await Task.Delay(4000);
        clock.SetTime(day * 24.0 + hour);
        await Task.Delay(300);
        return $"day {day} {GameClock.Season} {GameClock.Hour:F1} overcast {Weather.Overcast:F2} snow {Weather.SnowDepth:F2} fog {RenderSettings.fogDensity:F4}";
    }

    /// <summary>The weather blends slowly in the game: jump to the end of the blend.</summary>
    static void Settle(WeatherOverride o)
    {
        var ws = Object.FindAnyObjectByType<WeatherSystem>(); if (ws == null) return;
        void Put(string field, bool on) => typeof(WeatherSystem).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(ws, on ? 1f : 0f);
        Put("cloud", o == WeatherOverride.Cloudy || o == WeatherOverride.Rain); Put("rain", o == WeatherOverride.Rain); Put("mist", o == WeatherOverride.Fog);
        Put("snow", o == WeatherOverride.Snow || o == WeatherOverride.Blizzard); Put("blizzard", o == WeatherOverride.Blizzard);
    }

    /// <summary>A picture of the nearest object whose name holds this text, seen from so many metres.</summary>
    public static async Task<string> Near(string file, string part, float dist, float pitch)
    {
        var me = PlayerContext.Local.transform.position;
        var o = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith(part) && t.gameObject.activeInHierarchy).OrderBy(t => (t.position - me).sqrMagnitude).FirstOrDefault();
        if (o == null) return "none: " + part;
        var at = o.position; var sun = RenderSettings.sun != null ? RenderSettings.sun.transform.forward : Vector3.forward;
        // the sun over the shoulder, a bit from the side
        float yaw = Mathf.Atan2(sun.x, sun.z) * Mathf.Rad2Deg + 40f; var dir = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
        string s = await Go(at.x - dir.x * dist, at.z - dir.z * dist, yaw, pitch);
        return o.name + " " + at + " | " + s + " | " + await Shot(file, 1600, 900);
    }

    public static async Task<string> Level(int level)
    {
        QualityManager.Instance.SetLevel(level); QualityManager.Instance.Adaptive = false;
        await Task.Delay(1500);
        return "level " + QualityManager.Instance.Level;
    }

    public static async Task<string> Shot(string name, int w, int h)
    {
        var cam = PlayerContext.Local.Camera; var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var old = cam.targetTexture; cam.targetTexture = rt;
        int start = Time.frameCount;
        while (Time.frameCount < start + 20) await Task.Yield();   // lets temporal effects settle
        RenderTexture.active = rt;
        var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
        RenderTexture.active = null; cam.targetTexture = old; rt.Release(); Object.Destroy(rt);
        System.IO.Directory.CreateDirectory(Dir);
        System.IO.File.WriteAllBytes(Dir + name + ".png", t.EncodeToPNG());
        System.IO.File.WriteAllBytes(Dir + name + "_s.jpg", Small(t, 960).EncodeToJPG(82));
        Object.Destroy(t);
        return "saved " + name;
    }

    static Texture2D Small(Texture2D src, int w)
    {
        int h = w * src.height / src.width;
        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(src, rt); RenderTexture.active = rt;
        var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
        RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt);
        return t;
    }

    /// <summary>Average frame time over n seconds at this spot (Editor, so only good for comparing).</summary>
    public static async Task<string> Fps(float seconds)
    {
        int f = Time.frameCount; float t = Time.realtimeSinceStartup;
        await Task.Delay((int)(seconds * 1000));
        float dt = Time.realtimeSinceStartup - t; int n = Time.frameCount - f;
        return $"{n / dt:F1} fps, {1000f * dt / n:F1} ms, {Screen.width}x{Screen.height}";
    }

    // name, x, z, yaw, pitch, season, hour, weather, snow cm, prop
    static readonly (string n, float x, float z, float yaw, float pitch, int season, float hour, string weather, float snow, string prop)[] Spot =
    {
        ("forest", -1835, -701, 30, 2, 1, 10f, "Clear", 0, null),
        ("river", 0, 32, 285, 5, 1, 10f, "Clear", 0, null),
        ("pines", 550, 82, 90, 0, 1, 15f, "Clear", 0, null),
        ("ground", -1835, -701, 200, 48, 1, 12f, "Clear", 0, null),
        ("evening", 0, 32, 285, 0, 1, 20.2f, "Clear", 0, null),
        ("animals", 20, 46, 60, 3, 1, 9f, "Clear", 0, "PF_Reindeer,PF_Mammoth,PF_Wolf"),
        ("fire", -1835, -701, 30, 14, 1, 23f, "Clear", 0, "fire"),
        ("rain", 0, 32, 285, 5, 1, 14f, "Rain", 0, null),
        ("autumn", -1835, -701, 120, 2, 2, 16f, "Clear", 0, null),
        ("winter", -1835, -701, 30, 2, 3, 11f, "Clear", 30, null),
        ("dayfire", 0, 32, 285, 22, 1, 17f, "Clear", 0, "fire"),
    };

    public static async Task<string> Album(string prefix, int from, int to)
    {
        var log = "";
        for (int i = from; i <= to && i < Spot.Length; i++)
        {
            var s = Spot[i];
            var p = PlayerContext.Local.transform.position;
            if (new Vector2(p.x - s.x, p.z - s.z).magnitude > 6f) await Go(s.x, s.z, s.yaw, s.pitch);
            log += s.n + ": " + await Env(s.season, s.hour, s.weather, s.snow);
            var made = Props(s.prop);
            var ctx = PlayerContext.Local;
            ctx.Motor.Teleport(new Vector3(s.x, ctx.transform.position.y, s.z));
            ctx.transform.rotation = Quaternion.Euler(0, s.yaw, 0); ctx.GetComponent<PlayerLook>().Pitch = s.pitch;
            float speed = Time.timeScale; if (s.prop == "fire") { Time.timeScale = 1f; await Task.Delay(6000); }   // particles need time
            await Task.Delay(made.Count > 0 ? 3000 : 700); Time.timeScale = speed;
            log += " " + await Fps(1.5f) + "\n";
            await Shot(prefix + "_" + s.n, 1600, 900);
            foreach (var g in made) Object.Destroy(g);
        }
        return log;
    }

    static List<GameObject> Props(string what)
    {
        var list = new List<GameObject>();
        if (string.IsNullOrEmpty(what)) return list;
        var tr = PlayerContext.Local.transform; int n = 0;
        foreach (var name in what.Split(','))
        {
            string path = name == "fire" ? "Assets/_Game/Prefabs/Structures/PF_Campfire.prefab" : "Assets/_Game/Prefabs/Animals/" + name + ".prefab";
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var at = tr.position + (name == "fire" ? tr.forward * 2.6f : name.Contains("Mammoth") ? tr.forward * 11f + tr.right * 3.2f : name.Contains("Wolf") ? tr.forward * 3.6f + tr.right * -0.4f : tr.forward * 5f - tr.right * 2.4f);
            if (Physics.Raycast(at + Vector3.up * 30f, Vector3.down, out var hit, 80f, LayerMask.GetMask("Terrain", "Default", "Ground"), QueryTriggerInteraction.Ignore)) at = hit.point;
            var go = Object.Instantiate(prefab, at, Quaternion.LookRotation(Quaternion.Euler(0, 125 + n * 25, 0) * tr.forward));
            if (name == "fire") go.GetComponent<LastEmber.Building.Campfire>().Catch();
            else
            {
                foreach (var m in go.GetComponentsInChildren<MonoBehaviour>()) m.enabled = false;
                foreach (var r in go.GetComponentsInChildren<Rigidbody>()) r.isKinematic = true;
                foreach (var c in go.GetComponentsInChildren<CharacterController>()) c.enabled = false;
            }
            list.Add(go); n++;
        }
        return list;
    }

    // stands on a bank with open water towards the sun
    public static async Task<string> SunWater(float hour, float pitch)
    {
        string e = await Env(1, hour, "Clear", -1f);
        var f = -RenderSettings.sun.transform.forward; f.y = 0; f.Normalize();
        var n = LastEmber.World.WorldStreamer.Instance.Noise; float w = LastEmber.World.WorldStreamer.Instance.Settings.waterLevel;
        var c = PlayerContext.Local.transform.position;
        for (float r = 0; r < 1500; r += 12) for (int a = 0; a < 24; a++)
        {
            float x = c.x + r * Mathf.Cos(a * .262f), z = c.z + r * Mathf.Sin(a * .262f), h = n.Height(x, z) - w;
            if (h < .15f || h > .8f) continue;
            bool ok = true, land = false;
            for (int d = 4; d <= 28 && ok; d += 4) ok = n.Height(x + f.x * d, z + f.z * d) < w - .1f;
            for (int d = 32; ok && d <= 110; d += 6) land |= n.Height(x + f.x * d, z + f.z * d) > w + .3f;
            if (ok && land) return e + " | " + await Go(x, z, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, pitch);
        }
        return "none";
    }

    /// <summary>Midnight pictures: new moon, new moon under clouds, full moon. Tries these light values (floor 0 = as saved).</summary>
    public static async Task<string> Nights(string prefix, float moonless, float full, float moon, float glow)
    {
        var t = UnityEditor.AssetDatabase.LoadAssetAtPath<TimeSettings>("Assets/_Game/Data/Settings/TimeSettings.asset");
        if (moonless > 0f) { t.moonlessAmbient = moonless; t.fullMoonAmbient = full; t.moonMaxIntensity = moon; t.nightSky = new Color(0.05f, 0.062f, 0.095f) * glow; }
        var clock = Object.FindAnyObjectByType<TimeOfDay>(); string log = "";
        foreach (var (n, day, w) in new[] { ("new", 19, WeatherOverride.Clear), ("newcloud", 19, WeatherOverride.Cloudy), ("full", 4, WeatherOverride.Clear) })
        {
            Weather.Override = w; Settle(w); clock.SetTime(day * 24.0 + 23.7); await Task.Delay(2500);
            log += $"{n}: moon {GameClock.MoonLight:F2} up {RenderSettings.ambientSkyColor} | "; await Shot(prefix + "_" + n, 1600, 900);
        }
        return log;
    }
}
