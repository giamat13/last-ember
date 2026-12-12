using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastEmber.UI
{
    /// <summary>"− 3 +" next to a Craft button: how many to make in one go.</summary>
    public class AmountStepper : MonoBehaviour
    {
        public const float Width = 124f;

        private Button minus, plus;
        private TextMeshProUGUI label;
        private int max = 1, per = 1;
        private System.Action<int> changed;

        public int Value { get; private set; } = 1;

        public static AmountStepper Create(Transform parent, System.Action<int> changed)
        {
            var rt = UIFactory.Rect("Amount", parent);
            rt.sizeDelta = new Vector2(Width, 44f);
            var s = rt.gameObject.AddComponent<AmountStepper>();
            s.changed = changed;
            s.minus = s.Arrow(rt, "Less", "−", 0f, -1);
            s.plus = s.Arrow(rt, "More", "+", 1f, 1);
            s.label = UIFactory.Text("Value", rt, "1", 24f, UIFactory.Ink);
            s.label.rectTransform.Stretch();
            return s;
        }

        private Button Arrow(RectTransform root, string name, string text, float side, int step)
        {
            var b = UIFactory.Button(name, root, text, () => { Set(Value + step); changed?.Invoke(Value); }, 36f, 44f, 26f);
            var at = new Vector2(side, 0.5f);
            ((RectTransform)b.transform).Anchor(at, at, at, Vector2.zero, new Vector2(36f, 44f));
            return b;
        }

        /// <summary>Shows a choice of <paramref name="value"/> crafts out of at most <paramref name="most"/>, each making <paramref name="each"/> units.</summary>
        public void Show(int value, int most, int each)
        {
            max = Mathf.Max(1, most);
            per = Mathf.Max(1, each);
            Set(value);
        }

        private void Set(int value)
        {
            Value = Mathf.Clamp(value, 1, max);
            label.text = (Value * per).ToString();
            minus.interactable = Value > 1;
            plus.interactable = Value < max;
        }
    }
}
