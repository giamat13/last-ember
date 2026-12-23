using System;
using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;

namespace LastEmber.Crafting
{
    [Serializable]
    public struct ItemAmount
    {
        public ItemDefinition item;
        public int count;
        [Tooltip("Any skin in the bag counts (the item above is only the picture), whatever animal it came from.")]
        public bool anySkin;
        [Tooltip("This counts too, used after the main item (a flint blade for a sharp stone).")]
        public ItemDefinition alt;
        public ItemAmount(ItemDefinition item, int count, bool anySkin = false) { this.item = item; this.count = count; this.anySkin = anySkin; alt = null; }

        /// <summary>How many of this ingredient the bag holds.</summary>
        public int Held(Inventory inv) => anySkin ? inv.CountSkins() : inv.Count(item) + (alt != null ? inv.Count(alt) : 0);
        public bool Take(Inventory inv)
        {
            if (anySkin) return inv.RemoveSkins(count);
            if (alt == null) return inv.Remove(item, count);
            if (Held(inv) < count) return false;
            int main = Math.Min(count, inv.Count(item));
            if (main > 0) inv.Remove(item, main);
            if (count > main) inv.Remove(alt, count - main);
            return true;
        }
    }

    [Serializable]
    public struct IdeaCue
    {
        public CueType type;
        [Tooltip("Counts only while the materials are in the bag.")]
        public bool needsMaterials;
        public IdeaCue(CueType type, bool needsMaterials) { this.type = type; this.needsMaterials = needsMaterials; }
    }

    [CreateAssetMenu(menuName = "Last Ember/Recipe", fileName = "Recipe_")]
    public class RecipeDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        [TextArea] public string idea;
        /// <summary>The texts to show, in the player's language.</summary>
        public string Title => Loc.Name("recipe", id, displayName);
        public string IdeaText => Loc.Name("recipe.idea", id, idea);
        [Tooltip("Progress tier (1-5). For ordering and future gating.")]
        public int tier = 2;
        [Tooltip("Recipe IDs that must already be known before this idea can be discovered or used.")]
        public List<string> prerequisites = new List<string>();
        public List<ItemAmount> ingredients = new List<ItemAmount>();
        [Tooltip("Needed but not used up (e.g. sharp stone to carve a spear).")]
        public List<ItemDefinition> tools = new List<ItemDefinition>();
        [Tooltip("Item made. Leave empty when the recipe places a structure.")]
        public ItemDefinition output;
        public int outputCount = 1;
        [Tooltip("Structure placed with the build ghost instead of an item.")]
        public GameObject buildPrefab;
        [Tooltip("Real seconds of work.")]
        public float craftSeconds = 1.5f;
        [Tooltip("How the hands move while making it.")]
        public WorkMotion motion = WorkMotion.Knap;
        [Tooltip("What is in the hands while it is made, so it can be seen taking shape. Empty: bare hands.")]
        public List<CraftPiece> pieces = new List<CraftPiece>();

        [Header("Idea")]
        [Tooltip("A survival basic: a matching cue always brings it, without luck.")]
        public bool certain;
        [Tooltip("Bonus ideas: chance that one cue brings it.")]
        [Range(0, 1)] public float chance = 0.3f;
        [Tooltip("Game minutes between the cue and the idea.")]
        public float delayMinutes = 10f;
        [Tooltip("Most game hours from holding the materials until the idea surely comes. 0 = no deadline.")]
        public float deadlineHours = 36f;
        [Tooltip("How easily it comes in sleep (simple ideas more).")]
        public float sleepFactor = 1f;
        [Tooltip("Things that can bring the idea.")]
        public List<IdeaCue> cues = new List<IdeaCue>();

        [Tooltip("Structure: before placing, the player may draw a shape; each square is one of the first ingredient.")]
        public bool drawShape;
        [Tooltip("Structure: can be taken apart (hold X) to get the ingredients back.")]
        public bool canTakeApart;

        [Tooltip("Picture of the built structure (baked from buildPrefab).")]
        public Sprite icon;

        public bool IsStructure => buildPrefab != null;

        /// <summary>What the lists show: the item it makes, the structure it builds, or (an insight) the thing it is about.</summary>
        public Sprite Picture => output != null ? output.icon
            : IsStructure && icon != null ? icon
            : ingredients != null && ingredients.Count > 0 && ingredients[0].item != null ? ingredients[0].item.icon : null;
        /// <summary>Something understood rather than made: listed with the ideas, with nothing to craft.</summary>
        public bool IsInsight => output == null && buildPrefab == null;

        public bool Listens(CueType cue, bool hasMaterials)
        {
            foreach (var c in cues) if (c.type == cue && (hasMaterials || !c.needsMaterials)) return true;
            return false;
        }

        public bool Uses(ItemDefinition item)
        {
            foreach (var i in ingredients) if (i.item == item) return true;
            return tools.Contains(item);
        }
    }
}
