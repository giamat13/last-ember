using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.Crafting
{
    /// <summary>
    /// Learns recipes from what the player carries ("an idea comes to mind") and makes items over a few seconds.
    /// Structures (campfire) hand over to build mode for placing.
    /// </summary>
    public class CraftingSystem : MonoBehaviour
    {
        [SerializeField] private ItemDatabase database;

        private PlayerContext ctx;
        private RecipeBook book;
        private RecipeDefinition current;
        private float progress;
        private float soundTimer;

        public RecipeBook Book => book;
        public bool IsCrafting => current != null;
        public float Progress01 => current != null ? progress / Mathf.Max(0.01f, current.craftSeconds) : 0f;
        public RecipeDefinition Current => current;

        /// <summary>Set by the build-mode component (Building assembly must not be referenced from here).</summary>
        public System.Action<RecipeDefinition> StartPlacing;

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            book = new RecipeBook(database != null ? database.recipes : new List<RecipeDefinition>());
        }

        private void OnEnable() => GameEvents.OnInventoryChanged += CheckIdeas;
        private void OnDisable() => GameEvents.OnInventoryChanged -= CheckIdeas;

        private void CheckIdeas()
        {
            if (ctx == null || ctx.Bag == null) return;
            foreach (var r in book.CheckForIdeas(ctx.Bag.Inventory))
            {
                GameEvents.Message(Loc.Format("msg.idea", r.displayName));
                GameEvents.RecipeLearned(r.id);
            }
        }

        public bool CanCraft(RecipeDefinition r) => r != null && book.IsKnown(r) && RecipeBook.CanCraft(r, ctx.Bag.Inventory);

        public void Begin(RecipeDefinition r)
        {
            if (IsCrafting || !CanCraft(r)) return;
            if (r.IsStructure)
            {
                StartPlacing?.Invoke(r);
                return;
            }
            current = r;
            progress = 0f;
        }

        public void Cancel() => current = null;

        private void Update()
        {
            if (current == null) return;
            if (ctx.Vitals.IsDead) { current = null; return; }
            progress += Time.deltaTime;
            soundTimer -= Time.deltaTime;
            if (soundTimer <= 0f) { soundTimer = 0.6f; PlayerAudio.Play(PlayerAudio.Sfx.Craft, 0.45f); }
            if (progress < current.craftSeconds) return;

            var r = current;
            current = null;
            if (!RecipeBook.ConsumeIngredients(r, ctx.Bag.Inventory)) return;
            ctx.Bag.Give(r.output, Mathf.Max(1, r.outputCount));
            GameEvents.Message(Loc.Format("msg.crafted", r.displayName));
            GameEvents.ItemCrafted(r.output != null ? r.output.id : r.id);
            GameEvents.InventoryChanged();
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
        public void Learn(string id) => book.Learn(id);
    }
}
