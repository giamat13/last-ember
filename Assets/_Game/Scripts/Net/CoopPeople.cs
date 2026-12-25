using System;
using System.Collections.Generic;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Player;
using UnityEngine;

namespace LastEmber.Net
{
    /// <summary>Online people (#70): the host's game runs them, guests see them and send their help and orders to the host.</summary>
    public class CoopPeople : MonoBehaviour
    {
        private const string SnapChannel = "people", ActChannel = "pact", SayChannel = "psay", BackChannel = "pback";
        private const int MaxStacks = 80;
        private const int MaxShown = 64; // numbers from the network are not trusted beyond this
        private const float ActRange = 8f;

        [SerializeField] private float sendSeconds = 0.2f;
        [Tooltip("The looks are long, so they go only once in this many sends.")]
        [SerializeField] private int lookEvery = 20;
        [SerializeField] private float followSpeed = 10f;

        [Serializable] private class Person { public PersonSave p; public bool lying, crouched, dead, look; }
        [Serializable] private class Snapshot { public List<Person> a = new List<Person>(); }
        [Serializable] private class Deed { public string id; public int act; public float value; public string text; }
        [Serializable] private class Words { public string key; public string[] args; }

        private static CoopPeople instance;
        private readonly Dictionary<string, PersonBrain> shown = new Dictionary<string, PersonBrain>();
        private float timer;
        private int sends;
        private readonly Dictionary<string, int> versions = new Dictionary<string, int>(); // host: what the guests were last told
        private bool sentSome;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            PersonBrain.ActRemote = (id, act, value, words) =>
            {
                if (CoopNet.IsGuest) CoopNet.SendToHost(ActChannel, JsonUtility.ToJson(new Deed { id = id, act = (int)act, value = value, text = words }));
            };
            Tribe.Said = (key, args) =>
            {
                if (CoopNet.IsHost) CoopNet.SendToGuests(SayChannel, JsonUtility.ToJson(new Words { key = key, args = args }));
            };
            CoopNet.Listen(SnapChannel, OnSnapshot);
            CoopNet.Listen(ActChannel, OnAct);
            CoopNet.Listen(SayChannel, OnSay);
            CoopNet.Listen(BackChannel, OnBack);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance != null) return;
            var go = new GameObject("CoopPeople");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<CoopPeople>();
        }

        private void Update()
        {
            if (CoopNet.IsHost) { SendSnapshot(); return; }
            if (shown.Count == 0) return;
            if (!CoopNet.IsGuest) { Keep(new HashSet<string>()); return; }
            float k = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            foreach (var b in shown.Values)
                if (b != null) b.transform.SetPositionAndRotation(Vector3.Lerp(b.transform.position, b.Data.position, k),
                    Quaternion.Slerp(b.transform.rotation, Quaternion.Euler(0f, b.Data.yaw, 0f), k));
        }

        private void SendSnapshot()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = sendSeconds;
            var snap = new Snapshot();
            bool look = sends++ % Mathf.Max(1, lookEvery) == 0;
            foreach (var b in PersonBrain.All)
            {
                if (b.IsProxy) continue;
                var p = b.Capture();
                bool full = look || !versions.TryGetValue(p.id, out int told) || told != b.Version;
                versions[p.id] = b.Version;
                if (!full) { p.look = null; p.bag = null; p.skills = null; p.recipes = null; p.foods = null; }
                snap.a.Add(new Person { p = p, look = full, lying = b.Lying, crouched = b.Crouched, dead = b.IsDead });
            }
            if (snap.a.Count == 0 && !sentSome) return;
            sentSome = snap.a.Count > 0; // one empty list takes the last person away
            CoopNet.SendToGuests(SnapChannel, JsonUtility.ToJson(snap));
        }

        private static void OnSnapshot(ulong from, string text)
        {
            if (instance == null || CoopNet.IsHost || from != CoopNet.HostId || PlayerContext.Local == null) return;
            Snapshot snap;
            try { snap = JsonUtility.FromJson<Snapshot>(text); } catch (ArgumentException) { return; }
            if (snap?.a == null || snap.a.Count > MaxShown) return;
            var seen = new HashSet<string>();
            foreach (var a in snap.a)
            {
                var p = a?.p;
                if (p == null || string.IsNullOrEmpty(p.id) || !float.IsFinite(p.position.x) || !float.IsFinite(p.position.y) || !float.IsFinite(p.position.z) || !float.IsFinite(p.yaw)) continue;
                seen.Add(p.id);
                if (!instance.shown.TryGetValue(p.id, out var b) || b == null)
                {
                    if (!a.look || p.look == null) continue; // shown once their look arrives
                    instance.shown[p.id] = b = PersonBrain.Create(p, p.position, true);
                }
                b.ShowState(p, a.look, a.lying, a.crouched, a.dead);
            }
            instance.Keep(seen);
        }

        private void Keep(HashSet<string> seen)
        {
            var gone = new List<string>();
            foreach (var pair in shown) if (!seen.Contains(pair.Key)) gone.Add(pair.Key);
            foreach (string id in gone)
            {
                if (shown[id] != null) Destroy(shown[id].gameObject);
                shown.Remove(id);
            }
        }

        private static void OnAct(ulong from, string text)
        {
            if (!CoopNet.IsHost) return;
            Deed d;
            try { d = JsonUtility.FromJson<Deed>(text); } catch (ArgumentException) { return; }
            var who = CoopAvatar.Of(from);
            if (d == null || who == null || !float.IsFinite(d.value) || !Enum.IsDefined(typeof(PersonBrain.Act), d.act)) return;
            var b = PersonBrain.All.Find(x => !x.IsProxy && x.Data.id == d.id);
            bool near = b != null && (b.transform.position - who.transform.position).sqrMagnitude < ActRange * ActRange;
            if ((PersonBrain.Act)d.act == PersonBrain.Act.Trade)
            {
                PersonBrain.Deal deal;
                try { deal = JsonUtility.FromJson<PersonBrain.Deal>(d.text ?? ""); } catch (ArgumentException) { return; }
                if (deal == null || deal.give.Count > MaxStacks || deal.take.Count > MaxStacks) return;
                // their things have left their bag already: when it cannot be, they go back
                var back = near ? b.Do(PersonBrain.Act.Trade, d.value, who.transform, 0f, d.text)
                    : new PersonBrain.Deal { take = deal.give, message = "msg.person.trade.gone" };
                CoopNet.Send(BackChannel, JsonUtility.ToJson(back), from);
            }
            else if (near) b.Do((PersonBrain.Act)d.act, d.value, who.transform, 0f, d.text);
        }

        private static void OnBack(ulong from, string text)
        {
            if (CoopNet.IsHost || from != CoopNet.HostId) return;
            try { PersonBrain.Receive(JsonUtility.FromJson<PersonBrain.Deal>(text)); } catch (ArgumentException) { }
        }

        private static void OnSay(ulong from, string text)
        {
            if (CoopNet.IsHost || from != CoopNet.HostId) return;
            Words w;
            try { w = JsonUtility.FromJson<Words>(text); } catch (ArgumentException) { return; }
            if (w?.key == null || !w.key.StartsWith("msg.person.")) return;
            try { Tribe.Show(w.key, w.args ?? Array.Empty<string>()); } catch (FormatException) { }
        }
    }
}
