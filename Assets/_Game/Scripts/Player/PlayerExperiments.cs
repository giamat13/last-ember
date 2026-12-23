using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>
    /// What happens when the player tries things: striking pyrite throws sparks, stone on stone may knock off a
    /// flake, a sharp edge scratches hard surfaces, a stick spun on dry wood smokes, and a fire drill (#39) lights it.
    /// </summary>
    public class PlayerExperiments : MonoBehaviour
    {
        private const float SparkReach = 2.4f;
        private const string DrillId = "fire_drill";
        private float drilled;

        private PlayerContext ctx;
        private PlayerEquipment equipment;
        private ProgressSettings settings;
        private ParticleSystem sparks, smoke;
        private float rubbed, puff;

        /// <summary>Hint for the HUD while something can be tried, otherwise null.</summary>
        public string Prompt { get; private set; }

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            equipment = GetComponent<PlayerEquipment>();
            settings = GetComponent<PlayerInventory>().Database.Progress;
        }

        private void OnEnable() { if (equipment != null) equipment.Struck += Strike; }
        private void OnDisable() { if (equipment != null) equipment.Struck -= Strike; }

        private bool Flint(ItemDefinition item) => item != null && (item == settings.stone || item == settings.sharpStone);

        private void Strike(ItemDefinition held, RaycastHit hit)
        {
            var bag = ctx.Bag.Inventory;
            var col = hit.collider;
            var cam = ctx.Camera.transform;

            bool sparked = settings.pyrite != null
                && ((held == settings.pyrite && (bag.Has(settings.stone) || bag.Has(settings.sharpStone)))
                    || (Flint(held) && bag.Has(settings.pyrite)));
            if (sparked) Spark(col != null ? hit.point : cam.position + cam.forward * 0.7f + Vector3.down * 0.25f);

            if (col == null || col.attachedRigidbody != null) return;
            var surface = col.GetComponentInParent<SurfaceTag>();

            if (held != null && held == settings.stone && surface != null && surface.stone)
            {
                GameEvents.Cue(CueType.StrikeStone);
                GameEvents.SkillPractice(Skill.Hands, "knap", 1f, true);
                if (Random.value < settings.flakeChance && settings.sharpStone != null)
                {
                    bag.TakeSlot(equipment.SelectedSlot, 1);
                    WorldItem.Spawn(new ItemStack(settings.sharpStone, 1, GameClock.TotalHours), hit.point + hit.normal * 0.2f, Random.rotation);
                    GameEvents.Message(Loc.Get("msg.flake"));
                }
            }

            // Anything hard enough to take a mark: not flat ground, which only gets scuffed.
            bool hard = !(col is TerrainCollider) || hit.normal.y < 0.5f;
            if (hard && held != null && (held == settings.sharpStone || held.toolType == ToolType.Knife))
            {
                if (TryGetComponent<ScratchMarks>(out var marks)) marks.Add(hit.point, hit.normal);
                GameEvents.Cue(CueType.Scratch);
            }
        }

        private void Spark(Vector3 point)
        {
            Burst(ref sparks, settings.sparkPrefab, point, 24);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.HitHard, point, 0.7f);
            GameEvents.Cue(CueType.Spark);

            var target = SparkTarget();
            if (target == null || !target.CanCatch) return;
            if (!ctx.Bag.Inventory.Has(settings.tinder))
            {
                GameEvents.Message(Loc.Get("msg.notinder"), MessageKind.Denied);
                return;
            }
            if (Random.value >= settings.sparkCatchChance) return;
            ctx.Bag.Inventory.Remove(settings.tinder, 1);
            target.Catch();
        }

        private ISparkTarget SparkTarget()
        {
            var cam = ctx.Camera.transform;
            int mask = ~LayerMask.GetMask("Player", "FirstPerson", "Water");
            return Physics.Raycast(cam.position, cam.forward, out var hit, SparkReach, mask, QueryTriggerInteraction.Collide)
                ? hit.collider.GetComponentInParent<ISparkTarget>() : null;
        }

        private void Update()
        {
            Prompt = null;
            var held = ctx.HeldItem;
            var bag = ctx.Bag.Inventory;
            if (held != null && held.id == DrillId) { rubbed = 0f; Drill(bag); return; }
            drilled = 0f;
            bool stick = held != null && held == settings.stick;
            // Dry wood to spin it on: a second stick from the bag, or the wood in a cold fire pit.
            bool canRub = stick && !ctx.InputBlocked && !ctx.Vitals.IsDead
                          && (bag.Count(settings.stick) >= 2 || SparkTarget()?.CanCatch == true);
            if (!canRub) { rubbed = 0f; return; }

            Prompt = Loc.Get("hud.rub");
            if (!ctx.Controls.Aim.IsPressed()) { rubbed = 0f; return; }
            if (!ctx.Vitals.Model.TrySpendStamina(settings.rubStaminaPerSecond * Time.deltaTime)) { rubbed = 0f; return; }

            rubbed += Time.deltaTime;
            puff -= Time.deltaTime;
            if (puff <= 0f)
            {
                puff = 0.5f;
                var cam = ctx.Camera.transform;
                Burst(ref smoke, settings.smokePuffPrefab, cam.position + cam.forward * 0.8f + Vector3.down * 0.35f,
                    Mathf.CeilToInt(6f * rubbed / settings.rubSeconds));
                PlayerAudio.Play(PlayerAudio.Sfx.Craft, 0.4f);
            }
            if (rubbed < settings.rubSeconds) return;
            rubbed = 0f;
            GameEvents.Message(Loc.Get("msg.rub"));
            GameEvents.Cue(CueType.RubStick);
            GameEvents.SkillPractice(Skill.Hands, "rub", 1f, true);
        }

        /// <summary>Hold aim at a cold fire pit with tinder in the bag: slower than a lucky spark, but sure in dry weather.</summary>
        private void Drill(Inventory bag)
        {
            var target = ctx.InputBlocked || ctx.Vitals.IsDead ? null : SparkTarget();
            if (target == null || !target.CanCatch) { drilled = 0f; return; }
            Prompt = Loc.Get("hud.drill");
            if (!ctx.Controls.Aim.IsPressed()) { drilled = 0f; return; }
            if (!bag.Has(settings.tinder))
            {
                if (ctx.Controls.Aim.WasPressedThisFrame()) GameEvents.Message(Loc.Get("msg.notinder"), MessageKind.Denied);
                return;
            }
            if (!ctx.Vitals.Model.TrySpendStamina(settings.drillStaminaPerSecond * ctx.Vitals.Model.StaminaDrainScale * Time.deltaTime)) { drilled = 0f; return; }

            float wet = ctx.Vitals.Sheltered ? 0f : Mathf.Max(Weather.Rain, Weather.Snowfall);
            drilled += Time.deltaTime * DrillRate(settings, ctx.Skills.Model.DrillSpeed, wet);
            puff -= Time.deltaTime;
            if (puff <= 0f)
            {
                puff = 0.5f;
                var cam = ctx.Camera.transform;
                Burst(ref smoke, settings.smokePuffPrefab, cam.position + cam.forward * 0.8f + Vector3.down * 0.35f,
                    Mathf.CeilToInt(8f * drilled / settings.drillSeconds));
                PlayerAudio.Play(PlayerAudio.Sfx.Drill, 0.6f);
            }
            if (drilled < settings.drillSeconds) return;
            drilled = 0f;
            bag.Remove(settings.tinder, 1);
            target.Catch();
            GameEvents.SkillPractice(Skill.Hands, "drill", 2f);
            bag.WearSlot(equipment.SelectedSlot);
        }

        /// <summary>Drilling progress per second: practised hands are quicker, rain and snow slow it badly.</summary>
        public static float DrillRate(ProgressSettings s, float handsSpeed, float wet) =>
            handsSpeed * (1f - s.drillWetPenalty * Mathf.Clamp01(wet));

        /// <summary>One pooled system per effect, moved to where it is needed.</summary>
        private static void Burst(ref ParticleSystem system, ParticleSystem prefab, Vector3 point, int count)
        {
            if (prefab == null) return;
            if (system == null) system = Instantiate(prefab);
            system.transform.position = point;
            system.Emit(count);
        }
    }
}
