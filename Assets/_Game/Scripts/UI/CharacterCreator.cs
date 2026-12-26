using System;
using System.Collections.Generic;
using System.Linq;
using LastEmber.Core;
using LastEmber.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>
    /// Choose how you look at the start of a world: sections on the left, the character in the middle, the
    /// chosen section on a skin to the right.
    /// Each section moves the camera (face sections close up); drag or A/D turns the character, the wheel zooms.
    /// </summary>
    public class CharacterCreator : MonoBehaviour
    {
        private const float RowWidth = 530f;
        private const int SwatchCount = 8;
        private const float DragTurn = 0.35f, KeyTurn = 140f, ZoomStep = 0.12f, RandomLow = 0.12f, RandomHigh = 0.88f;

        private class Section { public string key; public float close; public RectTransform page; public Button tab; }

        private CharacterLook look;
        private Action<CharacterLook> preview, done;
        private readonly List<Section> sections = new List<Section>();
        private readonly List<Action> refresh = new List<Action>();
        private readonly List<Action<CharacterLook>> randomizers = new List<Action<CharacterLook>>();
        private TextMeshProUGUI heading;
        private RectTransform panel;
        private int current;
        private float turn, zoom;
        private bool dragging;

        public bool Showing => gameObject.activeSelf;

        public static CharacterCreator Create(Transform parent)
        {
            var root = UIFactory.Rect("CharacterCreator", parent).Stretch();
            var c = root.gameObject.AddComponent<CharacterCreator>();
            var dark = UIFactory.Image("Shade", root, Color.white, UIFactory.SideShade).rectTransform;
            dark.Anchor(Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(900f, 0f));
            var stage = UIStyle.Stage(root);
            UIStyle.Head(stage, Loc.Get("look.title"), Loc.Get("look.sub"));

            var tabs = UIStyle.Stack(UIStyle.Box("Sections", stage, 64f, 170f, 320f, 560f), 6f);
            var inner = UIStyle.Hide(stage, 980f, 80f, 580f, 750f);
            inner.parent.GetComponent<Image>().raycastTarget = true; // dragging on the skin does not turn the character
            c.panel = inner;
            UIFactory.Rect("Heading", inner).Size(RowWidth / UIStyle.K, 38f);
            c.heading = UIStyle.Heading(inner.Find("Heading"), "");
            c.heading.rectTransform.Stretch();

            var art = CharacterArt.Instance;
            c.AddSection(tabs, "body", 0f, page =>
            {
                c.Label(page, "menu.human");
                c.Choices(page, HumanTypes.All.Length, HumanTypes.All.Length, i => Loc.Get(HumanTypes.All[i].LocKey + ".name"), null,
                    l => HumanTypes.All.ToList().FindIndex(h => h.species == HumanTypes.Parse(l.human)), (l, i) => l.human = HumanTypes.All[i].species.ToString(), false);
                var info = UIFactory.Text("HumanInfo", page, "", 18f, UIFactory.InkDim, TextAlignmentOptions.TopLeft);
                info.rectTransform.sizeDelta = new Vector2(RowWidth, 96f);
                c.refresh.Add(() => info.text = Loc.Get(HumanTypes.Get(HumanTypes.Parse(c.look.human)).LocKey + ".desc"));
                c.Choices(page, 2, 2, i => Loc.Get(i == 0 ? "look.male" : "look.female"), null, l => l.female ? 1 : 0, (l, i) => { if (l.female != (i == 1)) { l.female = i == 1; l.hair = 1; } }, false);
                c.Slider(page, "look.height", l => l.height, (l, v) => l.height = v);
                c.Slider(page, "look.weight", l => l.weight, (l, v) => l.weight = v);
                c.Slider(page, "look.muscle", l => l.muscle, (l, v) => l.muscle = v);
                c.Slider(page, "look.age", l => l.age, (l, v) => l.age = v, 0.45f);
                c.Slider(page, "look.neck", l => l.neck, (l, v) => l.neck = v);
                c.Slider(page, "look.headSize", l => l.headSize, (l, v) => l.headSize = v);
            });
            c.AddSection(tabs, "face", 1f, page =>
            {
                c.Label(page, "look.origin");
                c.Slider(page, "look.african", l => l.african, (l, v) => l.african = v);
                c.Slider(page, "look.asian", l => l.asian, (l, v) => l.asian = v);
                c.Label(page, "look.shape");
                c.Slider(page, "look.jaw", l => l.jaw, (l, v) => l.jaw = v);
                c.Slider(page, "look.chin", l => l.chin, (l, v) => l.chin = v);
                c.Slider(page, "look.cheeks", l => l.cheeks, (l, v) => l.cheeks = v);
            });
            c.AddSection(tabs, "nose", 1f, page =>
            {
                c.Slider(page, "look.noseSize", l => l.noseSize, (l, v) => l.noseSize = v);
                c.Slider(page, "look.noseWidth", l => l.noseWidth, (l, v) => l.noseWidth = v);
                c.Slider(page, "look.noseHump", l => l.noseHump, (l, v) => l.noseHump = v);
                c.Slider(page, "look.noseTip", l => l.noseTip, (l, v) => l.noseTip = v);
            });
            c.AddSection(tabs, "mouth", 1f, page =>
            {
                c.Slider(page, "look.mouthWidth", l => l.mouthWidth, (l, v) => l.mouthWidth = v);
                c.Slider(page, "look.lips", l => l.lips, (l, v) => l.lips = v);
                c.Label(page, "look.earsTitle");
                c.Slider(page, "look.ears", l => l.ears, (l, v) => l.ears = v);
                c.Slider(page, "look.earShape", l => l.earShape, (l, v) => l.earShape = v);
            });
            c.AddSection(tabs, "hair", 0.75f, page =>
            {
                c.Label(page, "look.hairStyle");
                // Index 0 is no hair, then the styles of the chosen body; tiles past the body's styles hide.
                int most = Mathf.Max(art.maleHair.Length, art.femaleHair.Length) + 1;
                c.Choices(page, most, 3, i => i == 0 ? Loc.Get("look.hair.none") : i <= c.Styles.Length ? Loc.Get("look.hair." + c.Styles[i - 1]) : "",
                    null, l => l.hair, (l, i) => l.hair = i, false, i => i <= c.Styles.Length);
                c.randomizers.Add(l => l.hair = UnityEngine.Random.Range(1, c.Styles.Length + 1)); // random never shaves the head
                c.Label(page, "look.hairColor");
                c.Swatches(page, i => art.hairTint.Evaluate(i / (SwatchCount - 1f)) * art.hairBase, l => l.hairColor, (l, v) => l.hairColor = v, 0.8f);
            });
            c.AddSection(tabs, "skin", 0.85f, page =>
            {
                c.Label(page, "look.skin");
                c.Swatches(page, i => art.skinTint.Evaluate(i / (SwatchCount - 1f)) * art.skinBase, l => l.skin, (l, v) => l.skin = v);
                c.Label(page, "look.eyes");
                int eyes = Mathf.Max(1, art.eyeSwatches != null ? art.eyeSwatches.Length : 0);
                c.Choices(page, eyes, SwatchCount, null, i => art.eyeSwatches != null && i < art.eyeSwatches.Length ? art.eyeSwatches[i] : Color.grey,
                    l => l.eyes, (l, i) => l.eyes = i, true);
            });
            c.AddSection(tabs, "clothes", 0.1f, page =>
            {
                c.Label(page, "look.clothes");
                c.Swatches(page, i => art.clothesTint.Evaluate(i / (SwatchCount - 1f)) * art.clothesBase, l => l.clothes, (l, v) => l.clothes = v);
            });

            UIStyle.Words(stage, Loc.Get("look.hints"), 17f, UIStyle.Dim).At(64f, 856f, 900f, 30f);
            UIStyle.Plain(stage, "Random", Loc.Get("look.random"), c.Randomize, 180f, 52f, 20f).At(1140f, 836f, 180f, 52f);
            UIStyle.Go(stage, "Done", Loc.Get("look.done"), c.Finish, 210f, 60f).At(1336f, 832f, 210f, 60f);

            GameEvents.OnCharacterCreatorRequested += c.Open;
            root.gameObject.SetActive(false);
            return c;
        }

        private void OnDestroy() => GameEvents.OnCharacterCreatorRequested -= Open;

        private string[] Styles => CharacterArt.Instance.HairOf(look != null && look.female);

        private void AddSection(Transform tabs, string key, float close, Action<RectTransform> fill)
        {
            int index = sections.Count;
            var tab = UIStyle.MenuLine(tabs, "Tab_" + key, Loc.Get("look.section." + key), () => Select(index), 320f, 48f, 28f);
            var page = UIFactory.Rect("Page_" + key, panel);
            page.sizeDelta = new Vector2(RowWidth, 570f);
            UIFactory.VerticalList(page, 10f, TextAnchor.UpperLeft);
            fill(page);
            sections.Add(new Section { key = key, close = close, page = page, tab = tab });
        }

        private void Label(Transform page, string key)
        {
            var t = UIFactory.Text("Label", page, Loc.Get(key), 22f, UIFactory.InkDim, TextAlignmentOptions.BottomLeft);
            t.fontStyle = FontStyles.SmallCaps;
            t.characterSpacing = 3f;
            t.rectTransform.sizeDelta = new Vector2(RowWidth, 34f);
        }

        private void Slider(Transform page, string key, Func<CharacterLook, float> get, Action<CharacterLook, float> set, float randomHigh = RandomHigh)
        {
            var s = UIFactory.Slider(key, UIFactory.Row(page, Loc.Get(key), RowWidth, 40f), 0f, 1f, 0f, v => Change(l => set(l, v)), 250f);
            refresh.Add(() => s.SetValueWithoutNotify(get(look)));
            randomizers.Add(l => set(l, UnityEngine.Random.Range(RandomLow, randomHigh)));
        }

        /// <summary>A row of colour circles, and a slider under them that fine-tunes between two.</summary>
        private void Swatches(Transform page, Func<int, Color> colour, Func<CharacterLook, float> get, Action<CharacterLook, float> set, float randomHigh = 1f)
        {
            Choices(page, SwatchCount, SwatchCount, null, colour, l => Mathf.RoundToInt(get(l) * (SwatchCount - 1)), (l, i) => set(l, i / (SwatchCount - 1f)), false);
            randomizers.Add(l => set(l, UnityEngine.Random.Range(0f, randomHigh)));
            var s = UIFactory.Slider("Fine", page, 0f, 1f, 0f, v => Change(l => set(l, v)), RowWidth);
            refresh.Add(() => s.SetValueWithoutNotify(get(look)));
        }

        /// <summary>Tiles to pick one of: text tiles when <paramref name="label"/> is given, colour circles otherwise.</summary>
        private void Choices(Transform page, int count, int perRow, Func<int, string> label, Func<int, Color> colour,
            Func<CharacterLook, int> get, Action<CharacterLook, int> set, bool random, Func<int, bool> shown = null)
        {
            const float Gap = 10f;
            float size = (RowWidth - Gap * (perRow - 1)) / perRow;
            Vector2 cell = label != null ? new Vector2(size, 50f) : new Vector2(size, size);
            var grid = UIFactory.Rect("Choices", page);
            int rows = (count + perRow - 1) / perRow;
            grid.sizeDelta = new Vector2(RowWidth, rows * cell.y + (rows - 1) * Gap);
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = cell;
            g.spacing = new Vector2(Gap, Gap);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = perRow;

            var marks = new Image[count];
            var tiles = new Button[count];
            for (int i = 0; i < count; i++)
            {
                int n = i;
                var tile = label != null ? UIStyle.BarkButton(grid, "Choice" + i, "", () => Change(l => set(l, n)), cell.x / UIStyle.K, cell.y / UIStyle.K)
                    : UIFactory.Button("Choice" + i, grid, "", () => Change(l => set(l, n)), cell.x, cell.y, 22f);
                if (label == null)
                {
                    var img = (Image)tile.targetGraphic;
                    img.sprite = UIFactory.Circle;
                    img.type = Image.Type.Simple;
                    img.color = colour(i);
                    var colours = tile.colors;
                    colours.normalColor = Color.white;
                    colours.highlightedColor = colours.selectedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
                    tile.colors = colours;
                    Destroy(tile.GetComponentInChildren<TextMeshProUGUI>().gameObject);
                }
                if (label == null)
                {
                    marks[i] = UIFactory.Image("Mark", tile.transform, UIFactory.Ember, UIFactory.Ring);
                    marks[i].rectTransform.Stretch(-5f);
                }
                tiles[i] = tile;
            }
            refresh.Add(() =>
            {
                int chosen = get(look);
                for (int i = 0; i < count; i++)
                {
                    tiles[i].gameObject.SetActive(shown == null || shown(i));
                    if (label != null) tiles[i].SetLabel(label(i));
                    if (label != null) tiles[i].image.color = i == chosen ? UIFactory.Ember : UIStyle.Bark;
                    else marks[i].enabled = i == chosen;
                }
            });
            if (random) randomizers.Add(l => { int pick; do pick = UnityEngine.Random.Range(0, count); while (shown != null && !shown(pick)); set(l, pick); });
        }

        private void Open(CharacterLook start, Action<CharacterLook> onPreview, Action<CharacterLook> onDone)
        {
            look = start;
            if (string.IsNullOrEmpty(look.human)) look.human = GameSession.Species.ToString();
            preview = onPreview;
            done = onDone;
            turn = zoom = 0f;
            gameObject.SetActive(true);
            Select(0);
        }

        private void Select(int index)
        {
            current = (index + sections.Count) % sections.Count;
            zoom = 0f;
            for (int i = 0; i < sections.Count; i++)
            {
                bool on = i == current;
                sections[i].page.gameObject.SetActive(on);
                sections[i].tab.GetComponent<UICoal>().Keep(on);
            }
            heading.text = Loc.Get("look.section." + sections[current].key);
            Refresh();
        }

        private void Update()
        {
            var mouse = Mouse.current;
            var keys = Keyboard.current;
            bool overMenu = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            var finger = Touchscreen.current?.primaryTouch;
            if (finger != null)
            {
                if (finger.press.wasPressedThisFrame) dragging = !OverMenu(finger.position.ReadValue());
                if (!finger.press.isPressed) dragging = false;
                if (dragging) turn -= finger.delta.ReadValue().x * DragTurn;
            }
            else
            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame) dragging = !overMenu;
                if (!mouse.leftButton.isPressed) dragging = false;
                if (dragging) turn -= mouse.delta.ReadValue().x * DragTurn;
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0f && !overMenu) zoom = Mathf.Clamp(zoom + Mathf.Sign(wheel) * ZoomStep, -1f, 1f);
            }
            if (keys != null)
            {
                if (keys.aKey.isPressed) turn += KeyTurn * Time.unscaledDeltaTime;
                if (keys.dKey.isPressed) turn -= KeyTurn * Time.unscaledDeltaTime;
                if (keys.qKey.wasPressedThisFrame) Select(current - 1);
                if (keys.eKey.wasPressedThisFrame) Select(current + 1);
                if (keys.rKey.wasPressedThisFrame) Randomize();
            }
            GameEvents.CreatorView(turn, Mathf.Clamp01(sections[current].close + zoom));
        }

        private static bool OverMenu(Vector2 at)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = at }, hits);
            return hits.Count > 0;
        }

        private void Randomize() => Change(l => { foreach (var r in randomizers) r(l); });

        private void Change(Action<CharacterLook> edit)
        {
            edit(look);
            Refresh();
            preview?.Invoke(look);
        }

        private void Refresh()
        {
            foreach (var r in refresh) r();
        }

        private void Finish()
        {
            gameObject.SetActive(false);
            GameEvents.CreatorView(0f, 0f);
            var call = done;
            done = preview = null;
            call?.Invoke(look);
        }
    }
}
