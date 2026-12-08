using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace LastEmber.UI
{
    /// <summary>
    /// Creates a new numeric exercise each time a game event opens a lesson.
    /// A generator family contains several formula patterns and randomized inputs,
    /// so the bank stores subjects and triggers rather than a small fixed question list.
    /// </summary>
    public static class LearnEmberQuestionGenerator
    {
        private const float Pi = 3.14f;

        public static bool IsSupported(string generator)
        {
            switch ((generator ?? "").Trim().ToLowerInvariant())
            {
                case "circles":
                case "cylinders":
                case "containers":
                case "percentages":
                case "statistics":
                case "equations":
                    return true;
                default:
                    return false;
            }
        }

        public static LearnEmberPanel.Question Generate(string generator)
        {
            switch ((generator ?? "").Trim().ToLowerInvariant())
            {
                case "circles": return Circle();
                case "cylinders": return Cylinder();
                case "containers": return Container();
                case "percentages": return Percentage();
                case "statistics": return Statistics();
                case "equations": return Equation();
                default:
                    Debug.LogWarning("Learn Ember: unknown question generator '" + generator + "'.");
                    return Equation();
            }
        }

        private static LearnEmberPanel.Question Circle()
        {
            switch (UnityEngine.Random.Range(0, 4))
            {
                case 0:
                {
                    float r = Half(2, 20);
                    float answer = 2f * Pi * r;
                    return Make(
                        "The fire warms a circular clearing with a radius of " + N(r) +
                        " metres. Use π = 3.14. What is the distance all the way around it?",
                        answer, "m",
                        "The circumference of a circle is 2 × π × radius.",
                        "C = 2 × π × r = 2 × 3.14 × " + N(r) + " = " + N(answer) + " m");
                }
                case 1:
                {
                    float r = Range(2, 12);
                    float answer = Pi * r * r;
                    return Make(
                        "The light from your campfire covers a circle with a radius of " + N(r) +
                        " metres. Use π = 3.14. What is the area inside the light?",
                        answer, "m²",
                        "Area uses the radius twice: A = π × r × r.",
                        "A = π × r² = 3.14 × " + N(r) + "² = 3.14 × " + N(r * r) + " = " + N(answer) + " m²");
                }
                case 2:
                {
                    float d = Range(3, 24);
                    float answer = Pi * d;
                    return Make(
                        "The safe fire ring has a diameter of " + N(d) +
                        " metres. Use π = 3.14. How much rope is needed to go once around the ring?",
                        answer, "m",
                        "Circumference can be found directly from diameter: C = π × d.",
                        "C = π × d = 3.14 × " + N(d) + " = " + N(answer) + " m");
                }
                default:
                {
                    int growth = UnityEngine.Random.Range(2, 4);
                    int answer = growth * growth;
                    return Make(
                        "The radius of the firelight circle becomes " + growth +
                        " times as large. By what factor does the lit area grow?",
                        answer, "times",
                        "Area depends on radius squared. Multiply the radius scale factor by itself.",
                        "Area scales with r², so the area grows by " + growth + " × " + growth + " = " + answer + " times.",
                        0.01f);
                }
            }
        }

        private static LearnEmberPanel.Question Cylinder()
        {
            float r = Half(1, 8);
            float h = Range(12, 80);
            switch (UnityEngine.Random.Range(0, 3))
            {
                case 0:
                {
                    float answer = 2f * Pi * r * h;
                    return Make(
                        "Treat a straight wooden shaft as a cylinder. Its radius is " + N(r) +
                        " cm and its length is " + N(h) +
                        " cm. Use π = 3.14. What is the curved surface area, not including the ends?",
                        answer, "cm²",
                        "Unroll the curved side into a rectangle: its width is the circle's circumference.",
                        "A curved = 2 × π × r × h = 2 × 3.14 × " + N(r) + " × " + N(h) +
                        " = " + N(answer) + " cm²");
                }
                case 1:
                {
                    float answer = 2f * Pi * r * h + 2f * Pi * r * r;
                    return Make(
                        "A smooth stick is modelled as a closed cylinder. Its radius is " + N(r) +
                        " cm and its length is " + N(h) +
                        " cm. Use π = 3.14. What is its total surface area, including both ends?",
                        answer, "cm²",
                        "Add the curved area and the two circular ends: 2πrh + 2πr².",
                        "S = 2πrh + 2πr² = 2×3.14×" + N(r) + "×" + N(h) +
                        " + 2×3.14×" + N(r) + "² = " + N(answer) + " cm²");
                }
                default:
                {
                    float answer = Pi * r * r * h;
                    return Make(
                        "A wooden handle is approximated by a cylinder with radius " + N(r) +
                        " cm and length " + N(h) +
                        " cm. Use π = 3.14. What is its volume?",
                        answer, "cm³",
                        "The volume is the circular base area multiplied by the length.",
                        "V = πr²h = 3.14 × " + N(r) + "² × " + N(h) +
                        " = " + N(answer) + " cm³");
                }
            }
        }

        private static LearnEmberPanel.Question Container()
        {
            float r = Range(2, 10);
            float h = Range(5, 24);
            switch (UnityEngine.Random.Range(0, 4))
            {
                case 0:
                {
                    float answer = Pi * r * r * h;
                    return Make(
                        "A bark container is shaped like a cylinder. Its inside radius is " + r +
                        " cm and its height is " + h +
                        " cm. Use π = 3.14. How much can it hold?",
                        answer, "cm³",
                        "Cylinder volume = area of the circular base × height.",
                        "V = πr²h = 3.14 × " + r + "² × " + h + " = " + N(answer) + " cm³");
                }
                case 1:
                {
                    float answer = Pi * r * r * h / 3f;
                    return Make(
                        "A small cone-shaped stone cup has radius " + r +
                        " cm and height " + h +
                        " cm. Use π = 3.14. What is its volume?",
                        answer, "cm³",
                        "A cone holds one third of a cylinder with the same base and height.",
                        "V = πr²h ÷ 3 = (3.14 × " + r + "² × " + h + ") ÷ 3 = " + N(answer) + " cm³");
                }
                case 2:
                {
                    float slant = h + Range(2, 15);
                    float answer = Pi * r * (r + slant);
                    return Make(
                        "A cone-shaped container has radius " + r +
                        " cm and slant height " + slant +
                        " cm. Use π = 3.14. What is its total surface area, including the base?",
                        answer, "cm²",
                        "Total cone surface area is π × radius × (radius + slant height).",
                        "S = πr(r + l) = 3.14 × " + r + " × (" + r + " + " + slant +
                        ") = " + N(answer) + " cm²");
                }
                default:
                {
                    return Make(
                        "A cone-shaped cup has radius " + r + " cm and height " + h +
                        " cm. A cylinder has the same base radius and height. How many full cups " +
                        "of this cone shape will fill the cylinder?",
                        3f, "pours",
                        "Compare the formulas: a cone has one third of the matching cylinder's volume.",
                        "V cone = (π × " + r + "² × " + h + ") ÷ 3. A matching cylinder is three times that volume, so the answer is 3 pours.",
                        0.01f);
                }
            }
        }

        private static LearnEmberPanel.Question Percentage()
        {
            switch (UnityEngine.Random.Range(0, 3))
            {
                case 0:
                {
                    int total = Range(4, 20) * 10;
                    int percent = Pick(5, 10, 15, 20, 25, 30, 40);
                    float lost = total * percent / 100f;
                    float answer = total - lost;
                    return Make(
                        "The tribe stores " + total + " portions of food. " + percent +
                        "% spoil before winter. How many portions are still good?",
                        answer, "portions",
                        "Find " + percent + "% of the total, then subtract the spoiled amount.",
                        percent + "% of " + total + " = " + N(lost) + ". Then " + total + " − " +
                        N(lost) + " = " + N(answer) + " portions.");
                }
                case 1:
                {
                    int original = Range(4, 20) * 10;
                    int percent = Pick(10, 15, 20, 25, 30, 40);
                    float answer = original * (1f + percent / 100f);
                    return Make(
                        "You have " + original + " dry branches. After another trip, the pile is " +
                        percent + "% larger. How many branches are there now?",
                        answer, "branches",
                        "First find the increase, then add it to the original amount.",
                        percent + "% of " + original + " = " + N(original * percent / 100f) +
                        ". New total = " + original + " + " + N(original * percent / 100f) +
                        " = " + N(answer) + " branches.");
                }
                default:
                {
                    int percent = Pick(5, 10, 15, 20, 25, 30, 40, 50);
                    int total = Range(2, 10) * 20;
                    float part = total * percent / 100f;
                    return Make(
                        "You collect " + total + " animal tracks. " + N(part) +
                        " are from reindeer. What percentage of the tracks are reindeer tracks?",
                        percent, "%",
                        "Divide the part by the total and multiply by 100.",
                        N(part) + " ÷ " + total + " × 100 = " + percent + "%.",
                        0.01f);
                }
            }
        }

        private static LearnEmberPanel.Question Statistics()
        {
            switch (UnityEngine.Random.Range(0, 3))
            {
                case 0:
                {
                    int count = Range(3, 5);
                    int average = Range(4, 18);
                    int[] offsets = count == 3
                        ? new[] { -2, 0, 2 }
                        : count == 4 ? new[] { -3, -1, 1, 3 } : new[] { -3, -1, 0, 1, 3 };
                    var values = new List<int>();
                    foreach (int offset in offsets) values.Add(average + offset);
                    Shuffle(values);
                    return Make(
                        "The camp gathers " + string.Join(", ", values) +
                        " branches on different trips. What is the average number gathered per trip?",
                        average, "branches",
                        "Add all the amounts and divide by the number of trips.",
                        "(" + string.Join(" + ", values) + ") ÷ " + count + " = " + average + " branches per trip.",
                        0.01f);
                }
                case 1:
                {
                    var values = new List<int>();
                    while (values.Count < 5)
                    {
                        int candidate = Range(2, 30);
                        if (!values.Contains(candidate)) values.Add(candidate);
                    }
                    values.Sort();
                    int answer = values[2];
                    return Make(
                        "Five tracks measure " + string.Join(", ", ShuffleCopy(values)) +
                        " cm. What is their median length?",
                        answer, "cm",
                        "Put the five lengths in order. The median is the middle (third) value.",
                        "In order: " + string.Join(", ", values) + ". The middle value is " + answer + " cm.",
                        0.01f);
                }
                default:
                {
                    int percent = Pick(5, 10, 15, 20, 25, 30, 40, 50);
                    int total = Range(2, 10) * 20;
                    float part = total * percent / 100f;
                    return Make(
                        "You find " + total + " animal tracks. " + N(part) +
                        " belong to reindeer. What percentage of all the tracks is that?",
                        percent, "%",
                        "Percentage = (part ÷ total) × 100.",
                        "(" + N(part) + " ÷ " + total + ") × 100 = " + percent + "%.",
                        0.01f);
                }
            }
        }

        private static LearnEmberPanel.Question Equation()
        {
            switch (UnityEngine.Random.Range(0, 3))
            {
                case 0:
                {
                    int per = Range(2, 8);
                    int answer = Range(3, 16);
                    int leftOver = Range(0, per - 1);
                    int total = per * answer + leftOver;
                    return Make(
                        "Each rope needs " + per + " pieces of grass. You collect " + total +
                        " pieces. How many complete ropes can you make?",
                        answer, "ropes",
                        "Divide the amount you collected by the amount needed for one rope. Ignore the remainder.",
                        total + " ÷ " + per + " = " + answer + " complete ropes.",
                        0.01f);
                }
                case 1:
                {
                    int x = Range(2, 12);
                    int a = Range(2, 7);
                    int b = Range(1, 18);
                    int result = a * x + b;
                    return Make(
                        "A bundle has " + b + " spare branches plus " + a +
                        " equal groups. The total is " + result +
                        " branches. How many branches are in each group?",
                        x, "branches",
                        "Write an equation: " + a + "x + " + b + " = " + result +
                        ". Subtract the spare branches first, then divide.",
                        "(" + result + " − " + b + ") ÷ " + a + " = " + x + ".",
                        0.01f);
                }
                default:
                {
                    int start = Range(2, 15);
                    int eachTrip = Range(2, 9);
                    int trips = Range(2, 10);
                    int answer = start + eachTrip * trips;
                    return Make(
                        "A wood pile starts with " + start + " branches. Each gathering trip adds " +
                        eachTrip + " branches. How many branches are there after " + trips + " trips?",
                        answer, "branches",
                        "Keep the starting amount, then add the same number once per trip.",
                        start + " + (" + eachTrip + " × " + trips + ") = " +
                        start + " + " + (eachTrip * trips) + " = " + answer + " branches.",
                        0.01f);
                }
            }
        }

        private static LearnEmberPanel.Question Make(string prompt, float answer, string unit,
            string hint, string explanation, float tolerance = 0.05f)
        {
            return new LearnEmberPanel.Question
            {
                id = Guid.NewGuid().ToString("N"),
                prompt = prompt,
                answer = answer,
                unit = unit,
                tolerance = tolerance,
                hint = hint,
                explanation = explanation
            };
        }

        private static int Range(int min, int max) => UnityEngine.Random.Range(min, max + 1);
        private static int Pick(params int[] values) => values[UnityEngine.Random.Range(0, values.Length)];
        private static float Half(int min, int max) => Range(min, max) * 0.5f;
        private static string N(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        private static void Shuffle<T>(IList<T> values)
        {
            for (int i = values.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                T temp = values[i];
                values[i] = values[j];
                values[j] = temp;
            }
        }

        private static List<T> ShuffleCopy<T>(IList<T> source)
        {
            var values = new List<T>(source);
            Shuffle(values);
            return values;
        }
    }
}
