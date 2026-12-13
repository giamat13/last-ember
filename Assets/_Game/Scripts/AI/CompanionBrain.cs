using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.Survival;
using LastEmber.World;
using LastEmber.Net;

namespace LastEmber.AI
{
    /// <summary>
    /// The orphaned wolf pup (#78). Fed meat from the hand on a few different days, it grows into a wolf that follows you
    /// (or stays to guard a place), hunts hares and brings you the meat, catches the scent of game, finishes what you wound and warns of predators.
    /// </summary>
    public class CompanionBrain : AnimalBrain, IInteractable
    {
        public const float PupScale = 0.5f;
        [SerializeField] private float grownScale = 0.95f;
        [SerializeField] private float growDays = 6f;
        [SerializeField] private float warnRange = 30f;
        [SerializeField] private float guardRange = 10f;
        [SerializeField] private float helpRange = 40f;
        [SerializeField] private float scentRange = 40f;
        [SerializeField] private float perceptionRangeBonus = 0.5f; // your keen senses read its signs from farther off
        [SerializeField] private float woundedMemory = 30f;
        [SerializeField] private float warnEvery = 30f;
        [SerializeField] private float scentEvery = 90f;
        [SerializeField] private float catchUpDistance = 50f;

        [SerializeField] private ItemDefinition meat;

        private int fedDays, lastFedDay, tamedDay;
        private double nextHunt; // game hours
        private AnimalBrain quarry;
        private float chaseUntil;
        private bool carrying;
        private float nextWarn, nextScent, lastStrike;
        private Vector3 post;

        [SerializeField] private float swimSpeed = 3f;
        [SerializeField] private float swimDepth = 0.55f; // how deep its feet hang while paddling (grown wolf)

        [Header("Needs and skills")]
        [SerializeField] private float appetitePerHour = 2f; // full to starving in about two days
        [SerializeField] private float hungryAt = 70f;
        [SerializeField] private float meatFills = 40f;
        [SerializeField] private float mendPerHour = 4f;
        [SerializeField] private float starvePerHour = 1.5f;
        [SerializeField] private float xpPerLevel = 20f;
        [SerializeField] private float speedPerLevel = 0.03f;
        [SerializeField] private float staminaPerLevel = 0.1f;
        [SerializeField] private float bitePerLevel = 0.08f;
        [SerializeField] private float nosePerLevel = 0.05f;

        private float appetite, runXp, huntXp, scentXp;
        private double needsHour;
        private bool hungerTold;

        public const int MaxLevel = 10;
        public static int LevelOf(float xp, float perLevel) => Mathf.Min(MaxLevel, (int)(xp / perLevel));
        public int Running => LevelOf(runXp, xpPerLevel);
        public int Hunting => LevelOf(huntXp, xpPerLevel);
        public int Scent => LevelOf(scentXp, xpPerLevel);
        public float Fed => 100f - appetite;
        public float Stamina => endurance.Level;
        public bool Hungry => appetite >= hungryAt;
        private float Nose => 1f + nosePerLevel * Scent;
        private float RunSpeed => definition.runSpeed * (1f + speedPerLevel * Running) * (Tamed ? 1f : 0.7f) * (Hungry ? 0.8f : 1f);
        /// <summary>Flat out: faster than a run, while its breath lasts.</summary>
        private float SprintSpeed => endurance.IsTired || Hungry ? Mathf.Min(RunSpeed, definition.tiredRunSpeed) : RunSpeed;

        public void SetHealth(float value) => health = Mathf.Clamp(value, 1f, definition.health);
        public float Health => health;
        public void SetFed(float value) => appetite = 100f - Mathf.Clamp(value, 0f, 100f);

        private void TickNeeds()
        {
            double now = GameClock.TotalHours;
            float hours = (float)System.Math.Max(0.0, now - needsHour);
            needsHour = now;
            if (fedDays == 0) return;
            appetite = Mathf.Min(100f, appetite + appetitePerHour * hours);
            // well fed it mends; starving it wastes away, though hunger alone never kills it
            if (!Hungry) health = Mathf.Min(definition.health, health + mendPerHour * hours);
            else if (appetite >= 100f) health = Mathf.Max(Mathf.Min(health, definition.health * 0.1f), health - starvePerHour * hours);
            if (Hungry && !hungerTold) GameEvents.Message(Loc.Get("msg.pup.hungry"), MessageKind.Denied);
            hungerTold = Hungry;
        }

        private void Eat()
        {
            appetite = Mathf.Max(0f, appetite - meatFills);
            health = Mathf.Min(definition.health, health + definition.health * 0.15f);
            PlayerAudio.PlayNamedAt("eat", transform.position, 0.6f, 15f);
        }

        private bool swimming;
        private float paddle;
        private AnimalBrain sicAnimal;
        private Transform sicPlayer;

        public bool Tamed => tamedDay > 0;
        public bool Stays { get; private set; }
        public bool Sits { get; private set; }
        /// <summary>Told not to attack: it only warns.</summary>
        public bool Calm { get; private set; }
        public bool Follows => fedDays > 0 && !Stays && !Sits;
        public bool IsSwimming => swimming;
        public override float CurrentSpeed => swimming ? paddle : base.CurrentSpeed;

        public enum Order { Follow, Sit, Guard }

        public void Obey(Order order)
        {
            Stays = order == Order.Guard;
            Sits = order == Order.Sit;
            sicAnimal = null; sicPlayer = null; quarry = null;
            post = transform.position;
            Stop();
            GameEvents.Message(Loc.Get(Sits ? "msg.pup.sits" : Stays ? "msg.pup.stays" : "msg.pup.comes"));
        }

        public void SetCalm(bool calm)
        {
            Calm = calm;
            if (calm) { sicAnimal = null; sicPlayer = null; quarry = null; }
            GameEvents.Message(Loc.Get(calm ? "msg.pup.calm" : "msg.pup.defend"));
        }

        /// <summary>Sent at an animal or another player; both null calls it off.</summary>
        public void Sic(AnimalBrain animal, Transform other)
        {
            if (!Tamed || IsDead) return;
            if (animal == this) animal = null;
            sicAnimal = animal; sicPlayer = other;
            if (animal != null || other != null) Sits = false;
            GameEvents.Message(Loc.Get(animal != null || other != null ? "msg.pup.attack" : "msg.pup.calloff"));
        }

        /// <summary>Different days of feeding it takes; someone who reads animals well needs one less.</summary>
        public static int DaysToTame(float perception01) => perception01 >= 0.7f ? 2 : 3;

        protected override void OnSpawned()
        {
            fedDays = lastFedDay = tamedDay = 0;
            Stays = Sits = Calm = swimming = false;
            sicAnimal = null; sicPlayer = null;
            appetite = runXp = huntXp = scentXp = 0f;
            hungerTold = false;
            needsHour = GameClock.TotalHours;
            nextHunt = 0.0;
            quarry = null;
            carrying = false;
            nextWarn = nextScent = 0f;
            Grow();
        }

        private void Grow() => transform.localScale = Vector3.one *
            (Tamed ? Mathf.Lerp(PupScale, grownScale, (GameClock.Day - tamedDay) / growDays) : PupScale);

        protected override void Think(float dt, float distToPlayer)
        {
            var ctx = PlayerContext.Local;
            if (fedDays == 0 || ctx == null) { Stop(); return; }
            Grow();
            if (swimming) return;
            Vector3 home = Stays ? post : ctx.transform.position;
            float senseBonus = 1f + perceptionRangeBonus * ctx.Skills.Model.Perception01;

            if (Tamed)
            {
                Warn(home, senseBonus);
                if (SicThem()) return;
                if (Sits) { Stop(); return; }
                if (!Calm)
                {
                    var target = FindTarget(home);
                    if (target != null) { Attack(target); return; }
                    if (Fetch(ctx, home)) return;
                }
            }

            if (Sits) Stop();
            else if (Stays)
            {
                if ((transform.position - post).sqrMagnitude > 4f) MoveTo(post, definition.walkSpeed * 2f);
            }
            else Follow(ctx);

            if (Tamed && !Sits && Arrived()) Sniff(dt, senseBonus);
        }

        /// <summary>Now and then it runs down small game and brings the meat back. True while it is busy with that.</summary>
        private bool Fetch(PlayerContext ctx, Vector3 home)
        {
            if (carrying)
            {
                if ((transform.position - home).sqrMagnitude > 3f * 3f)
                {
                    if (Stays) MoveTo(home, RunSpeed * 0.65f);
                    else Follow(ctx);
                    return true;
                }
                carrying = false;
                if (Hungry) { Eat(); return false; } // it needs this one itself
                int count = Random.value < ctx.Skills.Model.ExtraYieldChance ? 2 : 1; // a practised gatherer wastes less of it
                WorldItem.Spawn(new ItemStack(meat, count, GameClock.TotalHours), transform.position + transform.forward * 0.6f + Vector3.up * 0.4f, Quaternion.identity);
                GameEvents.Message(Loc.Get("msg.pup.brings"));
                return false;
            }

            if (meat == null || (GameClock.TotalHours < nextHunt && !Hungry)) return false;
            if (quarry == null)
            {
                quarry = FindQuarry();
                if (quarry == null) return false;
                chaseUntil = Time.time + definition.huntChaseSeconds;
            }
            if (!quarry.gameObject.activeSelf || quarry.IsDead) { quarry = null; return false; }
            if (Time.time > chaseUntil)
            {
                quarry = null; // it got away: try again later
                nextHunt = GameClock.TotalHours + definition.huntRestHours * 0.25f;
                return false;
            }
            Attack(quarry);
            if (quarry.IsDead)
            {
                quarry.Despawn();
                quarry = null;
                carrying = true;
                nextHunt = GameClock.TotalHours + definition.huntRestHours;
            }
            return true;
        }

        private AnimalBrain FindQuarry()
        {
            foreach (var a in living)
                if (!a.IsDead && System.Array.IndexOf(definition.preyIds, a.Definition.id) >= 0 && Near(a, transform.position, definition.huntRange * Nose)) return a;
            return null;
        }

        /// <summary>The attack you ordered. True while it is at it.</summary>
        private bool SicThem()
        {
            if (sicAnimal != null && (sicAnimal.IsDead || !sicAnimal.gameObject.activeSelf)) sicAnimal = null;
            if (sicAnimal != null) { Attack(sicAnimal); return true; }
            if (sicPlayer == null) return false;
            if (!CoopPermissions.Pvp) { sicPlayer = null; return false; }
            MoveTo(sicPlayer.position, SprintSpeed);
            if (Vector3.Distance(transform.position, sicPlayer.position) <= definition.attackRange && Time.time - lastStrike >= definition.attackCooldown)
            {
                lastStrike = Time.time;
                PlayerAudio.PlayNamedAt("growl", transform.position, 0.8f, 25f);
                HurtOther?.Invoke(sicPlayer, definition.attackDamage, 0.6f, definition.id);
            }
            return true;
        }

        // ---------- Swimming ----------

        protected override void Update()
        {
            base.Update();
            var ctx = PlayerContext.Local;
            if (IsDead || IsProxy || ctx == null) return;
            TickNeeds();
            // only a sprint takes its breath
            bool sprinting = CurrentSpeed > definition.runSpeed * 0.85f;
            endurance.Tick(sprinting ? Time.deltaTime / (1f + staminaPerLevel * Running) : Time.deltaTime, sprinting);
            if (sprinting) runXp += Time.deltaTime * 0.2f;
            var at = transform.position;
            if (!swimming)
            {
                // you took to the water and it is following: in after you
                if (Follows && RiverWater.HasWater && ctx.Motor.IsSwimming && (ctx.transform.position - at).sqrMagnitude > 3f * 3f)
                {
                    swimming = true;
                    agent.enabled = false;
                }
                return;
            }

            Vector3 to = ctx.transform.position - at; to.y = 0f;
            paddle = 0f;
            if (Follows && to.magnitude > 2.5f)
            {
                paddle = swimSpeed;
                at += to.normalized * (swimSpeed * Time.deltaTime);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), definition.turnSpeed * Time.deltaTime);
            }
            float ground = Physics.Raycast(at + Vector3.up * 20f, Vector3.down, out var hit, 60f,
                ~LayerMask.GetMask("Water", "Animal", "Player"), QueryTriggerInteraction.Ignore) ? hit.point.y : at.y;
            at.y = Mathf.Max(ground, RiverWater.Level - swimDepth * transform.localScale.x);
            transform.position = at;

            // back on its feet once it is on dry land again
            if (ctx.Motor.IsSwimming || ground < RiverWater.Level - 0.1f ||
                !UnityEngine.AI.NavMesh.SamplePosition(at, out var land, 2f, UnityEngine.AI.NavMesh.AllAreas)) return;
            swimming = false;
            agent.enabled = true;
            agent.Warp(land.position);
        }

        // ---------- Sitting ----------

        private Transform body;
        private Vector3 bodyRest;
        private readonly System.Collections.Generic.List<(Transform leg, Vector3 rest)> hind = new System.Collections.Generic.List<(Transform, Vector3)>();
        private bool satDown;

        private void LateUpdate()
        {
            if (body == null)
            {
                body = transform.Find("SK_Wolf_Body");
                if (body == null) return;
                bodyRest = body.localPosition;
                foreach (Transform leg in transform)
                    if (leg.name.StartsWith("Leg_B")) hind.Add((leg, leg.localPosition));
            }
            bool sit = Sits && !IsDead;
            if (!sit && !satDown) return;
            satDown = sit;
            // chest up, haunches on the ground, hind legs folded forward
            body.localPosition = bodyRest + (sit ? Vector3.down * 0.14f : Vector3.zero);
            body.localRotation = Quaternion.Euler(sit ? -28f : 0f, 0f, 0f);
            foreach (var (leg, rest) in hind)
            {
                leg.localPosition = rest + (sit ? Vector3.down * 0.27f : Vector3.zero);
                leg.localRotation = Quaternion.Euler(sit ? -62f : 0f, 0f, 0f);
            }
        }

        private void Follow(PlayerContext ctx)
        {
            var me = ctx.transform;
            Vector3 heel = me.position - me.forward * 2f + me.right * 1.5f;
            float dist = Vector3.Distance(transform.position, me.position);
            if (dist > catchUpDistance && agent.enabled) agent.Warp(me.position - me.forward * 8f); // left behind: it catches up out of sight
            else if (dist > 3.5f) MoveTo(heel, dist > 12f ? SprintSpeed : dist > 6f ? RunSpeed * 0.65f : definition.walkSpeed * 2f);
        }

        /// <summary>Game you have wounded, or a predator that came too close.</summary>
        private AnimalBrain FindTarget(Vector3 home)
        {
            if (health < definition.health * 0.25f) return null; // too hurt to start a fight
            foreach (var a in living)
            {
                if (a == this || a.IsDead || a is CompanionBrain) continue;
                bool wounded = Time.time - a.PlayerHitAt < woundedMemory && Near(a, transform.position, helpRange);
                if (wounded || (a.Definition.predator && Near(a, home, guardRange))) return a;
            }
            return null;
        }

        private static bool Near(AnimalBrain a, Vector3 from, float range) => (a.transform.position - from).sqrMagnitude < range * range;

        private void Attack(AnimalBrain target)
        {
            MoveTo(target.transform.position, SprintSpeed);
            if (Vector3.Distance(transform.position, target.transform.position) > definition.attackRange + 0.5f ||
                Time.time - lastStrike < definition.attackCooldown) return;
            lastStrike = Time.time;
            PlayerAudio.PlayNamedAt("growl", transform.position, 0.8f, 25f);
            Strike(target, (1f + bitePerLevel * Hunting) * (Hungry ? 0.7f : 1f));
            huntXp += 2f;
            // a hunter bites back
            if (target.Definition.predator && !target.IsDead) LoseHealth(target.Definition.attackDamage * 0.5f);
        }

        private void Warn(Vector3 home, float senseBonus)
        {
            if (Time.time < nextWarn) return;
            foreach (var a in living)
            {
                if (a.IsDead || !a.Definition.predator || !Near(a, home, warnRange * senseBonus * Nose)) continue;
                nextWarn = Time.time + warnEvery;
                scentXp += 3f;
                PlayerAudio.PlayNamedAt("growl", transform.position, 1f, 40f);
                GameEvents.Message(Loc.Get("msg.pup.warn"));
                // wakes a sleeper, unless the fire already keeps the hunter off
                if (HeatSource.FearSourceAt(home) == null) GameEvents.Danger(transform.position);
                return;
            }
        }

        private void Sniff(float dt, float senseBonus)
        {
            foreach (var a in living)
            {
                if (a == this || a.IsDead || a.Definition.predator || a is CompanionBrain || !Near(a, transform.position, scentRange * senseBonus * Nose)) continue;
                FaceTowards(a.transform.position, dt); // it points at the game
                if (Time.time >= nextScent)
                {
                    nextScent = Time.time + scentEvery;
                    scentXp += 2f;
                    GameEvents.Message(Loc.Get("msg.pup.scent"), MessageKind.Ambient);
                }
                return;
            }
        }

        protected override void OnHurt(HitInfo hit) { } // loyal: it does not run from a stray blow

        // ---------- Feeding and orders ----------
        // shortcut: only the host (or single player) can feed and order it; a guest sees it at pup size. Send requests if co-op friends ask.

        private bool Usable => !IsDead && !IsProxy;

        public string GetDisplayName(PlayerContext p) =>
            IsDead ? Loc.Format("name.dead", definition.displayName) :
            !Tamed ? Loc.Get("name.pup") : Loc.Format("name.tamewolf.status", Mathf.RoundToInt(Health01 * 100f), Mathf.RoundToInt(Fed), Mathf.RoundToInt(Stamina * 100f));

        private bool HoldsMeat(PlayerContext p) => p.Equipment.HeldItem != null && definition.Eats(p.Equipment.HeldItem.id);

        private static bool Crouching(PlayerContext p) => p.Motor.IsCrouching;

        public string GetActionLabel(PlayerContext p) =>
            !Usable ? null : Loc.Get(fedDays > 0 && Crouching(p) ? "hud.pup.pickup" : !Tamed || HoldsMeat(p) ? "hud.pup.feed" :
                Sits ? "hud.pup.guard" : Stays ? "hud.pup.follow" : "hud.pup.sit");

        public float GetHoldSeconds(PlayerContext p) => 0f;

        public void Interact(PlayerContext p)
        {
            if (!Usable) return;
            if (fedDays > 0 && Crouching(p))
            {
                var spawner = FindAnyObjectByType<AnimalSpawner>();
                if (spawner != null) spawner.PickUp(this, p);
                return;
            }
            if (Tamed && HoldsMeat(p))
            {
                if (appetite < 10f) GameEvents.Message(Loc.Get("msg.pup.full"), MessageKind.Denied);
                else if (p.Bag.Inventory.Remove(p.Equipment.HeldItem, 1)) Eat();
                return;
            }
            if (Tamed)
            {
                Obey(Sits ? Order.Guard : Stays ? Order.Follow : Order.Sit);
                return;
            }
            if (fedDays > 0 && lastFedDay == GameClock.Day) { GameEvents.Message(Loc.Get("msg.pup.full"), MessageKind.Denied); return; }
            var meat = FindMeat(p.Bag.Inventory);
            if (meat == null || !p.Bag.Inventory.Remove(meat, 1)) { GameEvents.Message(Loc.Get("msg.pup.nomeat"), MessageKind.Denied); return; }
            PlayerAudio.PlayNamedAt("eat", transform.position, 0.6f, 15f);
            appetite = 0f;
            lastFedDay = GameClock.Day;
            fedDays++;
            if (fedDays >= DaysToTame(p.Skills.Model.Perception01)) {
                tamedDay = Mathf.Max(1, GameClock.Day);
                nextHunt = GameClock.TotalHours + definition.huntRestHours;
            }
            GameEvents.Message(Loc.Get(Tamed ? "msg.pup.tamed" : "msg.pup.fed"));
        }

        private ItemDefinition FindMeat(Inventory inv)
        {
            foreach (var s in inv.Slots)
                if (s != null && s.item != null && s.count > 0 && definition.Eats(s.item.id)) return s.item;
            return null;
        }

        // ---------- Saving ----------

        public override AnimalSave Capture(string kind)
        {
            var s = base.Capture(kind);
            s.fedDays = fedDays; s.lastFedDay = lastFedDay; s.tamedDay = tamedDay; s.appetite = appetite; s.runXp = runXp; s.huntXp = huntXp; s.scentXp = scentXp;
            s.stay = Stays; s.sit = Sits; s.calm = Calm;
            s.nextHunt = nextHunt;
            if (Stays) s.position = post;
            return s;
        }

        public override void Restore(AnimalSave s)
        {
            fedDays = s.fedDays; lastFedDay = s.lastFedDay; tamedDay = s.tamedDay; Stays = s.stay; Sits = s.sit; Calm = s.calm;
            nextHunt = s.nextHunt;
            appetite = s.appetite; runXp = s.runXp; huntXp = s.huntXp; scentXp = s.scentXp;
            needsHour = GameClock.TotalHours;
            post = s.position;
            Grow();
            base.Restore(s);
        }
    }
}
