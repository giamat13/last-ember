using System;
using UnityEngine;

namespace LastEmber.Crafting
{
    /// <summary>How the hands move while preparing an item (#164).</summary>
    public enum WorkMotion { Knap, Carve, Twist, Wrap, Weave }

    public enum CraftHand { Left, Right }

    /// <summary>
    /// One thing in the hands while a recipe is being made: an ingredient, the tool, or the item itself at some
    /// stage. Together a recipe's pieces show the item being made: parts come together, lashing winds on, a cord
    /// grows as it is twisted, a point appears as it is carved.
    /// </summary>
    [Serializable]
    public class CraftPiece
    {
        [Tooltip("Model shown: an item's world model, or a stage model (Prefabs/Craft).")]
        public GameObject model;
        [Tooltip("Only this child of the model is shown (one part of it, e.g. the axe head). Empty: all of it.")]
        public string part;
        public CraftHand hand;
        [Tooltip("Where the middle of the whole model sits in the hand, its turn and its size.")]
        public Vector3 position;
        public Vector3 euler;
        public float scale = 1f;
        [Tooltip("Share of the work (0-1) in which it is in the hand.")]
        public Vector2 shown = new Vector2(0f, 1f);
        [Tooltip("Comes in from this offset (hand space) when it appears, e.g. the axe head moving onto the handle.")]
        public Vector3 comeFrom;
        [Tooltip("Share of its time it takes to come in.")]
        [Range(0.05f, 1f)] public float comeShare = 0.25f;
        [Tooltip("Grows along an axis while shown (twisting, weaving, lashing); a falling range makes it shrink (used up).")]
        public bool reveal;
        [Tooltip("Model-space axis it grows along.")]
        public Vector3 revealAxis = Vector3.forward;
        [Tooltip("Share of its length visible when it appears and when it goes.")]
        public Vector2 revealRange = new Vector2(0f, 1f);
        [Tooltip("Carved: its 'Blank' blend shape goes from rough (100) to finished (0) while shown.")]
        public bool carve;

        /// <summary>0..1 through its own window, or -1 when it is not in the hand at this point of the work.</summary>
        public float Local(float progress01)
        {
            if (progress01 < shown.x || progress01 > shown.y || (progress01 == shown.y && shown.y < 1f)) return -1f;
            return Mathf.InverseLerp(shown.x, shown.y, progress01);
        }

        /// <summary>Share of its length visible at a point of its window.</summary>
        public float Revealed(float local) => Mathf.Lerp(revealRange.x, revealRange.y, local);

        /// <summary>How far it still is from its place (1 = at comeFrom, 0 = arrived).</summary>
        public float Away(float local) => 1f - Mathf.SmoothStep(0f, 1f, local / comeShare);
    }
}
