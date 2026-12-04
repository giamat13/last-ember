using System;

namespace LastEmber.Core
{
    /// <summary>Kinds of people the player can be. Saved by name, so never rename a value.</summary>
    public enum HumanSpecies
    {
        HomoSapiens = 0,
        Neanderthal = 1,
        Denisovan = 2,
    }

    /// <summary>
    /// What a kind of person changes in play. 1 means no change.
    /// Body: speed, carrying, cold, hunger, stamina, toughness, healing. Mind and hands: skills (see <see cref="SkillProfile"/>).
    /// </summary>
    public readonly struct HumanType
    {
        public readonly HumanSpecies species;
        public readonly float speedMultiplier;
        public readonly float carryMultiplier;
        public readonly float coldLossMultiplier;
        public readonly float hungerMultiplier;
        public readonly float staminaDrainMultiplier;
        public readonly float staminaRegenMultiplier;
        /// <summary>Below 1 = tougher: less of every hit and every kind of damage lands.</summary>
        public readonly float damageTakenMultiplier;
        public readonly float healMultiplier;
        /// <summary>How fast the body tires while awake (the Rest bar). Below 1 = needs less sleep.</summary>
        public readonly float restDrainMultiplier;
        public readonly SkillProfile skills;

        public HumanType(HumanSpecies species, float speed, float carry, float coldLoss, float hunger,
            float staminaDrain, float staminaRegen, float damageTaken, float heal, float restDrain, SkillProfile skills)
        {
            this.species = species;
            speedMultiplier = speed;
            carryMultiplier = carry;
            coldLossMultiplier = coldLoss;
            hungerMultiplier = hunger;
            staminaDrainMultiplier = staminaDrain;
            staminaRegenMultiplier = staminaRegen;
            damageTakenMultiplier = damageTaken;
            healMultiplier = heal;
            restDrainMultiplier = restDrain;
            this.skills = skills;
        }

        /// <summary>Loc key prefix: name is Key + ".name", text is Key + ".desc".</summary>
        public string LocKey => "human." + species.ToString().ToLowerInvariant();
    }

    /// <summary>
    /// Per skill: the level you start at, and how much XP a level costs compared with normal (below 1 = learns faster).
    /// Arrays follow the order of <see cref="Skill"/>: Running, Strength, Swimming, Throwing, Hands, Gathering, Perception, Creativity.
    /// </summary>
    public class SkillProfile
    {
        public static readonly SkillProfile Neutral = new SkillProfile(
            new[] { 0, 0, 0, 0, 0, 0, 0, 0 }, new[] { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f });

        private readonly int[] startLevel;
        private readonly float[] xpCost;

        public SkillProfile(int[] startLevel, float[] xpCost)
        {
            this.startLevel = startLevel;
            this.xpCost = xpCost;
        }

        public int StartLevel(Skill s) => (int)s < startLevel.Length ? startLevel[(int)s] : 0;
        public float XpCost(Skill s) => (int)s < xpCost.Length && xpCost[(int)s] > 0f ? xpCost[(int)s] : 1f;
    }

    /// <summary>The table of all kinds of people. To add one: add an enum value, a row here and two Loc strings.</summary>
    public static class HumanTypes
    {
        public static readonly HumanType[] All =
        {
            // Balanced, quick-fingered, tireless walkers: good hands, throwing, running and eyes.
            new HumanType(HumanSpecies.HomoSapiens, 1f, 1f, 1f, 1f, 0.9f, 1f, 1f, 1f, 0.95f,
                new SkillProfile(new[] { 0, 0, 0, 1, 1, 0, 1, 0 }, new[] { 0.9f, 1.1f, 1f, 0.85f, 0.85f, 1f, 0.85f, 0.85f })),
            // Powerful, stocky, built for cold: strong and tough, but short of breath and less nimble.
            new HumanType(HumanSpecies.Neanderthal, 0.95f, 1.25f, 0.75f, 1.2f, 1.15f, 1f, 0.85f, 1f, 1.1f,
                new SkillProfile(new[] { 0, 2, 0, 0, 0, 0, 0, 0 }, new[] { 1.2f, 0.7f, 1.1f, 1.1f, 1.15f, 1f, 1.1f, 1.15f })),
            // High-altitude people: good lungs, sharp senses and foraging, quick healing.
            new HumanType(HumanSpecies.Denisovan, 0.98f, 1.1f, 0.8f, 1.1f, 1f, 1.15f, 0.95f, 1.1f, 1f,
                new SkillProfile(new[] { 0, 1, 0, 0, 0, 1, 1, 0 }, new[] { 1f, 0.9f, 1.1f, 1.1f, 1.05f, 0.85f, 0.85f, 1f })),
        };

        public static HumanType Get(HumanSpecies species)
        {
            foreach (var t in All) if (t.species == species) return t;
            return All[0];
        }

        /// <summary>Reads a saved name. Empty or unknown (an old save, a newer game) gives Homo sapiens.</summary>
        public static HumanSpecies Parse(string saved) =>
            !string.IsNullOrEmpty(saved) && Enum.TryParse(saved, out HumanSpecies s) && Enum.IsDefined(typeof(HumanSpecies), s)
                ? s : HumanSpecies.HomoSapiens;
    }
}
