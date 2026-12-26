using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.Survival;

namespace LastEmber.UI
{
    /// <summary>
    /// The in-game guide for someone who has never played a game like this: a small box in the corner that asks for
    /// one thing at a time (look, walk, gather, make fire, drink, eat...) and moves on by itself once it is done.
    /// It never asks for what cannot be done yet: while something is missing (the idea, the materials, a fire close
    /// by) the box says what to do first. After the steps, one-time tips (<see cref="TutorialLessons"/>) teach the
    /// rest when it comes up. It starts only in your first world, can be ended at any moment (F1 twice or the pause menu)
    /// and started again there.
    /// </summary>
    public class TutorialPanel : MonoBehaviour, ISaveParticipant
    {
        private enum Goal { Read, Look, Walk, Stones, Sticks, OpenBag, HoldStick, FireIdea, PlaceFire, LightFire, FeedFire, Drink, Eat, SharpStone, OpenTree, OpenSkills }

        // The text of each step is Loc "tutorial.<id>.title" / "tutorial.<id>.text".
        // Saves keep the step's id, so steps can be added anywhere (the index is only for saves from before that).
        private static readonly (string id, Goal goal)[] Steps =
        {
            ("welcome", Goal.Read), ("look", Goal.Look), ("walk", Goal.Walk), ("wolves", Goal.Read),
            ("stones", Goal.Stones), ("sticks", Goal.Sticks), ("bag", Goal.OpenBag), ("ideas", Goal.Read),
            ("hold", Goal.HoldStick), ("rub", Goal.FireIdea), ("pit", Goal.PlaceFire), ("light", Goal.LightFire),
            ("feed", Goal.FeedFire), ("warmth", Goal.Read), ("gauges", Goal.Read), ("drink", Goal.Drink), ("eat", Goal.Eat),
            ("sharp", Goal.SharpStone), ("learning", Goal.Read), ("tree", Goal.OpenTree), ("skills", Goal.OpenSkills), ("night", Goal.Read), ("end", Goal.Read),
        };

        private static readonly string[] StepIds = System.Array.ConvertAll(Steps, s => s.id);
        private static readonly int WolvesStep = System.Array.IndexOf(StepIds, "wolves");

        /// <summary>The guide is on screen (the HUD hides its one-line key list then).</summary>
        public static bool Showing { get; private set; }

        private readonly TutorialModel model = new TutorialModel(Steps.Length);
        private TutorialTuning tuning;
        private ProgressSettings progress;
        private RecipeDefinition fireRecipe;
        private int stonesNeeded, sticksNeeded;

        private static readonly Color Accent = new Color(0.6f, 0.29f, 0.07f); // ember that reads on pale bark
        private CanvasGroup group;
        private TextMeshProUGUI header, title, body, count, footer;
        private Image bar;

        // what the current step has seen so far (reset on every step)
        private float turned, walked, doneUntil = -1f, searchIn, lastFuel = -1f, endArmedUntil = -1f;
        private Vector3 lastForward, lastPos;
        private bool tracking, sawPanel, ate, drank, fed;
        private Campfire pit, litPit;
        private string needArg = "";
        private string shownKey;
        private double startedHour = -1; // game hour the guide began (-1: set on the next frame)

        // the tips after the guide
        private TutorialLessons lessons;
        private bool tips = true;
        private List<string> seenSaved; // tips seen in the save, until the lessons exist
        private string tip;
        private float tipShownAt;

        public bool Active => model.Active;
        /// <summary>The steps are done but tips still come.</summary>
        public bool TipsOn => tips;

        public static TutorialPanel Create(Transform parent)
        {
            var root = UIFactory.Rect("Tutorial", parent).Stretch();
            var t = root.gameObject.AddComponent<TutorialPanel>();
            t.Build(root);
            return t;
        }

        private void Build(RectTransform root)
        {
            var box = UIFactory.Image("Box", root, UIStyle.Bark, UIStyle.BarkSprite);
            box.raycastTarget = false;
            box.rectTransform.Anchor(Vector2.one, Vector2.one, Vector2.one, new Vector2(-40f, -108f), new Vector2(620f, 0f));
            group = box.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var list = box.gameObject.AddComponent<VerticalLayoutGroup>();
            list.padding = new RectOffset(36, 36, 30, 34);
            list.spacing = 8f;
            list.childAlignment = TextAnchor.UpperLeft;
            list.childControlWidth = list.childControlHeight = true;
            list.childForceExpandWidth = true;
            list.childForceExpandHeight = false;
            box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            header = Line("Header", box.transform, 17f, Accent);
            header.fontStyle = FontStyles.SmallCaps | FontStyles.Bold;
            header.characterSpacing = 4f;
            var track = UIFactory.Image("Track", box.transform, new Color(0f, 0f, 0f, 0.15f));
            track.raycastTarget = false;
            track.gameObject.AddComponent<LayoutElement>().preferredHeight = 3f;
            bar = UIFactory.Image("Bar", track.transform, Accent);
            bar.raycastTarget = false;
            bar.rectTransform.Stretch();
            bar.type = Image.Type.Filled;
            bar.fillMethod = Image.FillMethod.Horizontal;
            title = Line("Title", box.transform, 30f, UIStyle.BarkInk);
            title.fontStyle = FontStyles.Bold;
            body = Line("Body", box.transform, 21f, UIStyle.BarkInk);
            body.lineSpacing = 6f;
            count = Line("Count", box.transform, 22f, Accent);
            count.fontStyle = FontStyles.Bold;
            footer = Line("Footer", box.transform, 17f, new Color(0.43f, 0.32f, 0.2f));
            group.alpha = 0f;
        }

        private static TextMeshProUGUI Line(string name, Transform parent, float size, Color color)
        {
            var t = UIFactory.Text(name, parent, "", size, color, TextAlignmentOptions.TopLeft);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }

        private void Awake()
        {
            // only the first world starts the guide and its tips; a loaded save puts back its own step (or off)
            if (FirstWorld()) model.Begin();
            else tips = false;
            SaveService.Register(this);
            GameEvents.OnPlayerAte += OnAte;
            GameEvents.OnPlayerDrank += OnDrank;
        }

        private const string FirstWorldKey = "tutorial.firstworld";

        private static bool FirstWorld()
        {
            string here = WorldLibrary.ActiveId ?? "";
            if (PlayerPrefs.HasKey(FirstWorldKey)) return PlayerPrefs.GetString(FirstWorldKey) == here;
            // someone who had worlds before this update is no beginner
            bool first = WorldLibrary.GetWorlds().Count <= 1;
            PlayerPrefs.SetString(FirstWorldKey, first ? here : "-");
            return first;
        }

        private void OnDestroy()
        {
            SaveService.Unregister(this);
            GameEvents.OnPlayerAte -= OnAte;
            GameEvents.OnPlayerDrank -= OnDrank;
            Showing = false;
            GameSession.LocalLearning = GameSession.LocalWolvesTaught = false;
            lessons?.Dispose();
        }

        private void OnAte() => ate = true;
        private void OnDrank() => drank = true;

        public void Capture(SaveData data)
        {
            if (data.player == null) return;
            data.player.tutorialStep = model.Step;
            data.player.tutorialStepId = model.Active ? StepIds[model.Step] : "";
            data.player.tutorialStartHour = startedHour;
            data.player.tutorialTips = tips;
            data.player.tutorialSeen = lessons != null ? new List<string>(lessons.Seen) : seenSaved ?? new List<string>();
        }

        public void Restore(SaveData data)
        {
            if (data.player == null) return; // a new person in someone else's world: the guide stays on
            model.Restore(TutorialModel.SavedStep(StepIds, data.player.tutorialStepId, data.player.tutorialStep, WolvesStep));
            startedHour = data.player.tutorialStartHour;
            tips = data.player.tutorialTips;
            seenSaved = data.player.tutorialSeen ?? new List<string>();
            if (lessons != null) { lessons.Reset(); lessons.Seen.UnionWith(seenSaved); }
            tip = null;
            ResetStep();
        }

        /// <summary>Starts the guide from the first step (F1, settings, debug command); every tip can come again.</summary>
        public void Begin()
        {
            model.Begin();
            startedHour = -1;
            tips = true;
            seenSaved = null;
            lessons?.Reset();
            tip = null;
            ResetStep();
        }

        /// <summary>Skips the current step, for when it cannot be done here (no water nearby...).</summary>
        public void SkipStep() { if (model.Active) Advance(false); }

        /// <summary>Ends the guide and its tips.</summary>
        public void End()
        {
            if (!model.Active && !tips) return;
            model.End();
            tips = false;
            tip = null;
            ResetStep();
            GameEvents.Message(Loc.Get("tutorial.ended"), MessageKind.Ambient);
        }

        /// <summary>Called by <see cref="UIRoot"/> every frame. Hidden while a menu, the death screen or sleep covers the world.</summary>
        public void Tick(PlayerContext ctx, bool hidden, bool bagOpen, bool treeOpen, bool skillsOpen)
        {
            // While learning, animals leave you alone, only for a while. Wolves only until the guide has warned about them.
            if (model.Active && startedHour < 0) startedHour = GameClock.TotalHours;
            float safeHours = tuning != null ? tuning.safeHours : new TutorialTuning().safeHours;
            GameSession.LocalLearning = model.Active && GameClock.TotalHours - startedHour < safeHours;
            GameSession.LocalWolvesTaught = model.Step > WolvesStep;

            bool live = ctx != null && !hidden && !ctx.Vitals.IsDead && !ctx.Asleep;
            if (live && tuning == null && !Setup(ctx)) live = false;
            if (live && !model.Active && tip == null && Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
            {
                Begin();
                return;
            }
            if (lessons != null) lessons.Listening = tips && !model.Active;
            if (live && !model.Active && tips) TickTips(ctx);
            bool show = live && (model.Active || tip != null);
            Showing = show;
            group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            if (!show) return;

            float dt = Time.unscaledDeltaTime;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame)
            {
                if (Time.unscaledTime < endArmedUntil) { End(); return; }
                endArmedUntil = Time.unscaledTime + tuning.confirmEndSeconds;
            }
            if (!model.Active) { RefreshTip(); return; }

            if (doneUntil >= 0f)
            {
                // the "well done" moment, then the next step
                if (Time.unscaledTime >= doneUntil) { doneUntil = -1f; model.Next(); ResetStep(); }
                Refresh(ctx, true);
                return;
            }

            model.Tick(dt);
            var goal = Steps[model.Step].goal;
            Track(ctx, goal, dt, goal == Goal.OpenBag ? bagOpen : goal == Goal.OpenTree ? treeOpen : skillsOpen);

            if (goal == Goal.Read)
            {
                if (model.StepSeconds >= tuning.minReadSeconds && ctx.Controls.Jump.WasPressedThisFrame()) Advance(false);
            }
            else if (Done(ctx, goal, goal == Goal.OpenBag ? bagOpen : goal == Goal.OpenTree ? treeOpen : skillsOpen)) Advance(true);
            else if (model.StepSeconds >= tuning.stuckSeconds && keyboard != null
                     && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) Advance(false);

            if (model.Active) Refresh(ctx, false);
        }

        private bool Setup(PlayerContext ctx)
        {
            var db = ctx.Bag != null ? ctx.Bag.Database : null;
            if (db == null || db.Progress == null) return false;
            progress = db.Progress;
            tuning = progress.tutorial ?? new TutorialTuning();
            // the fire pit's recipe is the one that builds a Campfire: its stones and sticks are what to gather
            foreach (var r in db.recipes)
                if (r != null && r.buildPrefab != null && r.buildPrefab.GetComponent<Campfire>() != null) { fireRecipe = r; break; }
            stonesNeeded = Needs(progress.stone);
            sticksNeeded = Needs(progress.stick) + tuning.extraSticks;
            lessons = new TutorialLessons(db, tuning);
            if (seenSaved != null) lessons.Seen.UnionWith(seenSaved);
            return true;
        }

        /// <summary>Shows the next tip that is due, and takes it down on Space or after a while.</summary>
        private void TickTips(PlayerContext ctx)
        {
            if (tip != null && lessons.Urgent) tip = null; // danger goes first
            if (tip != null)
            {
                float shown = Time.unscaledTime - tipShownAt;
                if ((shown >= tuning.minReadSeconds && ctx.Controls.Jump.WasPressedThisFrame()) || shown >= tuning.tipSeconds)
                {
                    tip = null;
                    searchIn = tuning.searchEverySeconds; // a moment of quiet before the next one
                }
                return;
            }
            searchIn -= Time.unscaledDeltaTime;
            if (searchIn > 0f && !lessons.Urgent) return;
            searchIn = tuning.searchEverySeconds;
            tip = lessons.Next(ctx);
            if (tip == null) return;
            lessons.Shown(tip);
            tipShownAt = Time.unscaledTime;
            shownKey = null;
            PlayerAudio.Play(PlayerAudio.Sfx.Pickup, 0.3f);
        }

        private void RefreshTip()
        {
            bool armed = Time.unscaledTime < endArmedUntil;
            string key = $"tip|{tip}|{armed}|{Loc.UsingGamepad}";
            if (key == shownKey) return;
            shownKey = key;
            string name = lessons.NameFor(tip);
            header.text = Loc.Get("tutorial.tip.header");
            bar.fillAmount = 1f;
            title.text = Loc.Format($"tutorial.tip.{tip}.title", name);
            title.color = UIStyle.BarkInk;
            body.text = Loc.Format($"tutorial.tip.{tip}.text", name);
            body.alpha = 1f;
            count.gameObject.SetActive(false);
            footer.text = Loc.Get("tutorial.tip.ok") + "\n" + Loc.Get(armed ? "tutorial.tip.offconfirm" : "tutorial.tip.offkey");
        }

        private int Needs(ItemDefinition item)
        {
            if (fireRecipe != null)
                foreach (var a in fireRecipe.ingredients)
                    if (a.item == item) return a.count;
            return 0;
        }

        private void Advance(bool earned)
        {
            if (model.IsLast)
            {
                model.End();
                ResetStep();
                PlayerAudio.Play(PlayerAudio.Sfx.Triumph, 0.5f);
                GameEvents.Message(Loc.Get("tutorial.finished"), MessageKind.Ambient);
                return;
            }
            if (!earned) { model.Next(); ResetStep(); return; }
            PlayerAudio.Play(PlayerAudio.Sfx.Pickup, 0.45f);
            doneUntil = Time.unscaledTime + tuning.doneSeconds;
        }

        private void ResetStep()
        {
            turned = walked = 0f;
            tracking = sawPanel = ate = drank = fed = false;
            lastFuel = -1f;
            searchIn = 0f;
            doneUntil = -1f;
            shownKey = null;
        }

        /// <summary>Gathers what the current step watches: how far you turned and walked, panels opened, fires near.</summary>
        private void Track(PlayerContext ctx, Goal goal, float dt, bool panelOpen)
        {
            Vector3 forward = ctx.Camera.transform.forward, pos = ctx.transform.position;
            if (tracking)
            {
                turned += Vector3.Angle(forward, lastForward);
                Vector3 step = pos - lastPos;
                step.y = 0f;
                if (step.magnitude < 2f) walked += step.magnitude; // a respawn or teleport is not walking
            }
            tracking = true;
            lastForward = forward;
            lastPos = pos;
            if (panelOpen) sawPanel = true;

            if (goal < Goal.PlaceFire || goal > Goal.FeedFire) return;
            searchIn -= dt;
            if (searchIn <= 0f)
            {
                searchIn = tuning.searchEverySeconds;
                FindFires(pos);
            }
            if (goal == Goal.FeedFire && litPit != null)
            {
                float fuel = litPit.FuelMinutes;
                if (lastFuel >= 0f && fuel > lastFuel + 0.5f) fed = true;
                lastFuel = fuel;
            }
        }

        private void FindFires(Vector3 pos)
        {
            var oldLit = litPit;
            pit = litPit = null;
            float best = tuning.fireSearchMetres * tuning.fireSearchMetres, bestLit = best;
            foreach (var f in FindObjectsByType<Campfire>(FindObjectsSortMode.None))
            {
                float d = (f.transform.position - pos).sqrMagnitude;
                if (d < best) { best = d; pit = f; }
                if (f.IsLit && d < bestLit) { bestLit = d; litPit = f; }
            }
            if (litPit != oldLit) lastFuel = -1f;
        }

        private int Have(PlayerContext ctx, ItemDefinition item) => item != null ? ctx.Bag.Inventory.Count(item) : 0;

        private bool FireKnown(PlayerContext ctx) =>
            fireRecipe != null && ctx.TryGetComponent<CraftingSystem>(out var c) && c.Book.IsKnown(fireRecipe);

        private bool Done(PlayerContext ctx, Goal goal, bool panelOpen)
        {
            switch (goal)
            {
                case Goal.Look: return turned >= tuning.lookDegrees;
                case Goal.Walk: return walked >= tuning.walkMetres;
                case Goal.Stones: return Have(ctx, progress.stone) >= stonesNeeded;
                case Goal.Sticks: return Have(ctx, progress.stick) >= sticksNeeded;
                case Goal.HoldStick: return FireKnown(ctx) || (progress.stick != null && ctx.HeldItem == progress.stick);
                case Goal.FireIdea: return FireKnown(ctx);
                case Goal.PlaceFire: return pit != null;
                case Goal.LightFire: return litPit != null;
                case Goal.FeedFire: return fed;
                case Goal.Drink: return drank;
                case Goal.Eat: return ate;
                case Goal.SharpStone: return Have(ctx, progress.sharpStone) > 0;
                case Goal.OpenBag: case Goal.OpenTree: case Goal.OpenSkills: return sawPanel && !panelOpen;
                default: return false;
            }
        }

        /// <summary>
        /// What must come first before the step can be done (a Loc key; arg fills its {0}), or null. The guide never
        /// asks for what cannot be done yet: this text stands in for the step's until it is sorted.
        /// </summary>
        private string Blocker(PlayerContext ctx, Goal goal, out string arg)
        {
            arg = "";
            int sticks = Have(ctx, progress.stick);
            switch (goal)
            {
                case Goal.HoldStick:
                    return sticks == 0 && !FireKnown(ctx) ? "tutorial.need.stick" : null;
                case Goal.FireIdea:
                    if (sticks == 0) return "tutorial.need.stick";
                    if (ctx.HeldItem != progress.stick) return "tutorial.need.holdstick";
                    return sticks < 2 ? "tutorial.need.twosticks" : null;
                case Goal.PlaceFire:
                    if (!FireKnown(ctx)) return "tutorial.need.fireidea";
                    if (ctx.TryGetComponent<BuildMode>(out var build) && build.Active) return null; // paid for when put down
                    arg = Missing(ctx, fireRecipe);
                    return arg.Length > 0 ? "tutorial.need.materials" : null;
                case Goal.LightFire:
                    if (pit == null) return "tutorial.need.pit";
                    return sticks == 0 ? "tutorial.need.stick" : null;
                case Goal.FeedFire:
                    if (litPit == null) return pit != null ? "tutorial.need.relight" : "tutorial.need.pit";
                    return HasFuel(ctx) ? null : "tutorial.need.fuel";
                case Goal.Drink:
                    return ctx.Vitals.Model.Thirst >= VitalsModel.Max - 1f ? "tutorial.need.thirst" : null;
                case Goal.SharpStone:
                    if (Have(ctx, progress.sharpStone) > 0) return null;
                    if (Have(ctx, progress.stone) < 2) return "tutorial.need.twostones";
                    return SharpKnown(ctx) ? null : "tutorial.need.sharpidea";
                default:
                    return null;
            }
        }

        /// <summary>"Stone ×2, Stick ×1": what the bag still lacks for a recipe (empty when it has it all).</summary>
        private string Missing(PlayerContext ctx, RecipeDefinition r)
        {
            if (r == null) return "";
            var parts = new List<string>();
            foreach (var a in r.ingredients)
            {
                int lack = a.count - Have(ctx, a.item);
                if (a.item != null && lack > 0) parts.Add($"{ItemKnowledge.Name(a.item)} ×{lack}");
            }
            return string.Join(", ", parts);
        }

        private static bool HasFuel(PlayerContext ctx)
        {
            foreach (var s in ctx.Bag.Inventory.Slots)
                if (s != null && s.item != null && s.count > 0 && s.item.fuelMinutes > 0f) return true;
            return false;
        }

        private bool SharpKnown(PlayerContext ctx)
        {
            if (!ctx.TryGetComponent<CraftingSystem>(out var c)) return false;
            foreach (var r in ctx.Bag.Database.recipes)
                if (r != null && r.output == progress.sharpStone) return c.Book.IsKnown(r);
            return false;
        }

        private void Refresh(PlayerContext ctx, bool done)
        {
            var (id, goal) = Steps[model.Step];
            int have = goal == Goal.Stones ? Have(ctx, progress.stone) : goal == Goal.Sticks ? Have(ctx, progress.stick) : -1;
            bool stuck = goal != Goal.Read && model.StepSeconds >= tuning.stuckSeconds;
            bool armed = Time.unscaledTime < endArmedUntil;
            string need = done ? null : Blocker(ctx, goal, out needArg);
            // rebuild the text only when something in it changed (it follows the device in use too)
            string key = $"{model.Step}|{done}|{have}|{stuck}|{armed}|{need}|{needArg}|{Loc.UsingGamepad}";
            if (key == shownKey) return;
            shownKey = key;

            header.text = Loc.Format("tutorial.header", model.Step + 1, model.Count);
            bar.fillAmount = (model.Step + (done ? 1f : 0f)) / model.Count;
            title.text = done ? Loc.Get("tutorial.done") : Loc.Get($"tutorial.{id}.title");
            title.color = done ? Accent : UIStyle.BarkInk;
            int needed = goal == Goal.Stones ? stonesNeeded : sticksNeeded;
            body.text = need != null ? Loc.Format(need, needArg) : Loc.Format($"tutorial.{id}.text", needed);
            body.alpha = done ? 0.5f : 1f;
            body.color = need != null ? Accent : UIStyle.BarkInk;

            var item = goal == Goal.Stones ? progress.stone : progress.stick;
            count.gameObject.SetActive(have >= 0 && item != null);
            if (have >= 0 && item != null) count.text = Loc.Format("tutorial.progress", ItemKnowledge.Name(item), Mathf.Min(have, needed), needed);

            string next = goal == Goal.Read ? Loc.Get(model.IsLast ? "tutorial.finish" : "tutorial.next")
                : stuck ? Loc.Get("tutorial.stuck") : "";
            string end = armed ? Loc.Get("tutorial.endconfirm") : Loc.Get("tutorial.endkey");
            footer.text = next.Length > 0 ? next + "\n" + end : end;
        }
    }
}
