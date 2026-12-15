using System;
using UnityEngine;
using LastEmber.Crafting;

namespace LastEmber.Player
{
    public enum WorkDebris { None, Dust, Chips }

    /// <summary>How the two arms move for one kind of work (#164). Offsets are camera space, turns in degrees.</summary>
    [Serializable]
    public struct WorkShape
    {
        public WorkMotion motion;
        [Tooltip("Where each arm goes while working, so the hands meet over the work in front of the chest.")]
        public Vector3 rightPose, rightPoseEuler, leftPose, leftPoseEuler;
        [Tooltip("Each beat is a blow (wind-up, fast strike, slow return); otherwise a smooth back-and-forth.")]
        public bool blow;
        [Tooltip("Per beat: move and turn on the stroke; the circle part (a quarter beat later) makes a loop, for winding.")]
        public Vector3 rightStroke, rightStrokeEuler, rightCircle;
        public Vector3 leftStroke, leftStrokeEuler;
        [Tooltip("What flies off the work at each beat.")]
        public WorkDebris debris;
    }
}
