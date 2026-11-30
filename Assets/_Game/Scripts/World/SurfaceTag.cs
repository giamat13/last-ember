using UnityEngine;

namespace LastEmber.World
{
    /// <summary>Marks an object's surface for footstep sounds.</summary>
    public class SurfaceTag : MonoBehaviour
    {
        [Tooltip("Snowy surface. Takes precedence over stone for footstep sounds.")]
        public bool snow;
        public bool stone = true;
    }
}
