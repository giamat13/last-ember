using System;
using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;

namespace LastEmber.World
{
    /// <summary>
    /// What is seen in a cup (#28): the water or tea (level, colour, always lying flat), ice growing from the rim in,
    /// herb bits floating and turning, and steam as strong as the drink is hot (thick in frost, bent by wind).
    /// Reads a cup state each frame; a cup on the ground shows empty.
    /// </summary>
    public class CupVisual : MonoBehaviour
    {
        private const int Segments = 28;
        private const int MaxBits = 9;

        private Func<CupState> source;
        [SerializeField] private ItemDefinition item;
        private Transform liquid, ice;
        private MeshFilter iceFilter;
        private Renderer liquidRenderer, iceRenderer;
        private readonly List<Transform> bits = new List<Transform>();
        private readonly List<Renderer> bitRenderers = new List<Renderer>();
        private ParticleSystem steam;
        private MaterialPropertyBlock block;
        private float shownLevel, swirlAngle, iceShown = -1f;
        private string shownContents;
        private Color tint;
        private Mesh iceMesh;
        private static Mesh disc;

        /// <summary>0..1 how far the herbs have coloured the water (the brewing animation runs it; a steeped cup is 1).</summary>
        public float Steep01 { get; set; } = 1f;
        /// <summary>Extra stirring: bits whirl round.</summary>
        public float Swirl { get; set; }
        /// <summary>Blowing on it: the steam leans away.</summary>
        public bool Blown { get; set; }
        /// <summary>Contents override while brewing (ingredients so far), else the state's.</summary>
        public string ShownContents { get; set; }
        public Vector3 SurfaceCenter => liquid != null ? liquid.position : transform.position;
        public float Radius => item != null ? item.cupInnerRadius : 0.035f;

        /// <summary>Shows this cup state on a cup model. fresh: a new one (the model's own was just stripped).</summary>
        public static CupVisual Attach(GameObject go, ItemDefinition item, Func<CupState> source, bool fresh = false)
        {
            var v = fresh ? null : go.GetComponent<CupVisual>();
            if (v == null) v = go.AddComponent<CupVisual>();
            v.item = item;
            v.source = source;
            return v;
        }

        private void Start() => Build();

        private void Build()
        {
            if (liquid != null) return;
            var s = TeaSettings.Current;
            block = new MaterialPropertyBlock();
            disc ??= Disc(1f, 0f);
            liquid = Part("Liquid", disc, s != null ? s.liquidMaterial : null, out liquidRenderer, out _);
            ice = Part("Ice", null, s != null ? s.iceMaterial : null, out iceRenderer, out iceFilter);
            for (int i = 0; i < MaxBits; i++)
            {
                var b = Part("Bit" + i, disc, s != null ? s.bitsMaterial : null, out var r, out _);
                b.SetParent(liquid, false);
                bits.Add(b); bitRenderers.Add(r);
            }
            steam = MakeSteam(s != null ? s.steamMaterial : null);
            SetLayer(gameObject.layer);
        }

        private Transform Part(string name, Mesh mesh, Material mat, out Renderer r, out MeshFilter mf)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            r = mr;
            go.SetActive(false);
            return go.transform;
        }

        private ParticleSystem MakeSteam(Material mat)
        {
            var go = new GameObject("Steam");
            go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(1f, 1f, 1f, 0.3f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            main.gravityModifier = -0.02f;
            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = Radius * 0.8f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.35f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.05f; noise.frequency = 1.5f;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = vel.y = vel.z = new ParticleSystem.MinMaxCurve(0f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        private void LateUpdate()
        {
            var s = TeaSettings.Current;
            var c = source?.Invoke();
            if (s == null || liquid == null) return;
            bool filled = c != null && c.filled;
            float target = filled ? 1f : 0f;
            // filling rises, drinking drains: never a jump
            shownLevel = Mathf.MoveTowards(shownLevel, target, Time.deltaTime * (filled ? 1.2f : 1.6f));
            bool show = shownLevel > 0.01f;
            if (liquid.gameObject.activeSelf != show) liquid.gameObject.SetActive(show);
            float iceNow = c != null && filled ? c.ice01 : 0f;
            if (ice.gameObject.activeSelf != (show && iceNow > 0.01f)) ice.gameObject.SetActive(show && iceNow > 0.01f);
            UpdateSteam(c, s, show);
            if (!show) { foreach (var b in bits) if (b.gameObject.activeSelf) b.gameObject.SetActive(false); return; }

            // the surface lies flat whatever the cup does, at its level along the cup's axis
            float h = Mathf.Lerp(item.cupInnerBottom, item.cupInnerTop, Mathf.Lerp(0.15f, 1f, shownLevel));
            liquid.position = transform.TransformPoint(Vector3.up * h);
            var fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            liquid.rotation = Quaternion.LookRotation(fwd.sqrMagnitude > 1e-4f ? fwd : Vector3.forward, Vector3.up);
            float scale = item.cupInnerRadius * Mathf.Lerp(0.75f, 1f, shownLevel) * transform.lossyScale.x;
            liquid.localScale = Vector3.one;
            liquid.localScale = new Vector3(scale / liquid.lossyScale.x, 1f, scale / liquid.lossyScale.z);

            string contents = ShownContents ?? (c != null ? c.contents : "");
            if (contents != shownContents) { shownContents = contents; RefreshBits(contents, s); }
            Color water = s.waterColor;
            Color col = Color.Lerp(water, tint, string.IsNullOrEmpty(contents) ? 0f : Mathf.Clamp01(Steep01));
            block.SetColor("_BaseColor", col);
            liquidRenderer.SetPropertyBlock(block);

            if (iceNow > 0.01f)
            {
                if (Mathf.Abs(iceNow - iceShown) > 0.03f || iceMesh == null)
                {
                    iceShown = iceNow;
                    if (iceMesh != null) Destroy(iceMesh);
                    iceMesh = Disc(1f, iceNow >= 0.99f ? 0f : 1f - iceNow);
                    iceFilter.sharedMesh = iceMesh;
                }
                ice.position = liquid.position + Vector3.up * 0.001f;
                ice.rotation = liquid.rotation;
                ice.localScale = Vector3.one;
                ice.localScale = new Vector3(scale / ice.lossyScale.x, 1f, scale / ice.lossyScale.z);
            }

            // herb bits drift round (fast when stirred), frozen still in ice
            float spin = iceNow >= 0.99f ? 0f : (0.25f + Swirl * 6f) * (1f - iceNow);
            swirlAngle += spin * Time.deltaTime;
            for (int i = 0; i < bits.Count; i++)
            {
                if (!bits[i].gameObject.activeSelf) continue;
                float a = swirlAngle * (1f + 0.3f * (i % 3)) + i * 2.399f;
                float r = 0.25f + 0.55f * ((i * 0.618f) % 1f);
                bits[i].localPosition = new Vector3(Mathf.Cos(a) * r, 0.002f / Mathf.Max(0.001f, scale), Mathf.Sin(a) * r);
                bits[i].localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg * 1.7f + i * 40f, 0f);
            }
        }

        private void RefreshBits(string contents, TeaSettings s)
        {
            var ids = TeaModel.Parse(contents);
            Color sum = Color.black;
            int n = 0;
            for (int i = 0; i < bits.Count; i++) bits[i].gameObject.SetActive(false);
            for (int k = 0; k < ids.Count; k++)
            {
                var ing = s.Find(ids[k]);
                if (ing == null) continue;
                sum += ing.tint; n++;
                for (int j = 0; j < 3; j++)
                {
                    int i = k * 3 + j;
                    if (i >= bits.Count) break;
                    bits[i].gameObject.SetActive(true);
                    float size = ing.fall == TeaFall.Berry ? 0.22f : ing.fall == TeaFall.Needles ? 0.08f : 0.16f;
                    bits[i].localScale = new Vector3(size, 1f, ing.fall == TeaFall.Needles ? size * 4f : size * 0.7f);
                    block.SetColor("_BaseColor", ing.bits);
                    bitRenderers[i].SetPropertyBlock(block);
                }
            }
            tint = n > 0 ? sum / n : s.waterColor;
            tint.a = Mathf.Max(s.waterColor.a, 0.8f);
        }

        private void UpdateSteam(CupState c, TeaSettings s, bool show)
        {
            if (steam == null) return;
            var em = steam.emission;
            float heat = show && c != null && c.ice01 < 1f ? Mathf.InverseLerp(s.warmAboveC - 5f, s.boilingAboveC + 15f, c.heatC) : 0f;
            // frost makes the same heat steam thickly
            var me = LastEmber.Player.PlayerContext.Local;
            float air = me != null ? me.Vitals.AmbientTemperature : 10f;
            float frost = Mathf.Clamp01(-air / 15f);
            var q = QualityManager.Instance;
            float k = q != null && q.HasProfiles ? q.Profile.particleAmount : 1f;
            em.rateOverTime = heat * (10f + 18f * frost) * k;
            steam.transform.position = liquid != null ? liquid.position : transform.position;
            steam.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var vel = steam.velocityOverLifetime;
            Vector3 push = WindSystem.Direction * WindSystem.Strength * 0.12f;
            if (Blown && Camera.main != null) push += Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized * 0.5f;
            vel.x = push.x; vel.y = 0f; vel.z = push.z;
        }

        private void SetLayer(int layer)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        private void OnDestroy()
        {
            if (iceMesh != null) Destroy(iceMesh);
        }

        /// <summary>A flat disc (or a ring when hole > 0) in XZ, radius 1, facing up.</summary>
        private static Mesh Disc(float radius, float hole)
        {
            var m = new Mesh { name = hole > 0f ? "CupRing" : "CupDisc" };
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            if (hole <= 0f)
            {
                v.Add(Vector3.zero); uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= Segments; i++)
                {
                    float a = i * Mathf.PI * 2f / Segments;
                    v.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
                    uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                    if (i > 0) { tri.Add(0); tri.Add(i + 1); tri.Add(i); }
                }
            }
            else
            {
                for (int i = 0; i <= Segments; i++)
                {
                    float a = i * Mathf.PI * 2f / Segments;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    // a ragged inner edge: ice creeps in unevenly
                    float rag = 1f + 0.12f * Mathf.Sin(a * 5f) * (1f - hole);
                    v.Add(d * radius); v.Add(d * radius * Mathf.Clamp01(hole * rag));
                    uv.Add(new Vector2(0.5f + d.x * 0.5f, 0.5f + d.z * 0.5f));
                    uv.Add(new Vector2(0.5f + d.x * 0.5f * hole, 0.5f + d.z * 0.5f * hole));
                    if (i == 0) continue;
                    int o = i * 2, p = o - 2;
                    tri.AddRange(new[] { p, o + 1, o, p, p + 1, o + 1 });
                }
            }
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
