using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;

namespace LastEmber.World
{
    /// <summary>
    /// One cave in the world (#85): daylight fades as you go in, until only a torch or a fire lights the hall.
    /// Some caves are a bear's winter den (the animal spawner puts it to sleep in <see cref="BedPosition"/>).
    /// </summary>
    public class Cave : MonoBehaviour
    {
        private static readonly List<Cave> all = new List<Cave>();

        private WorldGenSettings settings;

        /// <summary>"cx,cz" of the chunk: the same cave in every session and for every player.</summary>
        public string Key { get; private set; }
        public bool IsDen { get; private set; }
        public Vector3 BedPosition => transform.TransformPoint(Caves.HallCentre(settings));

        public static IReadOnlyList<Cave> All => all;

        public bool HasArt { get; private set; }
        private static readonly HashSet<string> noticed = new HashSet<string>();

        public void Init(WorldGenSettings s, string key, bool den, bool art)
        {
            settings = s;
            Key = key;
            IsDen = den;
            HasArt = art;
            var wall = transform.Find("Art");
            if (wall == null) return;
            wall.gameObject.SetActive(art);
            // every cave shows its own few paintings, the same each time (the key's characters stand in for a seed)
            int h = 17;
            foreach (char c in key) h = h * 31 + c;
            int must = (h & 0xFF) % wall.childCount;
            for (int i = 0; i < wall.childCount; i++)
                wall.GetChild(i).gameObject.SetActive(i == must || ((h >> (8 + i * 3)) & 7) < 5);
        }

        private void Update()
        {
            if (!HasArt || settings == null || noticed.Contains(Key)) return;
            var cam = Camera.main;
            if (cam == null || (cam.transform.position - BedPosition).sqrMagnitude > settings.caveArtNoticeDistance * settings.caveArtNoticeDistance) return;
            noticed.Add(Key);
            GameEvents.Message(Loc.Get("msg.cave_art"), MessageKind.Ambient);
        }

        private void OnEnable() => all.Add(this);

        private void OnDisable()
        {
            all.Remove(this);
            if (all.Count == 0) GameClock.EnclosedLight = 1f;
        }

        /// <summary>Daylight left at a world point: 1 outside every cave.</summary>
        public static float LightAt(Vector3 world)
        {
            float light = 1f;
            foreach (var c in all)
            {
                if (c.settings == null) continue;
                Vector3 l = c.transform.InverseTransformPoint(world);
                if (!Caves.Inside(c.settings, l, 0.5f)) continue;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, c.settings.caveDarkDepth, l.z));
                light = Mathf.Min(light, Mathf.Lerp(1f, c.settings.caveDeepLight, k));
            }
            return light;
        }

        private void LateUpdate()
        {
            // one cave works it out for all of them
            if (all[0] != this) return;
            var cam = Camera.main;
            GameClock.EnclosedLight = cam != null ? LightAt(cam.transform.position) : 1f;
        }

        /// <summary>The den nearest a point within a distance, or null.</summary>
        public static Cave NearestDen(Vector3 from, float maxDistance)
        {
            Cave best = null;
            float bestD = maxDistance * maxDistance;
            foreach (var c in all)
            {
                if (!c.IsDen || c.settings == null) continue;
                float d = (c.transform.position - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }
    }
}
