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
        [SerializeField] private Bird birdPrefab;
        [SerializeField] private int maxFlocks = 4;
        [SerializeField] private Vector2Int birdsPerFlock = new Vector2Int(3, 6);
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
        private readonly Stack<Bird> pool = new Stack<Bird>();
        private float nextCheck;

        /// <summary>How close (m) the player may come before a flock takes off.</summary>
        public static float AlarmDistance(float baseDistance, bool crouching, bool sprinting, float crouchFactor, float sprintFactor) =>
            baseDistance * (crouching ? crouchFactor : sprinting ? sprintFactor : 1f);

        /// <summary>Flocks allowed at once: none at night, few in winter.</summary>
        public static int AllowedFlocks(int max, bool night, Season season, float winterScale) =>
            night ? 0 : season == Season.Winter ? Mathf.FloorToInt(max * winterScale) : max;

        private void Update()
        {
            var ctx = PlayerContext.Local;
            if (ctx == null || birdPrefab == null) return;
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

            var flock = new Flock { center = at };
            int count = Random.Range(birdsPerFlock.x, birdsPerFlock.y + 1);
            for (int i = 0; i < count; i++)
            {
                var p = at + new Vector3(Random.insideUnitCircle.x, 0f, Random.insideUnitCircle.y) * flockRadius;
                p.y = world.GroundHeight(p);
                var bird = pool.Count > 0 ? pool.Pop() : Make();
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

        private Bird Make()
        {
            var bird = Instantiate(birdPrefab, transform);
            bird.Finished = b => OnLanded(b);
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
            pool.Push(bird);
            foreach (var flock in flocks)
                if (flock.birds.Contains(bird)) { flock.flying--; return; }
        }

        private void Drop(Flock flock)
        {
            foreach (var bird in flock.birds) { bird.Recycle(); pool.Push(bird); }
        }
    }
}
