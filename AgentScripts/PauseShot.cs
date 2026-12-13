using System.Reflection;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.UI;

// Opens the pause menu / statistics in Play Mode for screenshots.
public static class PauseShot
{
    const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

    public static string Prep()
    {
        SaveService.SavingDisabled = true; // never write the test world over a real one
        var creator = Object.FindAnyObjectByType<CharacterCreator>(FindObjectsInactive.Include);
        if (creator != null && creator.Showing) creator.gameObject.SetActive(false);
        return $"player={PlayerContext.Local != null} saving off";
    }

    public static string Pause()
    {
        var root = Object.FindAnyObjectByType<UIRoot>();
        typeof(UIRoot).GetMethod("SetPause", Any).Invoke(root, new object[] { true });
        return "paused";
    }

    public static string Page(int tab)
    {
        var s = StatsRecorder.Instance.Stats;
        if (s.kills.Count == 0)
        {
            s.secondsPlayed = 13320; s.longestDays = 12; s.deaths = 2; s.walked = 14200; s.ran = 3100; s.jumps = 318; s.meals = 41;
            PlayerStats.Add(s.collected, "stone", 87); PlayerStats.Add(s.collected, "stick", 64); PlayerStats.Add(s.made, "torch", 11);
            PlayerStats.Add(s.kills, "hare", 8); PlayerStats.Add(s.kills, "wolf", 2); PlayerStats.Add(s.killedBy, "wolf", 1);
        }
        var menu = Object.FindAnyObjectByType<PauseMenu>();
        typeof(PauseMenu).GetMethod("ShowStats", Any).Invoke(menu, null);
        var panel = Object.FindAnyObjectByType<StatsPanel>();
        typeof(StatsPanel).GetMethod("Show", Any).Invoke(panel, new object[] { tab });
        return "tab " + tab;
    }
}
