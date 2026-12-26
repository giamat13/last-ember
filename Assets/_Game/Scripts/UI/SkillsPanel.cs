using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>Skills overview. Every skill is presented in its own compact progression card.</summary>
    public class SkillsPanel : MonoBehaviour
    {
        private sealed class SkillRow
        {
            public Button Line;
            public RectTransform Bone;
            public TextMeshProUGUI Level;
            public int LastLevel = -1;
            public int LastMaxLevel = -1;
        }

        private static readonly Skill[] AllSkills = (Skill[])System.Enum.GetValues(typeof(Skill));
        internal static readonly Color[] Accents =
        {
            new Color(0.95f, 0.58f, 0.27f), new Color(0.82f, 0.48f, 0.32f),
            new Color(0.35f, 0.68f, 0.78f), new Color(0.78f, 0.65f, 0.38f),
            new Color(0.70f, 0.62f, 0.48f), new Color(0.52f, 0.70f, 0.39f),
            new Color(0.63f, 0.68f, 0.82f), new Color(0.88f, 0.53f, 0.72f)
        };

        private readonly SkillRow[] rows = new SkillRow[AllSkills.Length];
        private PlayerContext ctx;
        private TextMeshProUGUI name, about, next;
        private RectTransform fill;
        private int picked;

        public static SkillsPanel Create(Transform parent)
        {
            var root = UIFactory.Rect("SkillsPanel", parent).Stretch();
            UIStyle.ShadeFull(root);
            var panel = root.gameObject.AddComponent<SkillsPanel>();
            panel.Build(root);
            root.gameObject.SetActive(false);
            return panel;
        }

        private void Build(RectTransform root)
        {
            var stage = UIStyle.Stage(root);
            UIStyle.Head(stage, Loc.Get("skills.title"), Loc.Get("skills.motto"));
            UIStyle.Plain(stage, "Close", Loc.Get("ui.close"), () => gameObject.SetActive(false), 140f).At(1396f, 48f, 140f, 44f);

            var list = UIStyle.Stack(UIStyle.Box("Skills", stage, 64f, 160f, 1100f, 690f), 8f);
            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                var line = UIStyle.Plain(list, "Skill" + i, "", () => Pick(index), 1100f, 76f);
                var label = UIStyle.Heading(line.transform, Loc.Get("skill." + AllSkills[i]), 26f, TextAlignmentOptions.MidlineLeft);
                label.At(24f, 8f, 250f, 60f);
                var bone = UIFactory.Image("Bone", line.transform, UIStyle.Bark, UIFactory.SlotFrame);
                bone.At(290f, 30f, 560f, 16f);
                var level = UIStyle.Words(line.transform, "", 18f, UIStyle.Dim, TextAlignmentOptions.MidlineRight);
                level.At(870f, 8f, 206f, 60f);
                rows[i] = new SkillRow { Line = line, Bone = bone.rectTransform, Level = level };
            }

            var side = UIStyle.Stack(UIStyle.Box("Chosen", stage, 1220f, 170f, 316f, 660f), 16f);
            name = UIStyle.Heading(side, "", 30f);
            name.Size(316f, 42f);
            about = UIStyle.Words(side, "", 19f, UIStyle.Dim);
            about.Size(316f, 90f);
            var track = UIFactory.Image("Track", side, new Color(1f, 1f, 1f, 0.12f));
            track.Size(316f, 10f);
            var done = UIFactory.Image("Fill", track.transform, UIStyle.Chosen);
            fill = done.rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            next = UIStyle.Words(side, "", 17f, UIStyle.Dim);
            next.Size(316f, 30f);
            UIStyle.BarkButton(side, "Look", Loc.Get("menu.look"), () =>
            {
                var player = PlayerContext.Local;
                if (player == null || !player.TryGetComponent<PlayerAppearance>(out var look)) return;
                gameObject.SetActive(false);
                look.OpenCreator(PlayerAppearance.Current ?? new CharacterLook());
            }, 260f);
            Pick(0);
        }

        private void Pick(int index)
        {
            picked = index;
            for (int i = 0; i < rows.Length; i++)
                if (rows[i] != null) rows[i].Line.targetGraphic.color = new Color(1f, 1f, 1f, i == index ? 0.35f : 0.05f);
            name.text = Loc.Get("skill." + AllSkills[index]);
            about.text = Loc.Get("skill.about." + AllSkills[index]);
        }

        private void Update()
        {
            if (ctx == null) ctx = PlayerContext.Local;
            if (ctx == null || ctx.Skills == null || ctx.Skills.Model == null) return;

            var model = ctx.Skills.Model;
            for (int i = 0; i < rows.Length; i++)
            {
                Skill skill = AllSkills[i];
                SkillRow row = rows[i];
                int level = model.Level(skill);
                int maxLevel = model.MaxLevel(skill);
                if (row.LastLevel == level && row.LastMaxLevel == maxLevel) continue;
                row.Level.text = Loc.Format("skills.level", level, maxLevel);
                // one cut in the bone for every level
                foreach (Transform old in row.Bone) Destroy(old.gameObject);
                float step = 530f / Mathf.Max(1, maxLevel);
                for (int n = 0; n < level; n++)
                    UIFactory.Image("Cut", row.Bone, UIStyle.BarkInk).At(18f + n * step, -6f, 6f, 28f);
                row.LastLevel = level;
                row.LastMaxLevel = maxLevel;
            }

            var chosen = AllSkills[picked];
            bool maxed = model.Level(chosen) >= model.MaxLevel(chosen);
            float progress = maxed ? 1f : model.Progress01(chosen);
            fill.anchorMax = new Vector2(progress, 1f);
            next.text = maxed ? Loc.Get("skills.max") : Loc.Format("skills.tonext", Mathf.RoundToInt(progress * 100f));
        }
    }
}
