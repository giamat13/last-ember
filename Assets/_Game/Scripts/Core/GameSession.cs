namespace LastEmber.Core
{
    /// <summary>
    /// What the current game was started with. A new game gets a new world seed, so every world is different.
    /// </summary>
    public static class GameSession
    {
        /// <summary>World seed. 0 means "not chosen yet" (the world picks a random one).</summary>
        public static int Seed { get; set; }

        public static void NewGame()
        {
            Seed = UnityEngine.Random.Range(1, int.MaxValue);
            SaveService.ForgetPending();
            GameClock.TotalHours = 0.0;
        }
    }
}
