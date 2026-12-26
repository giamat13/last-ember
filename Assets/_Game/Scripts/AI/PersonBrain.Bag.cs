using System;
using System.Collections.Generic;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;
using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>What a person carries, wears, holds, knows and is good at, and swapping things with them.</summary>
    public partial class PersonBrain
    {
        [Serializable]
        public class Deal { public List<StackSave> give = new List<StackSave>(), take = new List<StackSave>(); public bool giveWolf, takeWolf, done; public string message; }

        /// <summary>The window of this person is asked for (the UI opens it).</summary>
        public static event Action<PersonBrain> OnTalk;
        /// <summary>Host: a swap went through; who it was with (as <see cref="WolfMaster"/> knows them), this person, and what the other one gave and took.</summary>
        public static event Action<string, PersonBrain, Deal> Swapped;

        public Inventory Bag { get; private set; }
        public SkillModel Skills { get; private set; }
        public RecipeBook Book { get; private set; }
        /// <summary>Grows with every change of what they carry or know (the window redraws, guests are told).</summary>
        public int Version { get; private set; }

        private static ItemDatabase Items => PlayerContext.Local != null ? PlayerContext.Local.Bag.Database : null;
        private HumanType Human => HumanTypes.Get(HumanTypes.Parse(Data.species));
        private WornClothes worn;
        private double lastBurn = -1;

        /// <summary>Builds the bag and the mind from the saved data.</summary>
        private void Unpack()
        {
            var db = Items;
            Bag = new Inventory(S.bagSlots, 100000f); // no limit while the saved things go back in
            Skills = new SkillModel(db.Progress.skills, Human.skills);
            Book = new RecipeBook(db.recipes);
            if (Data.skills.Count == 0 && !IsProxy) GrowUp(db);
            Skills.Restore(Data.skills);
            // everyone knows how a camp is made, those met before this too
            if (!IsProxy) foreach (var id in S.campKnows) if (!Data.recipes.Contains(id)) Data.recipes.Add(id);
            Book.RestoreKnown(Data.recipes);
            foreach (var s in Data.bag) { var stack = s.ToStack(db); if (stack != null) Bag.AddStack(stack); }
            Bag.MaxWeightKg = S.carryKg * Human.carryMultiplier * Skills.CarryFactor;
            Bag.Changed += BagChanged;
            Version++;
        }

        /// <summary>What they learned in life before you met. Also people saved before they could do things.</summary>
        private void GrowUp(ItemDatabase db)
        {
            foreach (var s in S.TalentSkills(Data.talent)) Skills.AddLevels(s, Mathf.Min(S.talentLevels, Skills.MaxLevel(s) - Skills.Level(s)));
            Skills.Capture(Data.skills);
            Data.recipes.AddRange(S.everyoneKnows);
            Data.recipes.AddRange(S.TalentKnows(Data.talent));
            int foods = UnityEngine.Random.Range(S.knownFoods.x, S.knownFoods.y + 1) + (Data.talent == PersonTalent.Cooking ? S.cookKnowsMore : 0);
            var strange = db.items.FindAll(i => i != null && !string.IsNullOrEmpty(i.unknownName));
            for (; foods > 0 && strange.Count > 0; foods--)
            {
                int k = UnityEngine.Random.Range(0, strange.Count);
                Data.foods.Add(strange[k].id);
                strange.RemoveAt(k);
            }
            if (Data.joined) return;
            for (int n = 0; n < S.strangerCarries && S.strangerItems.Length > 0; n++)
            {
                var item = db.Get(S.strangerItems[UnityEngine.Random.Range(0, S.strangerItems.Length)]);
                if (item != null) Data.bag.Add(new ItemStack(item, UnityEngine.Random.Range(1, Mathf.Min(3, item.maxStack) + 1), GameClock.TotalHours).ToSave());
            }
        }

        /// <summary>Guest: worth rebuilding only when something they carry or know is different (a window may be open on it).</summary>
        private static string Sign(PersonSave p)
        {
            var text = new System.Text.StringBuilder();
            foreach (var s in p.bag) text.Append(s.item).Append(s.count).Append(s.lit);
            return text.Append('|').Append(p.recipes.Count).Append('|').Append(p.foods.Count).ToString();
        }

        private void Pack()
        {
            Data.bag.Clear();
            foreach (var s in Bag.Slots) if (s != null && s.item != null) Data.bag.Add(s.ToSave());
            Data.skills.Clear();
            Skills.Capture(Data.skills);
            Data.recipes = new List<string>(Book.KnownIds);
        }

        private void BagChanged()
        {
            Version++;
            foreach (var s in Bag.TakeSpilled()) PutDown(s);
        }

        private void PutDown(ItemStack s) =>
            WorldItem.Spawn(s, transform.position + transform.forward * 0.6f + Vector3.up * 0.8f, UnityEngine.Random.rotation);

        /// <summary>Dead or leaving: what they carried stays here.</summary>
        public void DropAll()
        {
            for (int i = 0; i < Bag.BaseSlots; i++)
                if (Bag[i] != null) PutDown(Bag.TakeSlot(i, Bag[i].count));
        }

        public void Practice(Skill skill, string action, float amount = 1f)
        {
            int before = Skills.Level(skill);
            Skills.Practice(skill, action, amount, GameClock.TotalHours, GameClock.IsNight);
            if (Skills.Level(skill) == before) return;
            Bag.MaxWeightKg = S.carryKg * Human.carryMultiplier * Skills.CarryFactor;
            Version++;
        }

        // ---------- In the hand and on the body ----------

        private int FindSlot(Func<ItemDefinition, float> score)
        {
            int best = -1;
            float most = 0f;
            for (int i = 0; i < Bag.SlotCount; i++)
            {
                if (Bag[i] == null || Bag[i].item == null) continue;
                float v = score(Bag[i].item);
                if (v > most) { most = v; best = i; }
            }
            return best;
        }

        private int WeaponSlot => FindSlot(i => Barter.Weapon(i) ? i.damage : 0f);
        private int TorchSlot => FindSlot(i => Barter.Torch(i) ? 1f : 0f);

        /// <summary>A weapon in danger, a torch after dark (lit at a fire or from yours), else the weapon.</summary>
        private void ChooseHeld(bool danger)
        {
            int torch = TorchSlot, weapon = WeaponSlot;
            bool lightIt = torch >= 0 && !Lying && GameClock.IsNight && !swimming;
            int busy = inHand != null && !danger ? FindSlot(i => i == inHand ? 1f : 0f) : -1; // what the work needs
            int slot = busy >= 0 ? busy : lightIt && !(danger && weapon >= 0) ? torch : weapon;
            if (torch >= 0)
            {
                var t = Bag[torch];
                bool was = t.lit;
                if (slot != torch) t.lit = false;
                else if (!t.lit && FlameNear) { t.lit = true; lastBurn = GameClock.TotalHours; }
                if (t.lit)
                {
                    float minutes = lastBurn < 0 ? 0f : (float)(GameClock.TotalHours - lastBurn) * 60f;
                    lastBurn = GameClock.TotalHours;
                    if (PlayerTorch.Tick(t, minutes, swimming) == PlayerTorch.Burn.BurntDown)
                        Bag.PutInSlot(torch, t.item.burntResult != null ? new ItemStack(t.item.burntResult, 1, GameClock.TotalHours) : null);
                }
                if (was != t.lit) Version++;
            }
            var held = slot >= 0 ? Bag[slot] : null;
            Data.held = held?.item.id;
            Data.heldLit = held != null && held.lit;
        }

        private bool FlameNear
        {
            get
            {
                if (NearestFire(S.lightsTorchWithin) != null) return true;
                var me = PlayerContext.Local;
                var mine = me != null ? me.Equipment.HeldStack : null;
                return mine != null && mine.lit && Flat(me.transform.position - transform.position) < S.lightsTorchWithin;
            }
        }

        private ItemDefinition Best(ClothingSlot place)
        {
            int slot = FindSlot(i => i.clothingSlot == place ? 0.1f + i.insulationC : 0f);
            return slot >= 0 ? Bag[slot].item : null;
        }

        /// <summary>Cold (C) their clothes keep off: they put on the warmest they carry.</summary>
        private float ClothesC => (Best(ClothingSlot.Body)?.insulationC ?? 0f) + (Best(ClothingSlot.Head)?.insulationC ?? 0f);

        private void ShowThings()
        {
            if (Items == null) return;
            hands.Hold(string.IsNullOrEmpty(Data.held) || Lying || IsDead ? null : Items.Get(Data.held), Data.heldLit);
            if (worn == null) worn = body.gameObject.AddComponent<WornClothes>();
            worn.Show(Best(ClothingSlot.Head), Best(ClothingSlot.Body));
        }

        // ---------- Talking and swapping ----------

        public string Knows => Knowledge.Pack(Book.KnownIds, Data.foods);

        private bool LearnFood(string id)
        {
            var item = Items.Get(id);
            if (item == null || Data.foods.Contains(id)) return false;
            Data.foods.Add(id);
            return true;
        }

        /// <summary>The player tells them all they know.</summary>
        public void TellThem() => Send(Act.Tell, 0f, 0f, Knowledge.Mine());

        /// <summary>They tell the player all they know.</summary>
        public void AskThem()
        {
            int learned = Knowledge.HearMyself(Knows);
            GameEvents.Message(learned > 0 ? Loc.Format("coop.heard", Data.name, learned) : Loc.Format("coop.heard.none", Data.name));
        }

        /// <summary>New ideas come to them from what they carry, like yours do; the creative have them more often.</summary>
        private void ThinkOfSomething()
        {
            double now = GameClock.TotalHours;
            float between = S.ideaHours * Human.skills.XpCost(Skill.Creativity) / (1f + Skills.Level01(Skill.Creativity));
            if (Data.nextIdeaHour <= 0) { Data.nextIdeaHour = now + between; return; }
            if (now < Data.nextIdeaHour) return;
            Data.nextIdeaHour = now + between;
            foreach (var r in Items.recipes)
            {
                if (r == null || Book.IsKnown(r) || !Book.CanDiscover(r) || !RecipeBook.Sparks(r, Bag)) continue;
                if (!Book.Learn(r.id)) continue;
                Practice(Skill.Creativity, r.id, 3f);
                Version++;
                Tribe.Say("msg.person.idea", Data.name);
                return;
            }
        }

        /// <summary>The player's side of a swap: the things have already left their bag.</summary>
        public void Offer(Deal deal, float creativity01)
        {
            if (IsProxy) ActRemote?.Invoke(Data.id, Act.Trade, creativity01, JsonUtility.ToJson(deal));
            else Receive(Do(Act.Trade, creativity01, PlayerContext.Local.transform, PlayerContext.Local.Skills.Model.Perception01, JsonUtility.ToJson(deal)));
        }

        /// <summary>What comes back to the player, onto the ground when the bag is full.</summary>
        public static void Receive(Deal back)
        {
            var me = PlayerContext.Local;
            if (me == null || back == null) return;
            if (back.done) GameEvents.Traded();
            foreach (var s in back.take)
            {
                var stack = Knowledge.Is(s) ? null : s.ToStack(me.Bag.Database);
                if (stack == null) continue;
                int left = stack.count - me.Bag.Inventory.AddStack(stack);
                if (left <= 0) continue;
                stack.count = left;
                WorldItem.Spawn(stack, me.transform.position + me.transform.forward * 0.8f + Vector3.up, UnityEngine.Random.rotation);
            }
            int learned = Knowledge.HearMyself(Knowledge.In(back.take));
            if (learned > 0) GameEvents.Message(Loc.Format("msg.trade.learned", learned));
            if (!string.IsNullOrEmpty(back.message)) GameEvents.Message(Loc.Get(back.message), MessageKind.Denied);
        }

        /// <summary>Your own people share everything. A stranger wants at least the worth of what you take.</summary>
        public bool Fair(Deal deal, float creativity01, bool grateful = false)
        {
            if (Data.joined) return true;
            Weigh(deal, creativity01, grateful, out float got, out float wanted);
            return got >= wanted - 0.001f;
        }

        /// <summary>What they would get and what they want for what is asked of them.</summary>
        public void Weigh(Deal deal, float creativity01, bool grateful, out float got, out float wanted)
        {
            got = deal.giveWolf ? S.wolfWorth : 0f;
            wanted = deal.takeWolf ? S.wolfWorth : 0f;
            foreach (var s in deal.give) got += Knowledge.Is(s) && KnowsAlready(s) ? 0f : Worth(s);
            foreach (var s in deal.take) wanted += Worth(s);
            wanted *= 1f - S.bargain * Mathf.Clamp01(creativity01);
            if (grateful) wanted *= 1f - S.gratefulDiscount;
        }

        public bool Grateful(string player) => player != null && Data.fedBy.Contains(player);

        private bool KnowsAlready(StackSave s)
        {
            string line = s.item.Substring(Knowledge.Traded.Length);
            return line.Length > 1 && (line[0] == 'r' ? Book.IsKnown(Book.FindRecipe(line.Substring(1))) : Data.foods.Contains(line.Substring(1)));
        }

        private static float Worth(StackSave s)
        {
            if (Knowledge.Is(s)) return s.item.Length > Knowledge.Traded.Length && s.item[Knowledge.Traded.Length] == 'r' ? S.ideaWorth : S.foodWorth;
            var stack = s.ToStack(Items);
            return stack == null || stack.IsSpoiled(GameClock.TotalHours) ? 0f
                : S.Worth(stack.item) * stack.count * (stack.item.durability > 0 ? stack.durabilityLeft / (float)stack.item.durability : 1f);
        }

        /// <summary>Their wolf eats from what they carry. False when there is no meat.</summary>
        public bool GivesMeat(AnimalDefinition wolf)
        {
            var meat = FindItem(Bag, i => wolf.Eats(i.id));
            return meat != null && Bag.Remove(meat, 1);
        }

        /// <summary>Host: takes what was given and hands over what was asked; everything goes back when it cannot be.</summary>
        /// <param name="trader">Who swaps with them, as <see cref="WolfMaster"/> knows them.</param>
        private Deal Swap(Deal deal, float creativity01, string trader)
        {
            Deal Back(string why) => new Deal { take = deal.give, message = why };
            if (IsDead) return Back("msg.person.trade.gone");
            if (!Fair(deal, creativity01, Grateful(trader))) return Back("msg.person.trade.unfair");
            var given = deal.giveWolf ? CompanionBrain.Of(trader, transform.position, S.wolfNear) : null;
            var taken = deal.takeWolf ? CompanionBrain.Of(this, S.wolfNear) : null;
            if (deal.giveWolf && given == null || deal.takeWolf && (taken == null || trader == null)) return Back("msg.person.trade.gone");
            float weight = Bag.TotalWeight;
            foreach (var s in deal.give) { var st = Knowledge.Is(s) ? null : s.ToStack(Items); if (st != null) weight += st.Weight; }
            foreach (var s in deal.take)
            {
                if (Knowledge.Is(s))
                {
                    if (!KnowsAlready(s)) return Back("msg.person.trade.gone");
                    continue;
                }
                var item = Items.Get(s.item);
                if (item == null || s.count <= 0 || Bag.Count(item) < s.count) return Back("msg.person.trade.gone");
                weight -= item.weightKg * s.count;
            }
            if (deal.give.Count > 0 && weight > Bag.MaxWeightKg) return Back("msg.person.trade.heavy");

            var back = new Deal();
            foreach (var want in deal.take)
            {
                if (Knowledge.Is(want)) { back.take.Add(want); continue; }
                int left = want.count;
                for (int i = 0; i < Bag.SlotCount && left > 0; i++)
                {
                    if (Bag[i] == null || Bag[i].item.id != want.item) continue;
                    var part = Bag.TakeSlot(i, Mathf.Min(left, Bag[i].count));
                    left -= part.count;
                    back.take.Add(part.ToSave());
                }
            }
            if (Knowledge.Hear(Knowledge.In(deal.give), Book.Learn, LearnFood) > 0) Version++;
            foreach (var s in deal.give)
            {
                var stack = Knowledge.Is(s) ? null : s.ToStack(Items);
                if (stack == null) continue;
                int over = stack.count - Bag.AddStack(stack);
                if (over <= 0) continue;
                stack.count = over;
                back.take.Add(stack.ToSave());
                back.message = "msg.person.trade.full";
            }
            if (given != null) given.GiveTo(WolfMaster.IdOf(this));
            if (taken != null) taken.GiveTo(trader);
            if (Data.joined && trader != null && !WolfMaster.IsPerson(trader) && GameClock.TotalHours >= Data.trustHour)
            {
                Data.trustHour = GameClock.TotalHours + S.trustSwapHours;
                Bond(S.trustSwap);
            }
            nextThink = 0f;
            Swapped?.Invoke(trader, this, deal);
            back.done = true;
            return back;
        }
    }
}
