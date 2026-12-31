using UnityEngine;
using LastEmber.Core;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>Counts what the local player does, for the statistics screen.</summary>
    public class StatsRecorder : MonoBehaviour, ISaveParticipant
    {
        // a longer move than this in one frame is a teleport, not walking
        private const float TeleportMetres = 5f;

        public static StatsRecorder Instance { get; private set; }
        public PlayerStats Stats { get; private set; } = new PlayerStats();

        private PlayerMotor motor;
        private Vector3 last;
        private bool asleep, night, hadFire;
        private float water;
        private readonly System.Collections.Generic.HashSet<string> told = new System.Collections.Generic.HashSet<string>();
        private bool quiet = true; // what was already earned at load is not news
        private float nextPaintingCheck;

        private void Awake()
        {
            Instance = this;
            var world = Resources.FindObjectsOfTypeAll<WorldGenSettings>();
            water = world.Length > 0 ? world[0].waterLevel : 0f;
        }

        public void Capture(SaveData data)
        {
            if (data.player != null) data.player.stats = Stats;
        }

        public void Restore(SaveData data)
        {
            Stats = data.player?.stats ?? new PlayerStats();
            Paintings.Current = Stats;
            told.Clear();
            quiet = true;
        }

        private void CheckPaintings()
        {
            if (Time.unscaledTime < nextPaintingCheck) return;
            nextPaintingCheck = Time.unscaledTime + 1f;
            Paintings.Current = Stats;
            if (GameClock.Season == Season.Winter) Stats.inWinter = true;
            else if (Stats.inWinter) { Stats.inWinter = false; Stats.winterSurvived = true; }
            foreach (var a in LastEmber.AI.AnimalBrain.All)
                if (a is LastEmber.AI.CompanionBrain wolf && wolf.Tamed && wolf.Mine) Stats.wolfTamed = true;
            foreach (var p in Paintings.All)
                if (Paintings.IsEarned(p, Stats) && told.Add(p.Id) && !quiet)
                    GameEvents.Message(Loc.Get("msg.painting"), MessageKind.Ambient);
            quiet = false;
        }

        private void OnEnable()
        {
            SaveService.Register(this);
            GameEvents.OnPlayerDied += OnDied;
            GameEvents.OnPlayerDamaged += OnDamaged;
            GameEvents.OnDamageDealt += OnDealt;
            GameEvents.OnAnimalKilled += OnKill;
            GameEvents.OnItemGained += OnGained;
            GameEvents.OnItemCrafted += OnCrafted;
            GameEvents.OnStructureBuilt += OnBuilt;
            GameEvents.OnFireLit += OnFire;
            GameEvents.OnPlayerAte += OnAte;
            GameEvents.OnPlayerDrank += OnDrank;
            GameEvents.OnPlayerIll += OnIll;
            GameEvents.OnTeaDrunk += OnTea;
            GameEvents.OnPersonJoined += OnJoined;
            GameEvents.OnTraded += OnTraded;
            GameEvents.OnNightStarted += OnNight;
            GameEvents.OnDayStarted += OnDay;
        }

        private void OnDisable()
        {
            SaveService.Unregister(this);
            GameEvents.OnPlayerDied -= OnDied;
            GameEvents.OnPlayerDamaged -= OnDamaged;
            GameEvents.OnDamageDealt -= OnDealt;
            GameEvents.OnAnimalKilled -= OnKill;
            GameEvents.OnItemGained -= OnGained;
            GameEvents.OnItemCrafted -= OnCrafted;
            GameEvents.OnStructureBuilt -= OnBuilt;
            GameEvents.OnFireLit -= OnFire;
            GameEvents.OnPlayerAte -= OnAte;
            GameEvents.OnPlayerDrank -= OnDrank;
            GameEvents.OnPlayerIll -= OnIll;
            GameEvents.OnTeaDrunk -= OnTea;
            GameEvents.OnPersonJoined -= OnJoined;
            GameEvents.OnTraded -= OnTraded;
            GameEvents.OnNightStarted -= OnNight;
            GameEvents.OnDayStarted -= OnDay;
            if (motor != null) motor.Jumped -= OnJumped;
        }

        private void Update()
        {
            var ctx = PlayerContext.Local;
            if (ctx == null || ctx.Vitals.IsDead) return;
            if (motor != ctx.Motor)
            {
                if (motor != null) motor.Jumped -= OnJumped;
                motor = ctx.Motor;
                motor.Jumped += OnJumped;
                last = motor.transform.position;
            }

            var at = motor.transform.position;
            var step = at - last;
            last = at;
            var game = GameManager.Instance;
            if (game == null || !game.WorldReady || game.Paused) return;

            CheckPaintings();
            Stats.secondsPlayed += Time.unscaledDeltaTime;
            Stats.longestDays = Mathf.Max(Stats.longestDays, game.DaysSurvived + 1);
            if (ctx.Asleep && !asleep) Stats.sleeps++;
            asleep = ctx.Asleep;
            if (night && ctx.Vitals.NearFire) hadFire = true;
            Stats.coldest = Mathf.Min(Stats.coldest, ctx.Vitals.AmbientTemperature);
            Stats.highest = Mathf.Max(Stats.highest, at.y - water);
            if (Stats.hasCamp)
                Stats.farthest = Mathf.Max(Stats.farthest, Vector2.Distance(new Vector2(at.x, at.z), new Vector2(Stats.campX, Stats.campZ)));

            step.y = 0f;
            float metres = step.magnitude;
            if (metres > TeleportMetres) return;
            if (motor.IsSwimming) Stats.swum += metres;
            else if (motor.IsSprinting) Stats.ran += metres;
            else if (motor.IsCrouching) Stats.sneaked += metres;
            else Stats.walked += metres;
        }

        private void OnDied()
        {
            Stats.deaths++;
            Stats.inWinter = false; // that winter was not survived
            var ctx = PlayerContext.Local;
            if (ctx != null && ctx.Vitals.LastDamageType == DamageType.Animal)
                PlayerStats.Add(Stats.killedBy, ctx.Vitals.LastAttacker);
        }

        private void OnDamaged(float amount, DamageType type) => Stats.damageTaken += amount;
        private void OnDealt(float amount) => Stats.damageDealt += amount;
        private void OnKill(string animalId) => PlayerStats.Add(Stats.kills, animalId);
        private void OnGained(string itemId, int count) => PlayerStats.Add(Stats.collected, itemId, count);
        private void OnCrafted(string id) => PlayerStats.Add(Stats.made, id);
        private void OnBuilt(StructureSave s) => Stats.built++;
        private void OnFire(Vector3 at)
        {
            Stats.firesLit++;
            Stats.campX = at.x; Stats.campZ = at.z; Stats.hasCamp = true;
        }
        private void OnIll() => Stats.illnesses++;
        private void OnTea() => Stats.teas++;
        private void OnJoined() => Stats.joined++;
        private void OnTraded() => Stats.swaps++;
        // only a night seen from its start counts
        private void OnNight() { night = true; hadFire = false; }
        private void OnDay() { if (night && !hadFire) Stats.nightsWithoutFire++; night = false; }
        private void OnAte() => Stats.meals++;
        private void OnDrank() => Stats.drinks++;
        private void OnJumped() => Stats.jumps++;
    }
}
