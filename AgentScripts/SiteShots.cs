using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.World;

// Staged pictures for the website, in world "Look Test" (SoloStart.cs), Ultra with the advanced shaders.
// Run one with: unity command script run --file AgentScripts/SiteShots.cs --entry SiteShots.<Name>
public static class SiteShots
{
    const string Dir = "c:/Users/furst/code/last-ember/Tools/dev/gfx/site/";
    const string Animals = "Assets/_Game/Prefabs/Animals/", Structures = "Assets/_Game/Prefabs/Structures/";
    const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    static PlayerContext Me => PlayerContext.Local;
    static System.Action follow; // moves the camera while a picture is taken
    static float zoom; // field of view of the next picture, 0 = as the player sees
    static WorldStreamer W => WorldStreamer.Instance;

    public static async Task<string> Ready()
    {
        float t0 = Time.realtimeSinceStartup;
        while ((Me == null || W == null || W.Noise == null) && Time.realtimeSinceStartup - t0 < 60f) await Task.Delay(200);
        if (Me == null) return "no player";
        foreach (var cc in Object.FindObjectsByType<LastEmber.UI.CharacterCreator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            typeof(LastEmber.UI.CharacterCreator).GetMethod("Finish", Any).Invoke(cc, null);
        Time.timeScale = 1f;
        Christmas.Override = Christmas.Mode.Off;
        if (UnityEngine.InputSystem.Mouse.current != null) UnityEngine.InputSystem.InputSystem.DisableDevice(UnityEngine.InputSystem.Mouse.current);
        if (UnityEngine.InputSystem.Keyboard.current != null) UnityEngine.InputSystem.InputSystem.DisableDevice(UnityEngine.InputSystem.Keyboard.current);
        QualityManager.Instance.Adaptive = false;
        QualityManager.Instance.SetLevel(3);
        QualityManager.Instance.AdvancedOn = true;
        await Task.Delay(2000);
        return "ready level " + QualityManager.Instance.Level + " " + QualitySettings.renderPipeline.name;
    }

    // ---------- the pictures ----------

    public static async Task<string> Campfire()
    {
        var s = await Begin(1, 21.0f, "Clear", 0, 0.9f, 0, 32, 285, 9);
        Fire(3.3f, 0.2f);
        Place(Structures + "PF_LeanTo.prefab", 5.6f, -2.4f, 140);
        Place(Animals + "PF_Wolf.prefab", 3.1f, 1.6f, -110);
        zoom = 50f;
        return s + await Take("campfire", 8f, false);
    }

    public static async Task<string> Friends()
    {
        var s = await Golden(1, -1835, -701, 18f, 11, -3f);
        Fire(3.3f, 0f);
        Person(3.2f, -1.5f, false, 2, 0.1f, true);
        Person(4.6f, -0.2f, true, 1, 0.3f, false);
        Person(3.0f, 1.5f, false, 1, 0.6f, true);
        zoom = 46f;
        return s + await Take("friends", 8f, false);
    }

    public static async Task<string> Mammoths()
    {
        var s = await Golden(3, 46, 60, 70f, 2, 7f);
        Place(Animals + "PF_Mammoth.prefab", 10f, -4.3f, 70);
        Place(Animals + "PF_Mammoth.prefab", 17f, 3.5f, 110);
        Place(Animals + "PF_Mammoth.prefab", 27f, -6f, 100);
        Hold("stone_spear", null);
        return s + await Take("mammoths", 9f, true);
    }

    /// <summary>A low sun through the trunks of a forest.</summary>
    public static async Task<string> Rays() => await RaysIn("Clear", "rays");
    public static async Task<string> RaysMist() => await RaysIn("Fog", "rays_mist");

    static bool IsTree(Transform t) => t.name.Contains("Tree_");
    static async Task<string> RaysIn(string weather, string file)
    {
        Clear();
        var n = W.Noise; Vector3 wood = Vector3.zero; float near = 1e12f;
        for (float x = -2000; x <= 2000; x += 60) for (float z = -2000; z <= 2000; z += 60)
        {
            int forest = 0;
            for (int i = -2; i <= 2; i++) for (int j = -2; j <= 2; j++)
                if (n.BiomeAt(x + i * 20, z + j * 20) == Biome.Forest && n.Height(x + i * 20, z + j * 20) > W.Settings.waterLevel + 0.5f) forest++;
            if (forest == 25 && x * x + z * z < near) { near = x * x + z * z; wood = new Vector3(x, 0, z); }
        }
        await Go(wood.x, wood.z, 0, -5);
        await Task.Delay(6000);
        var s = await Env(1, GoldenHour(1, 10f), weather, 0, 0f);
        var f = -RenderSettings.sun.transform.forward; f.y = 0; f.Normalize();
        var trees = Terrain.activeTerrains.SelectMany(t => t.terrainData.treeInstances.Select(i => Vector3.Scale(i.position, t.terrainData.size) + t.transform.position))
            .Concat(Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Where(t => IsTree(t.transform)).Select(t => t.transform.position))
            .Where(p => (p - Me.transform.position).sqrMagnitude < 120f * 120f).ToArray();
        var me = Me.transform.position; var best = me; int score = -1;
        for (float dx = -60; dx <= 60; dx += 1.5f) for (float dz = -60; dz <= 60; dz += 1.5f)
        {
            var at = me + new Vector3(dx, 0, dz); int c = 0; bool blocked = false, screen = false;
            if (n.Height(at.x, at.z) < W.Settings.waterLevel + 0.3f) continue;
            foreach (var t in trees)
            {
                var d = t - at; d.y = 0; float m = d.magnitude;
                if (m > 45f) continue;
                if (m < 4f) { blocked = true; break; }
                float a = Vector3.Angle(d, f);
                if (a < 35f) c++;
                if (m > 9f && m < 24f && a < 1.6f) screen = true;
            }
            if (!blocked && c + (screen ? 100 : 0) > score) { score = c + (screen ? 100 : 0); best = at; }
        }
        float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg + 3f;
        await Go(best.x, best.z, yaw, -9);
        Place(Animals + "PF_Reindeer.prefab", 9f, -2.2f, 75);
        zoom = 55f;
        return s + " wood " + wood + " trunks " + score + " of " + trees.Length + await Take(file, 6f, false);
    }

    /// <summary>Mammoths against the setting sun.</summary>
    public static async Task<string> Herd()
    {
        var s = await Begin(2, 7.4f, "Fog", 0, 0f, 20, 46, 60, -1);
        Place(Animals + "PF_Mammoth.prefab", 11f, -3f, 90);
        Place(Animals + "PF_Mammoth.prefab", 17f, 4f, 100);
        Place(Animals + "PF_Mammoth.prefab", 27f, -1f, 80);
        return s + await Take("herd", 6f, false);
    }

    /// <summary>From the highest ground around, over the land, into the sunset.</summary>
    public static async Task<string> Vista()
    {
        Clear();
        var n = W.Noise; float bx = 0, bz = 0, best = -1e9f;
        for (float x = -700; x <= 700; x += 20) for (float z = -700; z <= 700; z += 20)
        {
            float h = n.Height(x, z);
            if (h > W.Settings.waterLevel + 22f || h <= best) continue;
            best = h; bx = x; bz = z;
        }
        await Go(bx, bz, 0, 4);
        var s = await Env(1, GoldenHour(1, 17f), "Clear", 0, 0f);
        // lifted above the trees, as if from a cliff
        var look = Me.GetComponent<PlayerLook>(); look.enabled = false;
        var t = Me.Camera.transform; var old = t.localPosition; var turn = t.localRotation;
        var f = -RenderSettings.sun.transform.forward;
        t.position += Vector3.up * 30f; t.rotation = Quaternion.Euler(9f, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg + 110f, 0);
        var result = await Take("vista", 6f, false);
        t.localPosition = old; t.localRotation = turn; look.enabled = true;
        return s + " hill " + bx + "," + bz + " h " + best.ToString("F0") + result;
    }

    public static async Task<string> Bow()
    {
        var s = await Begin(2, 11.5f, "Clear", 0, 0f, -1835, -701, 120, 2);
        var sf = -RenderSettings.sun.transform.forward; Face(Mathf.Atan2(sf.x, sf.z) * Mathf.Rad2Deg + 105f, 2);
        Place(Animals + "PF_Reindeer.prefab", 9f, 0.4f, 95);
        Place(Animals + "PF_Reindeer.prefab", 13f, -3.5f, 60);
        Place(Animals + "PF_Reindeer.prefab", 17f, 3.5f, 130);
        Hold("bow", "arrow");
        await Task.Delay(600);
        var eq = Me.GetComponent<PlayerEquipment>(); var item = eq.HeldItem;
        typeof(PlayerBow).GetMethod("Begin", Any).Invoke(eq.Bow, new object[] { item, eq.HeldVisual });
        var nocked = (GameObject)typeof(PlayerBow).GetField("nocked", Any).GetValue(eq.Bow);
        eq.enabled = false;
        Me.GetComponentInChildren<FirstPersonHands>().SetBow(eq.HeldVisual, item, nocked != null ? nocked.transform : null, 1f, Vector2.zero);
        return s + await Take("bow", 4f, true);
    }

    public static async Task<string> Hunters()
    {
        var s = await Golden(2, -1835, -701, 65f, 4, 9f);
        Place(Animals + "PF_Smilodon.prefab", 3.6f, -0.7f, 168);
        Place(Animals + "PF_Wolf.prefab", 5.0f, -3.0f, 148);
        Place(Animals + "PF_Wolf.prefab", 5.8f, 1.8f, 205);
        Hold("stone_spear", null);
        return s + await Take("hunters", 7f, true);
    }

    public static async Task<string> Cave()
    {
        var s = await Env(1, 12f, "Clear", 0, 0f);
        if (!Caves.TryFindNearestArt(W.Noise, W.Settings, Vector3.zero, 60, out var mouth, out var yaw)) return "no painted cave";
        var front = mouth - Quaternion.Euler(0, yaw, 0) * Vector3.forward * 3f;
        await Go(front.x, front.z, yaw, 0);
        var cave = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "Art" && t.gameObject.activeInHierarchy && t.childCount > 0)
            .OrderBy(t => (t.position - mouth).sqrMagnitude).FirstOrDefault();
        if (cave == null) return "no art object near " + mouth;
        var root = cave.parent;
        Vector3 stand = root.TransformPoint(new Vector3(Caves.PathX(W.Settings, 13.4f), 0.3f, 13.4f));
        Vector3 look = root.TransformPoint(new Vector3(Caves.PathX(W.Settings, 17.5f) + 1.3f, 0.3f, 17.5f)) - stand;
        Me.Motor.Teleport(stand);
        Face(Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, 2);
        await Task.Delay(1500);
        // a fire on the cave floor lights the paintings
        var ahead = new Vector3(look.x, 0, look.z).normalized; var side = Vector3.Cross(Vector3.up, ahead);
        var at = Me.transform.position + ahead * 2.4f - side * 1.1f;
        if (Physics.Raycast(at + Vector3.up * 0.8f, Vector3.down, out var floor, 6f, ~0, QueryTriggerInteraction.Ignore)) at = floor.point;
        var fire = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(Structures + "PF_Campfire.prefab"), at, Quaternion.identity);
        fire.name = "Staged_Fire"; fire.GetComponent<LastEmber.Building.Campfire>().Catch();
        var lamp = new GameObject("Staged_Light").AddComponent<Light>();
        lamp.transform.position = Me.Camera.transform.position + ahead * 1.6f + Vector3.up * 0.3f;
        lamp.type = LightType.Point; lamp.color = new Color(1f, 0.6f, 0.3f); lamp.intensity = 3f; lamp.range = 12f;
        // the biggest painting, seen straight on from the side it faces
        var art = cave.GetComponentsInChildren<Renderer>().OrderByDescending(r => r.bounds.size.sqrMagnitude).First();
        var mesh = art.GetComponent<MeshFilter>().sharedMesh;
        var normal = art.transform.TransformDirection(mesh.normals.Aggregate(Vector3.zero, (a, b) => a + b)).normalized;
        var centre = art.bounds.center;
        var flat = new Vector3(normal.x, 0, normal.z).normalized;
        var eye = Me.Camera.transform.position.y - Me.transform.position.y;
        var spot = centre + flat * 2.2f;
        Me.Motor.Teleport(new Vector3(spot.x, Me.transform.position.y, spot.z));
        await Task.Delay(1200);
        var to = centre - Me.Camera.transform.position;
        Face(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg);
        fire.transform.position = new Vector3(centre.x, at.y, centre.z) + flat * 0.9f + Vector3.Cross(Vector3.up, flat) * 1.4f;
        lamp.transform.position = centre + flat * 1.3f + Vector3.up * 0.2f;
        lamp.intensity = 2.2f;
        zoom = 58f;
        var names = string.Join(",", cave.GetComponentsInChildren<Renderer>().Select(r => r.name + ":" + r.bounds.size.magnitude.ToString("0.0")).Take(8));
        return s + " parts " + names + " eye " + eye.ToString("0.00") + " n " + normal + await Take("cave", 6f, false);
    }

    public static async Task<string> River()
    {
        var s = await Env(1, GoldenHour(1, 7f), "Clear", 0, 0f);
        var f = -RenderSettings.sun.transform.forward; f.y = 0; f.Normalize();
        var n = W.Noise; float water = W.Settings.waterLevel;
        for (float r = 0; r < 900; r += 12) for (int a = 0; a < 24; a++)
        {
            float x = r * Mathf.Cos(a * .262f), z = 32 + r * Mathf.Sin(a * .262f), h = n.Height(x, z) - water;
            if (h < .15f || h > .8f) continue;
            bool ok = true, land = false;
            for (int d = 4; d <= 28 && ok; d += 4) ok = n.Height(x + f.x * d, z + f.z * d) < water - .1f;
            for (int d = 32; ok && d <= 110; d += 6) land |= n.Height(x + f.x * d, z + f.z * d) > water + .3f;
            if (!ok || !land) continue;
            Clear();
            await Go(x, z, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg - 11f, 1);
            return s + " at " + x.ToString("F0") + "," + z.ToString("F0") + await Take("river", 4f, false);
        }
        return "no bank";
    }

    public static async Task<string> HotSpring()
    {
        var s = await Env(3, GoldenHour(3, 12f), "Clear", 30, 0f);
        if (!HotSprings.TryFindNearest(W.Noise, W.Settings, Vector3.zero, 60, out var at)) return "no hot spring";
        Clear();
        var sun = -RenderSettings.sun.transform.forward;
        float yaw = Mathf.Atan2(sun.x, sun.z) * Mathf.Rad2Deg + 60f;
        var from = at - Quaternion.Euler(0, yaw, 0) * Vector3.forward * 5.5f;
        await Go(from.x, from.z, yaw, 17);
        Person(4.3f, 0.3f, true, 1, 0.3f, true);
        zoom = 38f;
        return s + " spring " + at + await Take("hotspring", 9f, false);
    }

    /// <summary>The double full moon: a moon three times its size in an ice halo.</summary>
    /// <summary>The double full moon: a moon three times its size in an ice halo.</summary>
    public static async Task<string> Moon()
    {
        var s = await Begin(1, 20f, "Clear", 0, 0.95f, 0, 32, 285, -14);
        var said = RarePrizes.Instance.RunDebug("moon", "");
        await Task.Delay(9000);
        var tod = Object.FindAnyObjectByType<TimeOfDay>();
        var moon = (Light)typeof(TimeOfDay).GetField("moon", Any).GetValue(tod);
        var to = -moon.transform.forward;
        float elevation = Mathf.Asin(Mathf.Clamp(to.y, -1f, 1f)) * Mathf.Rad2Deg, yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        var f = new Vector3(to.x, 0, to.z).normalized;
        // a bank that looks over water, nothing in front of the moon, trees at the sides
        var trees = Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Where(t => IsTree(t.transform)).Select(t => t.transform.position).ToArray();
        var n = W.Noise; float water = W.Settings.waterLevel; var me = Me.transform.position; var best = me; int score = -1;
        for (float dx = -90; dx <= 90; dx += 3) for (float dz = -90; dz <= 90; dz += 3)
        {
            var at = me + new Vector3(dx, 0, dz); int c = 0; bool blocked = false;
            if (n.Height(at.x, at.z) < water + 0.2f) continue;
            for (float d = 9; d <= 27; d += 3) if (n.Height(at.x + f.x * d, at.z + f.z * d) < water) c += 3;
            foreach (var t in trees)
            {
                var d = t - at; d.y = 0; float m = d.magnitude, a = Vector3.Angle(d, f);
                if (m < 3f || (m < 70f && a < 24f)) { blocked = true; break; }
                if (m < 30f && a > 28f && a < 55f) c += 2;
            }
            if (!blocked && c > score) { score = c; best = at; }
        }
        await Go(best.x, best.z, yaw, -(elevation - 11.5f));
        Fire(8f, -1.8f);
        return s + " " + said + " moon at " + elevation.ToString("F0") + " spot " + score + await Take("moon", 6f, false);
    }

    /// <summary>A blizzard outside, a fire and a shelter.</summary>
    /// <summary>A snowy night, a fire and a shelter.</summary>
    public static async Task<string> Storm()
    {
        var s = await Begin(3, 19.5f, "Blizzard", 30, 0.8f, -1835, -701, 30, 6);
        Fire(3.2f, 0.3f);
        Place(Structures + "PF_LeanTo.prefab", 5.2f, -1.6f, 160);
        Place(Structures + "PF_SmokingRack.prefab", 4.8f, 2.4f, 200);
        zoom = 52f;
        return s + await Take("storm", 12f, false);
    }

    static readonly System.Text.RegularExpressions.Regex Mush = new System.Text.RegularExpressions.Regex("mushroom|bolete|agaric|chanterelle|morel|porcini|puffball|parasol|milkcap|death_cap|webcap|destroying|fools_funnel|funeral|honey_fungus|tinder_fungus|sulphur|sickener|blusher|panther|ink_cap|liberty|deceiver|blewit|yellow_stainer|rollrim|slippery");

    /// <summary>Items lie on their side on the ground: turn each so its wide end (the cap) is on top.</summary>
    static void Upright(GameObject go, float yaw)
    {
        go.transform.rotation = Quaternion.identity;
        var pts = go.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null)
            .SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v) - go.transform.position)).ToArray();
        if (pts.Length == 0) return;
        float Area(Vector3[] a) => a.Length == 0 ? 0f : (a.Max(v => v.x) - a.Min(v => v.x)) * (a.Max(v => v.z) - a.Min(v => v.z));
        var best = Quaternion.identity; float score = float.MinValue;
        foreach (var e in new[] { Vector3.zero, new Vector3(180, 0, 0), new Vector3(90, 0, 0), new Vector3(-90, 0, 0), new Vector3(0, 0, 90), new Vector3(0, 0, -90) })
        {
            var q = Quaternion.Euler(e); var p = pts.Select(v => q * v).ToArray();
            float lo = p.Min(v => v.y), hi = p.Max(v => v.y), h = hi - lo;
            float sc = (Area(p.Where(v => v.y > hi - h * 0.4f).ToArray()) - Area(p.Where(v => v.y < lo + h * 0.4f).ToArray())) * h;
            if (sc > score) { score = sc; best = q; }
        }
        go.transform.rotation = Quaternion.Euler(0, yaw, 0) * best;
    }

    public static async Task<string> Mushrooms()
    {
        Clear();
        await Go(-1835, -701, 30, 40);
        var s = await Env(1, 10f, "Clear", 0, 0f);
        var items = UnityEditor.AssetDatabase.FindAssets("t:ItemDefinition")
            .Select(g => UnityEditor.AssetDatabase.LoadAssetAtPath<LastEmber.Crafting.ItemDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(g)))
            .Where(i => i != null && i.worldPrefab != null && Mush.IsMatch(i.id)).OrderBy(i => (i.id.GetHashCode() & 1023)).ToList();
        const int cols = 8; const float step = 0.3f;
        var fwd = Me.transform.forward; fwd.y = 0; fwd.Normalize(); var right = Vector3.Cross(Vector3.up, fwd);
        var centre = Spot(2.2f, 0f) + Vector3.up * 0.7f;
        var cloth = GameObject.CreatePrimitive(PrimitiveType.Plane); cloth.name = "Staged_Cloth";
        cloth.transform.position = centre; cloth.transform.localScale = Vector3.one * 1.2f;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); mat.SetColor("_BaseColor", new Color(0.085f, 0.066f, 0.052f)); mat.SetFloat("_Smoothness", 0.08f);
        cloth.GetComponent<Renderer>().sharedMaterial = mat;
        int rows = (items.Count + cols - 1) / cols;
        for (int i = 0; i < items.Count; i++)
        {
            int r = i / cols, c = i % cols;
            var at = centre + right * ((c - (cols - 1) * .5f + (r % 2) * .5f - .25f) * step) + fwd * (((rows - 1) * .5f - r) * step);
            var go = Object.Instantiate(items[i].worldPrefab, at, Quaternion.Euler(0, (i * 67) % 360, 0));
            go.name = "Staged_Mushroom";
            foreach (var m in go.GetComponentsInChildren<MonoBehaviour>()) m.enabled = false;
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
            Upright(go, (i * 67) % 50 - 25);
            var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue;
            var b = rs[0].bounds; foreach (var rr in rs) b.Encapsulate(rr.bounds);
            go.transform.localScale *= 0.2f / Mathf.Max(b.size.x, b.size.y, b.size.z, 0.01f);
            b = rs[0].bounds; foreach (var rr in rs) b.Encapsulate(rr.bounds);
            go.transform.position += Vector3.up * (at.y - b.min.y - 0.005f);
        }
        var cam = Me.Camera; var t = cam.transform;
        var oldPos = t.localPosition; var oldRot = t.localRotation; float oldFov = cam.fieldOfView;
        var look = Me.GetComponent<PlayerLook>(); look.enabled = false;
        t.position = centre - fwd * 1.55f + Vector3.up * 1.6f; t.LookAt(centre - fwd * 0.05f);
        cam.fieldOfView = 42f;
        var result = await Take("mushrooms", 4f, false);
        t.localPosition = oldPos; t.localRotation = oldRot; cam.fieldOfView = oldFov; look.enabled = true;
        return s + " " + items.Count + " mushrooms" + result;
    }

    /// <summary>Turn and tilt where you stand, and take the same picture again (to fix a framing without staging twice).</summary>
    public static async Task<string> Again(string name, float yaw, float pitch, bool hands)
    {
        Face(yaw, pitch);
        return await Take(name, 1f, hands);
    }

    /// <summary>The loading screen's pictures of one season: low sun, daylight and night. Room is left at the bottom and left for its texts.</summary>
    public static async Task<string> Loading(int season, int time)
    {
        float snow = season == 3 ? 35 : 0.01f; // not 0: early spring still has its own snow
        string animal = Animals + (season == 1 || season == 3 ? "PF_Mammoth.prefab" : "PF_Reindeer.prefab");
        string name = "loading_" + ((Season)season).ToString().ToLowerInvariant() + "_" + new[] { "low", "day", "night" }[time], s;
        zoom = 55f;
        if (time == 0)
        {
            s = await Golden(season, 46, 60, 40f, 0, 7f); Weather.ForcedDepth = snow / 100f;
            Place(animal, 16f, 5f, 110); Place(animal, 24f, 1f, 100); Place(animal, 30f, 9f, 80);
        }
        else if (time == 1)
        {
            s = await Begin(season, 10.5f, season == 3 ? "Snow" : season == 2 ? "Cloudy" : "Clear", snow, 0f, -1835, -701, 0, 1);
            var sun = -RenderSettings.sun.transform.forward; Face(Mathf.Atan2(sun.x, sun.z) * Mathf.Rad2Deg + 110f, 1);
            Place(animal, 18f, 4f, 90); Place(animal, 25f, 8f, 70);
        }
        else
        {
            s = await Begin(season, 23f, "Clear", snow, 0.9f, -1835, -701, 200, 1);
            Place(Structures + "PF_LeanTo.prefab", 9.5f, 4.6f, 200); // no fire: the loading screen has its own
        }
        return s + await Take(name, 5f, false);
    }

    // ---------- people really at work (not posed): what they do is written down, pictures are taken on the way ----------

    static LastEmber.AI.PersonBrain Member(string name, bool female, int hair, float ahead, float right, PersonJob job, PersonOrder order, params string[] bag)
    {
        var data = new PersonSave
        {
            id = "shot_" + name, name = name, species = HumanSpecies.HomoSapiens.ToString(), joined = true, brave = true, health = 100f, fed = 90f, needsHour = GameClock.TotalHours,
            order = order, job = job, post = Spot(6f, 0f), look = new CharacterLook { female = female, hair = hair, hairColor = 0.2f + hair * 0.15f, skin = 0.35f },
        };
        foreach (var r in Me.Bag.Database.recipes) if (r != null) data.recipes.Add(r.id);
        var p = LastEmber.AI.PersonBrain.Create(data, Spot(ahead, right), false);
        p.gameObject.name = "Staged_" + name;
        foreach (var b in bag) { var kv = b.Split(':'); p.Bag.Add(Me.Bag.Database.Get(kv[0]), kv.Length > 1 ? int.Parse(kv[1]) : 1, GameClock.TotalHours); }
        return p;
    }

    static string Doing(LastEmber.AI.PersonBrain p)
    {
        object Get(string f) => typeof(LastEmber.AI.PersonBrain).GetField(f, Any).GetValue(p);
        var chore = Get("chore"); string what = "-";
        if (chore != null) { var m = (System.Delegate)chore.GetType().GetField("Do").GetValue(chore); what = m.Method.Name; }
        var prey = (LastEmber.AI.AnimalBrain)Get("prey");
        return $"{p.Data.name} {what} prey {(prey != null ? prey.name + " " + Vector3.Distance(prey.transform.position, p.transform.position).ToString("F0") + "m" : "-")} at {p.transform.position.x:F0},{p.transform.position.z:F0} bag "
            + string.Join(",", p.Bag.Slots.Where(s => s != null && s.item != null).Select(s => s.item.id + s.count));
    }

    /// <summary>A picture of one person from close by, from the side with the clearest view.</summary>
    static async Task Near(string file, LastEmber.AI.PersonBrain p)
    {
        var look = Me.GetComponent<PlayerLook>(); look.enabled = false;
        var t = Me.Camera.transform; var old = t.localPosition; var turn = t.localRotation;
        var chest = p.transform.position + Vector3.up * 1f; Vector3 best = chest - p.transform.forward * 4f + Vector3.up;
        foreach (var a in new[] { 50, -50, 80, -80, 25, -25, 120, -120, 180 })
        {
            var at = chest + Quaternion.Euler(0, a, 0) * p.transform.forward * 4.2f + Vector3.up * 0.6f;
            if (at.y < W.Noise.Height(at.x, at.z) + 0.5f || Physics.SphereCast(chest, 0.35f, at - chest, out var hit, 4.2f, ~LayerMask.GetMask("Animal", "Player", "Ignore Raycast"), QueryTriggerInteraction.Ignore)) continue;
            best = at; break;
        }
        var off = best - chest;
        follow = () => { if (p == null) return; var c = p.transform.position + Vector3.up; t.position = c + off; t.LookAt(c); };
        await Take(file, 0.1f, false);
        follow = null;
        t.localPosition = old; t.localRotation = turn; look.enabled = true;
    }

    static async Task<string> Watch(string name, int seconds, int every)
    {
        var log = new System.Text.StringBuilder(); string last = "";
        for (int i = 0; i < seconds; i += 3)
        {
            string now = string.Join(" | ", LastEmber.AI.PersonBrain.All.Where(p => p != null && p.name.StartsWith("Staged_")).Select(Doing));
            if (now != last) log.Append("\n" + i + "s " + now);
            last = now;
            var people = LastEmber.AI.PersonBrain.All.Where(p => p != null && p.name.StartsWith("Staged_")).ToArray();
            if (every > 0 && i % every == 0 && people.Length > 0) await Near(name + "_" + i, people[i / every % people.Length]);
            await Task.Delay(3000);
        }
        return log + "\nstructures " + string.Join(",", LastEmber.Building.PlacedStructures.All.Select(e => e.RecipeId));
    }

    /// <summary>A night at home: your people asleep on their own fur beds, one keeping watch.</summary>
    public static async Task<string> Beds()
    {
        SaveService.SavingDisabled = true;
        var s = await Begin(1, 22.5f, "Clear", 0, 0.95f, -1835, -701, 60, 14);
        Fire(6f, 0f);
        var bed = Me.Bag.Database.recipes.Find(r => r != null && r.id == "fur_bed");
        var build = Me.GetComponent<LastEmber.Building.BuildMode>();
        foreach (var (ahead, right) in new[] { (5.2f, -2.2f), (6.6f, 2.2f), (8.2f, -0.4f) })
        {
            foreach (var i in bed.ingredients) Me.Bag.Inventory.Add(i.item, i.count, GameClock.TotalHours);
            var at = Spot(ahead, right); var to = Spot(6f, 0f) - at;
            build.BuildFrom(Me.Bag.Inventory, bed, at, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
        }
        Member("Aru", false, 2, 5f, -3f, PersonJob.Rest, PersonOrder.Live);
        Member("Suna", true, 1, 6f, 3f, PersonJob.Rest, PersonOrder.Live);
        Member("Tor", false, 1, 9f, 1f, PersonJob.Rest, PersonOrder.Live);
        await Task.Delay(25000);
        zoom = 52f;
        return s + await Take("beds", 6f, false) + " lying " + string.Join(",", LastEmber.AI.PersonBrain.All.Where(p => p != null && p.name.StartsWith("Staged_")).Select(p => p.Lying.ToString()));
    }

    public static async Task<string> TribeHome()
    {
        SaveService.SavingDisabled = true;
        var s = await Golden(1, -1835, -701, 60f, 8, 32f);
        Member("Aru", false, 2, 6f, -1.5f, PersonJob.Make, PersonOrder.Live, "stick:16", "stone:8", "leaves:16", "grass:6");
        Member("Suna", true, 1, 7f, 1.5f, PersonJob.Cook, PersonOrder.Live, "raw_meat:3", "stick:6");
        Member("Tor", false, 1, 5f, 3f, PersonJob.Wood, PersonOrder.Live, "stone_axe");
        zoom = 55f;
        return s + await Watch("tribe_home", 90, 15);
    }

    public static async Task<string> TribeHunt()
    {
        SaveService.SavingDisabled = true;
        var s = await Golden(1, -1835, -701, 60f, 5, 32f);
        Member("Aru", false, 2, 4f, -2f, PersonJob.Hunt, PersonOrder.Live, "stone_spear", "stone_knife");
        Member("Suna", true, 1, 4f, 2f, PersonJob.Hunt, PersonOrder.Live, "bow", "arrow:8", "stone_knife");
        var spawner = Object.FindAnyObjectByType<LastEmber.AI.AnimalSpawner>();
        for (int i = 0; i < 2; i++) { var a = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(Animals + "PF_Reindeer.prefab"), Spot(48f + i * 5, -3f + i * 7), Quaternion.Euler(0, 90, 0)); a.name = "Staged_Deer" + i; a.SetActive(true); }
        zoom = 45f;
        return s + await Watch("tribe_hunt", 120, 6);
    }

    public static async Task<string> TribeCut()
    {
        SaveService.SavingDisabled = true;
        var s = await Golden(1, -1835, -701, 60f, 5, 32f);
        Member("Aru", false, 2, 4f, -2f, PersonJob.Hunt, PersonOrder.Live, "stone_spear", "stone_knife");
        var deer = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(Animals + "PF_Reindeer.prefab"), Spot(16f, 0f), Quaternion.Euler(0, 90, 0));
        deer.name = "Staged_Deer0"; deer.SetActive(true);
        await Task.Delay(1000);
        deer.GetComponent<LastEmber.AI.AnimalBrain>().TakeHit(new LastEmber.AI.HitInfo { Damage = 9999f, Point = deer.transform.position });
        zoom = 45f;
        return s + await Watch("tribe_cut", 90, 6);
    }

    public static async Task<string> TribeWindow()
    {
        await Ready(); // closes the character creator of a new world
        SaveService.SavingDisabled = true;
        QualityManager.Instance.AdvancedOn = false; QualityManager.Instance.SetLevel(0); // the window hides the world: spare the memory
        var s = await Golden(1, -1835, -701, 60f, 5, 32f);
        var p = Member("Suna", true, 1, 2.5f, 0f, PersonJob.Rest, PersonOrder.Follow, "raw_meat:3", "stick:6", "stone_knife", "hide_tunic");
        foreach (var id in new[] { "stone_spear", "torch", "grass", "stone" }) Me.Bag.Inventory.Add(Me.Bag.Database.Get(id), 1, GameClock.TotalHours);
        await Task.Delay(3000);
        var panel = Object.FindAnyObjectByType<LastEmber.UI.PersonPanel>(FindObjectsInactive.Include);
        p.enabled = false; p.transform.position = Spot(2.5f, 0f); // the window closes beyond 6 m
        panel.Open(p);
        await Task.Delay(1000);
        foreach (var n in new[] { "drawer", "asks" }) ((GameObject)panel.GetType().GetField(n, Any).GetValue(panel)).SetActive(true);
        await Task.Delay(1500);
        ScreenCapture.CaptureScreenshot(Dir + "tribe_window.png");
        await Task.Delay(1500);
        return s + " window " + panel.Showing + " dist " + Vector3.Distance(p.transform.position, Me.transform.position) + " shown " + panel.gameObject.activeInHierarchy;
    }

    /// <summary>The swap window with someone not yet of the tribe, with things and knowledge laid down.</summary>
    public static async Task<string> SwapWindow()
    {
        SaveService.SavingDisabled = true;
        await Ready();
        var s = await Golden(1, -1835, -701, 60f, 5, 32f);
        var p = Member("Ulla", true, 1, 2.5f, 0f, PersonJob.Rest, PersonOrder.Wait, "cooked_meat:3", "fur_coat", "arrow:12", "feather:6", "morel:3");
        p.Data.joined = false;
        foreach (var id in new[] { "flint:7", "flint_blade:2", "hide:3", "berries:9", "bone:5", "antler" }) { var kv = id.Split(':'); Me.Bag.Inventory.Add(Me.Bag.Database.Get(kv[0]), kv.Length > 1 ? int.Parse(kv[1]) : 1, GameClock.TotalHours); }
        await Task.Delay(2000);
        var panel = Object.FindAnyObjectByType<LastEmber.UI.PersonPanel>(FindObjectsInactive.Include);
        panel.Open(p);
        await Task.Delay(1000);
        async Task Click(string start, int times)
        {
            for (int i = 0; i < times; i++)
            {
                foreach (var b in panel.GetComponentsInChildren<UnityEngine.UI.Button>())
                    if (b.name.StartsWith(start) && b.interactable) { b.onClick.Invoke(); break; }
                await Task.Delay(200);
            }
        }
        await Click("m0", 2); await Click("m1", 3); await Click("m2", 2); await Click("t0", 1); await Click("t2", 4);
        await Task.Delay(1500);
        ScreenCapture.CaptureScreenshot(Dir + "swap.png");
        await Task.Delay(1500);
        return s + " window " + panel.Showing;
    }

    /// <summary>A swap with someone of the tribe, filmed at 24 frames a second into site/trade/.</summary>
    public static async Task<string> Trade()
    {
        SaveService.SavingDisabled = true;
        await Ready(); // again: the character creator may have opened after the first call
        var s = await Golden(1, -1835, -701, 70f, 5, 24f);
        var p = Member("Suna", true, 1, 1.9f, 0f, PersonJob.Rest, PersonOrder.Wait);
        p.transform.rotation = Quaternion.LookRotation(-Me.transform.forward);
        await Task.Delay(1500);
        var db = Me.Bag.Database;
        var mine = new LastEmber.Player.TradeShow.Side { Root = Me.transform, Model = Me.GetComponentInChildren<CharacterModel>(true), Me = Me };
        mine.Gives.Add((db.Get("stone_spear"), 1));
        var theirs = new LastEmber.Player.TradeShow.Side { Root = p.transform, Model = p.Model };
        theirs.Gives.Add((db.Get("raw_meat"), 2));
        // right in front, close enough to step up to each other
        var cc = p.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
        p.transform.SetPositionAndRotation(Spot(1.45f, 0f), Quaternion.LookRotation(-Me.transform.forward)); p.Data.post = p.transform.position;
        if (cc != null) cc.enabled = true;
        Physics.SyncTransforms();
        p.Meet(Me.transform, 12f);
        string dir = Dir + "trade/"; System.IO.Directory.CreateDirectory(dir);
        foreach (var f in System.IO.Directory.GetFiles(dir)) System.IO.File.Delete(f);
        var cam = Me.Camera; var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var old = cam.targetTexture; var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        cam.targetTexture = rt; Time.captureFramerate = 24;
        var show = LastEmber.Player.TradeShow.Play(mine, theirs);
        int n = 0, last = -1;
        while (show != null && n < 240)
        {
            while (Time.frameCount == last) await Task.Yield();
            await Task.Yield(); last = Time.frameCount;
            RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); RenderTexture.active = null;
            System.IO.File.WriteAllBytes(dir + "f" + (n++).ToString("000") + ".jpg", t.EncodeToJPG(88));
        }
        Time.captureFramerate = 0; cam.targetTexture = old; rt.Release(); Object.Destroy(rt); Object.Destroy(t);
        return s + " frames " + n;
    }

    /// <summary>The first of the tribe around a fire in the evening.</summary>
    /// <summary>The tribe fire and the tribe store at dusk.</summary>
    public static async Task<string> TribeFire()
    {
        SaveService.SavingDisabled = true;
        await Ready();
        var s = await Golden(2, -1835, -701, 70f, 8, 3f);
        Place(Structures + "PF_TribeFire.prefab", 4.4f, 0f, 0).GetComponent<LastEmber.Building.Campfire>().Catch();
        Place(Structures + "PF_TribeStore.prefab", 6.8f, -3.0f, 150);
        Person(4.4f, -1.6f, false, 2, 0.1f, true);
        Person(5.6f, 1.3f, true, 1, 0.3f, false);
        Person(3.7f, 1.6f, false, 1, 0.6f, true);
        zoom = 50f;
        return s + await Take("tribefire", 8f, false);
    }

    public static async Task<string> TribeCamp()
    {
        SaveService.SavingDisabled = true;
        await Ready();
        var s = await Golden(2, -1835, -701, 75f, 7, 7f);
        Fire(4.2f, 0f);
        Place(Structures + "PF_LeanTo.prefab", 6.6f, -3.0f, 150);
        var a = Member("Aru", false, 2, 4.4f, -1.5f, PersonJob.Rest, PersonOrder.Wait, "stone_spear");
        var b = Member("Suna", true, 1, 3.8f, 1.5f, PersonJob.Rest, PersonOrder.Wait);
        var c = Member("Dov", false, 0, 6.0f, 0.9f, PersonJob.Rest, PersonOrder.Wait, "torch");
        var fire = Spot(4.2f, 0f);
        foreach (var p in new[] { a, b, c })
        {
            p.Data.post = p.transform.position;
            var to = fire - p.transform.position; to.y = 0f; p.transform.rotation = Quaternion.LookRotation(to);
        }
        zoom = 50f;
        return s + await Take("tribe_camp", 8f, false);
    }

    /// <summary>One of your people swimming: a picture and the frames of a short film.</summary>
    public static async Task<string> TribeSwim()
    {
        SaveService.SavingDisabled = true;
        await Ready();
        var s = await Env(1, GoldenHour(1, 12f), "Clear", 0, 0f);
        var f = -RenderSettings.sun.transform.forward; f.y = 0; f.Normalize();
        var n = W.Noise; float water = W.Settings.waterLevel;
        for (float r = 0; r < 2500; r += 8) for (int a = 0; a < 48; a++)
        foreach (float turn in new[] { 40f, -40f, 80f, -80f, 0f, 130f, -130f, 180f })
        {
            float x = r * Mathf.Cos(a * .131f), z = 32 + r * Mathf.Sin(a * .131f), h = n.Height(x, z) - water;
            if (h < .05f || h > 1.5f) continue;
            var d = Quaternion.Euler(0, turn, 0) * f;
            bool ok = true;
            for (int k = 5; k <= 11 && ok; k += 2) ok = n.Height(x + d.x * k, z + d.z * k) < water - 1.2f;
            if (!ok) continue;
            Clear();
            await Go(x, z, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 9);
            var p = Member("Suna", true, 1, 3f, 0f, PersonJob.Rest, PersonOrder.Wait);
            p.enabled = false; p.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            var right = Me.transform.right;
            var start = new Vector3(x, water - LastEmber.AI.TribeSettings.Instance.swimDepth, z) + d * 7f - right * 2.1f;
            p.transform.SetPositionAndRotation(start, Quaternion.LookRotation(right));
            zoom = 24f; Time.captureFramerate = 24;
            var cam = Me.Camera; float wide = cam.fieldOfView; cam.fieldOfView = zoom; int mask = cam.cullingMask;
            cam.cullingMask &= ~(1 << LayerMask.NameToLayer("FirstPerson"));
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var old = cam.targetTexture; cam.targetTexture = rt;
            var t = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            System.IO.Directory.CreateDirectory(Dir + "swim");
            for (int i = -48; i < 144; i++)
            {
                if (i == 0) p.transform.position = start;
                p.transform.position += right * (.75f / 24f);
                await Task.Yield();
                if (i < 0) continue;
                RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply(); RenderTexture.active = null;
                System.IO.File.WriteAllBytes(Dir + "swim/" + i.ToString("D3") + ".jpg", t.EncodeToJPG(92));
            }
            cam.targetTexture = old; cam.cullingMask = mask; cam.fieldOfView = wide; rt.Release(); Object.Destroy(rt); Object.Destroy(t);
            Time.captureFramerate = 0;
            follow = () => p.transform.position += right * .75f * Time.deltaTime;
            p.transform.position = start + right * 1.8f;
            var res = await Take("tribe_swim", 0.1f, false);
            follow = null; zoom = 0f;
            return s + res;
        }
        return "no water";
    }

    public static async Task<string> TribeBaskets()
    {
        SaveService.SavingDisabled = true;
        await Ready();
        var s = await Golden(2, -1835, -701, 55f, 14, 9f);
        Fire(5.2f, 0.4f);
        Place(Structures + "PF_LeanTo.prefab", 7.4f, -2.8f, 150);
        int at = 0;
        foreach (var load in new[] { "berries:12,raw_meat:4,stick:10", "stick:12,stone:6,stone_spear:1", "grass:10,flint:5,hide:2" })
        {
            var box = Place(Structures + "PF_Basket.prefab", 3.0f + at * 0.35f, -1.3f + at * 1.0f, at * 40).GetComponent<LastEmber.Building.Basket>().Contents;
            foreach (var l in load.Split(',')) { var kv = l.Split(':'); box.Add(Me.Bag.Database.Get(kv[0]), int.Parse(kv[1]), GameClock.TotalHours); }
            at++;
        }
        var a = Member("Aru", false, 2, 3.9f, 1.8f, PersonJob.Rest, PersonOrder.Wait);
        var b = Member("Dov", false, 0, 5.8f, -1.2f, PersonJob.Rest, PersonOrder.Wait);
        foreach (var p in new[] { a, b }) { p.Data.post = p.transform.position; var to = Spot(3.3f, -0.3f) - p.transform.position; to.y = 0f; p.transform.rotation = Quaternion.LookRotation(to); }
        zoom = 40f; var res = await Take("tribe_baskets", 6f, false);
        zoom = 0f;
        return s + res;
    }

    // ---------- helpers ----------

    /// <summary>The afternoon hour when the sun stands this many degrees over the horizon.</summary>
    static float GoldenHour(int season, float elevation)
    {
        var clock = Object.FindAnyObjectByType<TimeOfDay>();
        int day = GameClock.Day, tries = 0;
        while ((int)GameClock.SeasonAt(day * 24.0 + 12) != season && tries++ < 4000) day++;
        for (float h = 13f; h < 23f; h += 0.2f)
        {
            clock.SetTime(day * 24.0 + h);
            if (RenderSettings.sun != null && Mathf.Asin(Mathf.Clamp(-RenderSettings.sun.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg <= elevation) return h;
        }
        return 17f;
    }

    /// <summary>Stand here at golden hour, turned "off" degrees from the sun.</summary>
    static async Task<string> Golden(int season, float x, float z, float off, float pitch, float elevation = 9f)
    {
        Clear();
        await Go(x, z, 0, pitch);
        var s = await Env(season, GoldenHour(season, elevation), "Clear", season == 3 ? 30 : 0, 0f);
        var f = -RenderSettings.sun.transform.forward;
        Face(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg + off, pitch);
        return s;
    }


    static async Task<string> Begin(int season, float hour, string weather, float snow, float moon, float x, float z, float yaw, float pitch)
    {
        Clear();
        await Go(x, z, yaw, pitch);
        var s = await Env(season, hour, weather, snow, moon);
        Face(yaw, pitch);
        return s;
    }

    /// <summary>Removes what the last picture put down and the wild animals that walked in.</summary>
    static void Clear()
    {
        foreach (var g in GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Where(g => g != null && g.name.StartsWith("Staged_")).ToArray()) Object.DestroyImmediate(g);
        var spawner = Object.FindAnyObjectByType<LastEmber.AI.AnimalSpawner>();
        if (spawner != null) spawner.enabled = false;
        foreach (var a in Object.FindObjectsByType<LastEmber.AI.AnimalBrain>(FindObjectsSortMode.None)) if (a != null) a.gameObject.SetActive(false);
        foreach (var item in WorldItem.Dropped.Where(i => i != null).ToArray()) item.gameObject.SetActive(false);
        var eq = Me.GetComponent<PlayerEquipment>(); eq.enabled = true;
        Me.Bag.Inventory.Clear(); eq.Select(0);
    }

    static async Task Go(float x, float z, float yaw, float pitch)
    {
        float y = Mathf.Max(W.Noise.Height(x, z), W.Settings.waterLevel) + 1.2f;
        Me.Motor.Teleport(new Vector3(x, y, z));
        Face(yaw, pitch);
        await Task.Delay(5000);
        Face(yaw, pitch);
    }

    static void Face(float yaw, float pitch)
    {
        Me.transform.rotation = Quaternion.Euler(0, yaw, 0);
        Me.GetComponent<PlayerLook>().Pitch = pitch;
    }

    static async Task<string> Env(int season, float hour, string weather, float snowCm, float moonAtLeast)
    {
        var clock = Object.FindAnyObjectByType<TimeOfDay>();
        int per = System.Math.Max(1, GameClock.DaysPerSeason), day = GameClock.Day, tries = 0;
        while (((int)GameClock.SeasonAt(day * 24.0 + hour) != season || GameClock.MoonFullnessAt(day * 24.0 + hour) < moonAtLeast) && tries++ < 4000) day++;
        clock.SetTime(day * 24.0 + hour);
        var o = (WeatherOverride)System.Enum.Parse(typeof(WeatherOverride), weather, true);
        Weather.Override = o;
        Weather.ForcedDepth = snowCm <= 0f ? (float?)null : snowCm / 100f;
        var ws = Object.FindAnyObjectByType<WeatherSystem>();
        void Put(string field, bool on) => typeof(WeatherSystem).GetField(field, Any)?.SetValue(ws, on ? 1f : 0f);
        if (ws != null)
        {
            Put("cloud", o == WeatherOverride.Cloudy || o == WeatherOverride.Rain); Put("rain", o == WeatherOverride.Rain); Put("mist", o == WeatherOverride.Fog);
            Put("snow", o == WeatherOverride.Snow || o == WeatherOverride.Blizzard); Put("blizzard", o == WeatherOverride.Blizzard);
        }
        await Task.Delay(4000);
        clock.SetTime(day * 24.0 + hour);
        await Task.Delay(300);
        return $"day {day} {GameClock.Season} {GameClock.Hour:F1} moon {GameClock.MoonFullness:F2} snow {Weather.SnowDepth:F2}";
    }

    static Vector3 Spot(float ahead, float right)
    {
        var t = Me.transform;
        var at = t.position + t.forward * ahead + t.right * right;
        if (Physics.Raycast(at + Vector3.up * 30f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
        return at;
    }

    /// <summary>turn: degrees from the way the camera looks (180 = facing you).</summary>
    static GameObject Place(string path, float ahead, float right, float turn)
    {
        var at = Spot(ahead, right);
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var go = Object.Instantiate(prefab, at, Quaternion.Euler(0, Me.transform.eulerAngles.y + turn, 0));
        go.name = "Staged_" + prefab.name;
        if (path.StartsWith(Animals))
        {
            foreach (var m in go.GetComponentsInChildren<MonoBehaviour>()) m.enabled = false;
            foreach (var r in go.GetComponentsInChildren<Rigidbody>()) r.isKinematic = true;
            foreach (var c in go.GetComponentsInChildren<CharacterController>()) c.enabled = false;
        }
        return go;
    }

    static void Fire(float ahead, float right) => Place(Structures + "PF_Campfire.prefab", ahead, right, 0).GetComponent<LastEmber.Building.Campfire>().Catch();

    static void Person(float ahead, float right, bool female, int hair, float hairColor, bool crouch)
    {
        var at = Spot(ahead, right);
        var go = new GameObject("Staged_Person");
        go.transform.position = at;
        var toFire = Spot(3.8f, 0f) - at; toFire.y = 0;
        go.transform.rotation = Quaternion.LookRotation(toFire.sqrMagnitude > 0.01f ? toFire : -Me.transform.forward);
        var m = go.AddComponent<CharacterModel>();
        m.Apply(new CharacterLook { female = female, hair = hair, hairColor = hairColor, skin = 0.35f });
        m.Crouching = crouch;
    }

    static void Hold(string id, string ammo)
    {
        var eq = Me.GetComponent<PlayerEquipment>(); var inv = Me.Bag.Inventory;
        eq.enabled = true; inv.Clear();
        inv.Add(Me.Bag.Database.Get(id), 1, GameClock.TotalHours);
        if (ammo != null) inv.Add(Me.Bag.Database.Get(ammo), 5, GameClock.TotalHours);
        eq.Select(1); eq.Select(0);
        if (inv[0].item.burnMinutes > 0f) inv[0].lit = true;
    }

    static async Task<string> Take(string name, float wait, bool hands)
    {
        await Task.Delay((int)(wait * 1000));
        var cam = Me.Camera; int mask = cam.cullingMask;
        float wide = cam.fieldOfView; if (zoom > 0f) cam.fieldOfView = zoom;
        if (!hands) cam.cullingMask &= ~(1 << LayerMask.NameToLayer("FirstPerson"));
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var old = cam.targetTexture; cam.targetTexture = rt;
        int start = Time.frameCount;
        while (Time.frameCount < start + 30) { follow?.Invoke(); await Task.Yield(); }
        RenderTexture.active = rt;
        var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); t.Apply();
        RenderTexture.active = null; cam.targetTexture = old; cam.cullingMask = mask; cam.fieldOfView = wide; rt.Release(); Object.Destroy(rt);
        System.IO.Directory.CreateDirectory(Dir);
        System.IO.File.WriteAllBytes(Dir + name + ".png", t.EncodeToPNG());
        var small = RenderTexture.GetTemporary(800, 450, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(t, small); RenderTexture.active = small;
        var s = new Texture2D(800, 450, TextureFormat.RGB24, false); s.ReadPixels(new Rect(0, 0, 800, 450), 0, 0); s.Apply();
        RenderTexture.active = null; RenderTexture.ReleaseTemporary(small);
        System.IO.File.WriteAllBytes(Dir + name + "_s.jpg", s.EncodeToJPG(80));
        Object.Destroy(t); Object.Destroy(s);
        return " | saved " + name;
    }
}
