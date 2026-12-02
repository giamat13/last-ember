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
            return known.Add(id);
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
            foreach (var ing in r.ingredients) if (ing.item == null || !inv.Has(ing.item, 1)) return false;
            foreach (var t in r.tools) if (t == null || !inv.Has(t, 1)) return false;
            return true;
        }

        public static bool CanCraft(RecipeDefinition r, Inventory inv)
        {
            foreach (var ing in r.ingredients) if (ing.item == null || !inv.Has(ing.item, ing.count)) return false;
            foreach (var t in r.tools) if (t == null || !inv.Has(t, 1)) return false;
            return true;
        }

        public static bool ConsumeIngredients(RecipeDefinition r, Inventory inv)
        {
            if (!CanCraft(r, inv)) return false;
            foreach (var ing in r.ingredients) inv.Remove(ing.item, ing.count);
            return true;
        }
    }
}
