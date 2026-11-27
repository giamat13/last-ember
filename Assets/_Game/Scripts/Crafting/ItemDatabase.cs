using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.Crafting
{
    /// <summary>All items and recipes in the game, so saves and systems can look them up by id.</summary>
    [CreateAssetMenu(menuName = "Last Ember/Item Database", fileName = "ItemDatabase")]
    public class ItemDatabase : ScriptableObject
    {
        public List<ItemDefinition> items = new List<ItemDefinition>();
        public List<RecipeDefinition> recipes = new List<RecipeDefinition>();

        private Dictionary<string, ItemDefinition> byId;

        public ItemDefinition Get(string id)
        {
            if (byId == null || byId.Count != items.Count)
            {
                byId = new Dictionary<string, ItemDefinition>();
                foreach (var i in items) if (i != null && !string.IsNullOrEmpty(i.id)) byId[i.id] = i;
            }
            return id != null && byId.TryGetValue(id, out var item) ? item : null;
        }
    }
}
