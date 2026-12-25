using System;
using System.Collections.Generic;
using LastEmber.AI;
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
        private const string SnapChannel = "animals", HitChannel = "ahit", ButcherChannel = "abutcher", BloodChannel = "ablood";

        private const int MaxArrows = 60; // numbers from the network are not trusted beyond this

        [Tooltip("A guest closer than this (m) to the host sees the host's animals.")]
        [SerializeField] private float shareDistance = 150f;
        [SerializeField] private float sendSeconds = 0.2f;
        [Tooltip("No word from the host this long (s): the guest's own animals come back.")]
        [SerializeField] private float staleSeconds = 2f;
        [SerializeField] private float followSpeed = 10f;

        [Serializable] private class Animal { public int id; public string kind; public Vector3 p; public float y, s, h; public bool dead; public int arrows; }
        [Serializable] private class Snapshot { public Vector3 host; public List<Animal> a = new List<Animal>(); }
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

        private void SendSnapshot()
        {
            sendTimer -= Time.unscaledDeltaTime;
            if (sendTimer > 0f) return;
            sendTimer = sendSeconds;
            var me = PlayerContext.Local;
            if (me == null || Spawner == null) return;
            var snap = new Snapshot { host = me.transform.position };
            hostAnimals.Clear();
            foreach (var list in new[] { Spawner.Hares, Spawner.Wolves, Spawner.Bears, Spawner.Cats, Spawner.Mammoths, Spawner.Reindeer })
                foreach (var b in list)
                {
                    if (b == null || !b.gameObject.activeSelf || b.Definition == null) continue;
                    int id = b.GetInstanceID();
                    hostAnimals[id] = b;
                    snap.a.Add(new Animal { id = id, kind = b.Definition.id, p = b.transform.position, y = b.transform.eulerAngles.y, s = b.CurrentSpeed, h = b.Health01, dead = b.IsDead, arrows = b.StuckArrows });
                }
            CoopNet.SendToGuests(SnapChannel, JsonUtility.ToJson(snap));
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
                if (a.dead && !s.dead)
                {
                    s.dead = true;
                    s.brain.Restore(new LastEmber.Core.AnimalSave { dead = true, position = a.p, yaw = a.y, diedAtHour = LastEmber.Core.GameClock.TotalHours, arrows = s.brain.StuckArrows });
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
