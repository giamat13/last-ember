using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.World;

namespace LastEmber.AI
{
    /// <summary>
    /// Keeps schools of fish in the river around the player. Which species swim depends on the season
    /// (each has its own spawning run; a few live there all year). Fish are pooled and not saved:
    /// the river refills from the season after loading.
    /// </summary>
    public class FishSpawner : MonoBehaviour
    {
        [SerializeField] private FishDefinition[] species;
        [SerializeField] private int maxFish = 14;
        [SerializeField] private float minSpawnDistance = 16f;
        [SerializeField] private float maxSpawnDistance = 45f;
        [SerializeField] private float despawnDistance = 60f;
        [SerializeField] private float checkInterval = 1.5f;
        [SerializeField] private int spotTries = 8;

        [Header("Signs in the water")]
        [Tooltip("Rings where a fish touches the surface; a splash where one leaps. Fished by reading the water.")]
        [SerializeField] private ParticleSystem ripplePrefab;
        [SerializeField] private ParticleSystem splashPrefab;
        [Tooltip("Real seconds between two signs (random in this range).")]
        [SerializeField] private Vector2 signSeconds = new Vector2(3f, 9f);
        [SerializeField] private float signRange = 40f;
        [SerializeField] private float splashVolume = 0.6f;

        private readonly List<Fish> alive = new List<Fish>();
        private readonly Dictionary<FishDefinition, Stack<Fish>> pools = new Dictionary<FishDefinition, Stack<Fish>>();
        private float timer, nextSign;
        private ParticleSystem ripples, splashes;
        private int groundMask;

        public IReadOnlyList<Fish> Alive => alive;
        public IList<FishDefinition> Species => species;

        /// <summary>
        /// A species for this season and water (lake true = still water, false = river, null = either), weighted by
        /// abundance; null when none swims there now. r01 in [0,1). In a bog only bog species swim.
        /// </summary>
        public static FishDefinition PickSpecies(IList<FishDefinition> all, Season season, float r01, bool? lake = null, bool bog = false)
        {
            float total = 0f;
            foreach (var f in all) if (f != null && f.InSeason(season) && f.LivesIn(lake, bog)) total += Mathf.Max(0f, f.abundance);
            if (total <= 0f) return null;
            float x = r01 * total;
            foreach (var f in all)
            {
                if (f == null || !f.InSeason(season) || !f.LivesIn(lake, bog)) continue;
                x -= Mathf.Max(0f, f.abundance);
                if (x < 0f) return f;
            }
            return null;
        }

        private void Awake()
        {
            groundMask = ~LayerMask.GetMask("Water", "Player", "FirstPerson", "Animal");
            ripples = MakeEffect(ripplePrefab);
            splashes = MakeEffect(splashPrefab);
        }

        private ParticleSystem MakeEffect(ParticleSystem prefab)
        {
            if (prefab == null) return null;
            var ps = Instantiate(prefab, transform);
            ps.Play();
            return ps;
        }

        private void Update()
        {
            if (Time.time >= nextSign) ShowSign();
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = checkInterval;
            var player = PlayerContext.Local;
            if (player == null || !RiverWater.HasWater || species == null) return;
            Vector3 pp = player.transform.position;

            var season = GameClock.Season;
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                var f = alive[i];
                if (f == null) { alive.RemoveAt(i); continue; }
                Vector3 d = f.transform.position - pp; d.y = 0f;
                // a run ends with its season, but never under the player's eyes
                if (d.magnitude > despawnDistance || (!f.Definition.InSeason(season) && d.magnitude > minSpawnDistance))
                    f.Despawn();
            }

            if (alive.Count < maxFish) TrySpawnSchool(pp, season);
        }

        /// <summary>A random fish near the player rises: a ring on the surface, sometimes a leap with a splash.</summary>
        private void ShowSign()
        {
            nextSign = Time.time + Random.Range(signSeconds.x, signSeconds.y);
            var player = PlayerContext.Local;
            if (player == null || alive.Count == 0) return;
            var f = alive[Random.Range(0, alive.Count)];
            if (f == null || f.Jumping || (f.transform.position - player.transform.position).sqrMagnitude > signRange * signRange) return;
            if (Random.value < f.Definition.jumpChance && f.Jump()) Splash(f.transform.position, 0.6f);
            else Emit(ripples, f.transform.position, Random.Range(1, 3));
        }

        private void Splash(Vector3 p, float size)
        {
            Emit(splashes, p, Mathf.RoundToInt(16 * size));
            Emit(ripples, p, 3);
            PlayerAudio.PlayNamedAt("step_water", p, splashVolume * size);
        }

        private static void Emit(ParticleSystem ps, Vector3 p, int count)
        {
            if (ps == null || RiverWater.Frozen) return;
            ps.transform.position = new Vector3(p.x, RiverWater.Level + 0.01f, p.z);
            ps.Emit(count);
        }

        private void TrySpawnSchool(Vector3 around, Season season)
        {
            // shortcut: the player's spot decides lake or river for the school; a river mouth may mix them a little
            var def = PickSpecies(species, season, Random.value, RiverWater.IsLakeAt(around), RiverWater.IsBogAt(around));
            if (def == null || def.prefab == null) return;
            for (int t = 0; t < spotTries; t++)
            {
                var c = Random.insideUnitCircle.normalized * Random.Range(minSpawnDistance, maxSpawnDistance);
                var spot = around + new Vector3(c.x, 0f, c.y);
                if (!WaterAt(spot, def.minDepth, out var bed)) continue;
                int n = Random.Range(def.schoolSize.x, def.schoolSize.y + 1);
                for (int k = 0; k < n && alive.Count < maxFish; k++)
                {
                    var o = Random.insideUnitCircle * 1.5f;
                    var p = spot + new Vector3(o.x, 0f, o.y);
                    if (!WaterAt(p, def.minDepth, out var b)) continue;
                    p.y = (b + RiverWater.Level) * 0.5f;
                    Spawn(def, p);
                }
                return;
            }
        }

        /// <summary>
        /// Debug: a school in the water nearest to a point (rings out to searchRadius). Species by id, or any in
        /// season ("fish"), or any species at all when none is in season.
        /// </summary>
        /// <summary>"fish" plus every species id, for the debug spawn command.</summary>
        public IEnumerable<string> DebugIds
        {
            get { yield return "fish"; foreach (var s in species) if (s != null) yield return s.id; }
        }

        public bool TrySpawnDebug(string id, Vector3 near, float searchRadius, out string error)
        {
            error = null;
            if (!RiverWater.HasWater) { error = "There is no water in this world."; return false; }
            FishDefinition def = null;
            if (id == "fish") def = PickSpecies(species, GameClock.Season, Random.value) ?? species[Random.Range(0, species.Length)];
            else foreach (var s in species) if (s != null && (s.id == id || s.id == "fish_" + id)) def = s;
            if (def == null || def.prefab == null) { error = "Unknown fish."; return false; }
            for (float r = 0f; r <= searchRadius; r += 2f)
                for (int a = 0; a < (r == 0f ? 1 : 16); a++)
                {
                    var p = near + Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward * r;
                    if (!WaterAt(p, def.minDepth, out var bed)) continue;
                    int n = Random.Range(def.schoolSize.x, def.schoolSize.y + 1);
                    for (int k = 0; k < n; k++)
                    {
                        var o = Random.insideUnitCircle * 1f;
                        var q = p + new Vector3(o.x, 0f, o.y);
                        if (!WaterAt(q, def.minDepth, out var b)) q = p;
                        else bed = b;
                        q.y = Mathf.Max(bed + 0.1f, RiverWater.Level - def.cruiseDepth);
                        Spawn(def, q);
                    }
                    return true;
                }
            error = "No water deep enough nearby.";
            return false;
        }

        private bool WaterAt(Vector3 p, float minDepth, out float bed)
        {
            bed = 0f;
            var from = new Vector3(p.x, RiverWater.Level + 2f, p.z);
            if (!Physics.Raycast(from, Vector3.down, out var hit, 80f, groundMask, QueryTriggerInteraction.Ignore)) return false;
            bed = hit.point.y;
            return RiverWater.Level - bed >= minDepth;
        }

        private void Spawn(FishDefinition def, Vector3 pos)
        {
            if (!pools.TryGetValue(def, out var pool)) pools[def] = pool = new Stack<Fish>();
            Fish f = pool.Count > 0 ? pool.Pop() : Instantiate(def.prefab, transform);
            f.gameObject.SetActive(true);
            f.Despawned = Recycle;
            f.Landed = x => Splash(x.transform.position, 1f);
            f.Spawn(def, pos);
            alive.Add(f);
        }

        private void Recycle(Fish f)
        {
            alive.Remove(f);
            f.gameObject.SetActive(false);
            if (f.Definition != null)
            {
                if (!pools.TryGetValue(f.Definition, out var pool)) pools[f.Definition] = pool = new Stack<Fish>();
                pool.Push(f);
            }
        }
    }
}
