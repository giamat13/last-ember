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
        [Tooltip("Torch: game minutes burnt, and whether it burns where it lies.")]
        public float burnedMinutes;
        public CupState cup = new CupState(); // a cup on the ground: empty (it spilt), but a wet clay cup keeps its drying
        public bool lit;
        public int year; // Christmas figurine: real year it was given
        [HideInInspector] public bool stuckInGround;
        [HideInInspector] public float secondsInFire;
        [HideInInspector] public GameObject thrownBy; // it flew here from this one's hand
        [HideInInspector] public string netId;
        [HideInInspector] public Vector2Int worldChunk; // a stone/stick the world made: its chunk and id there
        [HideInInspector] public int worldId = -1; // the same item on every player's computer

        /// <summary>Set while spawning items that came from a save or another player (not announced again).</summary>
        public static bool Quiet { get; set; }

        private static readonly List<WorldItem> dropped = new List<WorldItem>();
        /// <summary>Things put into the world while playing (the ones a save has to remember).</summary>
        public static IReadOnlyList<WorldItem> Dropped => dropped;

        private void OnDestroy() => dropped.Remove(this);

        private const float RotCheckSeconds = 5f;

        /// <summary>Food left lying long after it spoiled is gone (so fallen fruit does not pile up for ever).</summary>
        private void RotAway()
        {
            if (collectedAtHour < 0 || GameClock.TotalHours - collectedAtHour < item.spoilDays * 24.0 * 2.0) return;
            GameEvents.ItemTaken(netId, 0);
            Destroy(gameObject);
        }

        /// <summary>Another player took some of this item (count left; 0 = all of it).</summary>
        public static void ApplyTaken(string id, int left)
        {
            if (string.IsNullOrEmpty(id)) return;
            foreach (var w in dropped)
                if (w != null && w.netId == id)
                {
                    w.count = left;
                    if (left <= 0) Destroy(w.gameObject);
                    return;
                }
        }

        public string GetDisplayName(PlayerContext p) =>
            year > 0 ? $"{ItemKnowledge.Name(item)} {year}" : count > 1 ? $"{ItemKnowledge.Name(item)} x{count}" : ItemKnowledge.Name(item);
        public string GetActionLabel(PlayerContext p) => Loc.Get("hud.pickup");
        public float GetHoldSeconds(PlayerContext p) => 0f;

        public void Interact(PlayerContext p)
        {
            var inv = p.Bag.Inventory;
            int added = p.Bag.Give(item, count);
            if (added <= 0) return;
            if (item.burnMinutes > 0f && (burnedMinutes > 0f || lit))
            {
                // the torch we just added: a fresh one, given this one's burn
                for (int i = inv.SlotCount - 1; i >= 0; i--)
                    if (inv[i] != null && inv[i].item == item && inv[i].burnedMinutes <= 0f && !inv[i].lit)
                    { inv[i].burnedMinutes = burnedMinutes; inv[i].lit = lit; break; }
            }
            if (item.driesInto != null && cup.dryMinutes > 0f)
                for (int i = inv.SlotCount - 1; i >= 0; i--)
                    if (inv[i] != null && inv[i].item == item && inv[i].cup.dryMinutes <= 0f) { inv[i].cup = cup.Clone(); break; }
            if (year > 0)
                for (int i = inv.SlotCount - 1; i >= 0; i--)
                    if (inv[i] != null && inv[i].item == item && inv[i].year == 0) { inv[i].year = year; break; }
            if (durabilityLeft > 0 && item.durability > 0)
            {
                // Restore the durability on the stack we just added to.
                for (int i = 0; i < inv.SlotCount; i++)
                    if (inv[i] != null && inv[i].item == item && inv[i].count == 1) { inv[i].durabilityLeft = durabilityLeft; break; }
            }
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position, 0.5f);
            Took(added);
        }

        /// <summary>One of your people picks it up. False when it does not fit.</summary>
        public bool TakeInto(Inventory bag)
        {
            var s = new ItemStack(item, count, collectedAtHour >= 0 ? collectedAtHour : GameClock.TotalHours) { burnedMinutes = burnedMinutes, year = year, cup = cup.Clone() };
            if (durabilityLeft > 0) s.durabilityLeft = durabilityLeft;
            int added = bag.AddStack(s);
            if (added <= 0) return false;
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position, 0.5f);
            Took(added);
            return true;
        }

        private void Took(int added)
        {
            count -= added;
            GameEvents.ItemTaken(netId, count);
            if (count <= 0 && worldId >= 0)
                GameEvents.WorldChanged(new WorldChange { kind = "take", chunkX = worldChunk.x, chunkY = worldChunk.y, id = worldId });
            if (count <= 0) Destroy(gameObject);
        }

        /// <summary>Arrows stuck in a trunk that is gone fall down.</summary>
        public static void LoosenAround(Vector3 trunk, float radius)
        {
            foreach (var w in dropped)
            {
                if (w == null || !w.stuckInGround || w.transform.position.y < trunk.y + 0.4f) continue;
                if (Vector3.ProjectOnPlane(w.transform.position - trunk, Vector3.up).sqrMagnitude > radius * radius) continue;
                w.stuckInGround = false;
                if (w.TryGetComponent<Rigidbody>(out var body)) body.isKinematic = false;
            }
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
            wi.burnedMinutes = stack.burnedMinutes;
            wi.lit = stack.lit;
            wi.year = stack.year;
            if (go.TryGetComponent<YearPlaque>(out var plaque)) plaque.Show(stack.year);
            wi.cup = new CupState { dryMinutes = stack.cup.dryMinutes }; // dropped: whatever was in it spills
            if (go.GetComponent<Rigidbody>() == null)
            {
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = Mathf.Max(0.1f, stack.item.weightKg);
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }
            dropped.Add(wi);
            if (stack.item.spoilDays > 0f) wi.InvokeRepeating(nameof(RotAway), RotCheckSeconds, RotCheckSeconds);
            wi.netId = System.Guid.NewGuid().ToString("N");
            if (!Quiet) GameEvents.ItemDropped(new DroppedItemSave { stack = stack.ToSave(), position = pos, rotation = rot, id = wi.netId });
            return wi;
        }
    }
}
