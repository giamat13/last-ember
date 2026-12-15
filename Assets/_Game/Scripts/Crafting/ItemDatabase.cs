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

        [SerializeField] private ProgressSettings progress;
        [SerializeField] private LastEmber.Survival.FishingSettings fishing;

        /// <summary>Rod fishing tuning. Falls back to the defaults when none is assigned.</summary>
        public LastEmber.Survival.FishingSettings Fishing
        {
            get => fishing != null ? fishing : fishing = CreateInstance<LastEmber.Survival.FishingSettings>();
            set => fishing = value;
        }

        [SerializeField] private TeaSettings tea;

        /// <summary>Tea and cups (#28). Falls back to the defaults (no ingredients) when none is assigned.</summary>
        public TeaSettings Tea
        {
            get => TeaSettings.Current = tea != null ? tea : tea = CreateInstance<TeaSettings>();
            set => tea = value;
        }

        private Dictionary<string, ItemDefinition> byId;

        /// <summary>Skills, ideas and hint tuning. Falls back to the defaults when none is assigned.</summary>
        public ProgressSettings Progress
        {
            get => progress != null ? progress : progress = CreateInstance<ProgressSettings>();
            set => progress = value;
        }

        public ItemDefinition Get(string id)
        {
            if (byId == null || byId.Count != items.Count)
            {
                byId = new Dictionary<string, ItemDefinition>();
                foreach (var i in items) if (i != null && !string.IsNullOrEmpty(i.id)) byId[i.id] = i;
            }
            if (id == "straight_stick") id = "stick"; // saves from before the two sticks were merged
            return id != null && byId.TryGetValue(id, out var item) ? item : null;
        }
    }
}
