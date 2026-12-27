using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.Survival;
using LastEmber.World;

namespace LastEmber.Building
{
    /// <summary>
    /// Placing structures: a see-through ghost follows your gaze, green where it fits and red where it doesn't.
    /// Mouse wheel rotates, LMB places (uses up the materials), RMB cancels.
    /// </summary>
    public class BuildMode : MonoBehaviour, ISaveParticipant
    {
        [SerializeField] private Material ghostValid;
        [SerializeField] private Material ghostInvalid;
        [SerializeField] private float maxDistance = 4.5f;
        [SerializeField] private float minDistance = 1.2f;
        [SerializeField] private float maxSlopeDegrees = 28f;
        [SerializeField] private float rotateStepDegrees = 15f;
        [SerializeField] private LayerMask groundMask = ~0;

        private PlayerContext ctx;
        private CraftingSystem crafting;
        private RecipeDefinition recipe;
        private GameObject ghost;
        private Renderer[] ghostRenderers;
        private float yaw;
        private bool valid;
        private Vector3 placePos;
        private Bounds footprint;
        private int startedFrame;
        private GameObject moving; // the tribe store being carried to a new place, else null
        private string shape; // packed drawing while placing stones in a shape, else null

        public bool Active => recipe != null;
        public RecipeDefinition Recipe => recipe;

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            crafting = GetComponent<CraftingSystem>();
            if (crafting != null) crafting.StartPlacing = Begin;
        }

        private void OnEnable() { SaveService.Register(this); GameEvents.OnRemoteStructureBuilt += Load; }
        private void OnDisable() { SaveService.Unregister(this); GameEvents.OnRemoteStructureBuilt -= Load; }

        public void Capture(SaveData data)
        {
            foreach (var e in PlacedStructures.All)
            {
                var t = e.Instance.transform;
                var s = new StructureSave { recipe = e.RecipeId, position = t.position, yaw = t.eulerAngles.y, by = e.By };
                if (e.Instance.TryGetComponent<StoneShape>(out var stones)) { s.shape = stones.Packed; s.shapeSize = stones.Size; }
                if (e.Instance.TryGetComponent<Campfire>(out var fire)) fire.Capture(s);
                if (e.Instance.TryGetComponent<SmokingRack>(out var rack)) rack.Capture(s);
                if (e.Instance.TryGetComponent<Basket>(out var basket)) basket.Capture(s);
                if (e.Instance.TryGetComponent<Trap>(out var trap)) trap.Capture(s);
                data.structures.Add(s);
            }
        }

        public void Restore(SaveData data)
        {
            PlacedStructures.Clear();
            foreach (var s in data.structures) Load(s);
        }

        private void Load(StructureSave s)
        {
            var world = LastEmber.World.WorldStreamer.Instance;
            if (world != null) s.position = world.OnNewGround(s.position, 0f);
            var placed = ctx.Bag.Database.Get(s.recipe);
            if (s.moved) GameEvents.HomeMoved(s.position);
            if (placed != null && placed.placedPrefab != null)
            {
                var b = Instantiate(placed.placedPrefab, s.position, Quaternion.Euler(0f, s.yaw, 0f));
                PlacedStructures.ApplyingRemote = true;
                try { b.GetComponent<Basket>().Restore(s, ctx.Bag.Database); }
                finally { PlacedStructures.ApplyingRemote = false; }
                return;
            }
            var r = ctx.Bag.Database.recipes.Find(x => x != null && x.id == s.recipe);
            if (r == null || r.buildPrefab == null) return;
            if (!string.IsNullOrEmpty(s.shape))
            {
                SpawnShape(r, s.shape, s.shapeSize, s.position, s.yaw, s.by);
                return;
            }
            var go = Spawn(r, s.position, s.yaw, s.by);
            if (go.TryGetComponent<Campfire>(out var fire)) fire.Restore(s);
            if (go.TryGetComponent<SmokingRack>(out var rack)) rack.Restore(s, ctx.Bag.Database);
            if (go.TryGetComponent<Basket>(out var store))
            {
                PlacedStructures.ApplyingRemote = true;
                try { store.Restore(s, ctx.Bag.Database); }
                finally { PlacedStructures.ApplyingRemote = false; }
            }
            // a guest's freshly placed trap arrives without a state: it starts like a new one
            if (go.TryGetComponent<Trap>(out var trap) && s.trapSince > 0.0) trap.Restore(s);
        }

        private static GameObject Spawn(RecipeDefinition r, Vector3 position, float heading, string by)
        {
            var go = Instantiate(r.buildPrefab, position, Quaternion.Euler(0f, heading, 0f));
            go.name = r.buildPrefab.name;
            PlacedStructures.Register(go, r.id, by);
            return go;
        }

        private GameObject SpawnShape(RecipeDefinition r, string packed, int size, Vector3 position, float heading, string by)
        {
            var stones = StoneShape.Create(packed, size, r.ingredients[0].item, ctx.Bag.Database.Progress, true);
            if (stones == null) return null;
            stones.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, heading, 0f));
            stones.Settle();
            PlacedStructures.Register(stones.gameObject, r.id, by);
            return stones.gameObject;
        }

        /// <summary>Carry a standing store (with what is in it) to a new place; it becomes home there.</summary>
        public void BeginMove(GameObject target)
        {
            if (target == null) return;
            foreach (var e in PlacedStructures.All)
            {
                if (e.Instance != target) continue;
                if (!PlacedStructures.MayTakeApart(GameSession.BuildsProtected(), e.By, GameSession.MyKey(), GameSession.CheatsAllowed()))
                {
                    GameEvents.Message(Loc.Get("msg.notyours"), MessageKind.Denied);
                    return;
                }
                var r = ctx.Bag.Database.recipes.Find(x => x != null && x.id == e.RecipeId);
                if (r == null || r.buildPrefab == null) return;
                BeginPlacing(r, null, 0);
                moving = target;
                return;
            }
        }

        public void Begin(RecipeDefinition r)
        {
            Cancel();
            if (r == null || r.buildPrefab == null) return;
            if (r.drawShape && r.ingredients.Count > 0)
            {
                // Ask for a shape first; an empty drawing places the plain structure.
                var stone = r.ingredients[0].item;
                int grid = ctx.Bag.Database.Progress.shapeGrid;
                GameEvents.StoneShapeRequested(grid, ctx.Bag.Inventory.Count(stone), cells =>
                {
                    bool any = CarvingPixels.Any(cells);
                    BeginPlacing(r, any ? CarvingPixels.Pack(cells) : null, grid);
                });
                return;
            }
            BeginPlacing(r, null, 0);
        }

        private void BeginPlacing(RecipeDefinition r, string packedShape, int size)
        {
            Cancel();
            recipe = r;
            shape = packedShape;
            startedFrame = Time.frameCount;
            yaw = ctx.transform.eulerAngles.y;
            if (shape != null)
            {
                var stones = StoneShape.Create(shape, size, r.ingredients[0].item, ctx.Bag.Database.Progress, false);
                if (stones == null) { Cancel(); return; }
                ghost = stones.gameObject;
                Destroy(stones);
            }
            else ghost = Instantiate(r.buildPrefab);
            ghost.name = "Ghost_" + r.id;
            foreach (var c in ghost.GetComponentsInChildren<Collider>()) Destroy(c);
            // Scripts first: URP's light data depends on the Light, so it has to go before it.
            foreach (var mb in ghost.GetComponentsInChildren<MonoBehaviour>()) Destroy(mb);
            foreach (var l in ghost.GetComponentsInChildren<Light>()) Destroy(l);
            foreach (var ps in ghost.GetComponentsInChildren<ParticleSystem>()) Destroy(ps.gameObject);
            foreach (var a in ghost.GetComponentsInChildren<AudioSource>()) Destroy(a);
            // Meshes only: particle renderers are destroyed at the end of this frame and must not be painted.
            ghostRenderers = ghost.GetComponentsInChildren<MeshRenderer>();
            footprint = ComputeBounds(shape != null ? ghost : r.buildPrefab);
            foreach (var rend in ghostRenderers) rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            PlayerEquipment.BuildModeActive = true;
        }

        public void Cancel()
        {
            if (ghost != null) Destroy(ghost);
            ghost = null;
            recipe = null;
            shape = null;
            moving = null;
            PlayerEquipment.BuildModeActive = false;
        }

        private static Bounds ComputeBounds(GameObject prefab)
        {
            var rs = prefab.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            b.center -= prefab.transform.position;
            return b;
        }

        private void Update()
        {
            if (!Active) return;
            var c = ctx.Controls;
            // Esc is handled by the UI root, which calls Cancel().
            if (ctx.Vitals.IsDead || c.Aim.WasPressedThisFrame()) { Cancel(); return; }

            float scroll = c.Scroll.WasPerformedThisFrame() ? c.Scroll.ReadValue<float>() : 0f; // once per bumper press
            if (scroll > 0.1f) yaw += rotateStepDegrees;
            else if (scroll < -0.1f) yaw -= rotateStepDegrees;

            UpdateGhost();

            if (c.Use.WasPressedThisFrame() && !ctx.InputBlocked && Time.frameCount > startedFrame + 1)
            {
                if (!valid) { GameEvents.Message(Loc.Get("msg.blocked"), MessageKind.Denied); return; }
                Place();
            }
        }

        private int ghostMask;

        private void UpdateGhost()
        {
            var cam = ctx.Camera.transform;
            valid = false;
            Vector3 pos = cam.position + Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized * 2.5f;
            Vector3 normal = Vector3.up;
            if (ghostMask == 0) ghostMask = ~LayerMask.GetMask("Player", "FirstPerson", "Animal"); // GetMask allocates
            int mask = groundMask & ghostMask;
            if (Physics.Raycast(cam.position, cam.forward, out var hit, maxDistance, mask, QueryTriggerInteraction.Ignore))
            {
                pos = hit.point; normal = hit.normal;
                valid = true;
            }
            else if (Physics.Raycast(pos + Vector3.up * 2f, Vector3.down, out var down, 5f, mask, QueryTriggerInteraction.Ignore))
            {
                pos = down.point; normal = down.normal;
                valid = true;
            }

            Vector3 flat = pos - ctx.transform.position; flat.y = 0f;
            if (flat.magnitude < minDistance) valid = false;
            valid = valid && Fits(recipe, footprint, pos, normal, yaw, mask);

            placePos = pos;
            ghost.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var m = valid ? ghostValid : ghostInvalid;
            foreach (var r in ghostRenderers)
            {
                if (r.sharedMaterial == m) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
            }
        }

        private bool Fits(RecipeDefinition r, Bounds size, Vector3 pos, Vector3 normal, float heading, int mask)
        {
            if (Vector3.Angle(normal, Vector3.up) > maxSlopeDegrees || RiverWater.BedDepthAt(pos) > 0.02f) return false;
            // Nothing solid inside the footprint (trees, rocks, other structures).
            Vector3 half = new Vector3(size.extents.x * 0.85f, 0.4f, size.extents.z * 0.85f);
            var overlaps = Physics.OverlapBox(pos + Vector3.up * 0.5f, half, Quaternion.Euler(0f, heading, 0f), mask, QueryTriggerInteraction.Ignore);
            // a shelter may go up over a bed already there
            bool roof = r.buildPrefab != null && r.buildPrefab.GetComponent<Shelter>() != null;
            foreach (var col in overlaps)
                if (!(col is TerrainCollider) && !(moving != null && col.transform.IsChildOf(moving.transform)) && !(roof && col.GetComponentInParent<FurBed>() != null)) return false;
            var world = WorldStreamer.Instance;
            return world == null || !world.TreeWithin(pos, Mathf.Max(half.x, half.z));
        }

        /// <summary>A place near a spot where one of your people can build this, by the same rules as yours.</summary>
        public bool FindSpot(RecipeDefinition r, Vector3 centre, Vector2 distance, out Vector3 pos, out float heading)
        {
            int mask = groundMask & ~LayerMask.GetMask("Player", "FirstPerson", "Animal");
            var size = ComputeBounds(r.buildPrefab);
            for (int i = 0; i < 12; i++)
            {
                heading = Random.value * 360f;
                pos = centre + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * Random.Range(distance.x, distance.y);
                if (!Physics.Raycast(pos + Vector3.up * 8f, Vector3.down, out var ground, 20f, mask, QueryTriggerInteraction.Ignore)) continue;
                pos = ground.point;
                if ((pos - ctx.transform.position).sqrMagnitude > 9f && Fits(r, size, pos, ground.normal, heading, mask)) return true; // not on top of you
            }
            pos = centre; heading = 0f;
            return false;
        }

        /// <summary>One of your people builds from their own bag.</summary>
        public bool BuildFrom(Inventory bag, RecipeDefinition r, Vector3 pos, float heading)
        {
            if (!RecipeBook.ConsumeIngredients(r, bag)) return false;
            Spawn(r, pos, heading, null);
            GameEvents.StructureBuilt(new StructureSave { recipe = r.id, position = pos, yaw = heading });
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Craft, pos);
            return true;
        }

        private void SetDown(RecipeDefinition r)
        {
            var from = moving.transform.position;
            moving.transform.SetPositionAndRotation(placePos, Quaternion.Euler(0f, yaw, 0f));
            var s = new StructureSave { recipe = r.id, position = placePos, yaw = yaw, by = GameSession.MyKey(), moved = true };
            moving.GetComponent<Basket>().Capture(s);
            // to the others it is taken away there and put up here
            GameEvents.StructureRemoved(r.id, from);
            GameEvents.StructureBuilt(s);
            GameEvents.HomeMoved(placePos);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Craft, placePos);
            GameEvents.Message(Loc.Get("msg.home.moved"), MessageKind.Event);
            Cancel();
        }

        private void Place()
        {
            var r = recipe;
            if (moving != null) { SetDown(r); return; }
            if (shape != null)
            {
                var stone = r.ingredients[0].item;
                int need = 0;
                foreach (Transform _ in ghost.transform) need++;
                if (ctx.Bag.Inventory.Count(stone) < need) { GameEvents.Message(Loc.Get("msg.fewstones"), MessageKind.Denied); Cancel(); return; }
                ctx.Bag.Inventory.Remove(stone, need);
                GameEvents.InventoryChanged();
                SpawnShape(r, shape, ctx.Bag.Database.Progress.shapeGrid, placePos, yaw, GameSession.MyKey());
                GameEvents.StructureBuilt(new StructureSave { recipe = r.id, position = placePos, yaw = yaw, by = GameSession.MyKey(), shape = shape, shapeSize = ctx.Bag.Database.Progress.shapeGrid });
            }
            else
            {
                if (!crafting.ConsumeForStructure(r)) { Cancel(); return; }
                var built = Spawn(r, placePos, yaw, GameSession.MyKey());
                GameEvents.StructureBuilt(new StructureSave { recipe = r.id, position = placePos, yaw = yaw, by = GameSession.MyKey() });
                if (built.TryGetComponent<TribeFire>(out var tribeFire)) tribeFire.Join(GameSession.MyKey());
            }
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Craft, placePos);
            GameEvents.Message(Loc.Format("msg.crafted", r.Title));
            GameEvents.ItemCrafted(r.id);
            Cancel();
        }
    }
}
