using System;

namespace LastEmber.Core
{
    /// <summary>How hard the world is. Chosen when the world is created; Normal is the game as it was before levels existed.</summary>
    public enum Difficulty { Easy, Normal, Hard, TrueSurvival }

    /// <summary>Multipliers on the body (on top of the kind of person and skills). 1 = unchanged.</summary>
    public sealed class DifficultyLevel
    {
        public readonly Difficulty difficulty;
        public readonly float hunger, coldLoss, damageTaken, heal, restDrain, staminaDrain;
        /// <summary>One life: dying ends the world for good.</summary>
        public readonly bool oneLife;

        public DifficultyLevel(Difficulty difficulty, float hunger, float coldLoss, float damageTaken, float heal,
            float restDrain, float staminaDrain, bool oneLife = false)
        {
            this.difficulty = difficulty; this.hunger = hunger; this.coldLoss = coldLoss; this.damageTaken = damageTaken;
            this.heal = heal; this.restDrain = restDrain; this.staminaDrain = staminaDrain; this.oneLife = oneLife;
        }

        public string LocKey => "difficulty." + difficulty;
    }

    public static class Difficulties
    {
        public static readonly DifficultyLevel[] All =
        {
            new DifficultyLevel(Difficulty.Easy, 0.7f, 0.75f, 0.7f, 1.3f, 0.8f, 0.85f),
            new DifficultyLevel(Difficulty.Normal, 1f, 1f, 1f, 1f, 1f, 1f),
            new DifficultyLevel(Difficulty.Hard, 1.3f, 1.25f, 1.4f, 0.75f, 1.2f, 1.15f),
            new DifficultyLevel(Difficulty.TrueSurvival, 1.3f, 1.25f, 1.4f, 0.75f, 1.2f, 1.15f, true),
        };

        public static DifficultyLevel Get(Difficulty d)
        {
            foreach (var l in All) if (l.difficulty == d) return l;
            return All[1];
        }

        /// <summary>Reads a saved name. Empty or unknown (an old save, a newer game) gives Normal.</summary>
        public static Difficulty Parse(string saved) =>
            !string.IsNullOrEmpty(saved) && Enum.TryParse(saved, out Difficulty d) && Enum.IsDefined(typeof(Difficulty), d)
                ? d : Difficulty.Normal;
    }
}
