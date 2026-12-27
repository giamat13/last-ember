using System.Collections.Generic;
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
    /// The orphaned wolf pup (#78). Fed meat from the hand on a few different days, it becomes yours and grows with its age into a wolf.
    /// A pup only follows or sits, calm, and is fed by hand. A grown wolf feeds itself from its own hunts: it follows or sits (calm or defending),
    /// or goes hunting and brings the meat back, less what it ate. Either can fetch a thrown stick.
    /// It can be given away in a swap: then it obeys its new owner, but it never turns on its first one and still greets them.
    /// Fed by several, it is tame to all of them, and the one who feeds it most decides whom else it listens to (<see cref="WolfBonds"/>).
    /// </summary>
    public class CompanionBrain : AnimalBrain, IInteractable
    {
        /// <summary>Where it stays and what it does. A pup only has the two calm ones.</summary>
        public enum Mode { FollowCalm, FollowDefend, SitCalm, SitDefend, Hunt, Home }

        /// <summary>What someone does with it; a guest's go to the host, where it lives.</summary>
        public enum Act { Mode, Feed, Stroke, Sic, Throw, Share }

        public const float PupScale = 0.5f;
        /// <summary>Old saves grew a tamed pup over this many days after taming; it is how their age is worked out.</summary>
        private const float LegacyGrowDays = 6f;
        private static readonly Mode[] AdultCycle = { Mode.FollowCalm, Mode.FollowDefend, Mode.SitCalm, Mode.SitDefend, Mode.Hunt, Mode.Home };
        private static readonly Mode[] PupCycle = { Mode.FollowCalm, Mode.SitCalm };

        [SerializeField] private float grownScale = 0.95f;
        [SerializeField] private float adultDays = 8f;
        [SerializeField] private float warnRange = 30f;
        [SerializeField] private float guardRange = 10f;
        [SerializeField] private float helpRange = 40f;
        [SerializeField] private float scentRange = 40f;
        [SerializeField] private float perceptionRangeBonus = 0.5f; // your keen senses read its signs from farther off
        [SerializeField] private float woundedMemory = 30f;
        [SerializeField] private float warnEvery = 30f;
        [SerializeField] private float scentEvery = 90f;
        [SerializeField] private float catchUpDistance = 50f;
        [Tooltip("Below this share of its health it drops everything and walks quietly at your heel.")]
        [SerializeField] private float hurtHealth01 = 0.25f;

        [SerializeField] private ItemDefinition meat;

        [Header("Hunting (a grown wolf)")]
        [Tooltip("Biggest animal (share of its own health) a wolf of hunting level 0 takes on, and the share each level adds.")]
        [SerializeField] private float preyHealthRatio = 0.5f;
        [SerializeField] private float preyHealthPerLevel = 0.15f;
        [SerializeField] private float scoutRadius = 35f;
        [SerializeField] private float scoutEvery = 8f;

        [Header("Fetching a stick")]
        [SerializeField] private string stickId = "stick";
        [SerializeField] private float throwSpeed = 13f;
        [SerializeField] private float throwLift = 3f;
        [SerializeField] private float fetchPickRange = 1.3f;
        [SerializeField] private float fetchHandOverRange = 2f;
        [Tooltip("It also takes sticks lying this close to the one it picked up, up to the maximum.")]
        [SerializeField] private float fetchExtraRange = 8f;
        [SerializeField] private int fetchMaxSticks = 3;
        [SerializeField] private float fetchGiveUpSeconds = 40f;

        [Header("Home (a grown wolf)")]
        [Tooltip("You asleep and it lying this close to a fire counts as a night at home.")]
        [SerializeField] private float homeFireRange = 15f;
        [SerializeField] private int homeNightsToLearn = 3;
        [SerializeField] private int homeNightsToLearnKeen = 2; // someone who reads animals well teaches it faster
        [SerializeField] private float homeLead = 10f;
        [SerializeField] private float homeWaitDistance = 18f;
        [SerializeField] private float homeArriveRange = 12f;
        [Tooltip("You walk this far off the line to home and it howls.")]
        [SerializeField] private float homeOffCourseDegrees = 60f;
        [SerializeField] private float homeHowlEvery = 25f;
        [Header("Pointing the way home")]
        [SerializeField] private float pointFarRange = 60f;
        [SerializeField] private float pointStillSeconds = 4f;
        [SerializeField] private float pointForSeconds = 8f;
        [SerializeField] private float pointEvery = 40f;

        [Header("Those it loves")]
        [Tooltip("One it is tame to but does not go with, this close (m), after this many game hours apart: it runs to greet them.")]
        [SerializeField] private float greetRange = 18f;
        [SerializeField] private float greetAfterHours = 3f;

        private bool hasHome;
        private Vector3 homePos;
        private int homeNights, homeNightKey = -1;
        private float nextHomeHowl, stillFor, pointUntil, nextPoint;
        private Vector3 lastPlayerPos;

        private int fedDays, lastFedDay, tamedDay;
        private double nextHunt; // game hours
        private double birthHour;
        private Mode mode;
        private AnimalBrain quarry;
        private float chaseUntil, nextScout;
        private int carriedMeat;
        private bool carrying;
        private float nextWarn, nextScent, lastStrike;
        private Vector3 post;
        private WorldItem fetchStick;
        private ItemDefinition fetchItem;
        private int carriedSticks;
        private float fetchUntil;

        [SerializeField] private float swimSpeed = 3f;
        [SerializeField] private float swimDepth = 0.55f; // how deep its feet hang while paddling (grown wolf)

        [Header("Needs and skills")]
        [SerializeField] private float appetitePerHour = 2f; // grown: full to starving in about two days
        [SerializeField] private float pupAppetitePerHour = 3f; // a pup is hungry sooner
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
        public float Stamina => IsProxy ? shownBreath : endurance.Level;
        public bool Hungry => appetite >= hungryAt;
        private float Nose => 1f + nosePerLevel * Scent;
        private float RunSpeed => definition.runSpeed * (1f + speedPerLevel * Running) * (Tamed ? 1f : 0.7f) * (Hungry ? 0.8f : 1f);
        /// <summary>Flat out: faster than a run, while its breath lasts.</summary>
        private float SprintSpeed => endurance.IsTired || Hungry ? Mathf.Min(RunSpeed, definition.tiredRunSpeed) : RunSpeed;

        public void SetHealth(float value) => health = Mathf.Clamp(value, 1f, definition.health);
        public float Health => health;
        public void SetFed(float value) => appetite = 100f - Mathf.Clamp(value, 0f, 100f);

        // ---------- Age ----------

        public float AgeDays => (float)((GameClock.TotalHours - birthHour) / 24.0);
        public bool IsAdult => AgeDays >= adultDays;
        public void SetAge(float days) { birthHour = GameClock.TotalHours - days * 24.0; Grow(); }

        private void Grow() => transform.localScale = Vector3.one * Mathf.Lerp(PupScale, grownScale, Mathf.Clamp01(AgeDays / adultDays));

        // ---------- Needs ----------

        private void TickNeeds()
        {
            double now = GameClock.TotalHours;
            float hours = (float)System.Math.Max(0.0, now - needsHour);
            needsHour = now;
            if (fedDays == 0) return;
            appetite = Mathf.Min(100f, appetite + (IsAdult ? appetitePerHour : pupAppetitePerHour) * hours);
            // well fed it mends; starving it wastes away, though hunger alone never kills it
            if (!Hungry) health = Mathf.Min(definition.health, health + mendPerHour * hours);
            else if (appetite >= 100f) health = Mathf.Max(Mathf.Min(health, definition.health * 0.1f), health - starvePerHour * hours);
            if (Hungry && !hungerTold) Tell(IsAdult ? "msg.wolf.hungry" : "msg.pup.hungry", MessageKind.Denied);
            hungerTold = Hungry;
            FedByItsPerson();
        }

        /// <summary>A person feeds it from their bag; with nothing to give, a grown one hunts until it is full.</summary>
        private void FedByItsPerson()
        {
            var person = Master?.Person;
            if (person == null) return;
            if (Hungry && person.GivesMeat(definition)) EatPieces(1);
            if (IsAdult) mode = Hungry ? Mode.Hunt : appetite < hungryAt * 0.5f || mode != Mode.Hunt ? Mode.FollowDefend : mode;
        }

        /// <summary>It eats this many pieces of meat: each fills it, and a meal mends it a little.</summary>
        private void EatPieces(int pieces)
        {
            if (pieces <= 0) return;
            appetite = Mathf.Max(0f, appetite - meatFills * pieces);
            health = Mathf.Min(definition.health, health + definition.health * 0.15f);
            PlayerAudio.PlayNamedAt("eat", transform.position, 0.6f, 15f);
        }

        private bool swimming;
        private float paddle;
        private AnimalBrain sicAnimal;
        private Transform sicPlayer;

        public bool Tamed => tamedDay > 0;
        public bool Follows => fedDays > 0 && !Sits;
        public bool IsSwimming => swimming;
        public override float CurrentSpeed => swimming ? paddle : base.CurrentSpeed;

        // ---------- Modes ----------

        private static bool SitMode(Mode m) => m == Mode.SitCalm || m == Mode.SitDefend;
        private static bool CalmMode(Mode m) => m == Mode.FollowCalm || m == Mode.SitCalm;
        /// <summary>A pup keeps where it is (follow or sit) but is always calm.</summary>
        public static Mode ForPup(Mode m) => SitMode(m) ? Mode.SitCalm : Mode.FollowCalm;
        /// <summary>Old saves had no modes: sitting or told to stay, and calm or not, make one.</summary>
        public static Mode LegacyMode(bool sit, bool stay, bool calm) =>
            sit || stay ? (calm ? Mode.SitCalm : Mode.SitDefend) : (calm ? Mode.FollowCalm : Mode.FollowDefend);

        /// <summary>What it really does now: a pup is always calm, and while its owner lies dead a grown wolf stands guard over them.</summary>
        private Mode Effective
        {
            get
            {
                if (IsProxy) return mode;
                var ctx = Master;
                if (ctx == null) return Mode.SitCalm; // its owner is away: it waits for them here
                Mode m = ctx.Dead && IsAdult ? Mode.SitDefend : mode;
                return IsAdult ? m : ForPup(m);
            }
        }

        public Mode CurrentMode => Effective;
        public bool Sits => SitMode(Effective);
        /// <summary>Told not to attack: it only warns.</summary>
        public bool Calm => CalmMode(Effective);
        public bool IsHunting => Effective == Mode.Hunt;
        public bool KnowsHome => hasHome;
        public bool GoesHome => Effective == Mode.Home;
        public Vector3 HomePosition => homePos;
        public int HomeNights => homeNights;

        private Mode NextMode
        {
            get
            {
                var cycle = IsAdult ? AdultCycle : PupCycle;
                var next = cycle[(System.Array.IndexOf(cycle, Effective) + 1) % cycle.Length];
                return next == Mode.Home && !hasHome ? cycle[0] : next; // it does not know the way yet
            }
        }

        public void SetMode(Mode wanted, bool announce = true)
        {
            if (IsProxy) { ActRemote?.Invoke(this, Act.Mode, (int)wanted, null, default, default); return; }
            if (announce) Heed(WolfMaster.Runner);
            Turn(wanted, announce);
        }

        private void Turn(Mode wanted, bool announce)
        {
            // a pup cannot hunt or defend: it keeps where it should be, calm
            if (!IsAdult) wanted = ForPup(wanted);
            if (wanted == Mode.Home && !hasHome)
            {
                Tell(IsAdult ? "msg.wolf.nohome" : "msg.wolf.toosmall", MessageKind.Denied);
                return;
            }
            mode = wanted;
            sicAnimal = null; sicPlayer = null; quarry = null;
            post = transform.position;
            Stop();
            if (announce) Tell("msg.wolf.mode." + (int)wanted);
        }

        /// <summary>Follow or sit, keeping whether it defends.</summary>
        public void SetPosition(bool sit) =>
            SetMode(sit ? (Calm ? Mode.SitCalm : Mode.SitDefend) : (Calm ? Mode.FollowCalm : Mode.FollowDefend));

        /// <summary>Calm or defending, keeping where it is.</summary>
        public void SetCalm(bool calm) =>
            SetMode(Sits ? (calm ? Mode.SitCalm : Mode.SitDefend) : (calm ? Mode.FollowCalm : Mode.FollowDefend));

        public void SetHunt()
        {
            if (!IsAdult) { GameEvents.Message(Loc.Get("msg.wolf.toosmall"), MessageKind.Denied); return; }
            SetMode(Mode.Hunt);
        }

        public void SetHome() => SetMode(Mode.Home);

        /// <summary>A tamed wolf learns at once that home is here now.</summary>
        public void MoveHome(Vector3 at)
        {
            if (!Tamed || IsDead) return;
            homePos = at;
            hasHome = true;
        }

        /// <summary>Nights it has to share a fire with you before it knows the way back.</summary>
        public int NightsToLearn(float perception01) => perception01 >= 0.7f ? homeNightsToLearnKeen : homeNightsToLearn;

        /// <summary>True when the angle between where you go and the way home is wide enough that it should call you back.</summary>
        public static bool OffCourse(Vector3 playerMove, Vector3 playerToHome, float maxDegrees)
        {
            playerMove.y = 0f; playerToHome.y = 0f;
            return playerMove.sqrMagnitude > 0.0001f && playerToHome.sqrMagnitude > 0.0001f && Vector3.Angle(playerMove, playerToHome) > maxDegrees;
        }

        /// <summary>Each night you sleep by a fire with it beside you counts; after enough of them it knows that fire as home.</summary>
        private void TickHomeLearning(WolfMaster ctx)
        {
            if (hasHome || !IsAdult || !GameClock.IsNight || !ctx.Asleep) return;
            int key = GameClock.Hour < GameClock.SunriseHour ? GameClock.Day - 1 : GameClock.Day;
            if (key == homeNightKey || (transform.position - ctx.transform.position).sqrMagnitude > homeFireRange * homeFireRange) return;
            foreach (var h in HeatSource.All)
            {
                if (h == null || !h.IsActive || (h.transform.position - ctx.transform.position).sqrMagnitude > homeFireRange * homeFireRange) continue;
                homeNightKey = key;
                homeNights++;
                homePos = h.transform.position; // the last fire it slept by
                if (homeNights >= NightsToLearn(ctx.Perception01))
                {
                    hasHome = true;
                    Tell("msg.wolf.knowshome", MessageKind.Ambient);
                }
                return;
            }
        }

        /// <summary>Leads you home: walks ahead, waits and looks back when you lag, howls when you turn away.</summary>
        private void LeadHome(WolfMaster ctx, float dt)
        {
            Vector3 me = ctx.transform.position;
            Vector3 toHome = homePos - me; toHome.y = 0f;
            if (toHome.magnitude < homeArriveRange)
            {
                SetMode(Mode.FollowCalm, false);
                Tell("msg.wolf.arrived", MessageKind.Ambient);
                return;
            }
            float gap = Vector3.Distance(transform.position, me);
            if (gap > homeWaitDistance)
            {
                Stop();
                FaceTowards(me, dt); // looks back for you
                return;
            }
            Vector3 ahead = me + toHome.normalized * homeLead;
            MoveTo(ahead, gap < homeLead * 0.8f ? RunSpeed * 0.65f : definition.walkSpeed * 2f);
            Vector3 moved = me - lastPlayerPos;
            if (Time.time >= nextHomeHowl && moved.magnitude > 0.05f && OffCourse(moved, toHome, homeOffCourseDegrees))
            {
                nextHomeHowl = Time.time + homeHowlEvery;
                PlayerAudio.PlayNamedAt("howl", transform.position, 0.8f, 120f);
            }
        }

        /// <summary>Far from home and standing still: it turns its head toward home and sniffs that way. Silent, no message.</summary>
        private bool PointHome(WolfMaster ctx, float dt)
        {
            Vector3 me = ctx.transform.position;
            stillFor = (me - lastPlayerPos).sqrMagnitude < 0.0004f ? stillFor + dt : 0f;
            if (!hasHome || (homePos - me).sqrMagnitude < pointFarRange * pointFarRange) return false;
            if (Time.time >= pointUntil)
            {
                if (stillFor < pointStillSeconds || Time.time < nextPoint) return false;
                pointUntil = Time.time + pointForSeconds;
                nextPoint = pointUntil + pointEvery;
            }
            FaceTowards(homePos, dt);
            return true;
        }

        /// <summary>Walks quietly at your heel when it is badly hurt.</summary>
        private void TickHurt()
        {
            if (!Tamed || Health01 >= hurtHealth01 || mode == Mode.FollowCalm) return;
            SetMode(Mode.FollowCalm, false);
            Tell("msg.wolf.hurt");
        }

        /// <summary>Sent at an animal or another player; both null calls it off.</summary>
        public void Sic(AnimalBrain animal, Transform other)
        {
            if (!Tamed || IsDead) return;
            if (IsProxy) { ActRemote?.Invoke(this, Act.Sic, 0f, animal != null ? animal : (Component)other, default, default); return; }
            Heed(WolfMaster.Runner);
            GoFor(animal, other);
        }

        private void GoFor(AnimalBrain animal, Transform other)
        {
            if (!IsAdult) { Tell("msg.wolf.toosmall", MessageKind.Denied); return; }
            if (animal == this) animal = null;
            if (other != null && !WouldAttack(WolfMaster.IdOf(other))) { Tell("msg.wolf.lovesthem", MessageKind.Denied); return; }
            sicAnimal = animal; sicPlayer = other;
            if (animal != null || other != null && SitMode(mode)) SetMode(Mode.FollowDefend, false);
            Tell(animal != null || other != null ? "msg.pup.attack" : "msg.pup.calloff");
        }

        /// <summary>Different days of feeding it takes; someone who reads animals well needs one less.</summary>
        public static int DaysToTame(float perception01) => perception01 >= 0.7f ? 2 : 3;

        protected override void OnSpawned()
        {
            fedDays = lastFedDay = tamedDay = 0;
            mode = Mode.FollowCalm;
            swimming = false;
            sicAnimal = null; sicPlayer = null;
            appetite = runXp = huntXp = scentXp = 0f;
            hungerTold = false;
            needsHour = GameClock.TotalHours;
            birthHour = GameClock.TotalHours;
            nextHunt = 0.0;
            quarry = null;
            carrying = false; carriedMeat = 0;
            fetchStick = null; carriedSticks = 0;
            nextWarn = nextScent = nextScout = 0f;
            Stray = false; hasHome = false; homeNights = 0; homeNightKey = -1; stillFor = 0f; pointUntil = nextPoint = 0f;
            owner = firstOwner = WolfMaster.Runner; given = false; with = null; bonds.Clear(); master = null; loved = null; nextLoved = 0f; waits = false; greetUntil = 0f;
            Grow();
        }

        protected override void Think(float dt, float distToPlayer)
        {
            if (fedDays == 0) { Stop(); return; }
            Grow();
            var ctx = Master;
            if (ctx == null) // its owner is away: it waits where they left it
            {
                if (!waits) { waits = true; post = transform.position; sicAnimal = null; sicPlayer = null; quarry = null; }
                Stop();
                return;
            }
            waits = false;
            LookForLoved();
            if (swimming) return;
            TickHurt();
            // its owner lies dead: it stays by them
            if (ctx.Dead && IsAdult) post = ctx.transform.position;
            bool sits = Sits;
            Vector3 home = sits ? post : ctx.transform.position;
            if (Tamed) TickHomeLearning(ctx);
            float senseBonus = 1f + perceptionRangeBonus * ctx.Perception01;

            if (Tamed)
            {
                Warn(home, senseBonus);
                if (TickFetch(ctx)) return;
                if (IsAdult && SicThem()) return;
                if (Greets(dt)) return;
                if (!Calm)
                {
                    var target = FindTarget(home);
                    if (target != null) { Attack(target); return; }
                }
                if (IsHunting && Fetch(ctx, home)) return;
            }

            if (sits)
            {
                if ((transform.position - post).sqrMagnitude > 4f) MoveTo(post, definition.walkSpeed * 2f);
                else Stop();
            }
            else if (GoesHome && IsAdult) LeadHome(ctx, dt);
            else Follow(ctx);

            bool pointing = Tamed && !sits && !GoesHome && Arrived() && IsAdult && PointHome(ctx, dt);
            if (Tamed && !sits && !GoesHome && Arrived() && !pointing) Sniff(dt, senseBonus);
            lastPlayerPos = ctx.transform.position;
        }

        // ---------- Hunting ----------

        /// <summary>Now and then it runs down game, eats its fill and brings the rest back. True while it is busy with that.</summary>
        private bool Fetch(WolfMaster ctx, Vector3 home)
        {
            if (carrying)
            {
                if ((transform.position - home).sqrMagnitude > 3f * 3f) { Follow(ctx); return true; }
                carrying = false;
                int count = carriedMeat;
                carriedMeat = 0;
                if (count <= 0) return false;
                if (Random.value < ctx.ExtraYieldChance) count++; // a practised gatherer wastes less of it
                WorldItem.Spawn(new ItemStack(meat, count, GameClock.TotalHours), transform.position + transform.forward * 0.6f + Vector3.up * 0.4f, Quaternion.identity);
                Tell("msg.pup.brings");
                return false;
            }

            if (meat == null || endurance.IsTired || (GameClock.TotalHours < nextHunt && !Hungry)) return false;
            if (quarry == null)
            {
                quarry = FindQuarry();
                if (quarry == null)
                {
                    // nothing in reach: it ranges out around you to find game
                    if (Time.time >= nextScout && Arrived())
                    {
                        nextScout = Time.time + scoutEvery;
                        MoveTo(RandomPointAround(ctx.transform.position, scoutRadius), RunSpeed * 0.5f);
                    }
                    return !Arrived();
                }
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
                int yield = MeatOf(quarry);
                quarry.Despawn();
                quarry = null;
                // it eats first, as much as its hunger asks for
                int eaten = Mathf.Min(yield, Mathf.RoundToInt(appetite / meatFills));
                EatPieces(eaten);
                carriedMeat = yield - eaten;
                carrying = carriedMeat > 0;
                if (!carrying) Tell("msg.wolf.ate", MessageKind.Ambient);
                nextHunt = GameClock.TotalHours + definition.huntRestHours;
            }
            return true;
        }

        private int MeatOf(AnimalBrain prey)
        {
            int n = 0;
            if (prey.Definition.drops != null)
                foreach (var d in prey.Definition.drops) if (d.item == meat) n += d.count;
            return Mathf.Max(1, n);
        }

        /// <summary>A wolf only takes on what it can bring down: the biggest prey grows with its hunting level.</summary>
        private bool CanTake(AnimalBrain a) =>
            a.Definition.health <= definition.health * (preyHealthRatio + preyHealthPerLevel * Hunting);

        private AnimalBrain FindQuarry()
        {
            foreach (var a in living)
                if (!a.IsDead && System.Array.IndexOf(definition.preyIds, a.Definition.id) >= 0 && CanTake(a) && Near(a, transform.position, definition.huntRange * Nose)) return a;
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

        // ---------- Fetching a stick ----------

        /// <summary>You throw the stick in your hand and it runs after it. False when it cannot.</summary>
        public bool ThrowStick(PlayerContext p)
        {
            var held = p.Equipment.HeldItem;
            if (!Tamed || IsDead || swimming || held == null || held.id != stickId || carrying || carriedSticks > 0 || p.Camera == null) return false;
            if (!p.Bag.Inventory.Remove(held, 1)) return false;
            var cam = p.Camera.transform;
            Vector3 from = cam.position + cam.forward * 0.8f;
            if (IsProxy) ActRemote?.Invoke(this, Act.Throw, 0f, null, from, cam.forward);
            else { Heed(WolfMaster.Runner); Throw(from, cam.forward); }
            return true;
        }

        /// <summary>The stick flies; a wolf with its mouth full lets it lie.</summary>
        private void Throw(Vector3 from, Vector3 way)
        {
            var item = PlayerContext.Local.Bag.Database.Get(stickId);
            var stick = item != null ? WorldItem.Spawn(new ItemStack(item, 1, GameClock.TotalHours), from, Quaternion.LookRotation(way)) : null;
            if (stick == null) return;
            if (stick.TryGetComponent<Rigidbody>(out var body)) body.linearVelocity = way * throwSpeed + Vector3.up * throwLift;
            if (swimming || carrying || carriedSticks > 0) return;
            fetchStick = stick;
            fetchItem = item;
            fetchUntil = Time.time + fetchGiveUpSeconds;
            quarry = null; sicAnimal = null; sicPlayer = null;
        }

        private bool TickFetch(WolfMaster ctx)
        {
            if (fetchStick == null && carriedSticks == 0) return false;
            if (Time.time > fetchUntil) { DropSticks(transform.position); fetchStick = null; return false; }
            if (carriedSticks == 0)
            {
                MoveTo(fetchStick.transform.position, SprintSpeed);
                if (Vector3.Distance(transform.position, fetchStick.transform.position) > fetchPickRange) return true;
                carriedSticks = Take(fetchStick);
                fetchStick = null;
                CollectNearbySticks();
                return true;
            }
            MoveTo(ctx.transform.position, RunSpeed);
            if (Vector3.Distance(transform.position, ctx.transform.position) > fetchHandOverRange) return true;
            int count = carriedSticks;
            DropSticks(transform.position + transform.forward * 0.6f + Vector3.up * 0.3f);
            Tell(count > 1 ? "msg.wolf.fetchedMany" : "msg.wolf.fetched", MessageKind.Ambient);
            return false;
        }

        private void CollectNearbySticks()
        {
            foreach (var col in Physics.OverlapSphere(transform.position, fetchExtraRange, ~0, QueryTriggerInteraction.Collide))
            {
                if (carriedSticks >= fetchMaxSticks) break;
                var other = col.GetComponentInParent<WorldItem>();
                if (other == null || other.count <= 0 || other.item != fetchItem) continue;
                carriedSticks += Take(other);
            }
        }

        /// <summary>Takes the item off the ground as the player's pick-up would: gone for everyone, and for good in the saved world.</summary>
        private static int Take(WorldItem w)
        {
            int n = w.count;
            w.count = 0;
            GameEvents.ItemTaken(w.netId, 0);
            if (w.worldId >= 0)
                GameEvents.WorldChanged(new WorldChange { kind = "take", chunkX = w.worldChunk.x, chunkY = w.worldChunk.y, id = w.worldId });
            Destroy(w.gameObject);
            return n;
        }

        private void DropSticks(Vector3 at)
        {
            if (carriedSticks > 0 && fetchItem != null)
                WorldItem.Spawn(new ItemStack(fetchItem, carriedSticks, GameClock.TotalHours), at, Quaternion.identity);
            carriedSticks = 0;
        }

        // ---------- Swimming ----------

        protected override void Update()
        {
            base.Update();
            if (IsDead || IsProxy || PlayerContext.Local == null) return;
            var ctx = Master;
            TickNeeds();
            // only a sprint takes its breath
            bool sprinting = CurrentSpeed > definition.runSpeed * 0.85f;
            endurance.Tick(sprinting ? Time.deltaTime / (1f + staminaPerLevel * Running) : Time.deltaTime, sprinting);
            if (sprinting) runXp += Time.deltaTime * 0.2f;
            var at = transform.position;
            if (!swimming)
            {
                // you took to the water and it is following: in after you
                if (ctx != null && Follows && RiverWater.HasWater && ctx.Swims && (ctx.transform.position - at).sqrMagnitude > 3f * 3f)
                {
                    swimming = true;
                    agent.enabled = false;
                }
                // in deep water any other way (a bug, a bad spawn or save): swim out
                else if (RiverWater.HasWater && !IsTrapped && !RiverWater.FrozenAt(at) && at.y < RiverWater.Level - swimDepth * transform.localScale.x - 0.2f)
                {
                    swimming = true;
                    agent.enabled = false;
                }
                return;
            }

            Vector3 to = ctx != null ? ctx.transform.position - at : Vector3.zero; to.y = 0f;
            paddle = 0f;
            // nobody to paddle after: make for the nearest bank
            if (!(Follows && ctx != null && (ctx.Swims || to.magnitude > 2.5f)))
            {
                if (bank == null) bank = NearestBank(at);
                to = bank != null ? bank.Value - at : Vector3.zero; to.y = 0f;
            }
            else bank = null;
            if (to.magnitude > (Follows && bank == null ? 2.5f : 0.2f))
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
            if (Follows && ctx != null && ctx.Swims || ground < RiverWater.Level - 0.1f ||
                !UnityEngine.AI.NavMesh.SamplePosition(at, out var land, 2f, UnityEngine.AI.NavMesh.AllAreas)) return;
            swimming = false;
            bank = null;
            agent.enabled = true;
            agent.Warp(land.position);
            if (post.y < RiverWater.Level - 0.1f) post = land.position; // don't walk back in to sit
        }

        private Vector3? bank;

        internal static Vector3? NearestBank(Vector3 from)
        {
            for (float r = 2f; r <= 60f; r += 2f)
                for (int i = 0; i < 16; i++)
                {
                    var p = from + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * r;
                    if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out var hit, 60f,
                            ~LayerMask.GetMask("Water", "Animal", "Player"), QueryTriggerInteraction.Ignore) && hit.point.y >= RiverWater.Level &&
                        UnityEngine.AI.NavMesh.SamplePosition(hit.point, out var land, 2f, UnityEngine.AI.NavMesh.AllAreas))
                        return land.position;
                }
            return null;
        }

        // ---------- Sitting ----------

        // The rigged model (#35) plays its clips on bones inside the Model; the sit pose is laid over the clip each frame.
        private Transform body;
        private Transform[] front, hind;

        private void LateUpdate() => PoseSitting();

        /// <summary>Called for a shown wolf too, whose brain is off.</summary>
        public void PoseSitting()
        {
            if (body == null)
            {
                Transform Bone(string n) { foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }
                body = Bone("SK_Wolf_Body");
                if (body == null) return;
                front = new[] { Bone("Leg_FL"), Bone("Leg_FR") };
                hind = new[] { Bone("Leg_BL"), Bone("Leg_BR") };
            }
            // it sits only once it is at its place, not while it walks back to it
            if (!(Sits && !IsDead && (transform.position - post).sqrMagnitude <= 4f)) return;
            float s = transform.lossyScale.y;
            var right = transform.right;
            // the front legs stay planted where the clip put them while the chest lifts
            var fp = new Vector3[front.Length]; var fr = new Quaternion[front.Length];
            for (int i = 0; i < front.Length; i++) { fp[i] = front[i].position; fr[i] = front[i].rotation; }
            var hp = new Vector3[hind.Length]; var hr = new Quaternion[hind.Length];
            for (int i = 0; i < hind.Length; i++) { hp[i] = hind[i].position; hr[i] = hind[i].rotation; }
            // chest up, haunches on the ground, hind legs folded forward
            // at night by a lit fire a sitting wolf is resting: it lies down instead
            bool lies = GameClock.IsNight && HeatSource.FearSourceAt(transform.position) != null;
            body.rotation = Quaternion.AngleAxis(lies ? -6f : -28f, right) * body.rotation;
            body.position += Vector3.down * (lies ? 0.3f : 0.14f) * s;
            for (int i = 0; i < front.Length; i++)
                front[i].SetPositionAndRotation(fp[i] + (lies ? Vector3.down * 0.2f * s : Vector3.zero), fr[i]);
            for (int i = 0; i < hind.Length; i++)
                hind[i].SetPositionAndRotation(hp[i] + Vector3.down * (lies ? 0.3f : 0.27f) * s, Quaternion.AngleAxis(lies ? -80f : -62f, right) * hr[i]);
        }

        private void Follow(WolfMaster ctx)
        {
            var me = ctx.transform;
            Vector3 heel = me.position - me.forward * 2f + me.right * 1.5f;
            float dist = Vector3.Distance(transform.position, me.position);
            if (dist > catchUpDistance && agent.enabled) agent.Warp(me.position - me.forward * 8f); // left behind: it catches up out of sight
            else if (dist > 3.5f) MoveTo(heel, dist > 12f ? SprintSpeed : dist > 6f ? RunSpeed * 0.65f : definition.walkSpeed * 2f);
        }

        /// <summary>Game you have wounded, or a predator that came too close to the one it goes with or to another it loves.</summary>
        private AnimalBrain FindTarget(Vector3 home)
        {
            if (health < definition.health * 0.25f) return null; // too hurt to start a fight
            var other = loved != null && loved.Here ? loved : null;
            foreach (var a in living)
            {
                if (a == this || a.IsDead || a is CompanionBrain) continue;
                bool wounded = Time.time - a.PlayerHitAt < woundedMemory && Near(a, transform.position, helpRange);
                if (wounded || a.Definition.predator && (Near(a, home, guardRange) || other != null && Near(a, transform.position, helpRange) && Near(a, other.transform.position, guardRange))) return a;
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
                Tell("msg.pup.warn");
                // wakes a sleeper, unless the fire already keeps the hunter off (a guest's own computer decides for them)
                if (With == WolfMaster.Runner && HeatSource.FearSourceAt(home) == null) GameEvents.Danger(transform.position);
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
                    Tell("msg.pup.scent", MessageKind.Ambient);
                }
                return;
            }
        }

        protected override void OnHurt(HitInfo hit) { } // loyal: it does not run from a stray blow

        // ---------- Whose it is ----------

        /// <summary>Guest: what was done to a wolf shown from the host's game (what, a number, at whom, from where, which way).</summary>
        public static System.Action<CompanionBrain, Act, float, Component, Vector3, Vector3> ActRemote;
        /// <summary>Host: a message for the owner of a wolf who plays on another computer (player id, text key, kind, arguments, the wolf).</summary>
        public static System.Action<string, string, MessageKind, string[], Vector3> SaidRemote;

        private string owner = WolfMaster.Runner, firstOwner = WolfMaster.Runner;
        private bool given; // it has another owner than the one who tamed it
        private List<WolfBond> bonds = new List<WolfBond>(); // everyone who feeds it
        private string with; // the one it goes with, when that is not its owner: the last of those it listens to who told it something
        private ulong shownHead = ulong.MaxValue, shownFirst = ulong.MaxValue, shownMe; // a guest's copy: what the host said, by connection
        private List<ulong> shownTrusts = new List<ulong>(), shownHeeds = new List<ulong>();
        private bool shownSpared;
        private string shownOwner = "", shownOwnerName = "";
        private WolfMaster master;
        private WolfMaster loved; // the closest other one it loves
        private WolfBond lovedBond;
        private float nextLook, nextLoved, greetUntil;
        private bool waits;

        public string Owner => owner;
        public string FirstOwner => given ? firstOwner : owner;
        public bool Given => given;
        /// <summary>A pup that wandered to a camp: the tribe's to raise, unless you feed it first.</summary>
        public bool Stray { get; set; }
        public bool Unfed => !Tamed && fedDays == 0;
        public bool FedToday => fedDays > 0 && lastFedDay == GameClock.Day;
        public AnimalDefinition Kind => definition;
        /// <summary>It obeys the player of this computer.</summary>
        public bool Mine => Decides || (IsProxy ? shownHeeds.Contains(shownMe) : Obeys(WolfMaster.Runner));
        /// <summary>The player of this computer is its head: they say whom else it listens to, and only they can give it away.</summary>
        public bool Decides => IsProxy ? shownHead == shownMe : owner == WolfMaster.Runner;
        /// <summary>It has another head, but it is tame to the player of this computer.</summary>
        public bool LovesMe => !Decides && (IsProxy ? shownTrusts.Contains(shownMe) : Trusts(WolfMaster.Runner));
        private bool RaisedByMe => IsProxy ? shownFirst == shownMe : given && firstOwner == WolfMaster.Runner;
        /// <summary>Host: it goes with the player who runs the world.</summary>
        public bool GoesWithMe => With == WolfMaster.Runner;

        /// <summary>Host: it is tame to them.</summary>
        public bool Trusts(string id) => id != null && (id == owner || id == FirstOwner || WolfBonds.Find(bonds, id)?.trusts == true);
        /// <summary>Host: it does what they say.</summary>
        public bool Obeys(string id) => id != null && (id == owner || Trusts(id) && WolfBonds.Find(bonds, id)?.heard == true);
        public IEnumerable<string> TameTo { get { foreach (var b in bonds) if (b.trusts) yield return b.id; } }

        /// <summary>Whether it listens to this other player; null when it is not tame to them.</summary>
        public bool? Heeds(CoopAvatar friend)
        {
            if (IsProxy) return shownTrusts.Contains(friend.OwnerClientId) ? shownHeeds.Contains(friend.OwnerClientId) : (bool?)null;
            string id = WolfMaster.IdOf(friend.transform);
            return Trusts(id) ? Obeys(id) : (bool?)null;
        }

        /// <summary>Its head says whether it listens to this other player.</summary>
        public void Share(CoopAvatar friend, bool listens) => Send(Act.Share, listens ? 1f : 0f, friend);

        private string With => with != null && Obeys(with) ? with : owner;

        /// <summary>It goes with the one who told it something.</summary>
        private void Heed(string by)
        {
            if (!Obeys(by) || by == With) return;
            with = by == owner ? null : by;
            master = null;
        }

        private WolfMaster Master
        {
            get
            {
                if (master != null && master.Here && Time.time < nextLook) return master;
                nextLook = Time.time + 0.5f;
                master = WolfMaster.Find(With);
                if (master != null || with == null) return master;
                with = null; // the friend it went with is gone: back to its owner
                return master = WolfMaster.Find(owner);
            }
        }

        /// <summary>Now and then: who else it loves is close.</summary>
        private void LookForLoved()
        {
            if (Time.time < nextLoved || Time.time < greetUntil && loved != null && loved.Here) return;
            nextLoved = Time.time + 0.5f;
            loved = null; lovedBond = null;
            float bestSq = helpRange * helpRange;
            foreach (var b in bonds)
            {
                if (!b.trusts) continue;
                if (b.id == With) { b.nearHour = GameClock.TotalHours; continue; }
                var m = WolfMaster.Find(b.id);
                if (m == null || m.Dead) continue;
                float sq = (m.transform.position - transform.position).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; loved = m; lovedBond = b; }
            }
        }

        /// <summary>It never goes for anyone it is tame to.</summary>
        public bool WouldAttack(string id) => id == null || !Trusts(id);

        /// <summary>Host: may the blows of this player land on it? Only another player's wolf, where players may fight.</summary>
        public bool HurtBy(string id) => Tamed && CoopPermissions.Pvp && WouldAttack(id) && !WolfMaster.IsPerson(owner);

        /// <summary>The living tame wolf of this player or person closest to a place, or null.</summary>
        public static CompanionBrain Of(string id, Vector3 near, float range) => Closest(c => !c.IsProxy && c.owner == id, near, range);

        /// <summary>The wolf of a person, a guest's copy too.</summary>
        public static CompanionBrain Of(PersonBrain p, float range) =>
            Closest(c => (c.IsProxy ? c.shownOwner : c.owner) == WolfMaster.IdOf(p), p.transform.position, range);

        public static CompanionBrain Closest(System.Predicate<CompanionBrain> fits, Vector3 near, float range)
        {
            CompanionBrain best = null;
            float bestSq = range * range;
            foreach (var a in All)
            {
                if (!(a is CompanionBrain c) || !c.gameObject.activeInHierarchy || c.IsDead || !c.Tamed || !fits(c)) continue;
                float sq = (c.transform.position - near).sqrMagnitude;
                if (sq <= bestSq) { bestSq = sq; best = c; }
            }
            return best;
        }

        /// <summary>Host: it goes to a new owner. What it feels for the one who raised it stays.</summary>
        public void GiveTo(string to)
        {
            if (!Tamed || IsDead || to == null || to == owner) return;
            string from = owner;
            if (!given) firstOwner = owner;
            owner = to;
            given = owner != firstOwner;
            WolfBonds.Pass(bonds, from, to);
            with = null; master = null; loved = null; waits = false;
            hasHome = false; homeNights = 0; homeNightKey = -1; // the way home it knew was the other one's
            foreach (var b in bonds) b.nearHour = GameClock.TotalHours;
            greetUntil = 0f;
            SetMode(IsAdult ? Mode.FollowDefend : Mode.FollowCalm, false);
            TellTo(from, "msg.wolf.given", MessageKind.Event, WolfMaster.NameOf(to));
            if (given) TellTo(to, "msg.wolf.got", MessageKind.Event, WolfMaster.NameOf(firstOwner));
            else TellTo(to, "msg.wolf.gotback", MessageKind.Event);
        }

        /// <summary>Host: someone it is tame to feeds it more than its head did, so now they are its head. It keeps listening to the one before.</summary>
        private void Lead(string head)
        {
            string was = owner;
            var b = WolfBonds.Get(bonds, was);
            b.trusts = b.heard = true;
            if (with == null && !WolfMaster.IsPerson(was)) with = was; // it does not walk away from the one it is with
            if (!given) firstOwner = was;
            owner = head;
            given = owner != firstOwner;
            master = null;
            TellTo(was, "msg.wolf.nothead", MessageKind.Event, WolfMaster.NameOf(head));
            TellTo(head, "msg.wolf.head", MessageKind.Event, WolfMaster.NameOf(was));
        }

        private void Share(string id, bool listens)
        {
            if (id == owner) return;
            if (!Trusts(id)) { TellTo(owner, "msg.wolf.notrust", MessageKind.Denied, WolfMaster.NameOf(id)); return; }
            var b = WolfBonds.Get(bonds, id);
            b.trusts = true;
            b.heard = listens;
            if (!listens && with == id) { with = null; master = null; }
            TellTo(owner, listens ? "msg.wolf.shared" : "msg.wolf.notshared", MessageKind.Event, WolfMaster.NameOf(id));
            TellTo(id, listens ? "msg.wolf.heeds" : "msg.wolf.notheeds", MessageKind.Event, WolfMaster.NameOf(owner));
        }

        /// <summary>Another one it loves is near after a while: it runs over to greet them, then goes back to the one it is with.</summary>
        private bool Greets(float dt)
        {
            var first = loved;
            if (first == null || !first.Here || first.Dead) return false;
            Vector3 at = first.transform.position;
            float dist = Vector3.Distance(at, transform.position);
            if (dist < greetRange)
            {
                if (GameClock.TotalHours - lovedBond.nearHour > greetAfterHours) greetUntil = Time.time + 12f;
                lovedBond.nearHour = GameClock.TotalHours;
            }
            if (Time.time > greetUntil) return false;
            if (dist > 2.2f) { MoveTo(at, RunSpeed * 0.65f); return true; }
            Stop();
            FaceTowards(at, dt);
            if (greetUntil < Time.time + 3f) return true; // it has greeted: a moment longer beside them
            greetUntil = Time.time + 2.9f;
            PlayerAudio.PlayNamedAt("squeak", transform.position, 0.6f, 20f);
            TellTo(lovedBond.id, given && lovedBond.id == firstOwner ? "msg.wolf.greets" : "msg.wolf.greetsfriend", MessageKind.Ambient);
            return true;
        }

        private void Tell(string key, MessageKind kind = MessageKind.Event) => TellTo(With, key, kind);

        /// <summary>A message to a player, wherever they play; a person needs none.</summary>
        private void TellTo(string id, string key, MessageKind kind, params string[] args)
        {
            if (string.IsNullOrEmpty(id)) GameEvents.Message(args.Length > 0 ? Loc.Format(key, args) : Loc.Get(key), kind);
            else if (id != null && !WolfMaster.IsPerson(id)) SaidRemote?.Invoke(id, key, kind, args, transform.position);
        }

        /// <summary>A guest's copy: how the host says it is now, and who is what to it, by connection.</summary>
        public void ShowState(AnimalSave s, float breath, string ownerName, ulong me, ulong head, ulong first, List<ulong> trusts, List<ulong> heeds, bool spared)
        {
            fedDays = s.fedDays; lastFedDay = s.lastFedDay; tamedDay = s.tamedDay; birthHour = s.birthHour;
            appetite = s.appetite; runXp = s.runXp; huntXp = s.huntXp; scentXp = s.scentXp; hasHome = s.hasHome;
            mode = (Mode)Mathf.Clamp(s.mode1 - 1, 0, AdultCycle.Length - 1);
            post = s.position;
            shownOwner = s.owner ?? ""; shownOwnerName = ownerName ?? "";
            shownMe = me; shownHead = head; shownFirst = first;
            shownTrusts = trusts ?? new List<ulong>(); shownHeeds = heeds ?? new List<ulong>();
            shownSpared = spared || head == me || shownTrusts.Contains(me); shownBreath = breath;
            Grow();
        }

        private float shownBreath;

        // ---------- Feeding and orders ----------
        // shortcut: a guest cannot carry a pup of the host's world in their bag. Send the carried pup along if co-op friends ask.

        /// <summary>Your blows and throws do not land on people, on your own wolf, on one that loves you, nor on a friend's where players may not fight.</summary>
        public static bool Spared(IDamageable target) => target is PersonBrain ||
            target is CompanionBrain c && !c.IsDead && (c.IsProxy ? c.shownSpared : !c.HurtBy(WolfMaster.Runner));

        private Carcass Body => IsDead && TryGetComponent<Carcass>(out var c) && c.enabled ? c : null;

        public string GetDisplayName(PlayerContext p)
        {
            if (IsDead) return Loc.Format("name.dead", definition.Title);
            if (!Tamed) return Loc.Get("name.pup");
            string head = IsProxy ? shownOwnerName : WolfMaster.NameOf(owner);
            string status = Loc.Format(Decides ? "name.tamewolf.status" : "name.wolf.shared", Mathf.RoundToInt(Health01 * 100f), Mathf.RoundToInt(Fed), Mathf.RoundToInt(Stamina * 100f),
                Loc.Get("wolf.modename." + (int)Effective), head);
            return Mine ? status : Loc.Format(!LovesMe ? "name.wolf.other" : RaisedByMe ? "name.wolf.loves" : "name.wolf.trusts", head);
        }

        private bool HoldsMeat(PlayerContext p) => p.Equipment.HeldItem != null && definition.Eats(p.Equipment.HeldItem.id);

        private static bool Crouching(PlayerContext p) => p.Motor.IsCrouching;

        private bool CanBePickedUp(PlayerContext p) => !IsProxy && Decides && !IsAdult && fedDays > 0 && Crouching(p);

        public string GetActionLabel(PlayerContext p) =>
            Body != null ? Body.GetActionLabel(p) : IsDead ? null : CanBePickedUp(p) ? Loc.Get("hud.pup.pickup") : HoldsMeat(p) ? Loc.Get("hud.pup.feed")
            : Mine ? Loc.Get("hud.wolf.next." + (int)NextMode) : LovesMe ? Loc.Get("hud.wolf.stroke") : null;

        public float GetHoldSeconds(PlayerContext p) => Body != null ? Body.GetHoldSeconds(p) : 0f;

        public void Interact(PlayerContext p)
        {
            if (Body != null) { Body.Interact(p); return; }
            if (IsDead) return;
            if (CanBePickedUp(p))
            {
                var spawner = FindAnyObjectByType<AnimalSpawner>();
                if (spawner != null) spawner.PickUp(this, p);
                return;
            }
            if (Tamed && !HoldsMeat(p))
            {
                if (Mine) SetMode(NextMode);
                else if (LovesMe) Send(Act.Stroke, 0f);
                return;
            }
            if (Tamed ? appetite < 10f : fedDays > 0 && lastFedDay == GameClock.Day) { GameEvents.Message(Loc.Get("msg.pup.full"), MessageKind.Denied); return; }
            var food = HoldsMeat(p) ? p.Equipment.HeldItem : null;
            if (food == null || !p.Bag.Inventory.Remove(food, 1)) { GameEvents.Message(Loc.Get("msg.pup.nomeat"), MessageKind.Denied); return; }
            Send(Act.Feed, p.Skills.Model.Perception01);
        }

        private void Send(Act act, float value, Component target = null)
        {
            if (IsProxy) ActRemote?.Invoke(this, act, value, target, default, default);
            else Do(act, value, WolfMaster.Runner, target);
        }

        /// <summary>Host: a player (by id) feeds it, strokes it or orders it. Only those it listens to may order, and only its head shares it.</summary>
        public void Do(Act act, float value, string by, Component target = null, Vector3 from = default, Vector3 way = default)
        {
            if (IsDead || by == null) return;
            switch (act)
            {
                case Act.Feed when Tamed:
                    EatPieces(1);
                    FedBy(by, Mathf.Clamp01(value));
                    break;
                case Act.Feed:
                    if (fedDays > 0 && lastFedDay == GameClock.Day) return;
                    PlayerAudio.PlayNamedAt("eat", transform.position, 0.6f, 15f);
                    if (fedDays == 0 && WolfMaster.IsPerson(by)) firstOwner = by; // raised by one of the tribe, not by you
                    if (!WolfMaster.IsPerson(by)) Stray = false;
                    if (fedDays == 0 || owner != by) { owner = by; master = null; } // it goes with the hand that feeds it
                    appetite = 0f;
                    lastFedDay = GameClock.Day;
                    fedDays++;
                    WolfBonds.Meal(bonds, by, GameClock.Day).nearHour = GameClock.TotalHours;
                    if (fedDays >= DaysToTame(Mathf.Clamp01(value)))
                    {
                        tamedDay = Mathf.Max(1, GameClock.Day);
                        nextHunt = GameClock.TotalHours + definition.huntRestHours;
                        TamedByAll(by);
                    }
                    else TellTo(by, "msg.pup.fed", MessageKind.Event);
                    break;
                case Act.Stroke when Trusts(by):
                    PlayerAudio.PlayNamedAt("squeak", transform.position, 0.4f, 12f);
                    TellTo(by, "msg.wolf.stroked", MessageKind.Ambient);
                    break;
                case Act.Mode when Obeys(by) && Tamed && System.Enum.IsDefined(typeof(Mode), (int)value):
                    Heed(by);
                    Turn((Mode)(int)value, true);
                    break;
                case Act.Sic when Obeys(by) && Tamed:
                    Heed(by);
                    GoFor(target as AnimalBrain, target as Transform);
                    break;
                case Act.Throw when Obeys(by) && Tamed && way.sqrMagnitude > 0.01f:
                    Heed(by);
                    Throw(from, way.normalized);
                    break;
                case Act.Share when by == owner && Tamed && target != null:
                    Share(WolfMaster.IdOf(target.transform), value > 0.5f);
                    break;
            }
        }

        /// <summary>The pup is tame, to everyone who fed it; who fed it most is its head.</summary>
        private void TamedByAll(string last)
        {
            foreach (var b in bonds) b.trusts = b.heard = true;
            string head = WolfBonds.Head(bonds, last);
            if (head != owner) { owner = head; with = last; master = null; }
            foreach (var b in bonds)
                TellTo(b.id, bonds.Count == 1 ? "msg.pup.tamed" : b.id == owner ? "msg.pup.tamedhead" : "msg.pup.tamedtoo", MessageKind.Event, WolfMaster.NameOf(owner));
        }

        /// <summary>A meal from a hand: on enough days it is tame to them too, and who gives most of them leads.</summary>
        private void FedBy(string by, float perception01)
        {
            var b = WolfBonds.Meal(bonds, by, GameClock.Day);
            b.nearHour = GameClock.TotalHours;
            if (!Trusts(by))
            {
                if (b.days < DaysToTame(perception01)) { TellTo(by, "msg.wolf.eats", MessageKind.Ambient); return; }
                TellTo(by, "msg.wolf.trusts", MessageKind.Event, WolfMaster.NameOf(owner));
                TellTo(owner, "msg.wolf.trustsalso", MessageKind.Event, WolfMaster.NameOf(by));
            }
            b.trusts = true;
            string head = WolfBonds.Head(bonds, owner);
            if (head != owner) Lead(head);
        }

        // ---------- Saving ----------

        public override AnimalSave Capture(string kind)
        {
            var s = base.Capture(kind);
            s.fedDays = fedDays; s.lastFedDay = lastFedDay; s.tamedDay = tamedDay; s.appetite = appetite; s.runXp = runXp; s.huntXp = huntXp; s.scentXp = scentXp;
            s.stay = false; s.sit = SitMode(mode); s.calm = CalmMode(mode);
            s.mode1 = (int)mode + 1; s.birthHour = birthHour;
            s.nextHunt = nextHunt;
            s.hasHome = hasHome; s.homePos = homePos; s.homeNights = homeNights; s.homeNightKey1 = homeNightKey + 1;
            s.stray = Stray; s.owner = owner; s.firstOwner = firstOwner; s.given = given; s.withFirstHour = given ? WolfBonds.Find(bonds, firstOwner)?.nearHour ?? 0.0 : 0.0;
            s.fedBy = WolfBonds.Copy(bonds); s.goesAlong = with != null; s.goesWith = with;
            if (SitMode(mode)) s.position = post;
            return s;
        }

        public override void Restore(AnimalSave s)
        {
            fedDays = s.fedDays; lastFedDay = s.lastFedDay; tamedDay = s.tamedDay;
            if (s.mode1 > 0)
            {
                mode = (Mode)(s.mode1 - 1);
                birthHour = s.birthHour;
            }
            else
            {
                // an old save: where it stayed (told to stay or to sit) and whether it was calm decide its mode, and its age follows from when it was tamed
                mode = LegacyMode(s.sit, s.stay, s.calm);
                birthHour = s.tamedDay > 0 ? s.tamedDay * 24.0 - (adultDays - LegacyGrowDays) * 24.0 : GameClock.TotalHours;
            }
            nextHunt = s.nextHunt;
            hasHome = s.hasHome; homePos = s.homePos; homeNights = s.homeNights; homeNightKey = s.homeNightKey1 - 1;
            Stray = s.stray; owner = s.owner ?? WolfMaster.Runner; firstOwner = s.firstOwner ?? WolfMaster.Runner; given = s.given; master = null; loved = null;
            bonds = WolfBonds.From(s); with = s.goesAlong ? s.goesWith ?? WolfMaster.Runner : null;
            appetite = s.appetite; runXp = s.runXp; huntXp = s.huntXp; scentXp = s.scentXp;
            needsHour = GameClock.TotalHours;
            post = s.position;
            Grow();
            base.Restore(s);
        }
    }
}
