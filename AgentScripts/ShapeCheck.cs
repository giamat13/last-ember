using System.Reflection;
using UnityEngine;
using LastEmber.Building;
using LastEmber.Player;
using LastEmber.UI;
public static class ShapeCheck
{
    /// <summary>Gives stones, opens the stone pile drawing, draws a ring, builds it in front of the player and looks at it.</summary>
    public static string Run()
    {
        var ctx = PlayerContext.Local;
        var db = ctx.Bag.Database;
        var cairn = db.recipes.Find(r => r != null && r.id == "cairn");
        var stone = cairn.ingredients[0].item;
        ctx.Bag.Give(stone, 10);
        ctx.GetComponent<LastEmber.Crafting.CraftingSystem>().Learn("cairn");
        var build = ctx.GetComponent<BuildMode>();
        build.Begin(cairn);
        var panel = Object.FindFirstObjectByType<CarvingPanel>(FindObjectsInactive.Include);
        var px = (bool[])typeof(CarvingPanel).GetField("pixels", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(panel);
        int n = 12, drawn = 0;
        for (int i = 0; i < 12; i++) { float a = i / 12f * Mathf.PI * 2; int x = 6 + Mathf.RoundToInt(Mathf.Cos(a) * 3.4f), y = 6 + Mathf.RoundToInt(Mathf.Sin(a) * 3.4f); if (!px[y * n + x]) { px[y * n + x] = true; drawn++; } }
        typeof(CarvingPanel).GetMethod("Redraw", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(panel, null);
        return $"panel={panel.Showing} drawn={drawn} have={ctx.Bag.Inventory.Count(stone)}";
    }

    public static string Place()
    {
        var panel = Object.FindFirstObjectByType<CarvingPanel>(FindObjectsInactive.Include);
        panel.Close(true);
        var ctx = PlayerContext.Local;
        var build = ctx.GetComponent<BuildMode>();
        ctx.Camera.transform.localRotation = Quaternion.Euler(50f, 0f, 0f);
        return $"building={build.Active}";
    }

    public static string Placed()
    {
        var b = PlayerContext.Local.GetComponent<BuildMode>();
        typeof(BuildMode).GetMethod("UpdateGhost", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(b, null);
        typeof(BuildMode).GetMethod("Place", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(b, null);
        var s = Object.FindFirstObjectByType<StoneShape>();
        var stone = PlayerContext.Local.Bag.Database.recipes.Find(r => r != null && r.id == "cairn").ingredients[0].item;
        return $"shape={(s != null ? s.Count : -1)} left={PlayerContext.Local.Bag.Inventory.Count(stone)}";
    }
}
public static class TakeApartCheck
{
    public static string Run()
    {
        var ctx = PlayerContext.Local;
        var d = ctx.GetComponent<Dismantler>();
        var s = Object.FindFirstObjectByType<StoneShape>();
        var cairn = ctx.Bag.Database.recipes.Find(r => r != null && r.id == "cairn");
        typeof(Dismantler).GetMethod("TakeApart", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(d, new object[] { s.gameObject, cairn });
        return $"stones={ctx.Bag.Inventory.Count(cairn.ingredients[0].item)}";
    }
}
