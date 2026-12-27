using System;
using System.Collections.Generic;
using System.Globalization;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Net;
using LastEmber.Player;
using UnityEngine;
using UnityEngine.AI;

namespace LastEmber.AI
{
    /// <summary>
    /// The people of this world (#70): brings someone in need now and then, puts people away when you are far
    /// and back when you return, saves them, and answers the "person" command. Online only the host's runs.
    /// </summary>
    public partial class Tribe : MonoBehaviour, ISaveParticipant
    {
        public static Tribe Instance { get; private set; }
        /// <summary>Host: a message about a person, for the guests too.</summary>
        public static Action<string, string[]> Said;
        public static readonly string[] Words = { "status", "follow", "wait", "live", "join", "swap", "visit", "trust", "health", "hunger" };

        private const float TickSeconds = 2f;
        private readonly List<PersonSave> away = new List<PersonSave>(); // far from you, or waiting for their ground
        private double nextMeeting; // game hours; 0 = not planned yet
        private float timer;

        private static TribeSettings S => TribeSettings.Instance;

        private void OnEnable() { Instance = this; SaveService.Register(this); GameEvents.OnCallMade += Called; GameEvents.OnHomeMoved += MoveHome; }
        private void OnDisable() { if (Instance == this) Instance = null; SaveService.Unregister(this); GameEvents.OnCallMade -= Called; GameEvents.OnHomeMoved -= MoveHome; }

        /// <summary>The store was carried somewhere new: that is home now for all your people and tamed wolves. The host decides.</summary>
        private void MoveHome(Vector3 store)
        {
            if (CoopNet.IsGuest) return;
            Vector3 at = store + Vector3.forward * 1.5f; // beside it, not inside
            foreach (var p in PersonBrain.All)
                if (p.Data.joined && !p.IsDead) p.MoveHome(at);
            foreach (var p in away)
                if (p.joined) Rehome(p, at);
            foreach (var a in AnimalBrain.All)
                if (a is CompanionBrain wolf) wolf.MoveHome(at);
        }

        public static void Rehome(PersonSave p, Vector3 at)
        {
            p.home = at;
            p.hasHome = true;
            // those following you stay with you, and go to the new home when they leave you
            if (p.order == PersonOrder.Follow) return;
            p.order = PersonOrder.Live;
            p.post = at;
        }

        private void Called(int kind)
        {
            if (kind == PlayerCall.Whistle && !CoopNet.IsGuest && PlayerContext.Local != null) Whistled(PlayerContext.Local.transform);
        }

        /// <summary>Your people who hear a whistle come along with whoever whistled; a sharp ear hears it further.</summary>
        public void Whistled(Transform who)
        {
            var call = PlayerContext.Local != null ? PlayerContext.Local.GetComponent<PlayerCall>() : null;
            if (call == null) return;
            float range = call.Range(PlayerCall.Whistle);
            int heard = 0;
            foreach (var p in PersonBrain.All)
            {
                if (!p.Data.joined || p.IsDead || p.IsProxy || Vector3.Distance(p.transform.position, who.position) > range * (1f + S.whistleHearingBonus * p.Skills.Perception01)) continue;
                p.Do(PersonBrain.Act.Order, (float)PersonOrder.Follow, who);
                heard++;
            }
            // shortcut: those put away far off only hear the local player's whistle; track their leader if guests need it
            if (who == PlayerContext.Local.transform)
                foreach (var p in away)
                {
                    if (!p.joined || Vector3.Distance(p.position, who.position) > range) continue;
                    p.order = PersonOrder.Follow;
                    heard++;
                }
            if (heard > 0 && who == PlayerContext.Local.transform) GameEvents.Message(Loc.Get("msg.person.whistle"));
        }

        /// <summary>A message to every player. Arguments that are text keys are shown in each player's language.</summary>
        public static void Say(string key, params string[] args)
        {
            Show(key, args);
            Said?.Invoke(key, args);
        }

        public static void Show(string key, string[] args)
        {
            var texts = new object[args.Length];
            for (int i = 0; i < args.Length; i++) texts[i] = args[i].StartsWith("person.") ? Loc.Get(args[i])
                : args[i].StartsWith("recipe:") ? RecipeTitle(args[i].Substring(7)) : args[i].StartsWith("item:") ? ItemTitle(args[i].Substring(5)) : args[i];
            GameEvents.Message(texts.Length == 0 ? Loc.Get(key) : Loc.Format(key, texts));
        }

        private static string ItemTitle(string id)
        {
            var item = PlayerContext.Local != null ? PlayerContext.Local.Bag.Database.Get(id) : null;
            return item != null ? ItemKnowledge.Name(item) : id;
        }

        private static string RecipeTitle(string id)
        {
            var me = PlayerContext.Local;
            var r = me != null ? me.Bag.Database.recipes.Find(x => x != null && x.id == id) : null;
            return r != null ? r.Title : id;
        }

        private void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = TickSeconds;
            var ctx = PlayerContext.Local;
            if (ctx == null || CoopNet.IsGuest) return;
            PutAway(ctx);
            BringBack(ctx);
            TryMeet(ctx);
            TryVisit(ctx);
        }

        private void PutAway(PlayerContext ctx)
        {
            Vector3 me = ctx.transform.position;
            for (int i = PersonBrain.All.Count - 1; i >= 0; i--)
            {
                var p = PersonBrain.All[i];
                if (p.IsProxy) continue;
                float dist = Vector3.Distance(p.transform.position, me);
                if (p.IsDead || p.Follows)
                {
                    if (p.IsDead && dist > S.storeDistance) Destroy(p.gameObject);
                    continue; // followers catch up by themselves
                }
                bool goneOff = !p.Data.joined && GameClock.TotalHours > p.Data.leavesAtHour && !AnimalSpawner.Visible(ctx, p.transform.position);
                if (goneOff && Stays(p)) continue;
                if (dist > S.storeDistance && !goneOff)
                {
                    var saved = p.Capture();
                    if (saved.joined && saved.order == PersonOrder.Live) saved.position = saved.post; // out hunting: they find home by themselves
                    away.Add(saved);
                }
                if (goneOff) p.WolfGoes(false);
                if (dist > S.storeDistance || goneOff) Destroy(p.gameObject);
            }
            away.RemoveAll(p => !p.joined && GameClock.TotalHours > p.leavesAtHour);
        }

        private void BringBack(PlayerContext ctx)
        {
            var me = ctx.transform;
            for (int i = away.Count - 1; i >= 0; i--)
            {
                var p = away[i];
                Vector3 at = p.joined && p.order == PersonOrder.Follow ? me.position - me.forward * 3f : p.position;
                if ((at - me.position).sqrMagnitude > S.wakeDistance * S.wakeDistance) continue;
                if (!NavMesh.SamplePosition(at, out var hit, 4f, NavMesh.AllAreas)) continue; // no ground there yet
                double hours = GameClock.TotalHours - p.needsHour;
                PersonNeeds.AdvanceAway(p, GameClock.TotalHours, S);
                away.RemoveAt(i);
                PersonBrain.Create(p, hit.position, false).WorkedAway(hours);
            }
        }

        // ---------- Meeting ----------

        private int Count(Predicate<PersonSave> which)
        {
            int n = away.FindAll(which).Count;
            foreach (var p in PersonBrain.All) if (!p.IsProxy && !p.IsDead && which(p.Data)) n++;
            return n;
        }

        private void TryMeet(PlayerContext ctx)
        {
            double now = GameClock.TotalHours;
            if (nextMeeting <= 0.0) nextMeeting = now + S.firstMeetingHours;
            if (now < nextMeeting || ctx.Vitals.IsDead || Count(p => !p.joined && !p.visitor) > 0 || Count(p => !p.visitor) >= S.maxPeople) return;
            float angle = UnityEngine.Random.value * 360f, d = UnityEngine.Random.Range(S.meetingDistance.x, S.meetingDistance.y);
            Vector3 at = ctx.transform.position + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * d;
            if (!Physics.Raycast(at + Vector3.up * 200f, Vector3.down, out var ground, 400f, ~LayerMask.GetMask("Water"), QueryTriggerInteraction.Ignore)) return;
            if (!NavMesh.SamplePosition(ground.point, out var hit, 4f, NavMesh.AllAreas) || AnimalSpawner.Visible(ctx, hit.position)) return;
            if (LastEmber.World.RiverWater.HasWater && hit.position.y < LastEmber.World.RiverWater.Level) return;
            PersonBrain.Create(Stranger(), hit.position, false);
            nextMeeting = now + UnityEngine.Random.Range(S.meetingHours.x, S.meetingHours.y) / (1f + S.perceptionMeetingBonus * ctx.Skills.Model.Perception01);
        }

        private PersonSave Stranger()
        {
            var human = HumanTypes.All[UnityEngine.Random.Range(0, HumanTypes.All.Length)];
            bool female = UnityEngine.Random.value < 0.5f, hurt = UnityEngine.Random.value < S.hurtChance;
            var names = new List<string>(female ? S.femaleNames : S.maleNames);
            var free = names.FindAll(n => Count(p => p.name == n) == 0);
            if (free.Count > 0) names = free;
            var look = RandomLook(female);
            look.human = human.species.ToString();
            return new PersonSave
            {
                id = Guid.NewGuid().ToString("N").Substring(0, 12),
                name = names.Count > 0 ? names[UnityEngine.Random.Range(0, names.Count)] : "Aru",
                species = look.human, look = look, hurt = hurt,
                talent = (PersonTalent)UnityEngine.Random.Range(0, 4), brave = UnityEngine.Random.value < 0.5f,
                health = hurt ? S.hurtHealth : S.maxHealth, fed = hurt ? S.eatsBelow : 0f,
                yaw = UnityEngine.Random.value * 360f, needsHour = GameClock.TotalHours, leavesAtHour = GameClock.TotalHours + S.waitsForHelpHours,
            };
        }

        private static CharacterLook RandomLook(bool female)
        {
            float R() => UnityEngine.Random.Range(0.12f, 0.88f);
            var art = CharacterArt.Instance;
            return new CharacterLook
            {
                female = female, weight = UnityEngine.Random.Range(0.1f, 0.6f), muscle = R(), age = UnityEngine.Random.Range(0f, 0.8f), skin = R(),
                hair = art != null ? UnityEngine.Random.Range(1, art.HairOf(female).Length + 1) : 1, hairColor = UnityEngine.Random.value,
                eyes = art != null && art.eyeColours != null ? UnityEngine.Random.Range(0, art.eyeColours.Length) : 0,
                height = R(), neck = R(), noseSize = R(), noseWidth = R(), noseHump = R(), noseTip = R(), jaw = R(), chin = R(),
                mouthWidth = R(), lips = R(), cheeks = R(), ears = R(), earShape = R(), clothes = R(), headSize = R(),
            };
        }

        /// <summary>They have had enough of hunger or cold.</summary>
        public void Leaves(PersonBrain p)
        {
            p.DropAll();
            p.WolfGoes(false);
            Say("msg.person.left", p.Data.name);
            Destroy(p.gameObject);
        }

        // ---------- Saving ----------

        public void Capture(SaveData data)
        {
            data.nextPersonHour = nextMeeting;
            data.nextVisitHour = nextVisit;
            foreach (var p in away) data.people.Add(p.Clone());
            foreach (var p in PersonBrain.All) if (!p.IsProxy && !p.IsDead) data.people.Add(p.Capture());
        }

        public void Restore(SaveData data)
        {
            away.Clear();
            foreach (var p in PersonBrain.All) if (!p.IsProxy) Destroy(p.gameObject);
            if (CoopNet.IsGuest) return; // the host's people are shown, none of our own
            nextMeeting = data.nextPersonHour;
            nextVisit = data.nextVisitHour;
            if (data.people != null) foreach (var p in data.people) if (p != null && !string.IsNullOrEmpty(p.id)) away.Add(p);
        }

        // ---------- Console ----------

        /// <summary>spawn person: someone in need, right there.</summary>
        public bool SpawnDebug(Vector3 at)
        {
            if (CoopNet.IsGuest || !NavMesh.SamplePosition(at, out var hit, 10f, NavMesh.AllAreas)) return false;
            PersonBrain.Create(Stranger(), hit.position, false);
            return true;
        }

        /// <summary>person status | follow | wait | live | job &lt;name&gt; | join | health|hunger set|add &lt;n&gt;: the nearest person.</summary>
        public static void Run(string[] parts)
        {
            var ctx = PlayerContext.Local;
            PersonBrain p = null;
            foreach (var a in PersonBrain.All)
                if (ctx != null && !a.IsDead && !a.IsProxy && (p == null || (a.transform.position - ctx.transform.position).sqrMagnitude < (p.transform.position - ctx.transform.position).sqrMagnitude)) p = a;
            if (p == null && !(parts.Length > 1 && parts[1].ToLowerInvariant() == "visit")) { GameEvents.Message(Loc.Get("person.none"), MessageKind.Denied); return; }
            string word = parts.Length > 1 ? parts[1].ToLowerInvariant() : "";
            switch (word)
            {
                case "status":
                    GameEvents.Message(Loc.Format("person.status", p.Data.name, Mathf.RoundToInt(p.Data.health), Mathf.RoundToInt(p.Data.fed),
                        Loc.Get("person.talent." + (int)p.Data.talent), Loc.Get(p.Data.brave ? "person.brave" : "person.careful"), p.Data.miseryHours));
                    return;
                case "follow": case "wait": case "live":
                    if (!p.Data.joined) { GameEvents.Message(Loc.Get("person.none"), MessageKind.Denied); return; }
                    p.Do(PersonBrain.Act.Order, word == "follow" ? 0 : word == "wait" ? 1 : 2, ctx.transform);
                    return;
                case "visit":
                    if (Cheat(parts) && Instance != null) Instance.Visit(ctx, ctx.transform.position + ctx.transform.forward * 12f, true);
                    return;
                case "trust" when parts.Length == 3 && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float trust):
                    if (Cheat(parts)) p.Data.trust = Mathf.Clamp(trust, 0f, 100f);
                    return;
                case "join":
                    if (Cheat(parts) && !p.Data.joined) p.Join(ctx.transform);
                    return;
                case "swap": // with whoever stands closest to them
                    PersonBrain q = null;
                    foreach (var a in PersonBrain.All)
                        if (a != p && !a.IsDead && !a.IsProxy && (q == null || (a.transform.position - p.transform.position).sqrMagnitude < (q.transform.position - p.transform.position).sqrMagnitude)) q = a;
                    if (!p.BarterNow(q) && (q == null || !q.BarterNow(p))) GameEvents.Message(Loc.Get("person.noswap"), MessageKind.Denied);
                    return;
                case "health" when parts.Length == 4:
                case "hunger" when parts.Length == 4:
                    if (!float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float n) || (parts[2] != "set" && parts[2] != "add")) break;
                    if (!Cheat(parts)) return;
                    bool add = parts[2] == "add";
                    // like the player's: hunger here is how full they are
                    if (word == "health") p.Data.health = Mathf.Clamp(add ? p.Data.health + n : n, 1f, S.maxHealth);
                    else p.Data.fed = Mathf.Clamp(add ? p.Data.fed + n : n, 0f, 100f);
                    return;
            }
            GameEvents.Message(Loc.Get("person.usage"), MessageKind.Denied);
        }

        private static bool Cheat(string[] parts)
        {
            if (!GameSession.CheatsAllowed()) { GameEvents.Message(Loc.Get("cheat.denied"), MessageKind.Denied); return false; }
            GameManager.Instance?.RecordCheat(string.Join(" ", parts));
            return true;
        }
    }
}
