using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>
    /// A drop of blood a wounded animal leaves on the ground: follow them to find it. It soaks in after a few
    /// minutes (longer for a sharp-eyed hunter). Drops are pooled and not saved.
    /// </summary>
    public class BloodDrop : MonoBehaviour
    {
        [Tooltip("Real seconds before it is gone, for a hunter with no Perception.")]
        [SerializeField] private float lifeSeconds = 180f;
        [Tooltip("Extra life at full Perception (0.5 = +50%).")]
        [SerializeField] private float perceptionBonus = 0.75f;
        [SerializeField] private int maxDrops = 80;
        [SerializeField] private Vector2 sizeRange = new Vector2(0.6f, 1.3f);

        private static readonly List<BloodDrop> live = new List<BloodDrop>();
        private static readonly Stack<BloodDrop> pool = new Stack<BloodDrop>();
        private static int groundMask;
        private static int GroundMask => groundMask != 0 ? groundMask : groundMask = ~LayerMask.GetMask("Animal", "Player", "FirstPerson", "Water");
        private float goneAt;
        private Vector3 baseScale;

        /// <summary>Puts a drop on the ground under <paramref name="near"/>; the oldest is reused when there are too many.</summary>
        public static void Place(BloodDrop prefab, Vector3 near, float perception01)
        {
            if (!Physics.Raycast(near + Vector3.up * 1.5f + Random.insideUnitSphere * 0.3f, Vector3.down, out var hit, 4f,
                    GroundMask, QueryTriggerInteraction.Ignore)) return;
            BloodDrop d = null;
            if (live.Count >= prefab.maxDrops) { d = live[0]; live.RemoveAt(0); }
            while (d == null && pool.Count > 0) d = pool.Pop(); // pooled ones die with their scene
            if (d == null) { d = Instantiate(prefab); d.baseScale = prefab.transform.localScale; }
            d.transform.SetPositionAndRotation(hit.point + hit.normal * 0.004f,
                Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            d.transform.localScale = Vector3.Scale(d.baseScale, new Vector3(Random.Range(prefab.sizeRange.x, prefab.sizeRange.y), 1f,
                Random.Range(prefab.sizeRange.x, prefab.sizeRange.y)));
            d.goneAt = Time.time + d.lifeSeconds * (1f + perception01 * d.perceptionBonus);
            d.gameObject.SetActive(true);
            live.Add(d);
        }

        private void Update()
        {
            if (Time.time < goneAt) return;
            live.Remove(this);
            pool.Push(this);
            gameObject.SetActive(false);
        }

        private void OnDestroy() => live.Remove(this);
    }
}
