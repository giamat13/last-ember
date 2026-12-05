using System;
using LastEmber.Core;
using LastEmber.Player;
using UnityEngine;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>Choose how you look at the start of a world. The camera shows you from the front while it is open.</summary>
    public class CharacterCreator : MonoBehaviour
    {
        private const float Width = 560f;

        private CharacterLook look;
        private Action<CharacterLook> preview, done;
        private Button sexButton, hairButton, eyesButton, pageButton;
        private readonly System.Collections.Generic.List<(Slider slider, Func<CharacterLook, float> get)> sliders =
            new System.Collections.Generic.List<(Slider, Func<CharacterLook, float>)>();
        private RectTransform[] pages;
        private int page;

        public bool Showing => gameObject.activeSelf;

        public static CharacterCreator Create(Transform parent)
        {
            var panel = UIFactory.Panel("CharacterCreator", parent, new Vector2(Width + 60f, 660f), Loc.Get("look.title"));
            panel.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(Width + 60f, 660f));
            var c = panel.gameObject.AddComponent<CharacterCreator>();
            var root = UIFactory.Rect("Column", panel);
            root.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(Width, 500f));
            UIFactory.VerticalList(root, 8f, TextAnchor.UpperCenter);
            c.pageButton = UIFactory.Button("Page", root, "", c.NextPage, Width, 44f, 22f);
            RectTransform Page(string name)
            {
                var p = UIFactory.Rect(name, root);
                p.sizeDelta = new Vector2(Width, 380f);
                UIFactory.VerticalList(p, 6f, TextAnchor.UpperCenter);
                return p;
            }

            var body = Page("Body");
            c.sexButton = UIFactory.Button("Sex", UIFactory.Row(body, Loc.Get("look.sex"), Width), "", () => c.Change(l => { l.female = !l.female; l.hair = 1; }), 260f, 40f, 22f);
            c.SliderRow(body, "look.weight", l => l.weight, (l, v) => l.weight = v);
            c.SliderRow(body, "look.muscle", l => l.muscle, (l, v) => l.muscle = v);
            c.SliderRow(body, "look.age", l => l.age, (l, v) => l.age = v);
            c.SliderRow(body, "look.height", l => l.height, (l, v) => l.height = v);
            c.SliderRow(body, "look.neck", l => l.neck, (l, v) => l.neck = v);
            c.SliderRow(body, "look.african", l => l.african, (l, v) => l.african = v);
            c.SliderRow(body, "look.asian", l => l.asian, (l, v) => l.asian = v);

            var face = Page("Face");
            c.SliderRow(face, "look.noseSize", l => l.noseSize, (l, v) => l.noseSize = v);
            c.SliderRow(face, "look.noseWidth", l => l.noseWidth, (l, v) => l.noseWidth = v);
            c.SliderRow(face, "look.noseHump", l => l.noseHump, (l, v) => l.noseHump = v);
            c.SliderRow(face, "look.noseTip", l => l.noseTip, (l, v) => l.noseTip = v);
            c.SliderRow(face, "look.jaw", l => l.jaw, (l, v) => l.jaw = v);
            c.SliderRow(face, "look.chin", l => l.chin, (l, v) => l.chin = v);
            c.SliderRow(face, "look.cheeks", l => l.cheeks, (l, v) => l.cheeks = v);

            var face2 = Page("Face2");
            c.SliderRow(face2, "look.mouthWidth", l => l.mouthWidth, (l, v) => l.mouthWidth = v);
            c.SliderRow(face2, "look.lips", l => l.lips, (l, v) => l.lips = v);
            c.SliderRow(face2, "look.ears", l => l.ears, (l, v) => l.ears = v);
            c.SliderRow(face2, "look.earShape", l => l.earShape, (l, v) => l.earShape = v);

            var colours = Page("Colours");
            c.hairButton = UIFactory.Button("Hair", UIFactory.Row(colours, Loc.Get("look.hair"), Width), "", () => c.Change(l => l.hair = (l.hair + 1) % (CharacterArt.Instance.HairOf(l.female).Length + 1)), 260f, 40f, 22f);
            c.SliderRow(colours, "look.hairColor", l => l.hairColor, (l, v) => l.hairColor = v);
            c.SliderRow(colours, "look.skin", l => l.skin, (l, v) => l.skin = v);
            c.eyesButton = UIFactory.Button("Eyes", UIFactory.Row(colours, Loc.Get("look.eyes"), Width), "", () => c.Change(l => l.eyes = (l.eyes + 1) % Mathf.Max(1, CharacterArt.Instance.eyeColours.Length)), 260f, 40f, 22f);
            c.SliderRow(colours, "look.clothes", l => l.clothes, (l, v) => l.clothes = v);

            c.pages = new[] { body, face, face2, colours };
            UIFactory.Button("Done", root, Loc.Get("look.done"), c.Finish, Width, 48f, 24f);

            GameEvents.OnCharacterCreatorRequested += c.Open;
            panel.gameObject.SetActive(false);
            return c;
        }

        private void OnDestroy() => GameEvents.OnCharacterCreatorRequested -= Open;

        private void SliderRow(Transform col, string key, Func<CharacterLook, float> get, Action<CharacterLook, float> set) =>
            sliders.Add((UIFactory.Slider(key, UIFactory.Row(col, Loc.Get(key), Width, 40f), 0f, 1f, 0f, v => Change(l => set(l, v)), 290f), get));

        private void NextPage()
        {
            page = (page + 1) % pages.Length;
            Refresh();
        }

        private void Open(CharacterLook start, Action<CharacterLook> onPreview, Action<CharacterLook> onDone)
        {
            look = start;
            preview = onPreview;
            done = onDone;
            gameObject.SetActive(true);
            Refresh();
        }

        private void Change(Action<CharacterLook> edit)
        {
            edit(look);
            Refresh();
            preview?.Invoke(look);
        }

        private void Refresh()
        {
            sexButton.SetLabel(Loc.Get(look.female ? "look.female" : "look.male"));
            var styles = CharacterArt.Instance.HairOf(look.female);
            hairButton.SetLabel(look.hair == 0 ? Loc.Get("look.hair.none") : Loc.Format("look.hair.n", look.hair, styles.Length));
            eyesButton.SetLabel(Loc.Format("look.eyes.n", look.eyes + 1, Mathf.Max(1, CharacterArt.Instance.eyeColours.Length)));
            foreach (var (slider, get) in sliders) slider.SetValueWithoutNotify(get(look));
            for (int i = 0; i < pages.Length; i++) pages[i].gameObject.SetActive(i == page);
            pageButton.SetLabel(Loc.Format("look.page", Loc.Get("look.page." + pages[page].name), page + 1, pages.Length));
        }

        private void Finish()
        {
            gameObject.SetActive(false);
            var call = done;
            done = preview = null;
            call?.Invoke(look);
        }
    }
}
