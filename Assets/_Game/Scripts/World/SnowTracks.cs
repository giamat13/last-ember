using System.Collections.Generic;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Net;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// Footprints in snow (#61) and in mud (#97): you, the other players and the animals near the camera leave a print
    /// every stride. Each print has a depth: a heavier body, pressing down on purpose (crouch key) and running sink it
    /// deeper, so it shows darker and lasts longer. Running lengthens the stride. Falling snow, wind and rain fill them in;
    /// a sharp-eyed hunter still sees them longer. Each machine draws what it sees walk, so nothing is sent or saved.
    /// Prints are pooled flat quads cut from one atlas (3 x 2 cells).
    /// </summary>
    public class SnowTracks : MonoBehaviour
    {
        [Tooltip("Real seconds between two looks at who walked how far.")]
        [SerializeField] private float tickSeconds = 0.1f;
        [Tooltip("Alpha of a print as it fills: fresh, older, nearly gone.")]
        [SerializeField] private float[] ageAlpha = { 1f, 0.6f, 0.3f };
        [Tooltip("Fill (0..1) where a print turns older, and nearly gone.")]
        [SerializeField] private Vector2 ageSteps = new Vector2(0.45f, 0.75f);
        [Tooltip("Game hours a snow print takes to melt once the snow is gone.")]
        [SerializeField] private float meltPerHour = 2f;

        private const int Tiers = 3; // shallow, normal, deep

        private struct Print { public Transform t; public MeshRenderer r; public float fill, depth; public int age, tier; public bool mud; }
        private struct Walker { public Vector3 last, tickPos; public float tickTime; public bool left, running; }

        private readonly List<Print> live = new List<Print>();
        private readonly Stack<Print> pool = new Stack<Print>();
        private readonly Dictionary<Transform, Walker> walkers = new Dictionary<Transform, Walker>();
        private readonly List<Transform> gone = new List<Transform>();
        private readonly HashSet<Transform> seen = new HashSet<Transform>();
        private Mesh[] meshes;
        private Material[] mats; // [surface (snow, mud)][depth tier][age]
        private Material madeFrom;
        private float timer;
        private double lastHours = double.NaN;
        private int groundMask;

        private TroddenGrass trodden;

        private void OnEnable() => GameEvents.OnTrailLaid += Trail;
        private void OnDisable() => GameEvents.OnTrailLaid -= Trail;

        /// <summary>A fresh trail of a herd: pairs of prints every stride from one point to another, a little wandering.</summary>
        private void Trail(Vector3 from, Vector3 to, TrackKind kind)
        {
            var s = Weather.Settings;
            if (s == null || s.trackMaterial == null) return;
            if (mats == null || madeFrom != s.trackMaterial) Build(s);
            var style = s.Track(kind);
            Vector3 flat = to - from; flat.y = 0f;
            float length = flat.magnitude, stride = Mathf.Max(0.3f, style.stride);
            if (length < stride) return;
            Vector3 heading = flat / length, side = Vector3.Cross(Vector3.up, heading);
            float seed = Random.value * 100f;
            bool left = false;
            for (float d = 0f; d < length; d += stride)
            {
                // a few animals walking side by side, weaving a little
                float weave = (Mathf.PerlinNoise(seed, d * 0.05f) - 0.5f) * 4f;
                for (int lane = -1; lane <= 1; lane++)
                {
                    left = !left;
                    Vector3 foot = from + heading * (d + lane * 0.4f) + side * (weave + lane * 1.1f + style.side * (left ? -1f : 1f)) + Vector3.up * 50f;
                    trodden.Step(foot - Vector3.up * 50f, heading, 1f);
                    if (!Physics.Raycast(foot, Vector3.down, out var down, 120f, groundMask, QueryTriggerInteraction.Ignore)) continue;
                    RaycastHit hit = default;
                    bool snow = Weather.TakesPrints && TerrainSurface.SnowUnder(down.point + Vector3.up, groundMask, out hit);
                    if (!snow && !TerrainSurface.MudUnder(down.point + Vector3.up, groundMask, s.mudAboveWater, true, out hit)) continue;
                    Place(s, kind, hit, heading, 1f, !snow, s.PrintDepth(1f, 1f, false, false));
                }
            }
        }

        private void Awake()
        {
            trodden = gameObject.AddComponent<TroddenGrass>(); // bent grass is the other trace a passing body leaves
            groundMask = ~LayerMask.GetMask("Animal", "Player", "FirstPerson", "Water");
        }

        private void OnDestroy()
        {
            if (meshes != null) foreach (var m in meshes) Destroy(m);
            if (mats != null) foreach (var m in mats) Destroy(m);
        }

        private void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = tickSeconds;
            var s = Weather.Settings;
            if (s == null || s.trackMaterial == null) return;
            if (mats == null || madeFrom != s.trackMaterial) Build(s);

            double now = GameClock.TotalHours;
            float hours = double.IsNaN(lastHours) ? 0f : Mathf.Max(0f, (float)(now - lastHours));
            lastHours = now;
            Fade(s, hours);

            var cam = Camera.main;
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            seen.Clear();
            var local = PlayerContext.Local;
            if (local != null && !local.Vitals.IsDead)
                Walk(s, local.transform, TrackKind.Human, 1f, GameSession.Human.carryMultiplier, local.Motor.IsCrouching, eye);
            foreach (var other in CoopAvatar.OthersAlive())
            {
                var av = other.GetComponent<CoopAvatar>();
                Walk(s, other, TrackKind.Human, 1f, 1f, av != null && av.Crouching, eye);
            }
            foreach (var a in AnimalBrain.All)
            {
                if (a == null || a.IsDead || a.Definition == null || a.Definition.trackKind == TrackKind.None) continue;
                float sc = a.transform.lossyScale.x;
                Walk(s, a.transform, a.Definition.trackKind, sc, sc, false, eye);
            }
            // forget walkers that left, died or went far away
            gone.Clear();
            foreach (var w in walkers.Keys) if (w == null || !seen.Contains(w)) gone.Add(w);
            foreach (var w in gone) walkers.Remove(w);
        }

        private void Walk(WeatherSettings s, Transform who, TrackKind kind, float scale, float body, bool pressed, Vector3 eye)
        {
            Vector3 p = who.position;
            if ((p - eye).sqrMagnitude > s.trackRadius * s.trackRadius) return;
            seen.Add(who);
            float t = Time.time;
            if (!walkers.TryGetValue(who, out var w)) { walkers[who] = new Walker { last = p, tickPos = p, tickTime = t }; return; }
            if (t - w.tickTime > 0.01f)
            {
                Vector3 moved = p - w.tickPos; moved.y = 0f;
                w.running = moved.magnitude / (t - w.tickTime) > s.runSpeed * Mathf.Max(1f, scale);
                w.tickPos = p; w.tickTime = t;
            }
            var style = s.Track(kind);
            float stride = Mathf.Max(0.1f, style.stride * scale * (w.running ? s.runStride : 1f));
            Vector3 step = p - w.last;
            step.y = 0f;
            float dist = step.magnitude;
            if (dist < stride) { walkers[who] = w; return; }
            if (dist > stride * 4f) { w.last = p; walkers[who] = w; return; } // jumped (teleport, respawn): no trail
            Vector3 heading = step / dist;
            w.last = p;
            w.left = !w.left;
            walkers[who] = w;
            Vector3 foot = p + Vector3.Cross(Vector3.up, heading) * (style.side * scale * (w.left ? -1f : 1f));
            trodden.Step(p, heading, scale);
            RaycastHit hit = default;
            bool snow = Weather.TakesPrints && TerrainSurface.SnowUnder(foot, groundMask, out hit);
            if (!snow && !TerrainSurface.MudUnder(foot, groundMask, s.mudAboveWater, Weather.Rain >= s.mudRain, out hit)) return;
            Place(s, kind, hit, heading, scale, !snow, s.PrintDepth(scale, body, pressed, w.running));
        }

        private void Place(WeatherSettings s, TrackKind kind, RaycastHit hit, Vector3 heading, float scale, bool mud, float depth)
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
            pr.mud = mud;
            pr.depth = Mathf.Max(0.1f, depth);
            pr.tier = s.DepthTier(depth);
            pr.r.sharedMaterial = Mat(pr);
            pr.t.gameObject.SetActive(true);
            live.Add(pr);
        }

        /// <summary>Snow, wind and rain fill the prints; deeper ones take longer. With no snow left, snow prints melt.</summary>
        private void Fade(WeatherSettings s, float hours)
        {
            if (hours <= 0f || live.Count == 0) return;
            var local = PlayerContext.Local;
            float eyes = 1f + (local != null ? local.Skills.Model.Perception01 : 0f) * s.trackPerceptionBonus;
            float snowfall = Weather.Snowfall * s.trackFillPerSnowHour + Weather.Blizzard * s.trackFillPerBlizzardHour;
            float snowRate = s.trackFadePerHour + snowfall + (Weather.TakesPrints ? 0f : meltPerHour);
            float mudRate = s.mudFadePerHour + Weather.Rain * s.mudWashPerRainHour + snowfall;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var pr = live[i];
                pr.fill += (pr.mud ? mudRate : snowRate) * hours / (eyes * pr.depth);
                if (pr.fill >= 1f)
                {
                    pr.t.gameObject.SetActive(false);
                    pool.Push(pr);
                    live.RemoveAt(i);
                    continue;
                }
                int age = pr.fill < ageSteps.x ? 0 : pr.fill < ageSteps.y ? 1 : 2;
                if (age != pr.age) { pr.age = age; pr.r.sharedMaterial = Mat(pr); }
                live[i] = pr;
            }
        }

        private Material Mat(Print pr) => mats[((pr.mud ? 1 : 0) * Tiers + pr.tier) * ageAlpha.Length + pr.age];

        private Print NewPrint()
        {
            var go = new GameObject("SnowPrint", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            return new Print { t = go.transform, r = r };
        }

        /// <summary>One quad per kind, each showing its cell of the atlas; one shared material per surface, depth and age.</summary>
        private void Build(WeatherSettings s)
        {
            if (mats != null) foreach (var m in mats) Destroy(m);
            madeFrom = s.trackMaterial;
            mats = new Material[2 * Tiers * ageAlpha.Length];
            for (int surface = 0; surface < 2; surface++)
                for (int tier = 0; tier < Tiers; tier++)
                    for (int age = 0; age < ageAlpha.Length; age++)
                    {
                        var m = new Material(s.trackMaterial) { name = $"M_Print_{(surface == 0 ? "Snow" : "Mud")}_Depth{tier}_Age{age}" };
                        if (m.HasProperty("_BaseColor"))
                        {
                            var c = m.GetColor("_BaseColor");
                            if (surface == 1) c = new Color(s.mudTrackColor.r, s.mudTrackColor.g, s.mudTrackColor.b, c.a * s.mudTrackColor.a);
                            float depthAlpha = s.depthAlpha != null && tier < s.depthAlpha.Length ? s.depthAlpha[tier] : 1f;
                            c.a *= ageAlpha[age] * depthAlpha;
                            m.SetColor("_BaseColor", c);
                        }
                        mats[(surface * Tiers + tier) * ageAlpha.Length + age] = m;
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
