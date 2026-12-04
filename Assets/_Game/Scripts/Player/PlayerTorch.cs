using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>
    /// The torch in the hand burns down and lights its flame; a torch put away in the bag goes out, and so does
    /// one taken under water. An ember carrier smoulders in any bag slot and dies in the water or when its time is up.
    /// </summary>
    public class PlayerTorch : MonoBehaviour
    {
        public enum Burn { Burning, Weak, Doused, BurntDown }

        private PlayerContext ctx;

        private void Awake() => ctx = GetComponent<PlayerContext>();

        /// <summary>
        /// Burns a lit stack for some game minutes. life stretches its burnMinutes (Hands skill for embers).
        /// Weak is returned once, as it passes weakAt. Doused/BurntDown leave it unlit; a smoulder item is reset, not used up.
        /// </summary>
        public static Burn Tick(ItemStack s, float minutes, bool underwater, float life = 1f)
        {
            var item = s.item;
            if (underwater)
            {
                s.lit = false;
                if (item.smoulders) s.burnedMinutes = 0f;
                return Burn.Doused;
            }
            float total = item.burnMinutes * life;
            float before = s.burnedMinutes;
            s.burnedMinutes += minutes;
            if (s.burnedMinutes >= total)
            {
                s.lit = false;
                s.burnedMinutes = 0f;
                return Burn.BurntDown;
            }
            float weak = total * item.weakAt;
            return item.weakAt > 0f && before < weak && s.burnedMinutes >= weak ? Burn.Weak : Burn.Burning;
        }

        private void Update()
        {
            var inv = ctx.Bag.Inventory;
            int held = ctx.Equipment.SelectedSlot;
            // the hand goes under once the water is about chest deep; the bag goes under when swimming
            bool handWet = ctx.Motor.IsSwimming || ctx.Motor.WaterDepth > 1.1f;
            float minutes = GameClock.ToGameHours(Time.deltaTime) * 60f;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                var s = inv[i];
                if (s == null || !s.lit) continue;
                bool ember = s.item.smoulders;
                if (!ember && i != held) { s.lit = false; continue; }
                if (s.item.burnMinutes <= 0f) continue;
                bool wet = ember ? ctx.Motor.IsSwimming : handWet;
                switch (Tick(s, minutes, wet, ember ? ctx.Skills.Model.EmberLife : 1f))
                {
                    case Burn.Weak:
                        GameEvents.Message(Loc.Get("msg.emberweak"), MessageKind.Ambient);
                        break;
                    case Burn.Doused:
                        GameEvents.Message(Loc.Get(ember ? "msg.emberwet" : "msg.torchout"), MessageKind.Ambient);
                        break;
                    case Burn.BurntDown when ember:
                        GameEvents.Message(Loc.Get("msg.emberdied"), MessageKind.Ambient);
                        break;
                    case Burn.BurntDown:
                        var left = s.item.burntResult;
                        inv.PutInSlot(i, left != null ? new ItemStack(left, 1, GameClock.TotalHours) : null);
                        GameEvents.Message(Loc.Get("msg.torchburnt"), MessageKind.Ambient);
                        break;
                }
            }
            var hs = held >= 0 && held < inv.SlotCount ? inv[held] : null;
            var visual = ctx.Equipment.HeldVisual;
            var flame = visual != null ? visual.GetComponentInChildren<TorchFlame>() : null;
            if (flame != null) flame.Burning = hs != null && hs.lit;
        }
    }
}
