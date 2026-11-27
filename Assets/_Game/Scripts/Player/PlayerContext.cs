using UnityEngine;
using LastEmber.Crafting;

namespace LastEmber.Player
{
    /// <summary>
    /// The player's components in one place, handed to interactables so they can act on the player
    /// without searching the scene.
    /// </summary>
    public class PlayerContext : MonoBehaviour
    {
        public static PlayerContext Local { get; private set; }

        public PlayerMotor Motor { get; private set; }
        public PlayerLook Look { get; private set; }
        public PlayerVitals Vitals { get; private set; }
        public PlayerInventory Bag { get; private set; }
        public PlayerEquipment Equipment { get; private set; }
        public PlayerInteractor Interactor { get; private set; }
        public PlayerControls Controls { get; private set; }
        public Camera Camera { get; private set; }

        /// <summary>True while a menu/panel owns the mouse.</summary>
        public bool InputBlocked { get; set; }

        private void Awake()
        {
            Local = this;
            Controls = new PlayerControls();
            Motor = GetComponent<PlayerMotor>();
            Look = GetComponent<PlayerLook>();
            Vitals = GetComponent<PlayerVitals>();
            Bag = GetComponent<PlayerInventory>();
            Equipment = GetComponent<PlayerEquipment>();
            Interactor = GetComponent<PlayerInteractor>();
            Camera = GetComponentInChildren<Camera>();
        }

        private void OnEnable() => Controls.Enable();
        private void OnDisable() => Controls.Disable();
        private void OnDestroy() { if (Local == this) Local = null; }

        public ItemDefinition HeldItem => Equipment != null ? Equipment.HeldItem : null;
    }
}
