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
        internal const float Pi = 3.14f;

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
                case "literature":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>How many different question patterns a topic has.</summary>
        public static int VariantCount(string generator)
        {
            switch ((generator ?? "").Trim().ToLowerInvariant())
            {
                case "circles": return 14;
                case "cylinders": return 12;
                case "containers": return 13;
                case "percentages": return 14;
                case "statistics": return 13;
                case "equations": return 15;
                case "literature": return 14;
                default: return 0;
            }
        }

        public static LearnEmberPanel.Question Generate(string generator, int variant)
        {
            switch ((generator ?? "").Trim().ToLowerInvariant())
            {
                case "circles": return Circle(variant);
                case "cylinders": return Cylinder(variant);
                case "containers": return Container(variant);
                case "percentages": return Percentage(variant);
                case "statistics": return Statistics(variant);
                case "equations": return Equation(variant);
                case "literature": return Literature(variant);
                default:
                    Debug.LogWarning("Learn Ember: unknown question generator '" + generator + "'.");
                    return Equation(variant);
            }
        }

        private static LearnEmberPanel.Question Circle(int variant)
        {
            switch (variant)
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
                case 3:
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
                case 4:
                {
                    int d = Range(4, 20);
                    return Make("A round hut floor has a diameter of " + d + " m. Use π = 3.14. What is its area?",
                        Pi * d * d / 4f, "m²",
                        "Halve the diameter to get the radius first.",
                        "r = " + N(d / 2f) + ", A = 3.14 × " + N(d / 2f) + "² = " + N(Pi * d * d / 4f));
                }
                case 5:
                {
                    int r = Range(2, 15);
                    return Make("A ring of stones is " + N(Pi * 2 * r) + " m around. Use π = 3.14. What is its radius?",
                        r, "m",
                        "Undo C = 2 × π × r: divide by 2 × 3.14.",
                        N(Pi * 2 * r) + " ÷ 6.28 = " + r);
                }
                case 6:
                {
                    int d = Range(3, 25);
                    return Make("A ring of stones is " + N(Pi * d) + " m around. Use π = 3.14. What is its diameter?",
                        d, "m",
                        "C = π × d, so divide by π.",
                        N(Pi * d) + " ÷ 3.14 = " + d);
                }
                case 7:
                {
                    int r = Range(2, 14);
                    return Make("A half-circle windbreak has a radius of " + r + " m. Use π = 3.14. How long is the curved wall?",
                        Pi * r, "m",
                        "Half of 2 × π × r.",
                        "3.14 × " + r + " = " + N(Pi * r));
                }
                case 8:
                {
                    int r = Range(2, 12);
                    return Make("A half-circle sleeping area has a radius of " + r + " m. Use π = 3.14. What is its area?",
                        Pi * r * r / 2f, "m²",
                        "Find the whole circle, then halve it.",
                        "3.14 × " + r + "² ÷ 2 = " + N(Pi * r * r / 2f));
                }
                case 9:
                {
                    int r = Range(2, 12);
                    return Make("A quarter-circle corner of the cave floor has radius " + r + " m. Use π = 3.14. What is its area?",
                        Pi * r * r / 4f, "m²",
                        "A quarter of π × r².",
                        "3.14 × " + r + "² ÷ 4 = " + N(Pi * r * r / 4f));
                }
                case 10:
                {
                    int r = Range(1, 4); int big = r + Range(1, 5);
                    return Make("A fire pit of radius " + r + " m sits inside a cleared circle of radius " + big + " m. Use π = 3.14. What area is cleared around the pit?",
                        Pi * (big * big - r * r), "m²",
                        "Big circle area minus small circle area.",
                        "3.14 × (" + big + "² − " + r + "²) = " + N(Pi * (big * big - r * r)));
                }
                case 11:
                {
                    int r = Range(5, 20); int turns = Range(2, 9);
                    return Make("A rolling log has a radius of " + r + " cm. Use π = 3.14. How far does it travel in " + turns + " full turns?",
                        2f * Pi * r * turns, "cm",
                        "One turn moves one circumference.",
                        "2 × 3.14 × " + r + " × " + turns + " = " + N(2f * Pi * r * turns));
                }
                case 12:
                {
                    int r = Range(3, 15); int laps = Range(2, 5);
                    return Make("You walk around a round clearing of radius " + r + " m " + laps + " times. Use π = 3.14. How far did you walk?",
                        2f * Pi * r * laps, "m",
                        "Circumference × number of laps.",
                        "2 × 3.14 × " + r + " × " + laps + " = " + N(2f * Pi * r * laps));
                }
                default:
                {
                    int side = Range(10, 40);
                    return Make("A square hide of side " + side + " cm has the largest possible circle cut from it. Use π = 3.14. What area of hide is left over?",
                        side * side - Pi * side * side / 4f, "cm²",
                        "Square area minus a circle whose diameter is the side.",
                        side + "² − 3.14 × " + N(side / 2f) + "² = " + N(side * side - Pi * side * side / 4f));
                }
            }
        }

        private static LearnEmberPanel.Question Cylinder(int variant)
        {
            float r = Half(1, 8);
            float h = Range(12, 80);
            switch (variant)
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
                case 2:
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
                case 3:
                {
                    int d = Range(4, 12);
                    return Make("A log has a diameter of " + d + " cm and length " + h + " cm. Use π = 3.14. What is its volume?",
                        Pi * d * d / 4f * h, "cm³",
                        "Radius is half the diameter.",
                        "3.14 × " + N(d / 2f) + "² × " + N(h) + " = " + N(Pi * d * d / 4f * h));
                }
                case 4:
                {
                    
                    return Make("Use π = 3.14. What is the area of one end of a round shaft with radius " + N(r) + " cm?",
                        Pi * r * r, "cm²",
                        "The end is a circle.",
                        "3.14 × " + N(r) + "² = " + N(Pi * r * r));
                }
                case 5:
                {
                    
                    return Make("A shaft has radius " + N(r) + " cm and volume " + N(Pi * r * r * h) + " cm³. Use π = 3.14. How long is it?",
                        h, "cm",
                        "Divide the volume by the area of the end.",
                        N(Pi * r * r * h) + " ÷ (3.14 × " + N(r) + "²) = " + N(h));
                }
                case 6:
                {
                    
                    return Make("A leather grip wraps once around a handle of radius " + N(r) + " cm and covers " + N(h) + " cm of its length. Use π = 3.14. How much leather area is needed?",
                        2f * Pi * r * h, "cm²",
                        "The grip is the curved side of a cylinder.",
                        "2 × 3.14 × " + N(r) + " × " + N(h) + " = " + N(2f * Pi * r * h));
                }
                case 7:
                {
                    int count = Range(3, 12); int each = Range(2, 30) * 10;
                    return Make("You bundle " + count + " identical sticks, each with volume " + each + " cm³. What is the total volume?",
                        count * each, "cm³",
                        "Same volume, repeated.",
                        count + " × " + each + " = " + count * each);
                }
                case 8:
                {
                    
                    return Make("The radius of a shaft is doubled and the length stays the same. By what factor does its volume grow?",
                        4f, "times",
                        "The radius is squared in πr²h.",
                        "2² = 4", 0.01f);
                }
                case 9:
                {
                    int k = Range(2, 6);
                    return Make("A shaft is made " + k + " times as long with the same radius. By what factor does its curved surface grow?",
                        k, "times",
                        "Length appears only once in 2πrh.",
                        "The area grows by " + k, 0.01f);
                }
                case 10:
                {
                    
                    return Make("A hollow reed is a tube of radius " + N(r) + " cm and length " + N(h) + " cm, open at one end only. Use π = 3.14. What is its outside area?",
                        2f * Pi * r * h + Pi * r * r, "cm²",
                        "Curved side plus ONE circle.",
                        "2×3.14×" + N(r) + "×" + N(h) + " + 3.14×" + N(r) + "² = " + N(2f * Pi * r * h + Pi * r * r));
                }
                default:
                {
                    int parts = Range(2, 5);
                    return Make("A spear shaft of volume " + N(Pi * r * r * h) + " cm³ is cut into " + parts + " equal pieces. What is the volume of one piece?",
                        Pi * r * r * h / parts, "cm³",
                        "Share the volume equally.",
                        N(Pi * r * r * h) + " ÷ " + parts + " = " + N(Pi * r * r * h / parts));
                }
            }
        }

        private static LearnEmberPanel.Question Container(int variant)
        {
            float r = Range(2, 10);
            float h = Range(5, 24);
            switch (variant)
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
                case 3:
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
                case 4:
                {
                    int a = Range(3, 12); int b = Range(3, 12); int c = Range(2, 8);
                    return Make("A box-shaped storage pit is " + a + " by " + b + " by " + c + " dm. What is its volume?",
                        a * b * c, "dm³",
                        "Length × width × depth.",
                        a + " × " + b + " × " + c + " = " + a * b * c);
                }
                case 5:
                {
                    int litres = Range(2, 15);
                    return Make("A water skin holds " + litres + " litres. How many millilitres is that?",
                        litres * 1000, "ml",
                        "1 litre = 1000 ml.",
                        litres + " × 1000 = " + litres * 1000, 0.01f);
                }
                case 6:
                {
                    int cup = Range(2, 8) * 50; int n = Range(3, 12);
                    return Make("A bark bowl holds " + cup + " ml. How many full bowls fill a " + cup * n + " ml skin?",
                        n, "bowls",
                        "Divide the big amount by the small one.",
                        cup * n + " ÷ " + cup + " = " + n, 0.01f);
                }
                case 7:
                {
                    int area = Range(3, 30) * 5;
                    return Make("A cylinder pot has base area " + area + " cm² and height " + h + " cm. What is its volume?",
                        area * h, "cm³",
                        "Base area × height.",
                        area + " × " + h + " = " + area * h);
                }
                case 8:
                {
                    int area = Range(3, 30) * 3;
                    return Make("A cone-shaped basket has base area " + area + " cm² and height " + h + " cm. What is its volume?",
                        area * h / 3f, "cm³",
                        "A cone is a third of base area × height.",
                        area + " × " + h + " ÷ 3 = " + N(area * h / 3f));
                }
                case 9:
                {
                    int v = Range(5, 80) * 5;
                    return Make("A pot of volume " + v * 4 + " cm³ is three quarters full. How much is inside?",
                        v * 3, "cm³",
                        "Find one quarter, then take three.",
                        v * 4 + " ÷ 4 × 3 = " + v * 3, 0.01f);
                }
                case 10:
                {
                    int v = Range(20, 300);
                    return Make("A cylinder pot holds " + v * 3 + " cm³. How much does a cone with the same base and height hold?",
                        v, "cm³",
                        "A cone is one third.",
                        v * 3 + " ÷ 3 = " + v, 0.01f);
                }
                case 11:
                {
                    int a = Range(3, 12); int c = Range(2, 9);
                    return Make("A square-based pit has side " + a + " dm and depth " + c + " dm. What is the area of its floor and four walls together?",
                        a * a + 4 * a * c, "dm²",
                        "One square floor plus four rectangles.",
                        a + "² + 4 × " + a + " × " + c + " = " + (a * a + 4 * a * c));
                }
                default:
                {
                    
                    return Make("A cylinder of radius " + r + " cm holds " + N(Pi * r * r * h) + " cm³. Use π = 3.14. How tall is it?",
                        h, "cm",
                        "Volume ÷ base area.",
                        N(Pi * r * r * h) + " ÷ (3.14 × " + r + "²) = " + h);
                }
            }
        }

        private static LearnEmberPanel.Question Percentage(int variant)
        {
            switch (variant)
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
                case 2:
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
                case 3:
                {
                    int t = Range(4, 20) * 10; int p = Pick(5, 10, 15, 20, 25);
                    return Make("A hide of " + t + " dm² shrinks by " + p + "% while drying. How much area is left?",
                        t - t * p / 100f, "dm²",
                        "Subtract the percent from the whole.",
                        t + " × " + (100 - p) + "% = " + N(t - t * p / 100f));
                }
                case 4:
                {
                    int t = Range(2, 25) * 20; int p = Pick(5, 10, 20, 25, 30, 50, 75);
                    return Make("What is " + p + "% of " + t + " berries?",
                        t * p / 100f, "berries",
                        "Multiply by the percent, divide by 100.",
                        t + " × " + p + " ÷ 100 = " + N(t * p / 100f));
                }
                case 5:
                {
                    int t = Range(2, 15) * 20; int p = Pick(10, 20, 25, 40, 50);
                    return Make("After using " + p + "% of your firewood you have " + t * (100 - p) / 100 + " sticks left. How many did you start with?",
                        t, "sticks",
                        "What is left is " + (100 - p) + "% of the start.",
                        t * (100 - p) / 100 + " ÷ " + (100 - p) + " × 100 = " + t, 0.01f);
                }
                case 6:
                {
                    int t = Range(1, 10) * 20; int p = Pick(10, 20, 25, 50, 75);
                    return Make("Your catch grew from " + t + " fish to " + (t + t * p / 100) + " fish. By what percent did it grow?",
                        p, "%",
                        "Increase ÷ ORIGINAL × 100.",
                        (t * p / 100) + " ÷ " + t + " × 100 = " + p, 0.01f);
                }
                case 7:
                {
                    int t = Range(1, 10) * 20; int p = Pick(10, 20, 25, 50, 75);
                    return Make("A water skin dropped from " + t + " cups to " + (t - t * p / 100) + " cups. By what percent did it fall?",
                        p, "%",
                        "Decrease ÷ original × 100.",
                        (t * p / 100) + " ÷ " + t + " × 100 = " + p, 0.01f);
                }
                case 8:
                {
                    int p = Range(1, 19) * 5;
                    return Make("One quarter, one half or another share: " + p / 5 + " out of 20 arrows are broken. What percent is that?",
                        p, "%",
                        "Out of 20: multiply by 5.",
                        p / 5 + " × 5 = " + p, 0.01f);
                }
                case 9:
                {
                    int t = Range(2, 40) * 4;
                    return Make("A pile of " + t + " nuts grows by 50% and then 50% of the new pile is eaten. How many nuts remain?",
                        t * 0.75f, "nuts",
                        "The second 50% is of the BIGGER pile.",
                        t + " × 1.5 × 0.5 = " + N(t * 0.75f));
                }
                case 10:
                {
                    int t = Range(2, 20) * 20; int p = Pick(15, 20, 25, 30, 35, 45);
                    return Make("The tribe gives " + p + "% of " + t + " pieces of meat to the elders. How many pieces stay with the hunters?",
                        t - t * p / 100f, "pieces",
                        "Take away the elders' share.",
                        t + " − " + N(t * p / 100f) + " = " + N(t - t * p / 100f));
                }
                case 11:
                {
                    int t = Range(1, 6) * 20; int p = Pick(15, 20, 25, 35, 40, 60);
                    return Make("A hunt succeeds " + p + "% of the time. In " + t + " hunts, how many successes do you expect?",
                        t * p / 100f, "hunts",
                        "Percent of the number of hunts.",
                        t + " × " + p + "% = " + N(t * p / 100f));
                }
                case 12:
                {
                    int t = Range(1, 8) * 10; int p = Pick(30, 40, 50, 60);
                    return Make("Fresh meat weighs " + t + " kg. Smoked it weighs " + p + "% of that. How many kg of water left it?",
                        t - t * p / 100f, "kg",
                        "Lost = whole − what remains.",
                        t + " − " + N(t * p / 100f) + " = " + N(t - t * p / 100f));
                }
                default:
                {
                    int b = Range(1, 9) * 5; int a = 50 - b;
                    return Make("There are " + a + " grey stones and " + b + " red stones. What percent of the stones are red?",
                        b * 100f / (a + b), "%",
                        "Red ÷ ALL stones × 100.",
                        b + " ÷ " + (a + b) + " × 100 = " + N(b * 100f / (a + b)));
                }
            }
        }

        private static LearnEmberPanel.Question Statistics(int variant)
        {
            switch (variant)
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
                case 2:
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
                case 3:
                {
                    int low = Range(2, 25); int high = Range(1, 15);
                    return Make("The coldest night was " + low + "° below zero and the warmest day " + high + "° above. What is the temperature range?",
                        low + high, "°",
                        "Distance from below zero up to above zero.",
                        high + " − (−" + low + ") = " + (low + high), 0.01f);
                }
                case 4:
                {
                    int m = Range(6, 20); int d = Range(1, 5);
                    return Make("Fish caught: " + (m - d) + ", " + m + ", " + (m + d) + ", " + m + ". What is the mode (most common value)?",
                        m, "fish",
                        "Which number appears most often?",
                        m + " appears twice.", 0.01f);
                }
                case 5:
                {
                    int a = Range(5, 40); int g = Range(2, 9);
                    return Make("Daily steps in hundreds: " + a + ", " + (a + g) + ", " + (a + 2 * g) + ", " + (a + 3 * g) + ". What is the range?",
                        3 * g, "",
                        "Biggest minus smallest.",
                        (a + 3 * g) + " − " + a + " = " + 3 * g, 0.01f);
                }
                case 6:
                {
                    int a = Range(1, 20);
                    return Make("Six animals were seen on days: " + a + ", " + (a + 2) + ", " + (a + 4) + ", " + (a + 6) + ", " + (a + 8) + ", " + (a + 10) + ". What is the median?",
                        a + 5, "",
                        "With six values, average the two middle ones.",
                        "(" + (a + 4) + " + " + (a + 6) + ") ÷ 2 = " + (a + 5), 0.01f);
                }
                case 7:
                {
                    int n = Range(3, 9); int m = Range(4, 25);
                    return Make("The average of " + n + " baskets is " + m + " roots. How many roots are there altogether?",
                        n * m, "roots",
                        "Total = average × count.",
                        n + " × " + m + " = " + n * m, 0.01f);
                }
                case 8:
                {
                    int m = Range(8, 30);
                    return Make("Three hunts averaged " + m + " kg. Two of them were " + (m - 3) + " kg and " + (m + 1) + " kg. What was the third?",
                        m + 2, "kg",
                        "Find the total first: average × 3.",
                        "3 × " + m + " − " + (m - 3) + " − " + (m + 1) + " = " + (m + 2), 0.01f);
                }
                case 9:
                {
                    int a = Range(1, 9); int b = 10 - a;
                    return Make("A bag has " + a + " white pebbles and " + b + " black ones. What is the chance, in percent, of drawing a white one?",
                        a * 100f / (a + b), "%",
                        "White ÷ all × 100.",
                        a + " ÷ " + (a + b) + " × 100 = " + N(a * 100f / (a + b)));
                }
                case 10:
                {
                    int a = Range(2, 30); int b = Range(2, 30);
                    return Make("You gathered " + a + " eggs on day 1 and " + b + " on day 2. What is the average per day?",
                        (a + b) / 2f, "eggs",
                        "Add, then divide by 2.",
                        "(" + a + " + " + b + ") ÷ 2 = " + N((a + b) / 2f));
                }
                case 11:
                {
                    int days = Range(3, 12); int m = Range(3, 18);
                    return Make("Over " + days + " days you walked " + days * m + " km. What is the average per day?",
                        m, "km",
                        "Total ÷ days.",
                        days * m + " ÷ " + days + " = " + m, 0.01f);
                }
                default:
                {
                    int m = Range(5, 20); int k = Range(1, 6);
                    return Make("Four weights average " + m + " kg. A fifth weighing " + (m + 5 * k) + " kg is added. What is the new average?",
                        m + k, "kg",
                        "New total ÷ 5.",
                        "(4 × " + m + " + " + (m + 5 * k) + ") ÷ 5 = " + (m + k), 0.01f);
                }
            }
        }

        private static LearnEmberPanel.Question Equation(int variant)
        {
            switch (variant)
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
                case 2:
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
                case 3:
                {
                    int n = Range(3, 9); int m = Range(4, 15);
                    return Make("You share " + n * m + " nuts equally between " + n + " people. How many does each get?",
                        m, "nuts",
                        "Divide.",
                        n * m + " ÷ " + n + " = " + m, 0.01f);
                }
                case 4:
                {
                    int e = Range(4, 40); int left = Range(4, 40);
                    return Make("After eating " + e + " berries you still have " + left + ". How many did you have?",
                        e + left, "berries",
                        "x − eaten = left. Undo by adding.",
                        left + " + " + e + " = " + (e + left), 0.01f);
                }
                case 5:
                {
                    int x = Range(4, 20); int b = Range(1, 10);
                    return Make("Three times a number of arrows, minus " + b + ", is " + (3 * x - b) + ". How many arrows is the number?",
                        x, "arrows",
                        "Add first, then divide by 3.",
                        "(" + (3 * x - b) + " + " + b + ") ÷ 3 = " + x, 0.01f);
                }
                case 6:
                {
                    int rate = Range(2, 6); int h = Range(2, 12);
                    return Make("A fire burns " + rate + " logs per hour. How many hours do " + rate * h + " logs last?",
                        h, "hours",
                        "Logs ÷ logs per hour.",
                        rate * h + " ÷ " + rate + " = " + h, 0.01f);
                }
                case 7:
                {
                    int v = Range(3, 12); int h = Range(2, 9);
                    return Make("A runner covers " + v + " km each hour. How far in " + h + " hours?",
                        v * h, "km",
                        "Speed × time.",
                        v + " × " + h + " = " + v * h, 0.01f);
                }
                case 8:
                {
                    int w = Range(3, 12); int s = Range(1, 8);
                    return Make("Hides and ropes: 2 hides make 1 tent wall. How many hides for " + w + " walls and " + s + " spare hides?",
                        2 * w + s, "hides",
                        "Walls × 2, then add the spares.",
                        "2 × " + w + " + " + s + " = " + (2 * w + s), 0.01f);
                }
                case 9:
                {
                    int x = Range(4, 30); int d = Range(2, 15);
                    return Make("Two piles hold " + (2 * x + d) + " stones together. One pile has " + d + " more than the other. How many are in the smaller pile?",
                        x, "stones",
                        "x + (x + extra) = total.",
                        "(" + (2 * x + d) + " − " + d + ") ÷ 2 = " + x, 0.01f);
                }
                case 10:
                {
                    int a = Range(3, 7); int k = Range(2, 9);
                    return Make("For every " + a + " fish you smoke you need 2 logs. How many logs for " + a * k + " fish?",
                        2 * k, "logs",
                        "How many groups of fish are there?",
                        a * k + " ÷ " + a + " × 2 = " + 2 * k, 0.01f);
                }
                case 11:
                {
                    int a = Range(1, 20); int g = Range(3, 12);
                    return Make("What comes next: " + a + ", " + (a + g) + ", " + (a + 2 * g) + ", " + (a + 3 * g) + ", ... ?",
                        a + 4 * g, "",
                        "Find the step between neighbours.",
                        (a + 3 * g) + " + " + g + " = " + (a + 4 * g), 0.01f);
                }
                case 12:
                {
                    int a = Range(2, 9); int x = Range(2, 15); int b = Range(1, 20);
                    return Make("Solve: " + a + "x − " + b + " = " + (a * x - b) + ". What is x?",
                        x, "",
                        "Add " + b + ", then divide by " + a + ".",
                        "(" + (a * x - b) + " + " + b + ") ÷ " + a + " = " + x, 0.01f);
                }
                case 13:
                {
                    int a = Range(2, 9); int k = Range(2, 12); int b = Range(1, 15);
                    return Make("Solve: x ÷ " + a + " + " + b + " = " + (k + b) + ". What is x?",
                        a * k, "",
                        "Subtract " + b + ", then multiply by " + a + ".",
                        k + " × " + a + " = " + a * k, 0.01f);
                }
                default:
                {
                    int a = Range(2, 8); int x = Range(2, 20);
                    return Make("Solve: " + (a + 2) + "x = " + a + "x + " + 2 * x + ". What is x?",
                        x, "",
                        "Take " + a + "x from both sides.",
                        "2x = " + 2 * x + ", so x = " + x, 0.01f);
                }
            }
        }

        /// <summary>
        /// "A Retrieved Reformation" by O. Henry (1903, public domain), as multiple choice.
        /// The player types the number of the right option, so it fits the numeric answer box.
        /// </summary>
        private static LearnEmberPanel.Question Literature(int variant)
        {
            switch (variant)
            {
                case 0: return Choice("Who wrote the short story \"A Retrieved Reformation\", where Jimmy Valentine is the hero?",
                    "O. Henry", new[] { "Mark Twain", "Jack London", "Edgar Allan Poe" },
                    "He was famous for stories with a surprise ending.", "It was written by O. Henry (William Sydney Porter), published in 1903.");
                case 1: return Choice("What was Jimmy Valentine's special skill at the start of the story?",
                    "Cracking safes", new[] { "Training horses", "Making shoes", "Writing letters" },
                    "It is why he was in prison.", "Jimmy was a skilled safecracker.");
                case 2: return Choice("Where was Jimmy Valentine at the very beginning of the story?",
                    "In Sing Sing prison", new[] { "In a bank", "On a ship", "In a shoe shop" },
                    "He was serving a sentence.", "The story opens with Jimmy in Sing Sing prison, where the warden tells him to go straight.");
                case 3: return Choice("What name does Jimmy use in the new town?",
                    "Ralph D. Spencer", new[] { "Ben Price", "Mike Dolan", "John Adams" },
                    "He hides who he really is.", "Jimmy lives under the name Ralph D. Spencer.");
                case 4: return Choice("What business does Jimmy open in the small town of Elmore, Arkansas?",
                    "A shoe shop", new[] { "A bank", "A farm", "A hotel" },
                    "It is an honest trade for feet.", "He opens a successful shoe business.");
                case 5: return Choice("Why does Jimmy decide to leave his criminal life behind?",
                    "He falls in love with Annabel Adams", new[] { "He wins a lot of money", "He is afraid of the warden", "He wants to travel the world" },
                    "Think about who he meets in Elmore.", "Jimmy falls in love with Annabel Adams and wants to be a better man for her.");
                case 6: return Choice("What does Annabel Adams' father do for a living?",
                    "He is a banker", new[] { "He is a police officer", "He is a doctor", "He is a farmer" },
                    "Think about where the new vault is.", "Mr. Adams owns the Elmore bank, which has a new burglar-proof vault.");
                case 7: return Choice("Who is the detective who keeps hunting for Jimmy?",
                    "Ben Price", new[] { "Mike Dolan", "Ralph Spencer", "Mr. Adams" },
                    "He is a man with a famous name in the case files.", "Detective Ben Price recognises Jimmy's work and tracks him to Elmore.");
                case 8: return Choice("Who is accidentally locked inside the bank vault?",
                    "A little girl, Agatha", new[] { "Mr. Adams", "Ben Price", "The warden" },
                    "It is a child, and everyone panics.", "Annabel's little niece Agatha is shut in the vault, and the time lock cannot be opened until morning.");
                case 9: return Choice("What does Jimmy do when the child is trapped in the vault?",
                    "He uses his old safecracking skills to open it", new[] { "He runs away", "He calls the detective", "He waits until morning" },
                    "He must risk his secret.", "Jimmy opens his tool case and cracks the vault to save the child, even though it reveals who he is.");
                case 10: return Choice("What does Ben Price do at the end of the story?",
                    "He pretends not to recognise Jimmy and lets him go", new[] { "He arrests Jimmy", "He shoots at Jimmy", "He asks for a reward" },
                    "He saw what Jimmy just did.", "Ben Price sees that Jimmy has truly changed, and says he must be mistaken.");
                case 11: return Choice("What is the main theme of the story?",
                    "A person can change and be forgiven", new[] { "Crime always pays", "Money brings happiness", "Banks are never safe" },
                    "Look at the title.", "The theme is reformation: a person can change, and kindness can be rewarded with a second chance.");
                case 12: return Choice("In the title, \"retrieved\" means almost the same as...",
                    "Rescued or brought back", new[] { "Stolen", "Forgotten", "Destroyed" },
                    "Think of a lost thing that is found again.", "To retrieve is to get something back. Here Jimmy's good character is brought back.");
                default: return Choice("The story ends in a surprise that readers did not expect. What is this called?",
                    "A twist ending", new[] { "A rhyme", "A prologue", "A riddle" },
                    "O. Henry is famous for it.", "A twist ending changes how we see the story in its last lines.");
            }
        }

        private static LearnEmberPanel.Question Choice(string question, string correct, string[] wrong,
            string hint, string explanation)
        {
            var options = new List<string> { correct };
            options.AddRange(wrong);
            Shuffle(options);
            int answer = options.IndexOf(correct) + 1;
            string text = question + "\n";
            for (int i = 0; i < options.Count; i++) text += (i + 1) + ") " + options[i] + "   ";
            return Make(text.TrimEnd() + "\nType the number of the right answer.", answer, "(1-" + options.Count + ")",
                hint, "The answer is " + answer + ") " + correct + ". " + explanation, 0.01f);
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
