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

        // ---------- what you see: the hide pack and the things that tumbled out of it ----------

        private const int MostThingsShown = 12; // the rest stay inside the pack
        private readonly Dictionary<ItemStack, GameObject> things = new Dictionary<ItemStack, GameObject>();
        private static Material hide, cord;

        private static Material Skin(Color color)
        {
            var mat = new Material(Shader.Find("Last Ember/Thing"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.15f);
            return mat;
        }

        private void ShowPack()
        {
            var model = Resources.Load<GameObject>("SM_DroppedPack");
            if (model == null) return;
            var pack = Instantiate(model, transform.position + Vector3.up * 0.25f, model.transform.rotation, transform);
            if (hide == null) hide = Skin(new Color(0.36f, 0.24f, 0.13f));
            if (cord == null) cord = Skin(new Color(0.55f, 0.44f, 0.26f));
            foreach (var r in pack.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mats[i] != null && mats[i].name.Contains("Cord") ? cord : hide;
                r.sharedMaterials = mats;
            }
            var box = new GameObject("PackBody");
            box.transform.SetPositionAndRotation(pack.transform.position, Quaternion.identity);
            box.transform.SetParent(transform, true);
            var col = box.AddComponent<BoxCollider>();
            col.center = new Vector3(0.03f, 0.16f, 0f);
            col.size = new Vector3(0.48f, 0.32f, 0.44f);
            pack.transform.SetParent(box.transform, true);
            Fall(box, 3f);
        }

        /// <summary>A model for each stack still in the pack; those taken disappear.</summary>
        private void ShowThings()
        {
            foreach (var gone in new List<ItemStack>(things.Keys))
                if (!stacks.Contains(gone)) { Destroy(things[gone]); things.Remove(gone); }
            foreach (var stack in stacks)
            {
                if (things.Count >= MostThingsShown) break;
                if (things.ContainsKey(stack) || stack.item.worldPrefab == null) continue;
                var side = Random.insideUnitCircle.normalized * Random.Range(0.35f, 0.7f);
                var thing = Instantiate(stack.item.worldPrefab, transform.position + new Vector3(side.x, Random.Range(0.4f, 0.8f), side.y), Random.rotation, transform);
                foreach (var w in thing.GetComponentsInChildren<WorldItem>()) Destroy(w); // picked up with the pack, not alone
                Fall(thing, Mathf.Max(0.1f, stack.item.weightKg));
                things[stack] = thing;
            }
        }

        private static void Fall(GameObject go, float mass)
        {
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.6f;
            rb.angularDamping = 2.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            if (WorldStreamer.Instance != null) go.AddComponent<SettleOnGround>().Hold(rb); // loaded before its ground is built
        }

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
            bag.ShowThings();
        }
        private void OnDestroy() => all.Remove(this);

        public static DroppedBag Spawn(Vector3 pos, List<ItemStack> items, string id = null, bool share = true)
        {
            var go = new GameObject("DroppedBag");
            go.transform.position = pos + Vector3.up * 0.2f;
            var bag = go.AddComponent<DroppedBag>();
            bag.stacks.AddRange(items);
            if (!string.IsNullOrEmpty(id)) bag.NetId = id;
            if (Physics.Raycast(pos + Vector3.up * 2f, Vector3.down, out var hit, 10f, ~LayerMask.GetMask("Player", "Water"), QueryTriggerInteraction.Ignore))
                go.transform.position = hit.point + Vector3.up * 0.02f;
            bag.ShowPack();
            bag.ShowThings();
            if (share) GameEvents.BagChanged(bag.ToSave());
            return bag;
        }

        public string GetDisplayName(PlayerContext p) => Loc.Get("name.dropped");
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
            ShowThings();
            GameEvents.BagChanged(ToSave());
            if (stacks.Count == 0) Destroy(gameObject);
            else GameEvents.Message(Loc.Get("msg.bagfull"), MessageKind.Denied);
        }
    }
}
