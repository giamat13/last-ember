using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.Survival;

namespace LastEmber.UI
{
    /// <summary>
    /// Minimal in-game display. No map, no markers. A dot in the middle, what you look at, a short message feed,
    /// the hotbar, and the body's state, which only shows itself when something changes or gets low.
    /// Damage and cold tint the edges of the screen.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        /// <summary>A round gauge: the vital's icon on a dark disc, a coloured ring around it that drains as the
        /// meter drops. Low meters turn the ring red and make the gauge throb.</summary>
        private class IconRow
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Image Ring, Icon;
            public Color RingColor;
            public Vector2 Home;
            public Color Tint = Color.white;
            public float Shake;          // seconds left of the warning shake
            public float SickUntil;      // food went bad: sickly green
            public float Shown = -1f;    // smoothed value, so the ring glides
        }

        private class HotbarSlot
        {
            public Image Frame, Icon;
            public TextMeshProUGUI Letters, Count;
        }

        [SerializeField] private float eventSeconds = 2.6f;
        [SerializeField] private float deniedSeconds = 1.8f;
        [SerializeField] private float titleSeconds = 4.5f;
        [SerializeField] private float warnShakeSeconds = 1.4f;
        [SerializeField] private float sickTintSeconds = 12f;
        [SerializeField] private float jitterBelow = 20f;
        private const float GaugeSize = 66f, GaugeGap = 12f, StaminaSize = 44f;
        private const float SlotSize = 80f, SlotGap = 8f, BarBottom = 30f;

        private PlayerContext ctx;
        private CraftingSystem crafting;
        private BuildMode build;

        private Image dot, vignetteDamage, vignetteCold, drowningHaze, holdFill;
        private CanvasGroup holdGroup, hotbarGroup;
        private Volume dehydrationVolume;
        private VolumeProfile dehydrationProfile;
        private DepthOfField dehydrationDepthOfField;
        private float spoilRefreshTimer;
        private static readonly Color RottenTint = new Color(0.58f, 0.72f, 0.43f, 1f);
        private PlayerExperiments experiments;
        private Dismantler dismantler;
        private TextMeshProUGUI prompt, promptName, buildHint, craftText, fpsText, startHint;
        private Image craftRing;
        private TextMeshProUGUI eventText, deniedText, titleText;
        private RectTransform cheatsBannerRoot;
        private TextMeshProUGUI biomeText;
        private float biomeCheckAt;
        private float eventUntil, deniedUntil, titleBorn = -100f, heartFlash;
        private IconRow health, warmth, hunger, thirst, rest, stamina, air;
        private readonly HotbarSlot[] slots = new HotbarSlot[Inventory.HotbarSize];
        private float damageFlash;
        private float hotbarShowUntil;
        private float startHintUntil;
        private bool forceShowVitals;

        public static HUD Create(Transform parent)
        {
            var root = UIFactory.Rect("HUD", parent).Stretch();
            var hud = root.gameObject.AddComponent<HUD>();
            hud.Build(root);
            return hud;
        }

        /// <summary>Panels like the bag show the full body state.</summary>
        public void ForceShowVitals(bool on) => forceShowVitals = on;

        private void Build(RectTransform root)
        {
            UIFactory.Rect("AnimalHealth", root).Stretch().gameObject.AddComponent<AnimalHealthBars>();
            UIFactory.Rect("CallArrow", root).Stretch().gameObject.AddComponent<CallArrow>();
            vignetteCold = UIFactory.Image("ColdVignette", root, new Color(0.75f, 0.85f, 1f, 0f), UIFactory.Vignette);
            vignetteCold.rectTransform.Stretch();
            drowningHaze = UIFactory.Image("DrowningHaze", root, new Color(0.18f, 0.42f, 0.5f, 0f));
            drowningHaze.rectTransform.Stretch();
            drowningHaze.transform.SetAsFirstSibling();
            vignetteDamage = UIFactory.Image("DamageVignette", root, new Color(0.6f, 0f, 0f, 0f), UIFactory.Vignette);
            vignetteDamage.rectTransform.Stretch();

            dot = UIFactory.Image("Dot", root, new Color(1f, 1f, 1f, 0.65f), UIFactory.Circle);
            dot.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));

            prompt = UIFactory.Text("Prompt", root, "", 26f, UIFactory.Ink, TextAlignmentOptions.Top);
            prompt.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(600f, 36f));
            promptName = UIFactory.Text("PromptName", root, "", 20f, UIFactory.InkDim);
            // above the keys: below them it ran into the second line of a two-key prompt
            promptName.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(600f, 30f));

            var hold = UIFactory.Rect("Hold", root);
            hold.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(180f, 6f));
            holdGroup = hold.gameObject.AddComponent<CanvasGroup>();
            UIFactory.Image("Bg", hold, new Color(1f, 1f, 1f, 0.15f)).rectTransform.Stretch();
            holdFill = UIFactory.Image("Fill", hold, UIFactory.Ember);
            holdFill.rectTransform.Stretch();
            holdFill.type = Image.Type.Filled;
            holdFill.fillMethod = Image.FillMethod.Horizontal;

            // Body gauges beside the hotbar: health and warmth on the left, hunger and thirst on the right.
            const float half = Inventory.HotbarSize * (SlotSize + SlotGap) / 2f + 14f;
            const float gy = BarBottom + SlotSize / 2f, step = GaugeSize + GaugeGap;
            health = MakeRow(root, "Health", HudIcons.Heart, new Vector2(-half - step + GaugeGap - GaugeSize / 2f, gy), GaugeSize, new Color(0.86f, 0.2f, 0.17f));
            warmth = MakeRow(root, "Warmth", HudIcons.Flame, new Vector2(-half - GaugeSize / 2f, gy), GaugeSize, new Color(1f, 0.55f, 0.16f));
            hunger = MakeRow(root, "Hunger", HudIcons.Meat, new Vector2(half + GaugeSize / 2f, gy), GaugeSize, new Color(0.86f, 0.64f, 0.34f));
            thirst = MakeRow(root, "Thirst", HudIcons.Drop, new Vector2(half + step - GaugeGap + GaugeSize / 2f, gy), GaugeSize, new Color(0.36f, 0.66f, 0.95f));
            rest = MakeRow(root, "Rest", HudIcons.Moon, new Vector2(half + 2f * (step - GaugeGap) + GaugeSize / 2f, gy), GaugeSize, new Color(0.62f, 0.6f, 0.85f));
            // Breath: a small gauge over the hotbar, only while you are tired.
            stamina = MakeRow(root, "Stamina", HudIcons.Foot, new Vector2(0f, BarBottom + SlotSize + 16f + StaminaSize / 2f), StaminaSize, new Color(0.86f, 0.84f, 0.74f));
            stamina.Group.alpha = 0f;
            air = MakeRow(root, "Air", HudIcons.Drop, new Vector2(0f, 930f), 58f, new Color(0.35f, 0.78f, 0.9f));
            air.Group.alpha = 0f;

            // What you just did: a short caption above the hotbar that fades (replaces the old side feed).
            eventText = ShadowText(root, "Event", 24f, UIFactory.Ink);
            eventText.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, BarBottom + SlotSize + StaminaSize + 34f), new Vector2(900f, 32f));
            // You cannot do that: right under the crosshair, where you are looking.
            deniedText = ShadowText(root, "Denied", 22f, new Color(1f, 0.45f, 0.38f));
            deniedText.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(700f, 32f));
            // Night falls, a wolf howls: a quiet title in the upper part of the screen.
            titleText = ShadowText(root, "Title", 40f, new Color(0.95f, 0.9f, 0.8f));
            titleText.characterSpacing = 8f;
            titleText.fontStyle = FontStyles.SmallCaps;
            titleText.rectTransform.Anchor(new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 60f));

            // Hotbar, bottom centre.
            var bar = UIFactory.Rect("Hotbar", root);
            bar.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, BarBottom), new Vector2(Inventory.HotbarSize * (SlotSize + SlotGap), SlotSize));
            UIFactory.HorizontalList(bar, SlotGap);
            hotbarGroup = bar.gameObject.AddComponent<CanvasGroup>();
            for (int i = 0; i < slots.Length; i++) slots[i] = MakeSlot(bar, i);

            buildHint = UIFactory.Text("BuildHint", root, Loc.Get("hud.build.hint"), 22f, UIFactory.Ink);
            buildHint.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 272f), new Vector2(900f, 30f));
            craftText = UIFactory.Text("Craft", root, "", 22f, UIFactory.Ink);
            craftText.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 272f), new Vector2(900f, 30f));
            // Work meter: a ring around the crosshair that fills while you prepare something.
            craftRing = UIFactory.Image("CraftRing", root, UIFactory.Ember, UIFactory.Ring);
            craftRing.type = Image.Type.Filled;
            craftRing.fillMethod = Image.FillMethod.Radial360;
            craftRing.fillOrigin = (int)Image.Origin360.Top;
            craftRing.fillClockwise = true;
            craftRing.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
            craftRing.enabled = false;

            float top = Loc.UsingTouch ? 90f : 0f; // under the row of touch buttons
            var cheatsBanner = UIFactory.Image("CheatsBanner", root, new Color(0.20f, 0.075f, 0.035f, 0.96f), UIFactory.PanelFrame);
            cheatsBannerRoot = cheatsBanner.rectTransform;
            cheatsBannerRoot.Anchor(Vector2.one, Vector2.one, Vector2.one, new Vector2(-20f, -48f - top), new Vector2(218f, 42f));
            var cheatsLabel = UIFactory.Text("CheatsLabel", cheatsBannerRoot, Loc.Get("hud.cheats"), 21f, new Color(1f, 0.58f, 0.24f));
            cheatsLabel.fontStyle = FontStyles.Bold;
            cheatsLabel.characterSpacing = 4f;
            cheatsLabel.rectTransform.Stretch(4f);
            cheatsBannerRoot.gameObject.SetActive(false);
            // with "biome visual" on: the biome you stand in, left of the CHEATS ON banner
            biomeText = UIFactory.Text("Biome", root, "", 26f, new Color(1f, 0.58f, 0.24f), TextAlignmentOptions.Right);
            biomeText.rectTransform.Anchor(Vector2.one, Vector2.one, Vector2.one, new Vector2(-250f, -48f - top), new Vector2(320f, 42f));

            fpsText = UIFactory.Text("Fps", root, "", 20f, UIFactory.InkDim, TextAlignmentOptions.TopRight);
            fpsText.rectTransform.Anchor(Vector2.one, Vector2.one, Vector2.one, new Vector2(-20f, -94f - top), new Vector2(300f, 30f));

            startHint = UIFactory.Text("StartHint", root, Loc.Get("hud.hint.start"), 20f, UIFactory.InkDim);
            startHint.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(1200f, 30f));
            startHintUntil = Time.time + 25f;
            CreateDehydrationBlur();
        }

        private static IconRow MakeRow(Transform parent, string name, System.Func<bool, Sprite> icon, Vector2 centre, float size, Color ring)
        {
            var rt = UIFactory.Rect(name, parent);
            rt.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), centre, new Vector2(size, size));
            var row = new IconRow { Root = rt, RingColor = ring, Home = centre };
            row.Group = rt.gameObject.AddComponent<CanvasGroup>();
            row.Group.blocksRaycasts = false;
            UIFactory.Image("Disc", rt, Color.white, UIFactory.Disc).rectTransform.Stretch();
            // the empty track, then the coloured ring that drains anticlockwise from the top
            UIFactory.Image("Track", rt, new Color(1f, 1f, 1f, 0.12f), UIFactory.Ring).rectTransform.Stretch(3f);
            row.Ring = UIFactory.Image("Ring", rt, ring, UIFactory.Ring);
            row.Ring.rectTransform.Stretch(3f);
            row.Ring.type = Image.Type.Filled;
            row.Ring.fillMethod = Image.FillMethod.Radial360;
            row.Ring.fillOrigin = (int)Image.Origin360.Top;
            row.Ring.fillClockwise = true;
            row.Icon = UIFactory.Image("Icon", rt, Color.white, icon(false));
            row.Icon.rectTransform.Stretch(size * 0.27f);
            row.Icon.preserveAspect = true;
            return row;
        }

        /// <summary>Text with a soft dark copy behind it, readable on bright snow and in the dark.</summary>
        private static TextMeshProUGUI ShadowText(RectTransform parent, string name, float size, Color color)
        {
            var t = UIFactory.Text(name, parent, "", size, color);
            var sh = UIFactory.Text("Shadow", t.rectTransform, "", size, new Color(0f, 0f, 0f, 0.7f));
            sh.rectTransform.Stretch();
            sh.rectTransform.anchoredPosition = new Vector2(2f, -2f);
            sh.transform.SetAsFirstSibling();
            sh.raycastTarget = false; t.raycastTarget = false;
            return t;
        }

        private static void SetText(TextMeshProUGUI t, string text)
        {
            t.text = text;
            var sh = t.transform.GetChild(0).GetComponent<TextMeshProUGUI>();
            sh.text = text; sh.characterSpacing = t.characterSpacing; sh.fontStyle = t.fontStyle;
        }

        private static void SetAlpha(TextMeshProUGUI t, float a)
        {
            t.alpha = a;
            t.transform.GetChild(0).GetComponent<TextMeshProUGUI>().alpha = a * 0.7f;
        }

        /// <summary>Middle of a hotbar box, from the middle of the bottom edge.</summary>
        public static Vector2 SlotCentre(int i) => new Vector2((i - (Inventory.HotbarSize - 1) / 2f) * (SlotSize + SlotGap), BarBottom + SlotSize / 2f);
        public static Vector2 SlotTapSize => new Vector2(SlotSize + SlotGap, SlotSize + BarBottom);

        private static HotbarSlot MakeSlot(Transform parent, int index)
        {
            var frame = UIFactory.Image("Slot" + index, parent, Color.white, UIFactory.SlotFrame);
            frame.type = Image.Type.Sliced;
            frame.rectTransform.sizeDelta = new Vector2(SlotSize, SlotSize);
            var s = new HotbarSlot { Frame = frame };
            s.Icon = UIFactory.Image("Icon", frame.rectTransform, Color.clear);
            s.Icon.rectTransform.Stretch(9f);
            s.Icon.preserveAspect = true;
            s.Letters = UIFactory.Text("Letters", frame.rectTransform, "", 18f, new Color(0f, 0f, 0f, 0.75f));
            s.Letters.rectTransform.Stretch(4f);
            s.Count = UIFactory.Text("Count", frame.rectTransform, "", 16f, UIFactory.Ink, TextAlignmentOptions.BottomRight);
            s.Count.rectTransform.Stretch(4f);
            var key = UIFactory.Text("Key", frame.rectTransform, (index + 1).ToString(), 13f, UIFactory.InkDim, TextAlignmentOptions.TopLeft);
            key.rectTransform.Stretch(4f);
            return s;
        }

        private void OnEnable()
        {
            GameEvents.OnMessage += AddMessage;
            GameEvents.OnPlayerDamaged += OnDamaged;
            GameEvents.OnInventoryChanged += OnInventory;
        }

        private void OnDisable()
        {
            GameEvents.OnMessage -= AddMessage;
            GameEvents.OnPlayerDamaged -= OnDamaged;
            GameEvents.OnInventoryChanged -= OnInventory;
        }

        private void OnDestroy()
        {
            if (dehydrationVolume != null) Destroy(dehydrationVolume.gameObject);
            if (dehydrationProfile != null) Destroy(dehydrationProfile);
        }

        private void OnInventory()
        {
            hotbarShowUntil = Time.time + 3f;
            RefreshHotbar();
        }

        private void OnDamaged(float amount, DamageType type)
        {
            if (type == DamageType.Animal || type == DamageType.Fall || type == DamageType.Generic)
            {
                damageFlash = Mathf.Clamp01(damageFlash + 0.25f + amount / 40f);
                heartFlash = 0.35f;
            }
        }

        private void AddMessage(string text, MessageKind kind)
        {
            switch (kind)
            {
                case MessageKind.Denied: SetText(deniedText, text); deniedUntil = Time.time + deniedSeconds; break;
                case MessageKind.Ambient: SetText(titleText, text); titleBorn = Time.time; break;
                case MessageKind.WarnCold: warmth.Shake = warnShakeSeconds; break;
                case MessageKind.WarnHunger: hunger.Shake = warnShakeSeconds; break;
                case MessageKind.WarnThirst: thirst.Shake = warnShakeSeconds; break;
                case MessageKind.WarnSick: hunger.Shake = warnShakeSeconds; hunger.SickUntil = Time.time + sickTintSeconds; break;
                default: SetText(eventText, text); eventUntil = Time.time + eventSeconds; break;
            }
        }

        private void Update()
        {
            bool cheatsOn = GameManager.Instance != null && GameManager.Instance.CheatsUsed;
            if (cheatsBannerRoot != null && cheatsBannerRoot.gameObject.activeSelf != cheatsOn)
                cheatsBannerRoot.gameObject.SetActive(cheatsOn);
            bool showBiome = LastEmber.World.BiomeBorders.IsOn;
            if (biomeText != null && biomeText.gameObject.activeSelf != showBiome) biomeText.gameObject.SetActive(showBiome);
            if (showBiome && biomeText != null && Time.unscaledTime >= biomeCheckAt && PlayerContext.Local != null)
            {
                biomeCheckAt = Time.unscaledTime + 0.5f;
                var world = LastEmber.World.WorldStreamer.Instance;
                var p = PlayerContext.Local.transform.position;
                biomeText.text = world != null && world.Noise != null ? Loc.Get("biome." + world.Noise.BiomeAt(p.x, p.z)) : "";
            }

            if (ctx == null)
            {
                ctx = PlayerContext.Local;
                if (ctx == null) return;
                crafting = ctx.GetComponent<CraftingSystem>();
                build = ctx.GetComponent<BuildMode>();
                RefreshHotbar();
            }
            float dt = Time.unscaledDeltaTime;
            bool dead = ctx.Vitals.IsDead;

            // Dot and prompt
            bool panels = ctx.InputBlocked;
            bool building = build != null && build.Active;
            dot.enabled = !panels && !dead && !building;
            var inter = ctx.Interactor;
            bool hasTarget = !panels && !dead && !building && inter != null && inter.Current != null;
            bool denied = Time.time < deniedUntil;
            float dShake = denied ? Mathf.Sin(Time.time * 60f) * 6f * Mathf.Clamp01(((deniedUntil - Time.time) / deniedSeconds - 0.6f) * 2.5f) : 0f;
            dot.rectTransform.anchoredPosition = new Vector2(dShake, 0f);
            dot.color = denied ? new Color(1f, 0.4f, 0.35f, 0.9f) : new Color(1f, 1f, 1f, 0.65f);
            prompt.text = !denied && hasTarget && inter.CurrentAction != null ? Loc.Format("hud.interact", inter.CurrentAction) : "";
            if (experiments == null) experiments = ctx.GetComponent<PlayerExperiments>();
            if (!denied && !panels && !dead && !building && experiments != null && experiments.Prompt != null)
                prompt.text += (prompt.text.Length > 0 ? "\n" : "") + experiments.Prompt;
            if (dismantler == null) dismantler = ctx.GetComponent<Dismantler>();
            bool takeApart = !denied && !panels && !dead && !building && dismantler != null && dismantler.Prompt != null;
            if (takeApart) prompt.text += (prompt.text.Length > 0 ? "\n" : "") + dismantler.Prompt;
            promptName.text = !denied && hasTarget ? inter.CurrentName : "";
            buildHint.text = Loc.Get("hud.build.hint"); // follows the device in use
            if (ctx.Asleep) prompt.text = Loc.Get("hud.sleeping");
            float hp = inter != null ? inter.HoldProgress : -1f;
            if (takeApart && dismantler.Progress >= 0f) hp = dismantler.Progress;
            holdGroup.alpha = (hasTarget || takeApart) && hp >= 0f ? 1f : 0f;
            holdFill.fillAmount = Mathf.Clamp01(hp);

            // Captions
            SetAlpha(eventText, dead ? 0f : Mathf.Clamp01((eventUntil - Time.time) / 0.8f));
            SetAlpha(deniedText, Mathf.Clamp01((deniedUntil - Time.time) / 0.5f));
            float age = Time.time - titleBorn;
            SetAlpha(titleText, Mathf.Clamp01(age / 0.8f) * Mathf.Clamp01((titleSeconds - age) / 1.2f));

            // Body meters and dehydration vision
            var m = ctx.Vitals.Model;
            UpdateDehydrationBlur(Mathf.Max(m.DehydrationBlur01, m.TiredBlur01));
            heartFlash = Mathf.Max(0f, heartFlash - dt);
            health.Tint = heartFlash > 0f && Mathf.Repeat(heartFlash, 0.12f) > 0.06f ? new Color(2f, 2f, 2f) : Color.white;
            warmth.Tint = Color.Lerp(new Color(0.8f, 0.9f, 1.15f), Color.white, Mathf.InverseLerp(15f, 45f, m.Warmth));
            hunger.Tint = Time.time < hunger.SickUntil ? new Color(0.65f, 1.05f, 0.45f) : Color.white;
            bool watching = ctx.View != null && ctx.View.Filming; // you look on from outside: a clear picture
            float shown = dead || watching ? 0f : forceShowVitals ? 1f : 0.92f;
            UpdateRow(health, m.Health, dead, shown, dt);
            UpdateRow(warmth, m.Warmth, dead, shown, dt);
            UpdateRow(hunger, m.Hunger, dead, shown, dt);
            UpdateRow(thirst, m.Thirst, dead, shown, dt);
            UpdateRow(rest, m.Rest, dead, shown, dt);
            UpdateRow(stamina, m.Stamina, dead, m.Stamina < 99f && !dead ? 1f : 0f, dt);
            UpdateRow(air, ctx.Vitals.Air01 * 100f, dead, ctx.Vitals.IsHeadUnderwater && !dead ? 1f : 0f, dt);
            drowningHaze.color = new Color(0.18f, 0.42f, 0.5f, ctx.Vitals.DrowningBlur01 * 0.22f);

            // Hotbar
            hotbarGroup.alpha = Mathf.MoveTowards(hotbarGroup.alpha, dead || watching ? 0f : Time.time < hotbarShowUntil || panels ? 1f : 0.45f, dt * 2f);
            for (int i = 0; i < slots.Length; i++)
                slots[i].Frame.color = i == ctx.Equipment.SelectedSlot ? new Color(1f, 0.62f, 0.3f, 1f) : new Color(1f, 1f, 1f, 0.75f);
            spoilRefreshTimer -= dt;
            if (spoilRefreshTimer <= 0f)
            {
                spoilRefreshTimer = 1f;
                RefreshHotbar();
            }

            // Edges
            damageFlash = Mathf.MoveTowards(damageFlash, 0f, dt * 0.8f);
            float lowHealth = m.Health < 25f && !dead ? (0.25f + Mathf.Sin(Time.time * 3f) * 0.08f) * (1f - m.Health / 25f) : 0f;
            vignetteDamage.color = new Color(0.55f, 0f, 0f, Mathf.Max(damageFlash * 0.7f, lowHealth));
            float cold = Mathf.InverseLerp(30f, 0f, m.Warmth);
            float haze = m.Warmth <= 0f ? 0.35f : 0f; // hypothermia: the screen hazes over
            vignetteCold.color = new Color(0.75f, 0.85f, 1f, Mathf.Max(cold * 0.55f, haze));

            buildHint.enabled = building;
            bool working = crafting != null && crafting.IsCrafting && !dead && !panels;
            craftText.text = working ? $"{Loc.Get("msg.crafting")} {crafting.Current.Title}" : "";
            craftRing.enabled = working;
            if (working) craftRing.fillAmount = crafting.Progress01;

            var q = QualityManager.Instance;
            fpsText.text = q != null && q.ShowFps ? $"{q.AverageFps:0} FPS  ·  {Mathf.RoundToInt(q.EffectiveRenderScale * 100f)}%" : "";
            startHint.alpha = TutorialPanel.Showing || Loc.UsingTouch ? 0f : Mathf.Clamp01((startHintUntil - Time.time) / 3f); // the guide teaches the keys itself
        }

        private void UpdateRow(IconRow r, float value, bool dead, float targetAlpha, float dt)
        {
            r.Group.alpha = Mathf.MoveTowards(r.Group.alpha, targetAlpha, dt * 2.5f);
            r.Shake = Mathf.Max(0f, r.Shake - dt);
            float shakeX = r.Shake > 0f ? Mathf.Sin(Time.time * 45f) * 4f * (r.Shake / warnShakeSeconds) : 0f;
            r.Shown = r.Shown < 0f ? value : Mathf.MoveTowards(r.Shown, value, dt * 40f);
            float v01 = Mathf.Clamp01(r.Shown / VitalsModel.Max);
            r.Ring.fillAmount = v01;
            // Low: the ring goes red and the gauge throbs like a heartbeat. Sick food tints the icon green.
            bool low = !dead && value < jitterBelow;
            float beat = low ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 5f)), 8f) : 0f;
            var lowCol = new Color(1f, 0.22f, 0.16f);
            r.Ring.color = low ? Color.Lerp(lowCol, Color.white, beat * 0.5f) : r.RingColor * r.Tint;
            r.Icon.color = Color.Lerp(new Color(0.55f, 0.5f, 0.45f, 0.8f), Color.white, 0.35f + 0.65f * v01) * r.Tint;
            r.Root.localScale = Vector3.one * (1f + beat * 0.08f);
            r.Root.anchoredPosition = r.Home + new Vector2(shakeX, 0f);
        }

        private void CreateDehydrationBlur()
        {
            var go = new GameObject("DehydrationVisionVolume");
            dehydrationVolume = go.AddComponent<Volume>();
            dehydrationVolume.isGlobal = true;
            dehydrationVolume.priority = 20f;
            dehydrationVolume.weight = 1f;

            dehydrationProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            dehydrationDepthOfField = dehydrationProfile.Add<DepthOfField>(true);
            dehydrationDepthOfField.mode.Override(DepthOfFieldMode.Gaussian);
            dehydrationDepthOfField.gaussianStart.Override(0.5f);
            dehydrationDepthOfField.gaussianEnd.Override(12f);
            dehydrationDepthOfField.gaussianMaxRadius.Override(0f);
            dehydrationDepthOfField.highQualitySampling.Override(false);
            dehydrationVolume.sharedProfile = dehydrationProfile;
            dehydrationVolume.enabled = false;
        }

        private void UpdateDehydrationBlur(float strength)
        {
            if (dehydrationVolume == null || dehydrationDepthOfField == null) return;
            var settings = ctx.Vitals.Settings;
            float start = Mathf.Max(0f, settings.dehydrationBlurStartDistance);
            dehydrationDepthOfField.gaussianStart.value = start;
            dehydrationDepthOfField.gaussianEnd.value = Mathf.Max(start + 0.01f, settings.dehydrationBlurEndDistance);
            dehydrationDepthOfField.gaussianMaxRadius.value =
                Mathf.Clamp(settings.dehydrationBlurMaxRadius * Mathf.Clamp01(strength), 0f, 1f);
            dehydrationVolume.enabled = strength > 0.001f && settings.dehydrationBlurMaxRadius > 0f;
        }

        private void RefreshHotbar()
        {
            if (ctx == null) return;
            var inv = ctx.Bag.Inventory;
            for (int i = 0; i < slots.Length; i++)
            {
                var s = inv[i];
                var ui = slots[i];
                bool has = s != null && s.item != null;
                bool pic = has && s.item.icon != null;
                bool spoiled = has && s.item.IsFood && ctx.Bag.IsSpoiled(s);
                Color baseIcon = pic ? Color.white : has ? s.item.iconColor : Color.clear;
                ui.Icon.sprite = pic ? s.item.icon : null;
                ui.Icon.color = spoiled ? Color.Lerp(baseIcon, RottenTint, 0.72f) : baseIcon;
                ui.Letters.text = has && !pic ? ShortName(ItemKnowledge.Name(s.item)) : "";
                ui.Count.text = has && s.count > 1 ? s.count.ToString() : "";
            }
        }

        public static string ShortName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            var parts = name.Split(' ');
            if (parts.Length > 1) return (parts[0].Substring(0, 1) + parts[parts.Length - 1].Substring(0, 1)).ToUpperInvariant();
            return name.Length > 2 ? name.Substring(0, 2) : name;
        }
    }
}
