using System.Collections.Generic;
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
        [Tooltip("Inner radius and height of the rim (m), for heaping what is in it.")]
        [SerializeField] private float rimRadius = 0.17f;
        [SerializeField] private float rimHeight = 0.24f;

        public Inventory Contents { get; private set; }

        protected virtual int Slots => item.extraSlots;
        protected virtual string Kind => item.id;

        // registered here, not by BuildMode: a basket is set down from the bag, not built
        protected virtual void Setup() => PlacedStructures.Register(gameObject, item.id);

        private void Awake()
        {
            Contents = new Inventory(Slots, float.MaxValue);
            Setup();
            Contents.Changed += ShowContents;
            Contents.Changed += () => dirty = !PlacedStructures.ApplyingRemote;
        }

        private bool dirty;

        // Online: what is in it now, to the other players (once per frame however many slots changed).
        private void LateUpdate()
        {
            if (!dirty) return;
            dirty = false;
            var s = new StructureSave { recipe = Kind, position = transform.position };
            Capture(s);
            GameEvents.StructureChanged(s);
        }

        /// <summary>Another player changed what is in it.</summary>
        public void SetFrom(StructureSave s, ItemDatabase database)
        {
            for (int i = 0; i < Contents.SlotCount; i++)
                if (Contents[i] != null) Contents.TakeSlot(i, Contents[i].count);
            Restore(s, database);
        }

        private readonly List<GameObject> views = new List<GameObject>();

        /// <summary>One look per stack, heaped in the basket; long things stand leaning out of it.</summary>
        protected virtual void ShowContents()
        {
            foreach (var v in views) Destroy(v);
            views.Clear();
            float floor = rimHeight * 0.12f;
            for (int i = 0; i < Contents.SlotCount; i++)
            {
                var s = Contents[i];
                if (s == null) continue;
                var view = ItemLook.Create(s.item, transform);
                float yaw = i * 137f;
                bool tall = ItemLook.TryBounds(view, out var b) && Mathf.Max(b.size.x, b.size.z) > rimRadius * 1.6f;
                // models lie along Z: stand long ones up, leaning a little
                view.transform.localRotation = tall ? Quaternion.Euler(-75f, yaw, 0f) : Quaternion.Euler(0f, yaw, 0f);
                float r = tall ? rimRadius * 0.35f : rimRadius * 0.4f * (i % 3) / 2f;
                view.transform.localPosition = Quaternion.Euler(0f, yaw, 0f) * new Vector3(r, 0f, 0f);
                if (ItemLook.TryBounds(view, out b)) view.transform.position += Vector3.up * (transform.position.y + floor - b.min.y);
                floor += tall ? 0f : Mathf.Min(b.size.y, rimHeight * 0.25f) * 0.6f;
                views.Add(view);
            }
        }

        private int Count()
        {
            int n = 0;
            foreach (var s in Contents.Slots) if (s != null) n += s.count;
            return n;
        }

        public virtual string GetDisplayName(PlayerContext p)
        {
            int n = Count();
            return n == 0 ? ItemKnowledge.Name(item) : $"{ItemKnowledge.Name(item)} ({n})";
        }

        public virtual string GetActionLabel(PlayerContext p) => Loc.Get("hud.pickup");

        public float GetHoldSeconds(PlayerContext p) => 0f;

        public virtual void Interact(PlayerContext p)
        {
            var bag = p.Bag.Inventory;
            // it goes in a bag slot, so it brings its own slots for what is in it
            int free = -1;
            for (int i = 0; i < bag.BaseSlots && free < 0; i++) if (bag[i] == null) free = i;
            if (free < 0) { GameEvents.Message(Loc.Get("msg.bagfull"), MessageKind.Denied); return; }
            bag.PutInSlot(free, new ItemStack(item, 1, GameClock.TotalHours));
            // Weight is not checked: you carry what you picked up, even when it slows you down.
            if (bag.TryGetGroup(free, out int start, out int count))
                for (int k = 0; k < Contents.SlotCount; k++)
                {
                    var s = Contents[k];
                    if (s == null) continue;
                    if (k < count) bag.PutInSlot(start + k, s);
                    else WorldItem.Spawn(s, transform.position + Vector3.up * 0.5f, Random.rotation);
                }
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position);
            GameEvents.StructureRemoved(item.id, transform.position);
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
