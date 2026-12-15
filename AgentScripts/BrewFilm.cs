using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

// Films the tea brewing (#28) in play mode: frames into Screenshots/<name>/, fixed 30 fps game time.
public static class BrewFilm
{
    public static string Start()
    {
        var menu = Object.FindFirstObjectByType<LastEmber.UI.MainMenuUI>();
        var w = WorldLibrary.CreateWorld("Tea Film", 777, HumanSpecies.HomoSapiens);
        typeof(LastEmber.UI.MainMenuUI).GetMethod("PlayWorld", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(menu, new object[] { w });
        return "started";
    }

    public static string Prep()
    {
        var c = Object.FindFirstObjectByType<LastEmber.UI.CharacterCreator>();
        if (c != null) typeof(LastEmber.UI.CharacterCreator).GetMethod("Finish", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, null);
        var t = Object.FindFirstObjectByType<LastEmber.UI.TutorialPanel>();
        if (t != null) t.End();
        return "prepped";
    }

    public static string Ready() => PlayerContext.Local != null ? "ready " + PlayerContext.Local.transform.position : "no player";

    public static async Task<string> Film(string cupId, string herbsCsv, string name, int maxFrames, float pitch, bool drink, bool cool)
    {
        var ctx = PlayerContext.Local;
        var db = ctx.Bag.Database;
        var inv = ctx.Bag.Inventory;
        // a lit fire just in front, on the ground
        var fwd = Vector3.ProjectOnPlane(ctx.Camera.transform.forward, Vector3.up).normalized;
        var at = ctx.transform.position + fwd * 1.1f;
        if (Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
        var fire = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Structures/PF_Campfire.prefab"), at, Quaternion.identity).GetComponent<Campfire>();
        fire.Catch();
        // look a little down at the hands
        var look = ctx.GetComponent<PlayerLook>();
        var pf = typeof(PlayerLook).GetField("pitch", BindingFlags.NonPublic | BindingFlags.Instance);
        if (pf != null) pf.SetValue(look, pitch);

        var cupItem = db.Get(cupId);
        int slot = -1;
        for (int i = 0; i < inv.SlotCount; i++) if (inv[i] == null) { slot = i; break; }
        var st = new ItemStack(cupItem, 1, GameClock.TotalHours);
        st.cup = new CupState { filled = true, heatC = 4f };
        inv.PutInSlot(slot, st);
        ctx.Equipment.Select(slot);
        var herbs = new List<string>(string.IsNullOrEmpty(herbsCsv) ? new string[0] : herbsCsv.Split(','));
        await Task.Delay(1500);

        string dir = Path.Combine("Screenshots", name);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        var brew = ctx.GetComponent<TeaBrewing>();
        typeof(TeaBrewing).GetMethod("Play", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(brew, new object[] { slot, st, herbs, false, fire });
        Time.captureFramerate = 30;
        int last = Time.frameCount, n = 0, after = 0;
        try
        {
            while (n < maxFrames && after < 20)
            {
                await Task.Yield();
                if (Time.frameCount == last) continue;
                last = Time.frameCount;
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"f{n:0000}.png"));
                n++;
                if (!brew.Busy) after++;
                if (drink && after == 15) { if (cool) ctx.Equipment.HeldStack.cup.heatC = 52f; ctx.GetComponent<PlayerCups>().Drink(slot); drink = false; after = -45; }
            }
        }
        finally { Time.captureFramerate = 0; }
        var now = ctx.Equipment.HeldStack;
        return $"frames {n}; cup now: {now?.item?.id} filled={now?.cup.filled} heat={now?.cup.heatC:0} contents={now?.cup.contents}";
    }
}

public static class BrewProbe
{
    public static async System.Threading.Tasks.Task<string> Run(string cupId, string herbsCsv, int ms)
    {
        var ctx = PlayerContext.Local;
        var inv = ctx.Bag.Inventory;
        var cupItem = ctx.Bag.Database.Get(cupId);
        int slot = -1;
        for (int i = 0; i < inv.SlotCount; i++) if (inv[i] == null) { slot = i; break; }
        var st = new ItemStack(cupItem, 1, GameClock.TotalHours) { cup = new CupState { filled = true, heatC = 4f } };
        inv.PutInSlot(slot, st);
        ctx.Equipment.Select(slot);
        var herbs = new System.Collections.Generic.List<string>(herbsCsv.Split(','));
        var brew = ctx.GetComponent<TeaBrewing>();
        typeof(TeaBrewing).GetMethod("Play", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(brew, new object[] { slot, st, herbs, false, Object.FindFirstObjectByType<Campfire>() });
        await System.Threading.Tasks.Task.Delay(ms);
        var cam = ctx.Camera.transform;
        string L(Vector3 p) { var l = cam.InverseTransformPoint(p); return $"({l.x:0.00},{l.y:0.00},{l.z:0.00})"; }
        var hands = ctx.GetComponentInChildren<FirstPersonHands>();
        var bv = hands.GetComponent<BrewVisual>();
        var cv = hands.GetComponent<CraftVisual>();
        var f = typeof(BrewVisual).GetField("rightTarget", BindingFlags.NonPublic | BindingFlags.Instance);
        var cup = GameObject.Find("Brew_Cup");
        var ra = hands.transform.Find("RightArm"); var la = hands.transform.Find("LeftArm");
        string o = $"cup {L(cup.transform.position)} rightPoint {L(cv.RightPoint.position)} target {L((Vector3)f.GetValue(bv))} workPoint {L(cv.WorkPoint.position)} rightArm {L(ra.position)} leftArm {L(la.position)} pitch {ctx.GetComponent<PlayerLook>().GetType().GetField("pitch", BindingFlags.NonPublic|BindingFlags.Instance).GetValue(ctx.GetComponent<PlayerLook>())}";
        while (brew.Busy) await System.Threading.Tasks.Task.Delay(200);
        return o;
    }
}

public static class BrewPanelShot
{
    public static string Open()
    {
        var ctx = PlayerContext.Local;
        var db = ctx.Bag.Database;
        foreach (var id in new[] { "yarrow", "plantain", "nettle_raw", "raspberries", "mountain_avens", "fly_agaric" }) ctx.Bag.Inventory.Add(db.Get(id), 2, GameClock.TotalHours);
        var inv = ctx.Bag.Inventory;
        int slot = -1;
        for (int i = 0; i < inv.SlotCount; i++) if (inv[i] == null) { slot = i; break; }
        inv.PutInSlot(slot, new ItemStack(db.Get("bark_cup"), 1, GameClock.TotalHours) { cup = new CupState { filled = true, heatC = 4f } });
        ctx.Equipment.Select(slot);
        ctx.GetComponent<TeaBrewing>().Begin(Object.FindFirstObjectByType<Campfire>());
        return "opened";
    }
}
