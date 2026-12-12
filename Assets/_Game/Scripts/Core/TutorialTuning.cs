using System;
using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>Numbers for the in-game guide (kept in ProgressSettings). The same for everyone: it teaches, it is not gameplay.</summary>
    [Serializable]
    public class TutorialTuning
    {
        [Tooltip("Degrees the view must turn to finish the 'look around' step.")]
        public float lookDegrees = 200f;
        [Tooltip("Metres to walk to finish the 'walk' step.")]
        public float walkMetres = 8f;
        [Tooltip("Sticks to gather beyond what the fire pit takes: one to light it, one to feed it.")]
        public int extraSticks = 2;
        [Tooltip("A fire pit this close counts as yours for the fire steps (m).")]
        public float fireSearchMetres = 25f;
        [Tooltip("Seconds a reading step stays before Space moves on (so a held key does not skip it).")]
        public float minReadSeconds = 1.2f;
        [Tooltip("Seconds on one task before the guide offers to skip it.")]
        public float stuckSeconds = 120f;
        [Tooltip("Seconds the 'done' mark shows before the next step.")]
        public float doneSeconds = 1.6f;
        [Tooltip("Seconds between searches for nearby fire pits.")]
        public float searchEverySeconds = 0.5f;
        [Tooltip("Game hours after the guide starts in which animals leave the player alone (so a beginner is not killed mid-lesson; not forever, or restarting the guide would be a shield).")]
        public float safeHours = 24f;
        [Tooltip("Seconds to press the end key again to end the guide.")]
        public float confirmEndSeconds = 3f;
        [Tooltip("Seconds a tip stays on screen if Space is not pressed.")]
        public float tipSeconds = 40f;
        [Tooltip("A need (warmth, hunger, thirst, rest) below this many points brings its tip.")]
        public float lowNeed = 35f;
        [Tooltip("A dead animal this close brings the butchering tip (m).")]
        public float carcassMetres = 8f;
    }
}
