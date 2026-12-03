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

        private readonly List<Fish> alive = new List<Fish>();
        private readonly Dictionary<FishDefinition, Stack<Fish>> pools = new Dictionary<FishDefinition, Stack<Fish>>();
        private float timer;
        private int groundMask;

        public IReadOnlyList<Fish> Alive => alive;

        /// <summary>A species for this season, weighted by abundance; null when none swims now. r01 in [0,1).</summary>
        public static FishDefinition PickSpecies(IList<FishDefinition> all, Season season, float r01)
        {
            float total = 0f;
            foreach (var f in all) if (f != null && f.InSeason(season)) total += Mathf.Max(0f, f.abundance);
            if (total <= 0f) return null;
            float x = r01 * total;
            foreach (var f in all)
            {
                if (f == null || !f.InSeason(season)) continue;
                x -= Mathf.Max(0f, f.abundance);
                if (x < 0f) return f;
            }
            return null;
        }

        private void Awake() => groundMask = ~LayerMask.GetMask("Water", "Player", "FirstPerson", "Animal");

        private void Update()
        {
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

        private void TrySpawnSchool(Vector3 around, Season season)
        {
            var def = PickSpecies(species, season, Random.value);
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
