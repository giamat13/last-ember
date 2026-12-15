using System.Collections.Generic;
using UnityEngine;
using LastEmber.Crafting;

namespace LastEmber.Player
{
    /// <summary>
    /// While a recipe is being made, puts its pieces in the hands (#164): the work piece in the left, the tool or
    /// the material being worked in with the right. Pieces come and go, slide into place, grow or get used up and
    /// lose their rough shape as the work goes on, so the item is seen being made. The held item is hidden meanwhile.
    /// </summary>
    public class CraftVisual : MonoBehaviour
    {
        [SerializeField] private Transform rightAnchor;
        [SerializeField] private Transform leftAnchor;

        private class Live
        {
            public CraftPiece piece;
            public GameObject go;
            public Vector3 place;
            public readonly List<MeshReveal> reveals = new List<MeshReveal>();
            public readonly List<SkinnedMeshRenderer> carved = new List<SkinnedMeshRenderer>();
        }

        private CraftingSystem crafting;
        private RecipeDefinition shown;
        private readonly List<Live> live = new List<Live>();
        private readonly List<Renderer> hidden = new List<Renderer>();

        /// <summary>The left hand, where the work piece is and the chips fly from.</summary>
        public Transform WorkPoint => leftAnchor;
        /// <summary>The right hand's grip point (tongs, herbs and twig when brewing tea).</summary>
        public Transform RightPoint => rightAnchor;

        private void Awake() => crafting = GetComponentInParent<PlayerContext>().GetComponent<CraftingSystem>();

        private void OnDisable() => Clear();

        private void LateUpdate()
        {
            var recipe = crafting != null ? crafting.Current : null;
            if (recipe != shown)
            {
                Clear();
                shown = recipe;
                if (recipe != null) Spawn(recipe);
            }
            if (live.Count == 0) return;
            float k = crafting.Progress01;
            foreach (var l in live) Pose(l, k);
        }

        private void Spawn(RecipeDefinition recipe)
        {
            foreach (var p in recipe.pieces)
            {
                if (p.model == null) continue;
                var anchor = p.hand == CraftHand.Left ? leftAnchor : rightAnchor;
                var go = Instantiate(p.model, anchor);
                go.name = "Craft_" + p.model.name + (string.IsNullOrEmpty(p.part) ? "" : "_" + p.part);
                Strip(go);
                go.transform.localRotation = Quaternion.Euler(p.euler);
                go.transform.localScale = Vector3.one * p.scale;
                go.transform.localPosition = Vector3.zero;
                // centre the whole model (not just the part) in the hand, so the parts of one model stay together
                var place = p.position;
                if (HeldItemPose.TryLocalBounds(go.transform, anchor, out var b)) place -= b.center;
                if (!string.IsNullOrEmpty(p.part))
                    foreach (Transform child in go.transform) child.gameObject.SetActive(child.name == p.part);
                var l = new Live { piece = p, go = go, place = place };
                if (p.reveal)
                {
                    var axis = go.transform.TransformDirection(p.revealAxis);
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) l.reveals.Add(new MeshReveal(mf, axis));
                }
                if (p.carve) l.carved.AddRange(go.GetComponentsInChildren<SkinnedMeshRenderer>());
                SetLayer(go, anchor.gameObject.layer);
                go.SetActive(false);
                live.Add(l);
            }
            if (live.Count == 0) return;
            // the held item makes way for the work (its light, if a torch, stays on)
            foreach (var r in rightAnchor.GetComponentsInChildren<Renderer>())
                if (r.enabled && !IsOurs(r.transform)) { r.enabled = false; hidden.Add(r); }
        }

        private void Pose(Live l, float progress)
        {
            float t = l.piece.Local(progress);
            bool on = t >= 0f;
            if (l.go.activeSelf != on) l.go.SetActive(on);
            if (!on) return;
            l.go.transform.localPosition = l.place + l.piece.comeFrom * l.piece.Away(t);
            if (l.reveals.Count > 0)
            {
                float share = l.piece.Revealed(t);
                foreach (var r in l.reveals) r.Show(share);
            }
            foreach (var s in l.carved)
                for (int i = 0; i < s.sharedMesh.blendShapeCount; i++) s.SetBlendShapeWeight(i, 100f * (1f - t));
        }

        private bool IsOurs(Transform t)
        {
            foreach (var l in live) if (t.IsChildOf(l.go.transform)) return true;
            return false;
        }

        private void Clear()
        {
            foreach (var l in live)
            {
                foreach (var r in l.reveals) r.Dispose();
                if (l.go != null) Destroy(l.go);
            }
            live.Clear();
            foreach (var r in hidden) if (r != null) r.enabled = true;
            hidden.Clear();
            shown = null;
        }

        /// <summary>Only the look of a world model: no colliders, physics, pickup, light or flames.</summary>
        public static void Strip(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);
            foreach (var light in go.GetComponentsInChildren<Light>(true)) light.enabled = false;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public static void SetLayer(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetLayer(t.gameObject, layer);
        }
    }
}
