using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.UI;

// Opens the tribe store window in Play Mode with a filled bag and store, for a screenshot.
public static class StoreShot
{
    public static string Open(string path)
    {
        SaveService.SavingDisabled = true; // never write the test world over a real one
        var creator = Object.FindAnyObjectByType<CharacterCreator>(FindObjectsInactive.Include);
        if (creator != null && creator.Showing) creator.gameObject.SetActive(false);
        var bag = PlayerContext.Local.Bag;
        var store = new Inventory(48, 999f);
        int n = 0;
        foreach (var item in bag.Database.items)
        {
            if (item == null || item.icon == null || item.extraSlots > 0) continue;
            if (n % 3 == 0) bag.Inventory.Add(item, 1 + n % 7, GameClock.TotalHours);
            else store.Add(item, 1 + n % 9, GameClock.TotalHours);
            if (++n > 36) break;
        }
        GameEvents.StoreRequested(store);
        ScreenCapture.CaptureScreenshot(path);
        return "open";
    }
}
