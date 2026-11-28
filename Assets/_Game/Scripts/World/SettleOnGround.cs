using UnityEngine;

namespace LastEmber.World
{
    /// <summary>Holds a loaded item still until the ground under it has been built, then lets physics have it.</summary>
    public class SettleOnGround : MonoBehaviour
    {
        private Rigidbody body;

        public void Hold(Rigidbody rb)
        {
            body = rb;
            body.isKinematic = true;
        }

        private void Update()
        {
            var world = WorldStreamer.Instance;
            var ground = world != null ? world.TerrainAt(transform.position) : null;
            if (ground == null || !ground.gameObject.activeInHierarchy) return;
            if (body != null) body.isKinematic = false;
            Destroy(this);
        }
    }
}
