using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.UI;

// Checks the pause menu, the statistics counters and the moved actions in Play Mode.
public static class PlayCheck
{
    const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
    static readonly StringBuilder log = new StringBuilder();
    static PlayerContext P => PlayerContext.Local;
    static PlayerStats S => StatsRecorder.Instance.Stats;
    static T Find<T>() where T : Object => Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
    static void Check(string name, bool ok, string extra = "") => log.AppendLine((ok ? "OK   " : "FAIL ") + name + " " + extra);

    static async Task Key(Key key)
    {
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
        await Task.Delay(250);
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        await Task.Delay(250);
    }

    static Button Named(string name) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == name);

    public static async Task<string> Run()
    {
        log.Clear();
        SaveService.SavingDisabled = true; // never write the test world over a real one
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var creator = Find<CharacterCreator>();
        if (creator.Showing) creator.gameObject.SetActive(false);
        P.InputBlocked = false;
        await Task.Delay(1000);

        var t0 = S.secondsPlayed;
        await Task.Delay(1000);
        Check("time played counts", S.secondsPlayed > t0 + 0.5);

        float walked = S.walked;
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(UnityEngine.InputSystem.Key.W));
        await Task.Delay(2000);
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        await Task.Delay(500);
        Check("walking counts", S.walked > walked + 1f, S.walked.ToString("0.0"));
        int jumps = S.jumps;
        await Key(UnityEngine.InputSystem.Key.Space);
        await Task.Delay(800);
        Check("jump counts", S.jumps == jumps + 1, S.jumps.ToString());
        float before = S.walked + S.ran;
        P.Motor.Teleport(P.transform.position + new Vector3(60f, 3f, 0f));
        await Task.Delay(1000);
        Check("teleport not counted", S.walked + S.ran - before < 3f);

        var stone = P.Bag.Database.Get("stone");
        int got = PlayerStats.Count(S.collected, "stone");
        P.Bag.Give(stone, 3);
        Check("collected counts", PlayerStats.Count(S.collected, "stone") == got + 3);

        var animal = Object.FindObjectsByType<AnimalBrain>(FindObjectsSortMode.None).FirstOrDefault(a => !a.IsDead);
        if (animal != null)
        {
            var id = ((AnimalDefinition)typeof(AnimalBrain).GetField("definition", Any).GetValue(animal)).id;
            float dealt = S.damageDealt;
            animal.TakeHit(new HitInfo { Damage = 100000f, Source = P.gameObject, Point = animal.transform.position, Direction = Vector3.forward });
            Check("kill counts", PlayerStats.Count(S.kills, id) == 1, id);
            Check("damage dealt counts", S.damageDealt > dealt, S.damageDealt.ToString("0"));
        }
        else Check("an animal to hit", false, "none in the world");

        float taken = S.damageTaken;
        P.Vitals.TakeDamage(5f, DamageType.Fall);
        Check("damage taken counts", S.damageTaken >= taken + 5f);

        // save and load: the same capture the game writes
        var data = SaveService.Capture();
        var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
        Check("stats are in the save", copy.player.stats.jumps == S.jumps && copy.player.stats.collected.Count == S.collected.Count);
        int saved = S.jumps;
        S.jumps = 999;
        StatsRecorder.Instance.Restore(copy);
        Check("stats load back", S.jumps == saved);
        copy.player.stats = null;
        StatsRecorder.Instance.Restore(copy);
        Check("save without stats loads", S.jumps == 0);
        StatsRecorder.Instance.Restore(data);

        // menu
        var pause = Find<PauseMenu>();
        await Key(UnityEngine.InputSystem.Key.Escape);
        Check("Esc pauses", pause.gameObject.activeSelf && Time.timeScale == 0f);
        var items = pause.transform.Find("Main/Buttons").Cast<Transform>().Select(c => c.name).ToArray();
        Check("four choices", items.Length == 4, string.Join(", ", items));
        pause.transform.Find("Main/Buttons/Statistics").GetComponent<Button>().onClick.Invoke();
        await Task.Delay(300);
        Check("statistics open", Find<StatsPanel>().gameObject.activeSelf);
        await Key(UnityEngine.InputSystem.Key.Escape);
        Check("Esc goes back from statistics", !Find<StatsPanel>().gameObject.activeSelf && pause.gameObject.activeSelf);

        var tutorial = Find<TutorialPanel>();
        tutorial.End();
        pause.ShowSettings();
        await Task.Delay(300);
        Check("settings: start guide shown", Named("GuideStart") != null && Named("GuideEnd") == null);
        Named("GuideStart").onClick.Invoke();
        await Task.Delay(500);
        Check("settings starts guide and resumes", tutorial.Active && !pause.gameObject.activeSelf && Time.timeScale > 0f);
        await Key(UnityEngine.InputSystem.Key.F1);
        await Key(UnityEngine.InputSystem.Key.F1);
        Check("F1 twice ends guide", !tutorial.Active && !tutorial.TipsOn);
        await Key(UnityEngine.InputSystem.Key.F1);
        Check("F1 starts guide", tutorial.Active);
        tutorial.End();

        await Key(UnityEngine.InputSystem.Key.K);
        var look = Named("Look");
        Check("Change look on K screen", look != null);
        if (look != null)
        {
            look.onClick.Invoke();
            await Task.Delay(500);
            Check("look creator opens", creator.Showing && !Find<SkillsPanel>().gameObject.activeSelf);
        }
        return log.ToString();
    }

    public static async Task<string> Sky(float hour)
    {
        var tod = Find<TimeOfDay>();
        tod.SetTime(System.Math.Floor(GameClock.TotalHours / 24.0) * 24.0 + 24.0 + hour);
        await Task.Delay(2000);
        return "hour " + GameClock.Hour.ToString("0.0");
    }
}
