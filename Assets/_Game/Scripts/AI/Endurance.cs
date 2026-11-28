using System;
using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>
    /// How long an animal can keep sprinting. Sprinting empties it; it fills again slowly when not sprinting.
    /// Once empty the animal stays tired until part of it is back, so a hunter who keeps chasing wears it down.
    /// </summary>
    [Serializable]
    public class Endurance
    {
        private readonly float sprintSeconds;
        private readonly float recoverySeconds;
        private readonly float recoveredFraction;

        /// <summary>1 = rested, 0 = empty.</summary>
        public float Level { get; private set; } = 1f;
        public bool IsTired { get; private set; }

        /// <param name="sprintSeconds">Seconds of sprint when rested. 0 = never tires.</param>
        /// <param name="recoverySeconds">Seconds to fill from empty to full.</param>
        /// <param name="recoveredFraction">Level at which a tired animal can sprint again.</param>
        public Endurance(float sprintSeconds, float recoverySeconds, float recoveredFraction)
        {
            this.sprintSeconds = sprintSeconds;
            this.recoverySeconds = recoverySeconds;
            this.recoveredFraction = recoveredFraction;
        }

        public void Tick(float seconds, bool sprinting)
        {
            if (sprintSeconds <= 0f) return;
            if (sprinting && !IsTired)
            {
                Level = Mathf.Max(0f, Level - seconds / sprintSeconds);
                if (Level <= 0f) IsTired = true;
                return;
            }
            Level = recoverySeconds > 0f ? Mathf.Min(1f, Level + seconds / recoverySeconds) : 1f;
            if (IsTired && Level >= recoveredFraction) IsTired = false;
        }
    }
}
