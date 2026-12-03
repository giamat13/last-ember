using UnityEngine;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Survival;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>
    /// Fishing with a rod: E on the water casts, a twig float waits on the surface, it goes under on a bite
    /// and E within the strike window lands a fish of this season. E before the bite pulls the line out.
    /// Not saved: a loaded game starts with the line in.
    /// </summary>
    public class FishingSystem : MonoBehaviour
    {
        private readonly FishingCast cast = new FishingCast();
        private PlayerContext ctx;
        private FishingSettings settings;
        private FishSpawner spawner;
        private FishDefinition hooked;
        private Transform bobber;
        private LineRenderer line;
        private Vector3 floatPoint;
        private int castFrame;
        private int groundMask;

        public bool Active => cast.State != FishingState.Idle;

        public static bool IsRod(ItemDefinition item) => item != null && item.toolType == ToolType.FishingRod;

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            settings = GetComponent<PlayerInventory>().Database.Fishing;
            groundMask = ~LayerMask.GetMask("Water", "Player", "FirstPerson", "Animal");
        }

        public bool CanCast => !Active && IsRod(ctx.HeldItem) && !ctx.Motor.IsSwimming && RiverWater.HasWater;

        /// <summary>Cast toward where the player looks, past the bank if the water there is deep enough.</summary>
        public void TryCast(Vector3 waterPoint)
        {
            if (!CanCast) return;
            var cam = ctx.Camera.transform;
            var flat = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            floatPoint = new Vector3(waterPoint.x, RiverWater.Level, waterPoint.z);
            float reach = settings.castRange - Vector3.Distance(Flat(cam.position), Flat(floatPoint));
            if (reach > 0f)
            {
                var far = floatPoint + flat * reach;
                if (!Physics.Raycast(far + Vector3.up * 5f, Vector3.down, out var g, 20f, groundMask, QueryTriggerInteraction.Ignore)
                    || g.point.y < RiverWater.Level - 0.2f)
                    floatPoint = far;
            }

            if (spawner == null) spawner = FindAnyObjectByType<FishSpawner>();
            hooked = spawner != null ? FishSpawner.PickSpecies(spawner.Species, GameClock.Season, Random.value, RiverWater.IsLakeAt(floatPoint)) : null;
            // Nothing swims this season: the float just sits there.
            float delay = hooked != null ? Random.Range(settings.biteSeconds.x, settings.biteSeconds.y) : float.PositiveInfinity;
            cast.Cast(delay, settings.strikeWindow);
            castFrame = Time.frameCount;
            ShowLine(true);
            PlayerAudio.Play(PlayerAudio.Sfx.Swing, 0.4f);
            PlayerAudio.PlayNamedAt("step_water", floatPoint, 0.25f);
            if (ctx.Bag.Inventory.WearSlot(ctx.Equipment.SelectedSlot)) GameEvents.Message(Loc.Get("msg.rodbroke"));
        }

        private void Update()
        {
            if (!Active) return;
            bool lost = !IsRod(ctx.HeldItem) || ctx.Motor.IsSwimming || ctx.Vitals.IsDead
                || Vector3.Distance(Flat(transform.position), Flat(floatPoint)) > settings.leaveDistance;
            if (lost) { cast.Strike(); ShowLine(false); return; }

            if (!ctx.InputBlocked && Time.frameCount != castFrame && ctx.Controls.Interact.WasPressedThisFrame())
            {
                bool caught = cast.Strike();
                ShowLine(false);
                if (caught) Land();
                return;
            }

            switch (cast.Tick(Time.deltaTime))
            {
                case FishingEvent.Bite:
                    PlayerAudio.PlayNamedAt("step_water", floatPoint, 0.5f);
                    GameEvents.Message(Loc.Get("msg.fishbite"));
                    break;
                case FishingEvent.Escaped:
                    ShowLine(false);
                    GameEvents.Message(Loc.Get("msg.fishescaped"), MessageKind.Denied);
                    GameEvents.SkillPractice(Skill.Gathering, "fish", 0.5f, true);
                    return;
            }
            UpdateLine();
        }

        private void Land()
        {
            var item = hooked.item;
            int n = Random.value < ctx.Skills.Model.ExtraYieldChance ? 2 : 1;
            int given = ctx.Bag.Give(item, n);
            if (given < n)
                WorldItem.Spawn(new ItemStack(item, n - given, GameClock.TotalHours), transform.position + transform.forward * 0.6f + Vector3.up * 0.3f, Quaternion.identity);
            PlayerAudio.PlayNamedAt("step_water", floatPoint, 0.7f);
            GameEvents.Message(Loc.Format("msg.fishcaught", item.displayName));
            GameEvents.SkillPractice(Skill.Gathering, "fish", settings.catchXp);
        }

        private Transform tipOf;
        private Vector3 tipLocal;

        /// <summary>The rod's tip on the model in the hand: the vertex farthest from the butt (the mesh origin).</summary>
        private Vector3 RodTip()
        {
            var held = ctx.Equipment.HeldVisual;
            var mf = held != null ? held.GetComponentInChildren<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null)
            {
                var cam = ctx.Camera.transform;
                return cam.position + cam.forward * 1.7f + cam.up * 0.5f;
            }
            if (tipOf != mf.transform)
            {
                tipOf = mf.transform;
                tipLocal = Vector3.zero;
                foreach (var v in mf.sharedMesh.vertices)
                    if (v.sqrMagnitude > tipLocal.sqrMagnitude) tipLocal = v;
            }
            return mf.transform.TransformPoint(tipLocal);
        }

        private void UpdateLine()
        {
            float dip = cast.State == FishingState.Bite ? settings.biteDip * (0.6f + 0.4f * Mathf.Sin(Time.time * 20f)) : 0f;
            float bob = Mathf.Sin(Time.time * 1.7f) * 0.008f;
            bobber.position = floatPoint + Vector3.up * (bob - dip);
            line.SetPosition(0, RodTip());
            line.SetPosition(1, bobber.position);
        }

        private void ShowLine(bool on)
        {
            if (on && bobber == null) BuildLine();
            if (bobber == null) return;
            bobber.gameObject.SetActive(on);
            line.enabled = on;
            if (on) UpdateLine();
        }

        /// <summary>The float is a short twig (the stick model, scaled down); the line a thin dark string.</summary>
        private void BuildLine()
        {
            var go = new GameObject("FishingFloat");
            var stick = ctx.Bag.Database.Get("stick");
            var src = stick != null && stick.worldPrefab != null ? stick.worldPrefab.GetComponentInChildren<MeshFilter>() : null;
            if (src != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = src.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = src.GetComponent<MeshRenderer>().sharedMaterials;
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                go.transform.localScale = Vector3.one * settings.floatScale;
            }
            bobber = go.transform;
            line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = settings.lineWidth;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = settings.lineColor };
        }

        private void OnDestroy()
        {
            if (bobber != null) Destroy(bobber.gameObject);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
