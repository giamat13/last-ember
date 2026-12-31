using System;
using System.Collections.Generic;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.World;
using UnityEngine;

namespace LastEmber.Net
{
    /// <summary>
    /// Online animals. The host's game runs them; a guest near the host sees the host's animals (and none of its own),
    /// and its hits and butchering go to the host. Animals go for whichever player is nearest.
    /// A guest far from the host keeps its own animals, which only that guest sees.
    /// </summary>
    public class CoopAnimals : MonoBehaviour
    {
        private const string SnapChannel = "animals", HitChannel = "ahit", ButcherChannel = "abutcher", BloodChannel = "ablood", WolfChannel = "awolf", WolfSaysChannel = "awolfsay";

        private const int MaxArrows = 60; // numbers from the network are not trusted beyond this

        [Tooltip("A guest closer than this (m) to the host sees the host's animals.")]
        [SerializeField] private float shareDistance = 150f;
        [SerializeField] private float sendSeconds = 0.2f;
        [Tooltip("No word from the host this long (s): the guest's own animals come back.")]
        [SerializeField] private float staleSeconds = 2f;
        [SerializeField] private float followSpeed = 10f;

        [Serializable] private class Animal { public int id; public string kind; public Vector3 p; public float y, s, h; public bool dead; public int arrows; }
        [Serializable] private class Wolf { public int id; public AnimalSave s; public float breath; public string name; public ulong owner, first; public List<ulong> trusts = new List<ulong>(), heeds = new List<ulong>(); public bool spared; }
        [Serializable] private class Snapshot { public Vector3 host; public List<Animal> a = new List<Animal>(); public List<Wolf> w = new List<Wolf>(); }
        [Serializable] private class WolfDeed { public int id, act, animal; public float value; public ulong player; public bool atPlayer; public Vector3 at, way; }
        [Serializable] private class WolfWords { public string key; public int kind; public string[] args; public Vector3 at; }
        [Serializable] private class Hit { public int id; public float damage; public bool fire, arrow; public Vector3 point, dir; }

        [Serializable] private class Blood { public Vector3 p; public float s; }

        private sealed class Shown { public AnimalBrain brain; public Vector3 pos; public float yaw; public bool dead; }

        private static CoopAnimals instance;
        private readonly Dictionary<int, AnimalBrain> hostAnimals = new Dictionary<int, AnimalBrain>();
        private readonly Dictionary<int, Shown> shown = new Dictionary<int, Shown>();
        private AnimalSpawner spawner;
        private float sendTimer, lastSnapshot = -100f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            AnimalBrain.OtherPlayers = () => CoopNet.IsHost || PersonBrain.All.Count > 0 ? Others() : Array.Empty<Transform>();
            AnimalBrain.HurtOther = (target, damage, shake, attacker) =>
            {
                if (target != null && target.TryGetComponent<CoopCombat>(out var combat)) combat.AnimalHit(damage, shake, attacker);
                else if (target != null && target.TryGetComponent<PersonBrain>(out var person)) person.TakeHit(new HitInfo { Damage = damage, Point = target.position });
            };
            AnimalBrain.HitRemote = SendHit;
            CompanionBrain.ActRemote = SendWolf;
            CompanionBrain.SaidRemote = (id, key, kind, args, at) =>
            {
                ulong to = CoopNet.IsHost ? WolfMaster.ClientOf(id) : ulong.MaxValue;
                if (to != ulong.MaxValue) CoopNet.Send(WolfSaysChannel, JsonUtility.ToJson(new WolfWords { key = key, kind = (int)kind, args = args, at = at }), to);
            };
            CoopNet.Listen(WolfChannel, OnWolf);
            CoopNet.Listen(WolfSaysChannel, OnWolfSays);
            CoopNet.Listen(SnapChannel, OnSnapshot);
            CoopNet.Listen(HitChannel, OnHit);
            CoopNet.Listen(ButcherChannel, OnButcher);
            CoopNet.Listen(BloodChannel, OnBlood);
            AnimalBrain.BloodLaid = (at, size) =>
            {
                if (CoopNet.IsHost) CoopNet.SendToGuests(BloodChannel, JsonUtility.ToJson(new Blood { p = at, s = size }));
            };
        }

        /// <summary>Besides the local player: the guests (on the host) and the people of the tribe.</summary>
        private static IEnumerable<Transform> Others()
        {
            if (CoopNet.IsHost) foreach (var t in CoopAvatar.OthersAlive()) yield return t;
            foreach (var t in PersonBrain.Targets()) yield return t;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance != null) return;
            var go = new GameObject("CoopAnimals");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<CoopAnimals>();
        }

        private AnimalSpawner Spawner => spawner != null ? spawner : spawner = FindFirstObjectByType<AnimalSpawner>();

        private void Update()
        {
            if (CoopNet.IsHost) { SendSnapshot(); return; }
            bool fresh = CoopNet.IsGuest && Time.unscaledTime - lastSnapshot < staleSeconds;
            if (!fresh && AnimalSpawner.ShowingHostAnimals) StopShowing();
            foreach (var s in shown.Values)
            {
                if (s.brain == null || s.dead) continue;
                var t = s.brain.transform;
                float k = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
                t.SetPositionAndRotation(Vector3.Lerp(t.position, s.pos, k),
                    Quaternion.Slerp(t.rotation, Quaternion.Euler(0f, s.yaw, 0f), k));
            }
        }

        private void LateUpdate()
        {
            foreach (var s in shown.Values) if (s.brain is CompanionBrain wolf) wolf.PoseSitting();
        }

        private void SendSnapshot()
        {
            sendTimer -= Time.unscaledDeltaTime;
            if (sendTimer > 0f) return;
            sendTimer = sendSeconds;
            var me = PlayerContext.Local;
            if (me == null || Spawner == null) return;
            var snap = new Snapshot { host = me.transform.position };
            hostAnimals.Clear();
            foreach (var list in new[] { Spawner.Hares, Spawner.Wolves, Spawner.Bears, Spawner.Cats, Spawner.Mammoths, Spawner.Reindeer, Spawner.Rhinos, Spawner.Pups })
                foreach (var b in list)
                {
                    if (b == null || !b.gameObject.activeSelf || b.Definition == null) continue;
                    int id = b.GetInstanceID();
                    hostAnimals[id] = b;
                    snap.a.Add(new Animal { id = id, kind = b.Definition.id, p = b.transform.position, y = b.transform.eulerAngles.y, s = b.CurrentSpeed, h = b.Health01, dead = b.IsDead, arrows = b.StuckArrows });
                    if (b is CompanionBrain c) snap.w.Add(Tell(id, c));
                }
            CoopNet.SendToGuests(SnapChannel, JsonUtility.ToJson(snap));
        }

        /// <summary>What the guests need to know of a wolf; who is who only as connections, never as player ids.</summary>
        private static Wolf Tell(int id, CompanionBrain c)
        {
            var s = c.Capture("");
            s.mode1 = (int)c.CurrentMode + 1;
            var w = new Wolf { id = id, s = s, breath = c.Stamina, name = c.Tamed ? WolfMaster.NameOf(c.Owner) : "", owner = WolfMaster.ClientOf(c.Owner),
                first = c.Given ? WolfMaster.ClientOf(c.FirstOwner) : ulong.MaxValue, spared = !c.Tamed || !CoopPermissions.Pvp || WolfMaster.IsPerson(c.Owner) };
            if (WolfMaster.IsPerson(c.Owner)) w.owner = ulong.MaxValue; else s.owner = "";
            s.firstOwner = s.goesWith = "";
            s.fedBy = null;
            foreach (var one in c.TameTo)
            {
                ulong client = WolfMaster.IsPerson(one) ? ulong.MaxValue : WolfMaster.ClientOf(one);
                if (client == ulong.MaxValue) continue;
                w.trusts.Add(client);
                if (c.Obeys(one)) w.heeds.Add(client);
            }
            return w;
        }

        private static void OnSnapshot(ulong from, string text)
        {
            if (instance == null || CoopNet.IsHost || from != CoopNet.HostId) return;
            Snapshot snap;
            try { snap = JsonUtility.FromJson<Snapshot>(text); } catch (ArgumentException) { return; }
            if (snap?.a != null) instance.Show(snap);
        }

        private void Show(Snapshot snap)
        {
            var me = PlayerContext.Local;
            if (me == null || Spawner == null) return;
            if ((me.transform.position - snap.host).sqrMagnitude > shareDistance * shareDistance)
            {
                if (AnimalSpawner.ShowingHostAnimals) StopShowing();
                return;
            }
            lastSnapshot = Time.unscaledTime;
            AnimalSpawner.ShowingHostAnimals = true;
            var seen = new HashSet<int>();
            foreach (var a in snap.a)
            {
                if (!float.IsFinite(a.p.x) || !float.IsFinite(a.p.y) || !float.IsFinite(a.p.z)) continue;
                seen.Add(a.id);
                if (!shown.TryGetValue(a.id, out var s) || s.brain == null)
                {
                    var prefab = Spawner.PrefabFor(a.kind);
                    if (prefab == null) continue;
                    var b = Instantiate(prefab, a.p, Quaternion.Euler(0f, a.y, 0f));
                    b.MakeProxy();
                    int id = a.id;
                    b.Despawned = _ => Butchered(id); // only a carcass is taken away here: by butchering it
                    shown[a.id] = s = new Shown { brain = b };
                }
                s.pos = a.p; s.yaw = a.y;
                s.brain.ProxySpeed = a.s;
                s.brain.ShowHealth(a.h);
                s.brain.StuckArrows = Mathf.Clamp(a.arrows, 0, MaxArrows);
                var wolf = s.brain as CompanionBrain;
                var w = wolf != null ? snap.w?.Find(x => x != null && x.id == a.id) : null;
                if (w?.s != null)
                    wolf.ShowState(w.s, w.breath, w.name, CoopNet.MyId, w.owner, w.first, w.trusts, w.heeds, w.spared);
                if (a.dead && !s.dead)
                {
                    s.dead = true;
                    var body = wolf != null ? wolf.Capture("") : new AnimalSave(); // a wolf keeps its age, so its size
                    body.dead = true; body.position = a.p; body.yaw = a.y; body.diedAtHour = GameClock.TotalHours; body.arrows = s.brain.StuckArrows;
                    s.brain.Restore(body);
                }
            }
            var gone = new List<int>();
            foreach (var pair in shown) if (!seen.Contains(pair.Key)) gone.Add(pair.Key);
            foreach (var id in gone) Remove(id);
        }

        private void Remove(int id)
        {
            if (shown.TryGetValue(id, out var s) && s.brain != null) Destroy(s.brain.gameObject);
            shown.Remove(id);
        }

        private void StopShowing()
        {
            foreach (var id in new List<int>(shown.Keys)) Remove(id);
            AnimalSpawner.ShowingHostAnimals = false;
        }

        private static int IdOf(AnimalBrain b)
        {
            if (instance == null) return 0;
            foreach (var pair in instance.shown) if (pair.Value.brain == b) return pair.Key;
            return 0;
        }

        private static void SendHit(AnimalBrain b, HitInfo hit)
        {
            int id = IdOf(b);
            if (id == 0 || !CoopNet.IsGuest) return;
            CoopNet.SendToHost(HitChannel, JsonUtility.ToJson(new Hit { id = id, damage = hit.Damage, fire = hit.Fire, arrow = hit.Arrow, point = hit.Point, dir = hit.Direction }));
        }

        private static string IdOf(ulong client) => CoopModeration.ClientIds.TryGetValue(client, out var id) ? id : null;

        /// <summary>Guest: what I do with a wolf, or tell mine to do, happens at the host.</summary>
        private static void SendWolf(CompanionBrain wolf, CompanionBrain.Act act, float value, Component target, Vector3 at, Vector3 way)
        {
            int id = IdOf(wolf);
            if (id == 0 || !CoopNet.IsGuest) return;
            var d = new WolfDeed { id = id, act = (int)act, value = value, at = at, way = way };
            if (target is AnimalBrain animal) d.animal = IdOf(animal);
            else if (target != null && target.TryGetComponent<CoopAvatar>(out var player)) { d.atPlayer = true; d.player = player.OwnerClientId; }
            CoopNet.SendToHost(WolfChannel, JsonUtility.ToJson(d));
        }

        private static void OnWolf(ulong from, string text)
        {
            if (instance == null || !CoopNet.IsHost) return;
            WolfDeed d;
            try { d = JsonUtility.FromJson<WolfDeed>(text); } catch (ArgumentException) { return; }
            var who = CoopAvatar.Of(from);
            if (d == null || who == null || !float.IsFinite(d.value) || !Finite(d.at) || !Finite(d.way) || !Enum.IsDefined(typeof(CompanionBrain.Act), d.act)) return;
            if (!instance.hostAnimals.TryGetValue(d.id, out var b) || !(b is CompanionBrain wolf)) return;
            var act = (CompanionBrain.Act)d.act;
            bool byHand = act == CompanionBrain.Act.Feed || act == CompanionBrain.Act.Stroke;
            if (byHand && (wolf.transform.position - who.transform.position).sqrMagnitude > HandRange * HandRange) return;
            if (act == CompanionBrain.Act.Throw && (d.at - who.transform.position).sqrMagnitude > HandRange * HandRange) return;
            Component target = null;
            if (d.atPlayer) { var other = CoopAvatar.Of(d.player); if (other != null && (CoopPermissions.Pvp || act == CompanionBrain.Act.Share)) target = other.transform; else return; }
            else if (d.animal != 0 && instance.hostAnimals.TryGetValue(d.animal, out var animal)) target = animal;
            wolf.Do(act, d.value, IdOf(from), target, d.at, d.way);
        }

        private const float HandRange = 6f;
        private static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        private static void OnWolfSays(ulong from, string text)
        {
            if (CoopNet.IsHost || from != CoopNet.HostId) return;
            WolfWords w;
            try { w = JsonUtility.FromJson<WolfWords>(text); } catch (ArgumentException) { return; }
            if (w?.key == null || !(w.key.StartsWith("msg.wolf.") || w.key.StartsWith("msg.pup.")) || !Enum.IsDefined(typeof(MessageKind), w.kind)) return;
            try { GameEvents.Message(w.args != null && w.args.Length > 0 ? Loc.Format(w.key, w.args) : Loc.Get(w.key), (MessageKind)w.kind); } catch (FormatException) { }
            if (w.key == "msg.pup.warn" && Finite(w.at)) GameEvents.Danger(w.at);
        }

        private static void Butchered(int id)
        {
            if (CoopNet.IsGuest) CoopNet.SendToHost(ButcherChannel, id.ToString());
            instance?.Remove(id);
        }

        private static void OnHit(ulong from, string text)
        {
            if (instance == null || !CoopNet.IsHost) return;
            Hit h;
            try { h = JsonUtility.FromJson<Hit>(text); } catch (ArgumentException) { return; }
            if (h == null || !float.IsFinite(h.damage) || !float.IsFinite(h.point.x) || !float.IsFinite(h.dir.x)) return;
            if (!instance.hostAnimals.TryGetValue(h.id, out var b) || b == null || b.IsDead) return;
            if (b is CompanionBrain wolf && !wolf.HurtBy(IdOf(from))) return;
            b.HitByGuest();
            b.TakeHit(new HitInfo { Damage = Mathf.Clamp(h.damage, 0f, 500f), Fire = h.fire, Arrow = h.arrow && b.StuckArrows < MaxArrows, Point = h.point, Direction = h.dir });
        }

        /// <summary>The host laid a drop of blood: lay the same one here, while the host's animals are shown.</summary>
        private static void OnBlood(ulong from, string text)
        {
            if (instance == null || CoopNet.IsHost || from != CoopNet.HostId || !AnimalSpawner.ShowingHostAnimals || BloodDrop.Default == null) return;
            Blood b;
            try { b = JsonUtility.FromJson<Blood>(text); } catch (ArgumentException) { return; }
            if (b == null || !float.IsFinite(b.p.x) || !float.IsFinite(b.p.y) || !float.IsFinite(b.p.z) || !float.IsFinite(b.s)) return;
            var ctx = PlayerContext.Local;
            BloodDrop.Place(BloodDrop.Default, b.p, ctx != null ? ctx.Skills.Model.Perception01 : 0f, Mathf.Clamp(b.s, 0.2f, 4f));
        }

        private static void OnButcher(ulong from, string text)
        {
            if (instance == null || !CoopNet.IsHost || !int.TryParse(text, out int id)) return;
            if (instance.hostAnimals.TryGetValue(id, out var b) && b != null && b.IsDead) b.Despawn();
        }
    }
}
