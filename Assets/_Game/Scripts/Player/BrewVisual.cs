using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using LastEmber.Building;

namespace LastEmber.Player
{
    /// <summary>
    /// Making tea in the hands (#28), first person. Bark cup: the cup in the left hand, a red-hot stone lifted from the
    /// fire between two sticks and dropped in (hiss, steam, splash, bubbles, its glow dying under the water); then each
    /// herb in turn, torn, crumbled, sliced or dropped berry by berry, colouring the water; a twig stirs it round; the cup
    /// comes up to the face, steaming. Fired clay: held over the flames in a scrap of hide until it boils.
    /// E skips. Low quality: no light from the stone, less steam.
    /// </summary>
    public class BrewVisual : MonoBehaviour
    {
        private PlayerContext ctx;
        private FirstPersonHands hands;
        private CraftVisual anchors;
        private TeaSettings s;
        private readonly List<GameObject> props = new List<GameObject>();
        private readonly List<Renderer> hidden = new List<Renderer>();
        private readonly List<Material> made = new List<Material>();

        private GameObject cup;
        private CupVisual look;
        private CupState state;
        private ItemDefinition cupItem;
        private ParticleSystem bubbles, burst, splash, flames;
        private Volume dofVolume;
        private bool skip;

        // the pose asked of the hands this frame
        private Vector3 leftExtra, leftEuler, rightEuler, rightTarget;
        private float reach;

        public bool Playing { get; private set; }

        private void Awake()
        {
            ctx = GetComponentInParent<PlayerContext>();
            hands = GetComponent<FirstPersonHands>();
            anchors = GetComponent<CraftVisual>();
        }

        private Transform Cam => ctx.Camera.transform;
        private int Layer => anchors.WorkPoint.gameObject.layer;
        private bool Rich => QualityManager.Instance == null || QualityManager.Instance.Level >= 1;

        public void Play(ItemDefinition cupItem, CupState from, List<string> herbs, bool reheat, Campfire fire, Action done)
        {
            if (Playing || cupItem == null || cupItem.worldPrefab == null) { done?.Invoke(); return; }
            s = TeaSettings.Current;
            this.cupItem = cupItem;
            StartCoroutine(Run(from, herbs, reheat, fire, done));
        }

        private void Update()
        {
            if (!Playing) return;
            if (ctx.Controls.Interact.WasPressedThisFrame()) skip = true;
            hands.Brew(leftExtra, leftEuler, rightEuler, anchors.RightPoint, rightTarget, reach);
            if (cup != null)
            {
                // the cup stays upright whatever the arm does, as a hand would keep it
                var fwd = Vector3.ProjectOnPlane(Cam.forward, Vector3.up);
                cup.transform.rotation = Quaternion.LookRotation(fwd.sqrMagnitude > 1e-4f ? fwd : Vector3.forward, Vector3.up);
                look.Steep01 = Mathf.MoveTowards(look.Steep01, string.IsNullOrEmpty(look.ShownContents) ? 0f : 1f, Time.deltaTime * 0.3f);
                look.Swirl = Mathf.MoveTowards(look.Swirl, 0f, Time.deltaTime * 0.5f);
            }
        }

        private IEnumerator Run(CupState from, List<string> herbs, bool reheat, Campfire fire, Action done)
        {
            Playing = true; skip = false;
            ctx.Brewing = true;
            leftExtra = leftEuler = rightEuler = Vector3.zero; reach = 0f;
            Setup(from, reheat);
            yield return Phase(0.5f, t => { }); // hands come together over the cup

            if (cupItem.cupOnFire) yield return OverFire(fire);
            else yield return Stone(reheat || herbs.Count <= 1 ? 1f : 0.6f);
            if (!reheat)
            {
                for (int i = 0; i < herbs.Count; i++)
                {
                    yield return Herb(herbs, i);
                    // a third herb cools it: a second stone
                    if (i == 1 && herbs.Count == 3 && !cupItem.cupOnFire) yield return Stone(1f, 0.8f);
                }
                if (herbs.Count > 0) yield return Stir();
            }
            yield return Raise();
            Cleanup();
            Playing = false;
            ctx.Brewing = false;
            done?.Invoke();
        }

        // ---------- setup ----------

        private void Setup(CupState from, bool reheat)
        {
            state = from.Clone();
            state.filled = true;
            hidden.Clear();
            var held = ctx.Equipment.HeldVisual;
            if (held != null)
                foreach (var r in held.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
            cup = Instantiate(cupItem.worldPrefab, anchors.WorkPoint);
            cup.name = "Brew_Cup";
            CraftVisual.Strip(cup);
            cup.transform.localPosition = Vector3.zero;
            cup.transform.localRotation = Quaternion.identity;
            cup.transform.localScale = Vector3.one;
            // the hand holds it round the middle
            if (HeldItemPose.TryLocalBounds(cup.transform, anchors.WorkPoint, out var b)) cup.transform.localPosition = -b.center;
            look = CupVisual.Attach(cup, cupItem, () => state, true);
            look.ShownContents = reheat ? state.contents : "";
            look.Steep01 = reheat ? 1f : 0f;
            CraftVisual.SetLayer(cup, Layer);
            props.Add(cup);
            bubbles = Particles("Bubbles", s.steamMaterial, cup.transform, local: true);
            var bm = bubbles.main;
            bm.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            bm.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
            bm.startSize = new ParticleSystem.MinMaxCurve(0.003f, 0.007f);
            bm.startColor = new Color(1f, 1f, 1f, 0.7f);
            var bs = bubbles.shape; bs.shapeType = ParticleSystemShapeType.Circle; bs.radius = cupItem.cupInnerRadius * 0.7f;
            bubbles.transform.localPosition = Vector3.up * (cupItem.cupInnerBottom + 0.005f);
            bubbles.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            burst = Particles("SteamBurst", s.steamMaterial, cup.transform, local: false);
            var um = burst.main;
            um.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            um.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            um.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            um.startColor = new Color(1f, 1f, 1f, 0.45f);
            um.gravityModifier = -0.05f;
            var usz = burst.sizeOverLifetime; usz.enabled = true; usz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.5f));
            Fade(burst);
            burst.transform.localPosition = Vector3.up * cupItem.cupInnerTop;
            burst.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var bsh = burst.shape; bsh.shapeType = ParticleSystemShapeType.Cone; bsh.angle = 25f; bsh.radius = cupItem.cupInnerRadius * 0.6f;
            splash = Particles("Splash", s.liquidMaterial, cup.transform, local: false);
            var sm = splash.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.003f, 0.008f);
            sm.startColor = new Color(0.75f, 0.85f, 0.9f, 0.9f);
            sm.gravityModifier = 1f;
            splash.transform.localPosition = Vector3.up * cupItem.cupInnerTop;
            splash.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ssh = splash.shape; ssh.shapeType = ParticleSystemShapeType.Cone; ssh.angle = 35f; ssh.radius = 0.01f;
            DepthOfFieldOn();
        }

        private ParticleSystem Particles(string name, Material mat, Transform parent, bool local)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = Layer;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.maxParticles = Rich ? 120 : 40;
            var em = ps.emission; em.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        private static void Fade(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        private int Amount(int n) => Rich ? n : Mathf.Max(1, n / 3);

        // ---------- phases ----------

        private IEnumerator Phase(float seconds, Action<float> step)
        {
            if (skip) { step(1f); yield break; }
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, seconds))
            {
                if (skip) break;
                step(t);
                yield return null;
            }
            step(1f);
        }

        private Vector3 Surface => look.SurfaceCenter;
        private Vector3 Above(float h) => Surface + Vector3.up * h;
        private Vector3 OffRight => Surface + Cam.right * 0.2f - Cam.up * 0.08f;

        private static Vector3 Arc(Vector3 a, Vector3 b, float t, float lift) =>
            Vector3.Lerp(a, b, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * lift;

        /// <summary>A red-hot stone lifted on two sticks and dropped in.</summary>
        private IEnumerator Stone(float heatShare, float speed = 1f)
        {
            var stone = Prop("stone", 0.04f);
            if (stone == null) { stone = GameObject.CreatePrimitive(PrimitiveType.Sphere); Strip(stone, 0.035f); }
            var glow = new Material(s.hotStoneMaterial);
            made.Add(glow);
            foreach (var r in stone.GetComponentsInChildren<Renderer>()) r.sharedMaterial = glow;
            Light light = null;
            if (Rich)
            {
                light = new GameObject("StoneLight").AddComponent<Light>();
                light.transform.SetParent(stone.transform, false);
                light.type = LightType.Point; light.color = new Color(1f, 0.45f, 0.15f); light.range = 0.7f; light.intensity = 1.6f;
                light.shadows = LightShadows.None;
            }
            var tongs = Tongs();
            Vector3 start = OffRight;
            float heat0 = state.heatC, heat1 = Mathf.Lerp(state.heatC, s.brewHeatC, heatShare);
            bool hissed = false;
            Color hot = s.hotStoneMaterial.GetColor("_EmissionColor");
            yield return Phase(s.stoneSeconds * speed, t =>
            {
                Vector3 over = Above(0.05f);
                Vector3 bottom = cup.transform.TransformPoint(Vector3.up * (cupItem.cupInnerBottom + 0.012f));
                float carry = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.42f, t));
                float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.5f, t));
                float away = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.95f, t));
                Vector3 tip = t < 0.55f ? Arc(start, over, carry, 0.05f) : Vector3.Lerp(over, start, away);
                // the stone: carried, then let go: falls, plunges and sinks
                float fall = Mathf.InverseLerp(0.46f, 0.53f, t);
                Vector3 stonePos = t < 0.46f ? tip : t < 0.53f ? Vector3.Lerp(over, Surface, fall * fall)
                    : Vector3.Lerp(Surface, bottom, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.53f, 0.7f, t)));
                stone.transform.position = stonePos;
                stone.transform.rotation = Quaternion.Euler(t * 140f, t * 60f, 0f);
                PoseTongs(tongs, tip, open);
                rightTarget = TongsGrip(tip);
                reach = 1f - away * 0.8f;
                rightEuler = new Vector3(-10f, 0f, -20f) * (1f - away);
                if (!hissed && t >= 0.53f)
                {
                    hissed = true;
                    PlayerAudio.PlayNamed("hiss", 0.7f);
                    burst.Emit(Amount(36));
                    splash.Emit(Amount(16));
                    ctx.Look.Shake(0.02f);
                }
                if (hissed)
                {
                    float under = Mathf.InverseLerp(0.53f, 1f, t);
                    state.heatC = Mathf.Lerp(heat0, heat1, Mathf.SmoothStep(0f, 1f, under));
                    state.ice01 = Mathf.Max(0f, state.ice01 - Time.deltaTime);
                    var em = bubbles.emission; em.rateOverTime = Amount(70) * (1f - under * 0.6f);
                    glow.SetColor("_EmissionColor", Color.Lerp(hot, Color.black, under));
                    if (light != null) light.intensity = 1.6f * (1f - under);
                }
            });
            tongs.SetActive(false);
            if (light != null) Destroy(light.gameObject);
            if (!skip) PlayerAudio.PlayNamed("bubble", 0.35f);
            var e2 = bubbles.emission; e2.rateOverTime = Amount(18);
        }

        private GameObject Tongs()
        {
            var root = new GameObject("Tongs");
            for (int i = 0; i < 2; i++)
            {
                var stick = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Strip(stick, 1f);
                stick.transform.SetParent(root.transform, false);
                stick.transform.localScale = new Vector3(0.007f, 0.11f, 0.007f);
                foreach (var r in stick.GetComponentsInChildren<Renderer>()) r.sharedMaterial = s.twigMaterial;
            }
            root.layer = Layer;
            CraftVisual.SetLayer(root, Layer);
            props.Add(root);
            return root;
        }

        private Vector3 TongsGrip(Vector3 tip) => tip + Cam.right * 0.13f + Vector3.up * 0.035f - Cam.forward * 0.03f;

        /// <summary>Two sticks from the hand down to the tip, pinched together or opened to let go.</summary>
        private void PoseTongs(GameObject tongs, Vector3 tip, float open)
        {
            Vector3 grip = TongsGrip(tip);
            Vector3 side = Vector3.Cross(tip - grip, Cam.forward).normalized;
            for (int i = 0; i < 2; i++)
            {
                var stick = tongs.transform.GetChild(i);
                Vector3 end = tip + side * ((i == 0 ? 1f : -1f) * (0.012f + 0.022f * open));
                stick.position = (grip + end) * 0.5f;
                stick.up = (grip - end).normalized;
                stick.localScale = new Vector3(0.007f, Vector3.Distance(grip, end) * 0.5f, 0.007f);
            }
        }

        /// <summary>Fired clay: held over the flames in a scrap of hide until it rolls with bubbles.</summary>
        private IEnumerator OverFire(Campfire fire)
        {
            var hide = Prop("hide", 0.09f);
            flames = Particles("Flames", fire != null && fire.Flames != null ? fire.Flames.GetComponent<ParticleSystemRenderer>().sharedMaterial : s.steamMaterial, cup.transform, false);
            var fm = flames.main;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            fm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            fm.startColor = new Color(1f, 0.6f, 0.25f, 0.9f);
            var fs = flames.shape; fs.shapeType = ParticleSystemShapeType.Cone; fs.angle = 12f; fs.radius = cupItem.cupInnerRadius;
            flames.transform.localPosition = Vector3.down * 0.06f;
            flames.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            Fade(flames);
            Light light = null;
            if (Rich)
            {
                light = new GameObject("FireLight").AddComponent<Light>();
                light.transform.SetParent(cup.transform, false);
                light.transform.localPosition = Vector3.down * 0.05f;
                light.type = LightType.Point; light.color = new Color(1f, 0.5f, 0.2f); light.range = 0.8f; light.intensity = 0f;
            }
            float heat0 = state.heatC;
            bool boiling = false;
            yield return Phase(s.fireHeatSeconds, t =>
            {
                float down = Mathf.Sin(Mathf.InverseLerp(0f, 1f, t) * Mathf.PI);
                leftExtra = new Vector3(0.02f, -0.07f, 0.09f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(down * 1.6f));
                var em = flames.emission; em.rateOverTime = Amount(40) * Mathf.Clamp01(down * 2f);
                if (light != null) light.intensity = 1.4f * Mathf.Clamp01(down * 2f) * (0.8f + Mathf.PerlinNoise(Time.time * 9f, 0f) * 0.4f);
                if (hide != null)
                {
                    // the hide wraps the hot side of the cup, the right hand on it
                    hide.transform.position = cup.transform.position + Cam.right * (cupItem.cupInnerRadius + 0.01f) + Vector3.up * 0.03f;
                    rightTarget = hide.transform.position;
                    reach = Mathf.Clamp01(t * 4f);
                }
                state.heatC = Mathf.Lerp(heat0, s.brewHeatC, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.85f, t)));
                state.ice01 = Mathf.Max(0f, state.ice01 - Time.deltaTime);
                var be = bubbles.emission; be.rateOverTime = Amount(90) * Mathf.InverseLerp(0.2f, 0.8f, t);
                if (!boiling && t > 0.3f) { boiling = true; if (!skip) PlayerAudio.PlayNamed("bubble", 0.45f); }
                if (t > 0.8f && Rich && Time.frameCount % 6 == 0) burst.Emit(1);
            });
            leftExtra = Vector3.zero;
            if (light != null) Destroy(light.gameObject);
            var e2 = flames.emission; e2.rateOverTime = 0f;
            var e3 = bubbles.emission; e3.rateOverTime = Amount(25);
            if (hide != null) hide.SetActive(false);
            reach = 0f;
        }

        /// <summary>One herb into the cup, the way that herb goes in.</summary>
        private IEnumerator Herb(List<string> herbs, int index)
        {
            var ing = s.Find(herbs[index]);
            if (ing == null || ing.item == null) yield break;
            var held = Prop(ing.item.id, ing.fall == TeaFall.Berry ? 0.045f : 0.06f);
            if (held == null) { held = GameObject.CreatePrimitive(PrimitiveType.Cube); Strip(held, 0.035f); Tint(held, ing.bits); }
            Vector3 baseScale = held.transform.localScale;
            Vector3 start = OffRight;
            var falling = new List<(Transform t, float born, Vector3 from, float spin)>();
            int dropped = 0, pieces = ing.fall == TeaFall.Berry ? 3 : ing.fall == TeaFall.Slice ? 4 : Amount(9);
            bool landed = false;
            yield return Phase(s.ingredientSeconds, t =>
            {
                Vector3 over = Above(0.06f) + Cam.right * 0.012f;
                float come = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.3f, t));
                float go = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, t));
                Vector3 at = Vector3.Lerp(Arc(start, over, come, 0.03f), start, go);
                // tearing and crumbling: the hand works in small jerks
                float work = Mathf.InverseLerp(0.3f, 0.8f, t);
                float jerk = work > 0f && work < 1f ? Mathf.Sin(work * Mathf.PI * (ing.fall == TeaFall.Berry ? 3f : 8f)) : 0f;
                held.transform.position = at + Vector3.up * 0.004f * jerk;
                held.transform.rotation = Quaternion.LookRotation(Cam.forward, Vector3.up) * Quaternion.Euler(20f * jerk, 0f, 35f + 15f * jerk);
                // what is left in the hand gets smaller as it goes in
                held.transform.localScale = baseScale * Mathf.Lerp(1f, ing.fall == TeaFall.Berry ? 0.55f : 0.15f, work);
                rightTarget = at + Cam.right * 0.03f + Vector3.up * 0.015f;
                reach = 1f - go;
                rightEuler = new Vector3(-12f, 0f, -12f + 10f * jerk);
                int due = Mathf.FloorToInt(work * pieces);
                while (dropped < due && dropped < pieces)
                {
                    var bit = Bit(ing);
                    falling.Add((bit, Time.time, at + UnityEngine.Random.insideUnitSphere * 0.008f, UnityEngine.Random.Range(-1f, 1f)));
                    dropped++;
                    if (ing.fall == TeaFall.Slice) PlayerAudio.Play(PlayerAudio.Sfx.Craft, 0.12f);
                    else if (ing.fall != TeaFall.Berry && dropped % 3 == 1) PlayerAudio.Play(PlayerAudio.Sfx.Pickup, 0.1f);
                }
                for (int i = falling.Count - 1; i >= 0; i--)
                {
                    var f = falling[i];
                    float age = Time.time - f.born;
                    bool heavy = ing.fall == TeaFall.Berry || ing.fall == TeaFall.Slice || ing.fall == TeaFall.Root;
                    // leaves and petals flutter down, berries and slices drop
                    float y = heavy ? 0.5f * 9.8f * age * age : age * 0.16f;
                    Vector3 sway = heavy ? Vector3.zero : (Cam.right * Mathf.Sin(age * 9f + f.spin * 3f) + Cam.forward * Mathf.Cos(age * 7f + f.spin)) * 0.01f;
                    Vector3 p = f.from + sway - Vector3.up * y;
                    Vector3 target = Surface + (f.from - Above(0.06f)) * 0.6f;
                    if (p.y <= Surface.y)
                    {
                        // into the water
                        if (heavy) { PlayerAudio.PlayNamed("plop", 0.45f); splash.transform.position = Surface; splash.Emit(Amount(heavy ? 8 : 2)); }
                        if (!landed) { landed = true; look.ShownContents = TeaModel.Join(herbs.GetRange(0, index + 1)); }
                        Destroy(f.t.gameObject);
                        falling.RemoveAt(i);
                        continue;
                    }
                    f.t.position = new Vector3(Mathf.Lerp(p.x, target.x, 0.3f), p.y, Mathf.Lerp(p.z, target.z, 0.3f));
                    f.t.rotation = Quaternion.Euler(age * 300f * f.spin, age * 200f, age * 260f * f.spin);
                }
            });
            foreach (var f in falling) if (f.t != null) Destroy(f.t.gameObject);
            if (!landed) look.ShownContents = TeaModel.Join(herbs.GetRange(0, index + 1));
            held.SetActive(false);
            reach = 0f;
        }

        /// <summary>A torn leaf, a petal, a berry or a slice falling into the cup.</summary>
        private Transform Bit(TeaIngredient ing)
        {
            GameObject go;
            switch (ing.fall)
            {
                case TeaFall.Berry:
                    go = GameObject.CreatePrimitive(PrimitiveType.Sphere); Strip(go, 1f);
                    go.transform.localScale = Vector3.one * 0.011f; break;
                case TeaFall.Slice:
                    go = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Strip(go, 1f);
                    go.transform.localScale = new Vector3(0.016f, 0.0015f, 0.016f); break;
                case TeaFall.Root:
                    go = GameObject.CreatePrimitive(PrimitiveType.Cube); Strip(go, 1f);
                    go.transform.localScale = new Vector3(0.007f, 0.006f, 0.009f); break;
                default:
                    go = GameObject.CreatePrimitive(PrimitiveType.Quad); Strip(go, 1f);
                    float w = ing.fall == TeaFall.Needles ? 0.0025f : ing.fall == TeaFall.Flower ? 0.007f : 0.01f;
                    float h = ing.fall == TeaFall.Needles ? 0.016f : ing.fall == TeaFall.Bark ? 0.008f : 0.009f;
                    go.transform.localScale = new Vector3(w, h, 1f); break;
            }
            go.name = "Herb_Bit";
            Tint(go, ing.bits);
            CraftVisual.SetLayer(go, Layer);
            props.Add(go);
            return go.transform;
        }

        private void Tint(GameObject go, Color c)
        {
            var mat = new Material(s.bitsMaterial);
            mat.SetColor("_BaseColor", c);
            made.Add(mat);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
        }

        /// <summary>A twig round the cup: the bits whirl, it knocks the side.</summary>
        private IEnumerator Stir()
        {
            var twig = Prop("stick", 0.12f);
            if (twig == null)
            {
                twig = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Strip(twig, 1f);
                twig.transform.localScale = new Vector3(0.006f, 0.08f, 0.006f);
                foreach (var r in twig.GetComponentsInChildren<Renderer>()) r.sharedMaterial = s.twigMaterial;
            }
            var bounds = new Bounds();
            bool hasBounds = HeldItemPose.TryLocalBounds(twig.transform, twig.transform, out bounds);
            float half = hasBounds ? Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z) : 0.08f;
            Vector3 start = OffRight;
            int knocks = 0;
            yield return Phase(s.stirSeconds, t =>
            {
                float into = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.2f, t));
                float outOf = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, t));
                float a = t * Mathf.PI * 2f * 2.5f;
                Vector3 round = (Cam.right * Mathf.Cos(a) + Vector3.ProjectOnPlane(Cam.forward, Vector3.up).normalized * Mathf.Sin(a)) * cupItem.cupInnerRadius * 0.55f;
                Vector3 tip = Surface - Vector3.up * 0.015f + round;
                tip = Vector3.Lerp(Vector3.Lerp(start, tip, into), start, outOf);
                Vector3 dir = (Vector3.up * 1f + Cam.right * 0.35f - Cam.forward * 0.1f).normalized;
                twig.transform.position = tip + dir * half;
                twig.transform.rotation = Quaternion.FromToRotation(LongAxis(bounds), dir);
                rightTarget = tip + dir * half * 1.5f;
                reach = 1f - outOf;
                rightEuler = new Vector3(-8f, 0f, -18f + 6f * Mathf.Sin(a));
                look.Swirl = Mathf.Max(look.Swirl, into * (1f - outOf));
                int k = Mathf.FloorToInt(t * 2.5f * 3f);
                if (k > knocks && into > 0.9f && outOf < 0.1f) { knocks = k; PlayerAudio.PlayNamed("stir", 0.25f); }
            });
            twig.SetActive(false);
            reach = 0f;
        }

        private static Vector3 LongAxis(Bounds b) =>
            b.size.x >= b.size.y && b.size.x >= b.size.z ? Vector3.right : b.size.z >= b.size.y ? Vector3.forward : Vector3.up;

        /// <summary>The cup comes up to the face, steaming; the world behind goes soft.</summary>
        private IEnumerator Raise()
        {
            var e = bubbles.emission; e.rateOverTime = Amount(8);
            yield return Phase(s.raiseSeconds, t =>
            {
                float up = Mathf.Sin(Mathf.Clamp01(t * 1.15f) * Mathf.PI * 0.5f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 1f, t)));
                leftExtra = new Vector3(0.05f, 0.07f, -0.08f) * up;
                leftEuler = new Vector3(-8f, -6f, 0f) * up;
                if (dofVolume != null) dofVolume.weight = Mathf.Max(dofVolume.weight, up);
                if (Rich && Time.frameCount % 5 == 0) burst.Emit(1);
            });
        }

        // ---------- props ----------

        /// <summary>An item's world model, stripped to its look and scaled so its longest side is this many metres.</summary>
        private GameObject Prop(string itemId, float size)
        {
            var db = ctx.Bag.Database;
            var item = db != null ? db.Get(itemId) : null;
            if (item == null || item.worldPrefab == null) return null;
            var go = Instantiate(item.worldPrefab);
            go.name = "Prop_" + itemId;
            Strip(go, 1f);
            if (HeldItemPose.TryLocalBounds(go.transform, go.transform, out var b))
            {
                float longest = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (longest > 1e-4f) go.transform.localScale = Vector3.one * (size / longest);
            }
            CraftVisual.SetLayer(go, Layer);
            props.Add(go);
            return go;
        }

        private void Strip(GameObject go, float scale)
        {
            CraftVisual.Strip(go);
            if (scale != 1f) go.transform.localScale = Vector3.one * scale;
            CraftVisual.SetLayer(go, Layer);
            if (!props.Contains(go)) props.Add(go);
        }

        private void DepthOfFieldOn()
        {
            // High and Ultra only: the world behind the cup blurs as it comes up
            var q = QualityManager.Instance;
            if (q == null || q.Level < 2) return;
            if (dofVolume == null)
            {
                var go = new GameObject("TeaFocus");
                dofVolume = go.AddComponent<Volume>();
                dofVolume.isGlobal = true;
                dofVolume.priority = 22f;
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                var dof = profile.Add<DepthOfField>(true);
                dof.mode.Override(DepthOfFieldMode.Gaussian);
                dof.gaussianStart.Override(0.8f);
                dof.gaussianEnd.Override(4f);
                dof.gaussianMaxRadius.Override(1.2f);
                dofVolume.sharedProfile = profile;
            }
            dofVolume.weight = 0f;
            dofVolume.enabled = true;
        }

        private void Cleanup()
        {
            foreach (var p in props) if (p != null) Destroy(p);
            props.Clear();
            foreach (var m in made) if (m != null) Destroy(m);
            made.Clear();
            foreach (var r in hidden) if (r != null) r.enabled = true;
            hidden.Clear();
            if (dofVolume != null) { dofVolume.weight = 0f; dofVolume.enabled = false; }
            leftExtra = leftEuler = rightEuler = Vector3.zero; reach = 0f;
            cup = null; look = null;
        }

        private void OnDisable()
        {
            if (!Playing) return;
            StopAllCoroutines();
            Cleanup();
            Playing = false;
            if (ctx != null) ctx.Brewing = false;
        }
    }
}
