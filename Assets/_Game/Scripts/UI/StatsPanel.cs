using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>Statistics page of the pause menu: General, Items, Animals.</summary>
    public class StatsPanel : MonoBehaviour
    {
        private readonly List<Button> tabs = new List<Button>();
        private TextMeshProUGUI body;
        private ScrollRect scroll;
        private int tab;

        public static StatsPanel Create(Transform parent, Action onBack)
        {
            var root = UIFactory.Rect("Statistics", parent).Stretch();
            var bg = UIFactory.Image("Bg", root, new Color(0f, 0f, 0f, 0.6f));
            bg.rectTransform.Stretch();
            bg.raycastTarget = true;
            var panel = root.gameObject.AddComponent<StatsPanel>();
            panel.Build(UIFactory.Panel("Frame", root, new Vector2(880f, 860f), Loc.Get("stats.title")), onBack);
            root.gameObject.SetActive(false);
            return panel;
        }

        private void Build(RectTransform frame, Action onBack)
        {
            var bar = UIFactory.Rect("Tabs", frame);
            bar.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(760f, 48f));
            UIFactory.HorizontalList(bar, 12f, TextAnchor.MiddleCenter);
            string[] names = { "stats.general", "stats.items", "stats.animals" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                tabs.Add(UIFactory.Button(names[i], bar, Loc.Get(names[i]), () => Show(index), 200f, 44f, 22f));
            }

            var viewport = UIFactory.Rect("Viewport", frame);
            viewport.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(760f, 580f));
            viewport.gameObject.AddComponent<RectMask2D>();
            // catches the mouse wheel between the lines
            var catcher = viewport.gameObject.AddComponent<Image>();
            catcher.color = Color.clear;

            body = UIFactory.Text("Body", viewport, "", 24f, UIFactory.Ink, TextAlignmentOptions.TopLeft);
            body.textWrappingMode = TextWrappingModes.NoWrap;
            body.lineSpacing = 12f;
            body.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-40f, 0f));
            body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = body.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;

            UIFactory.Button("Back", frame, Loc.Get("menu.back"), () => onBack?.Invoke(), 260f, 52f, 24f)
                .GetComponent<RectTransform>().Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 28f), new Vector2(260f, 52f));
        }

        private void OnEnable()
        {
            if (body != null) Show(0);
        }

        private void Show(int index)
        {
            tab = index;
            for (int i = 0; i < tabs.Count; i++)
                ((Image)tabs[i].targetGraphic).color = i == tab ? new Color(1f, 0.62f, 0.32f, 1f) : Color.white;
            var stats = StatsRecorder.Instance != null ? StatsRecorder.Instance.Stats : new PlayerStats();
            body.text = tab == 0 ? General(stats) : tab == 1 ? Items(stats) : Animals(stats);
            scroll.verticalNormalizedPosition = 1f;
        }

        private static string General(PlayerStats s)
        {
            var text = new StringBuilder();
            void Line(string key, string value) => text.Append(Loc.Get(key)).Append("<pos=65%>").AppendLine(value);
            var time = TimeSpan.FromSeconds(s.secondsPlayed);
            Line("stats.time", Loc.Format("stats.hours", (int)time.TotalHours, time.Minutes));
            Line("stats.days", GameManager.Instance != null ? (GameManager.Instance.DaysSurvived + 1).ToString() : "1");
            Line("stats.longest", s.longestDays.ToString());
            Line("stats.deaths", s.deaths.ToString());
            Line("stats.walked", Distance(s.walked));
            Line("stats.ran", Distance(s.ran));
            Line("stats.sneaked", Distance(s.sneaked));
            Line("stats.swum", Distance(s.swum));
            Line("stats.jumps", s.jumps.ToString());
            Line("stats.meals", s.meals.ToString());
            Line("stats.drinks", s.drinks.ToString());
            Line("stats.sleeps", s.sleeps.ToString());
            Line("stats.fires", s.firesLit.ToString());
            Line("stats.built", s.built.ToString());
            Line("stats.taken", Mathf.RoundToInt(s.damageTaken).ToString());
            Line("stats.dealt", Mathf.RoundToInt(s.damageDealt).ToString());
            return text.ToString();
        }

        private static string Distance(float metres) =>
            metres < 1000f ? Mathf.RoundToInt(metres) + " m" : (metres / 1000f).ToString("0.0") + " km";

        private static string Items(PlayerStats s)
        {
            var ids = Ids(s.collected, s.made);
            if (ids.Count == 0) return Loc.Get("stats.none");
            var db = PlayerContext.Local != null ? PlayerContext.Local.Bag.Database : null;
            string Name(string id)
            {
                if (db == null) return id;
                var item = db.Get(id);
                if (item != null) return item.displayName;
                var recipe = db.recipes.Find(r => r != null && r.id == id);
                return recipe != null ? recipe.displayName : id;
            }
            return Table("stats.item", "stats.collected", "stats.made", ids, Name, s.collected, s.made);
        }

        private static string Animals(PlayerStats s)
        {
            var ids = Ids(s.kills, s.killedBy);
            if (ids.Count == 0) return Loc.Get("stats.none");
            var known = Resources.FindObjectsOfTypeAll<AnimalDefinition>();
            string Name(string id)
            {
                var animal = Array.Find(known, a => a.id == id);
                return animal != null ? animal.displayName : id;
            }
            return Table("stats.animal", "stats.kills", "stats.killedby", ids, Name, s.kills, s.killedBy);
        }

        private static List<string> Ids(List<StatCount> a, List<StatCount> b)
        {
            var ids = new List<string>();
            foreach (var e in a) ids.Add(e.id);
            foreach (var e in b) if (!ids.Contains(e.id)) ids.Add(e.id);
            return ids;
        }

        private static string Table(string first, string second, string third, List<string> ids, Func<string, string> name,
            List<StatCount> a, List<StatCount> b)
        {
            var text = new StringBuilder();
            void Line(string x, string y, string z) => text.Append(x).Append("<pos=55%>").Append(y).Append("<pos=80%>").AppendLine(z);
            Line("<color=#a89f90>" + Loc.Get(first), Loc.Get(second), Loc.Get(third) + "</color>");
            ids.Sort((x, y) => string.Compare(name(x), name(y), StringComparison.Ordinal));
            foreach (var id in ids) Line(name(id), PlayerStats.Count(a, id).ToString(), PlayerStats.Count(b, id).ToString());
            return text.ToString();
        }
    }
}
