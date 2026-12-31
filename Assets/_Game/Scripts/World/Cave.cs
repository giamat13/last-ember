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

        private static readonly int Tint = Shader.PropertyToID("_BaseColor"), Tiling = Shader.PropertyToID("_BaseMap_ST");
        private static readonly Color Charcoal = new Color(0.12f, 0.1f, 0.09f, 0.4f);

        private Transform mine;
        private float[] drawn; // per painting of mine: how much of it is painted so far, 0..1
        private Vector3[] spots;
        private float width;
        private MaterialPropertyBlock block;

        public bool IsMine => Paintings.Current != null && Paintings.Current.myCave == Key;

        public void Init(WorldGenSettings s, string key, bool den, bool art)
        {
            settings = s;
            Key = key;
            IsDen = den;
            HasArt = art;
            mine = transform.Find("Mine");
            if (mine != null)
            {
                var quads = mine.GetComponentsInChildren<MeshRenderer>(true);
                drawn = new float[quads.Length];
                spots = new Vector3[quads.Length];
                for (int i = 0; i < quads.Length; i++) spots[i] = quads[i].transform.localPosition;
                if (quads.Length > 0) width = quads[0].transform.localScale.x;
            }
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

        /// <summary>Your paintings (#77): earned ones appear stroke by stroke from the left, hinted ones wait as faint charcoal.</summary>
        private void ShowMine()
        {
            if (mine == null) return;
            var quads = mine.GetComponentsInChildren<MeshRenderer>(true);
            var cam = Camera.main;
            bool near = cam != null && (cam.transform.position - BedPosition).sqrMagnitude < settings.caveArtNoticeDistance * settings.caveArtNoticeDistance;
            for (int i = 0; i < quads.Length && i < Paintings.All.Length; i++)
            {
                var p = Paintings.All[i];
                bool here = IsMine, earned = here && Paintings.IsEarned(p, Paintings.Current);
                quads[i].enabled = here && (earned || p.Hinted);
                if (!earned) drawn[i] = 0f;
                else if (near) drawn[i] = Mathf.MoveTowards(drawn[i], 1f, Time.deltaTime / settings.caveDrawSeconds);
                if (!quads[i].enabled) continue;

                // not yet started: the hint (or nothing) stays; once started the colour wipes across
                bool painting = drawn[i] > 0f;
                if (earned && !painting && !p.Hinted) { quads[i].enabled = false; continue; }
                float t = painting ? drawn[i] : 1f;
                var q = quads[i].transform;
                q.localScale = new Vector3(width * t, width, width);
                q.localPosition = spots[i] - q.localRotation * Vector3.right * (width * (1f - t) * 0.5f);
                if (block == null) block = new MaterialPropertyBlock();
                block.SetColor(Tint, painting ? Color.white : Charcoal);
                block.SetVector(Tiling, new Vector4(t, 1f, 0f, 0f));
                quads[i].SetPropertyBlock(block);
            }
        }

        private void Update()
        {
            if (settings != null) ShowMine();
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
