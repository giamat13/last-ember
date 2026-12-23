using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using LastEmber.Core;

namespace LastEmber.World
{
    /// <summary>
    /// The land beyond the chunks around the player, out to the horizon: the same hills, lakes and forests in simple shapes,
    /// finer close by and coarser far away. Every tree too far to be a real one is a flat picture of it. Nothing out there
    /// can be touched; when the player comes closer the real chunks take over in the same places.
    /// </summary>
    public sealed class FarLand : MonoBehaviour
    {
        /// <summary>The largest squares are chunks doubled this many times.</summary>
        private const int TopLevel = 5;
        /// <summary>Height samples along one side of a square, whatever its size.</summary>
        private const int Samples = 17;
        private const int JobsAtOnce = 2, PiecesPerJob = 6;
        private const float RepickDistance = 24f, UploadMs = 1f;
        private const int KeepHidden = 200;

        private static readonly int WaterId = Shader.PropertyToID("_LE_Water"), TreesId = Shader.PropertyToID("_LE_FarTrees"), HorizonId = Shader.PropertyToID("_LE_Horizon");

        /// <summary>A square of land (id = x, z in squares of its size, level) or the trees of one chunk (level -1).</summary>
        private sealed class Piece
        {
            public Vector3Int id;
            public bool queued, wanted, again;
            public GameObject go;
            public Mesh mesh;
            public float lastWanted;
        }

        private struct Shape
        {
            public Piece piece;
            public Vector3[] positions, normals;
            public Color32[] ground;
            public Vector4[] land;
            public int[] triangles;
        }

        private WorldStreamer world;
        private WorldGenSettings settings;
        private ChunkGenContext context;
        private readonly Dictionary<Vector3Int, Piece> pieces = new Dictionary<Vector3Int, Piece>();
        private readonly List<Vector3Int> picked = new List<Vector3Int>();
        private readonly List<Piece> waiting = new List<Piece>(), scratch = new List<Piece>();
        private readonly List<Task<List<Shape>>> jobs = new List<Task<List<Shape>>>();
        private readonly Queue<Shape> done = new Queue<Shape>();
        private Vector3 pickedFrom = Vector3.positiveInfinity;
        private bool stale = true, landReady;
        private static int[] squareTriangles;

        public void Init(WorldStreamer streamer, WorldGenSettings s, ChunkGenContext ctx)
        {
            world = streamer; settings = s; context = ctx;
            GameEvents.OnWorldAreaChanged += Stale;
            GameEvents.OnQualityChanged += Stale;
        }

        private void OnDestroy()
        {
            GameEvents.OnWorldAreaChanged -= Stale;
            GameEvents.OnQualityChanged -= Stale;
            foreach (var p in pieces.Values) if (p.mesh != null) Destroy(p.mesh);
        }

        private void Stale() => stale = true;

        /// <summary>The trees of a chunk changed (one was felled): draw them again.</summary>
        public void TreesChanged(Vector2Int chunk)
        {
            if (!pieces.TryGetValue(new Vector3Int(chunk.x, chunk.y, -1), out var p)) return;
            if (p.queued) p.again = !waiting.Contains(p);
            else { p.queued = true; waiting.Add(p); }
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            var q = QualityManager.Instance != null && QualityManager.Instance.HasProfiles ? QualityManager.Instance.Profile : null;
            if (cam == null || q == null || settings.farLandMaterial == null) return;
            float realTrees = Mathf.Min(q.treeDistance, QualityManager.Instance.ViewDistance);
            Shader.SetGlobalVector(WaterId, new Vector4(RiverWater.Level, RiverWater.Frozen ? 1f : 0f));
            Shader.SetGlobalVector(TreesId, new Vector4(realTrees, q.farTreeDistance, QualityManager.Instance.GrassDensity > 0f ? q.grassDistance : 0f));
            Shader.SetGlobalFloat(HorizonId, q.horizon);

            Vector3 eye = cam.transform.position;
            float moved = new Vector2(eye.x - pickedFrom.x, eye.z - pickedFrom.z).magnitude;
            if (stale || !(moved < RepickDistance))
            {
                if (!(moved < q.horizon * 0.25f)) landReady = false; // a jump: show each square as soon as it is there
                pickedFrom = eye; stale = false;
                Pick(eye, q.horizon, q.farTreeDistance);
            }
            TakeResults();
            StartJobs(eye);
        }

        // ---------- What is needed ----------

        /// <summary>
        /// The squares that cover the land around a point out to <paramref name="reach"/>: small ones near, big ones far, none
        /// where a real chunk is shown. x, z count squares of the size chunk x 2^level.
        /// </summary>
        public static void PickSquares(Vector3 eye, float chunk, float reach, float detail, float chunksReach, Func<Vector2Int, bool> shown, List<Vector3Int> into)
        {
            into.Clear();
            void Add(int level, int x, int z)
            {
                float size = chunk * (1 << level);
                float dx = Mathf.Max(0f, x * size - eye.x, eye.x - (x + 1) * size), dz = Mathf.Max(0f, z * size - eye.z, eye.z - (z + 1) * size);
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d > reach) return;
                if (level == 0) { if (!shown(new Vector2Int(x, z))) into.Add(new Vector3Int(x, z, 0)); return; }
                if (d > size * detail && d > chunksReach) { into.Add(new Vector3Int(x, z, level)); return; }
                for (int i = 0; i < 4; i++) Add(level - 1, x * 2 + (i & 1), z * 2 + (i >> 1));
            }
            float top = chunk * (1 << TopLevel);
            for (int z = Mathf.FloorToInt((eye.z - reach) / top); z <= Mathf.FloorToInt((eye.z + reach) / top); z++)
                for (int x = Mathf.FloorToInt((eye.x - reach) / top); x <= Mathf.FloorToInt((eye.x + reach) / top); x++) Add(TopLevel, x, z);
        }

        private void Pick(Vector3 eye, float horizon, float treeReach)
        {
            foreach (var p in pieces.Values) p.wanted = false;
            PickSquares(eye, settings.chunkSize, horizon, settings.farLandDetail, world.ChunksReach, world.IsShown, picked);
            foreach (var id in picked) Want(id);
            if (settings.farTreeMaterial != null)
            {
                float size = settings.chunkSize;
                int r = Mathf.CeilToInt(treeReach / size), cx = Mathf.FloorToInt(eye.x / size), cz = Mathf.FloorToInt(eye.z / size);
                for (int z = -r; z <= r; z++)
                    for (int x = -r; x <= r; x++)
                        if (x * x + z * z <= (r + 0.5f) * (r + 0.5f)) Want(new Vector3Int(cx + x, cz + z, -1));
            }
            waiting.RemoveAll(p => { if (p.wanted) return false; p.queued = false; return true; });
            // forget the squares left behind longest ago
            scratch.Clear();
            foreach (var p in pieces.Values) if (!p.wanted && !p.queued && (p.go == null || !p.go.activeSelf)) scratch.Add(p);
            if (scratch.Count <= KeepHidden) return;
            scratch.Sort((a, b) => a.lastWanted.CompareTo(b.lastWanted));
            for (int i = 0; i < scratch.Count - KeepHidden; i++)
            {
                pieces.Remove(scratch[i].id);
                if (scratch[i].go != null) Destroy(scratch[i].go);
                if (scratch[i].mesh != null) Destroy(scratch[i].mesh);
            }
        }

        private void Want(Vector3Int id)
        {
            if (!pieces.TryGetValue(id, out var p)) pieces.Add(id, p = new Piece { id = id });
            p.wanted = true;
            p.lastWanted = Time.unscaledTime;
            if (p.go == null && !p.queued) { p.queued = true; waiting.Add(p); }
        }

        // ---------- Building it, on worker threads ----------

        private float Size(Vector3Int id) => settings.chunkSize * (1 << Mathf.Max(0, id.z));

        private void StartJobs(Vector3 eye)
        {
            if (waiting.Count == 0 || jobs.Count >= JobsAtOnce || world.IsBusy) return;
            // land before trees, near before far
            float Order(Piece p)
            {
                float size = Size(p.id), dx = (p.id.x + 0.5f) * size - eye.x, dz = (p.id.y + 0.5f) * size - eye.z;
                return Mathf.Sqrt(dx * dx + dz * dz) + (p.id.z < 0 ? 10000f : 0f);
            }
            waiting.Sort((a, b) => Order(b).CompareTo(Order(a)));
            var noise = world.Noise; var s = settings; var ctx = context;
            while (waiting.Count > 0 && jobs.Count < JobsAtOnce)
            {
                var batch = new List<(Piece piece, TreeInstance[] trees, HashSet<int> felled)>();
                for (int i = 0; i < PiecesPerJob && waiting.Count > 0; i++)
                {
                    var p = waiting[waiting.Count - 1];
                    waiting.RemoveAt(waiting.Count - 1);
                    var c = new Vector2Int(p.id.x, p.id.y);
                    batch.Add(p.id.z >= 0 ? (p, null, null) : (p, world.TreesOf(c), world.FelledCopy(c)));
                }
                jobs.Add(Task.Run(() =>
                {
                    var made = new List<Shape>(batch.Count);
                    foreach (var (piece, trees, felled) in batch)
                        made.Add(piece.id.z >= 0 ? Land(noise, s, piece) : Trees(s, piece,
                            trees ?? WorldChunkGenerator.TreesFromAfar(noise, s, ctx, piece.id.x, piece.id.y), felled));
                    return made;
                }));
            }
        }

        private static Shape Land(WorldNoise noise, WorldGenSettings s, Piece piece)
        {
            float size = s.chunkSize * (1 << piece.id.z);
            var d = WorldChunkGenerator.Sketch(noise, s, new Vector3(piece.id.x * size, 0f, piece.id.y * size), size, Samples);
            const int n = Samples;
            var shape = new Shape { piece = piece, positions = new Vector3[n * n + 4 * n], normals = new Vector3[n * n + 4 * n], ground = new Color32[n * n + 4 * n], land = new Vector4[n * n + 4 * n] };
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    int i = z * n + x;
                    shape.positions[i] = new Vector3(x * d.spacing, d.heightsExt[z + 1, x + 1], z * d.spacing);
                    shape.normals[i] = new Vector3(d.heightsExt[z + 1, x] - d.heightsExt[z + 1, x + 2], 2f * d.spacing, d.heightsExt[z, x + 1] - d.heightsExt[z + 2, x + 1]).normalized;
                    shape.ground[i] = new Color(d.alpha[z, x, 0], d.alpha[z, x, 1], d.alpha[z, x, 2], d.alpha[z, x, 3]);
                    var l = (Color)d.land[i];
                    shape.land[i] = new Vector4(l.r, l.g, l.b, l.a);
                }
            // a rim hanging down around it hides the cracks between squares of different detail
            float rim = d.spacing * 0.6f + 2f;
            for (int side = 0; side < 4; side++)
                for (int k = 0; k < n; k++)
                {
                    int from = side == 0 ? k : side == 1 ? k * n + n - 1 : side == 2 ? (n - 1) * n + n - 1 - k : (n - 1 - k) * n, to = n * n + side * n + k;
                    shape.positions[to] = shape.positions[from] + Vector3.down * rim;
                    shape.normals[to] = shape.normals[from]; shape.ground[to] = shape.ground[from]; shape.land[to] = shape.land[from];
                }
            shape.triangles = squareTriangles ??= SquareTriangles();
            return shape;
        }

        private static int[] SquareTriangles()
        {
            const int n = Samples;
            var t = new List<int>();
            void Quad(int a, int b, int c, int e) { t.Add(a); t.Add(b); t.Add(c); t.Add(c); t.Add(b); t.Add(e); }
            for (int z = 0; z < n - 1; z++)
                for (int x = 0; x < n - 1; x++) Quad(z * n + x, (z + 1) * n + x, z * n + x + 1, (z + 1) * n + x + 1);
            for (int side = 0; side < 4; side++)
                for (int k = 0; k < n - 1; k++)
                {
                    int Edge(int i) => side == 0 ? i : side == 1 ? i * n + n - 1 : side == 2 ? (n - 1) * n + n - 1 - i : (n - 1 - i) * n;
                    int low = n * n + side * n + k;
                    Quad(low, Edge(k), low + 1, Edge(k + 1));
                }
            return t.ToArray();
        }

        /// <summary>Four corners per tree, all at its foot; the shader opens them into a picture that faces the eye.</summary>
        private static Shape Trees(WorldGenSettings s, Piece piece, TreeInstance[] trees, HashSet<int> felled)
        {
            int count = 0;
            for (int i = 0; i < trees.Length; i++) if ((felled == null || !felled.Contains(i)) && trees[i].prototypeIndex < s.farTreeFrames.Length) count++;
            var shape = new Shape { piece = piece, positions = new Vector3[count * 4], land = new Vector4[count * 4], triangles = new int[count * 6] };
            int n = 0;
            for (int i = 0; i < trees.Length; i++)
            {
                var t = trees[i];
                if ((felled != null && felled.Contains(i)) || t.prototypeIndex >= s.farTreeFrames.Length) continue;
                var frame = s.farTreeFrames[t.prototypeIndex];
                var foot = new Vector3(t.position.x * s.chunkSize, t.position.y * s.terrainHeight - frame.z * t.heightScale, t.position.z * s.chunkSize);
                for (int k = 0; k < 4; k++)
                {
                    shape.positions[n * 4 + k] = foot;
                    shape.land[n * 4 + k] = new Vector4(t.prototypeIndex * 4 + k, t.rotation / (Mathf.PI * 2f), frame.x * t.widthScale, frame.y * t.heightScale);
                }
                int v = n * 4, f = n * 6;
                shape.triangles[f] = v; shape.triangles[f + 1] = v + 1; shape.triangles[f + 2] = v + 2;
                shape.triangles[f + 3] = v + 2; shape.triangles[f + 4] = v + 1; shape.triangles[f + 5] = v + 3;
                n++;
            }
            return shape;
        }

        // ---------- Showing it ----------

        private void TakeResults()
        {
            for (int i = jobs.Count - 1; i >= 0; i--)
            {
                if (!jobs[i].IsCompleted) continue;
                if (jobs[i].IsFaulted) Debug.LogException(jobs[i].Exception.GetBaseException());
                else foreach (var s in jobs[i].Result) done.Enqueue(s);
                jobs.RemoveAt(i);
            }
            float until = Time.realtimeSinceStartup + UploadMs * 0.001f;
            while (done.Count > 0 && Time.realtimeSinceStartup < until) Upload(done.Dequeue());

            // new squares replace the old ones all at once, so no gap ever shows
            bool complete = true;
            foreach (var p in pieces.Values) if (p.wanted && p.id.z >= 0 && p.go == null) { complete = false; break; }
            if (complete) landReady = true;
            foreach (var p in pieces.Values)
            {
                if (p.go == null) continue;
                bool show = p.wanted;
                if (p.id.z >= 0 && !complete && landReady) show = p.go.activeSelf; // wait
                if (p.go.activeSelf != show) p.go.SetActive(show);
            }
        }

        private void Upload(Shape s)
        {
            var p = s.piece;
            p.queued = p.again;
            if (p.again) { p.again = false; waiting.Add(p); }
            bool land = p.id.z >= 0;
            if (p.go == null)
            {
                float size = Size(p.id);
                p.go = new GameObject(land ? "Land" : "Trees") { layer = QualityManager.FarLayer };
                p.go.SetActive(false);
                p.go.transform.SetParent(transform, false);
                p.go.transform.position = new Vector3(p.id.x * size, 0f, p.id.y * size);
                p.mesh = new Mesh { name = p.go.name };
                p.go.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                var r = p.go.AddComponent<MeshRenderer>();
                r.sharedMaterial = land ? settings.farLandMaterial : settings.farTreeMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            p.mesh.Clear();
            p.mesh.vertices = s.positions;
            if (land) { p.mesh.normals = s.normals; p.mesh.colors32 = s.ground; }
            p.mesh.SetUVs(0, s.land);
            p.mesh.SetTriangles(s.triangles, 0);
            // room for the crowns the shader raises, and for the water over low land
            var b = p.mesh.bounds;
            b.Encapsulate(b.max + Vector3.up * settings.farTreeRoom);
            if (land) b.Encapsulate(new Vector3(b.center.x, settings.waterLevel, b.center.z));
            else b.Expand(new Vector3(settings.farTreeRoom, 0f, settings.farTreeRoom));
            p.mesh.bounds = b;
        }
    }
}
