using LastEmber.World;
using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>Debug "aim on": while aiming a throw, the flight path and the spot it will hit (without hand shake).</summary>
    public class ThrowPreview : MonoBehaviour
    {
        /// <summary>For this run only; not saved.</summary>
        public static bool On;

        private const int MaxPoints = 240;
        private const float Step = 1f / 60f, MarkSize = 0.18f;

        private readonly Vector3[] points = new Vector3[MaxPoints];
        private LineRenderer line;
        private Transform mark;
        private PlayerContext ctx;
        private PlayerEquipment equipment;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOn() => On = false;

        private void Start()
        {
            ctx = GetComponent<PlayerContext>();
            equipment = GetComponent<PlayerEquipment>();
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", new Color(1f, 0.55f, 0.2f));
            line = new GameObject("ThrowPath").AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.widthMultiplier = 0.02f;
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "ThrowMark";
            Destroy(sphere.GetComponent<Collider>());
            sphere.GetComponent<Renderer>().sharedMaterial = material;
            mark = sphere.transform;
            mark.localScale = Vector3.one * MarkSize;
        }

        private void LateUpdate()
        {
            var item = equipment.HeldItem;
            bool shooting = equipment.Bow.Drawing;
            bool show = On && item != null && (equipment.IsAiming || shooting);
            int count = 0;
            bool hit = false;
            if (show)
            {
                var cam = ctx.Camera.transform;
                // the same start and flight as ThrownProjectile
                count = ThrownProjectile.Predict(shooting ? PlayerBow.Start(cam) : cam.position + cam.forward * 0.6f + cam.right * 0.15f,
                    cam.forward * (shooting ? equipment.Bow.Speed : item.throwSpeed), Step, points, out hit);
            }
            line.enabled = show;
            mark.gameObject.SetActive(hit);
            if (!show) return;
            line.positionCount = count;
            line.SetPositions(points);
            if (hit) mark.position = points[count - 1];
        }

        private void OnDestroy()
        {
            if (line != null) Destroy(line.gameObject);
            if (mark != null) Destroy(mark.gameObject);
        }
    }
}
