using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>The player's bag (wraps <see cref="Inventory"/>), eating, dropping, and the bag left on death.</summary>
    public class PlayerInventory : MonoBehaviour
    {
        [SerializeField] private PlayerSettings settings;
        [SerializeField] private ItemDatabase database;

        public Inventory Inventory { get; private set; }
        public ItemDatabase Database => database;
        private PlayerContext ctx;

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            Inventory = new Inventory(settings.bagSlots, settings.maxCarryKg * GameSession.Human.carryMultiplier);
            Inventory.Changed += GameEvents.InventoryChanged;
            Inventory.Changed += FitSlots;
            NewThings.Learn(database);
        }

        public int BaseSlots => Inventory.BaseSlots;

        /// <summary>Carry limit of the current kind of person, before Strength (PlayerSkills adds that).</summary>
        public float BaseCarryKg => settings.maxCarryKg * GameSession.Human.carryMultiplier;

        /// <summary>What fell out of a basket that left the bag, with no free slot for it, drops in front of the player.</summary>
        private void FitSlots()
        {
            foreach (var s in Inventory.TakeSpilled())
                WorldItem.Spawn(s, transform.position + transform.forward * 0.8f + Vector3.up, Random.rotation);
        }

        private void OnEnable() => GameEvents.OnPlayerDied += DropBagOnDeath;
        private void OnDisable() => GameEvents.OnPlayerDied -= DropBagOnDeath;

        /// <summary>Tries to add items; shows a message when it doesn't fit. Returns how many were added.</summary>
        public int Give(ItemDefinition item, int count)
        {
            int added = Inventory.Add(item, count, GameClock.TotalHours);
            if (added > 0) { GameEvents.ItemCollected(item.id); GameEvents.ItemGained(item.id, added); }
            if (added < count)
            {
                bool weight = Inventory.TotalWeight + item.weightKg > Inventory.MaxWeightKg;
                GameEvents.Message(Loc.Get(weight ? "msg.tooheavy" : "msg.bagfull"), MessageKind.Denied);
            }
            return added;
        }

        public bool IsSpoiled(ItemStack s) => s != null && s.IsSpoiled(GameClock.TotalHours);

        /// <summary>Uses what is in a slot: ties on a splint, or eats.</summary>
        public bool UseFromSlot(int index)
        {
            var s = Inventory[index];
            if (s == null || !s.item.splint) return EatFromSlot(index);
            if (!ctx.Vitals.ApplySplint()) return false;
            Inventory.TakeSlot(index, 1);
            return true;
        }

        /// <summary>Eat from a slot. Spoiled food always poisons.</summary>
        public bool EatFromSlot(int index)
        {
            var s = Inventory[index];
            if (s == null || !s.item.IsFood) return false;
            bool spoiled = IsSpoiled(s);
            var item = s.item;
            string shown = ItemKnowledge.Name(item);
            Inventory.TakeSlot(index, 1);
            ctx.Vitals.Eat(spoiled ? item.hungerRestore * 0.3f : item.hungerRestore, item.thirstRestore,
                spoiled ? 1f : item.poisonChance,
                spoiled ? 0f : item.healthChange * (item.treatsWounds || item.curesInfection ? ctx.Vitals.Model.HealScale : 1f));
            GameEvents.Message(spoiled ? Loc.Get("msg.spoiled") : Loc.Format("msg.eat", shown.ToLowerInvariant()));
            PlayerAudio.Play(PlayerAudio.Sfx.Eat);
            if (!spoiled) ctx.Vitals.UseHerb(item);
            if (!spoiled && item.poisonDelayHours > 0f) ctx.Vitals.PoisonLater(item);
            // you learn a mushroom by eating it (a deadly one only when its poison starts)
            else if (!spoiled && ItemKnowledge.Learn(item.id) && !string.IsNullOrEmpty(item.unknownName))
                GameEvents.Message(Loc.Format("msg.tasted", item.Title), MessageKind.Ambient);
            if (item.vision && !spoiled && TryGetComponent<PlayerVision>(out var vision)) vision.Begin();
            if (item.leftover != null && Random.value < item.leftoverChance) DropLeftover(item.leftover);
            return true;
        }

        /// <summary>Bones with scraps on them, dropped at your feet (#191).</summary>
        private void DropLeftover(ItemDefinition leftover)
        {
            Vector2 r = Random.insideUnitCircle * 0.3f;
            Vector3 pos = transform.position + transform.forward * 0.5f + new Vector3(r.x, 0.4f, r.y);
            var wi = WorldItem.Spawn(new ItemStack(leftover, 1, GameClock.TotalHours), pos, Random.rotation);
            if (wi != null) wi.gameObject.AddComponent<FoodScraps>();
        }

        /// <summary>Drops a slot's whole stack in front of the player.</summary>
        public void DropSlot(int index)
        {
            var s = Inventory[index];
            if (s == null) return;
            if (s.item.placedPrefab != null) { PlaceContainer(index); return; }
            var taken = Inventory.TakeSlot(index, s.count);
            Vector3 pos = transform.position + transform.forward * 0.8f + Vector3.up * 1.0f;
            if (taken.item.standsUpright)
            {
                // set down on its base, facing the player
                if (Physics.Raycast(pos, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point + Vector3.up * 0.01f;
                WorldItem.Spawn(taken, pos, Quaternion.Euler(0f, transform.eulerAngles.y + 180f, 0f)); // its front (local +Z) faces the player
                return;
            }
            WorldItem.Spawn(taken, pos, Random.rotation);
        }

        /// <summary>Sets a basket down in front of the player with everything in the slots it added.</summary>
        private void PlaceContainer(int index)
        {
            var item = Inventory[index].item;
            Vector3 pos = transform.position + transform.forward * 0.9f + Vector3.up;
            if (Physics.Raycast(pos, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
            var go = Instantiate(item.placedPrefab, pos, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            var box = go.GetComponent<IItemContainer>().Contents;
            // its own slots go with it (a basket carried in another basket's slot has none)
            if (Inventory.TryGetGroup(index, out int start, out int count))
                for (int k = 0; k < count && k < box.SlotCount; k++)
                    if (Inventory[start + k] != null) box.PutInSlot(k, Inventory.TakeSlot(start + k, Inventory[start + k].count));
            Inventory.TakeSlot(index, 1);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, pos);
            // online: the others get the basket with what is in it
            var s = new StructureSave { recipe = item.id, position = pos, yaw = transform.eulerAngles.y };
            for (int k = 0; k < box.SlotCount; k++)
                if (box[k] != null) s.contents.Add(new SlotSave { slot = k, stack = box[k].ToSave() });
            GameEvents.StructureBuilt(s);
        }

        private void DropBagOnDeath()
        {
            var stacks = new List<ItemStack>();
            for (int i = 0; i < Inventory.SlotCount; i++)
                if (Inventory[i] != null) stacks.Add(Inventory[i]);
            if (stacks.Count == 0) return;
            DroppedBag.Spawn(transform.position, stacks);
            Inventory.Clear();
        }
    }
}
