using UnityEngine;
using LastEmber.Crafting;

namespace LastEmber.Player
{
    /// <summary>Shows the worn hat and body piece on the character (seen in the V view): the item's own model, laid on the head and the chest.</summary>
    public class WornClothes : MonoBehaviour
    {
        [Header("Head piece (a hat): above the head bone, in the body's space (m)")]
        [SerializeField] private float headUp = 0.1f;
        [SerializeField] private float headForward = 0.02f;
        [SerializeField] private float headScale = 1.4f;
        [Header("Body piece (tunic, coat): from the chest bone, in the body's space (m)")]
        [SerializeField] private float bodyUp = 0.02f;
        [SerializeField] private float bodyForward = 0.04f;
        [SerializeField] private float bodyScale = 1f;
        [Tooltip("Tilt (degrees) so the piece lies along the chest instead of standing off it.")]
        [SerializeField] private float bodyTilt = -80f;

        private string headId, bodyId;
        private GameObject head, body;

        /// <summary>Call every frame with what is worn; it rebuilds a piece only when it changes.</summary>
        public void Show(ItemDefinition headItem, ItemDefinition bodyItem)
        {
            var animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return;
            Refresh(ref headId, ref head, headItem, animator.GetBoneTransform(HumanBodyBones.Head), animator.transform, headUp, headForward, headScale, 0f);
            Refresh(ref bodyId, ref body, bodyItem,
                animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest), animator.transform, bodyUp, bodyForward, bodyScale, bodyTilt);
        }

        private static void Refresh(ref string shownId, ref GameObject shown, ItemDefinition item, Transform bone, Transform bodyRoot, float up, float forward, float scale, float tilt)
        {
            string id = item != null ? item.id : null;
            if (id == shownId && (shown != null || id == null)) return;
            shownId = id;
            if (shown != null) Destroy(shown);
            shown = null;
            if (item == null || item.worldPrefab == null || bone == null) return;
            shown = new GameObject("Worn_" + id);
            shown.transform.SetParent(bone, false);
            shown.transform.localScale = Vector3.one / Mathf.Max(1e-4f, bone.lossyScale.x); // true size whatever the rig's scale
            shown.transform.position = bone.position + bodyRoot.up * up + bodyRoot.forward * forward;
            shown.transform.rotation = bodyRoot.rotation * Quaternion.Euler(tilt, 0f, 0f);
            // copy only the look: no colliders, no pickup logic
            foreach (var mf in item.worldPrefab.GetComponentsInChildren<MeshFilter>())
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                var part = new GameObject(mf.name);
                part.transform.SetParent(shown.transform, false);
                Matrix4x4 m = item.worldPrefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                part.transform.localPosition = m.GetColumn(3);
                part.transform.localRotation = m.rotation;
                part.transform.localScale = m.lossyScale * scale;
                part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                part.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
            }
        }
    }
}
