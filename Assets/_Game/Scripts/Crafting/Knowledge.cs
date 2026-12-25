using System;
using System.Collections.Generic;
using System.Text;

namespace LastEmber.Crafting
{
    /// <summary>All that someone knows as one text, to tell to somebody else: ideas ('r') and learned foods ('i').</summary>
    public static class Knowledge
    {
        /// <summary>One piece of knowledge laid on a swap travels as a thing with this in front of its line.</summary>
        public const string Traded = "know:";
        public static bool Is(Core.StackSave s) => s?.item != null && s.item.StartsWith(Traded, StringComparison.Ordinal);
        public static Core.StackSave Thing(string line) => new Core.StackSave { item = Traded + line, count = 1 };

        /// <summary>The knowledge lines among swapped things.</summary>
        public static string In(IEnumerable<Core.StackSave> things)
        {
            var text = new StringBuilder();
            foreach (var s in things) if (Is(s)) text.Append(s.item, Traded.Length, s.item.Length - Traded.Length).Append('\n');
            return text.ToString();
        }

        public static string Pack(IEnumerable<string> recipes, IEnumerable<string> foods)
        {
            var text = new StringBuilder();
            foreach (var id in recipes) text.Append('r').Append(id).Append('\n');
            foreach (var id in foods) text.Append('i').Append(id).Append('\n');
            return text.ToString();
        }

        /// <summary>Teaches it through the listener's own learning. Returns how much of it was new.</summary>
        public static int Hear(string knowledge, Func<string, bool> learnRecipe, Func<string, bool> learnFood)
        {
            var recipes = new List<string>();
            int learned = 0;
            foreach (var line in (knowledge ?? "").Split('\n'))
            {
                if (line.Length < 2) continue;
                if (line[0] == 'i' && learnFood(line.Substring(1))) learned++;
                else if (line[0] == 'r') recipes.Add(line.Substring(1));
            }
            // An idea needs the ones before it: keep going while something new fits.
            for (bool more = true; more;)
            {
                more = false;
                for (int i = recipes.Count - 1; i >= 0; i--)
                {
                    if (!learnRecipe(recipes[i])) continue;
                    recipes.RemoveAt(i);
                    learned++;
                    more = true;
                }
            }
            return learned;
        }

        /// <summary>The player of this computer hears it.</summary>
        public static int HearMyself(string knowledge)
        {
            var me = Player.PlayerContext.Local;
            if (me == null || !me.TryGetComponent<CraftingSystem>(out var crafting)) return 0;
            return Hear(knowledge, id =>
            {
                if (!crafting.Learn(id)) return false;
                Core.GameEvents.RecipeLearned(id);
                return true;
            }, ItemKnowledge.Learn);
        }

        /// <summary>All the player of this computer knows.</summary>
        public static string Mine()
        {
            var me = Player.PlayerContext.Local;
            return Pack(me != null && me.TryGetComponent<CraftingSystem>(out var crafting) ? crafting.KnownIds : Array.Empty<string>(), ItemKnowledge.Known);
        }
    }
}
