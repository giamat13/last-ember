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
        }

        private void OnEnable() => GameEvents.OnPlayerDied += DropBagOnDeath;
        private void OnDisable() => GameEvents.OnPlayerDied -= DropBagOnDeath;

        /// <summary>Tries to add items; shows a message when it doesn't fit. Returns how many were added.</summary>
        public int Give(ItemDefinition item, int count)
        {
            int added = Inventory.Add(item, count, GameClock.TotalHours);
            if (added > 0) GameEvents.ItemCollected(item.id);
            if (added < count)
            {
                bool weight = Inventory.TotalWeight + item.weightKg > Inventory.MaxWeightKg;
                GameEvents.Message(Loc.Get(weight ? "msg.tooheavy" : "msg.bagfull"), MessageKind.Denied);
            }
            return added;
        }

        public bool IsSpoiled(ItemStack s) => s != null && s.IsSpoiled(GameClock.TotalHours);

        /// <summary>Eat from a slot. Spoiled food always poisons.</summary>
        public bool EatFromSlot(int index)
        {
            var s = Inventory[index];
            if (s == null || !s.item.IsFood) return false;
            bool spoiled = IsSpoiled(s);
            var item = s.item;
            Inventory.TakeSlot(index, 1);
            ctx.Vitals.Eat(spoiled ? item.hungerRestore * 0.3f : item.hungerRestore, item.thirstRestore,
                spoiled ? 1f : item.poisonChance, spoiled ? 0f : item.healthChange);
            GameEvents.Message(spoiled ? Loc.Get("msg.spoiled") : Loc.Format("msg.eat", item.displayName.ToLowerInvariant()));
            PlayerAudio.Play(PlayerAudio.Sfx.Eat);
            return true;
        }

        /// <summary>Drops a slot's whole stack in front of the player.</summary>
        public void DropSlot(int index)
        {
            var s = Inventory[index];
            if (s == null) return;
            var taken = Inventory.TakeSlot(index, s.count);
            Vector3 pos = transform.position + transform.forward * 0.8f + Vector3.up * 1.0f;
            WorldItem.Spawn(taken, pos, Random.rotation);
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
