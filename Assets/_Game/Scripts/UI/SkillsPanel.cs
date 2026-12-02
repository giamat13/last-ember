using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>Optional skills screen. Progress is read from the existing saved skill model.</summary>
    public class SkillsPanel : MonoBehaviour
    {
        private sealed class SkillRow { public TextMeshProUGUI Label; public Image Fill; }
        private static readonly Skill[] AllSkills = (Skill[])System.Enum.GetValues(typeof(Skill));
        private readonly SkillRow[] rows = new SkillRow[AllSkills.Length];
        private PlayerContext ctx;

        public static SkillsPanel Create(Transform parent)
        {
            var root = UIFactory.Rect("SkillsPanel", parent);
            var panel = root.gameObject.AddComponent<SkillsPanel>();
            panel.Build(root);
            root.gameObject.SetActive(false);
            return panel;
        }

        private void Build(RectTransform root)
        {
            var panel = UIFactory.Panel("SkillsFrame", root, new Vector2(760f, 660f), Loc.Get("skills.title"));
            var hint = UIFactory.Text("Hint", panel, Loc.Get("skills.hint"), 20f, UIFactory.InkDim);
            hint.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -88f), new Vector2(-80f, 34f));
            for (int i = 0; i < rows.Length; i++)
            {
                float y = -145f - i * 60f;
                var label = UIFactory.Text("Skill" + i, panel, "", 25f, UIFactory.Ink, TextAlignmentOptions.Left);
                label.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(52f, y), new Vector2(-104f, 30f));
                var track = UIFactory.Image("Track" + i, panel, new Color(1f, 1f, 1f, 0.12f), UIFactory.SlotFrame);
                track.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(52f, y - 34f), new Vector2(-104f, 9f));
                var fill = UIFactory.Image("Progress" + i, track.rectTransform, UIFactory.Ember);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Left;
                fill.rectTransform.Stretch();
                rows[i] = new SkillRow { Label = label, Fill = fill };
            }
        }

        private void Update()
        {
            if (ctx == null) ctx = PlayerContext.Local;
            if (ctx == null) return;
            var model = ctx.Skills.Model;
            for (int i = 0; i < rows.Length; i++)
            {
                Skill skill = AllSkills[i];
                rows[i].Label.text = Loc.Get("skill." + skill) + "    " +
                    Loc.Format("skills.level", model.Level(skill), model.MaxLevel(skill));
                rows[i].Fill.fillAmount = model.Progress01(skill);
            }
        }
    }
}
