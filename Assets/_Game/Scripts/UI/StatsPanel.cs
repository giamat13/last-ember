using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>Statistics page of the pause menu: this world, all worlds, items, animals.</summary>
    public class StatsPanel : MonoBehaviour
    {
        private RectTransform stage, page;
        private Action paint;
        private TextMeshProUGUI sub;
        private int tab;

        public static StatsPanel Create(Transform parent, Action onBack)
        {
            var root = UIFactory.Rect("Statistics", parent).Stretch();
            UIStyle.ShadeFull(root);
            var panel = root.gameObject.AddComponent<StatsPanel>();
            panel.Build(UIStyle.Stage(root), onBack);
            root.gameObject.SetActive(false);
            return panel;
        }

        private void Build(RectTransform s, Action onBack)
        {
            stage = s;
            UIStyle.Head(stage, Loc.Get("stats.story"));
            sub = UIStyle.Words(stage, "", 19f, UIStyle.Dim).At(64f, 100f, 1100f, 30f);
            UIStyle.Plain(stage, "Back", Loc.Get("menu.back"), () => onBack?.Invoke(), 140f).At(1396f, 48f, 140f, 44f);
            var tabs = UIStyle.Box("Tabs", stage, 64f, 150f, 1000f, 44f);
            UIFactory.HorizontalList(tabs, 12f * UIStyle.K, TextAnchor.MiddleLeft);
            string[] names = { "stats.world", "stats.allworlds", "stats.items", "stats.animals" };
            paint = UIStyle.Choice(tabs, "Tab", names.Select(n => Loc.Get(n)).ToArray(), () => tab, Show, 200f);
        }

        private void OnEnable()
        {
            if (stage == null) return;
            Show(0);
            paint();
        }

        private void Show(int index)
        {
            tab = index;
            if (page != null) Destroy(page.gameObject);
            page = UIStyle.Box("Page", stage, 0f, 0f, 1600f, 900f);
            var game = GameManager.Instance;
            int days = game != null ? game.DaysSurvived + 1 : 1;
            sub.text = Loc.Format("stats.alive", days);
            var stats = StatsRecorder.Instance != null ? StatsRecorder.Instance.Stats : new PlayerStats();
            if (tab == 0) General(stats, "stats.days", days);
            else if (tab == 1) { var all = AllWorlds(stats, out int total); General(all, "stats.dayssurvived", total + days); }
            else if (tab == 2) Items(stats);
            else Animals(stats);
        }

        /// <summary>The live numbers of this world plus those written in every other saved world.</summary>
        private static PlayerStats AllWorlds(PlayerStats live, out int otherDays)
        {
            otherDays = 0;
            var all = new PlayerStats();
            all.Merge(live);
            foreach (var world in WorldLibrary.GetWorlds())
            {
                if (world.id == WorldLibrary.ActiveId) continue;
                if (WorldLibrary.ReadText(world.id, out var text) != SaveResult.Ok || SaveStore.Parse(text, out var data) != SaveResult.Ok) continue;
                if (data.player?.stats != null) all.Merge(data.player.stats);
                otherDays += (int)(data.totalHours / 24.0) + 1;
            }
            return all;
        }

        private void General(PlayerStats s, string daysKey, int days)
        {
            var time = TimeSpan.FromSeconds(s.secondsPlayed);
            string N(float v) => Mathf.RoundToInt(v).ToString("N0");
            Column(0, "stats.group.alive",
                ("stats.time", Loc.Format("stats.hours", (int)time.TotalHours, time.Minutes)),
                (daysKey, days.ToString("N0")),
                ("stats.longest", s.longestDays.ToString()),
                ("stats.deaths", s.deaths.ToString()),
                ("stats.taken", N(s.damageTaken)),
                ("stats.nofire", s.nightsWithoutFire.ToString()),
                ("stats.coldest", s.coldest >= PlayerStats.NoCold ? "-" : N(s.coldest) + "°"),
                ("stats.illnesses", s.illnesses.ToString()));
            Column(1, "stats.group.move",
                ("stats.walked", Distance(s.walked)),
                ("stats.ran", Distance(s.ran)),
                ("stats.sneaked", Distance(s.sneaked)),
                ("stats.swum", Distance(s.swum)),
                ("stats.jumps", s.jumps.ToString("N0")),
                ("stats.farthest", Distance(s.farthest)),
                ("stats.sleeps", s.sleeps.ToString()),
                ("stats.highest", Distance(s.highest)));
            Column(2, "stats.group.camp",
                ("stats.fires", s.firesLit.ToString("N0")),
                ("stats.built", s.built.ToString("N0")),
                ("stats.things", s.made.Sum(e => e.count).ToString("N0")),
                ("stats.meals", s.meals.ToString("N0")),
                ("stats.drinks", s.drinks.ToString("N0")),
                ("stats.teas", s.teas.ToString("N0")),
                ("stats.joined", s.joined.ToString()),
                ("stats.swaps", s.swaps.ToString()));
        }

        private void Column(int i, string title, params (string key, string value)[] lines)
        {
            float x = 64f + i * 508f;
            UIStyle.Heading(page, Loc.Get(title)).At(x, 220f, 452f, 36f);
            for (int n = 0; n < lines.Length; n++)
            {
                float y = 270f + n * 62f;
                UIStyle.Words(page, Loc.Get(lines[n].key), 20f, UIStyle.Ink, TextAlignmentOptions.MidlineLeft).At(x, y, 452f, 56f);
                UIStyle.Words(page, lines[n].value, 22f, UIStyle.Ink, TextAlignmentOptions.MidlineRight).At(x, y, 452f, 56f).fontStyle = FontStyles.Bold;
                UIFactory.Image("Rule", page, Rule).At(x, y + 57f, 452f, 2f);
            }
        }

        private static readonly Color Rule = new Color(0.79f, 0.66f, 0.47f, 0.2f);

        private static string Distance(float metres) =>
            metres < 1000f ? Mathf.RoundToInt(metres) + " m" : (metres / 1000f).ToString("0.0") + " km";

        private void Items(PlayerStats s)
        {
            var db = PlayerContext.Local != null ? PlayerContext.Local.Bag.Database : null;
            string Name(string id)
            {
                if (db == null) return id;
                var item = db.Get(id);
                if (item != null) return item.Title;
                var recipe = db.recipes.Find(r => r != null && r.id == id);
                return recipe != null ? recipe.Title : id;
            }
            Table("stats.item", "stats.collected", "stats.made", Name, s.collected, s.made);
        }

        private void Animals(PlayerStats s)
        {
            var known = Resources.FindObjectsOfTypeAll<AnimalDefinition>();
            string Name(string id)
            {
                var animal = Array.Find(known, a => a.id == id);
                return animal != null ? animal.Title : id;
            }
            Table("stats.animal", "stats.kills", "stats.killedby", Name, s.kills, s.killedBy);
        }

        private void Table(string first, string second, string third, Func<string, string> name, List<StatCount> a, List<StatCount> b)
        {
            var ids = a.Concat(b).Select(e => e.id).Distinct().OrderBy(name, StringComparer.Ordinal).ToList();
            if (ids.Count == 0)
            {
                UIStyle.Words(page, Loc.Get("stats.none"), 22f, UIStyle.Dim).At(64f, 230f, 800f, 40f);
                return;
            }
            void Row(RectTransform row, string x, string y, string z, Color color)
            {
                UIStyle.Words(row, x, 20f, color, TextAlignmentOptions.MidlineLeft).At(0f, 0f, 560f, 44f);
                UIStyle.Words(row, y, 20f, color, TextAlignmentOptions.MidlineRight).At(560f, 0f, 200f, 44f);
                UIStyle.Words(row, z, 20f, color, TextAlignmentOptions.MidlineRight).At(760f, 0f, 200f, 44f);
                UIFactory.Image("Rule", row, Rule).At(0f, 44f, 960f, 2f);
            }
            Row(UIStyle.Box("Head", page, 64f, 214f, 960f, 46f), Loc.Get(first), Loc.Get(second), Loc.Get(third), UIStyle.Dim);
            var list = UIStyle.Scroll(page, 64f, 264f, 960f, 590f, 4f);
            foreach (var id in ids)
                Row(UIFactory.Rect("Row", list).Size(960f, 46f), name(id),
                    PlayerStats.Count(a, id).ToString(), PlayerStats.Count(b, id).ToString(), UIStyle.Ink);
        }
    }
}
