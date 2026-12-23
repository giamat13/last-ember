using UnityEngine; using LastEmber.Player; using LastEmber.Crafting;
public static class Hold
{
    /// <summary>Puts an item in the hand ("" = empty hands); the photo world stands still, so let time run a moment.</summary>
    public static async System.Threading.Tasks.Task<string> Item(string id)
    {
        var p = PlayerContext.Local; if (p == null) return "no player";
        if (id == "") p.Bag.Inventory.PutInSlot(0, null);
        else p.Bag.Inventory.PutInSlot(0, new ItemStack(p.Bag.Database.Get(id), 1, 0) { lit = id == "torch" });
        p.Equipment.Select(0);
        float t = Time.timeScale; Time.timeScale = 1f; await System.Threading.Tasks.Task.Delay(1500); Time.timeScale = t;
        return "holding " + id;
    }
}
