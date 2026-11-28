using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>
    /// One collider that holds many things to interact with (the trees of a terrain). Sits on the collider's object.
    /// </summary>
    public interface IPointInteractable
    {
        /// <summary>What is at the point looked at, or null. The same thing must give the same instance every time.</summary>
        IInteractable At(Vector3 point);
    }
}
