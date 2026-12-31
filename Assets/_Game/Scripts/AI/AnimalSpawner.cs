using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;

namespace LastEmber.AI
{
    /// <summary>
    /// Keeps a few hares in the valley and sends wolf packs at dusk or, when needed, in the morning. Animals appear far away and out of sight,
    /// and are recycled through a pool instead of destroyed.
    /// </summary>
    public class AnimalSpawner : MonoBehaviour, ISaveParticipant
    {
        [SerializeField] private AnimalBrain harePrefab;
        [SerializeField] private AnimalBrain wolfPrefab;
        [Tooltip("A lone brown bear now and then, away in winter (asleep in its den).")]
        [SerializeField] private AnimalBrain bearPrefab;
        [Tooltip("Chance per check (every checkInterval s) that a bear wanders in; higher in autumn, when the salmon run.")]
        [SerializeField] private float bearChance = 0.015f;
        [SerializeField] private float autumnBearChance = 0.04f;
        [Tooltip("A lone sabre-tooth cat now and then, any season. It stalks people.")]
        [SerializeField] private AnimalBrain smilodonPrefab;
        [Tooltip("Chance per check (every checkInterval s) that a sabre-tooth cat wanders in; higher at night.")]
        [SerializeField] private float smilodonChance = 0.01f;
        [SerializeField] private float nightSmilodonFactor = 2f;
        [Tooltip("In winter, a den cave this close (m) gets its sleeping bear (out of sight inside the hall).")]
        [SerializeField] private float denSpawnDistance = 70f;
        [Tooltip("A herd of woolly mammoths grazing the open steppe now and then.")]
        [SerializeField] private AnimalBrain mammothPrefab;
        [Tooltip("Chance per check that a herd wanders in where the land suits them; higher in autumn, when herds move south.")]
        [SerializeField] private float herdChance = 0.02f;
        [SerializeField] private float autumnHerdChance = 0.05f;
        [SerializeField] private int herdMin = 3;
        [SerializeField] private int herdMax = 6;
        [Tooltip("Woolly rhinoceros: lives only in hidden valleys (#87).")]
        [SerializeField] private AnimalBrain rhinoPrefab;
        [SerializeField] private int rhinosPerValley = 2;
        [Tooltip("Game days after one is killed before the valley has a new one.")]
        [SerializeField] private int rhinoReturnDays = 8;
        [Tooltip("A herd of reindeer grazing the forest edge, steppe and tundra (#202).")]
        [SerializeField] private AnimalBrain reindeerPrefab;
        [Tooltip("Chance per check that a reindeer herd wanders in; higher in autumn, when they migrate.")]
        [SerializeField] private float reindeerChance = 0.04f;
        [SerializeField] private float autumnReindeerChance = 0.08f;
        [Tooltip("Christmas (Dec 20-31): reindeer herds come this many times as often, with this many more animals.")]
        [SerializeField] private float christmasReindeerChanceFactor = 2f;
        [SerializeField] private int christmasReindeerExtra = 4;
        [Tooltip("Christmas morning: metres from the gift to the herd whose fresh trail passes the camp.")]
        [SerializeField] private Vector2 christmasHerdDistance = new Vector2(55f, 80f);
        [Tooltip("An orphaned wolf pup that can be tamed (#78).")]
        [SerializeField] private AnimalBrain pupPrefab;
        [Tooltip("Chance that killing a wolf leaves an orphan pup; sharp senses (Perception) add to it.")]
        [SerializeField] private float orphanChance = 0.35f;
        [SerializeField] private float orphanPerceptionBonus = 0.3f;
        [Header("Legendary animals (#79): one of each per world, at a home fixed by the seed, gone for good once killed")]
        [SerializeField] private AnimalBrain[] legendPrefabs = new AnimalBrain[0];
        [Tooltip("Distance (m) of a legend's home from the start point.")]
        [SerializeField] private Vector2 legendHomeDistance = new Vector2(700f, 1400f);
        [Tooltip("Within this distance (m) of its home it is out and about (out of sight first).")]
        [SerializeField] private float legendSpawnDistance = 90f;
        [Tooltip("From this far (m) you hear it now and then; sharp senses (Perception) add to it.")]
        [SerializeField] private float legendSignDistance = 450f;
        [SerializeField] private float legendSignPerceptionBonus = 0.5f;
        [Tooltip("Chance per check (every checkInterval s) that a far legend is heard.")]
        [SerializeField] private float legendCallChance = 0.03f;
        [Tooltip("A call is heard from no farther than this (m), in the direction of its home.")]
        [SerializeField] private float legendCallDistance = 140f;
        [SerializeField] private float haresPerArea = 3f; // expected hares in one area (before biome and perception)
        [SerializeField] private float areaSize = 128f;
        [SerializeField] private int hareRegrowDays = 4; // a killed hare of an area is replaced after this many days
        [SerializeField] private float perceptionAreaBonus = 0.5f;
        [SerializeField] private int wolfPackMin = 2;
        [SerializeField] private int wolfPackMax = 3;
        [SerializeField] private float minSpawnDistance = 55f;
        [SerializeField] private float maxSpawnDistance = 95f;
        [Tooltip("Real seconds after nightfall before the pack shows up.")]
        [SerializeField] private Vector2 packDelaySeconds = new Vector2(25f, 70f);
        [Tooltip("Latest game hour for a morning pack to appear, when no wolves are already nearby.")]
        [SerializeField] private float morningPackEndHour = 10f;
        [Tooltip("Animals farther than this (m) and out of sight are put away; the walkable area only reaches so far.")]
        [SerializeField] private float despawnDistance = 110f;
        [SerializeField] private float checkInterval = 2f;

        private readonly List<AnimalBrain> hares = new List<AnimalBrain>();
        private readonly List<AnimalBrain> wolves = new List<AnimalBrain>();
        private readonly List<AnimalBrain> bears = new List<AnimalBrain>();
        private readonly List<AnimalBrain> cats = new List<AnimalBrain>();
        // dens whose bear was killed, "cx,cz:year": empty until next winter (saved)
        private readonly HashSet<string> emptyDens = new HashSet<string>();
        private AnimalBrain denBear;
        private string denKey;
        private readonly List<AnimalBrain> mammoths = new List<AnimalBrain>();
        private readonly List<AnimalBrain> reindeer = new List<AnimalBrain>();
        private readonly List<AnimalBrain> rhinos = new List<AnimalBrain>();
        private int rhinoNextDay; // saved
        private readonly Dictionary<AnimalBrain, Stack<AnimalBrain>> pools = new Dictionary<AnimalBrain, Stack<AnimalBrain>>();
        private readonly Dictionary<AnimalBrain, AnimalBrain> prefabOf = new Dictionary<AnimalBrain, AnimalBrain>();
        [Tooltip("The bag item the wolf becomes when picked up.")]
        [SerializeField] private ItemDefinition pupItem;
        [Tooltip("Game hours it puts up with being carried; gentle hands (the Hands skill) make it longer.")]
        [SerializeField] private float carryHours = 2f;
        [SerializeField] private float carryHandsBonus = 0.5f;
        private AnimalSave carried;
        private AnimalSave lostPup;
        private bool carryWarned;
        private double noCarryUntil;
        private readonly List<AnimalBrain> pups = new List<AnimalBrain>(); // at most one, plus debug ones
        private readonly List<AnimalBrain> legends = new List<AnimalBrain>();
        private readonly List<Vector3Int> areaKills = new List<Vector3Int>(); // x, z = area, y = day of the kill (saved)
        private readonly HashSet<string> legendsSlain = new HashSet<string>(); // saved
        private readonly HashSet<string> legendsHeard = new HashSet<string>(); // first call told this session
        // Debug-spawned animals are deliberately exempt from the normal out-of-sight cleanup.
        private readonly HashSet<AnimalBrain> debugSpawned = new HashSet<AnimalBrain>();

        private float timer;
        private float packAt = -1f;
        private float morningPackAt = -1f;
        private bool packSentTonight;
        private bool morningPackSent;
        private static bool firstHowlDone;
        /// <summary>Saved animals waiting for the walkable ground around them to be built.</summary>
        private readonly List<AnimalSave> waiting = new List<AnimalSave>();
        private const string HareKind = "hare", WolfKind = "wolf", BearKind = "bear", MammothKind = "mammoth", ReindeerKind = "reindeer", PupKind = "wolf_pup", RhinoKind = "rhino", SmilodonKind = "smilodon";

        /// <summary>Online guest near the host: the host's animals are shown, none of our own.</summary>
        public static bool ShowingHostAnimals { get; set; }

        /// <summary>The prefab of an animal kind (its definition id), for showing another player's animals.</summary>
        public AnimalBrain PrefabFor(string id)
        {
            foreach (var p in Prefabs) if (p.Definition != null && p.Definition.id == id) return p;
            return null;
        }

        public IReadOnlyList<AnimalBrain> Hares => hares;
        public IReadOnlyList<AnimalBrain> Wolves => wolves;
        public IReadOnlyList<AnimalBrain> Pups => pups;
        public IReadOnlyList<AnimalBrain> Bears => bears;
        public IReadOnlyList<AnimalBrain> Cats => cats;
        public IReadOnlyList<AnimalBrain> Mammoths => mammoths;
        public IReadOnlyList<AnimalBrain> Reindeer => reindeer;
        public IReadOnlyList<AnimalBrain> Rhinos => rhinos;
        public IReadOnlyList<AnimalBrain> Legends => legends;

        public void Capture(SaveData data)
        {
            data.packSentTonight = packSentTonight;
            foreach (var h in hares) if (h != null && h.gameObject.activeSelf) data.animals.Add(h.Capture(HareKind));
            foreach (var w in wolves) if (w != null && w.gameObject.activeSelf) data.animals.Add(w.Capture(WolfKind));
            foreach (var w in bears) if (w != null && w.gameObject.activeSelf) data.animals.Add(w.Capture(BearKind));
            foreach (var c in cats) if (c != null && c.gameObject.activeSelf) data.animals.Add(c.Capture(SmilodonKind));
            foreach (var m in mammoths) if (m != null && m.gameObject.activeSelf) data.animals.Add(m.Capture(MammothKind));
            foreach (var r in reindeer) if (r != null && r.gameObject.activeSelf) data.animals.Add(r.Capture(ReindeerKind));
            foreach (var r in rhinos) if (r != null && r.gameObject.activeSelf) data.animals.Add(r.Capture(RhinoKind));
            data.rhinoNextDay = rhinoNextDay;
            foreach (var p in pups) if (p != null && p.gameObject.activeSelf) data.animals.Add(p.Capture(PupKind));
            foreach (var l in legends) if (l != null && l.gameObject.activeSelf) data.animals.Add(l.Capture(l.Definition.id));
            if (carried != null) data.animals.Add(carried);
            data.animals.AddRange(waiting);
            if (lostPup != null) data.lostPup.Add(lostPup);
            data.emptyDens.AddRange(emptyDens);
            data.legendsSlain.AddRange(legendsSlain);
            foreach (var k in areaKills) data.areaKills.Add(k.x + "," + k.z + "," + k.y);
        }

        public void Restore(SaveData data)
        {
            Clear();
            lostPup = data.lostPup != null && data.lostPup.Count > 0 ? data.lostPup[0] : null; // after Clear: it is this world's
            foreach (var s in Unique(data.animals))
                if (s.carried) carried = s;
                else waiting.Add(s);
            packSentTonight = data.packSentTonight;
            rhinoNextDay = data.rhinoNextDay;
            emptyDens.Clear();
            if (data.emptyDens != null) emptyDens.UnionWith(data.emptyDens);
            legendsSlain.Clear();
            if (data.legendsSlain != null) legendsSlain.UnionWith(data.legendsSlain);
            areaKills.Clear();
            if (data.areaKills != null)
                foreach (var t in data.areaKills)
                {
                    var f = t.Split(',');
                    if (f.Length == 3 && int.TryParse(f[0], out var x) && int.TryParse(f[1], out var z) && int.TryParse(f[2], out var d)) areaKills.Add(new Vector3Int(x, d, z));
                }
        }

        /// <summary>Saves from before 0.4.4.0 can hold one animal thousands of times (it was respawned while still listed): keep one.</summary>
        public static List<AnimalSave> Unique(List<AnimalSave> animals)
        {
            var seen = new HashSet<(string, double, Vector3, string, string)>();
            var one = new List<AnimalSave>();
            foreach (var s in animals)
            {
                // a wolf is known by its age and owners; anything else by where it stands
                bool wolf = s.kind == PupKind && s.birthHour > 0.0;
                if (seen.Add((s.kind, wolf ? s.birthHour : 0.0, wolf ? default : s.position, s.owner ?? "", s.firstOwner ?? ""))) one.Add(s);
            }
            return one;
        }

        private void SpawnWaiting()
        {
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                var s = waiting[i];
                var prefab = s.kind == HareKind ? harePrefab : s.kind == WolfKind ? wolfPrefab : s.kind == BearKind ? bearPrefab
                    : s.kind == SmilodonKind ? smilodonPrefab : s.kind == MammothKind ? mammothPrefab : s.kind == ReindeerKind ? reindeerPrefab
                    : s.kind == PupKind ? pupPrefab : s.kind == RhinoKind ? rhinoPrefab : LegendPrefab(s.kind);
                if (prefab == null) { waiting.RemoveAt(i); continue; }
                // a following wolf may have been saved mid-swim: it comes back at its owner's side
                if (s.kind == PupKind && !s.dead && !s.stay && !s.sit && s.fedDays > 0)
                {
                    var master = WolfMaster.Find(s.owner);
                    if (master != null) s.position = master.transform.position;
                }
                if (!NavMesh.SamplePosition(s.position, out var hit, 4f, NavMesh.AllAreas)) continue;
                var a = Spawn(prefab, hit.position);
                a.Restore(s);
                ListFor(prefab).Add(a);
                waiting.RemoveAt(i);
            }
        }

        private void OnEnable()
        {
            SaveService.Register(this);
            GameEvents.OnNightStarted += OnNight;
            GameEvents.OnDayStarted += OnDay;
            GameEvents.OnAnimalKilled += OnKill;
            GameEvents.OnChristmasMorning += ChristmasHerd;
            GameManager.BeforeRespawn += ClearWolves;
        }

        private void OnDisable()
        {
            SaveService.Unregister(this);
            GameEvents.OnNightStarted -= OnNight;
            GameEvents.OnDayStarted -= OnDay;
            GameEvents.OnAnimalKilled -= OnKill;
            GameEvents.OnChristmasMorning -= ChristmasHerd;
            GameManager.BeforeRespawn -= ClearWolves;
        }

        /// <summary>A slain wolf may leave a pup behind (#78), while you have none.</summary>
        /// <summary>Area (cell) of a world position.</summary>
        public static Vector2Int AreaOf(Vector3 p, float size) => new Vector2Int(Mathf.FloorToInt(p.x / size), Mathf.FloorToInt(p.z / size));

        /// <summary>How many hares an area holds: fixed by the world seed and the area, never by where you stand.</summary>
        public static int AreaHareCount(int seed, Vector2Int area, float expected)
        {
            var rng = new System.Random(unchecked(seed * 7919 + area.x * 104729 + area.y * 15485863 + 131));
            return Mathf.Max(0, Mathf.FloorToInt(expected + (float)rng.NextDouble()));
        }

        /// <summary>Kills of this area still waiting to regrow.</summary>
        public static int RecentKills(IReadOnlyList<Vector3Int> kills, Vector2Int area, int day, int regrowDays)
        {
            int n = 0;
            foreach (var k in kills) if (k.x == area.x && k.z == area.y && day - k.y < regrowDays) n++;
            return n;
        }

        // The hare you hit is the nearest one to you; its area loses one for a few days.
        private void RecordHareKill(Vector3 me)
        {
            AnimalBrain best = null;
            float bd = float.MaxValue;
            foreach (var h in hares)
            {
                if (h == null) continue;
                float d = (h.transform.position - me).sqrMagnitude;
                if (d < bd) { bd = d; best = h; }
            }
            if (best == null) return;
            var a = AreaOf(best.transform.position, areaSize);
            areaKills.RemoveAll(k => GameClock.Day - k.y >= hareRegrowDays);
            areaKills.Add(new Vector3Int(a.x, GameClock.Day, a.y));
        }

        /// <summary>Debug "area": hares here now, hares the world gave this area, kills still regrowing.</summary>
        public string DescribeArea()
        {
            var ctx = PlayerContext.Local;
            var noise = WorldStreamer.Instance != null ? WorldStreamer.Instance.Noise : null;
            if (ctx == null || noise == null) return "no world";
            var a = AreaOf(ctx.transform.position, areaSize);
            var mid = new Vector3((a.x + 0.5f) * areaSize, 0f, (a.y + 0.5f) * areaSize);
            float expected = haresPerArea * noise.Biomes.Get(noise.BiomeAt(mid.x, mid.z)).hares * (1f + perceptionAreaBonus * ctx.Skills.Model.Perception01);
            return "area " + a.x + "," + a.y + ": hares " + HaresInArea(a) + ", world gave " + AreaHareCount(noise.Seed, a, expected)
                + ", regrowing " + RecentKills(areaKills, a, GameClock.Day, hareRegrowDays);
        }

        private int HaresInArea(Vector2Int area)
        {
            int n = 0;
            foreach (var h in hares) if (!h.IsDead && AreaOf(h.transform.position, areaSize) == area) n++;
            foreach (var s in waiting) if (!s.dead && s.kind == HareKind && AreaOf(s.position, areaSize) == area) n++;
            return n;
        }

        /// <summary>Tops up one area of the ring around you that has fewer hares than the world gave it.</summary>
        private void FillAreas(PlayerContext ctx)
        {
            var noise = WorldStreamer.Instance != null ? WorldStreamer.Instance.Noise : null;
            if (noise == null || harePrefab == null) return;
            Vector3 me = ctx.transform.position;
            var c = AreaOf(me, areaSize);
            int r = Mathf.CeilToInt(maxSpawnDistance / areaSize);
            float bonus = 1f + perceptionAreaBonus * ctx.Skills.Model.Perception01;
            for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                {
                    var area = new Vector2Int(c.x + dx, c.y + dz);
                    var mid = new Vector3((area.x + 0.5f) * areaSize, 0f, (area.y + 0.5f) * areaSize);
                    float chance = noise.Biomes.Get(noise.BiomeAt(mid.x, mid.z)).hares;
                    int want = AreaHareCount(noise.Seed, area, haresPerArea * chance * bonus) - RecentKills(areaKills, area, GameClock.Day, hareRegrowDays);
                    if (HaresInArea(area) >= want || !TryFindSpawnPoint(ctx, out var p, b => 1f, area)) continue;
                    hares.Add(Spawn(harePrefab, p));
                    return; // one per check, like before
                }
        }

        private void OnKill(string id)
        {
            var ctx = PlayerContext.Local;
            if (id == HareKind && ctx != null && !ShowingHostAnimals) RecordHareKill(ctx.transform.position);
            if (id == RhinoKind && !ShowingHostAnimals) rhinoNextDay = GameClock.Day + rhinoReturnDays;
            if (id != WolfKind || pupPrefab == null || ctx == null || ShowingHostAnimals) return;
            // one at a time; a wolf that has gone to another owner does not count
            foreach (var p in pups) if (p is CompanionBrain c && c.gameObject.activeSelf && !c.Given && !c.Stray && !WolfMaster.IsPerson(c.Owner)) return;
            foreach (var s in waiting) if (s.kind == PupKind && !s.dead && !s.given && !s.stray && !WolfMaster.IsPerson(s.owner)) return;
            if (carried != null) return;
            if (Random.value >= orphanChance + orphanPerceptionBonus * ctx.Skills.Model.Perception01) return;
            Vector2 o = Random.insideUnitCircle.normalized * 8f;
            if (!NavMesh.SamplePosition(ctx.transform.position + new Vector3(o.x, 0f, o.y), out var hit, 5f, NavMesh.AllAreas)) return;
            pups.Add(Spawn(pupPrefab, hit.position));
            PlayerAudio.PlayNamedAt("squeak", hit.position, 1f, 40f);
            GameEvents.Message(Loc.Get("msg.pup.orphan"));
        }

        /// <summary>A stray pup turns up by a camp, for someone of the tribe to raise. One unfed stray at a time.</summary>
        public bool StrayPup(Vector3 camp, float range)
        {
            if (pupPrefab == null || ShowingHostAnimals) return false;
            foreach (var p in pups) if (p is CompanionBrain c && c.gameObject.activeSelf && c.Stray && c.Unfed) return false;
            Vector2 o = Random.insideUnitCircle.normalized * range;
            if (!NavMesh.SamplePosition(camp + new Vector3(o.x, 0f, o.y), out var hit, 5f, NavMesh.AllAreas)) return false;
            var pup = Spawn(pupPrefab, hit.position);
            ((CompanionBrain)pup).Stray = true;
            pups.Add(pup);
            PlayerAudio.PlayNamedAt("squeak", hit.position, 1f, 40f);
            return true;
        }

        public void PickUp(CompanionBrain pup, PlayerContext p)
        {
            if (pupItem == null || carried != null) return;
            if (!pup.IsDead && GameClock.TotalHours < noCarryUntil) { GameEvents.Message(Loc.Get("msg.pup.wontcome"), MessageKind.Denied); return; }
            if (p.Bag.Give(pupItem, 1) < 1) return; // the bag said why
            if (!pup.IsDead) pup.SetMode(pup.Calm ? CompanionBrain.Mode.FollowCalm : CompanionBrain.Mode.FollowDefend, false); // it comes out following you
            carried = pup.Capture(PupKind);
            carried.carried = true;
            carried.carriedAt = GameClock.TotalHours;
            carryWarned = false;
            pup.Despawn();
            pups.Remove(pup);
        }

        /// <summary>The "revive pup" cheat: the dead one (in the bag, lying or saved) gets up; if its body is gone, a tamed pup comes to you.</summary>
        public string RevivePup(PlayerContext p)
        {
            if (ShowingHostAnimals || pupPrefab == null) return "msg.pup.revive.no";
            if (carried != null)
            {
                if (!carried.dead) return "msg.pup.revive.alive";
                Heal(carried);
                carried.carriedAt = GameClock.TotalHours;
                return "msg.pup.revived";
            }
            AnimalSave save = null;
            var alive = false;
            for (int i = pups.Count - 1; i >= 0; i--)
            {
                var pup = pups[i];
                if (pup == null || !pup.gameObject.activeSelf) continue;
                if (!pup.IsDead) { alive |= ((CompanionBrain)pup).Follows || ((CompanionBrain)pup).Sits; continue; }
                save = pup.Capture(PupKind);
                pup.Despawn();
                pups.Remove(pup);
                break;
            }
            if (save == null)
            {
                int i = waiting.FindIndex(s => s.kind == PupKind && s.dead);
                if (i >= 0) { save = waiting[i]; waiting.RemoveAt(i); }
                else if (alive || waiting.Exists(s => s.kind == PupKind && s.fedDays > 0)) return "msg.pup.revive.alive";
                else if (lostPup != null) save = lostPup;
                else save = new AnimalSave { kind = PupKind, fedDays = 3, tamedDay = Mathf.Max(1, GameClock.Day), mode1 = 1, birthHour = GameClock.TotalHours };
            }
            Heal(save);
            lostPup = null;
            var at = p.transform.position + p.transform.forward * 1.5f;
            save.position = NavMesh.SamplePosition(at, out var hit, 6f, NavMesh.AllAreas) ? hit.position : p.transform.position;
            var a = Spawn(pupPrefab, save.position);
            a.Restore(save);
            pups.Add(a);
            return "msg.pup.revived";
        }

        private static void Heal(AnimalSave s)
        {
            s.dead = false;
            s.health = float.MaxValue; // Restore clamps it to full
            s.appetite = 0f;
            s.arrows = 0;
        }

        /// <summary>Back on its feet once the item leaves the bag (dropped, stored, lost) or it has had enough.</summary>
        private void TickCarried(PlayerContext ctx)
        {
            if (settingDown) return;
            if (pupItem == null) return;
            var bag = ctx.Bag.Inventory;
            int held = bag.Count(pupItem);
            if (carried == null)
            {
                if (held > 0) bag.Remove(pupItem, held); // a left-over item with no wolf behind it
                return;
            }
            if (held > 0)
            {
                if (carried.dead) return; // a dead one stays in the bag
                float hands = ctx.Skills.Model.Level01(Skill.Hands);
                double limit = carryHours * (1f + carryHandsBonus * hands);
                double has = GameClock.TotalHours - carried.carriedAt;
                if (!carryWarned && has > limit * 0.75) { carryWarned = true; GameEvents.Message(Loc.Get("msg.pup.restless"), MessageKind.Denied); }
                if (has <= limit) return;
                bag.Remove(pupItem, held);
                noCarryUntil = GameClock.TotalHours + 1.0;
                PlayerAudio.PlayNamedAt("growl", ctx.transform.position, 1f, 20f);
                GameEvents.Message(Loc.Get("msg.pup.jumps"), MessageKind.Denied);
            }
            foreach (var w in new List<WorldItem>(WorldItem.Dropped))
                if (w != null && w.item == pupItem) { GameEvents.ItemTaken(w.netId, 0); Destroy(w.gameObject); }
            StandUp(ctx); // in deep water: next frame
        }

        private bool settingDown;

        /// <summary>The carried one stands up beside you; null when there is no ground for it.</summary>
        private CompanionBrain StandUp(PlayerContext ctx)
        {
            if (!NavMesh.SamplePosition(ctx.transform.position + ctx.transform.forward, out var hit, 6f, NavMesh.AllAreas)) return null;
            var s = carried;
            carried = null;
            s.carried = false;
            s.position = hit.position;
            var a = Spawn(pupPrefab, hit.position);
            a.Restore(s);
            pups.Add(a);
            return a as CompanionBrain;
        }

        /// <summary>The living, tame wolf in your bag, if any.</summary>
        public bool CarriesTame => carried != null && !carried.dead && carried.tamedDay > 0;
        public bool IsCarried(ItemDefinition item) => item != null && item == pupItem;
        /// <summary>How a wolf looks in a bag or a swap window.</summary>
        public ItemDefinition WolfItem => pupItem;

        /// <summary>Out of the bag and onto its feet, to be handed to someone.</summary>
        public CompanionBrain PutDown(PlayerContext ctx)
        {
            if (carried == null) return null;
            settingDown = true;
            var wolf = StandUp(ctx);
            if (wolf != null) ctx.Bag.Inventory.Remove(pupItem, ctx.Bag.Inventory.Count(pupItem));
            settingDown = false;
            return wolf;
        }

        /// <summary>A person who had a wolf is gone. Dead: it goes back to the one who raised it. Left: it goes with them.</summary>
        public void OwnerGone(PersonBrain person, bool died)
        {
            string id = WolfMaster.IdOf(person);
            foreach (var a in pups.ToArray())
            {
                if (!(a is CompanionBrain c) || !c.gameObject.activeSelf || c.IsDead || c.Owner != id) continue;
                if (died) c.GiveTo(c.FirstOwner);
                else c.Despawn();
            }
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                var s = waiting[i];
                if (s.kind != PupKind || s.dead || s.owner != id) continue;
                if (died)
                {
                    s.owner = s.firstOwner; s.given = s.goesAlong = false;
                    s.fedBy = WolfBonds.From(s);
                    WolfBonds.Pass(s.fedBy, id, s.owner ?? WolfMaster.Runner);
                }
                else waiting.RemoveAt(i);
            }
        }

        private void ClearWolves()
        {
            foreach (var w in wolves) if (w != null && w.gameObject.activeSelf) Recycle(w);
            wolves.Clear();
            // Respawning at night can bring a new pack later; in the morning, schedule one if none remain.
            if (GameClock.IsNight) { packSentTonight = false; packAt = Time.time + packDelaySeconds.y * 2f; }
            else if (IsMorningWindow()) ScheduleMorningPack();
        }

        private void Start()
        {
            if (GameClock.IsNight) OnNight();
            else if (IsMorningWindow()) ScheduleMorningPack();
        }

        private void OnNight()
        {
            morningPackAt = -1f;
            morningPackSent = false;
            foreach (var w in wolves) if (w is WolfBrain wb && !w.IsDead) wb.Leave();

            packSentTonight = false;
            packAt = Time.time + Random.Range(packDelaySeconds.x, packDelaySeconds.y);
        }

        private void OnDay()
        {
            packAt = -1f;
            // A night pack stays in the world through the morning instead of vanishing at sunrise.
            ScheduleMorningPack();
        }

        private bool IsMorningWindow() =>
            !GameClock.IsNight && GameClock.Hour >= GameClock.SunriseHour && GameClock.Hour < morningPackEndHour;

        private void ScheduleMorningPack()
        {
            morningPackSent = HasLivingWolves();
            morningPackAt = morningPackSent || !IsMorningWindow()
                ? -1f
                : Time.time + Random.Range(packDelaySeconds.x, packDelaySeconds.y);
        }

        /// <summary>Wolves in the world that are staying: alive, not walking away, plus saved ones still waiting to appear.</summary>
        private int LivingWolfCount()
        {
            int n = 0;
            foreach (var w in wolves)
            {
                if (w == null || !w.gameObject.activeSelf || w.IsDead) continue;
                if (w is WolfBrain brain && brain.IsLeaving) continue;
                n++;
            }
            foreach (var saved in waiting) if (saved.kind == WolfKind && !saved.dead) n++;
            return n;
        }

        /// <summary>A world that already has too many wolves (from before this limit) sends the extra ones away.</summary>
        private void TrimWolves()
        {
            int extra = LivingWolfCount() - wolfPackMax;
            for (int i = wolves.Count - 1; i >= 0 && extra > 0; i--)
            {
                if (wolves[i] is WolfBrain brain && !brain.IsDead && !brain.IsLeaving && wolves[i].gameObject.activeSelf) { brain.Leave(); extra--; }
            }
            for (int i = waiting.Count - 1; i >= 0 && extra > 0; i--)
                if (waiting[i].kind == WolfKind && !waiting[i].dead) { waiting.RemoveAt(i); extra--; }
        }

        private bool HasLivingWolves()
        {
            foreach (var w in wolves)
            {
                if (w == null || !w.gameObject.activeSelf || w.IsDead) continue;
                if (w is WolfBrain brain && brain.IsLeaving) continue;
                return true;
            }

            foreach (var saved in waiting)
                if (saved.kind == WolfKind && !saved.dead) return true;

            return false;
        }

        private void Update()
        {
            var ctx = PlayerContext.Local;
            if (ctx == null) return;
            if (ShowingHostAnimals)
            {
                if (hares.Count + wolves.Count + bears.Count + cats.Count + mammoths.Count + reindeer.Count + rhinos.Count + pups.Count + legends.Count + waiting.Count > 0) Clear();
                return;
            }

            if (waiting.Count > 0) SpawnWaiting();
            TickCarried(ctx);

            if (packAt > 0f && !packSentTonight && Time.time >= packAt && wolfPrefab != null)
            {
                packSentTonight = true;
                SpawnPack(ctx);
            }

            if (morningPackAt > 0f && !morningPackSent && Time.time >= morningPackAt && wolfPrefab != null)
            {
                morningPackAt = -1f;
                morningPackSent = true;
                if (!HasLivingWolves()) SpawnPack(ctx);
            }

            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = checkInterval;

            hares.RemoveAll(h => h == null || !h.gameObject.activeSelf);
            wolves.RemoveAll(w => w == null || !w.gameObject.activeSelf);
            bears.RemoveAll(w => w == null || !w.gameObject.activeSelf);
            cats.RemoveAll(w => w == null || !w.gameObject.activeSelf);
            mammoths.RemoveAll(m => m == null || !m.gameObject.activeSelf);
            reindeer.RemoveAll(m => m == null || !m.gameObject.activeSelf);
            pups.RemoveAll(m => m == null || !m.gameObject.activeSelf);
            rhinos.RemoveAll(m => m == null || !m.gameObject.activeSelf);
            legends.RemoveAll(m => m == null || !m.gameObject.activeSelf);
            TrimWolves();
            TickLegends(ctx);
            TrySpawnBear(ctx);
            TrySpawnSmilodon(ctx);
            TrySpawnHerd(ctx, mammothPrefab, mammoths, MammothKind, herdChance, autumnHerdChance, b => b.mammoths);
            bool christmas = Christmas.SeasonCached; // bigger herds, seen more often
            TrySpawnHerd(ctx, reindeerPrefab, reindeer, ReindeerKind, reindeerChance * (christmas ? christmasReindeerChanceFactor : 1f),
                autumnReindeerChance * (christmas ? christmasReindeerChanceFactor : 1f), b => b.reindeer, christmas ? christmasReindeerExtra : 0);

            TrySpawnRhino(ctx);

            FillAreas(ctx);

            // The world goes on forever: animals left far behind are put away (far animals don't think).
            Vector3 me = ctx.transform.position;
            float far = despawnDistance * despawnDistance;
            // a slain legend's carcass (and its prize) waits, saved, until you come back
            for (int i = legends.Count - 1; i >= 0; i--)
            {
                var l = legends[i];
                if (!l.IsDead || debugSpawned.Contains(l) || (l.transform.position - me).sqrMagnitude <= far || Visible(ctx, l.transform.position)) continue;
                waiting.Add(l.Capture(l.Definition.id));
                l.Despawn();
            }
            foreach (var list in new[] { hares, wolves, bears, cats, mammoths, reindeer, rhinos, legends })
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var a = list[i];
                    if (!debugSpawned.Contains(a) && (a.transform.position - me).sqrMagnitude > far && !Visible(ctx, a.transform.position)) a.Despawn();
                }

            // An unfed pup is lost like any animal. One told to stay waits, saved, until its ground is built again;
            // one that follows catches up by itself.
            for (int i = pups.Count - 1; i >= 0; i--)
            {
                var pup = pups[i] as CompanionBrain;
                if (pup == null || (pup.transform.position - me).sqrMagnitude <= far || Visible(ctx, pup.transform.position)) continue;
                bool stays = pup.Sits || pup.Tamed && !pup.IsDead && !pup.GoesWithMe; // another's wolf is out of reach of your ground
                if (stays) waiting.Add(pup.Capture(PupKind));
                if (stays || (!pup.Follows && !debugSpawned.Contains(pup))) pup.Despawn();
            }
        }

        /// <summary>A hidden valley near the player keeps its rhinoceroses (#87), put out of sight.</summary>
        private void TrySpawnRhino(PlayerContext ctx)
        {
            var world = WorldStreamer.Instance;
            if (rhinoPrefab == null || world == null || world.Noise == null || GameClock.Day < rhinoNextDay) return;
            if (rhinos.Count >= rhinosPerValley) return;
            foreach (var saved in waiting) if (saved.kind == RhinoKind) return;
            Vector3 me = ctx.transform.position;
            float radius = world.Settings.valleyRadius;
            if (!world.Noise.Valleys.TryFindNearest(me, out var valley) || Vector2.Distance(valley.centre, new Vector2(me.x, me.z)) > radius * 3f) return;
            Vector2 at = valley.centre + Random.insideUnitCircle * (radius * 0.6f);
            var pos = new Vector3(at.x, world.Noise.Height(at.x, at.y), at.y);
            float away = (pos - me).sqrMagnitude;
            if (away < 30f * 30f || away > despawnDistance * despawnDistance || Visible(ctx, pos) || !NavMesh.SamplePosition(pos, out var hit, 8f, NavMesh.AllAreas)) return;
            var a = Spawn(rhinoPrefab, hit.position);
            rhinos.Add(a);
        }

        private List<AnimalBrain> ListFor(AnimalBrain prefab) =>
            prefab == harePrefab ? hares : prefab == bearPrefab ? bears : prefab == smilodonPrefab ? cats : prefab == mammothPrefab ? mammoths : prefab == reindeerPrefab ? reindeer : prefab == pupPrefab ? pups : prefab == rhinoPrefab ? rhinos : LegendPrefab(prefab.Definition != null ? prefab.Definition.id : null) == prefab ? legends : wolves;

        private AnimalBrain LegendPrefab(string id)
        {
            if (legendPrefabs != null && id != null)
                foreach (var p in legendPrefabs) if (p != null && p.Definition != null && p.Definition.id == id) return p;
            return null;
        }

        /// <summary>Where a legend lives in this world: fixed by the seed, far from the start point.</summary>
        public static Vector3 LegendHome(int seed, int index, Vector3 start, Vector2 distance)
        {
            var rng = new System.Random(unchecked(seed * 7919 + index * 104729 + 79));
            float angle = (float)(rng.NextDouble() * System.Math.PI * 2.0);
            float d = Mathf.Lerp(distance.x, distance.y, (float)rng.NextDouble());
            return start + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * d;
        }

        /// <summary>Homes of the legends still alive in this world (debug "find legend").</summary>
        public IEnumerable<(AnimalBrain prefab, Vector3 home)> LivingLegendHomes()
        {
            var world = WorldStreamer.Instance;
            if (world == null || world.Noise == null || legendPrefabs == null) yield break;
            for (int i = 0; i < legendPrefabs.Length; i++)
            {
                var p = legendPrefabs[i];
                if (p == null || p.Definition == null || legendsSlain.Contains(p.Definition.id)) continue;
                yield return (p, LegendHome(world.Noise.Seed, i, world.SpawnPoint, legendHomeDistance));
            }
        }

        /// <summary>
        /// Each living legend: out near its home when you come close (never in sight), heard from far away before that.
        /// Online guests leave them to the host, whose world they belong to. A bear legend sleeps through the winter like any bear.
        /// </summary>
        private void TickLegends(PlayerContext ctx)
        {
            foreach (var l in legends)
                if (l.IsDead && legendsSlain.Add(l.Definition.id))
                    GameEvents.Message(Loc.Format("msg.legend.slain", l.Definition.Title));
            if (LastEmber.Net.CoopSession.IsGuest) return;
            Vector3 me = ctx.transform.position;
            float signRange = legendSignDistance * (1f + legendSignPerceptionBonus * ctx.Skills.Model.Perception01);
            foreach (var (prefab, home) in LivingLegendHomes())
            {
                string id = prefab.Definition.id;
                if (prefab is BearBrain && GameClock.Season == Season.Winter) continue;
                bool present = false;
                foreach (var l in legends) if (l.Definition.id == id) present = true;
                foreach (var s in waiting) if (s.kind == id) present = true;
                if (present) continue;
                Vector3 toHome = home - me; toHome.y = 0f;
                float d = toHome.magnitude;
                if (d <= legendSpawnDistance) { TrySpawnLegend(ctx, prefab, home); continue; }
                if (d > signRange || Random.value >= legendCallChance) continue;
                Vector3 from = me + toHome / d * Mathf.Min(d, legendCallDistance);
                string call = string.IsNullOrEmpty(prefab.Definition.hurtSound) ? "roar" : prefab.Definition.hurtSound;
                PlayerAudio.PlayNamedAt(call, from, 1f, legendCallDistance * 2f);
                if (legendsHeard.Add(id)) GameEvents.Message(Loc.Get("msg.legend.call." + id), MessageKind.Ambient);
            }
        }

        private void TrySpawnLegend(PlayerContext ctx, AnimalBrain prefab, Vector3 home)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector2 o = i == 0 ? Vector2.zero : Random.insideUnitCircle * 40f;
                Vector3 p = home + new Vector3(o.x, 0f, o.y);
                p.y = ctx.transform.position.y + 200f;
                if (!Physics.Raycast(p, Vector3.down, out var rh, 400f, ~LayerMask.GetMask("Water"), QueryTriggerInteraction.Ignore)) continue;
                if (RiverWater.HasWater && rh.point.y < RiverWater.Level - 0.02f) continue;
                if (!NavMesh.SamplePosition(rh.point, out var hit, 6f, NavMesh.AllAreas) || Visible(ctx, hit.position)) continue;
                legends.Add(Spawn(prefab, hit.position));
                return;
            }
        }

        /// <summary>At most one herd of a kind around: 3-6 animals close together, where the biome lets them be.</summary>
        private void TrySpawnHerd(PlayerContext ctx, AnimalBrain prefab, List<AnimalBrain> herd, string kind, float chance, float autumnChance,
            System.Func<BiomeDefinition, float> biomeShare, int extra = 0)
        {
            if (prefab == null) return;
            foreach (var m in herd) if (!m.IsDead) return;
            foreach (var s in waiting) if (s.kind == kind && !s.dead) return;
            if (GameClock.Season == Season.Autumn) chance = autumnChance;
            if (Random.value >= chance || !TryFindSpawnPoint(ctx, out var centre, biomeShare)) return;
            int n = Random.Range(herdMin, herdMax + 1) + extra;
            for (int i = 0; i < n; i++)
            {
                Vector2 o = Random.insideUnitCircle * (12f + extra * 1.5f);
                if (NavMesh.SamplePosition(centre + new Vector3(o.x, 0f, o.y), out var hit, 6f, NavMesh.AllAreas))
                    herd.Add(Spawn(prefab, hit.position));
            }
        }

        /// <summary>Christmas morning: a big reindeer herd grazes a little way off, its fresh trail passing close to the gift.
        /// Any season (the world has just turned to winter, so it is usually snow; otherwise mud and trodden grass).</summary>
        private void ChristmasHerd(Vector3 gift)
        {
            if (reindeerPrefab == null || LastEmber.Net.CoopSession.IsGuest) return;
            reindeer.RemoveAll(m => m == null || !m.gameObject.activeSelf || m.IsDead);
            Vector3 centre = default;
            bool found = false;
            foreach (var r in reindeer) { centre = r.transform.position; found = true; break; }
            if (!found)
            {
                for (int tries = 0; tries < 8 && !found; tries++)
                {
                    float a = Random.value * Mathf.PI * 2f, d = Random.Range(christmasHerdDistance.x, christmasHerdDistance.y);
                    if (NavMesh.SamplePosition(gift + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d, out var hit, 10f, NavMesh.AllAreas))
                    { centre = hit.position; found = true; }
                }
                if (!found) return;
                int n = Random.Range(herdMin, herdMax + 1) + christmasReindeerExtra;
                for (int i = 0; i < n; i++)
                {
                    Vector2 o = Random.insideUnitCircle * 16f;
                    if (NavMesh.SamplePosition(centre + new Vector3(o.x, 0f, o.y), out var hit, 6f, NavMesh.AllAreas))
                        reindeer.Add(Spawn(reindeerPrefab, hit.position));
                }
            }
            // the herd walked past in the night: the trail starts on the far side of the gift and runs to them
            Vector3 toHerd = centre - gift; toHerd.y = 0f;
            Vector3 start = gift - toHerd.normalized * 25f + Vector3.Cross(Vector3.up, toHerd.normalized) * 3f;
            GameEvents.TrailLaid(start, centre, TrackKind.Hoof);
        }

        /// <summary>At most one bear around. In winter bears sleep: a living one out of sight goes to its den.</summary>
        private void TrySpawnBear(PlayerContext ctx)
        {
            if (bearPrefab == null) return;
            bool winter = GameClock.Season == Season.Winter;
            if (denBear != null && denBear.IsDead) emptyDens.Add(denKey);
            if (denBear != null && (denBear.IsDead || !denBear.gameObject.activeSelf)) denBear = null;
            if (winter)
            {
                for (int i = bears.Count - 1; i >= 0; i--)
                    if (!bears[i].IsDead && !(bears[i] is BearBrain b && b.Asleep) && !debugSpawned.Contains(bears[i]) && !Visible(ctx, bears[i].transform.position))
                        bears[i].Despawn();
                TrySpawnDenBear(ctx);
                return;
            }
            foreach (var bear in bears) if (!bear.IsDead) return;
            foreach (var s in waiting) if (s.kind == BearKind && !s.dead) return;
            float chance = GameClock.Season == Season.Autumn ? autumnBearChance : bearChance;
            if (Random.value < chance && TryFindSpawnPoint(ctx, out var p, b => b.bears)) bears.Add(Spawn(bearPrefab, p));
        }

        /// <summary>At most one sabre-tooth cat around, in any season; more often at night.</summary>
        private void TrySpawnSmilodon(PlayerContext ctx)
        {
            if (smilodonPrefab == null) return;
            foreach (var cat in cats) if (!cat.IsDead) return;
            foreach (var s in waiting) if (s.kind == SmilodonKind && !s.dead) return;
            float chance = smilodonChance * (GameClock.IsNight ? nightSmilodonFactor : 1f);
            if (Random.value < chance && TryFindSpawnPoint(ctx, out var p, b => b.sabretooth)) cats.Add(Spawn(smilodonPrefab, p));
        }

        /// <summary>Winter: a den cave nearby holds a sleeping bear, unless its bear was killed this year.</summary>
        private void TrySpawnDenBear(PlayerContext ctx)
        {
            if (denBear != null) return;
            foreach (var bear in bears) if (!bear.IsDead) return;
            var den = Cave.NearestDen(ctx.transform.position, denSpawnDistance);
            if (den == null) return;
            string key = den.Key + ":" + GameClock.Year;
            if (emptyDens.Contains(key) || Visible(ctx, den.BedPosition)) return;
            if (!NavMesh.SamplePosition(den.BedPosition, out var hit, 3f, NavMesh.AllAreas)) return;
            var a = Spawn(bearPrefab, hit.position);
            a.transform.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
            if (a is BearBrain sleeper) sleeper.Sleep();
            bears.Add(a);
            denBear = a;
            denKey = key;
        }

        private void SpawnPack(PlayerContext ctx)
        {
            // Never more wolves in the world than one pack: a pack sent on top of the ones already here (a night
            // loaded again from a save, a pack that never left) piled up wolves in old worlds.
            int n = Mathf.Min(Random.Range(wolfPackMin, wolfPackMax + 1), wolfPackMax - LivingWolfCount());
            if (n <= 0 || !TryFindSpawnPoint(ctx, out var center, b => b.wolves)) return;
            for (int i = 0; i < n; i++)
            {
                Vector2 o = Random.insideUnitCircle * 4f;
                Vector3 p = center + new Vector3(o.x, 0f, o.y);
                if (NavMesh.SamplePosition(p, out var hit, 5f, NavMesh.AllAreas)) wolves.Add(Spawn(wolfPrefab, hit.position));
            }
            if (!GameClock.HowlTime) return; // a morning pack comes quietly: no howl "in the dark" (#213)
            PlayerAudio.PlayNamedAt("howl", center, 1f, 400f);
            if (!firstHowlDone)
            {
                firstHowlDone = true;
                GameEvents.Message(Loc.Get("msg.howl"), MessageKind.Ambient);
            }
        }

        /// <summary>A hidden spot on the ground near the player; each biome lets the animal appear by its own chance.</summary>
        private bool TryFindSpawnPoint(PlayerContext ctx, out Vector3 point, System.Func<BiomeDefinition, float> biomeChance, Vector2Int? area = null)
        {
            var noise = WorldStreamer.Instance != null ? WorldStreamer.Instance.Noise : null;
            Vector3 origin = ctx.transform.position;
            for (int i = 0; i < 12; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                float d = Random.Range(minSpawnDistance, maxSpawnDistance);
                Vector3 p = origin + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                if (area.HasValue && AreaOf(p, areaSize) != area.Value) continue; // a hare belongs to the area it is born in
                p.y = origin.y + 200f;
                if (Physics.Raycast(p, Vector3.down, out var rh, 400f, ~LayerMask.GetMask("Water"), QueryTriggerInteraction.Ignore)) p.y = rh.point.y;
                else continue; // no ground built there yet
                if (!NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas)) continue;
                if (Visible(ctx, hit.position)) continue;
                if (noise != null && Random.value >= biomeChance(noise.Biomes.Get(noise.BiomeAt(hit.position.x, hit.position.z)))) continue;
                point = hit.position;
                return true;
            }
            point = default;
            return false;
        }

        /// <summary>In front of the camera and not hidden behind anything.</summary>
        public static bool Visible(PlayerContext ctx, Vector3 pos)
        {
            var cam = ctx.Camera;
            if (cam == null) return false;
            Vector3 vp = cam.WorldToViewportPoint(pos + Vector3.up * 0.5f);
            if (vp.z <= 0f || vp.x < -0.1f || vp.x > 1.1f || vp.y < -0.1f || vp.y > 1.1f) return false;
            Vector3 from = cam.transform.position;
            Vector3 to = pos + Vector3.up * 0.5f;
            int mask = ~LayerMask.GetMask("Player", "FirstPerson", "Animal", "Water");
            return !Physics.Linecast(from, to, mask, QueryTriggerInteraction.Ignore);
        }

        private AnimalBrain Spawn(AnimalBrain prefab, Vector3 pos)
        {
            if (!pools.TryGetValue(prefab, out var pool)) pools[prefab] = pool = new Stack<AnimalBrain>();
            AnimalBrain a;
            var rot = Quaternion.Euler(0f, Random.value * 360f, 0f);
            if (pool.Count > 0)
            {
                a = pool.Pop();
                a.transform.SetPositionAndRotation(pos, rot);
                a.GetComponent<NavMeshAgent>().Warp(pos);
                a.enabled = true;
                a.gameObject.SetActive(true);
            }
            else
            {
                a = Instantiate(prefab, pos, rot, transform);
                prefabOf[a] = prefab;
                a.Despawned = Recycle;
            }
            return a;
        }

        private void Recycle(AnimalBrain a)
        {
            if (!a.gameObject.activeSelf) return; // already put away: twice in the pool would be one animal spawned twice
            if (a is CompanionBrain && a.IsDead)
            {
                var body = a.Capture(PupKind);
                if (body.fedDays > 0) lostPup = body;
            }
            debugSpawned.Remove(a);
            a.gameObject.SetActive(false);
            // off its list at once: it can be spawned again from the pool before the next tidy up
            foreach (var list in new[] { hares, wolves, bears, cats, mammoths, reindeer, rhinos, pups, legends }) list.Remove(a);
            if (prefabOf.TryGetValue(a, out var prefab)) pools[prefab].Push(a);
            else Destroy(a.gameObject);
        }

        /// <summary>
        /// Creates one debug animal on loaded walkable ground. The animal is registered with the normal
        /// lists and save participant, and uses the same prefab and pooling path as natural spawns.
        /// </summary>
        private IEnumerable<AnimalBrain> Prefabs
        {
            get { foreach (var p in new[] { harePrefab, wolfPrefab, bearPrefab, smilodonPrefab, mammothPrefab, reindeerPrefab, pupPrefab, rhinoPrefab }) if (p != null) yield return p;
                if (legendPrefabs != null) foreach (var p in legendPrefabs) if (p != null) yield return p; }
        }

        /// <summary>Ids the debug spawn command accepts: every animal this spawner has a prefab for.</summary>
        public IEnumerable<string> DebugIds
        {
            get { foreach (var p in Prefabs) if (p.Definition != null) yield return p.Definition.id; }
        }

        public bool TrySpawnDebug(string animalId, Vector3 requestedPosition,
            out AnimalBrain spawned, out string error)
        {
            spawned = null;
            error = null;

            string id = (animalId ?? string.Empty).Trim().ToLowerInvariant();
            if (id == "rabbit") id = HareKind;
            AnimalBrain prefab = null;
            foreach (var p in Prefabs) if (p.Definition != null && p.Definition.id == id) prefab = p;
            if (prefab == null)
            {
                error = "Unknown animal. Use " + string.Join(", ", DebugIds) + ".";
                return false;
            }

            if (prefab == null)
            {
                error = "The animal prefab is not available in this scene.";
                return false;
            }

            // Resolve X/Z to terrain height, then require a point on the local walkable NavMesh.
            Vector3 rayOrigin = requestedPosition + Vector3.up * 250f;
            if (!Physics.Raycast(rayOrigin, Vector3.down, out var ground, 500f,
                ~LayerMask.GetMask("Water"), QueryTriggerInteraction.Ignore))
            {
                error = "No ground is loaded at that position.";
                return false;
            }

            if (RiverWater.HasWater && ground.point.y < RiverWater.Level - 0.02f)
            {
                error = "Animals cannot spawn in water.";
                return false;
            }

            if (!NavMesh.SamplePosition(ground.point, out var hit, 8f, NavMesh.AllAreas))
            {
                error = "No walkable ground is available there. Move closer or wait for the area to load.";
                return false;
            }

            spawned = Spawn(prefab, hit.position);
            ListFor(prefab).Add(spawned);
            debugSpawned.Add(spawned);
            return true;
        }

        /// <summary>Removes every animal (used on respawn / load).</summary>
        public void Clear()
        {
            foreach (var h in hares.ToArray()) if (h != null && h.gameObject.activeSelf) Recycle(h);
            foreach (var w in wolves.ToArray()) if (w != null && w.gameObject.activeSelf) Recycle(w);
            foreach (var w in bears.ToArray()) if (w != null && w.gameObject.activeSelf) Recycle(w);
            foreach (var w in cats.ToArray()) if (w != null && w.gameObject.activeSelf) Recycle(w);
            foreach (var m in mammoths.ToArray()) if (m != null && m.gameObject.activeSelf) Recycle(m);
            foreach (var r in reindeer.ToArray()) if (r != null && r.gameObject.activeSelf) Recycle(r);
            foreach (var p in pups.ToArray()) if (p != null && p.gameObject.activeSelf) Recycle(p);
            foreach (var l in legends.ToArray()) if (l != null && l.gameObject.activeSelf) Recycle(l);
            foreach (var r in rhinos.ToArray()) if (r != null && r.gameObject.activeSelf) Recycle(r);
            rhinos.Clear(); rhinoNextDay = 0;
            pups.Clear(); legends.Clear();
            hares.Clear(); areaKills.Clear(); wolves.Clear(); bears.Clear(); cats.Clear(); mammoths.Clear(); reindeer.Clear(); waiting.Clear();
            carried = null;
            denBear = null;
        }

        /// <summary>Debug / tests: force the pack now.</summary>
        public void SendPackNow()
        {
            var ctx = PlayerContext.Local;
            if (ctx != null) SpawnPack(ctx);
        }
    }
}
