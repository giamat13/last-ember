using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;

namespace LastEmber.Core
{
    /// <summary>
    /// The rare nights, each its own happening: New Year midnight drops a meteorite, a real and in-game full moon
    /// together send a wolf with a bone amulet, a real lunar eclipse leaves a red handprint on a rock. The host decides; the prizes are ordinary world items and marks.
    /// </summary>
    public class RarePrizes : MonoBehaviour, ISaveParticipant
    {
        [Header("Prizes")]
        [SerializeField] private string meteoriteId = "meteorite";
        [SerializeField] private string amuletId = "moon_amulet";
        [SerializeField] private GameObject craterPrefab;
        [SerializeField] private GameObject handPrefab;
        [Tooltip("The eclipse with the game moon full too: your hand, a small hand and a black moon (legendary).")]
        [SerializeField] private GameObject handPairPrefab;
        [Tooltip("Glowing streak material (additive): shooting stars and the falling meteor.")]
        [SerializeField] private Material streakMaterial;

        [Header("New Year midnight")]
        [Tooltip("Real minutes before midnight the sky clears and the first stars fall.")]
        [SerializeField] private float clearMinutes = 10f;
        [Tooltip("Real seconds of the shooting-star shower at midnight.")]
        [SerializeField] private float showerSeconds = 14f;
        [Tooltip("Shooting stars per real second at the height of the shower (a few before midnight).")]
        [SerializeField] private float showerRate = 6f;
        [SerializeField] private float beforeRate = 0.4f;
        [Tooltip("Real seconds of total silence before the star falls.")]
        [SerializeField] private float hushSeconds = 4f;
        [Tooltip("Real seconds the meteor takes from the sky to the ground.")]
        [SerializeField] private float fallSeconds = 2.2f;
        [Tooltip("How far from the player (m) it lands: near enough to see, not on top of you.")]
        [SerializeField] private Vector2 impactDistance = new Vector2(16f, 26f);
        [SerializeField] private float flashIntensity = 60f;
        [SerializeField] private float flashRange = 120f;
        [SerializeField] private Color streakColor = new Color(1f, 0.92f, 0.75f);
        [Tooltip("A shooting star's width (m at 140 m away) and how long its tail lingers (s).")]
        [SerializeField] private float starWidth = 0.6f;
        [SerializeField] private float starTail = 0.45f;
        [Tooltip("Game hours over which the bright stars fade at sunrise.")]
        [SerializeField] private float starFadeSeconds = 20f;

        [Header("Double full moon")]
        [Tooltip("The game moon counts as full at this fullness (0..1).")]
        [SerializeField] private float gameFullMoon = 0.97f;
        [Tooltip("Real seconds of howling from all sides before the one wolf comes.")]
        [SerializeField] private float howlSeconds = 40f;
        [SerializeField] private int howls = 6;
        [SerializeField] private float howlDistance = 120f;
        [Tooltip("Where the courier wolf starts (m from the player).")]
        [SerializeField] private float courierDistance = 30f;
        [Tooltip("Real seconds the moon takes to grow and its halo to appear (and to fade at dawn).")]
        [SerializeField] private float haloFadeSeconds = 12f;

        [Header("Lunar eclipse")]
        [Tooltip("Game hours the moon takes to turn red, stays red, and takes to clear (a real one lasts a few hours). Dawn ends it early.")]
        [SerializeField] private float reddenHours = 1.5f;
        [SerializeField] private float holdHours = 2f;
        [SerializeField] private float fadeHours = 1.5f;
        [Tooltip("Real seconds between tries to paint the hand while no rock is near.")]
        [SerializeField] private float handRetrySeconds = 5f;
        [Tooltip("The handprint goes on the nearest rock within this distance (m).")]
        [SerializeField] private float rockSearch = 40f;

        [Header("Checks")]
        [SerializeField] private float checkSeconds = 2f;

        public static RarePrizes Instance { get; private set; }

        private RareSave save = new RareSave();
        private readonly List<GameObject> markObjects = new List<GameObject>();
        private bool sawOldYear, starsTillDawn;
        private float nextCheck, nextStar;
        private Coroutine running;

        public IReadOnlyList<RareMarkSave> Marks => save.marks;
        private static bool Host => !LastEmber.Net.CoopSession.IsGuest;

        private void Awake() { Instance = this; RareEvents.Reset(); }

        private void OnEnable()
        {
            SaveService.Register(this);
            GameEvents.OnDayStarted += Dawn;
        }

        private void OnDisable()
        {
            SaveService.Unregister(this);
            GameEvents.OnDayStarted -= Dawn;
            if (Instance == this) Instance = null;
            RareEvents.Reset();
            AudioListener.pause = false;
        }

        private void Update()
        {
            NewYearSky();
            RareEvents.MoonHalo = Mathf.MoveTowards(RareEvents.MoonHalo, RareEvents.WolvesAtPeace ? 1f : 0f, Time.deltaTime / haloFadeSeconds);
            if (RareEvents.StarFall > 0f && Time.time >= nextStar && streakMaterial != null)
            {
                float rate = running != null ? showerRate : beforeRate;
                nextStar = Time.time + UnityEngine.Random.Range(0.3f, 1.7f) / Mathf.Max(0.01f, rate);
                ShootingStar();
            }
            if (starsTillDawn && !GameClock.IsNight && running == null)
            {
                RareEvents.StarFall = Mathf.MoveTowards(RareEvents.StarFall, 0f, Time.deltaTime / starFadeSeconds);
                if (RareEvents.StarFall <= 0f) { starsTillDawn = false; if (Weather.Override == WeatherOverride.Clear) Weather.Override = WeatherOverride.Auto; }
            }
            if (Time.time < nextCheck || running != null || !Host || PlayerContext.Local == null) return;
            nextCheck = Time.time + checkSeconds;
            if (!GameClock.IsNight || !RealSky.FullMoonTonight(out var fm)) return;
            string night = NightKey(fm);
            if (fm.Eclipse && save.eclipseNight != night) { save.eclipseNight = night; running = StartCoroutine(Eclipse(GameClock.MoonFullness >= gameFullMoon)); }
            else if (GameClock.MoonFullness >= gameFullMoon && save.moonNight != night) { save.moonNight = night; running = StartCoroutine(MoonNight()); }
        }

        private static string NightKey(RealSky.FullMoon fm) => fm.utc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // ---------- New Year midnight ----------

        /// <summary>The last minutes of the year clear the sky; the first minute of the new one brings the shower.</summary>
        private void NewYearSky()
        {
            DateTime now = Christmas.Today;
            if (now.Month == 12 && now.Day == 31 && now.Hour == 23 && now.Minute >= 60f - clearMinutes)
            {
                sawOldYear = true;
                float k = Mathf.Clamp01((now.Minute + now.Second / 60f - (60f - clearMinutes)) / clearMinutes);
                RareEvents.StarFall = Mathf.Max(RareEvents.StarFall, k);
                if (Weather.Override == WeatherOverride.Auto) Weather.Override = WeatherOverride.Clear;
            }
            else if (sawOldYear && now.Month == 1 && now.Day == 1 && running == null)
            {
                sawOldYear = false;
                if (Host && save.midnightYear != now.Year) running = StartCoroutine(Midnight(now.Year));
            }
        }

        private IEnumerator Midnight(int year)
        {
            save.midnightYear = year;
            NightNow();
            starsTillDawn = true;
            if (Weather.Override == WeatherOverride.Auto) Weather.Override = WeatherOverride.Clear;
            for (float t = 0f; t < 3f; t += Time.deltaTime) { RareEvents.StarFall = Mathf.Max(RareEvents.StarFall, t / 3f); yield return null; }
            RareEvents.StarFall = 1f;
            yield return new WaitForSeconds(showerSeconds);
            // silence: wind, animals, the fire, everything
            AudioListener.pause = true;
            yield return new WaitForSeconds(hushSeconds);

            var ctx = PlayerContext.Local;
            if (ctx == null) { EndHush(); running = null; yield break; }
            Vector3 look = ctx.transform.forward; look.y = 0f;
            Vector3 dir = Quaternion.Euler(0f, UnityEngine.Random.Range(-35f, 35f), 0f) * look.normalized;
            Vector3 impact = Ground(ctx.transform.position + dir * UnityEngine.Random.Range(impactDistance.x, impactDistance.y), out var normal);
            Vector3 from = impact + Quaternion.Euler(0f, UnityEngine.Random.Range(-60f, 60f), 0f) * dir * 260f + Vector3.up * 320f;
            EndHush();
            yield return Streak(from, impact, fallSeconds, 5f, 18f, true);
            Flash(impact);
            PlayerAudio.PlayNamedAt("thunder", impact, 1f, 600f);
            PlayerAudio.PlayNamedAt("thunder", impact, 0.8f, 600f);
            var mark = new RareMarkSave { kind = "crater", position = impact, normal = normal, year = year, hours = GameClock.TotalHours };
            save.marks.Add(mark);
            ShowMark(mark);
            GiveItem(meteoriteId, impact + normal * 0.25f, Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f), year);
            GameEvents.Message(Loc.Get("msg.rare.meteor"), MessageKind.Ambient);
            running = null;
        }

        private static void EndHush() => AudioListener.pause = false;

        /// <summary>Once a year the clock jumps forward to the coming midnight, so the star falls in the dark.</summary>
        private static void NightNow()
        {
            if (GameClock.IsNight) return;
            var clock = FindAnyObjectByType<TimeOfDay>();
            if (clock != null) clock.SetTime(System.Math.Floor(GameClock.TotalHours / 24.0 + 1.0) * 24.0);
        }

        private void ShootingStar()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 c = cam.transform.position;
            float yaw = UnityEngine.Random.value * 360f, pitch = UnityEngine.Random.Range(25f, 70f);
            Vector3 start = c + Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward * 140f;
            Vector3 drift = Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f) * Vector3.forward;
            Vector3 end = start + (drift - Vector3.up * 0.4f).normalized * UnityEngine.Random.Range(15f, 35f);
            StartCoroutine(Streak(start, end, UnityEngine.Random.Range(0.4f, 0.9f), starWidth, 4f, false));
        }

        /// <summary>A glowing head with a fading tail flying from one point to another.</summary>
        private IEnumerator Streak(Vector3 from, Vector3 to, float seconds, float width, float glow, bool bright)
        {
            var go = new GameObject(bright ? "Meteor" : "ShootingStar");
            go.transform.position = from;
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = streakMaterial;
            trail.time = bright ? 0.9f : starTail;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            trail.widthMultiplier = width;
            Color head = streakColor * glow;
            trail.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(head, 0f), new GradientColorKey(new Color(1f, 0.5f, 0.2f) * glow, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) },
            };
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Light light = null;
            if (bright) { light = go.AddComponent<Light>(); light.color = streakColor; light.range = 80f; light.intensity = 8f; }
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                go.transform.position = Vector3.Lerp(from, to, bright ? k * k : k); // the meteor speeds up as it falls
                yield return null;
            }
            go.transform.position = to;
            if (light != null) Destroy(light);
            Destroy(go, trail.time + 0.1f);
        }

        private void Flash(Vector3 at)
        {
            var go = new GameObject("MeteorFlash");
            go.transform.position = at + Vector3.up * 3f;
            var l = go.AddComponent<Light>();
            l.color = streakColor; l.range = flashRange; l.intensity = flashIntensity;
            StartCoroutine(FadeLight(l, 1.2f));
        }

        private static IEnumerator FadeLight(Light l, float seconds)
        {
            float start = l.intensity;
            for (float t = 0f; t < seconds && l != null; t += Time.deltaTime) { l.intensity = start * (1f - t / seconds) * (1f - t / seconds); yield return null; }
            if (l != null) Destroy(l.gameObject);
        }

        // ---------- Double full moon ----------

        private IEnumerator MoonNight()
        {
            RareEvents.WolvesAtPeace = true;
            GameEvents.Message(Loc.Get("msg.rare.moon"), MessageKind.Ambient);
            for (int i = 0; i < howls; i++)
            {
                var p = PlayerContext.Local;
                if (p == null) break;
                float a = (i * 360f / howls) + UnityEngine.Random.Range(-20f, 20f); // from every side
                PlayerAudio.PlayNamedAt("howl", p.transform.position + Quaternion.Euler(0f, a, 0f) * Vector3.forward * howlDistance, 1f, 400f);
                yield return new WaitForSeconds(howlSeconds / howls);
            }
            SendCourier();
            running = null;
        }

        private bool SendCourier()
        {
            var p = PlayerContext.Local;
            var spawner = FindFirstObjectByType<AnimalSpawner>();
            if (p == null || spawner == null) return false;
            for (int tries = 0; tries < 8; tries++)
            {
                Vector3 at = p.transform.position + Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f) * Vector3.forward * courierDistance;
                if (!spawner.TrySpawnDebug("wolf", at, out var wolf, out _) || !(wolf is WolfBrain w)) continue;
                w.Deliver(p.transform.position, drop =>
                {
                    if (GiveItem(amuletId, NearGround(drop) + Vector3.up * 0.05f, AmuletFlat(), 0)) GameEvents.Message(Loc.Get("msg.rare.gift"), MessageKind.Ambient);
                });
                return true;
            }
            // no walkable ground for a wolf: the gift is simply there at dawn's edge, by your feet
            GiveItem(amuletId, NearGround(p.transform.position + p.transform.forward * 1.5f) + Vector3.up * 0.05f, AmuletFlat(), 0);
            return false;
        }

        // ---------- Lunar eclipse ----------

        private IEnumerator Eclipse(bool pair)
        {
            NightNow(); // the real one already waits for night; the debug one should not happen at noon
            yield return null; // the clock marks the night on its next frame
            RareEvents.AnimalsUneasy = true;
            GameEvents.Message(Loc.Get("msg.rare.eclipse"), MessageKind.Ambient);
            // in game hours, so a long day setting never leaves the world red until noon
            for (float h = 0f; h < reddenHours && GameClock.IsNight; h += GameClock.ToGameHours(Time.deltaTime)) { RareEvents.MoonRed = Mathf.SmoothStep(0f, 1f, h / reddenHours); yield return null; }
            RareEvents.MoonRed = Mathf.Max(RareEvents.MoonRed, 0.5f);
            bool placed = PlaceHand(pair);
            float retry = handRetrySeconds;
            for (float h = 0f; h < holdHours && GameClock.IsNight; h += GameClock.ToGameHours(Time.deltaTime))
            {
                RareEvents.MoonRed = Mathf.MoveTowards(RareEvents.MoonRed, 1f, Time.deltaTime);
                if (!placed && (retry -= Time.deltaTime) <= 0f) { retry = handRetrySeconds; placed = PlaceHand(pair); } // walk near a rock and it comes
                yield return null;
            }
            if (!placed) placed = PlaceHand(pair, true);
            float from = RareEvents.MoonRed;
            for (float h = 0f; h < fadeHours; h += GameClock.ToGameHours(Time.deltaTime) * (GameClock.IsNight ? 1f : 4f)) { RareEvents.MoonRed = from * (1f - Mathf.SmoothStep(0f, 1f, h / fadeHours)); yield return null; }
            RareEvents.MoonRed = 0f;
            RareEvents.AnimalsUneasy = false;
            running = null;
        }

        /// <summary>The red handprint on the nearest rock, like cave paint (on the ground if no rock is near).</summary>
        private bool PlaceHand(bool pair, bool groundIfNoRock = false)
        {
            var p = PlayerContext.Local;
            if (p == null) return false;
            Vector3 eye = p.transform.position + Vector3.up * 1.4f;
            Collider best = null;
            float bestD = float.MaxValue;
            foreach (var c in Physics.OverlapSphere(p.transform.position, rockSearch, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!IsRock(c.transform)) continue;
                float d = (c.bounds.center - eye).sqrMagnitude;
                if (d < bestD) { bestD = d; best = c; }
            }
            Vector3 pos, normal;
            float[] surface = null;
            if (best != null)
            {
                Vector3 target = best.bounds.center + Vector3.up * Mathf.Min(0.6f, best.bounds.extents.y * 0.3f);
                Vector3 from = target + (eye - target).normalized * (best.bounds.extents.magnitude + 2f);
                from.y = Mathf.Max(from.y, target.y);
                // the rock's collider is a rough box: paint on its real shape through a mesh collider made just for this
                var probe = RockProbe(best);
                Collider surfaceOf = probe != null ? probe : best;
                if (!surfaceOf.Raycast(new Ray(from, (target - from).normalized), out var hit, 100f) &&
                    !best.Raycast(new Ray(from, (target - from).normalized), out hit, 100f)) { DropProbe(probe); return false; }
                pos = hit.point; normal = hit.normal;
                var prefab = pair ? handPairPrefab : handPrefab;
                if (probe != null && prefab != null) surface = SampleSurface(probe, pos, normal, prefab.transform.localScale.x);
                DropProbe(probe);
            }
            else if (groundIfNoRock) pos = Ground(p.transform.position + p.transform.forward * 2f + Vector3.up, out normal);
            else return false;
            var mark = new RareMarkSave { kind = pair ? "hand2" : "hand", position = pos, normal = normal, year = Christmas.Today.Year, hours = GameClock.TotalHours, surface = surface };
            save.marks.Add(mark);
            ShowMark(mark);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Sting, pos, 0.5f);
            GameEvents.Message(Loc.Get(pair ? "msg.rare.hand2" : "msg.rare.hand"), MessageKind.Ambient);
            return true;
        }

        private const int HandGrid = 9;

        private static MeshCollider RockProbe(Collider rock)
        {
            // (no ?? here: a missing Unity component is not a real null)
            var mf = rock.GetComponent<MeshFilter>();
            if (mf == null) mf = rock.GetComponentInChildren<MeshFilter>();
            if (mf == null) mf = rock.GetComponentInParent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return null;
            var go = new GameObject("HandProbe");
            go.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
            go.transform.localScale = mf.transform.lossyScale;
            go.layer = 2; // Ignore Raycast: nothing else hits it in the moment it lives
            var mc = go.AddComponent<MeshCollider>();
            if (!mf.sharedMesh.isReadable) { Destroy(go); return null; }
            mc.sharedMesh = mf.sharedMesh;
            Physics.SyncTransforms();
            return mc;
        }

        private static void DropProbe(MeshCollider probe) { if (probe != null) Destroy(probe.gameObject); }

        /// <summary>The stone's height under each grid point of the print (off the stone: tucked in behind it).</summary>
        private static float[] SampleSurface(Collider probe, Vector3 pos, Vector3 n, float size)
        {
            Quaternion rot = MarkRotation(n);
            Vector3 right = rot * Vector3.right, up = rot * Vector3.up;
            var h = new float[HandGrid * HandGrid];
            for (int j = 0; j < HandGrid; j++)
                for (int i = 0; i < HandGrid; i++)
                {
                    float u = i / (HandGrid - 1f) - 0.5f, v = j / (HandGrid - 1f) - 0.5f;
                    Vector3 at = pos + (right * u + up * v) * size;
                    h[j * HandGrid + i] = probe.Raycast(new Ray(at + n * 0.4f, -n), out var hit, 1.2f) ? 0.4f - hit.distance : -0.25f;
                }
            return h;
        }

        private static Quaternion MarkRotation(Vector3 n) => Quaternion.LookRotation(-n, Mathf.Abs(n.y) > 0.95f ? Vector3.forward : Vector3.up);

        /// <summary>The print's quad bent onto the stone (its front is local -Z, so out of the rock is -Z).</summary>
        private static Mesh BentQuad(float[] h, float scale)
        {
            var verts = new Vector3[HandGrid * HandGrid];
            var uv = new Vector2[verts.Length];
            for (int j = 0; j < HandGrid; j++)
                for (int i = 0; i < HandGrid; i++)
                {
                    float u = i / (HandGrid - 1f), v = j / (HandGrid - 1f);
                    verts[j * HandGrid + i] = new Vector3(u - 0.5f, v - 0.5f, -h[j * HandGrid + i] / scale);
                    uv[j * HandGrid + i] = new Vector2(u, v);
                }
            var tris = new int[(HandGrid - 1) * (HandGrid - 1) * 6];
            int t = 0;
            for (int j = 0; j < HandGrid - 1; j++)
                for (int i = 0; i < HandGrid - 1; i++)
                {
                    int a = j * HandGrid + i, b = a + 1, c = a + HandGrid, d = c + 1;
                    tris[t++] = a; tris[t++] = d; tris[t++] = b;
                    tris[t++] = d; tris[t++] = a; tris[t++] = c;
                }
            var m = new Mesh { name = "HandOnStone", vertices = verts, uv = uv, triangles = tris };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static bool IsRock(Transform t)
        {
            for (; t != null; t = t.parent) if (t.name == "Rocks") return true;
            return false;
        }

        // ---------- dawn ----------

        private void Dawn() => RareEvents.WolvesAtPeace = false; // the double full moon's peace ends with the night

        // ---------- shared ----------

        private static bool GiveItem(string id, Vector3 pos, Quaternion rot, int year)
        {
            var ctx = PlayerContext.Local;
            var item = ctx != null && ctx.Bag.Database != null ? ctx.Bag.Database.Get(id) : null;
            if (item == null) return false;
            var wi = WorldItem.Spawn(new ItemStack(item, 1, GameClock.TotalHours) { year = year }, pos, rot);
            if (wi == null) return false;
            wi.gameObject.AddComponent<PrizeGlint>(); // a small prize must be found
            return true;
        }

        // lying on its back, the carving up (its carved side is the model's -Z)
        private static Quaternion AmuletFlat() => Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f) * Quaternion.Euler(90f, 0f, 0f);

        /// <summary>The ground right where something stands (a short ray, so not the top of a boulder above).</summary>
        private static Vector3 NearGround(Vector3 at)
        {
            return Physics.Raycast(at + Vector3.up * 0.8f, Vector3.down, out var hit, 3f, ~LayerMask.GetMask("Water"), QueryTriggerInteraction.Ignore) ? hit.point : Ground(at + Vector3.up, out _);
        }

        private static Vector3 Ground(Vector3 near, out Vector3 normal)
        {
            normal = Vector3.up;
            if (!Physics.Raycast(near + Vector3.up * 30f, Vector3.down, out var hit, 80f, ~LayerMask.GetMask("Water"), QueryTriggerInteraction.Ignore)) return near;
            normal = hit.normal;
            return hit.point;
        }

        private void ShowMark(RareMarkSave m)
        {
            var prefab = m.kind == "crater" ? craterPrefab : m.kind == "hand2" ? handPairPrefab : m.kind == "hand" ? handPrefab : null;
            if (prefab == null) return;
            Vector3 n = m.normal.sqrMagnitude > 0.01f ? m.normal.normalized : Vector3.up;
            // the crater lies on the ground; a handprint faces out of its rock (its quad's front is local -Z)
            Quaternion rot = m.kind == "crater"
                ? Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, m.year * 37f % 360f, 0f)
                : MarkRotation(n);
            var go = Instantiate(prefab, m.position + n * (m.kind == "crater" ? -0.05f : 0.01f), rot);
            if (m.surface != null && m.surface.Length == HandGrid * HandGrid && go.TryGetComponent<MeshFilter>(out var mf))
                mf.sharedMesh = BentQuad(m.surface, go.transform.localScale.z);
            if (go.TryGetComponent<RareMark>(out var rm)) rm.MadeAtHours = m.hours;
            markObjects.Add(go);
        }

        // ---------- save ----------

        public void Capture(SaveData data) => data.rare = save;

        public void Restore(SaveData data)
        {
            foreach (var go in markObjects) if (go != null) Destroy(go);
            markObjects.Clear();
            save = data.rare ?? new RareSave();
            save.marks ??= new List<RareMarkSave>();
            foreach (var m in save.marks) ShowMark(m);
        }

        // ---------- debug ("rare ...") ----------

        public string RunDebug(string what, string arg)
        {
            var p = PlayerContext.Local;
            if (p == null) return "No player.";
            switch (what)
            {
                case "midnight":
                    if (running != null) return "Something rare is already happening.";
                    running = StartCoroutine(Midnight(Christmas.Today.Year + (Christmas.Today.Month == 12 ? 1 : 0)));
                    return "The New Year star falls (watch the sky).";
                case "moon":
                    if (running != null) return "Something rare is already happening.";
                    int skipped = FullMoonMidnight();
                    running = StartCoroutine(MoonNight());
                    return "Double full moon: the wolves sing, one brings a gift." + (skipped > 0 ? $" (jumped {skipped} day(s) to the full moon)" : "");
                case "eclipse":
                case "eclipse+":
                    if (running != null) return "Something rare is already happening.";
                    running = StartCoroutine(Eclipse(what == "eclipse+"));
                    return what == "eclipse+" ? "Eclipse with the full game moon: two hands (legendary)." : "Lunar eclipse: the moon turns red.";
                case "ember":
                    var hearth = NearestHearth(p.transform.position);
                    if (hearth == null) return "No fire within 10 m.";
                    if (!hearth.GetComponent<LastEmber.Building.Campfire>().IsLit) return "Light the fire first.";
                    float days = float.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 100f;
                    hearth.Add(days * 24.0);
                    return $"Fire burning {hearth.StreakDays:0} days in a row, {hearth.Level} stone(s).";
                case "status":
                    RealSky.FullMoonTonight(out var fm);
                    return $"Real full moon tonight: {(fm.utc != default ? fm.utc.ToString("yyyy-MM-dd HH:mm") + " UTC" : "no")}" +
                           $"{(fm.Eclipse ? $", ECLIPSE (umbral {fm.umbralMagnitude:0.00})" : "")}. Game moon {GameClock.MoonFullness:0.00} " +
                           $"(full at {gameFullMoon:0.00}). Meteorite year: {(save.midnightYear > 0 ? save.midnightYear.ToString() : "none")}. " +
                           $"Moon gift night: {save.moonNight ?? "none"}. Eclipse night: {save.eclipseNight ?? "none"}. " +
                           $"Marks: {save.marks.Count}.";
                default:
                    return "Use: rare midnight|moon|eclipse|eclipse+|ember [days]|status";
            }
        }

        /// <summary>Debug: forward to the next midnight with a full game moon (days jumped).</summary>
        private int FullMoonMidnight()
        {
            if (GameClock.IsNight && GameClock.MoonFullness >= gameFullMoon) return 0;
            var clock = FindAnyObjectByType<TimeOfDay>();
            if (clock == null) return 0;
            double today = System.Math.Floor(GameClock.TotalHours / 24.0);
            for (int day = 1; day <= 31; day++)
                if (GameClock.MoonFullnessAt((today + day) * 24.0) >= gameFullMoon) { clock.SetTime((today + day) * 24.0); return day - 1; }
            return 0;
        }

        private static LastEmber.Building.HearthStones NearestHearth(Vector3 from)
        {
            LastEmber.Building.HearthStones best = null;
            float bd = 100f;
            foreach (var h in FindObjectsByType<LastEmber.Building.HearthStones>(FindObjectsSortMode.None))
            {
                float d = (h.transform.position - from).sqrMagnitude;
                if (d < bd) { bd = d; best = h; }
            }
            return best;
        }
    }
}
