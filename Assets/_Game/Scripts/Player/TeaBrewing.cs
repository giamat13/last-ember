using System.Collections.Generic;
using UnityEngine;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;

namespace LastEmber.Player
{
    /// <summary>
    /// At a burning fire with a cup of water in the hand (#28): E opens the brewing screen (up to three herbs from the
    /// bag), then the brewing plays in the hands and the cup comes back hot and steeping. A cup of tea is reheated.
    /// A frozen clay cup put straight on the fire may crack.
    /// </summary>
    public class TeaBrewing : MonoBehaviour
    {
        private PlayerContext ctx;
        private BrewVisual visual;

        private void Awake() => ctx = GetComponent<PlayerContext>();

        private BrewVisual Visual
        {
            get
            {
                if (visual != null) return visual;
                var hands = GetComponentInChildren<FirstPersonHands>(true);
                if (hands == null || hands.GetComponent<CraftVisual>() == null) return null;
                return visual = hands.gameObject.AddComponent<BrewVisual>();
            }
        }

        public bool Busy => visual != null && visual.Playing;

        /// <summary>A fired or bark cup with water or tea in it (unfired clay would melt on the fire).</summary>
        public static bool CanBrew(ItemStack s) =>
            s != null && s.item != null && s.item.isCup && s.cup.filled && s.item.cupSoftensMinutes <= 0f;

        public static string Label(ItemStack s) => Loc.Get(s.cup.HasTea ? "hud.reheat" : "hud.brew");

        public void Begin(Campfire fire)
        {
            var s = ctx.Bag.Database != null ? ctx.Bag.Database.Tea : null;
            int slot = ctx.Equipment.SelectedSlot;
            var st = ctx.Equipment.HeldStack;
            if (s == null || !CanBrew(st) || Busy || Visual == null) return;
            var inv = ctx.Bag.Inventory;
            if (st.item.cupOnFire && (st.cup.ice01 > 0f || st.cup.heatC < 0f)
                && Random.value < TeaModel.CrackChance(s.thermalShockChance, ctx.Skills.Model.Level01(Skill.Hands), s))
            {
                // ice-cold clay straight into the flames: it cracks
                inv.PutInSlot(slot, null);
                PlayerAudio.PlayNamed("crack", 0.7f);
                GameEvents.Message(Loc.Get("msg.cup.shock"), MessageKind.Denied);
                return;
            }
            if (st.cup.HasTea) { Play(slot, st, new List<string>(), true, fire); return; }
            var available = new List<string>();
            foreach (var ing in s.ingredients)
                if (ing.item != null && inv.Has(ing.item) && !available.Contains(ing.item.id)) available.Add(ing.item.id);
            GameEvents.TeaRequested(available, s.maxIngredients, chosen =>
            {
                if (inv[slot] != st || !CanBrew(st)) return;
                // only what is really in the bag goes in, one at a time
                var used = new List<string>();
                foreach (var id in chosen)
                {
                    var item = ctx.Bag.Database.Get(id);
                    if (used.Count >= s.maxIngredients || item == null || !inv.Remove(item, 1)) continue;
                    used.Add(id);
                }
                Play(slot, st, used, false, fire);
            });
        }

        private void Play(int slot, ItemStack st, List<string> herbs, bool reheat, Campfire fire)
        {
            Visual.Play(st.item, st.cup, herbs, reheat, fire, () => Finish(slot, st, herbs, reheat));
        }

        private void Finish(int slot, ItemStack st, List<string> herbs, bool reheat)
        {
            var s = ctx.Bag.Database.Tea;
            var inv = ctx.Bag.Inventory;
            if (inv[slot] != st) return;
            var c = st.cup;
            c.filled = true;
            c.heatC = s.brewHeatC;
            c.ice01 = 0f;
            c.boiled = true;
            if (!reheat)
            {
                c.contents = TeaModel.Join(herbs);
                c.brewedAtHour = GameClock.TotalHours;
            }
            GameEvents.SkillPractice(Skill.Hands, "tea", 0.5f);
            string msg = reheat ? "msg.tea.reheated" : herbs.Count == 0 ? "msg.tea.hotwater" : "msg.tea.brewed";
            // hot stones wear a bark cup out
            if (!st.item.cupOnFire && inv.WearSlot(slot)) msg = "msg.cup.torn";
            GameEvents.Message(Loc.Get(msg), msg == "msg.cup.torn" ? MessageKind.Denied : MessageKind.Event);
            GameEvents.InventoryChanged();
        }
    }
}
