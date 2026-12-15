using System.Collections.Generic;
using LastEmber.Core;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>
    /// Tall grass that someone walked through lies flattened the way they went, and slowly stands up again (#97): a
    /// fresh, short-lived hint of passing, not a path. Unlike the worn earth of a much-walked camp path (#190) it leaves
    /// no mark on the ground and is gone within hours. Each machine bends what it sees walk (SnowTracks drives it), so
    /// nothing is sent or saved.
    /// </summary>
    public class TroddenGrass : MonoBehaviour
    {
        [Tooltip("How far (m) from a walker's middle grass is pushed down.")]
        [SerializeField] private float reach = 0.45f;
        [Tooltip("Degrees a fresh trodden clump leans over, and how low it is pressed (share of its height).")]
        [SerializeField] private float leanDegrees = 62f;
        [SerializeField] private float pressedHeight = 0.55f;
        [Tooltip("Game hours a trodden clump takes to stand up again.")]
        [SerializeField] private float recoverHours = 6f;
        [Tooltip("Trodden clumps kept at once, at full particle quality.")]
        [SerializeField] private int maxClumps = 200;

        private struct Clump { public Transform t; public Quaternion rot; public Vector3 scale, axis; public float bend; }

        private readonly List<Clump> clumps = new List<Clump>();
        private readonly Dictionary<Transform, int> index = new Dictionary<Transform, int>();
        private readonly Collider[] hits = new Collider[16];
        private double lastHours = double.NaN;

        /// <summary>A walker took a stride here, heading this way: flatten the soft plants underfoot.</summary>
        public void Step(Vector3 at, Vector3 heading, float scale)
        {
            int n = Physics.OverlapSphereNonAlloc(at + Vector3.up * 0.3f, reach * Mathf.Max(0.5f, scale), hits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var hv = hits[i].GetComponentInParent<Harvestable>();
                if (hv == null || !hv.trodden || hv.fruitVisual == null || !hv.fruitVisual.activeInHierarchy) continue;
                Bend(hv.fruitVisual.transform, Vector3.Cross(Vector3.up, heading));
            }
        }

        private void Bend(Transform t, Vector3 axis)
        {
            if (index.TryGetValue(t, out int i))
            {
                var c = clumps[i];
                c.bend = 1f; c.axis = axis; // trodden again: fresh, bent the newest way
                clumps[i] = c;
                Show(c);
                return;
            }
            var q = QualityManager.Instance;
            float amount = q != null && q.HasProfiles ? q.Profile.particleAmount : 1f;
            if (clumps.Count >= Mathf.Max(20, Mathf.RoundToInt(maxClumps * amount))) Remove(0, true);
            var fresh = new Clump { t = t, rot = t.localRotation, scale = t.localScale, axis = axis, bend = 1f };
            index[t] = clumps.Count;
            clumps.Add(fresh);
            Show(fresh);
        }

        private void Update()
        {
            double now = GameClock.TotalHours;
            float hours = double.IsNaN(lastHours) ? 0f : Mathf.Max(0f, (float)(now - lastHours));
            lastHours = now;
            if (hours <= 0f || clumps.Count == 0) return;
            float heal = hours / Mathf.Max(0.01f, recoverHours);
            for (int i = clumps.Count - 1; i >= 0; i--)
            {
                var c = clumps[i];
                if (c.t == null) { Remove(i, false); continue; } // its chunk was unloaded
                c.bend -= heal;
                if (c.bend <= 0f) { Remove(i, true); continue; }
                clumps[i] = c;
                Show(c);
            }
        }

        private void Show(Clump c)
        {
            // the world-space axis turned into the clump's parent space, so it leans the way the walker went
            Vector3 axis = c.t.parent != null ? c.t.parent.InverseTransformDirection(c.axis) : c.axis;
            c.t.localRotation = Quaternion.AngleAxis(leanDegrees * c.bend, axis) * c.rot;
            c.t.localScale = new Vector3(c.scale.x, c.scale.y * Mathf.Lerp(1f, pressedHeight, c.bend), c.scale.z);
        }

        private void Remove(int i, bool standUp)
        {
            var c = clumps[i];
            if (standUp && c.t != null) { c.t.localRotation = c.rot; c.t.localScale = c.scale; }
            if (c.t != null) index.Remove(c.t);
            int last = clumps.Count - 1;
            if (i != last)
            {
                clumps[i] = clumps[last];
                if (clumps[i].t != null) index[clumps[i].t] = i;
            }
            clumps.RemoveAt(last);
            CleanIndex();
        }

        // drop keys of destroyed clumps (Unity null), which the swap above cannot reach
        private void CleanIndex()
        {
            if (index.Count <= clumps.Count) return;
            index.Clear();
            for (int i = 0; i < clumps.Count; i++) if (clumps[i].t != null) index[clumps[i].t] = i;
        }
    }
}
