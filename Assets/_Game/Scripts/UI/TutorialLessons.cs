using System.Collections.Generic;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>
    /// The one-time tips that follow the guide: each teaches one more part of the game at the moment it matters
    /// (the first predator, the first dead animal, the first torch, the first time you are cold...), so nothing is
    /// explained before the player can use it. Text: Loc "tutorial.tip.&lt;id&gt;.title" / ".text" ({0}: a name).
    /// </summary>
    public sealed class TutorialLessons
    {
        // Most urgent first: when several are due, the first one not yet seen is shown.
        public static readonly string[] Ids =
        {
            "danger", "death", "hurt", "cold", "thirsty", "hungry", "tired", "water", "carcass", "raw", "unknown",
            "spear", "torch", "ember", "rod", "bed", "trap", "build", "idea", "skill", "throw", "bow",
        };

        public readonly HashSet<string> Seen = new HashSet<string>();
        private readonly HashSet<string> events = new HashSet<string>(); // due because something happened
        private readonly Dictionary<string, string> names = new Dictionary<string, string>();
        private readonly ItemDatabase db;
        private readonly TutorialTuning tuning;
        private int[] levels;

        /// <summary>False while the guide runs: what happens then is the guide's business, not a tip's.</summary>
        public bool Listening { get; set; }

        public TutorialLessons(ItemDatabase db, TutorialTuning tuning)
        {
            this.db = db;
            this.tuning = tuning;
            GameEvents.OnDanger += OnDanger;
            GameEvents.OnPlayerDamaged += OnDamaged;
            GameEvents.OnPlayerRespawned += OnRespawned;
            GameEvents.OnRecipeLearned += OnLearned;
        }

        public void Dispose()
        {
            GameEvents.OnDanger -= OnDanger;
            GameEvents.OnPlayerDamaged -= OnDamaged;
            GameEvents.OnPlayerRespawned -= OnRespawned;
            GameEvents.OnRecipeLearned -= OnLearned;
        }

        /// <summary>Starts over: every tip can show again.</summary>
        public void Reset() { Seen.Clear(); events.Clear(); levels = null; }

        public string NameFor(string id) => names.TryGetValue(id, out var n) ? n : "";

        private void Happened(string id, string name = null)
        {
            if (!Listening || Seen.Contains(id)) return;
            events.Add(id);
            if (name != null) names[id] = name;
        }

        private void OnDanger(Vector3 from) => Happened("danger");
        private void OnDamaged(float amount, DamageType type) { if (amount >= 1f) Happened("hurt"); }
        private void OnRespawned() => Happened("death");

        private void OnLearned(string recipeId)
        {
            RecipeDefinition r = null;
            foreach (var x in db.recipes) if (x != null && x.id == recipeId) { r = x; break; }
            if (r == null) return;
            var prefab = r.buildPrefab;
            if (prefab != null && prefab.GetComponent<Campfire>() != null) return; // the guide itself teaches the fire
            if (r.output != null && r.output == db.Progress.sharpStone) return;    // ...and the sharp stone
            string id = prefab == null ? "idea"
                : prefab.GetComponent<FurBed>() != null ? "bed"
                : prefab.GetComponent<Trap>() != null ? "trap" : "build";
            Happened(id, r.Title);
        }

        /// <summary>The tip to show now, or null. Called a few times a second while no tip is up.</summary>
        public string Next(PlayerContext ctx)
        {
            if (!Listening) return null;
            var skills = ctx.Skills != null ? ctx.Skills.Model : null;
            if (skills != null) CheckSkills(skills);
            foreach (var id in Ids)
                if (!Seen.Contains(id) && (events.Contains(id) || Now(ctx, id))) return id;
            return null;
        }

        /// <summary>A predator is coming: this tip takes the place of whatever tip is up.</summary>
        public bool Urgent => events.Contains("danger") && !Seen.Contains("danger");

        /// <summary>Marks a tip as shown; it never comes back (unless the guide is started again).</summary>
        public void Shown(string id) { Seen.Add(id); events.Remove(id); }

        private void CheckSkills(SkillModel model)
        {
            bool first = levels == null; // the first look only notes where each skill stands
            if (first) levels = new int[SkillModel.Count];
            for (int i = 0; i < SkillModel.Count; i++)
            {
                int level = model.Level((Skill)i);
                if (!first && level > levels[i]) Happened("skill", Loc.Get("skill." + (Skill)i));
                levels[i] = level;
            }
        }

        /// <summary>Tips that are due because of how things are right now.</summary>
        private bool Now(PlayerContext ctx, string id)
        {
            var v = ctx.Vitals.Model;
            switch (id)
            {
                case "cold": return v.Warmth < tuning.lowNeed;
                case "thirsty": return v.Thirst < tuning.lowNeed;
                case "hungry": return v.Hunger < tuning.lowNeed;
                case "tired": return v.Rest < tuning.lowNeed;
                case "water": return ctx.Motor.InWater;
                case "carcass": return CarcassNear(ctx.transform.position);
                case "raw": return Carrying(ctx, i => i.cookedResult != null, "raw");
                case "unknown": return Carrying(ctx, i => i.IsFood && !ItemKnowledge.IsKnown(i), "unknown");
                case "spear": return Carrying(ctx, i => i.toolType == ToolType.Spear, "spear");
                case "bow": return Carrying(ctx, i => i.shoots != null, "bow");
                case "throw": return Carrying(ctx, i => i.throwable && i.toolType != ToolType.Spear, "throw");
                case "torch": return Carrying(ctx, i => i.grip == HandGrip.Torch && !i.smoulders, "torch");
                case "ember": return Carrying(ctx, i => i.smoulders, "ember");
                case "rod": return Carrying(ctx, i => i.toolType == ToolType.FishingRod, "rod");
                default: return false;
            }
        }

        private bool Carrying(PlayerContext ctx, System.Func<ItemDefinition, bool> match, string id)
        {
            foreach (var s in ctx.Bag.Inventory.Slots)
                if (s != null && s.item != null && s.count > 0 && match(s.item))
                {
                    names[id] = ItemKnowledge.Name(s.item);
                    return true;
                }
            return false;
        }

        private bool CarcassNear(Vector3 pos)
        {
            float r2 = tuning.carcassMetres * tuning.carcassMetres;
            foreach (var c in Object.FindObjectsByType<Carcass>(FindObjectsSortMode.None))
                if ((c.transform.position - pos).sqrMagnitude < r2) return true;
            return false;
        }
    }
}
