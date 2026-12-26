using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;

namespace LastEmber.UI
{
    /// <summary>
    /// The little 3D scene of the brewing screen: a cup by a small fire with the things from the bag around it, far
    /// under the world, seen by its own camera into <see cref="View"/>. Herbs fly into the cup and back out.
    /// </summary>
    public class BrewStage : MonoBehaviour
    {
        private const float Depth = -600f, CupHeight = 0.11f, HerbSize = 0.075f, Ring = 0.23f, FlySeconds = 0.55f;

        public RenderTexture View { get; private set; }

        private Camera cam;
        private GameObject cup;
        private CupVisual look;
        private CupState state;
        private ItemDefinition cupItem;
        private TeaSettings tea;
        private Light fireLight;
        private ParticleSystem splash;
        private float yaw, shownYaw;
        private readonly Dictionary<string, Transform> herbs = new Dictionary<string, Transform>();
        private readonly List<Material> made = new List<Material>();

        private static int Layer => LayerMask.NameToLayer("FirstPerson") >= 0 ? LayerMask.NameToLayer("FirstPerson") : 0;

        public static BrewStage Create(ItemDefinition cupItem, IReadOnlyList<string> ids, int width, int height)
        {
            var stage = new GameObject("BrewStage").AddComponent<BrewStage>();
            stage.transform.position = new Vector3(0f, Depth, 0f);
            stage.Build(cupItem, ids, width, height);
            return stage;
        }

        private void Build(ItemDefinition item, IReadOnlyList<string> ids, int width, int height)
        {
            cupItem = item;
            tea = TeaSettings.Current;
            View = new RenderTexture(width, height, 24) { antiAliasing = 4 };

            cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.035f, 0.025f, 0.018f);
            cam.fieldOfView = 36f;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 5f;
            cam.targetTexture = View;

            // the ground it all stands on
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Put(ground, Vector3.down * 0.011f);
            ground.transform.localScale = new Vector3(0.9f, 0.01f, 0.9f);
            Tint(ground, new Color(0.16f, 0.11f, 0.07f));

            // the little fire behind the cup
            var fireAt = new Vector3(0f, 0f, 0.3f);
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f;
                Dim(Model("stone", 0.05f, fireAt + new Vector3(Mathf.Cos(a), 0.1f, Mathf.Sin(a)) * 0.09f, i * 77f));
            }
            for (int i = 0; i < 3; i++) Model("stick", 0.14f, fireAt + Vector3.up * 0.015f, i * 60f);
            fireLight = Lamp("FireLight", fireAt + new Vector3(0f, 0.22f, -0.05f), new Color(1f, 0.55f, 0.22f), 1.1f, 1.5f);
            Flames(fireAt);
            Lamp("Fill", new Vector3(-0.35f, 0.5f, -0.45f), new Color(0.75f, 0.82f, 1f), 0.5f, 2f);

            if (cupItem != null && cupItem.worldPrefab != null)
            {
                cup = Strip(Instantiate(cupItem.worldPrefab, transform));
                cup.transform.localRotation = Quaternion.identity;
                float scale = Fit(cup, CupHeight);
                state = new CupState { filled = true, heatC = 75f };
                look = CupVisual.Attach(cup, cupItem, () => state, true);
                look.ShownContents = "";
                look.Steep01 = 1f;
                CraftVisual.SetLayer(cup, Layer);
                Stand(cup.transform, Vector3.zero);
            }

            for (int i = 0; i < ids.Count; i++)
            {
                // in a half circle in front, a second row behind when the bag holds many
                int row = i / 9, inRow = Mathf.Min(9, ids.Count - row * 9);
                float a = Mathf.PI * (1.05f + 0.9f * (inRow == 1 ? 0.5f : (i % 9) / (inRow - 1f)));
                var at = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Ring + row * 0.09f);
                var model = Model(ids[i], HerbSize, at, i * 47f);
                if (model != null) herbs[ids[i]] = model.transform;
            }

            if (tea != null)
            {
                var go = new GameObject("Splash") { layer = Layer };
                go.transform.SetParent(transform, false);
                go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                splash = go.AddComponent<ParticleSystem>();
                splash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = splash.main;
                main.startLifetime = 0.4f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.01f);
                main.startColor = new Color(0.75f, 0.85f, 0.9f, 0.9f);
                main.gravityModifier = 1f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.useUnscaledTime = true;
                var emit = splash.emission; emit.rateOverTime = 0f;
                var shape = splash.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 35f; shape.radius = 0.015f;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = tea.liquidMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                splash.Play();
            }
            Look(1f);
        }

        // ---------- looking and picking ----------

        public void Turn(float degrees) => yaw = Mathf.Clamp(yaw + degrees, -75f, 75f);

        /// <summary>The herb under a point of the picture (0..1 both ways), or null.</summary>
        public string Pick(Vector2 point)
        {
            var ray = cam.ViewportPointToRay(point);
            string best = null;
            float near = float.MaxValue;
            foreach (var pair in herbs)
                foreach (var r in pair.Value.GetComponentsInChildren<Renderer>())
                {
                    var bounds = r.bounds;
                    bounds.Expand(0.02f); // needles and petals are thin
                    if (bounds.IntersectRay(ray, out float d) && d < near) { near = d; best = pair.Key; }
                }
            return best;
        }

        public bool PickCup(Vector2 point)
        {
            if (cup == null) return false;
            var ray = cam.ViewportPointToRay(point);
            foreach (var r in cup.GetComponentsInChildren<Renderer>())
                if (r.bounds.IntersectRay(ray)) return true;
            return false;
        }

        // ---------- in and out of the cup ----------

        /// <summary>A copy of the herb flies into the cup (or back out of it); the water takes its colour.</summary>
        public void Fly(string id, bool into, List<string> contents)
        {
            string now = TeaModel.Join(contents);
            if (!herbs.TryGetValue(id, out var herb) || cup == null) { if (look != null) look.ShownContents = now; return; }
            StartCoroutine(Flight(herb, into, now));
        }

        private IEnumerator Flight(Transform herb, bool into, string contents)
        {
            var copy = Instantiate(herb.gameObject, transform).transform;
            var size = copy.localScale;
            Vector3 home = herb.position, water = look.SurfaceCenter;
            Vector3 from = into ? home : water, to = into ? water : home;
            if (!into) look.ShownContents = contents;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / FlySeconds)
            {
                copy.position = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.14f;
                copy.Rotate(0f, 500f * Time.unscaledDeltaTime, 200f * Time.unscaledDeltaTime);
                copy.localScale = size * Mathf.Lerp(1f, 0.45f, into ? t : 1f - t);
                yield return null;
            }
            Destroy(copy.gameObject);
            if (!into) yield break;
            look.ShownContents = contents;
            look.Swirl = 1f;
            PlayerAudio.PlayNamed("plop", 0.5f);
            if (splash != null) { splash.transform.position = water; splash.Emit(18); }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            Look(dt);
            fireLight.intensity = 1.1f * (0.8f + 0.4f * Mathf.PerlinNoise(Time.unscaledTime * 7f, 0.5f));
            if (look != null) look.Swirl = Mathf.MoveTowards(look.Swirl, 0f, dt * 0.6f);
        }

        private void Look(float dt)
        {
            shownYaw = Mathf.Lerp(shownYaw, yaw, Mathf.Clamp01(dt * 10f));
            var target = transform.position + Vector3.up * 0.04f;
            cam.transform.position = target + Quaternion.Euler(36f, shownYaw, 0f) * Vector3.back * 0.82f;
            cam.transform.LookAt(target);
        }

        /// <summary>The same flames as a real campfire (its material is taken from any loaded one).</summary>
        private void Flames(Vector3 at)
        {
            ParticleSystemRenderer source = null;
            foreach (var fire in Resources.FindObjectsOfTypeAll<Campfire>())
                if (fire.Flames != null && (source = fire.Flames.GetComponent<ParticleSystemRenderer>()) != null) break;
            if (source == null) return;
            var go = new GameObject("Flames") { layer = Layer };
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.18f);
            main.useUnscaledTime = true;
            FireLook.Flames(ps, 0.4f, 0.8f);
            var emit = ps.emission; emit.rateOverTime = 14f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 12f; shape.radius = 0.035f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = source.sharedMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
        }

        // ---------- making things ----------

        /// <summary>Sooty, so the fire right beside it does not burn it out to white.</summary>
        private static void Dim(GameObject go)
        {
            if (go == null) return;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(0.3f, 0.27f, 0.25f));
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(block);
        }

        private GameObject Model(string itemId, float size, Vector3 at, float turn)
        {
            var db = PlayerContext.Local != null ? PlayerContext.Local.Bag.Database : null;
            var item = db != null ? db.Get(itemId) : null;
            if (item == null) return null;
            GameObject go;
            if (item.worldPrefab != null) go = Strip(Instantiate(item.worldPrefab, transform));
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Put(go, at);
                Tint(go, item.iconColor);
            }
            go.name = itemId;
            go.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            Fit(go, size);
            Stand(go.transform, at);
            return go;
        }

        private GameObject Strip(GameObject go)
        {
            CraftVisual.Strip(go);
            CraftVisual.SetLayer(go, Layer);
            return go;
        }

        private void Put(GameObject go, Vector3 at)
        {
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            Strip(go);
        }

        private static float Fit(GameObject go, float size)
        {
            if (!HeldItemPose.TryLocalBounds(go.transform, go.transform, out var b)) return 1f;
            float longest = Mathf.Max(b.size.x, b.size.y, b.size.z);
            float scale = longest > 1e-4f ? size / longest : 1f;
            go.transform.localScale = Vector3.one * scale;
            return scale;
        }

        /// <summary>Puts its bottom on the ground at this spot, whatever its pivot.</summary>
        private void Stand(Transform t, Vector3 at)
        {
            t.localPosition = at;
            var renderers = t.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            var want = transform.TransformPoint(at);
            t.position += new Vector3(want.x - b.center.x, want.y - b.min.y, want.z - b.center.z);
        }

        private void Tint(GameObject go, Color c)
        {
            var mat = new Material(tea.bitsMaterial);
            mat.SetColor("_BaseColor", c);
            made.Add(mat);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private Light Lamp(string name, Vector3 at, Color color, float intensity, float range)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.localPosition = at;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            return light;
        }

        private void OnDestroy()
        {
            foreach (var m in made) Destroy(m);
            if (View == null) return;
            cam.targetTexture = null;
            View.Release();
            Destroy(View);
        }
    }
}
