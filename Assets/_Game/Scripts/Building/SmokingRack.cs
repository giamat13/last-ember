using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.Building
{
    /// <summary>
    /// A frame of sticks set up by a campfire. Raw fish hung on it dries in the smoke of a lit fire close by
    /// and becomes smoked fish, which keeps for weeks instead of a day.
    /// </summary>
    public class SmokingRack : MonoBehaviour, IInteractable
    {
        [Tooltip("Where hung food dangles, one item per hook.")]
        [SerializeField] private Transform[] hooks;
        [Tooltip("Game hours in the smoke of a lit fire until hung food is smoked.")]
        [SerializeField] private float smokeHours = 3f;
        [Tooltip("A lit campfire this close (m) smokes the rack.")]
        [SerializeField] private float fireRadius = 2.8f;
        [SerializeField] private float checkSeconds = 2f;

        private class Slot
        {
            public ItemDefinition item;
            public float hours;
            public GameObject view;
        }

        private readonly List<Slot> slots = new List<Slot>();
        private float timer, pendingSeconds;
        private bool smoking;

        private static bool Smoked(ItemDefinition item) => item.smokedResult == null;

        private void Update()
        {
            pendingSeconds += Time.deltaTime;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = checkSeconds;
            smoking = FireNear();
            float hours = GameClock.ToGameHours(pendingSeconds);
            pendingSeconds = 0f;
            if (!smoking) return;
            foreach (var s in slots)
            {
                if (Smoked(s.item)) continue;
                s.hours += hours;
                if (s.hours < smokeHours) continue;
                s.item = s.item.smokedResult;
                ShowSlot(slots.IndexOf(s));
                if (PlayerContext.Local != null && Vector3.Distance(PlayerContext.Local.transform.position, transform.position) < 12f)
                    GameEvents.Message(Loc.Get("msg.smoked"), MessageKind.Ambient);
            }
        }

        private bool FireNear()
        {
            foreach (var e in PlacedStructures.All)
                if (e.Instance.TryGetComponent<Campfire>(out var fire) && fire.IsLit
                    && Vector3.Distance(fire.transform.position, transform.position) <= fireRadius)
                    return true;
            return false;
        }

        private bool AnyReady => slots.Exists(s => Smoked(s.item));

        private bool CanHang(ItemDefinition held) => held != null && held.smokedResult != null && slots.Count < hooks.Length;

        public string GetDisplayName(PlayerContext p)
        {
            if (slots.Count == 0) return "Smoking rack";
            return smoking ? "Smoking rack (in the smoke)" : "Smoking rack (no fire close by)";
        }

        public string GetActionLabel(PlayerContext p)
        {
            if (CanHang(p.HeldItem)) return Loc.Get("hud.hang");
            return AnyReady ? Loc.Get("hud.pickup") : null;
        }

        public float GetHoldSeconds(PlayerContext p) => 0f;

        public void Interact(PlayerContext p)
        {
            var held = p.HeldItem;
            if (CanHang(held))
            {
                if (!p.Bag.Inventory.Remove(held, 1)) return;
                Add(held, 0f);
                PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position);
                GameEvents.Message(Loc.Get("msg.hung"));
                return;
            }
            for (int i = slots.Count - 1; i >= 0; i--)
            {
                if (!Smoked(slots[i].item) || p.Bag.Give(slots[i].item, 1) != 1) continue;
                if (slots[i].view != null) Destroy(slots[i].view);
                slots.RemoveAt(i);
            }
            for (int i = 0; i < slots.Count; i++) ShowSlot(i);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position);
        }

        private void Add(ItemDefinition item, float hours)
        {
            slots.Add(new Slot { item = item, hours = hours });
            ShowSlot(slots.Count - 1);
        }

        /// <summary>Shows the item's look (meshes only) dangling head down from its hook.</summary>
        private void ShowSlot(int i)
        {
            var s = slots[i];
            if (s.view != null) Destroy(s.view);
            s.view = new GameObject(s.item.id);
            s.view.transform.SetParent(hooks[i], false);
            s.view.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            if (s.item.worldPrefab == null) return;
            var root = s.item.worldPrefab.transform;
            foreach (var mf in s.item.worldPrefab.GetComponentsInChildren<MeshFilter>())
            {
                var part = new GameObject(mf.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(s.view.transform, false);
                part.transform.localPosition = root.InverseTransformPoint(mf.transform.position);
                part.transform.localRotation = Quaternion.Inverse(root.rotation) * mf.transform.rotation;
                part.transform.localScale = mf.transform.lossyScale;
                part.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                part.GetComponent<MeshRenderer>().sharedMaterials = mf.GetComponent<MeshRenderer>().sharedMaterials;
            }
            // tie the tail end to the hook: the top of the item meets the bar
            var renderers = s.view.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            s.view.transform.position += Vector3.down * (bounds.max.y - hooks[i].position.y);
        }

        public void Capture(StructureSave s)
        {
            s.hung.Clear(); s.hungHours.Clear();
            foreach (var slot in slots) { s.hung.Add(slot.item.id); s.hungHours.Add(slot.hours); }
        }

        public void Restore(StructureSave s, ItemDatabase database)
        {
            if (s.hung == null) return;
            for (int i = 0; i < s.hung.Count && slots.Count < hooks.Length; i++)
            {
                var item = database.Get(s.hung[i]);
                if (item != null) Add(item, s.hungHours != null && i < s.hungHours.Count ? s.hungHours[i] : 0f);
            }
        }
    }
}
