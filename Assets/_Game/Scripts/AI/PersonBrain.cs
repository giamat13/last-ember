using System;
using System.Collections.Generic;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.Survival;
using UnityEngine;
using UnityEngine.AI;

namespace LastEmber.AI
{
    /// <summary>
    /// One person (#70, #81). In need when you meet them; helped, they join and follow, wait or live where you tell them.
    /// Online the host runs them and guests see proxies, whose help and orders go to the host.
    /// </summary>
    public partial class PersonBrain : MonoBehaviour, IDamageable, IInteractable
    {
        public enum Act { Feed, Treat, Order, Tell, Trade, Job, Ask, Invite, Hold, Gift }

        /// <summary>Everyone shown now, proxies too.</summary>
        public static readonly List<PersonBrain> All = new List<PersonBrain>();
        /// <summary>Guest: what was done to a person shown from the host's game.</summary>
        public static Action<string, Act, float, string> ActRemote;

        private const float ThinkSeconds = 0.25f, BodyHeight = 1.7f, LieLift = 0.15f, NearFire = 2.2f, CrouchFire = 4f;

        public PersonSave Data { get; private set; }
        public bool IsProxy { get; private set; }
        public bool IsDead { get; private set; }
        public bool Lying { get; private set; }
        public bool Crouched { get; private set; }

        private static TribeSettings S => TribeSettings.Instance;
        private NavMeshAgent agent;
        private Transform body, leader;
        private CharacterModel model;
        public CharacterModel Model => model;
        private CharacterHands hands;
        private float nextThink, nextHit, nextCall, nextStroll;
        private double nextComplaint;
        private bool cold, swimming;

        public bool Follows => Data.joined && Data.order == PersonOrder.Follow;
        private Transform Leader => leader != null ? leader : PlayerContext.Local != null ? PlayerContext.Local.transform : null;
        private float Speed(float s) => s * HumanTypes.Get(HumanTypes.Parse(Data.species)).speedMultiplier;

        public static PersonBrain Create(PersonSave data, Vector3 at, bool proxy)
        {
            var go = new GameObject("Person_" + data.name) { layer = LayerMask.NameToLayer("Animal") };
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, data.yaw, 0f));
            var col = go.AddComponent<CapsuleCollider>();
            col.height = BodyHeight; col.radius = 0.3f; col.center = Vector3.up * (BodyHeight * 0.5f);
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false;
            var p = go.AddComponent<PersonBrain>();
            p.Data = data;
            // saves from before fedBy: only a player feeds a stranger, so a fed one remembers who runs the world
            if (!proxy && !data.joined && !data.hurt && data.fed > 0f && data.fedBy.Count == 0) data.fedBy.Add(WolfMaster.Runner);
            p.IsProxy = proxy;
            p.body = new GameObject("Body").transform;
            p.body.SetParent(go.transform, false);
            p.model = p.body.gameObject.AddComponent<CharacterModel>();
            p.model.Apply(data.look);
            p.hands = p.body.gameObject.AddComponent<CharacterHands>();
            p.Unpack();
            p.nextCall = Time.time + UnityEngine.Random.Range(2f, S.callSeconds);
            if (!proxy)
            {
                p.agent = go.AddComponent<NavMeshAgent>();
                p.agent.radius = 0.3f; p.agent.height = BodyHeight;
                p.agent.acceleration = 12f; p.agent.angularSpeed = 360f; p.agent.stoppingDistance = 0.3f;
                p.agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            }
            return p;
        }

        private void OnEnable() { All.Add(this); GameEvents.OnCallMade += Called; GameEvents.OnCallHeard += Heard; }
        private void OnDisable() { All.Remove(this); GameEvents.OnCallMade -= Called; GameEvents.OnCallHeard -= Heard; }

        /// <summary>Those the animals may go for: helpless strangers are left alone until you have helped them.</summary>
        public static IEnumerable<Transform> Targets()
        {
            foreach (var p in All) if (p.Data.joined && !p.IsDead && !p.IsProxy) yield return p.transform;
        }

        public PersonSave Capture()
        {
            Data.position = transform.position;
            Data.yaw = transform.eulerAngles.y;
            Pack();
            return Data.Clone();
        }

        /// <summary>A guest's copy: how the host says they are now.</summary>
        public void ShowState(PersonSave now, bool full, bool lying, bool crouched, bool dead)
        {
            now.look = Data.look;
            if (!full) { now.bag = Data.bag; now.skills = Data.skills; now.recipes = Data.recipes; now.foods = Data.foods; }
            bool changed = full && Sign(now) != Sign(Data);
            Data = now;
            if (changed) Unpack();
            Lying = lying || dead; Crouched = crouched; IsDead = dead;
        }

        private void Update()
        {
            model.Crouching = Crouched;
            model.Lying = Lying;
            if (charm == null && !string.IsNullOrEmpty(Data.necklace)) charm = body.gameObject.AddComponent<NeckCharm>();
            if (charm != null) charm.Show(Necklace);
            body.localRotation = Quaternion.Slerp(body.localRotation, Lying ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity, 6f * Time.deltaTime);
            // on a bed their height goes by the bed: the walkable ground under it may run a little above or below
            float lift = bedUnder != null ? bedUnder.position.y + 0.11f - transform.position.y : LieLift;
            body.localPosition = Vector3.MoveTowards(body.localPosition, Lying ? Vector3.up * lift : Vector3.zero, Time.deltaTime);
            if (!IsDead && !Data.joined && !Data.visitor) CallForHelp();
            Gestures();
            if (!IsDead && !IsProxy) Swim();
            if (!IsDead && !IsProxy && Meeting) StandWith();
            if (!IsDead && !IsProxy && Held && !swimming) StayFor(heldBy);
            if (Time.time < nextThink) return;
            nextThink = Time.time + ThinkSeconds;
            ShowThings();
            if (!IsDead && !IsProxy) Think();
        }

        private void StayFor(Transform who)
        {
            Stop();
            Vector3 to = who.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 300f * Time.deltaTime);
        }

        // ---------- Swimming ----------

        private bool Deep(Vector3 feet) => LastEmber.World.RiverWater.HasWater && feet.y < LastEmber.World.RiverWater.Level - S.swimDepth * 0.8f;

        /// <summary>In after the one they follow, and back on their feet on dry land (as the tame wolf does).</summary>
        private void Swim()
        {
            var who = Leader;
            if (!swimming)
            {
                // or in deep water any other way (a bug, a bad spawn or save): swim out
                bool stuck = !LastEmber.World.RiverWater.FrozenAt(transform.position) && Deep(transform.position);
                if (!stuck && (!Follows || who == null || !Deep(who.position) || Flat(who.position - transform.position) < S.followDistance)) return;
                swimming = true;
                Lying = Crouched = false;
                agent.enabled = false;
            }
            Vector3 at = transform.position, to = who != null ? who.position - at : Vector3.zero;
            to.y = 0f;
            // nobody to swim after: make for the nearest bank
            float near = S.followDistance * 0.7f;
            if (!(Follows && who != null && (Deep(who.position) || to.magnitude > near)))
            {
                if (bank == null) bank = CompanionBrain.NearestBank(at);
                to = bank != null ? bank.Value - at : Vector3.zero; to.y = 0f;
                near = 0.2f;
            }
            else bank = null;
            if (to.magnitude > near)
            {
                at += to.normalized * (S.swimSpeed * Skills.SwimFactor * Time.deltaTime);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 180f * Time.deltaTime);
            }
            float ground = Physics.Raycast(at + Vector3.up * 20f, Vector3.down, out var hit, 60f,
                ~LayerMask.GetMask("Water", "Animal", "Player"), QueryTriggerInteraction.Ignore) ? hit.point.y : at.y;
            at.y = Mathf.Max(ground, LastEmber.World.RiverWater.Level - S.swimDepth);
            transform.position = at;
            // told to stay while in the water: they still swim to you, and stay once ashore
            if (ground < LastEmber.World.RiverWater.Level - 0.1f || !NavMesh.SamplePosition(at, out var land, 2f, NavMesh.AllAreas)) return;
            if (Follows && who != null && Deep(who.position)) return;
            swimming = false;
            bank = null;
            agent.enabled = true;
            agent.Warp(land.position);
        }

        private Vector3? bank;

        // Heard by each player on their own computer, by their own ears.
        private void CallForHelp()
        {
            var me = PlayerContext.Local;
            if (me == null || Time.time < nextCall) return;
            nextCall = Time.time + S.callSeconds;
            float range = S.callRange * (1f + S.perceptionCallBonus * me.Skills.Model.Perception01);
            if ((me.transform.position - transform.position).sqrMagnitude > range * range) return;
            Vector3 mouth = transform.position + Vector3.up;
            PlayerAudio.PlayNamedAt(PlayerCall.ClipName(PlayerCall.Shout), mouth, 0.5f, range);
            GameEvents.CallDirection(mouth);
        }

        private void Think()
        {
            if (!swimming && !agent.isOnNavMesh)
            {
                if (NavMesh.SamplePosition(transform.position, out var ground, 4f, NavMesh.AllAreas)) agent.Warp(ground.position);
                return;
            }
            Vector3 here = transform.position;
            float air = TemperatureService.AmbientAt(here, Shelter.At(here) != null) + HeatSource.TotalHeatAt(here);
            cold = air < PersonNeeds.FreezesBelow(Data, S, ClothesC);
            if (PersonNeeds.Advance(Data, GameClock.TotalHours, cold, S)) { Tribe.Instance?.Leaves(this); return; }

            if (Meeting || Held)
            {
                if (NearestThreat() == null) return;
                facing = heldBy = null; // danger comes before talk
            }
            if (Data.visitor && !Data.joined) { Camp(); return; }
            if (!Data.joined) { Lying = false; Crouched = true; Stop(); ChooseHeld(false); return; }
            KeepJob();
            KeepHome();
            GrowTrust();
            Complain();
            ThinkOfSomething();
            if (swimming) { ChooseHeld(false); Practice(Skill.Swimming, "swim", 0.02f); return; }

            var threat = NearestThreat();
            ChooseHeld(threat != null);
            if (threat != null) { Data.doing = "danger"; Unpair(); Lying = Crouched = false; Face(threat); return; }

            if (Data.fed < S.eatsBelow && !EatFromBag() && Data.order != PersonOrder.Follow) EatFromBasket();
            TribeNight();
            if (Cares()) { Data.doing = "care"; return; }
            if (Fetches() || Barters() || CaresForTribe() || HelpsStranger()) return;
            if (prey == null && RetrievesThrown()) return;
            if (Follows) { if (!Helps()) { Data.doing = null; Follow(); } }
            else Settle();
        }

        /// <summary>A visitor keeps to their own fire, and stands up to what comes too close.</summary>
        private void Camp()
        {
            var threat = NearestThreat();
            ChooseHeld(threat != null);
            if (threat != null) { Lying = Crouched = false; Face(threat); return; }
            Lying = false;
            if (councilFor != null) { Council(); return; }
            Vector3 to = Data.post - transform.position;
            if (Flat(to) > 3f) { Crouched = false; Go(Data.post, S.walkSpeed); return; }
            Stop();
            Crouched = true;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to);
        }

        // ---------- Joining as a tribe ----------

        private Transform councilFor;
        private readonly List<PersonBrain> toAsk = new List<PersonBrain>();
        private float talkUntil, askerPerception;

        private List<PersonBrain> Band() => All.FindAll(p => p != null && !p.IsDead && p.Data.visitor && !p.Data.joined && (p.Data.post - Data.post).sqrMagnitude < 1f);

        private void Invited(Transform who, float perception01)
        {
            var band = Band();
            if (All.FindAll(p => p != null && !p.IsDead && p.Data.joined).Count + band.Count > S.maxPeople) { Tribe.Say("msg.tribe.toomany"); return; }
            councilFor = who;
            askerPerception = perception01;
            talkUntil = 0f;
            toAsk.Clear();
            toAsk.AddRange(band);
            toAsk.Remove(this);
            Tribe.Say("msg.tribe.council", Data.name);
        }

        /// <summary>From one of theirs to the next, a few words with each; then they all answer together.</summary>
        private void Council()
        {
            if (toAsk.Count > 0)
            {
                var friend = toAsk[0];
                if (friend == null || friend.IsDead || friend.Data.joined) { toAsk.RemoveAt(0); talkUntil = 0f; return; }
                Crouched = false;
                if (Flat(friend.transform.position - transform.position) > 1.8f) { Go(friend.transform.position, S.walkSpeed); return; }
                Stop();
                { var look = friend.transform.position - transform.position; look.y = 0f; if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look); }
                if (talkUntil <= 0f) { talkUntil = Time.time + S.councilSeconds; hands.Swing(true, 0.8f); }
                else if (Time.time >= talkUntil) { toAsk.RemoveAt(0); talkUntil = 0f; }
                return;
            }
            var who = councilFor;
            councilFor = null;
            var band = Band();
            bool yes = Data.fedBy.Contains(WolfMaster.IdOf(who)) || UnityEngine.Random.value < S.visitorJoinChance * (1f + S.perceptionTrustBonus * askerPerception);
            foreach (var p in band)
                if (yes) p.Join(who);
                else p.Data.declined = true;
            Tribe.Say(yes ? "msg.tribe.united" : "msg.tribe.declined");
        }

        /// <summary>Home is where you last told them to live. Away from it with you for long enough, or left far behind, they go back by themselves.</summary>
        private void KeepHome()
        {
            if (Data.order == PersonOrder.Live) { Data.home = Data.post; Data.hasHome = true; Data.followUntil = 0.0; return; }
            if (!Data.hasHome && TribeHome(out var camp)) { Data.home = camp; Data.hasHome = true; } // old saves: followers with no home (#238)
            if (!Data.hasHome) return;
            if (Data.followUntil <= 0.0) Data.followUntil = GameClock.TotalHours + S.followHours * (1f + Data.trust / 100f);
            bool leftBehind = Data.order == PersonOrder.Wait && Leader != null && Flat(Leader.position - transform.position) > S.leftBehindRange;
            if (GameClock.TotalHours < Data.followUntil && !leftBehind) return;
            Data.order = PersonOrder.Live;
            Data.post = Data.home;
            Data.followUntil = 0.0;
            nextStroll = 0f;
            DropWork();
            Tribe.Say("msg.person.gohome", Data.name);
        }

        /// <summary>By the tribe store; without one, where another of the tribe lives.</summary>
        private bool TribeHome(out Vector3 at)
        {
            var store = FindAnyObjectByType<Building.TribeStore>();
            var other = store == null ? All.Find(p => p != this && p != null && !p.IsDead && p.Data.joined && p.Data.hasHome) : null;
            at = store != null ? store.transform.position + Vector3.forward * 1.5f : other != null ? other.Data.home : default;
            return store != null || other != null;
        }

        // no fixed jobs for now: everyone does what is needed (old saves with a job: dropped)
        private void KeepJob() => Data.job = PersonJob.Any;

        // ---------- Where they go ----------

        /// <summary>On the way with you: joins your hunt, and does the work given to them close by.</summary>
        private bool Helps()
        {
            var who = Leader;
            if (who == null) return false;
            float dist = Flat(who.position - transform.position);
            JoinYourHunt();
            bool hunts = prey != null;
            if (dist > (hunts ? S.togetherRange * 2f : S.helpRadius * 1.5f)) { DropWork(); return false; }
            return Work(who.position, hunts ? S.togetherRange : S.helpRadius);
        }

        private void Follow()
        {
            Lying = Crouched = false;
            var who = Leader;
            if (who == null) { Stop(); return; }
            float dist = Vector3.Distance(transform.position, who.position);
            if (dist > S.catchUpDistance)
            {
                if (NavMesh.SamplePosition(who.position - who.forward * 8f, out var hit, 6f, NavMesh.AllAreas)) agent.Warp(hit.position);
            }
            else if (dist > S.followDistance)
                Go(who.position + Side(who) * 2f, dist > S.followDistance * 2.5f ? S.runSpeed : S.walkSpeed * 1.5f);
            else Stop();
        }

        /// <summary>Everyone keeps their own place around a person or a fire.</summary>
        private float Angle => (Data.id.GetHashCode() & 0xffff) % 360;
        private Vector3 Side(Transform who) => who.rotation * Quaternion.Euler(0f, 100f + Angle * 160f / 360f, 0f) * Vector3.forward;

        private void Settle()
        {
            // far from home: there first, a stretch at a time, as the ground ahead may not be ready yet
            Vector3 homeward = Data.post - transform.position;
            // in the evening everyone who lives here comes back to the camp
            if (AtHome && Flat(homeward) > (GameClock.IsNight ? S.homeRadius * 1.5f : S.workRadius * 1.5f))
            {
                Lying = Crouched = false;
                Go(transform.position + Vector3.ClampMagnitude(homeward, 30f), S.walkSpeed);
                Data.doing = "home";
                DropWork();
                return;
            }
            if (KeepsDry()) return;
            if (AtHome && Work(Data.post, S.workRadius)) return;
            if (OnWatch()) { Patrol(); return; }
            bool rests = GameClock.IsNight;
            Data.doing = rests ? "sleep" : cold ? "warm" : null;
            var bed = rests && !cold && AtHome ? OwnBed() : null; // too cold for the bed: the fire
            bedUnder = null;
            if (bed != null)
            {
                Vector3 at = bed.transform.position + bed.transform.forward * 0.85f; // the feet: the body lies back from them, over the bed
                if (Flat(at - transform.position) > 0.6f) { Lying = Crouched = false; Go(at, S.walkSpeed); return; }
                Stop();
                if (!Lying) agent.Warp(at);
                transform.rotation = Quaternion.Euler(0f, bed.transform.eulerAngles.y, 0f);
                Lying = true;
                bedUnder = bed.transform;
                Crouched = false;
                return;
            }
            var fire = rests || cold ? NearestFire(S.fireRange) : null;
            if (fire != null)
            {
                Vector3 seat = fire.transform.position + Quaternion.Euler(0f, Angle, 0f) * Vector3.forward * NearFire;
                if (Flat(seat - transform.position) > 1f && Flat(fire.transform.position - transform.position) > CrouchFire) { Lying = Crouched = false; Go(seat, S.walkSpeed); return; }
                if (!Arrived) return;
                Vector3 to = fire.transform.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to); // feet to the fire when lying down
                Lying = rests; Crouched = !rests;
                return;
            }
            Vector3 post = Data.post;
            if (Data.order == PersonOrder.Live && !rests)
            {
                Lying = Crouched = false;
                if (!Arrived) { nextStroll = Time.time + UnityEngine.Random.Range(S.idleSeconds.x, S.idleSeconds.y); return; }
                if (Time.time < nextStroll) return;
                var r = UnityEngine.Random.insideUnitCircle * S.homeRadius;
                Go(post + new Vector3(r.x, 0f, r.y), S.walkSpeed);
                nextStroll = Time.time + S.idleSeconds.y;
                return;
            }
            if (Flat(post - transform.position) > 1.5f && !Lying) { Crouched = false; Go(post, S.walkSpeed); return; }
            if (!Arrived) return;
            Lying = rests;
            Crouched = false;
        }

        private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        private HeatSource NearestFire(float range)
        {
            var home = TribeFire.Near(transform.position, range);
            if (home != null && home.IsLit) return home.GetComponentInChildren<HeatSource>();
            HeatSource best = null;
            float bestD = range;
            foreach (var h in HeatSource.All)
            {
                if (!h.IsActive || !h.burns || h.GetComponentInParent<Campfire>() == null) continue;
                float d = Vector3.Distance(h.transform.position, transform.position);
                if (d < bestD) { bestD = d; best = h; }
            }
            return best;
        }

        private bool Arrived => !agent.pathPending && (!agent.hasPath || agent.remainingDistance <= 0.6f);

        private void Go(Vector3 to, float speed)
        {
            agent.speed = Speed(speed);
            if (NavMesh.SamplePosition(to, out var hit, 5f, NavMesh.AllAreas) &&
                (!LastEmber.World.RiverWater.HasWater || hit.position.y >= LastEmber.World.RiverWater.Level - 0.02f)) agent.SetDestination(hit.position);
        }

        private void Stop() { if (agent.hasPath) agent.ResetPath(); }

        // ---------- Danger ----------

        private AnimalBrain NearestThreat()
        {
            AnimalBrain best = null;
            float bestSq = S.threatRange * S.threatRange;
            foreach (var a in AnimalBrain.All)
            {
                if (a == null || !a.isActiveAndEnabled || a.IsDead || a.IsTrapped || a.IsProxy || a is CompanionBrain || !a.Definition.predator) continue;
                float sq = (a.transform.position - transform.position).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = a; }
            }
            return best;
        }

        private void Face(AnimalBrain threat)
        {
            Vector3 to = threat.transform.position - transform.position;
            bool inReach = Strikes(threat);
            if (Stands && Data.health > S.maxHealth * S.fleeHealth)
            {
                if (!inReach) { Go(threat.transform.position, S.runSpeed); return; }
                Stop();
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to);
                return;
            }
            // to a fire, or else to you, or else straight away from it
            var fire = NearestFire(S.fireRange * 2f);
            if (fire != null) Go(fire.transform.position - to.normalized * NearFire, S.runSpeed);
            else if (Leader != null && Flat(Leader.position - transform.position) < S.catchUpDistance) Go(Leader.position - to.normalized * 2f, S.runSpeed);
            else Go(transform.position - to.normalized * S.threatRange, S.runSpeed);
        }

        /// <summary>Animals hurt them. The players' own blows never do (<see cref="CompanionBrain.Spared"/>).</summary>
        public void TakeHit(HitInfo hit)
        {
            if (IsDead || IsProxy) return;
            Data.health -= hit.Damage * HumanTypes.Get(HumanTypes.Parse(Data.species)).damageTakenMultiplier;
            PlayerAudio.PlayAt(PlayerAudio.Sfx.HitFlesh, transform.position);
            if (Data.health <= 0f) Die();
        }

        // shortcut: the body is not saved, it is gone after a load. Save it if burials are added.
        private void Die()
        {
            Unpair();
            IsDead = Lying = true;
            Crouched = false;
            agent.enabled = false;
            if (Necklace != null) Bag.Add(Necklace, 1, GameClock.TotalHours); // it stays with their things
            Data.necklace = null;
            DropAll();
            WolfGoes(true);
            Tribe.Say("msg.person.died", Data.name);
            Destroy(gameObject, S.bodySeconds);
        }

        /// <summary>What becomes of their wolf: back to the one who raised it when they die, off with them when they leave.</summary>
        public void WolfGoes(bool died)
        {
            var spawner = FindAnyObjectByType<AnimalSpawner>();
            if (spawner != null) spawner.OwnerGone(this, died);
        }

        // ---------- Needs ----------

        private void Complain()
        {
            var me = PlayerContext.Local;
            bool hungry = Data.fed < S.hungryBelow;
            if ((!hungry && !cold) || me == null || GameClock.TotalHours < nextComplaint || Flat(me.transform.position - transform.position) > S.threatRange * 2f) return;
            nextComplaint = GameClock.TotalHours + S.complainHours;
            GameEvents.Message(Loc.Format(Data.miseryHours > S.leaveAfterHours * 0.5f ? "msg.person.fedup" : hungry ? "msg.person.hungry" : "msg.person.cold", Data.name));
        }

        private bool EatFromBag()
        {
            var food = FindItem(Bag, Edible);
            if (food == null || !Bag.Remove(food, 1)) return false;
            Eat(food.hungerRestore);
            return true;
        }

        private int tribeNight = -1;

        /// <summary>Once a night at home: a meal together at a lit tribe fire; a tribe fire left cold night after night drives them off.</summary>
        private void TribeNight()
        {
            if (!Data.joined || !AtHome || !GameClock.IsNight) return;
            int night = (int)((GameClock.TotalHours - 12.0) / 24.0);
            if (night == tribeNight) return;
            var fire = TribeFire.Near(Data.post);
            if (fire == null) return;
            if (!fire.IsLit)
            {
                // wait until late in the night before calling it cold
                if (GameClock.Hour >= S.coldHearthHour || GameClock.Hour < GameClock.SunriseHour) ColdNight(night);
                return;
            }
            if ((fire.transform.position - transform.position).sqrMagnitude > S.mealRange * S.mealRange) return;
            tribeNight = night;
            Data.coldNights = 0;
            Bond(S.trustMeal);
            var food = FindItem(Bag, Edible);
            if (food != null && Bag.Remove(food, 1)) Eat(food.hungerRestore * S.tribeMealBonus);
            else EatFromBasket(S.tribeMealBonus);
            Data.miseryHours = 0f;
            Teach();
        }

        private void ColdNight(int night)
        {
            tribeNight = night;
            // the brave put up with it a night longer
            if (++Data.coldNights >= S.coldNightsToLeave + (Data.brave ? 1 : 0)) Data.miseryHours = PersonNeeds.Patience(Data, S);
            else GameEvents.Message(Loc.Format("msg.person.coldhearth", Data.name));
        }

        private void EatFromBasket(float worth = 1f)
        {
            foreach (var e in PlacedStructures.All)
            {
                if (!e.Instance.TryGetComponent<Basket>(out var basket) || Flat(basket.transform.position - transform.position) > S.basketRange) continue;
                var food = FindItem(basket.Contents, Edible);
                if (food == null || !basket.Contents.Remove(food, 1)) continue;
                Eat(food.hungerRestore * worth);
                return;
            }
        }

        private void Eat(float hunger)
        {
            Data.fed = Mathf.Clamp(Data.fed + hunger * S.foodFactor, 0f, 100f);
            PlayerAudio.PlayNamedAt("eat", transform.position, 0.6f, 15f);
        }

        public static bool Edible(ItemDefinition i) => i.IsFood && i.hungerRestore > 0f && !i.Poisonous;
        private static bool Heals(ItemDefinition i) => i.treatsWounds;

        private static ItemDefinition FindItem(Inventory from, Func<ItemDefinition, bool> fits)
        {
            foreach (var s in from.Slots)
                if (s != null && s.item != null && s.count > 0 && fits(s.item) && !s.IsSpoiled(GameClock.TotalHours)) return s.item;
            return null;
        }

        /// <summary>What you would give: only the thing in your hand, if it fits.</summary>
        private static ItemDefinition Gift(PlayerContext p, Func<ItemDefinition, bool> fits)
        {
            var held = p.Equipment.HeldStack;
            return held != null && held.item != null && fits(held.item) && !held.IsSpoiled(GameClock.TotalHours) ? held.item : null;
        }

        private bool Wounded => Data.joined ? Data.health < S.maxHealth * 0.9f : Data.hurt;

        // ---------- Talking to them ----------

        public string GetDisplayName(PlayerContext p) =>
            IsDead ? Loc.Format("name.dead", Data.name)
            : Data.visitor && !Data.joined ? Loc.Format("name.person.visitor", Data.name)
            : !Data.joined ? Loc.Get(Data.hurt ? "name.person.hurt" : "name.person.hungry")
            : Loc.Format("name.person", Data.name, Mathf.RoundToInt(Data.health / S.maxHealth * 100f), Mathf.RoundToInt(Data.fed), Activity);

        public string GetActionLabel(PlayerContext p)
        {
            if (IsDead) return null;
            if (Wounded && Gift(p, Heals) != null) return Loc.Get("hud.person.treat");
            if (Data.joined && Gift(p, Nicer) != null) return Loc.Get("hud.person.necklace");
            return Loc.Get("hud.person.talk");
        }

        public float GetHoldSeconds(PlayerContext p) => 0f;

        public void Interact(PlayerContext p)
        {
            if (IsDead) return;
            var herb = Wounded ? Gift(p, Heals) : null;
            var necklace = Data.joined ? Gift(p, Nicer) : null;
            if (herb != null && p.Bag.Inventory.Remove(herb, 1)) Send(Act.Treat, herb.healthChange);
            else if (necklace != null && p.Bag.Inventory.Remove(necklace, 1)) Send(Act.Gift, 0f, p.Skills.Model.Perception01, necklace.id);
            else OnTalk?.Invoke(this); // food is given in the swap: they eat it there
        }

        private ItemDefinition Necklace => string.IsNullOrEmpty(Data.necklace) || Items == null ? null : Items.Get(Data.necklace);
        private NeckCharm charm;

        /// <summary>A necklace finer than the one they wear (#84).</summary>
        private bool Nicer(ItemDefinition item) => item.giftTrust > (Necklace != null ? Necklace.giftTrust : 0f);

        private bool TakesFood => Data.fed <= 95f && (Data.joined || !Data.hurt);

        private Transform heldBy;
        private float heldUntil;
        private bool Held => heldBy != null && Time.time < heldUntil;

        /// <summary>Someone has their swap window open with them: they stay and look at that one. Send again while it is open.</summary>
        public void Hold() => Send(Act.Hold, 0f);

        public void Order(PersonOrder order) => Send(Act.Order, (int)order);

        /// <summary>Home is somewhere else now: what they were busy with there is over.</summary>
        public void MoveHome(Vector3 at)
        {
            Tribe.Rehome(Data, at);
            nextThink = 0f;
            DropWork();
        }


        /// <summary>Ask a passing tribe to become one with yours.</summary>
        public void Invite() => Send(Act.Invite, 0f, PlayerContext.Local.Skills.Model.Perception01);

        private void Send(Act act, float value, float perception01 = 0f, string text = null)
        {
            // shortcut: a guest's keen senses do not count towards joining; send them along if guests notice
            if (IsProxy) ActRemote?.Invoke(Data.id, act, value, text);
            else Do(act, value, PlayerContext.Local.transform, perception01, text);
        }

        /// <summary>Host: someone (you or a guest) helped this person or told them something.</summary>
        /// <returns>For a swap: what goes back to that player.</returns>
        public Deal Do(Act act, float value, Transform who, float perception01 = 0f, string text = null)
        {
            if (IsDead && act != Act.Trade) return null;
            switch (act)
            {
                case Act.Hold:
                    if (!Held && Data.joined)
                    {
                        // whatever they were at waits until the window is closed
                        DropWork();
                        Unpair();
                        Lying = Crouched = false;
                        Data.doing = null;
                    }
                    heldBy = who;
                    heldUntil = Time.time + 1.5f;
                    break;
                case Act.Treat:
                    Data.health = Mathf.Clamp(Data.health + Mathf.Clamp(value, 0f, 50f), 0f, S.maxHealth);
                    if (Data.joined) Bond(S.trustTreat * (1f + S.perceptionTrustBonus * perception01));
                    if (!Data.joined && Data.hurt) Join(who);
                    break;
                case Act.Gift when Data.joined:
                    var gift = Items != null ? Items.Get(text) : null;
                    if (gift == null || !Nicer(gift)) break;
                    var old = Necklace;
                    // only the step up counts, so swapping necklaces back and forth earns nothing
                    Bond((gift.giftTrust - (old != null ? old.giftTrust : 0f)) * (1f + S.perceptionTrustBonus * perception01));
                    if (old != null) Bag.Add(old, 1, GameClock.TotalHours);
                    Data.necklace = gift.id;
                    Tribe.Say("msg.person.necklace", Data.name);
                    break;
                case Act.Feed:
                    float before = Data.fed;
                    Eat(Mathf.Clamp(value, 0f, 100f));
                    if (Data.joined) { Bond((Data.fed - before) * S.trustPerFood * (1f + S.perceptionTrustBonus * perception01)); break; }
                    string fedBy = WolfMaster.IdOf(who);
                    bool first = fedBy != null && !Data.fedBy.Contains(fedBy);
                    if (first) Data.fedBy.Add(fedBy);
                    if (Data.visitor) { Tribe.Say("msg.person.grateful"); break; }
                    if (first && (Data.hurt || Data.fed < PersonNeeds.FedToJoin(perception01, S))) Tribe.Say("msg.person.grateful");
                    if (Data.hurt) break;
                    if (Data.fed >= PersonNeeds.FedToJoin(perception01, S)) Join(who);
                    else Tribe.Say("msg.person.more");
                    break;
                case Act.Invite when Data.visitor && !Data.joined && !Data.declined && councilFor == null:
                    Invited(who, perception01);
                    break;
                case Act.Order when Data.joined:
                    Data.followUntil = 0.0;
                    Data.asked = null;
                    Data.order = (PersonOrder)Mathf.Clamp((int)value, 0, 2);
                    Data.post = transform.position;
                    leader = who;
                    nextThink = nextStroll = 0f;
                    DropWork();
                    break;
                case Act.Ask when Data.joined:
                    Asked(text, who);
                    break;
                case Act.Tell:
                    int learned = Knowledge.Hear(text, Book.Learn, LearnFood);
                    if (learned > 0) Version++;
                    Tribe.Say(learned > 0 ? "msg.person.learned" : "msg.person.knewall", Data.name);
                    break;
                case Act.Trade:
                    var deal = JsonUtility.FromJson<Deal>(text);
                    var back = Swap(deal, value, WolfMaster.IdOf(who));
                    if (back.done) EatGift(deal, who, perception01);
                    return back;
            }
            return null;
        }

        /// <summary>Food in a swap is feeding them: a hungry one eats it on the spot, the rest stays in their bag.</summary>
        private void EatGift(Deal deal, Transform who, float perception01)
        {
            foreach (var s in deal.give)
            {
                var stack = Knowledge.Is(s) ? null : s.ToStack(Items);
                if (stack == null || !Edible(stack.item) || stack.IsSpoiled(GameClock.TotalHours)) continue;
                for (int i = 0; i < stack.count && TakesFood && Bag.Remove(stack.item, 1); i++) Do(Act.Feed, stack.item.hungerRestore, who, perception01);
            }
        }

        public void Join(Transform who)
        {
            Data.joined = true;
            Data.visitor = false;
            Bond(S.trustJoin);
            Data.hurt = false;
            // they go home (#238); with no home yet there is nowhere to go, so they stay with you
            Data.order = PersonOrder.Follow;
            if (TribeHome(out var home))
            {
                Data.order = PersonOrder.Live;
                Data.home = Data.post = home;
                Data.hasHome = true;
            }
            Data.needsHour = GameClock.TotalHours;
            leader = who;
            if (PlayerContext.Local != null && who == PlayerContext.Local.transform) GameEvents.PersonJoined();
            Tribe.Say("msg.person.joined", Data.name, "person.talent." + (int)Data.talent, Data.brave ? "person.brave" : "person.careful");
        }
    }
}
