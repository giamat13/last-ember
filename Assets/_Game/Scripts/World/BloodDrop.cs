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
        [Tooltip("Colour of fresh blood on snow, and on any other ground.")]
        [SerializeField] private Color snowColor = new Color(0.55f, 0.03f, 0.03f);
        [SerializeField] private Color groundColor = new Color(0.25f, 0.02f, 0.02f);
        [Tooltip("Colour once it has dried, just before it is gone.")]
        [SerializeField] private Color driedColor = new Color(0.14f, 0.06f, 0.04f);
        [Tooltip("Share of its life (0-1) after which it starts to shrink away.")]
        [SerializeField, Range(0f, 1f)] private float shrinkFrom = 0.75f;
        [SerializeField] private float refreshSeconds = 1f;

        /// <summary>A drop prefab any animal set, so a guest can lay the drops the host sends.</summary>
        public static BloodDrop Default;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static MaterialPropertyBlock block;
        private float goneAt, bornAt, nextRefresh;
        private Vector3 baseScale, placedScale;
        private Color fresh;
        private Renderer rend;

        /// <summary>Puts a drop on the ground under <paramref name="near"/>; the oldest is reused when there are too many.</summary>
        public static void Place(BloodDrop prefab, Vector3 near, float perception01, float size = 1f)
        {
            if (!Physics.Raycast(near + Vector3.up * 1.5f + Random.insideUnitSphere * 0.3f, Vector3.down, out var hit, 4f,
                    GroundMask, QueryTriggerInteraction.Ignore)) return;
            bool snow = TerrainSurface.SnowUnder(hit.point + Vector3.up * 0.1f, GroundMask);
            BloodDrop d = null;
            if (live.Count >= prefab.maxDrops) { d = live[0]; live.RemoveAt(0); }
            while (d == null && pool.Count > 0) d = pool.Pop(); // pooled ones die with their scene
            if (d == null) { d = Instantiate(prefab); d.baseScale = prefab.transform.localScale; d.rend = d.GetComponent<Renderer>(); }
            d.transform.SetPositionAndRotation(hit.point + hit.normal * 0.004f,
                Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            d.placedScale = Vector3.Scale(d.baseScale, new Vector3(Random.Range(prefab.sizeRange.x, prefab.sizeRange.y) * size, 1f,
                Random.Range(prefab.sizeRange.x, prefab.sizeRange.y) * size));
            d.transform.localScale = d.placedScale;
            d.bornAt = Time.time;
            d.goneAt = d.bornAt + d.lifeSeconds * (1f + perception01 * d.perceptionBonus);
            d.fresh = snow ? d.snowColor : d.groundColor;
            d.nextRefresh = 0f;
            d.Refresh();
            d.gameObject.SetActive(true);
            live.Add(d);
        }

        private void Update()
        {
            if (Time.time < goneAt)
            {
                if (Time.time >= nextRefresh) Refresh();
                return;
            }
            live.Remove(this);
            pool.Push(this);
            gameObject.SetActive(false);
        }

        /// <summary>Dries from red to brown over its life, then shrinks away.</summary>
        private void Refresh()
        {
            nextRefresh = Time.time + refreshSeconds;
            if (rend == null) rend = GetComponent<Renderer>();
            float age = Mathf.InverseLerp(bornAt, goneAt, Time.time);
            block ??= new MaterialPropertyBlock();
            var c = Color.Lerp(fresh, driedColor, age);
            block.SetColor(BaseColorId, c);
            block.SetColor(ColorId, c);
            rend.SetPropertyBlock(block);
            float shrink = Mathf.InverseLerp(shrinkFrom, 1f, age);
            transform.localScale = placedScale * Mathf.Lerp(1f, 0.2f, shrink);
        }

        private void OnDestroy() => live.Remove(this);
    }
}
