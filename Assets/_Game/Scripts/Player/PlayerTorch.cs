using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>
    /// The torch in the hand burns down and lights its flame; a torch put away in the bag goes out, and so does
    /// one taken under water.
    /// </summary>
    public class PlayerTorch : MonoBehaviour
    {
        private PlayerContext ctx;

        private void Awake() => ctx = GetComponent<PlayerContext>();

        private void Update()
        {
            var inv = ctx.Bag.Inventory;
            int held = ctx.Equipment.SelectedSlot;
            for (int i = 0; i < inv.SlotCount; i++)
                if (i != held && inv[i] != null && inv[i].lit) inv[i].lit = false;

            var s = held >= 0 && held < inv.SlotCount ? inv[held] : null;
            if (s != null && s.lit && s.item.burnMinutes > 0f)
            {
                // the hand goes under once the water is about chest deep
                if (ctx.Motor.IsSwimming || ctx.Motor.WaterDepth > 1.1f)
                {
                    s.lit = false;
                    GameEvents.Message(Loc.Get("msg.torchout"), MessageKind.Ambient);
                }
                else
                {
                    s.burnedMinutes += GameClock.ToGameHours(Time.deltaTime) * 60f;
                    if (s.burnedMinutes >= s.item.burnMinutes)
                    {
                        var left = s.item.burntResult;
                        inv.PutInSlot(held, left != null ? new ItemStack(left, 1, GameClock.TotalHours) : null);
                        GameEvents.Message(Loc.Get("msg.torchburnt"), MessageKind.Ambient);
                        return;
                    }
                }
            }
            var visual = ctx.Equipment.HeldVisual;
            var flame = visual != null ? visual.GetComponentInChildren<TorchFlame>() : null;
            if (flame != null) flame.Burning = s != null && s.lit;
        }
    }
}
