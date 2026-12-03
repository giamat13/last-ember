namespace LastEmber.Survival
{
    public enum FishingState { Idle, Waiting, Bite }

    public enum FishingEvent { None, Bite, Escaped }

    /// <summary>One cast of a fishing line: wait for a bite, then strike in time or the fish gets away. Plain C# for tests.</summary>
    public class FishingCast
    {
        private float timer;
        private float window;

        public FishingState State { get; private set; }

        public void Cast(float biteDelay, float strikeWindow)
        {
            State = FishingState.Waiting;
            timer = biteDelay;
            window = strikeWindow;
        }

        public FishingEvent Tick(float dt)
        {
            if (State == FishingState.Idle) return FishingEvent.None;
            timer -= dt;
            if (timer > 0f) return FishingEvent.None;
            if (State == FishingState.Waiting)
            {
                State = FishingState.Bite;
                timer = window;
                return FishingEvent.Bite;
            }
            State = FishingState.Idle;
            return FishingEvent.Escaped;
        }

        /// <summary>Pull the line out. True when a fish was on the hook (caught).</summary>
        public bool Strike()
        {
            bool caught = State == FishingState.Bite;
            State = FishingState.Idle;
            return caught;
        }
    }
}
