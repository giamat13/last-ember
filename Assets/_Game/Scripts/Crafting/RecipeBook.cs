using System.Collections.Generic;

namespace LastEmber.Crafting
{
    /// <summary>Recipes are learned from experience, but only after all prerequisite technologies are known.</summary>
    public class RecipeBook
    {
        private readonly List<RecipeDefinition> all;
        private readonly HashSet<string> known = new HashSet<string>();

        public RecipeBook(IEnumerable<RecipeDefinition> recipes) { all = new List<RecipeDefinition>(recipes); }

        public IReadOnlyCollection<string> KnownIds => known;
        /// <summary>Ideas learned this session that the crafting screen has not shown opened yet (not saved: old saves start with none).</summary>
        public readonly HashSet<string> Unseen = new HashSet<string>();
        public bool IsKnown(RecipeDefinition r) => r != null && known.Contains(r.id);

        /// <summary>True when every technology required by this recipe has already been discovered.</summary>
        public bool CanDiscover(RecipeDefinition r)
        {
            if (r == null || string.IsNullOrWhiteSpace(r.id)) return false;
            if (r.prerequisites == null) return true;
            foreach (var id in r.prerequisites)
                if (string.IsNullOrWhiteSpace(id) || !known.Contains(id)) return false;
            return true;
        }

        public List<RecipeDefinition> Known
        {
            get
            {
                var list = new List<RecipeDefinition>();
                foreach (var r in all) if (r != null && known.Contains(r.id)) list.Add(r);
                list.Sort((a, b) => a.tier != b.tier ? a.tier.CompareTo(b.tier) : string.CompareOrdinal(a.id, b.id));
                return list;
            }
        }

        /// <summary>Runtime discovery never bypasses prerequisites.</summary>
        public bool Learn(string id)
        {
            var recipe = all.Find(r => r != null && r.id == id);
            if (!CanDiscover(recipe)) return false;
            if (!known.Add(id)) return false;
            Unseen.Add(id);
            return true;
        }

        /// <summary>Finds a recipe by its stable technology ID.</summary>
        public RecipeDefinition FindRecipe(string id) =>
            all.Find(r => r != null && string.Equals(r.id, id, System.StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Debug-only progression helper. Unlocks the requested technology and all its prerequisites,
        /// in prerequisite-first order. A missing node or dependency cycle leaves the book unchanged.
        /// </summary>
        public List<RecipeDefinition> UnlockWithPrerequisites(string id)
        {
            var ordered = new List<RecipeDefinition>();
            var visiting = new HashSet<string>();
            var planned = new HashSet<string>();
            var target = FindRecipe(id);
            if (target == null || !CollectUnlockChain(target, visiting, planned, ordered))
                return new List<RecipeDefinition>();

            var unlocked = new List<RecipeDefinition>();
            foreach (var recipe in ordered)
                if (known.Add(recipe.id)) unlocked.Add(recipe);
            return unlocked;
        }

        private bool CollectUnlockChain(RecipeDefinition recipe, HashSet<string> visiting,
            HashSet<string> planned, List<RecipeDefinition> ordered)
        {
            if (recipe == null || string.IsNullOrWhiteSpace(recipe.id)) return false;
            if (known.Contains(recipe.id) || planned.Contains(recipe.id)) return true;
            if (!visiting.Add(recipe.id)) return false;

            if (recipe.prerequisites != null)
            {
                foreach (var prerequisiteId in recipe.prerequisites)
                {
                    var prerequisite = FindRecipe(prerequisiteId);
                    if (prerequisite == null ||
                        !CollectUnlockChain(prerequisite, visiting, planned, ordered))
                    {
                        visiting.Remove(recipe.id);
                        return false;
                    }
                }
            }

            visiting.Remove(recipe.id);
            if (planned.Add(recipe.id)) ordered.Add(recipe);
            return true;
        }

        /// <summary>
        /// Restores saved progression. Older saves may contain a later recipe without its new prerequisite
        /// list, so its prerequisite chain is restored first as a compatibility migration.
        /// This is used only while loading, never for normal discovery.
        /// </summary>
        public void RestoreKnown(IEnumerable<string> ids)
        {
            if (ids == null) return;
            foreach (var id in ids) RestoreWithPrerequisites(id, new HashSet<string>());
        }

        private bool RestoreWithPrerequisites(string id, HashSet<string> visiting)
        {
            if (known.Contains(id)) return true;
            var recipe = all.Find(r => r != null && r.id == id);
            if (recipe == null || !visiting.Add(id)) return false;
            if (recipe.prerequisites != null)
            {
                foreach (var prerequisite in recipe.prerequisites)
                    if (!RestoreWithPrerequisites(prerequisite, visiting))
                    {
                        visiting.Remove(id);
                        return false;
                    }
            }
            visiting.Remove(id);
            known.Add(id);
            return true;
        }

        public static bool Sparks(RecipeDefinition r, Inventory inv)
        {
            foreach (var ing in r.ingredients) if (ing.item == null || ing.Held(inv) < 1) return false;
            foreach (var t in r.tools) if (t == null || !inv.Has(t, 1)) return false;
            return true;
        }

        public static bool CanCraft(RecipeDefinition r, Inventory inv)
        {
            foreach (var ing in r.ingredients) if (ing.item == null || ing.Held(inv) < ing.count) return false;
            foreach (var t in r.tools) if (t == null || !inv.Has(t, 1)) return false;
            return true;
        }

        /// <summary>How many times in a row the bag allows this recipe.</summary>
        public static int MaxCraftable(RecipeDefinition r, Inventory inv)
        {
            if (!CanCraft(r, inv)) return 0;
            int most = int.MaxValue;
            foreach (var ing in r.ingredients) most = System.Math.Min(most, ing.Held(inv) / System.Math.Max(1, ing.count));
            return most == int.MaxValue ? 1 : most;
        }

        public static bool ConsumeIngredients(RecipeDefinition r, Inventory inv)
        {
            if (!CanCraft(r, inv)) return false;
            foreach (var ing in r.ingredients) ing.Take(inv);
            return true;
        }
    }
}
