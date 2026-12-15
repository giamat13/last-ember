using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.Crafting
{
    /// <summary>How an ingredient goes into the cup in the brewing animation.</summary>
    public enum TeaFall { Leaf, Flower, Berry, Slice, Bark, Needles, Root }

    /// <summary>One thing that can go into tea (#28) and what a full dose of it does.</summary>
    [Serializable]
    public class TeaIngredient
    {
        public ItemDefinition item;
        [Tooltip("Colour it gives the water.")]
        public Color tint = new Color(0.55f, 0.42f, 0.18f);
        [Tooltip("Colour of its bits floating in the cup.")]
        public Color bits = new Color(0.25f, 0.4f, 0.15f);
        public TeaFall fall;
        [Tooltip("Per dose: warmth on top of the hot water's, thirst, hunger, health (spread as healing), rest, stamina.")]
        public float warmth, thirst, hunger, health, rest, stamina;
        public bool treatsWounds, curesInfection;
        [Tooltip("Game hours it takes off a food poisoning (settles the stomach).")]
        public float stomachHours;
        [Tooltip("Its poison stays in the tea: boiling does not clean it (the item's own poison/vision is used).")]
        public bool keepsPoison;
        [Tooltip("Game minutes of steeping after which it turns bitter (0 = never).")]
        public float bitterAfterMinutes;
    }

    /// <summary>Two ingredients that together make something better than either alone.</summary>
    [Serializable]
    public class TeaBlend
    {
        [Tooltip("Loc key of its name, e.g. tea.blend.wound.")]
        public string nameKey;
        public ItemDefinition a, b;
        public float health, rest, warmth;
        public bool treatsWounds, curesInfection;
    }

    /// <summary>Everything about tea and cups (#28): the ingredient list, blends, heat and timing.</summary>
    [CreateAssetMenu(menuName = "Last Ember/Tea Settings", fileName = "TeaSettings")]
    public class TeaSettings : ScriptableObject
    {
        public static TeaSettings Current { get; set; }

        [Header("Ingredients (keep complete: every herb, flower, berry, fruit, mushroom, root, bark, needles)")]
        public List<TeaIngredient> ingredients = new List<TeaIngredient>();
        public List<TeaBlend> blends = new List<TeaBlend>();
        public int maxIngredients = 3;
        [Tooltip("Dose of each ingredient by how many different kinds are in the cup (1, 2, 3).")]
        public float[] doseByKinds = { 1f, 0.75f, 0.6f };

        [Header("Water heat (°C)")]
        public float brewHeatC = 80f;
        public float riverWaterC = 4f;
        public float iceWaterC = 0.5f;
        public float springWaterC = 52f;

        [Header("Stages (°C)")]
        public float boilingAboveC = 60f;
        public float perfectAboveC = 45f;
        public float warmAboveC = 30f;

        [Header("Cooling")]
        [Tooltip("Cooling time multiplier in a full wind (it cools faster).")]
        public float windCoolFactor = 0.6f;
        [Tooltip("Cooling time multiplier while blowing on it.")]
        public float blowCoolFactor = 0.2f;
        [Tooltip("Game minutes to freeze solid at -15°C (faster when colder).")]
        public float freezeMinutesAtMinus15 = 400f;
        [Tooltip("Game minutes to thaw at +15°C (faster by a fire).")]
        public float thawMinutesAt15 = 160f;

        [Header("Drinking")]
        public float waterThirst = 30f;
        [Tooltip("Warmth of a perfect hot drink; half when warm, none when cold.")]
        public float hotWarmth = 18f;
        public float warmFraction = 0.5f;
        [Tooltip("Game minutes for the herbs to give all they have; drunk at once they give this fraction.")]
        public float steepMinutes = 5f;
        public float steepFloor = 0.4f;
        public float bitterThirstFactor = 0.5f;
        [Tooltip("Burnt tongue when drinking it boiling hot (times the body's damage taken).")]
        public float burnDamage = 3f;
        [Tooltip("Holding a hot cup warms the hands: warmth per game hour while above this heat.")]
        public float holdWarmthPerHour = 8f;
        public float holdWarmAboveC = 40f;

        [Header("Clay")]
        [Tooltip("Drying speed by a fire / in rain, times the normal.")]
        public float dryFireFactor = 2f;
        public float dryRainFactor = 0.4f;
        [Tooltip("A wet clay cup put in the fire bursts with this chance.")]
        [Range(0, 1)] public float wetBurstChance = 0.95f;
        [Tooltip("A frozen fired cup put on the fire cracks with this chance (warm it first).")]
        [Range(0, 1)] public float thermalShockChance = 0.5f;
        [Tooltip("Crack chance taken off at full Hands skill (fraction).")]
        [Range(0, 1)] public float handsCrackReduction = 0.6f;

        [Header("Brewing animation (seconds)")]
        public float stoneSeconds = 2.2f;
        public float ingredientSeconds = 1.3f;
        public float stirSeconds = 1.4f;
        public float raiseSeconds = 1.2f;
        public float fireHeatSeconds = 2.6f;

        [Header("Look")]
        public Material liquidMaterial;
        public Material iceMaterial;
        public Material bitsMaterial;
        public Material hotStoneMaterial;
        public Material steamMaterial;
        public Material twigMaterial;
        public Color waterColor = new Color(0.42f, 0.5f, 0.52f, 0.55f);

        public TeaIngredient Find(ItemDefinition item) => item == null ? null : ingredients.Find(i => i.item == item);
        public TeaIngredient Find(string id) => string.IsNullOrEmpty(id) ? null : ingredients.Find(i => i.item != null && i.item.id == id);
    }
}
