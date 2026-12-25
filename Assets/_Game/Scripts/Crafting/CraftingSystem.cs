using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.Crafting
{
    /// <summary>
    /// Makes items over a few seconds from the recipes the player has thought of (see <see cref="IdeaSystem"/>).
    /// Structures (campfire) hand over to build mode for placing.
    /// </summary>
    public class CraftingSystem : MonoBehaviour
    {
        [SerializeField] private ItemDatabase database;

        private PlayerContext ctx;
        private RecipeBook book;
        private RecipeDefinition current;
        private float progress;
        private int queued; // more of the same still to make after this one
        private float soundTimer;
        [Tooltip("Seconds between work beats: one sound, one hand tap, one puff of dust.")]
        [SerializeField] private float craftBeatSeconds = 0.6f;

        public RecipeBook Book => book;
        public bool IsCrafting => current != null;
        public float Progress01 => current != null ? progress / Mathf.Max(0.01f, current.craftSeconds) : 0f;
        /// <summary>Work beats in the current craft (Progress01 * Beats is the beat position).</summary>
        public float Beats => current != null ? current.craftSeconds / Mathf.Max(0.01f, craftBeatSeconds) : 0f;
        public RecipeDefinition Current => current;

        /// <summary>Set by the build-mode component (Building assembly must not be referenced from here).</summary>
        public System.Action<RecipeDefinition> StartPlacing;

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            book = new RecipeBook(database != null ? database.recipes : new List<RecipeDefinition>());
        }

        public bool CanCraft(RecipeDefinition r) => r != null && book.IsKnown(r) && RecipeBook.CanCraft(r, ctx.Bag.Inventory);

        public int MaxCraftable(RecipeDefinition r) => CanCraft(r) ? RecipeBook.MaxCraftable(r, ctx.Bag.Inventory) : 0;

        public void Begin(RecipeDefinition r, int amount = 1)
        {
            if (IsCrafting || r.IsInsight || !CanCraft(r)) return;
            if (r.IsStructure)
            {
                StartPlacing?.Invoke(r);
                return;
            }
            current = r;
            stopped.TryGetValue(r, out progress); // goes on from where you stopped
            stopped.Remove(r);
            queued = Mathf.Max(0, amount - 1);
        }

        private readonly Dictionary<RecipeDefinition, float> stopped = new Dictionary<RecipeDefinition, float>();

        public void Cancel()
        {
            if (current != null) stopped[current] = progress;
            current = null;
        }

        private void Update()
        {
            if (current == null) return;
            if (ctx.Vitals.IsDead) { current = null; return; }
            progress += Time.deltaTime * ctx.Skills.Model.CraftSpeed;
            soundTimer -= Time.deltaTime;
            if (soundTimer <= 0f) { soundTimer = craftBeatSeconds; PlayerAudio.Play(PlayerAudio.Sfx.Craft, 0.45f); }
            if (progress < current.craftSeconds) return;

            var r = current;
            current = null;
            if (!RecipeBook.ConsumeIngredients(r, ctx.Bag.Inventory)) return;
            ctx.Bag.Give(r.output, Mathf.Max(1, r.outputCount));
            if (r.output != null && r.output.knapped) Knap(r.output);
            // Practised hands sometimes have material left over.
            if (r.ingredients.Count > 0 && Random.value < ctx.Skills.Model.SaveIngredientChance
                && ctx.Bag.Give(r.ingredients[0].item, 1) > 0)
                GameEvents.Message(Loc.Get("msg.saved"), MessageKind.Ambient);
            GameEvents.SkillPractice(Skill.Hands, r.id, 3f);
            GameEvents.Message(Loc.Format("msg.crafted", r.Title));
            GameEvents.ItemCrafted(r.output != null ? r.output.id : r.id);
            if (queued > 0 && CanCraft(r)) { queued--; current = r; progress = 0f; } // before the screens refresh
            GameEvents.InventoryChanged();
        }

        /// <summary>The blade just made (still unused) takes its quality from the hands that knapped it.</summary>
        private void Knap(ItemDefinition blade)
        {
            var inv = ctx.Bag.Inventory;
            for (int i = inv.SlotCount - 1; i >= 0; i--)
            {
                if (inv[i] == null || inv[i].item != blade || inv[i].durabilityLeft != blade.durability) continue;
                inv[i].durabilityLeft = Mathf.RoundToInt(blade.durability * ctx.Skills.Model.KnapQuality);
                return;
            }
        }

        /// <summary>Called by build mode once a structure is placed.</summary>
        public bool ConsumeForStructure(RecipeDefinition r)
        {
            if (!CanCraft(r)) return false;
            bool ok = RecipeBook.ConsumeIngredients(r, ctx.Bag.Inventory);
            if (ok) GameEvents.InventoryChanged();
            return ok;
        }

        // Save support
        public IEnumerable<string> KnownIds => book.KnownIds;
        public bool Learn(string id) => book.Learn(id);
        public void RestoreKnown(IEnumerable<string> ids) => book.RestoreKnown(ids);

        /// <summary>Debug unlocks a technology and its prerequisites, then refreshes every listening UI.</summary>
        public List<RecipeDefinition> UnlockWithPrerequisites(string id)
        {
            var unlocked = book.UnlockWithPrerequisites(id);
            foreach (var recipe in unlocked) GameEvents.RecipeLearned(recipe.id);
            return unlocked;
        }
    }
}
