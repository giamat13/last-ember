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
            public TextMeshProUGUI Label;
            public TextMeshProUGUI Level;
            public TextMeshProUGUI Progress;
            public Image Fill;
            public int LastLevel = -1;
            public int LastMaxLevel = -1;
            public int LastProgress = -1;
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
            var panel = UIFactory.Panel("SkillsFrame", root, new Vector2(1040f, 760f), Loc.Get("skills.title"));
            UIFactory.Button("Close", panel, Loc.Get("ui.close"),
                () => gameObject.SetActive(false), 116f, 36f, 16f)
                .GetComponent<RectTransform>().Anchor(
                    Vector2.one, Vector2.one, Vector2.one,
                    new Vector2(-24f, -22f), new Vector2(116f, 36f));

            UIFactory.Button("Look", panel, Loc.Get("menu.look"), () =>
                {
                    var player = PlayerContext.Local;
                    if (player == null || !player.TryGetComponent<PlayerAppearance>(out var look)) return;
                    gameObject.SetActive(false);
                    look.OpenCreator(PlayerAppearance.Current ?? new CharacterLook());
                }, 180f, 36f, 16f)
                .GetComponent<RectTransform>().Anchor(
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(24f, -22f), new Vector2(180f, 36f));

            var hint = UIFactory.Text("Hint", panel,
                "WHAT YOU PRACTICE SHAPES WHAT YOU BECOME", 15f, UIFactory.InkDim,
                TextAlignmentOptions.Center);
            hint.fontStyle = FontStyles.SmallCaps;
            hint.characterSpacing = 2.2f;
            hint.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(-100f, 26f));

            var summary = UIFactory.Text("Summary", panel, "8 SKILLS  ·  PRACTICE TO IMPROVE",
                14f, new Color(1f, 0.68f, 0.39f, 0.9f), TextAlignmentOptions.Center);
            summary.fontStyle = FontStyles.SmallCaps;
            summary.characterSpacing = 2f;
            summary.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -111f), new Vector2(-100f, 24f));

            const float cardWidth = 470f;
            const float cardHeight = 116f;
            const float leftX = 40f;
            const float rightX = 530f;
            const float firstY = -150f;
            const float rowStep = 140f;

            for (int i = 0; i < rows.Length; i++)
            {
                int column = i % 2;
                int row = i / 2;
                float x = column == 0 ? leftX : rightX;
                float y = firstY - row * rowStep;
                Color accent = Accents[i % Accents.Length];

                var card = UIFactory.Image("SkillCard" + i, panel,
                    new Color(0.12f, 0.105f, 0.09f, 0.94f), UIFactory.SlotFrame);
                card.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(0f, 1f), new Vector2(x, y), new Vector2(cardWidth, cardHeight));

                var marker = UIFactory.Image("Accent" + i, card.rectTransform, accent, UIFactory.White);
                marker.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(0f, 1f),
                    new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(4f, -30f));

                var label = UIFactory.Text("SkillName" + i, card.rectTransform,
                    "", 25f, UIFactory.Ink, TextAlignmentOptions.Left);
                label.fontStyle = FontStyles.SmallCaps;
                label.characterSpacing = 1.5f;
                label.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0.65f, 1f),
                    new Vector2(0f, 1f), new Vector2(28f, -17f), new Vector2(0f, 34f));

                var level = UIFactory.Text("SkillLevel" + i, card.rectTransform,
                    "", 19f, accent, TextAlignmentOptions.Right);
                level.fontStyle = FontStyles.Bold;
                level.rectTransform.Anchor(new Vector2(0.65f, 1f), new Vector2(1f, 1f),
                    new Vector2(1f, 1f), new Vector2(-22f, -18f), new Vector2(0f, 30f));

                var track = UIFactory.Image("Track" + i, card.rectTransform,
                    new Color(1f, 1f, 1f, 0.11f), UIFactory.SlotFrame);
                track.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(0.5f, 1f), new Vector2(0f, -68f), new Vector2(-54f, 9f));

                var fill = UIFactory.Image("Progress" + i, track.rectTransform, accent);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Left;
                fill.rectTransform.Stretch();

                var progress = UIFactory.Text("ProgressText" + i, card.rectTransform,
                    "", 13f, UIFactory.InkDim, TextAlignmentOptions.Right);
                progress.fontStyle = FontStyles.SmallCaps;
                progress.characterSpacing = 1.2f;
                progress.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f),
                    new Vector2(1f, 0f), new Vector2(-22f, 12f), new Vector2(-54f, 22f));

                rows[i] = new SkillRow
                {
                    Label = label,
                    Level = level,
                    Progress = progress,
                    Fill = fill
                };
            }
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
                int percent = Mathf.RoundToInt(model.Progress01(skill) * 100f);

                if (row.LastLevel != level || row.LastMaxLevel != maxLevel)
                {
                    row.Label.text = Loc.Get("skill." + skill);
                    row.Level.text = Loc.Format("skills.level", level, maxLevel);
                    row.LastLevel = level;
                    row.LastMaxLevel = maxLevel;
                }

                if (row.LastProgress != percent)
                {
                    bool maxed = level >= maxLevel;
                    row.Fill.fillAmount = maxed ? 1f : percent / 100f;
                    row.Progress.text = maxed ? "MAX LEVEL" : percent + "% TO NEXT LEVEL";
                    row.Progress.color = maxed ? new Color(1f, 0.72f, 0.4f, 1f) : UIFactory.InkDim;
                    row.LastProgress = percent;
                }
            }
        }
    }
}
