using UnityEngine;
using LastEmber.Core;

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
        private bool asleep;

        private void Awake() => Instance = this;

        public void Capture(SaveData data)
        {
            if (data.player != null) data.player.stats = Stats;
        }

        public void Restore(SaveData data) => Stats = data.player?.stats ?? new PlayerStats();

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

            Stats.secondsPlayed += Time.unscaledDeltaTime;
            Stats.longestDays = Mathf.Max(Stats.longestDays, game.DaysSurvived + 1);
            if (ctx.Asleep && !asleep) Stats.sleeps++;
            asleep = ctx.Asleep;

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
        private void OnFire(Vector3 at) => Stats.firesLit++;
        private void OnAte() => Stats.meals++;
        private void OnDrank() => Stats.drinks++;
        private void OnJumped() => Stats.jumps++;
    }
}
