using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>An item lying in the world that can be picked up with E (sticks, stones, a dropped spear...).</summary>
    public class WorldItem : MonoBehaviour, IInteractable
    {
        public ItemDefinition item;
        public int count = 1;
        [Tooltip("Durability left for tools (0 = full).")]
        public int durabilityLeft;
        public double collectedAtHour = -1;
        [HideInInspector] public bool stuckInGround;

        private static readonly List<WorldItem> dropped = new List<WorldItem>();
        /// <summary>Things put into the world while playing (the ones a save has to remember).</summary>
        public static IReadOnlyList<WorldItem> Dropped => dropped;

        private void OnDestroy() => dropped.Remove(this);

        public string GetDisplayName(PlayerContext p) =>
            count > 1 ? $"{item.displayName} x{count}" : item.displayName;
        public string GetActionLabel(PlayerContext p) => Loc.Get("hud.pickup");
        public float GetHoldSeconds(PlayerContext p) => 0f;

        public void Interact(PlayerContext p)
        {
            var inv = p.Bag.Inventory;
            int added = p.Bag.Give(item, count);
            if (added <= 0) return;
            if (durabilityLeft > 0 && item.durability > 0)
            {
                // Restore the durability on the stack we just added to.
                for (int i = 0; i < inv.SlotCount; i++)
                    if (inv[i] != null && inv[i].item == item && inv[i].count == 1) { inv[i].durabilityLeft = durabilityLeft; break; }
            }
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position, 0.5f);
            count -= added;
            if (count <= 0) Destroy(gameObject);
        }

        /// <summary>Spawns a stack as a physical pickup.</summary>
        public static WorldItem Spawn(ItemStack stack, Vector3 pos, Quaternion rot)
        {
            if (stack == null || stack.item == null || stack.item.worldPrefab == null) return null;
            var go = Instantiate(stack.item.worldPrefab, pos, rot);
            var wi = go.GetComponent<WorldItem>();
            if (wi == null) wi = go.AddComponent<WorldItem>();
            wi.item = stack.item; wi.count = stack.count;
            wi.durabilityLeft = stack.durabilityLeft;
            wi.collectedAtHour = stack.collectedAtHour;
            if (go.GetComponent<Rigidbody>() == null)
            {
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = Mathf.Max(0.1f, stack.item.weightKg);
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }
            dropped.Add(wi);
            return wi;
        }
    }
}
