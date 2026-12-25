using System.Collections.Generic;
using System.Linq;
using LastEmber.Core;
using UnityEngine;

namespace LastEmber.UI
{
    /// <summary>What the loading screen says about the world that is being loaded: read from its save, before the world runs.</summary>
    public static class LoadingInfo
    {
        public enum FireState { None, Burning, AlmostOut, Embers, Out }

        private const string FireRecipe = "campfire";
        private const float FireNear = 60f; // m from the player: a fire farther away is not the one they left
        private const float FireLowMinutes = 60f; // game minutes of wood left
        private const float Low = 35f; // of 100: a need worth a tip
        private const float DuskHours = 1.5f; // around sunrise and sunset the picture has a low sun
        private const int CommonTips = 11; // tip.0 ... in Loc

        /// <summary>The picture for a season and hour, as named in Resources/Loading.</summary>
        public static string Picture(Season season, float hour)
        {
            bool low = Mathf.Abs(hour - GameClock.SunriseHour) < DuskHours || Mathf.Abs(hour - GameClock.SunsetHour) < DuskHours;
            string time = low ? "low" : IsNight(hour) ? "night" : "day";
            return season.ToString().ToLowerInvariant() + "_" + time;
        }

        /// <summary>That picture as a texture the caller destroys, or null. Kept as a jpg: a sixth of the size of a texture.</summary>
        public static Texture2D LoadPicture(Season season, float hour)
        {
            var file = Resources.Load<TextAsset>("Loading/" + Picture(season, hour));
            if (file == null) return null;
            var picture = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
            picture.LoadImage(file.bytes, true);
            return picture;
        }

        private static bool IsNight(float hour) => hour < GameClock.SunriseHour || hour >= GameClock.SunsetHour;

        public static FireState Fire(SaveData data)
        {
            if (data?.player == null) return FireState.None;
            var fire = data.structures.Where(s => s.recipe == FireRecipe && Vector3.Distance(s.position, data.player.position) < FireNear)
                .OrderByDescending(s => s.lit).ThenBy(s => Vector3.Distance(s.position, data.player.position)).FirstOrDefault();
            if (fire == null) return FireState.None;
            if (fire.lit) return fire.fuelMinutes < FireLowMinutes ? FireState.AlmostOut : FireState.Burning;
            return fire.emberMinutesLeft > 0f ? FireState.Embers : FireState.Out;
        }

        /// <summary>The tips that fit how the player is right now, the most urgent first. Empty: nothing special.</summary>
        public static List<string> StateTips(SaveData data)
        {
            var tips = new List<string>();
            var p = data?.player;
            if (p == null) return tips;
            var season = GameClock.SeasonAt(data.totalHours, data.seasonShiftDays);
            var fire = Fire(data);
            void Add(bool when, string key) { if (when) tips.Add("tip.state." + key); }
            Add(p.warmth < Low, "cold");
            Add(p.thirst < Low, "thirsty");
            Add(p.hunger < Low, "hungry");
            Add(p.woundHoursLeft > 0f || p.infectionHoursLeft > 0f, "wounded");
            Add(p.brokenLegHoursLeft > 0f && !p.brokenLegSplinted, "leg");
            Add(fire == FireState.AlmostOut, "fire");
            Add(fire == FireState.Embers, "embers");
            Add(season == Season.Winter && string.IsNullOrEmpty(p.wornBody), "winter");
            Add(p.rest < Low, "tired");
            Add(season == Season.Autumn, "autumn");
            Add(IsNight((float)(data.totalHours % 24.0)), "night");
            return tips;
        }

        public static string Tip(SaveData data, bool isNew)
        {
            if (isNew) return Loc.Get("tip.state.new");
            var tips = StateTips(data);
            return Loc.Get(tips.Count > 0 ? tips[0] : "tip." + Random.Range(0, CommonTips));
        }

        /// <summary>"Day 62 · Winter · The fire is almost out".</summary>
        public static string WhereYouStopped(SaveData data)
        {
            string line = Loc.Format("load.day", (int)(data.totalHours / 24.0) + 1) + "  ·  " +
                          Loc.Get("season." + GameClock.SeasonAt(data.totalHours, data.seasonShiftDays).ToString().ToLowerInvariant());
            var fire = Fire(data);
            return fire == FireState.None ? line : line + "  ·  " + Loc.Get("load.fire." + fire.ToString().ToLowerInvariant());
        }

        /// <summary>One line for each friend who is in the world: the name and what they wear.</summary>
        public static string People(SaveData data)
        {
            if (data?.here == null) return "";
            return string.Join("\n", data.here.Select(h =>
            {
                var clothes = new[] { h.head, h.body }.Where(c => !string.IsNullOrEmpty(c)).Select(c => Loc.Name("item", c, c.Replace('_', ' '))).ToArray();
                return $"<b><noparse>{h.name}</noparse></b>  <alpha=#99>{(clothes.Length > 0 ? string.Join(", ", clothes) : Loc.Get("load.noclothes"))}<alpha=#FF>";
            }));
        }
    }
}
