using System;
using System.Collections.Generic;
using System.Globalization;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.Survival;
using UnityEngine;
using Random = UnityEngine.Random;

namespace LastEmber.UI
{
    /// <summary>Questions whose numbers are the game's real ones: item data, survival rates and the player's state.</summary>
    public static class LearnEmberGameQuestions
    {
        public const int PerTopic = 7;
        private const float Pi = LearnEmberQuestionGenerator.Pi;
        private const float ShaftRadiusCm = 1.5f;

        public struct World
        {
            public ItemDatabase items;
            public SurvivalSettings survival;
            public float health, hunger, thirst, bagKg, bagMaxKg;
            public int day;

            public static bool TryRead(out World world)
            {
                world = default;
                var player = PlayerContext.Local;
                if (player == null || player.Bag == null || player.Vitals == null || player.Bag.Database == null) return false;
                var model = player.Vitals.Model;
                world = new World
                {
                    items = player.Bag.Database, survival = player.Vitals.Settings,
                    health = model.Health, hunger = model.Hunger, thirst = model.Thirst,
                    bagKg = player.Bag.Inventory.TotalWeight, bagMaxKg = player.Bag.Inventory.MaxWeightKg,
                    day = GameClock.Day
                };
                return true;
            }
        }

        public static LearnEmberPanel.Question Generate(string generator, int variant, World w)
        {
            // Only plain items: asking about a mushroom could give away what the player has not learned yet.
            var food = Pick(w, i => i.hungerRestore >= 4f && i.poisonChance <= 0f && string.IsNullOrEmpty(i.unknownName));
            var thing = Pick(w, i => i.weightKg >= 0.05f && i.maxStack > 1 && string.IsNullOrEmpty(i.unknownName));
            var fuel = Pick(w, i => i.fuelMinutes > 0f);
            var tool = Pick(w, i => i.reach > 0f && i.maxStack == 1 && i.damage > 0f);
            var food2 = Pick(w, i => i != food && i.hungerRestore >= 4f && i.poisonChance <= 0f && string.IsNullOrEmpty(i.unknownName));
            switch ((generator ?? "").Trim().ToLowerInvariant())
            {
                case "circles": return Circle(variant, tool);
                case "cylinders": return Shaft(variant, tool);
                case "containers": return Stacks(variant, thing, Random.Range(2, 7), w);
                case "percentages": return Percent(variant, w, thing, food);
                case "statistics": return Stats(variant, food, food2, thing, fuel);
                default: return Equations(variant, w, food, fuel);
            }
        }

        private static LearnEmberPanel.Question Circle(int v, ItemDefinition tool)
        {
            float r = tool.reach;
            string you = "Your " + tool.displayName + " reaches " + N(r) + " m. Use π = 3.14. ";
            switch (v)
            {
                case 0: return Q(you + "What area around you can you strike?", Pi * r * r, "m²", "A = π × r²", "3.14 × " + N(r) + "²");
                case 1: return Q(you + "How long is the edge of the circle you can strike?", 2 * Pi * r, "m", "C = 2 × π × r", "2 × 3.14 × " + N(r));
                case 2: return Q(you + "What is the diameter of the circle you can strike?", 2 * r, "m", "Diameter is twice the radius.", "2 × " + N(r));
                case 3: return Q(you + "What area is in front of you (half the circle)?", Pi * r * r / 2, "m²", "Half of π × r²", "3.14 × " + N(r) + "² ÷ 2");
                case 4: return Q(you + "How far is it to walk half way around that circle?", Pi * r, "m", "Half of 2 × π × r", "3.14 × " + N(r));
                case 5: return Q(you + "What area is one quarter of that circle?", Pi * r * r / 4, "m²", "A quarter of π × r²", "3.14 × " + N(r) + "² ÷ 4");
                default: return Q(you + "You and a friend stand apart, each with one. What area can you cover together without overlap?", 2 * Pi * r * r, "m²", "Two equal circles.", "2 × 3.14 × " + N(r) + "²");
            }
        }

        private static LearnEmberPanel.Question Shaft(int v, ItemDefinition tool)
        {
            float h = tool.reach * 100f, r = ShaftRadiusCm;
            string you = "Your " + tool.displayName + " reaches " + N(h) + " cm. Treat it as a cylinder that long with radius " + N(r) + " cm. Use π = 3.14. ";
            switch (v)
            {
                case 0: return Q(you + "What is its curved surface area?", 2 * Pi * r * h, "cm²", "2 × π × r × h", "2 × 3.14 × " + N(r) + " × " + N(h));
                case 1: return Q(you + "What is its volume?", Pi * r * r * h, "cm³", "π × r² × h", "3.14 × " + N(r) + "² × " + N(h));
                case 2: return Q(you + "What is the area of one end?", Pi * r * r, "cm²", "π × r²", "3.14 × " + N(r) + "²");
                case 3: return Q(you + "How far is it once around the shaft?", 2 * Pi * r, "cm", "2 × π × r", "2 × 3.14 × " + N(r));
                case 4: return Q(you + "What is the volume of half of it?", Pi * r * r * h / 2, "cm³", "Half of π × r² × h", "3.14 × " + N(r) + "² × " + N(h / 2));
                case 5: return Q(you + "What is its total surface, both ends included?", 2 * Pi * r * (h + r), "cm²", "2πrh + 2πr²", "2 × 3.14 × " + N(r) + " × (" + N(h) + " + " + N(r) + ")");
                default: return Q(you + "A grip covers a quarter of its length. What curved area is that?", 2 * Pi * r * h / 4, "cm²", "A quarter of the curved area.", "2 × 3.14 × " + N(r) + " × " + N(h / 4));
            }
        }

        private static LearnEmberPanel.Question Stacks(int v, ItemDefinition item, int n, World w)
        {
            int stack = item.maxStack;
            float kg = item.weightKg;
            string name = item.displayName;
            string about = name + ": up to " + stack + " in one slot, " + N(kg) + " kg each. ";
            switch (v)
            {
                case 0: return Q(about + "How many fit in " + n + " slots?", stack * n, "items", "Per slot × slots.", stack + " × " + n);
                case 1: return Q(about + "How much does one full slot weigh?", stack * kg, "kg", "Count × weight.", stack + " × " + N(kg));
                case 2: return Q(about + "How much do " + n + " full slots weigh?", stack * n * kg, "kg", "Count all the items first.", stack + " × " + n + " × " + N(kg));
                case 3: return Q(about + "How many slots do " + (stack * n) + " of them fill?", n, "slots", "Divide by the stack size.", (stack * n) + " ÷ " + stack);
                case 4: return Q(about + "You have " + n + " full slots and use " + stack + ". How many are left?", stack * (n - 1), "items", "Take one slot away.", stack + " × " + (n - 1));
                case 5: return Q(about + "How much do " + (n * 3) + " of them weigh?", n * 3 * kg, "kg", "Count × weight.", (n * 3) + " × " + N(kg));
                default:
                    int max = Mathf.Max(1, Mathf.RoundToInt(w.bagMaxKg));
                    return Q("You can carry " + max + " kg. " + name + " weighs " + N(kg) + " kg. How many whole ones can you carry?",
                        Mathf.Floor(max / kg + 0.001f), "items", "Divide and round down.", max + " ÷ " + N(kg) + ", rounded down");
            }
        }

        private static LearnEmberPanel.Question Percent(int v, World w, ItemDefinition item, ItemDefinition food)
        {
            int health = Mathf.RoundToInt(w.health), hunger = Mathf.RoundToInt(w.hunger), thirst = Mathf.RoundToInt(w.thirst);
            int p = Random.Range(1, 5) * 10;
            switch (v)
            {
                case 0: return Q("Your health is " + health + " out of 100. What percentage is missing?", 100 - health, "%", "100 − what you have.", "100 − " + health);
                case 1: return Q("Your hunger bar is " + hunger + " of 100. " + food.displayName + " adds " + N(food.hungerRestore) + ". What percentage is that of your current " + Math.Max(1, hunger) + "?",
                    food.hungerRestore / Math.Max(1, hunger) * 100f, "%", "Part ÷ current × 100.", N(food.hungerRestore) + " ÷ " + Math.Max(1, hunger) + " × 100");
                case 2: return Q("Your thirst bar is " + thirst + ". It falls by " + p + "% of that. What is it now?", thirst * (100 - p) / 100f, "", "Keep the rest.", thirst + " × " + (100 - p) + " ÷ 100");
                case 3:
                    float max = Mathf.Max(1f, w.bagMaxKg);
                    return Q("Your load is " + N(w.bagKg) + " kg of " + N(max) + " kg. What percentage is used?", Round2(w.bagKg) / Round2(max) * 100f, "%", "Load ÷ maximum × 100.", N(w.bagKg) + " ÷ " + N(max) + " × 100");
                case 4: return Q(food.displayName + " restores " + N(food.hungerRestore) + " hunger out of 100. How many percent do " + 3 + " of them restore (no limit)?", 3 * food.hungerRestore, "%", "Three times one.", "3 × " + N(food.hungerRestore));
                case 5: return Q(item.displayName + " weighs " + N(item.weightKg) + " kg. What is " + p + "% of that, in grams?", item.weightKg * 10f * p, "g", "Change to grams first.", N(item.weightKg * 1000f) + " × " + p + " ÷ 100");
                default: return Q("Your health is " + health + ". A wound takes " + p + "% of it. What is left?", health * (100 - p) / 100f, "", "Keep the rest.", health + " × " + (100 - p) + " ÷ 100");
            }
        }

        private static LearnEmberPanel.Question Stats(int v, ItemDefinition a, ItemDefinition b, ItemDefinition item, ItemDefinition fuel)
        {
            float x = a.hungerRestore, y = b.hungerRestore;
            string two = a.displayName + " restores " + N(x) + " hunger, " + b.displayName + " restores " + N(y) + ". ";
            int n = Random.Range(2, 6);
            switch (v)
            {
                case 0: return Q(two + "What is the average?", (x + y) / 2, "", "Add, divide by 2.", "(" + N(x) + " + " + N(y) + ") ÷ 2");
                case 1: return Q(two + "What is the range?", Mathf.Abs(x - y), "", "Bigger minus smaller.", "difference of " + N(x) + " and " + N(y));
                case 2: return Q(two + "You eat " + n + " of the first and 1 of the second. What is the average per item?", (n * x + y) / (n + 1), "", "Total ÷ number of items.", "(" + n + " × " + N(x) + " + " + N(y) + ") ÷ " + (n + 1));
                case 3: return Q(two + "What is the total of " + n + " of each?", n * (x + y), "", "Add, then multiply.", n + " × (" + N(x) + " + " + N(y) + ")");
                case 4: return Q(fuel.displayName + " burns " + N(fuel.fuelMinutes) + " minutes. What is the average burn time per piece in a pile of " + n + " of them?", fuel.fuelMinutes, "minutes", "They are all the same.", "every piece is " + N(fuel.fuelMinutes));
                case 5: return Q("A load has one " + item.displayName + " (" + N(item.weightKg) + " kg) and one " + a.displayName + " (" + N(a.weightKg) + " kg). What is the average weight?",
                    (item.weightKg + a.weightKg) / 2, "kg", "Add, divide by 2.", "(" + N(item.weightKg) + " + " + N(a.weightKg) + ") ÷ 2");
                default: return Q(two + "By how much is their average above the smaller one?", Mathf.Abs(x - y) / 2, "", "Half of the difference.", "half the difference of " + N(x) + " and " + N(y));
            }
        }

        private static LearnEmberPanel.Question Equations(int v, World w, ItemDefinition food, ItemDefinition fuel)
        {
            float burn = fuel.fuelMinutes, eat = food.hungerRestore;
            float hungerRate = Mathf.Max(0.1f, w.survival.hungerDrainPerHour), thirstRate = Mathf.Max(0.1f, w.survival.thirstDrainPerHour);
            int n = Random.Range(3, 10);
            switch (v)
            {
                case 0: return Q(fuel.displayName + " burns " + N(burn) + " minutes. How long do " + n + " burn, one after another?", n * burn, "minutes", "Number × time.", n + " × " + N(burn));
                case 1: return Q(fuel.displayName + " burns " + N(burn) + " minutes. How many do you need for " + N(n * burn) + " minutes?", n, "pieces", "Time ÷ time per piece.", N(n * burn) + " ÷ " + N(burn));
                case 2: return Q("Hunger falls " + N(hungerRate) + " per hour. How much is lost in " + n + " hours?", n * hungerRate, "", "Rate × hours.", n + " × " + N(hungerRate));
                case 3: return Q("Thirst falls " + N(thirstRate) + " per hour. How many hours until " + N(n * thirstRate) + " is gone?", n, "hours", "Amount ÷ rate.", N(n * thirstRate) + " ÷ " + N(thirstRate));
                case 4: return Q(food.displayName + " restores " + N(eat) + " hunger. Hunger falls " + N(hungerRate) + " per hour. How many hours does one cover?", eat / hungerRate, "hours", "Restored ÷ rate.", N(eat) + " ÷ " + N(hungerRate));
                case 5: return Q("It is day " + w.day + ". A season lasts " + GameClock.DaysPerSeason + " days. How many days are in " + n + " seasons after today, counted from day 0?", w.day + n * GameClock.DaysPerSeason, "(day number)", "Today + seasons × days.", w.day + " + " + n + " × " + GameClock.DaysPerSeason);
                default: return Q(food.displayName + " restores " + N(eat) + " hunger. How many must you eat to restore at least " + N(n * eat) + "?", n, "items", "Goal ÷ one portion.", N(n * eat) + " ÷ " + N(eat));
            }
        }

        private static ItemDefinition Pick(World w, Predicate<ItemDefinition> fits)
        {
            var matches = new List<ItemDefinition>(w.items.items);
            matches.RemoveAll(i => i == null || !fits(i));
            return matches[Random.Range(0, matches.Count)];
        }

        private static LearnEmberPanel.Question Q(string prompt, float answer, string unit, string hint, string working) =>
            new LearnEmberPanel.Question
            {
                id = Guid.NewGuid().ToString("N"), prompt = prompt, answer = answer, unit = unit, hint = hint,
                explanation = working + " = " + N(answer)
            };

        private static float Round2(float value) => Mathf.Round(value * 100f) / 100f;
        private static string N(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
