using System.Collections.Generic;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Net;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// Footprints in the snow (#61): you, the other players and the animals near the camera leave a print every stride.
    /// Falling snow and wind fill them in; a sharp-eyed hunter still sees them longer. Each machine draws what it
    /// sees walk, so nothing is sent or saved. Prints are pooled flat quads cut from one atlas (3 x 2 cells).
    /// </summary>
    public class SnowTracks : MonoBehaviour
    {
        [Tooltip("Real seconds between two looks at who walked how far.")]
        [SerializeField] private float tickSeconds = 0.1f;
        [Tooltip("Alpha of a print as it fills: fresh, older, nearly gone.")]
        [SerializeField] private float[] ageAlpha = { 1f, 0.6f, 0.3f };
        [Tooltip("Fill (0..1) where a print turns older, and nearly gone.")]
        [SerializeField] private Vector2 ageSteps = new Vector2(0.45f, 0.75f);

        private struct Print { public Transform t; public MeshRenderer r; public float fill; public int age; }
        private struct Walker { public Vector3 last; public bool left; }

        private readonly List<Print> live = new List<Print>();
        private readonly Stack<Print> pool = new Stack<Print>();
        private readonly Dictionary<Transform, Walker> walkers = new Dictionary<Transform, Walker>();
        private readonly List<Transform> gone = new List<Transform>();
        private readonly HashSet<Transform> seen = new HashSet<Transform>();
        private Mesh[] meshes;
        private Material[] ages;
        private Material madeFrom;
        private float timer;
        private double lastHours = double.NaN;
        private int groundMask;

        private void Awake()
        {
            groundMask = ~LayerMask.GetMask("Animal", "Player", "FirstPerson", "Water");
        }

        private void OnDestroy()
        {
            if (meshes != null) foreach (var m in meshes) Destroy(m);
            if (ages != null) foreach (var m in ages) Destroy(m);
        }

        private void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = tickSeconds;
            var s = Weather.Settings;
            if (s == null || s.trackMaterial == null) return;
            if (ages == null || madeFrom != s.trackMaterial) Build(s);

            double now = GameClock.TotalHours;
            float hours = double.IsNaN(lastHours) ? 0f : Mathf.Max(0f, (float)(now - lastHours));
            lastHours = now;
            Fade(s, hours);

            var cam = Camera.main;
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            seen.Clear();
            if (Weather.TakesPrints)
            {
                var local = PlayerContext.Local;
                if (local != null && !local.Vitals.IsDead) Walk(s, local.transform, TrackKind.Human, 1f, eye);
                foreach (var other in CoopAvatar.OthersAlive()) Walk(s, other, TrackKind.Human, 1f, eye);
                foreach (var a in AnimalBrain.All)
                {
                    if (a == null || a.IsDead || a.Definition == null || a.Definition.trackKind == TrackKind.None) continue;
                    Walk(s, a.transform, a.Definition.trackKind, a.transform.lossyScale.x, eye);
                }
            }
            // forget walkers that left, died or went far away
            gone.Clear();
            foreach (var w in walkers.Keys) if (w == null || !seen.Contains(w)) gone.Add(w);
            foreach (var w in gone) walkers.Remove(w);
        }

        private void Walk(WeatherSettings s, Transform who, TrackKind kind, float scale, Vector3 eye)
        {
            Vector3 p = who.position;
            if ((p - eye).sqrMagnitude > s.trackRadius * s.trackRadius) return;
            seen.Add(who);
            var style = s.Track(kind);
            float stride = Mathf.Max(0.1f, style.stride * scale);
            if (!walkers.TryGetValue(who, out var w)) { walkers[who] = new Walker { last = p }; return; }
            Vector3 step = p - w.last;
            step.y = 0f;
            float dist = step.magnitude;
            if (dist < stride) return;
            if (dist > stride * 4f) { w.last = p; walkers[who] = w; return; } // jumped (teleport, respawn): no trail
            Vector3 heading = step / dist;
            w.last = p;
            w.left = !w.left;
            walkers[who] = w;
            Vector3 side = Vector3.Cross(Vector3.up, heading) * (style.side * scale * (w.left ? -1f : 1f));
            if (!TerrainSurface.SnowUnder(p + side, groundMask, out var hit)) return;
            Place(s, kind, hit, heading, scale);
        }

        private void Place(WeatherSettings s, TrackKind kind, RaycastHit hit, Vector3 heading, float scale)
        {
            var q = QualityManager.Instance;
            float amount = q != null && q.HasProfiles ? q.Profile.particleAmount : 1f;
            int max = Mathf.Max(60, Mathf.RoundToInt(s.maxTracks * amount));
            Print pr;
            if (live.Count >= max) { pr = live[0]; live.RemoveAt(0); }
            else if (pool.Count > 0) pr = pool.Pop();
            else pr = NewPrint();

            var style = s.Track(kind);
            pr.t.SetPositionAndRotation(hit.point + hit.normal * 0.012f,
                Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.LookRotation(heading, Vector3.up));
            pr.t.localScale = new Vector3(style.width * scale, 1f, style.length * scale);
            pr.t.GetComponent<MeshFilter>().sharedMesh = meshes[Mathf.Clamp((int)kind - 1, 0, meshes.Length - 1)];
            pr.fill = 0f;
            pr.age = 0;
            pr.r.sharedMaterial = ages[0];
            pr.t.gameObject.SetActive(true);
            live.Add(pr);
        }

        /// <summary>Snow and wind fill the prints; with no snow left they are gone.</summary>
        private void Fade(WeatherSettings s, float hours)
        {
            if (hours <= 0f || live.Count == 0) return;
            var local = PlayerContext.Local;
            float eyes = 1f + (local != null ? local.Skills.Model.Perception01 : 0f) * s.trackPerceptionBonus;
            float rate = (s.trackFadePerHour + Weather.Snowfall * s.trackFillPerSnowHour + Weather.Blizzard * s.trackFillPerBlizzardHour) / eyes;
            if (!Weather.TakesPrints) rate += 2f; // melted
            float add = rate * hours;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var pr = live[i];
                pr.fill += add;
                if (pr.fill >= 1f)
                {
                    pr.t.gameObject.SetActive(false);
                    pool.Push(pr);
                    live.RemoveAt(i);
                    continue;
                }
                int age = pr.fill < ageSteps.x ? 0 : pr.fill < ageSteps.y ? 1 : 2;
                if (age != pr.age) { pr.age = age; pr.r.sharedMaterial = ages[age]; }
                live[i] = pr;
            }
        }

        private Print NewPrint()
        {
            var go = new GameObject("SnowPrint", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            return new Print { t = go.transform, r = r };
        }

        /// <summary>One quad per kind, each showing its cell of the atlas; one material per age.</summary>
        private void Build(WeatherSettings s)
        {
            if (ages != null) foreach (var m in ages) Destroy(m);
            madeFrom = s.trackMaterial;
            ages = new Material[ageAlpha.Length];
            for (int i = 0; i < ages.Length; i++)
            {
                ages[i] = new Material(s.trackMaterial) { name = "M_SnowPrint_Age" + i };
                if (ages[i].HasProperty("_BaseColor"))
                {
                    var c = ages[i].GetColor("_BaseColor");
                    c.a *= ageAlpha[i];
                    ages[i].SetColor("_BaseColor", c);
                }
            }
            if (meshes != null) return;
            meshes = new Mesh[6];
            for (int i = 0; i < meshes.Length; i++)
            {
                float u0 = (i % 3) / 3f, v0 = (i / 3) / 2f, u1 = u0 + 1f / 3f, v1 = v0 + 0.5f;
                meshes[i] = new Mesh
                {
                    name = "SnowPrint_" + (TrackKind)(i + 1),
                    vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f) },
                    uv = new[] { new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u0, v1), new Vector2(u1, v1) },
                    normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                    triangles = new[] { 0, 2, 1, 1, 2, 3 },
                };
                meshes[i].RecalculateBounds();
            }
        }
    }
}
