using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using LastEmber.Core;
using LastEmber.Player;
using Debug = UnityEngine.Debug;

namespace LastEmber.World
{
    /// <summary>
    /// The endless world. Terrain chunks are generated from the world seed on worker threads as the player walks,
    /// then put together on the main thread a little at a time so the frame rate stays steady on weak computers.
    /// Chunks that fall behind are hidden and kept for a while, so walking back is instant and picked items stay picked.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public partial class WorldStreamer : MonoBehaviour
    {
        [SerializeField] private WorldGenSettings settings;
        [Tooltip("Chunks this close to the player (m) are finished at once, even if it costs a frame, so nobody falls through.")]
        [SerializeField] private float mustHaveDistance = 24f;
        [Tooltip("Seconds between checks of which chunks are needed.")]
        [SerializeField] private float refreshInterval = 0.2f;
        [Tooltip("Main-thread time (ms) per frame for putting chunks together.")]
        [SerializeField] private float applyBudgetMs = 2.5f;
        [Tooltip("Used when there is no quality manager.")]
        [SerializeField] private float fallbackViewDistance = 250f;
        [Tooltip("No trees this close to the start point (m).")]
        [SerializeField] private float spawnClearRadius = 14f;

        private const int WaterLayer = 4;
        private const float LooseHideMargin = 8f;

        public static WorldStreamer Instance { get; private set; }
        public WorldNoise Noise { get; private set; }
        public WorldGenSettings Settings => settings;
        public Vector3 SpawnPoint { get; private set; }
        public int VisibleChunkCount { get; private set; }
        /// <summary>Roots of things the navigation mesh should ignore (bushes, branch piles, pickups).</summary>
        public IReadOnlyList<Transform> NavMeshIgnoreRoots => ignoreRoots;

        private enum Stage { Queued, Generating, Generated, Terrain, Layers, Done }

        private sealed class Chunk
        {
            public Vector2Int coord;
            public Stage stage;
            public Task<ChunkData> job;
            public int failures;
            public ChunkData data;
            public GameObject root;
            public TerrainData terrainData;
            public TerrainLayer[] terrainLayers;
            /// <summary>Snow cover last laid on this ground (-1 = never).</summary>
            public float snowApplied = -1f;
            public Mesh waterMesh;
            public Transform waterRoot;
            public MeshRenderer water;
            public Collider ice;
            public Transform plants, pickups;
            /// <summary>Pickable rocks: they stand with the chunk, unlike the loose sticks and stones.</summary>
            public readonly List<(int id, GameObject go)> items = new List<(int, GameObject)>();
            public LooseItems loose;
            public readonly List<(int id, Harvestable plant)> harvests = new List<(int, Harvestable)>();
            public readonly List<Rigidbody> frozen = new List<Rigidbody>();
            public bool wanted;
            public float hiddenAt;
        }

        private readonly Dictionary<Vector2Int, Chunk> chunks = new Dictionary<Vector2Int, Chunk>();
        private readonly Dictionary<Vector2Int, HashSet<int>> taken = new Dictionary<Vector2Int, HashSet<int>>();
        private readonly Dictionary<Vector2Int, HashSet<int>> felled = new Dictionary<Vector2Int, HashSet<int>>();
        /// <summary>Per chunk: branches broken off each tree, kept while the chunk is away.</summary>
        private readonly Dictionary<Vector2Int, Dictionary<int, int>> broken = new Dictionary<Vector2Int, Dictionary<int, int>>();
        private readonly List<Transform> ignoreRoots = new List<Transform>();
        private readonly List<Chunk> scratch = new List<Chunk>();
        private readonly Stopwatch watch = new Stopwatch();
        private ChunkGenContext genContext;
        private LooseItemPool loosePool;
        private TreePrototype[] treePrototypes;
        private DetailPrototype[] detailPrototypes;
        private float refreshTimer;
        private bool areaChanged;
        private bool iceShown;
        private int running;
        private FarLand farLand;

        private float Size => settings.chunkSize;

        // =====================================================================
        // Start-up
        // =====================================================================

        private void Awake()
        {
            if (settings == null) { Debug.LogError("WorldStreamer: no WorldGenSettings."); enabled = false; return; }
            Instance = this;
            GameEvents.OnRemoteWorldChanged += ApplyRemote;

            if (GameSession.Seed == 0) GameSession.Seed = Random.Range(1, int.MaxValue);
            Noise = new WorldNoise(GameSession.Seed, settings);
            RiverWater.Level = settings.waterLevel;
            RiverWater.LakeTest = p => Noise.RiverDistance(p.x, p.z) > settings.riverHalfWidth + 2f;
            RiverWater.BogTest = p => RiverWater.IsLakeAt(p) && Noise.Biomes.LandBiomeAt(p.x, p.z) == Biome.Bog;
            RiverWater.FlowTest = p => { var d = DataAt(p.x, p.z); return d != null ? d.FlowAt(p.x, p.z) : Vector3.zero; };
            IceHoles.Radius = settings.iceHoleRadius;
            IceHoles.MakeLook = HoleLook;

            var trees = new List<TreePrototype>();
            foreach (var p in settings.treePrefabs) if (p != null) trees.Add(new TreePrototype { prefab = p });
            treePrototypes = trees.ToArray();
            // one grass layer per biome, then one for every kind of wild plant
            DetailPrototype Plant(GameObject prefab, Vector2 width, Vector2 height) => new DetailPrototype
            {
                prototype = prefab, usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit,
                minWidth = width.x, maxWidth = width.y, minHeight = height.x, maxHeight = height.y, noiseSpread = 0.4f, alignToGround = 0.85f,
            };
            DetailPrototype Grass(GameObject prefab, Color healthy, Color dry) => prefab != null
                ? Plant(prefab, settings.grassTuftWidth, settings.grassTuftHeight)
                : new DetailPrototype
                {
                    prototypeTexture = settings.grassTexture, renderMode = DetailRenderMode.Grass, usePrototypeMesh = false,
                    healthyColor = healthy, dryColor = dry,
                    minWidth = 0.5f, maxWidth = 0.9f, minHeight = 0.25f, maxHeight = 0.55f, noiseSpread = 0.4f,
                };
            detailPrototypes = new DetailPrototype[BiomeMap.Count + settings.wildPlants.Length];
            for (int b = 0; b < BiomeMap.Count; b++)
            {
                var def = Noise.Biomes.Get((Biome)b);
                detailPrototypes[b] = Grass(def.grassPrefab != null ? def.grassPrefab : settings.grassPrefab,
                    MultiplyRgb(settings.grassHealthy, def.grassHealthy), MultiplyRgb(settings.grassDry, def.grassDry));
                detailPrototypes[b].useDensityScaling = true; // without it Unity ignores the grass density of the graphics level
            }
            for (int i = 0; i < settings.wildPlants.Length; i++)
                detailPrototypes[BiomeMap.Count + i] = Plant(settings.wildPlants[i].prefab, settings.wildPlants[i].size, settings.wildPlants[i].size);

            var spawn = Noise.FindSpawn();
            var toWater = FindWaterDirection(spawn);
            int rockKinds = 0, pickableRock = -1;
            foreach (var r in settings.rockPrefabs)
            {
                if (r == null) continue;
                if (r.GetComponent<WorldItem>() != null) pickableRock = rockKinds;
                rockKinds++;
            }
            loosePool = new LooseItemPool(settings, transform);
            genContext = new ChunkGenContext
            {
                treeKinds = treePrototypes.Length, rockKinds = rockKinds, pickableRockVariant = pickableRock,
                spawn = spawn, spawnToWater = toWater, clearRadius = spawnClearRadius,
            };

            farLand = new GameObject("Far land").AddComponent<FarLand>();
            farLand.transform.SetParent(transform, false);
            farLand.Init(this, settings, genContext);

            var load = SaveService.Pending;
            if (load != null) { RestoreValleys(load); RestoreMemory(load.world); } // before any chunk is built
            gameObject.AddComponent<ValleySigns>().Init(settings);

            // The ground under the start point must exist before anything else moves.
            EnsureAround(spawn, Size);
            var ground = TerrainAt(spawn);
            spawn.y = (ground != null ? ground.SampleHeight(spawn) + ground.transform.position.y : GroundHeight(spawn)) + 0.1f;
            SpawnPoint = spawn;
            var start = spawn;
            if (load?.player != null) // a friend joining online has no player part: they start at the host
            {
                start = OnNewGround(load.player.position, 0.2f);
                EnsureAround(start, Size);
            }
            PlacePlayer(start, toWater);
            SyncLooseItems(start, int.MaxValue);
        }

        private void Start()
        {
            var ctx = PlayerContext.Local != null ? PlayerContext.Local : FindFirstObjectByType<PlayerContext>();
            if (ctx != null && ctx.Vitals != null && !ctx.Vitals.HasSleepSpot) ctx.Vitals.RespawnPoint = SpawnPoint;
            Refresh(PlayerPosition());
        }

        private void OnEnable()
        {
            GameEvents.OnQualityChanged += RefreshSoon;
            SaveService.Register(this);
        }

        private void OnDisable()
        {
            GameEvents.OnQualityChanged -= RefreshSoon;
            SaveService.Unregister(this);
        }

        private void RefreshSoon() => refreshTimer = 0f;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            GameEvents.OnRemoteWorldChanged -= ApplyRemote;
            RiverWater.Level = float.NegativeInfinity;
            RiverWater.LakeTest = null;
            RiverWater.BogTest = null;
            RiverWater.FlowTest = null;
            RiverWater.FreezeOverride = null;
            IceHoles.Clear();
            IceHoles.MakeLook = null;
            foreach (var c in chunks.Values) DestroyChunkObjects(c);
            chunks.Clear();
            LandMap.Release();
        }

        private void PlacePlayer(Vector3 spawn, Vector3 toWater)
        {
            var ctx = FindFirstObjectByType<PlayerContext>();
            if (ctx == null) return;
            var flat = new Vector3(toWater.x, 0f, toWater.z);
            var rot = flat.sqrMagnitude > 0.01f ? Quaternion.LookRotation(flat.normalized) : Quaternion.identity;
            var cc = ctx.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            ctx.transform.SetPositionAndRotation(spawn, rot);
            if (cc != null) cc.enabled = true;
        }

        /// <summary>Direction from a point to the nearest open water, searched on the noise (no chunks needed).</summary>
        private Vector3 FindWaterDirection(Vector3 from)
        {
            float best = float.MaxValue;
            Vector3 dir = Vector3.forward;
            for (int a = 0; a < 24; a++)
            {
                float ang = a / 24f * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                for (float dist = 2f; dist < Mathf.Min(best, 80f); dist += 2f)
                {
                    var p = from + d * dist;
                    if (Noise.Height(p.x, p.z) < settings.waterLevel) { best = dist; dir = d; break; }
                }
            }
            return dir;
        }

        // =====================================================================
        // Every frame
        // =====================================================================

        /// <summary>Spring flood (#144): every water surface and the drinking/wading level rise together.</summary>
        private void RaiseWater()
        {
            float level = settings.waterLevel + Weather.FloodRise;
            if (Mathf.Approximately(level, RiverWater.Level)) return;
            RiverWater.Level = level;
            foreach (var c in chunks.Values)
                if (c.waterRoot != null) c.waterRoot.localPosition = new Vector3(0f, level, 0f);
        }

        private void Update()
        {
            Vector3 pos = PlayerPosition();
            RaiseWater();
            CollectFinishedJobs();
            EnsureAround(pos, mustHaveDistance);

            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = refreshInterval;
                Refresh(pos);
                SyncLooseItems(pos, settings.looseItemsPerRefresh);
            }

            StartJobs(pos);
            ApplyWithinBudget(pos);
            snowTimer -= Time.unscaledDeltaTime;
            if (snowTimer <= 0f) { snowTimer = snowRefreshInterval; RefreshSnow(pos); }
            if (RiverWater.Frozen != iceShown) SetIce(RiverWater.Frozen);
            IceHoles.Prune(GameClock.TotalHours);

            if (areaChanged)
            {
                areaChanged = false;
                GameEvents.WorldAreaChanged();
            }
        }

        private Vector3 PlayerPosition()
        {
            if (PlayerContext.Local != null) return PlayerContext.Local.transform.position;
            var cam = Camera.main;
            return cam != null ? cam.transform.position : SpawnPoint;
        }

        // ---------- For the far land ----------

        /// <summary>No chunk farther away than this (m, to its nearest edge) is ever on screen.</summary>
        internal float ChunksReach => ViewDistance + Size * 0.25f + settings.unloadMargin;
        internal bool IsShown(Vector2Int c) => chunks.TryGetValue(c, out var chunk) && chunk.stage == Stage.Done && chunk.root != null && chunk.root.activeSelf;
        /// <summary>The nearest chunks are still being made; the far land can wait.</summary>
        internal bool IsBusy => running >= Mathf.Max(1, settings.maxParallelJobs);
        /// <summary>The trees of a chunk that has been made, felled ones too; null when it has not.</summary>
        internal TreeInstance[] TreesOf(Vector2Int c) => chunks.TryGetValue(c, out var chunk) && chunk.stage > Stage.Generating && chunk.data != null ? chunk.data.trees : null;
        internal HashSet<int> FelledCopy(Vector2Int c) => felled.TryGetValue(c, out var set) && set.Count > 0 ? new HashSet<int>(set) : null;

        private float ViewDistance => QualityManager.Instance != null ? QualityManager.Instance.ViewDistance : fallbackViewDistance;

        private Vector2Int CoordOf(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / Size), Mathf.FloorToInt(p.z / Size));

        /// <summary>Horizontal distance from a point to the nearest edge of a chunk (0 inside it).</summary>
        private float DistanceTo(Vector3 p, Vector2Int c)
        {
            float half = Size * 0.5f;
            float dx = Mathf.Max(0f, Mathf.Abs(p.x - (c.x * Size + half)) - half);
            float dz = Mathf.Max(0f, Mathf.Abs(p.z - (c.y * Size + half)) - half);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private Chunk GetOrCreate(Vector2Int c)
        {
            if (!chunks.TryGetValue(c, out var chunk))
            {
                chunk = new Chunk { coord = c, stage = Stage.Queued };
                chunks.Add(c, chunk);
            }
            return chunk;
        }

        /// <summary>Decides which chunks should be on screen, hides the ones left behind and forgets the oldest hidden ones.</summary>
        private void Refresh(Vector3 pos)
        {
            float load = ViewDistance + Size * 0.25f;
            float unload = load + settings.unloadMargin;
            int r = Mathf.CeilToInt(unload / Size) + 1;
            var center = CoordOf(pos);

            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    var c = new Vector2Int(center.x + dx, center.y + dz);
                    if (DistanceTo(pos, c) > load) continue;
                    var chunk = GetOrCreate(c);
                    chunk.wanted = true;
                    if (chunk.stage == Stage.Done && !chunk.root.activeSelf) Show(chunk);
                }

            scratch.Clear();
            scratch.AddRange(chunks.Values);
            int visible = 0, hidden = 0;
            foreach (var chunk in scratch)
            {
                if (chunk.wanted && DistanceTo(pos, chunk.coord) > unload)
                {
                    chunk.wanted = false;
                    chunk.hiddenAt = Time.unscaledTime;
                    if (chunk.stage == Stage.Done) Hide(chunk);
                }
                if (!chunk.wanted && chunk.stage == Stage.Queued) { chunks.Remove(chunk.coord); continue; }
                if (chunk.wanted) visible++; else hidden++;
            }
            VisibleChunkCount = visible;

            // Forget the hidden chunks that were left behind longest ago.
            if (hidden > settings.maxCachedChunks)
            {
                scratch.Clear();
                foreach (var chunk in chunks.Values)
                    if (!chunk.wanted && chunk.stage != Stage.Generating) scratch.Add(chunk);
                scratch.Sort((a, b) => a.hiddenAt.CompareTo(b.hiddenAt));
                for (int i = 0; i < scratch.Count && hidden > settings.maxCachedChunks; i++, hidden--)
                    Forget(scratch[i]);
            }
        }

        // =====================================================================
        // Worker threads
        // =====================================================================

        private void StartJobs(Vector3 pos)
        {
            while (running < Mathf.Max(1, settings.maxParallelJobs))
            {
                Chunk best = null;
                float bestD = float.MaxValue;
                foreach (var chunk in chunks.Values)
                {
                    if (!chunk.wanted || chunk.stage != Stage.Queued) continue;
                    float d = DistanceTo(pos, chunk.coord);
                    if (d < bestD) { bestD = d; best = chunk; }
                }
                if (best == null) return;

                var noise = Noise; var s = settings; var ctx = genContext;
                int x = best.coord.x, z = best.coord.y;
                best.job = Task.Run(() => WorldChunkGenerator.Generate(noise, s, ctx, x, z));
                best.stage = Stage.Generating;
                running++;
            }
        }

        private void CollectFinishedJobs()
        {
            if (running == 0) return;
            foreach (var chunk in chunks.Values)
            {
                if (chunk.stage != Stage.Generating || !chunk.job.IsCompleted) continue;
                TakeJobResult(chunk);
            }
        }

        private void TakeJobResult(Chunk chunk)
        {
            running--;
            var job = chunk.job;
            chunk.job = null;
            if (job.IsFaulted || job.IsCanceled)
            {
                Debug.LogException(job.Exception != null ? job.Exception.GetBaseException() : new System.Exception("chunk job cancelled"));
                chunk.failures++;
                chunk.stage = chunk.failures < 3 ? Stage.Queued : Stage.Generated;
                if (chunk.stage == Stage.Generated) chunk.data = null;
                return;
            }
            chunk.data = job.Result;
            chunk.stage = Stage.Generated;
        }

        /// <summary>Finishes the chunks near a point right now (used at start, after teleports and when the player outruns the streaming).</summary>
        private void EnsureAround(Vector3 pos, float radius)
        {
            int r = Mathf.CeilToInt(radius / Size) + 1;
            var center = CoordOf(pos);
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    var c = new Vector2Int(center.x + dx, center.y + dz);
                    if (DistanceTo(pos, c) > radius) continue;
                    var chunk = GetOrCreate(c);
                    chunk.wanted = true;
                    if (chunk.stage == Stage.Done)
                    {
                        if (!chunk.root.activeSelf) Show(chunk);
                        continue;
                    }
                    if (chunk.stage == Stage.Generating)
                    {
                        try { chunk.job.Wait(); } catch (System.AggregateException) { /* reported below */ }
                        TakeJobResult(chunk);
                    }
                    if (chunk.stage == Stage.Queued)
                    {
                        chunk.data = WorldChunkGenerator.Generate(Noise, settings, genContext, c.x, c.y);
                        chunk.stage = Stage.Generated;
                    }
                    while (chunk.stage != Stage.Done) ApplyStage(chunk);
                }
        }

        // =====================================================================
        // Main thread: putting a chunk together
        // =====================================================================

        private void ApplyWithinBudget(Vector3 pos)
        {
            watch.Restart();
            do
            {
                Chunk best = null;
                float bestD = float.MaxValue;
                foreach (var chunk in chunks.Values)
                {
                    if (!chunk.wanted || chunk.stage < Stage.Generated || chunk.stage == Stage.Done) continue;
                    float d = DistanceTo(pos, chunk.coord);
                    if (d < bestD) { bestD = d; best = chunk; }
                }
                if (best == null) return;
                ApplyStage(best);
            } while (watch.Elapsed.TotalMilliseconds < applyBudgetMs);
        }

        private void ApplyStage(Chunk chunk)
        {
            if (chunk.data == null)
            {
                // Generation failed for good: leave a hole rather than stall the game.
                chunk.root = new GameObject($"Chunk_{chunk.coord.x}_{chunk.coord.y}_failed");
                chunk.root.transform.SetParent(transform, false);
                chunk.stage = Stage.Done;
                return;
            }
            switch (chunk.stage)
            {
                case Stage.Generated: BuildTerrain(chunk); chunk.stage = Stage.Terrain; break;
                case Stage.Terrain: BuildLayers(chunk); chunk.stage = Stage.Layers; break;
                case Stage.Layers:
                    BuildObjects(chunk);
                    chunk.stage = Stage.Done;
                    if (!chunk.wanted) Hide(chunk);
                    areaChanged = true;
                    break;
            }
        }

        private void BuildTerrain(Chunk chunk)
        {
            var d = chunk.data;
            var td = new TerrainData { name = $"TD_Chunk_{chunk.coord.x}_{chunk.coord.y}" };
            td.heightmapResolution = d.res;
            td.alphamapResolution = settings.alphamapResolution;
            td.baseMapResolution = 16; // the ground shader never uses the far-away base map
            td.size = new Vector3(Size, settings.terrainHeight, Size);
            td.SetHeights(0, 0, d.heights01);
            if (d.holes != null) td.SetHoles(0, 0, d.holes);
            // TerrainLayer assets are shared project assets. Clone them per chunk so each tile can
            // keep the same world-space texture phase without mutating the shared source assets.
            chunk.terrainLayers = TerrainLayerTiling.CreateAlignedLayers(settings.terrainLayers, d.origin);
            td.terrainLayers = chunk.terrainLayers;

            var go = Terrain.CreateTerrainGameObject(td);
            go.name = $"Chunk_{chunk.coord.x}_{chunk.coord.y}";
            go.transform.SetParent(transform, false);
            go.transform.position = d.origin;
            var t = go.GetComponent<Terrain>();
            t.materialTemplate = settings.terrainMaterial;
            t.drawInstanced = true;
            t.groupingID = 7;
            t.allowAutoConnect = true;
            t.heightmapPixelError = 10f;
            t.basemapDistance = 5000f;
            t.treeDistance = 200f;
            t.treeBillboardDistance = 50f;
            t.detailObjectDistance = 35f;
            t.detailObjectDensity = 0.25f;
            t.shadowCastingMode = ShadowCastingMode.Off;
            t.reflectionProbeUsage = ReflectionProbeUsage.Off;

            chunk.root = go;
            chunk.terrainData = td;
            LandMap.Put(d, settings.alphamapResolution, Size);
            Terrain.SetConnectivityDirty();
        }

        // ---------- Snow on the ground ----------

        [Tooltip("Seconds between two snow updates; each lays the new snow on one chunk, the nearest first.")]
        [SerializeField] private float snowRefreshInterval = 0.2f;
        private float snowTimer;
        private float[,,] snowBuffer;
        private static readonly int SnowSlotId = Shader.PropertyToID("_SnowSlot");

        /// <summary>Brings the nearest chunk whose snow is out of date up to date.</summary>
        private void RefreshSnow(Vector3 pos)
        {
            Chunk best = null;
            float bestDistance = float.MaxValue;
            float cover = SnowCoverNow;
            foreach (var chunk in chunks.Values)
            {
                if (chunk.stage < Stage.Layers || chunk.snowApplied == cover || chunk.root == null || !chunk.root.activeSelf) continue;
                float dist = DistanceTo(pos, chunk.coord);
                if (dist < bestDistance) { bestDistance = dist; best = chunk; }
            }
            if (best != null) ApplySnow(best, force: false);
        }

        /// <summary>The cover in steps, so the ground is only re-laid when the change shows.</summary>
        private float SnowCoverNow => settings.snowLayer != null ? Mathf.Round(Weather.GroundCover * 40f) / 40f : 0f;

        /// <summary>Lays the current snow on a chunk's ground, or takes it away.</summary>
        private void ApplySnow(Chunk chunk, bool force)
        {
            var d = chunk.data;
            if (d == null || chunk.terrainData == null) return;
            float cover = d.snowCatch != null ? SnowCoverNow : 0f;
            if (!force && cover == chunk.snowApplied) return;
            bool wasSnowy = chunk.snowApplied > 0f;
            chunk.snowApplied = cover;
            if (cover > 0f != wasSnowy) ShowSnowLayer(chunk, cover > 0f);
            if (cover <= 0f) { chunk.terrainData.SetAlphamaps(0, 0, d.alpha); return; }
            int ar = d.alpha.GetLength(0);
            if (snowBuffer == null || snowBuffer.GetLength(0) != ar) snowBuffer = new float[ar, ar, 4];
            WorldChunkGenerator.Snowed(d.alpha, d.snowCatch, cover, snowBuffer);
            chunk.terrainData.SetAlphamaps(0, 0, snowBuffer);
        }

        /// <summary>The chunk's own copy of the gravel layer turns into snow (or back), keeping the world-space tiling.</summary>
        private void ShowSnowLayer(Chunk chunk, bool snow)
        {
            int i = TerrainSurface.GravelLayer;
            var layers = chunk.terrainLayers;
            if (layers == null || i >= layers.Length || layers[i] == null || settings.snowLayer == null) return;
            var src = snow ? settings.snowLayer : settings.terrainLayers[i];
            var l = layers[i];
            l.diffuseTexture = src.diffuseTexture;
            l.normalMapTexture = src.normalMapTexture;
            l.maskMapTexture = src.maskMapTexture;
            l.normalScale = src.normalScale;
            l.smoothness = src.smoothness;
            l.metallic = src.metallic;
            l.tileSize = src.tileSize;
            l.tileOffset = TerrainLayerTiling.GetAlignedOffset(new Vector2(chunk.data.origin.x, chunk.data.origin.z), src.tileSize, src.tileOffset);
            l.name = src.name + "_Chunk"; // TerrainSurface.IsSnowy goes by the name
            chunk.terrainData.terrainLayers = layers;
            var look = new MaterialPropertyBlock();
            look.SetFloat(SnowSlotId, snow ? 1f : 0f);
            chunk.root.GetComponent<Terrain>().SetSplatMaterialPropertyBlock(look);
        }

        private void BuildLayers(Chunk chunk)
        {
            var d = chunk.data;
            var td = chunk.terrainData;
            ApplySnow(chunk, force: true);

            td.SetDetailResolution(settings.detailResolution, settings.detailPatch);
            td.detailPrototypes = detailPrototypes;
            td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            for (int b = 0; b < d.details.Length; b++)
                if (d.details[b] != null) td.SetDetailLayer(0, 0, b, d.details[b]);
            GrassClearer.ApplyAll(chunk.root.GetComponent<Terrain>());
            WornGround.ApplyAll(chunk.root.GetComponent<Terrain>());
            td.wavingGrassStrength = 0.25f; td.wavingGrassAmount = 0.3f; td.wavingGrassSpeed = 0.4f;
            td.wavingGrassTint = new Color(0.8f, 0.8f, 0.7f);

            td.treePrototypes = treePrototypes;
            Replant(chunk);

            var radii = new float[treePrototypes.Length];
            var barks = new BarkProfile[treePrototypes.Length];
            for (int i = 0; i < radii.Length; i++)
            {
                barks[i] = treePrototypes[i].prefab.GetComponent<BarkProfile>();
                var trunk = treePrototypes[i].prefab.GetComponent<CapsuleCollider>();
                radii[i] = trunk != null ? trunk.radius : 0f;
            }
            if (!broken.TryGetValue(chunk.coord, out var perTree)) broken[chunk.coord] = perTree = new Dictionary<int, int>();
            chunk.root.AddComponent<TreeBranches>().Init(settings, GameSession.Seed, d, radii, barks, perTree, FelledIn(chunk.coord), () => Replant(chunk));
        }

        /// <summary>Puts the chunk's standing trees on its terrain (all but the felled ones; tree ids stay those of the generator).</summary>
        private void Replant(Chunk chunk)
        {
            var d = chunk.data;
            if (treePrototypes.Length > 0)
            {
                var gone = FelledIn(chunk.coord);
                chunk.terrainData.SetTreeInstances(gone.Count == 0 ? d.trees : d.trees.Where((t, i) => !gone.Contains(i)).ToArray(), true);
            }
            // The terrain collider only picks up changed trunks when it is switched off and on.
            var ground = chunk.root.GetComponent<TerrainCollider>();
            ground.enabled = false;
            ground.enabled = true;
            farLand.TreesChanged(chunk.coord);
        }

        private HashSet<int> FelledIn(Vector2Int c)
        {
            if (!felled.TryGetValue(c, out var set)) felled[c] = set = new HashSet<int>();
            return set;
        }

        private void BuildObjects(Chunk chunk)
        {
            var d = chunk.data;
            var root = chunk.root.transform;
            Transform Group(string name)
            {
                var g = new GameObject(name).transform;
                g.SetParent(root, false);
                return g;
            }
            var rocks = Group("Rocks");
            chunk.plants = Group("Plants");
            chunk.pickups = Group("Pickups");
            ignoreRoots.Add(chunk.plants);
            ignoreRoots.Add(chunk.pickups);
            chunk.loose = new LooseItems(chunk.coord);
            taken.TryGetValue(chunk.coord, out var gone);

            foreach (var o in d.objects)
            {
                if (o.kind == GroundObjectKind.Stick || o.kind == GroundObjectKind.Stone || o.kind == GroundObjectKind.Flint || o.kind == GroundObjectKind.Obsidian || o.kind == GroundObjectKind.Shell) { chunk.loose.Add(o); continue; }
                GameObject prefab = null;
                Transform parent = null;
                switch (o.kind)
                {
                    case GroundObjectKind.Rock: prefab = RockPrefab(o.variant); parent = rocks; break;
                    case GroundObjectKind.Bush: prefab = settings.bushPrefab; parent = chunk.plants; break;
                    case GroundObjectKind.Hazelnut: prefab = settings.hazelnutPrefab; parent = chunk.plants; break;
                    case GroundObjectKind.Deadwood: prefab = settings.deadwoodPrefab; parent = chunk.plants; break;
                    case GroundObjectKind.TallGrass: prefab = settings.tallGrassPrefab; parent = chunk.plants; break;
                    case GroundObjectKind.Mud: prefab = settings.mudPrefab; parent = chunk.plants; break;
                    case GroundObjectKind.Nettle: prefab = settings.nettlePrefab; parent = chunk.plants; break;
                    case GroundObjectKind.Reeds: prefab = settings.reedsPrefab; parent = chunk.plants; break;
                    case GroundObjectKind.Pondweed: prefab = settings.pondweedPrefab; parent = chunk.plants; break;
                    case GroundObjectKind.Cattail: prefab = settings.cattailPrefab; parent = chunk.plants; break;
                    case GroundObjectKind.Flower: prefab = o.variant < settings.flowerPrefabs.Length ? settings.flowerPrefabs[o.variant] : null; parent = chunk.plants; break;
                    case GroundObjectKind.FruitPlant: prefab = o.variant < settings.fruitPrefabs.Length ? settings.fruitPrefabs[o.variant] : null; parent = chunk.plants; break;
                    case GroundObjectKind.FallenTree: prefab = FallenTreePrefab(o.variant); parent = chunk.plants; break;
                }
                if (prefab == null) continue;
                bool pickup = prefab.GetComponent<WorldItem>() != null;
                if (pickup && gone != null && gone.Contains(o.id)) continue;
                var rot = Quaternion.Euler(o.tiltX, o.yaw, o.tiltZ);
                var g = Instantiate(prefab, o.position, rot, parent);
                if (o.scale != 1f) g.transform.localScale = Vector3.one * o.scale;
                if (pickup)
                {
                    chunk.items.Add((o.id, g));
                    var wi = g.GetComponent<WorldItem>();
                    wi.worldChunk = chunk.coord; wi.worldId = o.id;
                }
                var plant = g.GetComponentInChildren<Harvestable>(true);
                if (plant != null) AddPlant(chunk, o.id, plant);
            }

            if (d.minHeight < settings.waterLevel) BuildWater(chunk);
            if (d.hotSpring.HasValue && settings.hotSpringPrefab != null)
            {
                var c = d.hotSpring.Value;
                Instantiate(settings.hotSpringPrefab, new Vector3(c.x, c.y - settings.hotSpringWaterDrop, c.z),
                    Quaternion.Euler(0f, WorldChunkGenerator.Hash(Noise.Seed, d.cx, d.cz, 78) % 360, 0f), rocks);
            }
            if (d.cave.HasValue && settings.cavePrefab != null)
            {
                var cave = Instantiate(settings.cavePrefab, d.cave.Value, Quaternion.Euler(0f, d.caveYaw, 0f), rocks).GetComponent<Cave>();
                if (cave != null) cave.Init(settings, $"{d.cx},{d.cz}", Caves.IsDen(Noise.Seed, settings, d.cx, d.cz), Caves.HasArt(Noise.Seed, settings, d.cx, d.cz));
            }
        }

        /// <summary>Winter turns every water surface to ice you can walk on; spring melts it again.</summary>
        private void SetIce(bool frozen)
        {
            iceShown = frozen;
            if (!frozen) IceHoles.Clear();
            foreach (var c in chunks.Values) ShowIce(c);
            areaChanged = true; // animals may cross the ice
        }

        /// <summary>A broken hole: dark open water over the ice.</summary>
        private GameObject HoleLook(Vector3 p)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "IceHole";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = new Vector3(p.x, RiverWater.Level + 0.01f, p.z);
            go.transform.localScale = new Vector3(settings.iceHoleRadius * 2f, 0.005f, settings.iceHoleRadius * 2f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = settings.waterMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Blows on the ice: enough of them near one spot break a hole (shared with the other players).</summary>
        public void HitIce(Vector3 point, float damage)
        {
            if (!RiverWater.Frozen || !IceHoles.Hit(point, damage, settings.iceBreakDamage)) return;
            double until = GameClock.TotalHours + settings.iceHoleRefreezeHours;
            IceHoles.Add(point, until);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.HitHard, point);
            GameEvents.Message(Loc.Get("msg.ice.broken"));
            GameEvents.WorldChanged(new WorldChange { kind = "ice", position = point, hour = until });
        }

        private void ShowIce(Chunk c)
        {
            if (c.water == null) return;
            c.water.sharedMaterial = iceShown && settings.iceMaterial != null ? settings.iceMaterial : settings.waterMaterial;
            c.ice.enabled = iceShown;
        }

        private GameObject FallenTreePrefab(int variant)
        {
            int n = 0;
            foreach (var t in settings.treePrefabs) if (t != null) n++;
            if (n == 0) return null;
            int k = variant % n;
            foreach (var t in settings.treePrefabs) if (t != null && k-- == 0) return t;
            return null;
        }

        private GameObject RockPrefab(int variant)
        {
            int n = 0;
            foreach (var r in settings.rockPrefabs)
                if (r != null && n++ == variant) return r;
            foreach (var r in settings.rockPrefabs) if (r != null) return r;
            return null;
        }

        /// <summary>
        /// The water surface of a chunk at the world water level: a grid on the height samples, only where the ground
        /// lies near or under the water (the terrain hides the rest). Each corner carries the river current and the
        /// depth for the water shader.
        /// </summary>
        private void BuildWater(Chunk chunk)
        {
            var go = new GameObject("Water") { layer = WaterLayer };
            go.transform.SetParent(chunk.root.transform, false);
            go.transform.localPosition = new Vector3(0f, settings.waterLevel + Weather.FloodRise, 0f);

            float s = Size;
            var mesh = new Mesh { name = "SM_Water_Chunk" };
            BuildWaterGrid(chunk.data, settings.waterLevel, mesh);
            chunk.waterMesh = mesh;
            chunk.waterRoot = go.transform;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = settings.waterMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;

            // Thin trigger at the surface so the player can aim at the water to drink.
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(s * 0.5f, -0.1f, s * 0.5f);
            box.size = new Vector3(s, 0.2f, s);
            go.AddComponent<RiverWater>();

            // Solid ice in winter, on the default layer so feet, animals and dropped things stand on it.
            var ice = new GameObject("Ice");
            ice.transform.SetParent(go.transform, false);
            var solid = ice.AddComponent<BoxCollider>();
            ice.AddComponent<IceSheet>();
            solid.center = new Vector3(s * 0.5f, -0.15f, s * 0.5f);
            solid.size = new Vector3(s, 0.3f, s);
            chunk.water = r;
            chunk.ice = solid;
            ShowIce(chunk);
        }

        /// <summary>Grid of the water surface: UV0 tiles every 10 m (ice), UV1 = current x, z (m/s) and 1 - depth / 4.</summary>
        public static void BuildWaterGrid(ChunkData d, float level, Mesh mesh)
        {
            int n = d.res;                       // samples per side; sample i sits at (i - 1) in the ext arrays
            float sp = d.spacing;
            var verts = new Vector3[n * n];
            var uv0 = new Vector2[n * n];
            var info = new Vector3[n * n];
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    int i = z * n + x;
                    float wx = d.origin.x + x * sp, wz = d.origin.z + z * sp;
                    verts[i] = new Vector3(x * sp, 0f, z * sp);
                    uv0[i] = new Vector2(wx / 10f, wz / 10f);
                    float depth = level - d.heightsExt[z + 1, x + 1];
                    var f = d.FlowAt(wx, wz);
                    info[i] = new Vector3(f.x, f.z, 1f - depth / 4f);
                }
            var tris = new List<int>();
            // a quad is kept when any corner is less than this far above the water (its edge meets the bank)
            float above = 0.4f + (Weather.Settings != null ? Weather.Settings.floodRise : 0f); // flood margin
            for (int z = 0; z < n - 1; z++)
                for (int x = 0; x < n - 1; x++)
                {
                    float h = Mathf.Min(Mathf.Min(d.heightsExt[z + 1, x + 1], d.heightsExt[z + 1, x + 2]),
                                        Mathf.Min(d.heightsExt[z + 2, x + 1], d.heightsExt[z + 2, x + 2]));
                    if (h > level + above) continue;
                    int a = z * n + x;
                    tris.Add(a); tris.Add(a + n); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(a + n); tris.Add(a + n + 1);
                }
            mesh.vertices = verts;
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, info);
            mesh.SetTriangles(tris, 0);
            mesh.normals = Enumerable.Repeat(Vector3.up, verts.Length).ToArray();
            mesh.RecalculateBounds();
        }

        // =====================================================================
        // Showing, hiding, forgetting
        // =====================================================================

        private void Show(Chunk chunk)
        {
            chunk.root.SetActive(true);
            foreach (var rb in chunk.frozen) if (rb != null) rb.isKinematic = false;
            chunk.frozen.Clear();
            areaChanged = true;
        }

        private void Hide(Chunk chunk)
        {
            RememberTaken(chunk);
            // Loose physics objects (a dropped bag, a thrown spear) would fall through once the ground is gone: hold them still.
            if (chunk.data != null)
            {
                var center = chunk.data.origin + new Vector3(Size * 0.5f, settings.terrainHeight * 0.5f, Size * 0.5f);
                var half = new Vector3(Size * 0.5f, settings.terrainHeight * 0.5f + 50f, Size * 0.5f);
                foreach (var col in Physics.OverlapBox(center, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                {
                    var rb = col.attachedRigidbody;
                    if (rb == null || rb.isKinematic || chunk.frozen.Contains(rb)) continue;
                    rb.isKinematic = true;
                    chunk.frozen.Add(rb);
                }
            }
            chunk.root.SetActive(false);
            areaChanged = true;
        }

        private void RememberTaken(Chunk chunk)
        {
            for (int i = chunk.items.Count - 1; i >= 0; i--)
            {
                var (id, go) = chunk.items[i];
                if (go != null) continue;
                TakenIn(chunk.coord).Add(id);
                chunk.items.RemoveAt(i);
            }
        }

        // Another player changed the world: the same change here.
        private void ApplyRemote(WorldChange w)
        {
            var c = new Vector2Int(w.chunkX, w.chunkY);
            switch (w.kind)
            {
                case "take":
                    TakenIn(c).Add(w.id);
                    if (!chunks.TryGetValue(c, out var chunk)) return;
                    chunk.loose?.Remove(w.id, loosePool);
                    for (int i = chunk.items.Count - 1; i >= 0; i--)
                        if (chunk.items[i].Item1 == w.id) { if (chunk.items[i].Item2 != null) Destroy(chunk.items[i].Item2); chunk.items.RemoveAt(i); }
                    return;
                case "ice":
                    IceHoles.Add(w.position, w.hour);
                    return;
                case "fell":
                    // a loaded chunk shows the fall; one that is away just remembers
                    if (chunks.TryGetValue(c, out var at) && at.root.TryGetComponent<TreeBranches>(out var trees)) trees.Fell(w.id, w.position);
                    else FelledIn(c).Add(w.id);
                    return;
                case "branch":
                    if (!broken.TryGetValue(c, out var perTree)) broken[c] = perTree = new Dictionary<int, int>();
                    perTree.TryGetValue(w.id, out int gone);
                    perTree[w.id] = Mathf.Max(gone, w.a);
                    return;
                case "plant":
                case "nettle":
                    foreach (var col in Physics.OverlapSphere(w.position, 0.4f, ~0, QueryTriggerInteraction.Collide))
                    {
                        var plant = col.GetComponentInParent<Harvestable>();
                        if (plant != null && w.kind == "plant") { plant.Restore(new PlantSave { harvestsLeft = w.a, emptySinceHour = w.hour }); return; }
                        var nettle = col.GetComponentInParent<NettlePatch>();
                        if (nettle != null && w.kind == "nettle") { nettle.ApplyRemote(w.a, w.b, w.hour); return; }
                    }
                    return;
            }
        }

        private HashSet<int> TakenIn(Vector2Int c)
        {
            if (!taken.TryGetValue(c, out var set)) taken[c] = set = new HashSet<int>();
            return set;
        }

        /// <summary>Sticks and stones appear around the player and return to the pool behind them.</summary>
        private void SyncLooseItems(Vector3 pos, int budget)
        {
            float show = settings.looseItemRadius, hide = show + LooseHideMargin;
            foreach (var chunk in chunks.Values)
            {
                if (chunk.stage != Stage.Done || chunk.loose == null) continue;
                if (!chunk.loose.AnyLive && DistanceTo(pos, chunk.coord) > show) continue;
                chunk.loose.Sync(pos, show, hide, chunk.pickups, loosePool, TakenIn(chunk.coord), ref budget);
            }
        }

        private void Forget(Chunk chunk)
        {
            if (chunk.stage == Stage.Done) RememberTaken(chunk);
            RememberPlants(chunk);
            chunk.loose?.ReleaseAll(loosePool, TakenIn(chunk.coord));
            chunk.loose = null;
            foreach (var rb in chunk.frozen) if (rb != null) rb.isKinematic = false;
            DestroyChunkObjects(chunk);
            chunks.Remove(chunk.coord);
        }

        private void DestroyChunkObjects(Chunk chunk)
        {
            ignoreRoots.Remove(chunk.plants);
            ignoreRoots.Remove(chunk.pickups);
            if (chunk.root != null) Destroy(chunk.root);
            if (chunk.terrainData != null) Destroy(chunk.terrainData);
            if (chunk.terrainLayers != null)
            {
                foreach (var layer in chunk.terrainLayers)
                    if (layer != null) Destroy(layer);
            }
            if (chunk.waterMesh != null) Destroy(chunk.waterMesh);
            chunk.root = null; chunk.terrainData = null; chunk.terrainLayers = null; chunk.waterMesh = null; chunk.data = null;
        }

        // =====================================================================
        // Questions other systems ask
        // =====================================================================

        private ChunkData DataAt(float x, float z)
        {
            var c = new Vector2Int(Mathf.FloorToInt(x / Size), Mathf.FloorToInt(z / Size));
            return chunks.TryGetValue(c, out var chunk) ? chunk.data : null;
        }

        /// <summary>The terrain of the chunk under a point, if that chunk is built.</summary>
        public Terrain TerrainAt(Vector3 p)
        {
            var c = new Vector2Int(Mathf.FloorToInt(p.x / Size), Mathf.FloorToInt(p.z / Size));
            return chunks.TryGetValue(c, out var chunk) && chunk.stage == Stage.Done && chunk.root != null
                ? chunk.root.GetComponent<Terrain>() : null;
        }

        /// <summary>Ground height (m) at a point: from a generated chunk when there is one, else from the noise.</summary>
        public float GroundHeight(Vector3 p)
        {
            var d = DataAt(p.x, p.z);
            return d != null ? d.HeightAt(p.x, p.z) : Noise.Height(p.x, p.z);
        }

        /// <summary>Whether a tree trunk stands within a radius of a point (physics cannot tell trunks from ground).</summary>
        public bool TreeWithin(Vector3 p, float radius)
        {
            foreach (var chunk in chunks.Values)
            {
                var d = chunk.data;
                if (d == null || DistanceTo(p, chunk.coord) > radius + 1f) continue;
                foreach (var t in d.trees)
                {
                    float dx = d.origin.x + t.position.x * Size - p.x, dz = d.origin.z + t.position.z * Size - p.z;
                    var trunk = treePrototypes[t.prototypeIndex].prefab.GetComponent<CapsuleCollider>();
                    float reach = radius + (trunk != null ? trunk.radius * t.widthScale : 0f);
                    if (dx * dx + dz * dz < reach * reach) return true;
                }
            }
            return false;
        }

        /// <summary>The standing tree nearest a point, within a radius (generated chunks only).</summary>
        public bool TryNearestTree(Vector3 p, float radius, out Vector3 basePos, out float trunkRadius, out float height)
        {
            basePos = default; trunkRadius = height = 0f;
            float best = radius * radius;
            bool found = false;
            foreach (var chunk in chunks.Values)
            {
                var d = chunk.data;
                if (d == null || DistanceTo(p, chunk.coord) > radius + 1f) continue;
                var gone = FelledIn(chunk.coord);
                for (int i = 0; i < d.trees.Length; i++)
                {
                    if (gone != null && gone.Contains(i)) continue;
                    var t = d.trees[i];
                    float x = d.origin.x + t.position.x * Size, z = d.origin.z + t.position.z * Size;
                    float sq = (x - p.x) * (x - p.x) + (z - p.z) * (z - p.z);
                    if (sq >= best) continue;
                    best = sq;
                    found = true;
                    var trunk = treePrototypes[t.prototypeIndex].prefab.GetComponent<CapsuleCollider>();
                    basePos = new Vector3(x, d.HeightAt(x, z), z);
                    trunkRadius = (trunk != null ? trunk.radius : 0.3f) * t.widthScale;
                    height = (trunk != null ? trunk.height : 6f) * t.heightScale;
                }
            }
            return found;
        }

        /// <summary>Nearest point of flowing river water within a distance, using the generated chunks only (cheap).</summary>
        public bool TryFindNearestRiver(Vector3 from, float maxDistance, out Vector3 point)
        {
            const float step = 4f;
            float best = maxDistance * maxDistance;
            point = default;
            bool found = false;
            int n = Mathf.CeilToInt(maxDistance / step);
            for (int iz = -n; iz <= n; iz++)
                for (int ix = -n; ix <= n; ix++)
                {
                    float x = from.x + ix * step, z = from.z + iz * step;
                    float dsq = (x - from.x) * (x - from.x) + (z - from.z) * (z - from.z);
                    if (dsq >= best) continue;
                    var d = DataAt(x, z);
                    if (d == null) continue;
                    if (d.RiverDistanceAt(x, z) > settings.riverHalfWidth || d.HeightAt(x, z) > settings.waterLevel) continue;
                    best = dsq;
                    point = new Vector3(x, settings.waterLevel, z);
                    found = true;
                }
            return found;
        }

        private static Color MultiplyRgb(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a);
    }
}
