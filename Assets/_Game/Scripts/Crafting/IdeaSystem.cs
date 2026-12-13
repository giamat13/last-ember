using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.World;

namespace LastEmber.Crafting
{
    /// <summary>
    /// Feeds the <see cref="IdeaModel"/> with what the player does, sees and feels, and teaches the recipe when
    /// the idea arrives.
    /// </summary>
    public class IdeaSystem : MonoBehaviour
    {
        private const float TickSeconds = 1f;
        private const int BagColumns = 6;

        private PlayerContext ctx;
        private CraftingSystem crafting;
        private ProgressSettings settings;
        private readonly HashSet<string> held = new HashSet<string>();
        private float tick, still;
        private Vector3 lastForward;

        public IdeaModel Model { get; private set; }

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            crafting = GetComponent<CraftingSystem>();
            settings = GetComponent<PlayerInventory>().Database.Progress;
            Model = new IdeaModel(settings.ideas);
        }

        private void OnEnable()
        {
            GameEvents.OnCue += Cue;
            GameEvents.OnInventoryChanged += CheckMaterials;
        }

        private void OnDisable()
        {
            GameEvents.OnCue -= Cue;
            GameEvents.OnInventoryChanged -= CheckMaterials;
        }

        // Re-check saved inventory after all player components have initialized.
        private void Start() => CheckMaterials();

        private float Perception => ctx.Skills.Model.Perception01;
        private bool Hungry => ctx.Vitals.Model.Hunger < ctx.Vitals.Settings.lowThreshold;
        private bool Cold => ctx.Vitals.Model.Warmth < ctx.Vitals.Settings.lowThreshold;
        private float Calm => Model.Calm(Hungry, Cold, ctx.Vitals.NearFire);
        private bool Has(RecipeDefinition r) => RecipeBook.Sparks(r, ctx.Bag.Inventory);

        private IEnumerable<RecipeDefinition> Unknown()
        {
            foreach (var r in ctx.Bag.Database.recipes)
                if (r != null && !crafting.Book.IsKnown(r)) yield return r;
        }

        private void Cue(CueType cue)
        {
            foreach (var r in Unknown())
                Model.Cue(r, cue, Has(r), GameClock.TotalHours, Perception, Calm, () => Random.value);
        }

        /// <summary>Fires "holding the materials" once, when they come together in the bag.</summary>
        private void CheckMaterials()
        {
            if (ctx.Bag == null || ctx.Bag.Inventory == null) return;
            foreach (var r in Unknown())
            {
                if (!Has(r)) { held.Remove(r.id); continue; }
                if (held.Add(r.id))
                    Model.Cue(r, CueType.HoldMaterials, true, GameClock.TotalHours, Perception, Calm, () => Random.value);
            }
        }

        private void Update()
        {
            if (ctx.Vitals.IsDead) return;
            var c = ctx.Controls;
            Vector3 forward = ctx.Camera.transform.forward;
            bool busy = ctx.Motor.HorizontalSpeed > 0.1f || crafting.IsCrafting || c.Use.IsPressed() || c.Interact.IsPressed()
                        || Vector3.Angle(forward, lastForward) > 1f;
            lastForward = forward;
            still = busy ? 0f : still + Time.deltaTime;

            tick += Time.deltaTime;
            if (tick < TickSeconds) return;
            tick -= TickSeconds;

            Notice();
            Pressure();
            Wander();
            Arrivals();
        }

        private void Notice()
        {
            var eye = ctx.Camera.transform;
            float range = settings.noticeRange * (1f + Perception * settings.perceptionRangeBonus);
            var clues = IdeaClue.All;
            for (int i = clues.Count - 1; i >= 0; i--)
            {
                var clue = clues[i];
                if (clue.Noticed || !clue.VisibleFrom(eye, range, settings.noticeAngle)) continue;
                clue.Noticed = true;
                // Say something only when the sight still means something to the player.
                if (Matters(clue.cue))
                {
                    // Only a trained eye can say what it saw; a beginner gets no message.
                    if (Perception >= settings.clearHintPerception)
                        GameEvents.Message(Loc.Get("clue." + clue.cue), MessageKind.Ambient);
                    GameEvents.SkillPractice(Skill.Perception, "clue:" + clue.cue);
                }
                GameEvents.Cue(clue.cue);
            }
        }

        private bool Matters(CueType cue)
        {
            foreach (var r in Unknown())
                if (r.Listens(cue, true)) return true;
            return false;
        }

        /// <summary>Need sharpens the mind: a cold night or an empty belly brings the basic ideas without fail.</summary>
        private void Pressure()
        {
            bool cold = GameClock.IsNight || GameClock.Hour >= GameClock.SunsetHour - 1.5f || Cold;
            foreach (var r in Unknown())
            {
                if (!r.certain) continue;
                if (cold) Model.Cue(r, CueType.ColdNight, Has(r), GameClock.TotalHours, Perception, 1f, () => 0f);
                if (ctx.Vitals.BrokenLeg) Model.Cue(r, CueType.BrokenLeg, Has(r), GameClock.TotalHours, Perception, 1f, () => 0f);
                if (Hungry) Model.Cue(r, CueType.Hunger, Has(r), GameClock.TotalHours, Perception, 1f, () => 0f);
            }
        }

        /// <summary>Ideas out of nowhere: while resting, or from two things lying side by side in the bag.</summary>
        private void Wander()
        {
            var t = settings.ideas;
            float rest = t.restChancePerHour * GameClock.ToGameHours(TickSeconds)
                         * (still >= t.restAfterSeconds ? 1f : t.busyShare) * (ctx.Vitals.NearFire ? t.restByFireFactor : 1f);
            var inventory = ctx.Bag.Inventory;
            foreach (var r in Unknown())
            {
                if (Model.IsPending(r)) continue;
                if (Has(r) && Random.value < rest) { Model.Schedule(r, GameClock.TotalHours, Perception); continue; }
                for (int i = 0; i < inventory.SlotCount; i++)
                {
                    if (inventory[i] == null || !r.Uses(inventory[i].item)) continue;
                    bool right = (i + 1) % BagColumns != 0 && Pairs(r, inventory, i, i + 1);
                    if ((right || Pairs(r, inventory, i, i + BagColumns)) && Random.value < t.neighbourChancePerSecond * TickSeconds)
                        Model.Schedule(r, GameClock.TotalHours, Perception);
                }
            }
        }

        private static bool Pairs(RecipeDefinition r, Inventory inventory, int a, int b) =>
            b < inventory.SlotCount && inventory[b] != null && inventory[b].item != inventory[a].item && r.Uses(inventory[b].item);

        /// <summary>Waking up may bring an idea the night put together. Returns true when one came.</summary>
        public bool DreamIdea(bool sheltered, float quality01)
        {
            var possible = new List<RecipeDefinition>();
            foreach (var r in Unknown())
                if (crafting.Book.CanDiscover(r)) possible.Add(r);
            var idea = Model.PickSleepIdea(possible, sheltered, ctx.Vitals.NearFire, Cold, quality01,
                ctx.Skills.Model.Level01(Skill.Creativity), () => Random.value);
            if (idea == null || !crafting.Learn(idea.id)) return false;
            Model.Forget(idea);
            GameEvents.Message(Loc.Get("msg.sleepidea"));
            GameEvents.RecipeLearned(idea.id);
            GameEvents.SkillPractice(Skill.Creativity, "idea:" + idea.id, 3f);
            CheckMaterials();
            return true;
        }

        /// <summary>A vision ends: maybe a recipe you could discover now comes to you whole.</summary>
        public bool VisionIdea()
        {
            var possible = new List<RecipeDefinition>();
            foreach (var r in Unknown())
                if (crafting.Book.CanDiscover(r)) possible.Add(r);
            if (possible.Count == 0) return false;
            var idea = possible[Random.Range(0, possible.Count)];
            if (!crafting.Learn(idea.id)) return false;
            Model.Forget(idea);
            GameEvents.Message(Loc.Get("msg.visionidea"));
            GameEvents.RecipeLearned(idea.id);
            GameEvents.SkillPractice(Skill.Creativity, "idea:" + idea.id, 3f);
            CheckMaterials();
            return true;
        }

        private void Arrivals()
        {
            List<RecipeDefinition> arrived = null;
            foreach (var r in Unknown())
                if (Model.Arrived(r, Has(r), GameClock.TotalHours, Perception))
                    (arrived ??= new List<RecipeDefinition>()).Add(r);
            if (arrived == null) return;
            foreach (var r in arrived)
            {
                if (!crafting.Learn(r.id)) continue;
                Model.Forget(r);
                GameEvents.Message(Loc.Get("msg.idea"));
                GameEvents.RecipeLearned(r.id);
                GameEvents.SkillPractice(Skill.Creativity, "idea:" + r.id, 3f);
            }
            // A newly discovered technology may unlock a recipe whose materials are already in the bag.
            CheckMaterials();
        }
    }
}
