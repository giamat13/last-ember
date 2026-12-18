using LastEmber.Core;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>
    /// A rare prize lying in the world catches the light: a short twinkle every few seconds and a faint glow at night,
    /// and the grass around it is flattened, so a small thing is found. Added in code only where an event lays a prize down
    /// (not to items the player sets down), and gone when it is picked up.
    /// </summary>
    public class PrizeGlint : MonoBehaviour
    {
        [Tooltip("Size of the twinkle in metres, close up.")]
        [SerializeField] private float size = 0.5f;
        [Tooltip("The twinkle grows with distance up to this many times, so it still shows from afar.")]
        [SerializeField] private float farGrowth = 6f;
        [Tooltip("Distance (m) at which the twinkle starts to grow.")]
        [SerializeField] private float growFrom = 4f;
        [Tooltip("Seconds between twinkles.")]
        [SerializeField] private float twinkleSeconds = 1.6f;
        [Tooltip("How long one twinkle lasts (s).")]
        [SerializeField] private float flashSeconds = 0.5f;
        [Tooltip("Steady shine between twinkles at night (0-1).")]
        [SerializeField] private float nightShine = 0.5f;
        [Tooltip("Beyond this distance (m) nothing is drawn.")]
        [SerializeField] private float visibleRange = 60f;
        [Tooltip("The faint glow at night: range (m) and brightness.")]
        [SerializeField] private float lightRange = 2.5f;
        [SerializeField] private float lightIntensity = 1.2f;
        [SerializeField] private Color color = new Color(1f, 0.95f, 0.82f);
        [Tooltip("Flatten the grass around it (the wolf lay there, the fall scorched it).")]
        [SerializeField] private bool clearGrass = true;

        private static Material material;
        private Transform sparkle;
        private Renderer sparkleRenderer;
        private Light glow;
        private float phase;
        private float top;

        // Start, not OnEnable: a placement ghost made from the same prefab loses its scripts before Start runs
        private void Start()
        {
            if (clearGrass) gameObject.AddComponent<GrassClearer>();
            phase = Random.value * twinkleSeconds;
            var b = new Bounds(transform.position, Vector3.zero);
            foreach (var r in GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            top = b.max.y - transform.position.y + 0.05f;

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Glint";
            sparkle = q.transform;
            sparkleRenderer = q.GetComponent<Renderer>();
            sparkleRenderer.sharedMaterial = Material();
            sparkleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sparkleRenderer.receiveShadows = false;

            var lg = new GameObject("GlintLight");
            lg.transform.SetParent(transform, false);
            lg.transform.localPosition = Vector3.up * 0.15f;
            glow = lg.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = color;
            glow.range = lightRange;
            glow.intensity = lightIntensity;
            glow.shadows = LightShadows.None;
        }

        private void OnDestroy()
        {
            if (sparkle != null) Destroy(sparkle.gameObject); // not a child: the twinkle must not tilt or scale with the prize
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || sparkle == null) return;
            Vector3 at = transform.position + Vector3.up * top;
            float dist = Vector3.Distance(cam.transform.position, at);
            bool near = dist < visibleRange;
            bool night = GameClock.IsNight;
            glow.enabled = near && night;
            float t = Mathf.Repeat(Time.time + phase, twinkleSeconds);
            float flash = t < flashSeconds ? Mathf.Sin(t / flashSeconds * Mathf.PI) : 0f;
            float k = Mathf.Max(flash, night ? nightShine : 0f);
            sparkleRenderer.enabled = near && k > 0.01f;
            if (!sparkleRenderer.enabled) return;
            sparkle.position = at;
            sparkle.rotation = Quaternion.LookRotation(sparkle.position - cam.transform.position) * Quaternion.Euler(0f, 0f, flash * 45f);
            sparkle.localScale = Vector3.one * (size * Mathf.Clamp(dist / growFrom, 1f, farGrowth) * (0.4f + 0.6f * k));
        }

        /// <summary>A four-pointed star of light, made once in code (no asset to ship).</summary>
        private Material Material()
        {
            if (material != null) return material;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "T_Glint" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float rays = Mathf.Max(Mathf.Exp(-Mathf.Abs(u) * 30f) * (1f - Mathf.Abs(v)), Mathf.Exp(-Mathf.Abs(v) * 30f) * (1f - Mathf.Abs(u)));
                    float a = Mathf.Clamp01(Mathf.Exp(-r * 7f) + rays);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            material = new Material(shader) { name = "M_Glint", renderQueue = 3100 };
            material.SetTexture("_BaseMap", tex);
            material.SetColor("_BaseColor", color * 2f);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f); // additive
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            return material;
        }
    }
}
