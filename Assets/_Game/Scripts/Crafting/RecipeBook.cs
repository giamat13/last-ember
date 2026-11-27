using System.Collections.Generic;

namespace LastEmber.Crafting
{
    /// <summary>
    /// Recipes are learned from experience: when the bag holds everything a recipe needs
    /// (or at least one of each ingredient and every tool), the idea "comes to mind".
    /// Pure C# for testing.
    /// </summary>
    public class RecipeBook
    {
        private readonly List<RecipeDefinition> all;
        private readonly HashSet<string> known = new HashSet<string>();

        public RecipeBook(IEnumerable<RecipeDefinition> recipes) { all = new List<RecipeDefinition>(recipes); }

        public IReadOnlyCollection<string> KnownIds => known;
        public bool IsKnown(RecipeDefinition r) => r != null && known.Contains(r.id);

        public List<RecipeDefinition> Known
        {
            get
            {
                var list = new List<RecipeDefinition>();
                foreach (var r in all) if (known.Contains(r.id)) list.Add(r);
                list.Sort((a, b) => a.tier != b.tier ? a.tier.CompareTo(b.tier) : string.CompareOrdinal(a.id, b.id));
                return list;
            }
        }

        public void Learn(string id) => known.Add(id);

        /// <summary>Holding at least one of every ingredient and every tool sparks the idea.</summary>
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

        /// <summary>Checks the bag for new ideas. Returns the newly learned recipes.</summary>
        public List<RecipeDefinition> CheckForIdeas(Inventory inv)
        {
            var learned = new List<RecipeDefinition>();
            foreach (var r in all)
            {
                if (known.Contains(r.id) || !Sparks(r, inv)) continue;
                known.Add(r.id);
                learned.Add(r);
            }
            return learned;
        }

        /// <summary>Removes the ingredients for a recipe. Output is handled by the caller.</summary>
        public static bool ConsumeIngredients(RecipeDefinition r, Inventory inv)
        {
            if (!CanCraft(r, inv)) return false;
            foreach (var ing in r.ingredients) inv.Remove(ing.item, ing.count);
            return true;
        }
    }
}
