using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.Crafting
{
    [Serializable]
    public struct ItemAmount
    {
        public ItemDefinition item;
        public int count;
        public ItemAmount(ItemDefinition item, int count) { this.item = item; this.count = count; }
    }

    [CreateAssetMenu(menuName = "Last Ember/Recipe", fileName = "Recipe_")]
    public class RecipeDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        [TextArea] public string idea;
        [Tooltip("Progress tier (1-5). For ordering and future gating.")]
        public int tier = 2;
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

        public bool IsStructure => buildPrefab != null;
    }
}
