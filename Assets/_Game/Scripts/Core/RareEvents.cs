namespace LastEmber.Core
{
    /// <summary>What a rare night is doing to the world right now; set by RarePrizes, read by the sky and the animals.</summary>
    public static class RareEvents
    {
        /// <summary>0..1 how red the moon (and the night) is: a lunar eclipse.</summary>
        public static float MoonRed { get; set; }
        /// <summary>A real and in-game full moon together: the wolves sing and attack nobody tonight.</summary>
        public static bool WolvesAtPeace { get; set; }
        /// <summary>The eclipse: reindeer stand frozen, birds take to the air in the dark.</summary>
        public static bool AnimalsUneasy { get; set; }
        /// <summary>0..1 New Year midnight: the sky clears and stars fall.</summary>
        public static float StarFall { get; set; }
        /// <summary>0..1 the double full moon: the moon hangs bigger, ringed by a huge ice halo.</summary>
        public static float MoonHalo { get; set; }

        public static void Reset() { MoonRed = 0f; WolvesAtPeace = false; AnimalsUneasy = false; StarFall = 0f; MoonHalo = 0f; }
    }
}
