using UnityEngine;
using LastEmber.Player;
using LastEmber.Crafting;
public static class HoldTorch
{
    public static string Run()
    {
        var p = PlayerContext.Local;
        if (p == null) return "no player";
        var t = p.Bag.Database.Get("torch");
        p.Bag.Inventory.PutInSlot(0, new ItemStack(t, 1, 0) { lit = true });
        p.Equipment.Select(0);
        return "ok";
    }
}
