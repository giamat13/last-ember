using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.UI;
using LastEmber.Building;

// Drives the in-game guide in Play Mode, step by step, with real conditions where possible.
public static class TutTest
{
    const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
    static TutorialPanel Panel => Object.FindAnyObjectByType<TutorialPanel>();
    static PlayerContext P => PlayerContext.Local;

    public static string Prep()
    {
        SaveService.SavingDisabled = true; // never write the test world over a real one
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var creator = Object.FindAnyObjectByType<CharacterCreator>(FindObjectsInactive.Include);
        if (creator != null && creator.Showing) creator.gameObject.SetActive(false);
        return State();
    }

    public static string State()
    {
        var t = Panel;
        if (t == null) return "no panel";
        var model = (TutorialModel)typeof(TutorialPanel).GetField("model", Any).GetValue(t);
        string Txt(string f) => ((TMPro.TextMeshProUGUI)typeof(TutorialPanel).GetField(f, Any).GetValue(t)).text;
        return $"step={model.Step} showing={TutorialPanel.Showing} title='{Txt("title")}' count='{Txt("count")}' body='{Txt("body")}' tip={typeof(TutorialPanel).GetField("tip", Any).GetValue(t)} tips={t.TipsOn} footer='{Txt("footer").Replace("\n", " | ")}'";
    }

    public static async Task<string> Go(int step)
    {
        var model = (TutorialModel)typeof(TutorialPanel).GetField("model", Any).GetValue(Panel);
        model.Restore(step);
        typeof(TutorialPanel).GetMethod("ResetStep", Any).Invoke(Panel, null);
        await Seconds(0.5f);
        return State();
    }
    public static async Task<string> Remove(string id)
    {
        var item = P.Bag.Database.Get(id);
        P.Bag.Inventory.Remove(item, P.Bag.Inventory.Count(item));
        await Seconds(0.5f);
        return State();
    }
    public static async Task<string> DismissTip()
    {
        typeof(TutorialPanel).GetField("tipShownAt", Any).SetValue(Panel, -10000f);
        await Seconds(2.5f);
        return State();
    }
    public static async Task<string> Danger() { GameEvents.Danger(P.transform.position); await Seconds(1f); return State(); }
    public static async Task<string> Learn(string recipe) { GameEvents.RecipeLearned(recipe); await Seconds(1f); return State(); }
    public static async Task<string> SkillUp()
    {
        var m = P.GetComponent<PlayerSkills>().Model;
        m.AddLevels(Skill.Running, 1);
        await Seconds(1.5f);
        return State();
    }
    public static string SaveRound()
    {
        var d = new SaveData { player = new PlayerSave() };
        Panel.Capture(d);
        string json = JsonUtility.ToJson(d.player);
        Panel.Restore(new SaveData { player = JsonUtility.FromJson<PlayerSave>(json) });
        return "saved tips=" + d.player.tutorialTips + " seen=[" + string.Join(",", d.player.tutorialSeen) + "]; " + State();
    }
    public static async Task<string> RealKey(string key)
    {
        UnityEditor.EditorWindow.FocusWindowIfItsOpen(System.Type.GetType("UnityEditor.GameView,UnityEditor"));
        await Seconds(0.3f);
        await Key((Key)System.Enum.Parse(typeof(Key), key), 0.1f);
        await Seconds(0.5f);
        return State();
    }
    public static async Task<string> Cold() { P.Vitals.Model.Warmth = 20f; await Seconds(1.5f); return State(); }
    public static string Restart() { Panel.Begin(); return State(); }
    public static async Task<string> Wait(float s) { await Seconds(s); return State(); }

    static async Task Frames(int n) { for (int i = 0; i < n; i++) await Task.Yield(); }
    static async Task Seconds(float s) { float end = Time.unscaledTime + s; while (Time.unscaledTime < end) await Task.Yield(); }

    static async Task Key(Key k, float hold = 0.05f)
    {
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(k));
        await Seconds(hold);
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        await Frames(3);
    }

    // skips a step without a key press (real key presses: RealKey)
    public static string Space() { typeof(TutorialPanel).GetMethod("Advance", Any).Invoke(Panel, new object[] { false }); return State(); }
    public static string Toggle(string panel)
    {
        var ui = Object.FindAnyObjectByType<UIRoot>();
        var go = ((Component)typeof(UIRoot).GetField(panel, Any).GetValue(ui)).gameObject;
        typeof(UIRoot).GetMethod("Toggle", Any).Invoke(ui, new object[] { go });
        return "open=" + go.activeSelf + "; " + State();
    }
    public static string RubCue() { GameEvents.Cue(CueType.RubStick); return State(); }
    public static string UseFire()
    {
        var fire = Object.FindObjectsByType<Campfire>(FindObjectsSortMode.None).OrderBy(f => (f.transform.position - P.transform.position).sqrMagnitude).First();
        fire.Interact(P);
        return $"lit={fire.IsLit} fuel={fire.FuelMinutes:0}; " + State();
    }
    public static string Eat(string id)
    {
        var inv = P.Bag.Inventory;
        for (int i = 0; i < inv.SlotCount; i++) if (inv[i] != null && inv[i].item.id == id) { P.Bag.EatFromSlot(i); break; }
        return State();
    }
    public static async Task<string> Press(string key, float hold) { await Key((Key)System.Enum.Parse(typeof(Key), key), hold); await Frames(2); return State(); }

    public static async Task<string> Look()
    {
        for (int i = 0; i < 60; i++) { P.transform.Rotate(0f, 5f, 0f); await Task.Yield(); }
        await Frames(3);
        return State();
    }

    public static async Task<string> Walk()
    {
        var cc = P.GetComponent<CharacterController>();
        for (int i = 0; i < 120; i++) { cc.Move(P.transform.forward * 0.12f + Vector3.down * 0.05f); await Task.Yield(); }
        await Frames(3);
        return State();
    }

    public static string Give(string id, int n)
    {
        var item = P.Bag.Database.items.First(x => x != null && x.id == id);
        return P.Bag.Give(item, n) + " given; " + State();
    }

    public static string HoldItem(string id)
    {
        var inv = P.Bag.Inventory;
        for (int i = 0; i < Inventory.HotbarSize; i++)
            if (inv[i] != null && inv[i].item.id == id) { P.Equipment.Select(i); return "held slot " + i + "; " + State(); }
        return "not in hotbar; " + State();
    }

    public static async Task<string> Rub()
    {
        InputSystem.QueueStateEvent(Mouse.current, new MouseState().WithButton(MouseButton.Right, true));
        await Seconds(P.Bag.Database.Progress.rubSeconds + 0.5f);
        InputSystem.QueueStateEvent(Mouse.current, new MouseState());
        await Seconds(8f); // the idea arrives a couple of game minutes later
        return State();
    }

    public static async Task<string> PlaceFire()
    {
        var crafting = P.GetComponent<CraftingSystem>();
        var r = P.Bag.Database.recipes.First(x => x != null && x.buildPrefab != null && x.buildPrefab.GetComponent<Campfire>() != null);
        P.Look.Pitch = 45f;
        crafting.Begin(r);
        await Frames(10);
        var build = P.GetComponent<BuildMode>();
        typeof(BuildMode).GetMethod("Place", Any).Invoke(build, null);
        await Seconds(1f);
        return "active=" + build.Active + "; " + State();
    }

    public static string LookAtFire()
    {
        var fire = Object.FindObjectsByType<Campfire>(FindObjectsSortMode.None).OrderBy(f => (f.transform.position - P.transform.position).sqrMagnitude).First();
        var cam = P.Camera.transform;
        Vector3 to = fire.transform.position + Vector3.up * 0.15f - cam.position;
        P.transform.rotation = Quaternion.LookRotation(new Vector3(to.x, 0f, to.z));
        P.Look.Pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        return $"dist {to.magnitude:0.0} lit={fire.IsLit} fuel={fire.FuelMinutes:0}; " + State();
    }

    public static string Drink() { P.Vitals.DrinkRiverWater(); return State(); }

    public static async Task<string> UseHeld() // left click
    {
        InputSystem.QueueStateEvent(Mouse.current, new MouseState().WithButton(MouseButton.Left, true));
        await Seconds(0.1f);
        InputSystem.QueueStateEvent(Mouse.current, new MouseState());
        await Frames(4);
        return State();
    }

    public static async Task<string> CraftSharp()
    {
        var crafting = P.GetComponent<CraftingSystem>();
        var sharp = P.Bag.Database.Progress.sharpStone;
        var r = P.Bag.Database.recipes.First(x => x != null && x.output == sharp);
        await Seconds(12f); // the idea comes a few game minutes after carrying the stones
        bool known = crafting.Book.IsKnown(r);
        crafting.Begin(r);
        await Seconds(r.craftSeconds + 2f);
        return $"known={known}; " + State();
    }
}
