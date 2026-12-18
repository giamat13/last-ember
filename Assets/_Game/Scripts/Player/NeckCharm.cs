using UnityEngine;
using LastEmber.Crafting;

namespace LastEmber.Player
{
    /// <summary>Hangs the worn neck item (the moon amulet) on a body's chest, so friends see it online.</summary>
    public class NeckCharm : MonoBehaviour
    {
        [Tooltip("Where the charm hangs from the chest bone, in the body's space (m): up, and forward out of the chest.")]
        [SerializeField] private Vector2 offset = new Vector2(0.07f, 0.18f);
        [Tooltip("Size of the charm on the body (x its world model).")]
        [SerializeField] private float scale = 1.3f;
        [Tooltip("Tilt (degrees) so the charm lies along the chest instead of standing off it.")]
        [SerializeField] private float tilt = -14f;
        [Tooltip("The hide thong round the neck: loop radius (m), height above the neck bone, thickness.")]
        [SerializeField] private float thongRadius = 0.075f;
        [SerializeField] private float thongLift = -0.02f;
        [SerializeField] private float thongWidth = 0.007f;
        [SerializeField] private Color thongColor = new Color(0.22f, 0.14f, 0.08f);

        private static Material thongMaterial;

        private string shownId;
        private GameObject shown;

        public void Show(ItemDefinition item)
        {
            string id = item != null ? item.id : null;
            if (id == shownId && (shown != null || id == null)) return;
            shownId = id;
            if (shown != null) Destroy(shown);
            if (item == null || item.worldPrefab == null) return;
            var animator = GetComponentInChildren<Animator>();
            Transform chest = animator != null && animator.isHuman
                ? animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest)
                : null;
            Transform neck = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Neck) : null;
            if (chest == null) return;
            // bones point every which way: place it by the body's own up and forward, then let the chest carry it
            Transform body = animator.transform;
            shown = new GameObject("NeckCharm");
            shown.transform.SetParent(chest, false);
            shown.transform.localScale = Vector3.one / Mathf.Max(1e-4f, chest.lossyScale.x); // true size whatever the rig's scale
            shown.transform.position = chest.position + body.up * offset.x + body.forward * offset.y;
            shown.transform.rotation = body.rotation * Quaternion.Euler(tilt, 180f, 0f); // the carved face looks out, lying on the chest's slope
            if (neck != null) AddThong(neck.position, shown.transform.position, body);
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

        /// <summary>A loop round the neck and two strands down to the charm.</summary>
        private void AddThong(Vector3 neck, Vector3 charm, Transform body)
        {
            const int loop = 14;
            var pts = new Vector3[loop + 3];
            Vector3 c = neck + body.up * thongLift;
            Vector3 top = charm + body.up * 0.1f * scale; // where the strands meet the disc's hole
            // from the left of the throat, round the back, to the right of the throat, then down to the charm and back up
            for (int i = 0; i <= loop; i++)
            {
                float a = Mathf.Lerp(-110f, 110f, i / (float)loop) * Mathf.Deg2Rad;
                pts[i] = c + body.right * Mathf.Sin(a) * thongRadius - body.forward * Mathf.Cos(a) * thongRadius;
            }
            pts[loop + 1] = top;
            pts[loop + 2] = pts[0];
            var lineGo = new GameObject("Thong");
            lineGo.transform.SetParent(shown.transform, true);
            var line = lineGo.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            for (int i = 0; i < pts.Length; i++) pts[i] = lineGo.transform.InverseTransformPoint(pts[i]);
            line.positionCount = pts.Length;
            line.SetPositions(pts);
            line.widthMultiplier = thongWidth;
            line.numCornerVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (thongMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader != null) thongMaterial = new Material(shader) { color = thongColor };
            }
            line.sharedMaterial = thongMaterial;
        }
    }
}
