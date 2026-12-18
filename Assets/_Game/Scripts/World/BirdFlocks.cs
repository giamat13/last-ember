using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// Small flocks of birds sitting on the ground near the player (#93). Walk up to one and it bursts into the air,
    /// away from you. Pure decoration: nothing is saved, and flocks come and go with where you are.
    /// </summary>
    public class BirdFlocks : MonoBehaviour
    {
        [Tooltip("One prefab per species; each flock is one species.")]
        [SerializeField] private Bird[] kinds;
        [SerializeField] private int maxFlocks = 4;
                [Tooltip("A new flock sits this far (m) from the player.")]
        [SerializeField] private Vector2 spawnDistance = new Vector2(25f, 60f);
        [Tooltip("A flock this far (m) away is dropped (and a new one may appear near you).")]
        [SerializeField] private float dropDistance = 110f;
        [SerializeField] private float checkInterval = 4f;
        [Range(0f, 1f)] [SerializeField] private float spawnChance = 0.5f;
        [Tooltip("Share of the usual flocks left in winter.")]
        [Range(0f, 1f)] [SerializeField] private float winterScale = 0.25f;
        [Tooltip("Spread (m) of a flock on the ground.")]
        [SerializeField] private float flockRadius = 1.6f;
        [Header("In the sky")]
        [Tooltip("Flocks crossing the sky at once (daytime only).")]
        [SerializeField] private int maxSkyFlocks = 2;
        [Range(0f, 1f)] [SerializeField] private float skyChance = 0.25f;
        [SerializeField] private Vector2 skyStartDistance = new Vector2(90f, 140f);
        [Tooltip("Height (m) above the player.")]
        [SerializeField] private Vector2 skyHeight = new Vector2(22f, 45f);
        [SerializeField] private Vector2 skySpeed = new Vector2(7f, 11f);
        [Tooltip("How far (m) to the side of the player the line passes.")]
        [SerializeField] private float skyMissDistance = 50f;
        [Tooltip("Seen from far below, so the birds are drawn this many times bigger.")]
        [SerializeField] private float skySizeFactor = 2.5f;
        [Header("Scaring")]
        [SerializeField] private float alarmDistance = 14f;
        [Tooltip("From this many times the alarm distance the flock freezes and stares at you.")]
        [SerializeField] private float alertFactor = 1.8f;
        [Tooltip("Alarm distance factor when crouching (sneaking up on them).")]
        [SerializeField] private float crouchFactor = 0.5f;
        [Tooltip("Alarm distance factor when sprinting.")]
        [SerializeField] private float sprintFactor = 1.6f;
        [Tooltip("The birds of a flock take off within this many seconds of each other.")]
        [SerializeField] private float takeOffSpread = 0.4f;
        [SerializeField] private float wingSoundVolume = 0.5f;

        private sealed class Flock
        {
            public Vector3 center;
            public readonly List<Bird> birds = new List<Bird>();
            public bool scared, alert;
            public int flying;
        }

        private readonly List<Flock> flocks = new List<Flock>();
        private Stack<Bird>[] pools;
        private float nextCheck;
        private int skyBirds;

        /// <summary>How close (m) the player may come before a flock takes off.</summary>
        public static float AlarmDistance(float baseDistance, bool crouching, bool sprinting, float crouchFactor, float sprintFactor) =>
            baseDistance * (crouching ? crouchFactor : sprinting ? sprintFactor : 1f);

        /// <summary>Flocks allowed at once: none at night, few in winter.</summary>
        public static int AllowedFlocks(int max, bool night, Season season, float winterScale) =>
            night ? 0 : season == Season.Winter ? Mathf.FloorToInt(max * winterScale) : max;

        private void Update()
        {
            var ctx = PlayerContext.Local;
            if (ctx == null || kinds == null || kinds.Length == 0) return;
            var player = ctx.transform.position;

            float alarm = AlarmDistance(alarmDistance, ctx.Motor.IsCrouching, ctx.Motor.IsSprinting, crouchFactor, sprintFactor);
            for (int i = flocks.Count - 1; i >= 0; i--)
            {
                var flock = flocks[i];
                float d = Flat(flock.center - player);
                if (!flock.scared && d < alarm) Scare(flock, player);
                else if (!flock.scared && d > dropDistance) { Drop(flock); flocks.RemoveAt(i); }
                else if (flock.scared && flock.flying <= 0) flocks.RemoveAt(i);
                else if (!flock.scared) SetAlert(flock, d < alarm * alertFactor, player);
            }

            if (Time.time < nextCheck) return;
            nextCheck = Time.time + checkInterval;
            if (flocks.Count < AllowedFlocks(maxFlocks, GameClock.IsNight, GameClock.Season, winterScale) && Random.value < spawnChance)
                TrySpawn(player);
            if ((!GameClock.IsNight || RareEvents.AnimalsUneasy) && skyBirds < maxSkyFlocks * birdsInSky && Random.value < skyChance)
                SpawnSky(player);
        }

        private const int birdsInSky = 5;

        /// <summary>A small flock crosses the sky in a line past the player and is gone.</summary>
        private void SpawnSky(Vector3 player)
        {
            int kind = PickKind();
            float angle = Random.value * Mathf.PI * 2f;
            var from = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Random.Range(skyStartDistance.x, skyStartDistance.y);
            var side = Vector3.Cross(Vector3.up, from).normalized * Random.Range(-skyMissDistance, skyMissDistance);
            var dir = (-from + side).normalized;
            float speed = Random.Range(skySpeed.x, skySpeed.y);
            float seconds = from.magnitude * 2.2f / speed;
            float height = Random.Range(skyHeight.x, skyHeight.y);
            int count = Mathf.Min(birdsInSky, Random.Range(kinds[kind].FlockSize.x, kinds[kind].FlockSize.y + 1));
            for (int i = 0; i < count; i++)
            {
                var bird = Pool(kind).Count > 0 ? Pool(kind).Pop() : Make(kind);
                var at = player + from + Random.insideUnitSphere * 5f;
                at.y = player.y + height + Random.Range(-3f, 3f);
                bird.Cruise(at, dir, speed * Random.Range(0.92f, 1.08f), seconds, skySizeFactor);
                skyBirds++;
            }
        }

        private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        private void TrySpawn(Vector3 player)
        {
            var world = WorldStreamer.Instance;
            if (world == null) return;
            float angle = Random.value * Mathf.PI * 2f;
            float dist = Random.Range(spawnDistance.x, spawnDistance.y);
            var at = player + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * dist;
            at.y = world.GroundHeight(at);
            if (RiverWater.HasWater && at.y < RiverWater.Level + 0.15f) return; // not in the water or its mud

            Spawn(at, world);
        }

        private void Spawn(Vector3 at, WorldStreamer world)
        {
            int kind = PickKind();
            var flock = new Flock { center = at };
            int count = Random.Range(kinds[kind].FlockSize.x, kinds[kind].FlockSize.y + 1);
            for (int i = 0; i < count; i++)
            {
                var p = at + new Vector3(Random.insideUnitCircle.x, 0f, Random.insideUnitCircle.y) * flockRadius;
                p.y = world.GroundHeight(p);
                var bird = Pool(kind).Count > 0 ? Pool(kind).Pop() : Make(kind);
                bird.Perch(p, Random.value * 360f);
                flock.birds.Add(bird);
            }
            flocks.Add(flock);
        }

        private void SetAlert(Flock flock, bool alert, Vector3 threat)
        {
            if (alert == flock.alert) return;
            flock.alert = alert;
            foreach (var bird in flock.birds) { if (alert) bird.Alert(threat); else bird.Relax(); }
        }

        private Stack<Bird> Pool(int kind)
        {
            if (pools == null || pools.Length != kinds.Length) pools = System.Array.ConvertAll(kinds, _ => new Stack<Bird>());
            return pools[kind];
        }

        /// <summary>A random species by weight; cold-north birds only in autumn and winter.</summary>
        private int PickKind()
        {
            bool cold = GameClock.Season == Season.Autumn || GameClock.Season == Season.Winter;
            float total = 0f;
            foreach (var k in kinds) if (!k.ColdOnly || cold) total += k.Weight;
            float r = Random.value * total;
            for (int i = 0; i < kinds.Length; i++)
            {
                if (kinds[i].ColdOnly && !cold) continue;
                if ((r -= kinds[i].Weight) <= 0f) return i;
            }
            return 0;
        }

        private Bird Make(int kind)
        {
            var bird = Instantiate(kinds[kind], transform);
            bird.Kind = kind;
            bird.Finished = b => OnLanded(b);
            bird.Died = OnDied;
            bird.Gone = b => { b.Recycle(); Pool(b.Kind).Push(b); };
            bird.Ground = p => WorldStreamer.Instance != null ? WorldStreamer.Instance.GroundHeight(p) : p.y;
            return bird;
        }

        private void Scare(Flock flock, Vector3 threat)
        {
            flock.scared = true;
            flock.flying = flock.birds.Count;
            foreach (var bird in flock.birds) bird.TakeOff(threat, Random.value * takeOffSpread);
            PlayerAudio.PlayNamedAt("wings", flock.center, wingSoundVolume, 40f);
        }

        private void OnLanded(Bird bird)
        {
            if (bird.IsSky) { skyBirds = Mathf.Max(0, skyBirds - 1); Pool(bird.Kind).Push(bird); return; }
            Pool(bird.Kind).Push(bird);
            foreach (var flock in flocks)
                if (flock.birds.Contains(bird)) { flock.flying--; return; }
        }

        private void OnDied(Bird bird, bool wasFlying)
        {
            foreach (var flock in flocks)
                if (flock.birds.Remove(bird))
                {
                    if (wasFlying) flock.flying--;
                    // the rest of a flock still sitting bolt when one of them is hit
                    if (!flock.scared && ctxPosition(out var at)) Scare(flock, at);
                    return;
                }
        }

        private static bool ctxPosition(out Vector3 at)
        {
            var ctx = PlayerContext.Local;
            at = ctx != null ? ctx.transform.position : default;
            return ctx != null;
        }

        /// <summary>Debug (spawn bird): a flock sits at the point.</summary>
        public bool TrySpawnDebug(Vector3 target, out string error)
        {
            error = null;
            var world = WorldStreamer.Instance;
            if (world == null || kinds == null || kinds.Length == 0) { error = "no world or bird prefab"; return false; }
            target.y = world.GroundHeight(target);
            Spawn(target, world);
            return true;
        }

        private void Drop(Flock flock)
        {
            foreach (var bird in flock.birds) { bird.Recycle(); Pool(bird.Kind).Push(bird); }
        }
    }
}
