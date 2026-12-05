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
        private Button sexButton, hairButton;
        private Slider weight, muscle, age, african, asian, skin, hairColor;

        public bool Showing => gameObject.activeSelf;

        public static CharacterCreator Create(Transform parent)
        {
            var panel = UIFactory.Panel("CharacterCreator", parent, new Vector2(Width + 60f, 600f), Loc.Get("look.title"));
            panel.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(Width + 60f, 600f));
            var c = panel.gameObject.AddComponent<CharacterCreator>();
            var col = UIFactory.Rect("Column", panel);
            col.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(Width, 480f));
            UIFactory.VerticalList(col, 10f, TextAnchor.UpperCenter);

            c.sexButton = UIFactory.Button("Sex", UIFactory.Row(col, Loc.Get("look.sex"), Width), "", () => c.Change(l => { l.female = !l.female; l.hair = 1; }), 260f, 44f, 24f);
            c.hairButton = UIFactory.Button("Hair", UIFactory.Row(col, Loc.Get("look.hair"), Width), "", () => c.Change(l => l.hair = (l.hair + 1) % (CharacterArt.Instance.HairOf(l.female).Length + 1)), 260f, 44f, 24f);
            c.hairColor = c.SliderRow(col, "look.hairColor", (l, v) => l.hairColor = v);
            c.skin = c.SliderRow(col, "look.skin", (l, v) => l.skin = v);
            c.weight = c.SliderRow(col, "look.weight", (l, v) => l.weight = v);
            c.muscle = c.SliderRow(col, "look.muscle", (l, v) => l.muscle = v);
            c.age = c.SliderRow(col, "look.age", (l, v) => l.age = v);
            c.african = c.SliderRow(col, "look.african", (l, v) => l.african = v);
            c.asian = c.SliderRow(col, "look.asian", (l, v) => l.asian = v);
            UIFactory.Button("Done", col, Loc.Get("look.done"), c.Finish);

            GameEvents.OnCharacterCreatorRequested += c.Open;
            panel.gameObject.SetActive(false);
            return c;
        }

        private void OnDestroy() => GameEvents.OnCharacterCreatorRequested -= Open;

        private Slider SliderRow(Transform col, string key, Action<CharacterLook, float> set) =>
            UIFactory.Slider(key, UIFactory.Row(col, Loc.Get(key), Width), 0f, 1f, 0f, v => Change(l => set(l, v)), 290f);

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
            weight.SetValueWithoutNotify(look.weight);
            muscle.SetValueWithoutNotify(look.muscle);
            age.SetValueWithoutNotify(look.age);
            african.SetValueWithoutNotify(look.african);
            asian.SetValueWithoutNotify(look.asian);
            skin.SetValueWithoutNotify(look.skin);
            hairColor.SetValueWithoutNotify(look.hairColor);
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
