using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Net;
using LastEmber.UI;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>
    /// Replay recording (BETA, off unless turned on in Settings): everything that happens around the player, kept for
    /// a video editor that does not exist yet. Nothing in the game reads these files. Format: docs/REPLAY.md.
    /// </summary>
    public class ReplayRecorder : MonoBehaviour
    {
        private const string PrefKey = "le.replay";
        private const int FormatVersion = 1;
        private const float FrameSeconds = 0.1f;
        private const float SelfSeconds = 1f;  // inventory and vitals; a bag change is written at once
        private const float KeySeconds = 30f;  // the whole world; events carry the changes in between
        private const float SceneSeconds = 1f; // how often birds and fish are looked up
        private const float AnimalRadius = 200f; // further than this is in no shot

        [Serializable] private class Header { public string type = "header", format = "lastember-replay", game, world, startedUtc; public int version, seed; public float frameSeconds; }
        [Serializable] private class Me { public Vector3 p, rot, cam, look; public bool crouch, lit, asleep; public string held, screen; }
        [Serializable] private class Actor { public int id; public string kind, held, neck; public Vector3 p, rot; public float speed, hp; public int arrows; public bool dead, burning, crouch, lit, covered, asleep; }
        [Serializable] private class Sky { public float rain, snowfall, snowDepth, blizzard, storm, flood, overcast, fog, wind; }
        [Serializable] private class Frame { public string type = "frame"; public float t; public double hours; public Me me = new Me(); public Sky sky = new Sky(); public List<Actor> animals = new List<Actor>(), players = new List<Actor>(), thrown = new List<Actor>(), birds = new List<Actor>(), fish = new List<Actor>(); }
        [Serializable] private class Friend { public string type = "player", name, look; public int id; public float t; }
        [Serializable] private class Info { public string id; public Vector3 p, to; public float value; public int n; public bool flag; }

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(PrefKey, 0) == 1;
            set { PlayerPrefs.SetInt(PrefKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static string Folder => Path.Combine(Application.persistentDataPath, "Replays");

        private readonly Frame frame = new Frame();
        private StreamWriter file;
        private UIRoot ui;
        private Bird[] birds = new Bird[0];
        private Fish[] fish = new Fish[0];
        private float wait, time, nextKey, nextSelf, nextScene;
        private string lastSelf;
        private bool failed;

        private void OnEnable()
        {
            GameEvents.OnInventoryChanged += OnBag;
            GameEvents.OnArmSwung += OnSwing;
            GameEvents.OnOtherSwung += OnOtherSwing;
            GameEvents.OnCallMade += OnCall;
            GameEvents.OnCallHeard += OnHeard;
            GameEvents.OnItemGained += OnGained;
            GameEvents.OnItemCrafted += OnCrafted;
            GameEvents.OnFireLit += OnFire;
            GameEvents.OnPlayerAte += OnAte;
            GameEvents.OnPlayerDrank += OnDrank;
            GameEvents.OnPlayerDamaged += OnDamaged;
            GameEvents.OnPlayerDied += OnDied;
            GameEvents.OnPlayerRespawned += OnRespawned;
            GameEvents.OnDamageDealt += OnDealt;
            GameEvents.OnAnimalKilled += OnKill;
            GameEvents.OnMessage += OnText;
            GameEvents.OnNoise += OnNoise;
            GameEvents.OnCue += OnCue;
            GameEvents.OnTrailLaid += OnTrail;
            GameEvents.OnStructureBuilt += OnBuilt;
            GameEvents.OnRemoteStructureBuilt += OnBuilt;
            GameEvents.OnStructureChanged += OnStructure;
            GameEvents.OnStructureRemoved += OnRemoved;
            GameEvents.OnItemDropped += OnDropped;
            GameEvents.OnItemTaken += OnTaken;
            GameEvents.OnBagChanged += OnDroppedBag;
            GameEvents.OnWorldChanged += OnWorld;
            GameEvents.OnRemoteWorldChanged += OnWorld;
            AnimalBrain.BloodLaid += OnBlood;
        }

        private void OnDisable()
        {
            GameEvents.OnInventoryChanged -= OnBag;
            GameEvents.OnArmSwung -= OnSwing;
            GameEvents.OnOtherSwung -= OnOtherSwing;
            GameEvents.OnCallMade -= OnCall;
            GameEvents.OnCallHeard -= OnHeard;
            GameEvents.OnItemGained -= OnGained;
            GameEvents.OnItemCrafted -= OnCrafted;
            GameEvents.OnFireLit -= OnFire;
            GameEvents.OnPlayerAte -= OnAte;
            GameEvents.OnPlayerDrank -= OnDrank;
            GameEvents.OnPlayerDamaged -= OnDamaged;
            GameEvents.OnPlayerDied -= OnDied;
            GameEvents.OnPlayerRespawned -= OnRespawned;
            GameEvents.OnDamageDealt -= OnDealt;
            GameEvents.OnAnimalKilled -= OnKill;
            GameEvents.OnMessage -= OnText;
            GameEvents.OnNoise -= OnNoise;
            GameEvents.OnCue -= OnCue;
            GameEvents.OnTrailLaid -= OnTrail;
            GameEvents.OnStructureBuilt -= OnBuilt;
            GameEvents.OnRemoteStructureBuilt -= OnBuilt;
            GameEvents.OnStructureChanged -= OnStructure;
            GameEvents.OnStructureRemoved -= OnRemoved;
            GameEvents.OnItemDropped -= OnDropped;
            GameEvents.OnItemTaken -= OnTaken;
            GameEvents.OnBagChanged -= OnDroppedBag;
            GameEvents.OnWorldChanged -= OnWorld;
            GameEvents.OnRemoteWorldChanged -= OnWorld;
            AnimalBrain.BloodLaid -= OnBlood;
            Stop();
        }

        private void LateUpdate()
        {
            if (file != null) time += Time.deltaTime;
            wait += Time.deltaTime;
            if (wait < FrameSeconds) return;
            wait %= FrameSeconds;

            if (!Enabled) { Stop(); return; }
            var player = PlayerContext.Local;
            if (failed || player == null || SaveService.Pending != null) return;
            Guard(() =>
            {
                if (file == null) Begin();
                if (time >= nextScene) { nextScene = time + SceneSeconds; FindScene(); }
                if (time >= nextKey) { nextKey = time + KeySeconds; WriteKey(); }
                if (time >= nextSelf) { nextSelf = time + SelfSeconds; WriteSelf(player); }
                WriteFrame(player);
            });
        }

        /// <summary>A full disk or a locked file ends the recording, never the game.</summary>
        private void Guard(Action write)
        {
            try { write(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Replay recording stopped: " + e.Message);
                failed = true;
                Stop();
                GameEvents.Message(Loc.Get("replay.failed"));
            }
        }

        private void Begin()
        {
            Directory.CreateDirectory(Folder);
            var path = Path.Combine(Folder, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + ".jsonl.gz");
            // shortcut: no size limit or clean-up of old replays (tens of MB an hour); add one when the editor lists them
            file = new StreamWriter(new GZipStream(File.Create(path), System.IO.Compression.CompressionLevel.Fastest), new UTF8Encoding(false)) { NewLine = "\n" };
            time = nextKey = nextSelf = nextScene = 0f;
            lastSelf = null;
            ui = FindFirstObjectByType<UIRoot>();
            Write(new Header { game = Application.version, world = WorldLibrary.ActiveWorldName, startedUtc = DateTime.UtcNow.ToString("o"), version = FormatVersion, seed = GameSession.Seed, frameSeconds = FrameSeconds });
            GameEvents.Message(Loc.Get("replay.started"));
        }

        private void Stop()
        {
            if (file == null) return;
            var closing = file;
            file = null;
            try { closing.Dispose(); }
            catch (IOException e) { Debug.LogWarning("Replay file not closed cleanly: " + e.Message); }
        }

        private void Write(object line) => file.WriteLine(JsonUtility.ToJson(line));

        private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>One line with a ready JSON object in it: <c>{"type":..,"name":..,"t":..,"data":{..}}</c>.</summary>
        public static string Line(string type, string name, float t, string json) =>
            "{\"type\":\"" + type + "\",\"name\":\"" + name + "\",\"t\":" + Number(t) + ",\"data\":" + json.Replace("\r", "").Replace("\n", "") + "}";

        /// <summary>The whole world as a save the game can read, on one line.</summary>
        public static string KeyLine(float t, SaveData data) => Line("key", "world", t, SaveStore.ToText(data));

        private void WriteKey()
        {
            foreach (var a in CoopAvatar.All)
                if (a != null && a.IsSpawned && !a.IsOwner)
                    Write(new Friend { t = time, id = a.GetInstanceID(), name = a.PlayerName, look = a.LookJson });
            file.WriteLine(KeyLine(time, SaveService.Capture()));
        }

        // Inventory, vitals, what is worn, recipes, skills: the player part of a save, written when it changed.
        private void WriteSelf(PlayerContext player)
        {
            var data = new SaveData();
            player.Capture(data);
            data.player.position = Vector3.zero; // where they are is in the frames
            data.player.yaw = data.player.pitch = 0f;
            var json = JsonUtility.ToJson(data.player);
            if (json == lastSelf) return;
            lastSelf = json;
            file.WriteLine(Line("self", "player", time, json));
        }

        private void FindScene()
        {
            birds = FindObjectsByType<Bird>(FindObjectsSortMode.None);
            fish = FindObjectsByType<Fish>(FindObjectsSortMode.None);
        }

        private static Actor At(Component c, string kind = "") =>
            new Actor { id = c.GetInstanceID(), kind = kind, p = c.transform.position, rot = c.transform.eulerAngles };

        private void WriteFrame(PlayerContext player)
        {
            var body = player.transform;
            var view = player.Camera.transform;
            var stack = player.Equipment.HeldStack;
            frame.t = time;
            frame.hours = GameClock.TotalHours;
            var me = frame.me;
            me.p = body.position;
            me.rot = body.eulerAngles;
            me.cam = view.position;
            me.look = view.eulerAngles;
            me.crouch = player.Motor.IsCrouching;
            me.asleep = player.Asleep;
            me.held = stack?.item.id ?? "";
            me.lit = stack != null && stack.lit && !stack.item.smoulders;
            me.screen = ui != null ? ui.OpenScreen : "";

            var sky = frame.sky;
            sky.rain = Weather.Rain;
            sky.snowfall = Weather.Snowfall;
            sky.snowDepth = Weather.SnowDepth;
            sky.blizzard = Weather.Blizzard;
            sky.storm = Weather.Storm;
            sky.flood = Weather.Flood;
            sky.overcast = Weather.Overcast;
            sky.fog = Weather.VisibleFog;
            sky.wind = Weather.ExtraWind;

            frame.animals.Clear();
            foreach (var a in AnimalBrain.All)
            {
                if (a == null || a.Definition == null || !a.gameObject.activeInHierarchy || (a.transform.position - body.position).sqrMagnitude > AnimalRadius * AnimalRadius) continue;
                var actor = At(a, a.Definition.id);
                actor.speed = a.CurrentSpeed;
                actor.hp = a.Health01;
                actor.arrows = a.StuckArrows;
                actor.dead = a.IsDead;
                actor.burning = a.IsBurning;
                frame.animals.Add(actor);
            }
            frame.players.Clear();
            foreach (var a in CoopAvatar.All)
            {
                if (a == null || !a.IsSpawned || a.IsOwner) continue;
                var actor = At(a);
                actor.held = a.HeldId;
                actor.neck = a.NeckId;
                actor.lit = a.HeldLit;
                actor.crouch = a.Crouching;
                actor.covered = a.Covered;
                actor.asleep = a.Sleeping;
                actor.burning = a.Burning;
                actor.dead = a.Down;
                frame.players.Add(actor);
            }
            frame.thrown.Clear();
            foreach (var a in ThrownProjectile.InFlight) frame.thrown.Add(At(a, a.Stack?.item.id ?? ""));
            frame.birds.Clear();
            foreach (var a in birds) if (a != null && a.gameObject.activeInHierarchy) frame.birds.Add(At(a, a.name));
            frame.fish.Clear();
            foreach (var a in fish) if (a != null && a.gameObject.activeInHierarchy) frame.fish.Add(At(a, a.name));
            Write(frame);
        }

        private void Event(string name, string json)
        {
            if (file != null) Guard(() => file.WriteLine(Line("event", name, time, json)));
        }

        private void Event(string name, Info info = null) => Event(name, JsonUtility.ToJson(info ?? new Info()));

        private void OnBag() => nextSelf = 0f;
        private void OnSwing(bool thrust, float seconds) => Event("swing", new Info { flag = thrust, value = seconds });
        private void OnOtherSwing(int id, bool thrust, float seconds) => Event("swing", new Info { n = id, flag = thrust, value = seconds });
        private void OnCall(int kind) => Event("call", new Info { n = kind });
        private void OnHeard(Vector3 from, int kind) => Event("heard", new Info { p = from, n = kind });
        private void OnGained(string item, int count) => Event("gained", new Info { id = item, n = count });
        private void OnCrafted(string item) => Event("crafted", new Info { id = item });
        private void OnFire(Vector3 at) => Event("fire", new Info { p = at });
        private void OnAte() => Event("ate");
        private void OnDrank() => Event("drank");
        private void OnDamaged(float amount, DamageType kind) => Event("damaged", new Info { id = kind.ToString(), value = amount });
        private void OnDied() => Event("died");
        private void OnRespawned() => Event("respawned");
        private void OnDealt(float amount) => Event("dealt", new Info { value = amount });
        private void OnKill(string animal) => Event("killed", new Info { id = animal });
        private void OnText(string text, MessageKind kind) => Event("message", new Info { id = text, n = (int)kind });
        private void OnNoise(Vector3 at, float radius) => Event("noise", new Info { p = at, value = radius });
        private void OnCue(CueType cue) => Event("cue", new Info { id = cue.ToString() });
        private void OnTrail(Vector3 from, Vector3 to, TrackKind kind) => Event("track", new Info { p = from, to = to, id = kind.ToString() });
        private void OnBlood(Vector3 at, float size) => Event("blood", new Info { p = at, value = size });
        private void OnBuilt(StructureSave built) => Event("built", JsonUtility.ToJson(built));
        private void OnStructure(StructureSave changed) => Event("structure", JsonUtility.ToJson(changed));
        private void OnRemoved(string recipe, Vector3 at) => Event("removed", new Info { id = recipe, p = at });
        private void OnDropped(DroppedItemSave item) => Event("dropped", JsonUtility.ToJson(item));
        private void OnTaken(string id, int left) => Event("taken", new Info { id = id, n = left });
        private void OnDroppedBag(BagSave bag) => Event("bag", JsonUtility.ToJson(bag));
        private void OnWorld(WorldChange change) => Event("world", JsonUtility.ToJson(change));
    }
}
