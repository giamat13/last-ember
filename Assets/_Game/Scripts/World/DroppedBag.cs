using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>Everything you carried, left where you died. Walk back and take it with E.</summary>
    public class DroppedBag : MonoBehaviour, IInteractable
    {
        private readonly List<ItemStack> stacks = new List<ItemStack>();

        private static readonly List<DroppedBag> all = new List<DroppedBag>();
        public static IReadOnlyList<DroppedBag> All => all;
        public IReadOnlyList<ItemStack> Stacks => stacks;

        /// <summary>The same bag on every player's computer.</summary>
        public string NetId { get; private set; } = System.Guid.NewGuid().ToString("N");

        private void Awake() => all.Add(this);

        private BagSave ToSave()
        {
            var s = new BagSave { position = transform.position, id = NetId };
            foreach (var stack in stacks) s.stacks.Add(stack.ToSave());
            return s;
        }

        /// <summary>Another player's bag appeared, or someone took from it (empty = gone).</summary>
        public static void ApplyRemote(BagSave s, ItemDatabase database)
        {
            DroppedBag bag = null;
            foreach (var b in all) if (b != null && b.NetId == s.id) bag = b;
            var items = new List<ItemStack>();
            foreach (var saved in s.stacks) { var st = saved.ToStack(database); if (st != null) items.Add(st); }
            if (bag == null)
            {
                if (items.Count > 0) Spawn(s.position, items, s.id, false);
                return;
            }
            if (items.Count == 0) { Destroy(bag.gameObject); return; }
            bag.stacks.Clear();
            bag.stacks.AddRange(items);
        }
        private void OnDestroy() => all.Remove(this);

        public static DroppedBag Spawn(Vector3 pos, List<ItemStack> items, string id = null, bool share = true)
        {
            var go = new GameObject("DroppedBag");
            go.transform.position = pos + Vector3.up * 0.2f;
            var vis = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            vis.transform.SetParent(go.transform, false);
            vis.transform.localScale = new Vector3(0.5f, 0.3f, 0.45f);
            var r = vis.GetComponent<Renderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color(0.36f, 0.26f, 0.17f));
            mat.SetFloat("_Smoothness", 0.15f);
            r.sharedMaterial = mat;
            var bag = go.AddComponent<DroppedBag>();
            bag.stacks.AddRange(items);
            if (!string.IsNullOrEmpty(id)) bag.NetId = id;
            if (Physics.Raycast(pos + Vector3.up * 2f, Vector3.down, out var hit, 10f, ~LayerMask.GetMask("Player", "Water"), QueryTriggerInteraction.Ignore))
                go.transform.position = hit.point + Vector3.up * 0.12f;
            if (share) GameEvents.BagChanged(bag.ToSave());
            return bag;
        }

        public string GetDisplayName(PlayerContext p) => "Your things";
        public string GetActionLabel(PlayerContext p) => Loc.Get("hud.pickup");
        public float GetHoldSeconds(PlayerContext p) => 0.5f;

        public void Interact(PlayerContext p)
        {
            for (int i = stacks.Count - 1; i >= 0; i--)
            {
                var s = stacks[i];
                int added = p.Bag.Inventory.Add(s.item, s.count, s.collectedAtHour);
                s.count -= added;
                if (s.count <= 0) stacks.RemoveAt(i);
            }
            PlayerAudio.Play(PlayerAudio.Sfx.Pickup);
            GameEvents.BagChanged(ToSave());
            if (stacks.Count == 0) Destroy(gameObject);
            else GameEvents.Message(Loc.Get("msg.bagfull"), MessageKind.Denied);
        }
    }
}
