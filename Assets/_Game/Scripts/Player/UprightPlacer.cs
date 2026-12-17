using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>
    /// Holding a keepsake that stands upright (the Christmas figurine): a see-through copy follows your gaze,
    /// green where it can stand, red where not; LMB sets it down there, its front facing you.
    /// </summary>
    public class UprightPlacer : MonoBehaviour
    {
        [SerializeField] private Material ghostValid;
        [SerializeField] private Material ghostInvalid;
        [SerializeField] private LayerMask groundMask = ~0;
        [Tooltip("How far away (m) you can set it down.")]
        [SerializeField] private float reach = 3f;
        [Tooltip("Steepest ground (degrees) it still stands on.")]
        [SerializeField] private float maxSlopeDegrees = 30f;

        private PlayerContext ctx;
        private PlayerEquipment equipment;
        private GameObject ghost;
        private ItemDefinition ghostOf;
        private Renderer[] ghostRenderers;
        private bool valid;
        private Vector3 placePos;
        private Quaternion placeRot;
        private int mask;

        /// <summary>True while the held item is set down instead of swung.</summary>
        public bool Placing => ghost != null && ghost.activeSelf;

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            equipment = GetComponent<PlayerEquipment>();
        }

        private void OnDisable() => Clear();

        private void Update()
        {
            var item = equipment.HeldItem;
            bool show = item != null && item.standsUpright && item.worldPrefab != null
                && !ctx.InputBlocked && !ctx.Vitals.IsDead && !PlayerEquipment.BuildModeActive && ctx.Camera != null;
            if (!show) { if (ghost != null) ghost.SetActive(false); return; }
            if (ghostOf != item) MakeGhost(item);
            ghost.SetActive(true);

            if (mask == 0) mask = groundMask & ~LayerMask.GetMask("Player", "FirstPerson", "Animal"); // GetMask allocates
            var cam = ctx.Camera.transform;
            valid = Physics.Raycast(cam.position, cam.forward, out var hit, reach, mask, QueryTriggerInteraction.Ignore)
                && Vector3.Angle(hit.normal, Vector3.up) <= maxSlopeDegrees
                && RiverWater.BedDepthAt(hit.point) <= 0.02f;
            placePos = valid ? hit.point + Vector3.up * 0.01f : cam.position + cam.forward * reach;
            Vector3 toMe = cam.position - placePos; toMe.y = 0f;
            placeRot = toMe.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toMe.normalized) : Quaternion.identity; // front is local +Z
            ghost.transform.SetPositionAndRotation(placePos, placeRot);
            var m = valid ? ghostValid : ghostInvalid;
            foreach (var r in ghostRenderers)
            {
                if (r.sharedMaterial == m) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Sets the held keepsake down where the ghost stands. False if it can't stand there.</summary>
        public bool TryPlace()
        {
            if (!Placing || !valid) return false;
            var taken = ctx.Bag.Inventory.TakeSlot(equipment.SelectedSlot, 1);
            if (taken == null) return false;
            WorldItem.Spawn(taken, placePos, placeRot);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, placePos);
            GameEvents.InventoryChanged();
            return true;
        }

        private void MakeGhost(ItemDefinition item)
        {
            Clear();
            ghostOf = item;
            ghost = Instantiate(item.worldPrefab);
            ghost.name = "Ghost_" + item.id;
            foreach (var c in ghost.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var rb in ghost.GetComponentsInChildren<Rigidbody>()) Destroy(rb);
            foreach (var mb in ghost.GetComponentsInChildren<MonoBehaviour>()) Destroy(mb);
            foreach (var t in ghost.GetComponentsInChildren<TMPro.TMP_Text>()) t.gameObject.SetActive(false);
            ghostRenderers = ghost.GetComponentsInChildren<MeshRenderer>();
            foreach (var r in ghostRenderers) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Clear()
        {
            if (ghost != null) Destroy(ghost);
            ghost = null; ghostOf = null;
        }
    }
}
