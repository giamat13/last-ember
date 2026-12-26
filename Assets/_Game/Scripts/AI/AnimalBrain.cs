using UnityEngine;
using UnityEngine.AI;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.World;

namespace LastEmber.AI
{
    /// <summary>
    /// Shared animal logic: health, senses, NavMesh movement helpers, sleeping when far from the player,
    /// and turning into a carcass on death. Species behaviour lives in subclasses (HareBrain, WolfBrain).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public abstract class AnimalBrain : MonoBehaviour, IDamageable
    {
        [SerializeField] protected AnimalDefinition definition;
        [Tooltip("Beyond this distance from the player the animal sleeps (no AI ticks).")]
        [SerializeField] private float sleepDistance = 110f;
        [SerializeField] private float thinkInterval = 0.1f;

        protected NavMeshAgent agent;
        protected AnimalSenses senses;
        protected Transform player;
        protected float health;
        protected Endurance endurance;
        private float thinkTimer;
        [Tooltip("Flames shown while it burns (built by PrototypeBuilder).")]
        [SerializeField] private ParticleSystem onFire;
        private float burnLeft;
        private Vector3 waterSpot;
        private bool hasWaterSpot;
        public bool IsBurning => burnLeft > 0f;
        protected bool restoring;
        [Tooltip("The drop of blood it leaves while it bleeds (set by PrototypeBuilder).")]
        [SerializeField] private BloodDrop bloodPrefab;
        private float bleedLeft, bleedSeverity;
        private Vector3 lastBlood;
        protected bool IsBleeding => bleedLeft > 0f;
        private float woundSkill = 1f;
        /// <summary>Speed share and endurance drain of a bleeding animal; 1 while it is not.</summary>
        protected float WoundSpeed => IsBleeding ? Mathf.Max(0.2f, 1f - (1f - definition.woundSpeedFactor) * woundSkill) : 1f;
        protected float WoundTire => IsBleeding ? 1f + (definition.woundTireFactor - 1f) * woundSkill : 1f;
        /// <summary>Host: a drop of blood was laid here (position, size). The network part sends it to guests.</summary>
        public static System.Action<Vector3, float> BloodLaid;

        public AnimalDefinition Definition => definition;
        public bool IsDead { get; private set; }
        private bool HasDeathClip => TryGetComponent<AnimalAnimator>(out _);
        public float Health01 => definition != null ? health / definition.health : 0f;
        public virtual float CurrentSpeed => agent != null && agent.enabled ? agent.velocity.magnitude : 0f;
        public bool IsAsleep { get; private set; }
        public bool IsTired => endurance != null && endurance.IsTired;
        /// <summary>Head down (grazing) or up, when the species decides it; null = the gait's own idle grazing.</summary>
        public virtual bool? HeadDown => null;

        /// <summary>Raised by the spawner to recycle the animal (pooling).</summary>
        public System.Action<AnimalBrain> Despawned;

        public void Setup(AnimalDefinition def) => definition = def;

        // Online (set by the network part). Host: the other players animals may go for, and how they get hurt.
        public static System.Func<System.Collections.Generic.IEnumerable<Transform>> OtherPlayers;
        public static System.Action<Transform, float, float, string> HurtOther;
        /// <summary>Guest: a hit on an animal shown from the host's game goes to the host.</summary>
        public static System.Action<AnimalBrain, HitInfo> HitRemote;

        /// <summary>Shown from the host's game: no thinking here, it only stands where the host says.</summary>
        public bool IsProxy { get; private set; }
        public float ProxySpeed { get; set; }
        private bool targetAlive;

        public void MakeProxy()
        {
            IsProxy = true;
            if (agent.enabled) agent.enabled = false;
            enabled = false;
        }

        protected virtual void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            All.Add(this);
        }

        /// <summary>Every animal object, shown ones included (pooled ones are inactive).</summary>
        public static readonly System.Collections.Generic.HashSet<AnimalBrain> All = new System.Collections.Generic.HashSet<AnimalBrain>();

        private void OnDestroy() => All.Remove(this);

        /// <summary>A shown animal takes its health from the host.</summary>
        public void ShowHealth(float health01) => health = health01 * definition.health;

        protected virtual void OnEnable()
        {
            health = definition.health;
            IsDead = false;
            IsTrapped = false;
            Douse();
            bleedLeft = 0f;
            woundSkill = 1f;
            StuckArrows = 0;
            foreach (var a in arrowModels) if (a != null) Destroy(a);
            arrowModels.Clear();
            if (bloodPrefab != null) BloodDrop.Default = bloodPrefab;
            endurance = new Endurance(definition.sprintSeconds, definition.recoverySeconds, definition.recoveredFraction);
            senses?.Dispose();
            senses = new AnimalSenses(definition, transform);
            agent.enabled = true;
            agent.speed = definition.walkSpeed;
            agent.angularSpeed = definition.turnSpeed;
            agent.acceleration = definition.runSpeed * 3f;
            agent.autoBraking = true;
            var carcass = GetComponent<Carcass>();
            if (carcass != null) carcass.enabled = false;
            living.Add(this);
            prey = null;
            PlayerHitAt = float.NegativeInfinity;
            huntRestUntil = 0.0;
            food = null;
            OnSpawned();
        }

        protected virtual void OnDisable()
        {
            living.Remove(this);
            senses?.Dispose();
            senses = null;
        }

        protected virtual void Update()
        {
            if (IsDead) return;
            if (burnLeft > 0f) { TickBurning(Time.deltaTime); return; }
            if (IsTrapped) return; // stuck in a pit: it can only wait
            // the nearest living player is the one it deals with (online there can be several)
            var local = PlayerContext.Local;
            Transform best = null;
            float bestSq = float.MaxValue, nearSq = float.MaxValue;
            if (local != null)
            {
                nearSq = (local.transform.position - transform.position).sqrMagnitude;
                bool spared = GameSession.LocalLearning && !(this is WolfBrain && GameSession.LocalWolvesTaught);
                if (!local.Vitals.IsDead && !GameSession.LocalAway && !spared) { best = local.transform; bestSq = nearSq; }
            }
            if (OtherPlayers != null)
                foreach (var other in OtherPlayers())
                {
                    if (other == null) continue;
                    float d = (other.position - transform.position).sqrMagnitude;
                    nearSq = Mathf.Min(nearSq, d);
                    if (d < bestSq) { best = other; bestSq = d; }
                }
            targetAlive = best != null;
            player = best != null ? best : local != null ? local.transform : null;
            senses.SetTarget(targetAlive ? player : null);

            float dist = targetAlive ? Mathf.Sqrt(bestSq) : player != null ? Vector3.Distance(transform.position, player.position) : float.MaxValue;
            IsAsleep = Mathf.Sqrt(nearSq) > sleepDistance;
            if (IsAsleep)
            {
                if (agent.hasPath) agent.ResetPath();
                return;
            }

            thinkTimer -= Time.deltaTime;
            if (thinkTimer > 0f) return;
            float dt = thinkInterval - thinkTimer;
            thinkTimer = thinkInterval;
            senses.Tick(dt);
            TickBleeding(dt);
            if (IsDead) return;
            Think(dt, dist);
        }

        protected bool PlayerDead => !targetAlive; // nobody alive (and not away) to go for

        /// <summary>The attack lands on the player it is going for, on this computer or another player's.</summary>
        protected bool HurtTarget(float damage, float shake)
        {
            LastAttackAt = Time.time;
            var local = PlayerContext.Local;
            if (local != null && player == local.transform)
            {
                local.Vitals.TakeDamage(damage, DamageType.Animal, definition.id);
                local.Look.Shake(shake);
                return true;
            }
            if (player == null || HurtOther == null) return false;
            HurtOther(player, damage, shake, definition.id);
            return true;
        }

        /// <summary>Health lost without a hit (bleeding); it dies at none left.</summary>
        protected void LoseHealth(float amount)
        {
            if (IsDead || amount <= 0f) return;
            health -= amount;
            if (health <= 0f) Die();
        }

        /// <summary>Stuck at the bottom of a pit (#69).</summary>
        public bool IsTrapped { get; private set; }
        private Vector3 pitEdge;

        /// <summary>Lets it out of the pit: back on the ground at the edge, free to run.</summary>
        public void Release()
        {
            if (!IsTrapped || IsDead) return;
            IsTrapped = false;
            transform.position = pitEdge;
            agent.enabled = true;
            agent.Warp(pitEdge);
        }

        /// <summary>Falls in: sunk into the ground, unable to move, and hurt by <paramref name="hurt"/> of its full health.</summary>
        public void Trap(Vector3 at, float depth, float hurt)
        {
            IsTrapped = true;
            pitEdge = at;
            if (agent.enabled) { agent.ResetPath(); agent.enabled = false; }
            transform.position = at + Vector3.down * Mathf.Min(depth, agent.height * 0.65f);
            LoseHealth(definition.health * hurt);
        }

        protected abstract void OnSpawned();
        protected abstract void Think(float dt, float distToPlayer);
        protected virtual void OnHurt(HitInfo hit) { }

        public void TakeHit(HitInfo hit)
        {
            if (IsDead) return;
            var local = PlayerContext.Local;
            bool mine = local != null && hit.Source != null && hit.Source.transform.IsChildOf(local.transform);
            if (mine) woundSkill = 1f + definition.hunterSkillWoundBonus * local.Skills.Model.Level01(Skill.Throwing);
            if (mine) { PlayerHitAt = Time.time; GameEvents.DamageDealt(Mathf.Min(hit.Damage, health)); }
            // shortcut: a co-op guest's kills are decided by the host and not counted; send them back if guests ask
            if (IsProxy) { HitRemote?.Invoke(this, hit); return; }
            if (hit.Arrow) StuckArrows++;
            if (mine && health <= hit.Damage) GameEvents.AnimalKilled(definition.id);
            health -= hit.Damage;
            PlayerAudio.PlayNamedAt(HurtSound, transform.position, 0.8f, 40f);
            if (health <= 0f) { Die(); return; }
            if (hit.Fire && definition.burnSeconds > 0f) { Ignite(); return; }
            senses.Alert(hit.Source != null ? hit.Source.transform.position : hit.Point - hit.Direction * 5f);
            if (!IsTrapped) { StartBleeding(hit); OnHurt(hit); }
        }

        /// <summary>Whole arrows in its body: whoever butchers it gets them back (#68).</summary>
        public int StuckArrows { get; set; }
        private readonly System.Collections.Generic.List<GameObject> arrowModels = new System.Collections.Generic.List<GameObject>();
        public void ShowArrow(GameObject model) => arrowModels.Add(model);

        // ---------- Wounds: a hurt animal bleeds, and the drops show where it ran ----------

        private void StartBleeding(HitInfo hit)
        {
            if (definition.bleedSecondsPerDamage <= 0f) return;
            bleedLeft += hit.Damage * definition.bleedSecondsPerDamage;
            bleedSeverity = Mathf.Max(bleedSeverity, Mathf.Clamp01(hit.Damage / (definition.health * 0.5f)));
        }

        private void TickBleeding(float dt)
        {
            if (bleedLeft <= 0f || IsDead) return;
            bleedLeft -= dt;
            if (bleedLeft <= 0f) bleedSeverity = 0f;
            // a light wound drips seldom and small, a heavy one leaves a clear trail
            float spacing = definition.bloodSpacing / Mathf.Lerp(0.5f, 1.5f, bleedSeverity);
            if (bloodPrefab != null && (transform.position - lastBlood).sqrMagnitude > spacing * spacing)
            {
                lastBlood = transform.position;
                float size = Mathf.Lerp(0.6f, 1.2f, bleedSeverity) * definition.bloodScale;
                var ctx = PlayerContext.Local;
                BloodDrop.Place(bloodPrefab, transform.position, ctx != null ? ctx.Skills.Model.Perception01 : 0f, size);
                BloodLaid?.Invoke(transform.position, size);
            }
            LoseHealth(definition.bleedHealthPerSecond * definition.health * dt);
        }

        /// <summary>Set alight: it runs to the nearest shallow water, the fire goes out there, then it carries on.</summary>
        private void Ignite()
        {
            burnLeft = definition.burnSeconds;
            if (onFire != null) onFire.Play();
            hasWaterSpot = FindWater(out waterSpot);
            if (hasWaterSpot && agent.enabled) { agent.speed = definition.runSpeed; agent.SetDestination(waterSpot); }
            PlayerAudio.PlayNamedAt(HurtSound, transform.position, 1f, 40f);
        }

        private string HurtSound => !string.IsNullOrEmpty(definition.hurtSound) ? definition.hurtSound : definition.predator ? "growl" : "squeak";

        private void TickBurning(float dt)
        {
            health -= definition.burnDamagePerSecond * dt;
            if (health <= 0f) { Douse(); Die(); return; }
            burnLeft -= dt;
            bool wet = RiverWater.DepthAt(transform.position) > 0.05f ||
                       (hasWaterSpot && (transform.position - waterSpot).sqrMagnitude < 1.5f * 1.5f);
            if (wet || burnLeft <= 0f)
            {
                Douse();
                // in and straight out again: back to the land it came from, then its usual self
                if (wet && agent.enabled) agent.SetDestination(transform.position - transform.forward * 6f);
                return;
            }
            if (!hasWaterSpot && agent.enabled && !agent.hasPath)
                agent.SetDestination(transform.position + Random.insideUnitSphere.normalized * 15f); // nowhere to go: runs about wildly
        }

        private void Douse()
        {
            burnLeft = 0f;
            if (onFire != null) onFire.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>The closest walkable spot at the water's edge, searched on a ring of directions.</summary>
        private bool FindWater(out Vector3 spot)
        {
            spot = default;
            if (!RiverWater.HasWater) return false;
            float best = float.MaxValue;
            for (float r = 6f; r <= definition.waterSearchRadius; r += 6f)
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6f;
                    var p = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    p.y = RiverWater.Level;
                    if (!NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) continue;
                    if (hit.position.y - RiverWater.Level > 0.3f) continue;
                    float d = (hit.position - transform.position).sqrMagnitude;
                    if (d < best) { best = d; spot = hit.position; }
                }
                if (best < float.MaxValue) return true;
            }
            return false;
        }

        protected virtual void Die()
        {
            IsDead = true;
            if (agent.enabled) { agent.ResetPath(); agent.enabled = false; }
            // dead in a pit: hauled up to the edge, where it can be butchered
            if (IsTrapped) { IsTrapped = false; transform.position = pitEdge; }
            // Fall on the side and become something to butcher (a rigged animal plays its Death clip instead).
            if (!HasDeathClip) transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 90f);
            transform.position += Vector3.up * 0.05f;
            var carcass = GetComponent<Carcass>();
            if (carcass == null) carcass = gameObject.AddComponent<Carcass>();
            carcass.enabled = true;
            carcass.Init(this);
            if (!restoring && !killedByAnimal) GameEvents.Message(Loc.Format("msg.killed", definition.Title));
            enabled = false;
        }

        /// <summary>Called by the carcass once it is butchered, or by the spawner.</summary>
        public void Despawn()
        {
            if (Despawned != null) Despawned(this);
            else Destroy(gameObject);
        }

        // ---------- Hunting other animals ----------

        protected static readonly System.Collections.Generic.List<AnimalBrain> living = new System.Collections.Generic.List<AnimalBrain>();
        private AnimalBrain prey;
        private float chaseLeft, eatLeft, lastPreyBite;
        private double huntRestUntil;
        private bool killedByAnimal, spooked;

        /// <summary>A predator is after it (called every think while it is close).</summary>
        protected virtual void OnChased(Vector3 from) { }

        private void BittenBy(AnimalBrain hunter, float strength = 1f)
        {
            PlayerAudio.PlayNamedAt(HurtSound, transform.position, 0.8f, 40f);
            killedByAnimal = true;
            LoseHealth(hunter.definition.attackDamage * strength);
            killedByAnimal = false;
            if (!IsDead) OnChased(hunter.transform.position);
        }

        /// <summary>When this player last struck it (Time.time): the tamed wolf joins in.</summary>
        public float PlayerHitAt { get; private set; }
        /// <summary>Host: a guest hit it.</summary>
        public void HitByGuest() => PlayerHitAt = Time.time;

        protected void Strike(AnimalBrain target, float strength = 1f)
        {
            LastAttackAt = Time.time;
            target.BittenBy(this, strength);
        }

        /// <summary>When it last bit, struck or shoved (AnimalAnimator plays the Attack clip).</summary>
        public float LastAttackAt { get; private set; } = -10f;

        protected void DropHunt() => prey = null;
        protected bool IsEating => prey != null && prey.IsDead && prey.gameObject.activeSelf;

        /// <summary>Chases and eats its prey. True while it is busy with that.</summary>
        protected bool TickHunt(float dt)
        {
            if (prey != null && !prey.gameObject.activeSelf) prey = null; // butchered, eaten up or put away
            if (prey == null)
            {
                if (GameClock.TotalHours < huntRestUntil || (prey = FindPrey()) == null) return false;
                chaseLeft = definition.huntChaseSeconds;
                eatLeft = definition.eatSeconds;
                spooked = false;
            }

            Vector3 to = prey.transform.position - transform.position; to.y = 0f;
            float dist = to.magnitude;
            float reach = definition.attackRange + prey.agent.radius;
            if (prey.IsDead)
            {
                if (dist > reach) { MoveTo(prey.transform.position, definition.walkSpeed * 2f); return true; }
                Stop();
                FaceTowards(prey.transform.position, dt);
                if ((eatLeft -= dt) > 0f) return true;
                prey.Despawn();
                EndHunt(definition.huntRestHours);
                return false;
            }

            if ((chaseLeft -= dt) <= 0f) { EndHunt(definition.huntRestHours * 0.25f); return false; }
            if (dist < definition.huntSpookDistance) spooked = true;
            if (spooked) prey.OnChased(transform.position);
            // creeps up until the prey is close enough to bolt, then runs it down
            MoveTo(prey.transform.position, spooked || dist < definition.huntSpookDistance * 2f ? definition.runSpeed : definition.walkSpeed);
            if (dist < reach && Time.time - lastPreyBite > definition.attackCooldown)
            {
                lastPreyBite = Time.time;
                prey.BittenBy(this);
            }
            return true;
        }

        private void EndHunt(float restHours)
        {
            prey = null;
            huntRestUntil = GameClock.TotalHours + restHours;
        }

        private AnimalBrain FindPrey()
        {
            if (definition.preyIds == null || definition.preyIds.Length == 0) return null;
            float rangeSq = definition.huntRange * definition.huntRange;
            // join a pack mate's hunt first
            foreach (var mate in living)
                if (mate != this && mate.definition == definition && mate.prey != null && mate.prey.gameObject.activeSelf &&
                    (mate.transform.position - transform.position).sqrMagnitude < rangeSq) return mate.prey;
            AnimalBrain best = null;
            foreach (var other in living)
            {
                if (System.Array.IndexOf(definition.preyIds, other.definition.id) < 0) continue;
                float d = (other.transform.position - transform.position).sqrMagnitude;
                if (d < rangeSq) { rangeSq = d; best = other; }
            }
            return best;
        }

        // ---------- Food on the ground ----------

        private const float FoodLookSeconds = 5f, FoodGiveUpSeconds = 60f;
        private WorldItem food;
        private float nextFoodLook, chewLeft, foodGiveUpAt;

        /// <summary>Walks to food lying about and eats it. True while it is busy with that.</summary>
        protected bool TickForage(float dt)
        {
            if (food != null && (food.count <= 0 || Time.time > foodGiveUpAt)) food = null;
            if (food == null)
            {
                if (Time.time < nextFoodLook) return false;
                nextFoodLook = Time.time + FoodLookSeconds;
                float bestSq = definition.foodSmellRange * definition.foodSmellRange;
                foreach (var w in WorldItem.Dropped)
                {
                    if (w == null || w.item == null || w.count <= 0 || !definition.Eats(w.item.id)) continue;
                    float d = (w.transform.position - transform.position).sqrMagnitude;
                    if (d < bestSq) { bestSq = d; food = w; }
                }
                if (food == null) return false;
                if (!MoveTo(food.transform.position, definition.walkSpeed * 1.3f)) { food = null; return false; }
                chewLeft = definition.foodEatSeconds;
                foodGiveUpAt = Time.time + FoodGiveUpSeconds;
            }
            Vector3 to = food.transform.position - transform.position; to.y = 0f;
            float reach = definition.attackRange;
            if (to.sqrMagnitude > reach * reach) { if (Arrived()) MoveTo(food.transform.position, definition.walkSpeed * 1.3f); return true; }
            Stop();
            if ((chewLeft -= dt) > 0f) return true;
            PlayerAudio.PlayNamedAt("eat", transform.position, 0.4f, 15f);
            food.count--;
            GameEvents.ItemTaken(food.netId, food.count);
            if (food.count <= 0) Destroy(food.gameObject);
            food = null;
            OnAte();
            return true;
        }

        /// <summary>It has just eaten something off the ground.</summary>
        protected virtual void OnAte() { }

        // ---------- Saving ----------

        public virtual AnimalSave Capture(string kind) => new AnimalSave
        {
            kind = kind, position = transform.position, yaw = transform.eulerAngles.y, health = health, dead = IsDead,
            diedAtHour = IsDead && TryGetComponent<Carcass>(out var c) ? c.DiedAtHour : 0.0,
            skinned = IsDead && TryGetComponent<Carcass>(out var sk) && sk.Skinned,
            arrows = StuckArrows,
            cut = IsDead && TryGetComponent<Carcass>(out var cc) ? cc.Progress : 0f,
        };

        /// <summary>Puts a freshly spawned animal back the way it was saved.</summary>
        public virtual void Restore(AnimalSave s)
        {
            StuckArrows = Mathf.Max(0, s.arrows);
            if (!s.dead)
            {
                health = Mathf.Clamp(s.health, 1f, definition.health);
                transform.rotation = Quaternion.Euler(0f, s.yaw, 0f);
                return;
            }
            restoring = true;
            Die();
            restoring = false;
            transform.SetPositionAndRotation(s.position, Quaternion.Euler(0f, s.yaw, HasDeathClip ? 0f : 90f));
            var carcass = GetComponent<Carcass>();
            carcass.DiedAtHour = s.diedAtHour;
            carcass.Skinned = s.skinned;
            carcass.Progress = Mathf.Clamp01(s.cut);
        }

        // ---------- Movement helpers ----------

        protected bool MoveTo(Vector3 target, float speed)
        {
            if (!agent.enabled || !agent.isOnNavMesh) return false;
            agent.speed = speed;
            if (NavMesh.SamplePosition(target, out var hit, 6f, NavMesh.AllAreas) &&
                (!RiverWater.HasWater || hit.position.y >= RiverWater.Level - 0.02f))
            {
                agent.SetDestination(hit.position);
                return true;
            }
            return false;
        }

        protected void Stop()
        {
            if (agent.enabled && agent.isOnNavMesh) agent.ResetPath();
        }

        protected bool Arrived(float tolerance = 0.6f) =>
            !agent.pathPending && (!agent.hasPath || agent.remainingDistance <= tolerance);

        protected Vector3 RandomPointAround(Vector3 center, float radius)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                Vector3 p = center + new Vector3(r.x, 0f, r.y);
                if (NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas) &&
                    (!RiverWater.HasWater || hit.position.y >= RiverWater.Level - 0.02f)) return hit.position;
            }
            return center;
        }

        protected void FaceTowards(Vector3 point, float dt)
        {
            Vector3 d = point - transform.position; d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), definition.turnSpeed * dt);
        }
    }
}
