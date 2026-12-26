using System.Globalization;

namespace LastEmber.Core
{
    /// <summary>
    /// What the current game was started with. A new game gets a new world seed, so every world is different,
    /// unless the player types a seed on the main menu.
    /// </summary>
    public static class GameSession
    {
        /// <summary>World seed. 0 means "not chosen yet" (the world picks a random one).</summary>
        public static int Seed { get; set; }

        /// <summary>May the player here use cheats (set by the online part: owner and op'ed players).</summary>
        public static System.Func<bool> CheatsAllowed = () => true;

        /// <summary>This computer's player as saves know them: "" for who runs the world (set by the online part).</summary>
        public static System.Func<string> MyKey = () => "";

        /// <summary>True when players may not take apart what another player built.</summary>
        public static System.Func<bool> BuildsProtected = () => false;

        /// <summary>Time runs fast only when this is true (online: every player not away is asleep).</summary>
        public static System.Func<bool> EveryoneAsleep = () => true;

        /// <summary>Away (/afk, or in the pause menu online): needs stop and animals ignore this player.</summary>
        public static bool LocalAway { get; set; }

        /// <summary>A question that must be answered covers the screen of an online world, which does not stop for it.</summary>
        public static bool LocalAnswering { get; set; }

        /// <summary>Needs stop and nothing hurts the player here.</summary>
        public static bool LocalSafe => LocalAway || LocalAnswering;

        /// <summary>The in-game guide is running (for its first hours only): animals leave this player alone while they learn.</summary>
        public static bool LocalLearning { get; set; }

        /// <summary>The guide has taught about wolves: from then on they hunt this player even while it runs.</summary>
        public static bool LocalWolvesTaught { get; set; }

        /// <summary>What kind of person the player is in this game.</summary>
        public static HumanSpecies Species { get; set; }

        /// <summary>The effects of the chosen kind of person.</summary>
        public static HumanType Human => HumanTypes.Get(Species);

        /// <summary>How hard this world is (set when it is created or loaded).</summary>
        public static Difficulty Difficulty { get; set; } = Difficulty.Normal;
        public static DifficultyLevel Level => Difficulties.Get(Difficulty);

        /// <summary>Starts a new game in a random world.</summary>
        public static void NewGame() => NewGame(0);

        /// <summary>Starts a new game in the world for this seed. 0 means a random world.</summary>
        public static void NewGame(int seed) => NewGame(seed, HumanSpecies.HomoSapiens);

        public static void NewGame(int seed, HumanSpecies species) => NewGame(seed, species, Difficulty.Normal);

        public static void NewGame(int seed, HumanSpecies species, Difficulty difficulty)
        {
            Species = species;
            Difficulty = difficulty;
            Seed = seed != 0 ? seed : UnityEngine.Random.Range(1, int.MaxValue);
            SaveService.ForgetPending();
            GameClock.TotalHours = 0.0;
        }

        /// <summary>
        /// Turns the text the player typed into a world seed. Empty gives 0 (a random world). A whole number is
        /// used as it is. Any other text always gives the same seed (FNV-1a hash). The result is never 0 unless empty.
        /// </summary>
        public static int SeedFromText(string text)
        {
            string s = text == null ? "" : text.Trim();
            if (s.Length == 0) return 0;
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) && number != 0)
                return number;
            uint hash = 2166136261u;
            foreach (char c in s)
            {
                hash ^= c;
                hash *= 16777619u;
            }
            int result = (int)(hash & 0x7fffffffu);
            return result == 0 ? 1 : result;
        }
    }
}
