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

        private void Awake() => all.Add(this);
        private void OnDestroy() => all.Remove(this);

        public static DroppedBag Spawn(Vector3 pos, List<ItemStack> items)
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
            if (Physics.Raycast(pos + Vector3.up * 2f, Vector3.down, out var hit, 10f, ~LayerMask.GetMask("Player", "Water"), QueryTriggerInteraction.Ignore))
                go.transform.position = hit.point + Vector3.up * 0.12f;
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
            if (stacks.Count == 0) Destroy(gameObject);
            else GameEvents.Message(Loc.Get("msg.bagfull"), MessageKind.Denied);
        }
    }
}
