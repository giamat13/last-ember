using System.Linq;
using System.Reflection;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;

public static class RareCheck
{
    public static string Start()
    {
        var menu = Object.FindFirstObjectByType<LastEmber.UI.MainMenuUI>();
        if (menu == null) return "no menu";
        var w = WorldLibrary.CreateWorld("Rare Test", 4242, HumanSpecies.HomoSapiens);
        typeof(LastEmber.UI.MainMenuUI).GetMethod("PlayWorld", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(menu, new object[] { w });
        return "started " + w.id;
    }

    public static string Creator()
    {
        var c = Object.FindFirstObjectByType<LastEmber.UI.CharacterCreator>();
        if (c == null) return "no creator";
        typeof(LastEmber.UI.CharacterCreator).GetMethod("Finish", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, null);
        return "done";
    }

    /// <summary>Render a still from a side/above a target to Screenshots/name.png.</summary>
    public static string Peek(string what, float dist, float height, string name)
    {
        Vector3 target;
        var wi = Object.FindObjectsByType<LastEmber.World.WorldItem>(FindObjectsSortMode.None).FirstOrDefault(w => w.item != null && w.item.id == what);
        var m = Object.FindObjectsByType<RareMark>(FindObjectsSortMode.None).FirstOrDefault(r => r.name.ToLower().Contains(what));
        var fire = what == "fire" ? Object.FindObjectsByType<LastEmber.Building.Campfire>(FindObjectsSortMode.None).OrderBy(f => (f.transform.position - Camera.main.transform.position).sqrMagnitude).FirstOrDefault() : null;
        if (fire != null) target = fire.transform.position; else if (wi != null) target = wi.transform.position; else if (m != null) target = m.transform.position; else return "none";
        var main = Camera.main;
        var go = new GameObject("tmpcam"); var c = go.AddComponent<Camera>(); c.CopyFrom(main); c.fieldOfView = 40;
        Vector3 dir = main.transform.position - target; dir.y = 0; dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
        go.transform.position = target + dir * dist + Vector3.up * height; go.transform.LookAt(target);
        var rt = new RenderTexture(1200, 800, 24); c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var t = new Texture2D(1200, 800); t.ReadPixels(new Rect(0, 0, 1200, 800), 0, 0); t.Apply();
        System.IO.File.WriteAllBytes("Screenshots/" + name + ".png", t.EncodeToPNG());
        RenderTexture.active = null; Object.Destroy(go); Object.Destroy(rt);
        return "shot " + target;
    }

    /// <summary>Render the player's body from in front (or behind with negative dist).</summary>
    public static string PeekPlayer(float dist, float height, string name)
    {
        var p = PlayerContext.Local.transform;
        var main = Camera.main;
        var go = new GameObject("tmpcam"); var c = go.AddComponent<Camera>(); c.CopyFrom(main); c.fieldOfView = 30;
        Vector3 chest = p.position + Vector3.up * 1.35f;
        go.transform.position = chest + p.forward * dist + Vector3.up * height; go.transform.LookAt(chest);
        var rt = new RenderTexture(900, 900, 24); c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var t = new Texture2D(900, 900); t.ReadPixels(new Rect(0, 0, 900, 900), 0, 0); t.Apply();
        System.IO.File.WriteAllBytes("Screenshots/" + name + ".png", t.EncodeToPNG());
        RenderTexture.active = null; Object.Destroy(go); Object.Destroy(rt);
        var charm = p.GetComponentInChildren<NeckCharm>(true);
        return charm == null ? "no charm comp" : "charm " + (charm.transform.Find("NeckCharm") != null) + " " + string.Join(",", p.GetComponentsInChildren<Transform>(true).Where(x => x.name == "NeckCharm").Select(x => x.position + "/" + x.parent.name));
    }

    public static string LightFire()
    {
        var p = PlayerContext.Local.transform.position;
        var f = Object.FindObjectsByType<LastEmber.Building.Campfire>(FindObjectsSortMode.None).OrderBy(c => (c.transform.position - p).sqrMagnitude).FirstOrDefault();
        if (f == null) return "no fire";
        typeof(LastEmber.Building.Campfire).GetField("fuelMinutes", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(f, 600f);
        typeof(LastEmber.Building.Campfire).GetMethod("SetLit", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(f, new object[] { true, false });
        return "lit " + f.IsLit + " at " + f.transform.position;
    }

    public static string FireInfo()
    {
        var p = PlayerContext.Local.transform.position;
        var f = Object.FindObjectsByType<LastEmber.Building.Campfire>(FindObjectsSortMode.None).OrderBy(c => (c.transform.position - p).sqrMagnitude).FirstOrDefault();
        if (f == null) return "no fire";
        var h = f.GetComponent<LastEmber.Building.HearthStones>();
        var stone = LastEmber.Building.FireStone.Near(f.transform.position);
        return $"lit {f.IsLit} fuel {f.FuelMinutes:0} stones {(h ? h.Level : -1)} shining {(h ? h.Shining : false)} days {(h ? h.StreakDays : 0):0} firestone {(stone != null)}";
    }

    /// <summary>Put the held/inventory meteorite down next to the nearest fire.</summary>
    public static string StoneByFire()
    {
        var ctx = PlayerContext.Local;
        var f = Object.FindObjectsByType<LastEmber.Building.Campfire>(FindObjectsSortMode.None).OrderBy(c => (c.transform.position - ctx.transform.position).sqrMagnitude).FirstOrDefault();
        var it = ctx.Bag.Database.Get("meteorite");
        var at = f.transform.position + f.transform.right * 0.9f + Vector3.up * 0.3f;
        LastEmber.World.WorldItem.Spawn(new LastEmber.Crafting.ItemStack(it, 1, GameClock.TotalHours) { year = 2027 }, at, Quaternion.identity);
        return "placed";
    }

    public static string Charm(float up, float fwd, float scale, float lift, float radius, float tilt)
    {
        var ctx = PlayerContext.Local;
        var charm = ctx.GetComponentInChildren<NeckCharm>(true);
        var t = typeof(NeckCharm); var bf = BindingFlags.NonPublic | BindingFlags.Instance;
        t.GetField("offset", bf).SetValue(charm, new Vector2(up, fwd));
        t.GetField("scale", bf).SetValue(charm, scale);
        t.GetField("thongLift", bf).SetValue(charm, lift);
        t.GetField("thongRadius", bf).SetValue(charm, radius);
        t.GetField("tilt", bf).SetValue(charm, tilt);
        charm.Show(null); charm.Show(ctx.Bag.Database.Get("moon_amulet"));
        var an = ctx.GetComponentInChildren<Animator>();
        return $"root {ctx.transform.position} chest {an.GetBoneTransform(HumanBodyBones.UpperChest)?.position} neck {an.GetBoneTransform(HumanBodyBones.Neck).position} fwd {an.transform.forward}";
    }

    /// <summary>Save to JSON and restore the rare prizes from it, as a load would.</summary>
    public static string SaveRoundTrip()
    {
        var d = SaveService.Capture();
        var json = JsonUtility.ToJson(d);
        var d2 = JsonUtility.FromJson<SaveData>(json);
        RarePrizes.Instance.Restore(d2);
        var marks = Object.FindObjectsByType<RareMark>(FindObjectsSortMode.None);
        return $"json {json.Length} chars, marks saved {d2.rare.marks.Count}, shown " + string.Join(",", marks.Select(m => m.name + (m.GetComponent<MeshFilter>() ? "/" + m.GetComponent<MeshFilter>().sharedMesh.name + " v" + m.GetComponent<MeshFilter>().sharedMesh.vertexCount : "")))
            + $", surface saved {d2.rare.marks.FirstOrDefault()?.surface?.Length ?? 0}"
            + $", meteoriteYear {d2.rare.midnightYear}, neck {d2.player?.wornNeck}";
    }

    public static string Ready() => PlayerContext.Local != null ? $"ready hour {GameClock.Hour:0.0} day {GameClock.Day} night {GameClock.IsNight} moon {GameClock.MoonFullness:0.00}" : "not yet";

    public static string Cmd(string command)
    {
        var ui = Object.FindFirstObjectByType<LastEmber.UI.UIRoot>();
        var f = typeof(LastEmber.UI.UIRoot).GetFields(BindingFlags.NonPublic | BindingFlags.Instance).First(x => x.FieldType == typeof(TMPro.TMP_InputField));
        ((TMPro.TMP_InputField)f.GetValue(ui)).text = command;
        typeof(LastEmber.UI.UIRoot).GetMethod("SubmitDebugCommand", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, null);
        return State();
    }

    public static string State() =>
        $"hour {GameClock.Hour:0.00} night {GameClock.IsNight} moon {GameClock.MoonFullness:0.00} star {RareEvents.StarFall:0.00} red {RareEvents.MoonRed:0.00} halo {RareEvents.MoonHalo:0.00} peace {RareEvents.WolvesAtPeace}";

    /// <summary>Turn the player (yaw, pitch degrees).</summary>
    public static string Look(float yaw, float pitch)
    {
        var p = PlayerContext.Local;
        p.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        var look = p.GetComponentInChildren<PlayerLook>();
        if (look != null)
        {
            foreach (var f in typeof(PlayerLook).GetFields(BindingFlags.NonPublic | BindingFlags.Instance))
                if (f.FieldType == typeof(float) && f.Name.ToLower().Contains("pitch")) f.SetValue(look, pitch);
        }
        return "ok";
    }

    /// <summary>Look at the moon from where you stand.</summary>
    public static string LookMoon()
    {
        Vector3 d = Shader.GetGlobalVector("_LE_MoonDir");
        float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, pitch = -Mathf.Asin(d.y) * Mathf.Rad2Deg;
        Look(yaw, pitch);
        return $"moon dir {d} yaw {yaw:0} pitch {pitch:0}";
    }

    public static string Give(string id)
    {
        var ctx = PlayerContext.Local;
        var it = ctx.Bag.Database.Get(id);
        ctx.Bag.Inventory.Add(it, 1, GameClock.TotalHours);
        GameEvents.InventoryChanged();
        return "slot " + Enumerable.Range(0, ctx.Bag.Inventory.SlotCount).FirstOrDefault(i => ctx.Bag.Inventory[i] != null && ctx.Bag.Inventory[i].item.id == id);
    }

    public static string Inventory(int slot)
    {
        var panel = Resources.FindObjectsOfTypeAll<LastEmber.UI.InventoryPanel>().FirstOrDefault(p => p.gameObject.scene.IsValid());
        if (panel == null) return "no panel";
        if (slot < 0) { panel.gameObject.SetActive(false); return "closed"; }
        panel.gameObject.SetActive(true);
        typeof(LastEmber.UI.InventoryPanel).GetMethod("Click", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(panel, new object[] { slot });
        return "open";
    }

    public static string Wear(string id)
    {
        var ctx = PlayerContext.Local;
        return ctx.Vitals.ToggleWear(ctx.Bag.Database.Get(id)) + " neck " + ctx.Vitals.WornNeck;
    }

    public static string View(bool on)
    {
        var v = PlayerContext.Local.GetComponent<ThirdPersonView>();
        typeof(ThirdPersonView).GetProperty("Active").SetValue(v, on);
        return "view " + v.Active;
    }

    /// <summary>Put the player at a point, facing another.</summary>
    public static string StandAt(Vector3 at, Vector3 face)
    {
        var p = PlayerContext.Local;
        var cc = p.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
        p.transform.position = at;
        Vector3 d = face - at; float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        float pitch = -Mathf.Atan2(d.y - 1.6f, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        if (cc) cc.enabled = true;
        Look(yaw, pitch);
        return "ok";
    }

    /// <summary>Find a rare mark or item and stand a few metres from it, looking at it.</summary>
    public static string GoTo(string what, float dist)
    {
        Vector3 target;
        if (what == "meteorite" || what == "moon_amulet")
        {
            var wi = Object.FindObjectsByType<LastEmber.World.WorldItem>(FindObjectsSortMode.None).FirstOrDefault(w => w.item != null && w.item.id == what);
            if (wi == null) return "no " + what;
            target = wi.transform.position;
        }
        else
        {
            var m = Object.FindObjectsByType<RareMark>(FindObjectsSortMode.None).FirstOrDefault(r => r.name.ToLower().Contains(what));
            if (m == null) return "no mark " + what + ": " + string.Join(",", Object.FindObjectsByType<RareMark>(FindObjectsSortMode.None).Select(r => r.name));
            target = m.transform.position;
        }
        var p = PlayerContext.Local;
        Vector3 from = p.transform.position - target; from.y = 0f;
        Vector3 at = target + (from.sqrMagnitude > 0.01f ? from.normalized : Vector3.forward) * dist;
        if (Physics.Raycast(at + Vector3.up * 30f, Vector3.down, out var hit, 80f, ~LayerMask.GetMask("Water"), QueryTriggerInteraction.Ignore)) at = hit.point + Vector3.up * 0.1f;
        StandAt(at, target);
        return $"at {at} target {target}";
    }
}
public static class RareCheck2
{
    public static string PrizeSaved()
    {
        var d = LastEmber.Core.SaveService.Capture();
        var d2 = JsonUtility.FromJson<LastEmber.Core.SaveData>(JsonUtility.ToJson(d));
        return "dropped " + d2.droppedItems.Count + ", prizes " + string.Join(",", d2.droppedItems.Where(x => x.prize).Select(x => x.stack.item));
    }
    public static string FaceFire()
    {
        var p = LastEmber.Player.PlayerContext.Local;
        var f = Object.FindObjectsByType<LastEmber.Building.Campfire>(FindObjectsSortMode.None).OrderBy(c => (c.transform.position - p.transform.position).sqrMagnitude).First();
        var at = f.transform.position - f.transform.forward * 2.2f; at.y = f.transform.position.y + 0.2f;
        return RareCheck.StandAt(at, f.transform.position);
    }
}
