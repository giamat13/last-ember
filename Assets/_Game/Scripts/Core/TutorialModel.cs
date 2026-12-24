namespace LastEmber.Core
{
    /// <summary>
    /// Where the player is in the in-game guide: one step at a time, or off (finished, skipped, or an old world).
    /// The steps themselves and what finishes them live in the UI; this only counts.
    /// </summary>
    public sealed class TutorialModel
    {
        public const int Off = -1;

        public readonly int Count;
        public int Step { get; private set; } = Off;
        /// <summary>Seconds the current step has been on screen.</summary>
        public float StepSeconds { get; private set; }
        public bool Active => Step != Off;
        public bool IsLast => Active && Step == Count - 1;

        public TutorialModel(int count) { Count = count < 0 ? 0 : count; }

        public void Begin() => Go(0);
        public void End() => Go(Off);
        /// <summary>On to the next step; past the last one the guide is over.</summary>
        public void Next() { if (Active) Go(Step + 1); }
        /// <summary>A saved step; anything out of range (old saves: -1) means the guide is off.</summary>
        public void Restore(int saved) => Go(saved);
        /// <summary>The step a save was on: by its id; saves from before ids count from before the step added at <paramref name="addedAt"/>.</summary>
        public static int SavedStep(string[] ids, string savedId, int savedIndex, int addedAt)
        {
            int i = string.IsNullOrEmpty(savedId) ? -1 : System.Array.IndexOf(ids, savedId);
            return i >= 0 ? i : savedIndex >= addedAt ? savedIndex + 1 : savedIndex;
        }
        public void Tick(float seconds) { if (Active && seconds > 0f) StepSeconds += seconds; }

        private void Go(int step)
        {
            Step = step >= 0 && step < Count ? step : Off;
            StepSeconds = 0f;
        }
    }
}
