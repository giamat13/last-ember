using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;

namespace LastEmber.Building
{
    /// <summary>
    /// A basket set down on the ground. What is in it weighs nothing on the player until it is picked up again,
    /// with everything inside going back into the slots the basket adds to the bag.
    /// </summary>
    public class Basket : MonoBehaviour, IInteractable, IItemContainer
    {
        [SerializeField] private ItemDefinition item;

        public Inventory Contents { get; private set; }

        private void Awake()
        {
            Contents = new Inventory(item.extraSlots, float.MaxValue);
            // registered here, not by BuildMode: a basket is set down from the bag, not built
            PlacedStructures.Register(gameObject, item.id);
        }

        private int Count()
        {
            int n = 0;
            foreach (var s in Contents.Slots) if (s != null) n += s.count;
            return n;
        }

        public string GetDisplayName(PlayerContext p)
        {
            int n = Count();
            return n == 0 ? item.displayName : $"{item.displayName} ({n})";
        }

        public string GetActionLabel(PlayerContext p) => Loc.Get("hud.pickup");

        public float GetHoldSeconds(PlayerContext p) => 0f;

        public void Interact(PlayerContext p)
        {
            if (p.Bag.Give(item, 1) != 1) return;
            var bag = p.Bag.Inventory;
            // Weight is not checked: you carry what you picked up, even when it slows you down.
            foreach (var s in Contents.Slots)
            {
                if (s == null) continue;
                int free = -1;
                for (int i = 0; i < bag.SlotCount && free < 0; i++) if (bag[i] == null) free = i;
                if (free >= 0) bag.PutInSlot(free, s);
                else WorldItem.Spawn(s, transform.position + Vector3.up * 0.5f, Random.rotation);
            }
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position);
            Destroy(gameObject);
        }

        public void Capture(StructureSave s)
        {
            s.contents.Clear();
            for (int i = 0; i < Contents.SlotCount; i++)
                if (Contents[i] != null) s.contents.Add(new SlotSave { slot = i, stack = Contents[i].ToSave() });
        }

        public void Restore(StructureSave s, ItemDatabase database)
        {
            if (s.contents == null) return;
            foreach (var slot in s.contents)
                if (slot.slot >= 0 && slot.slot < Contents.SlotCount) Contents.PutInSlot(slot.slot, slot.stack.ToStack(database));
        }
    }
}
