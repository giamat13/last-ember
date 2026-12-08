using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>Optional scientific calculator shown alongside a Learn Ember exercise.</summary>
    public sealed class LearnEmberCalculator : MonoBehaviour
    {
        private TMP_InputField answerTarget;
        private RectTransform popup;
        private TextMeshProUGUI display;
        private Button toggleButton;
        private string expression = "";
        private double lastResult;
        private bool hasLastResult;
        private bool available;

        public static LearnEmberCalculator Create(Transform parent, TMP_InputField target)
        {
            var root = UIFactory.Rect("ScientificCalculator", parent).Stretch();
            var calculator = root.gameObject.AddComponent<LearnEmberCalculator>();
            calculator.answerTarget = target;
            calculator.Build(root);
            calculator.SetAvailable(LearnEmberSettings.ALLOW_CALC);
            return calculator;
        }

        private void Build(RectTransform root)
        {
            toggleButton = UIFactory.Button("CalculatorToggle", root, Loc.Get("learn.calc.button"),
                TogglePopup, 210f, 54f, 17f);
            toggleButton.GetComponent<RectTransform>().Anchor(
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(780f, -350f), new Vector2(210f, 54f));

            popup = UIFactory.Panel("CalculatorPopup", root, new Vector2(390f, 440f),
                Loc.Get("learn.calc.title"));
            popup.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-18f, -220f), new Vector2(390f, 440f));

            var closeButton = UIFactory.Button("CalculatorClose", popup, "×",
                ClosePopup, 40f, 34f, 22f);
            closeButton.GetComponent<RectTransform>().Anchor(
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-12f, -14f), new Vector2(40f, 34f));

            var displayBackground = UIFactory.Image("CalculatorDisplay", popup,
                new Color(0.045f, 0.04f, 0.035f, 1f), UIFactory.SlotFrame);
            displayBackground.rectTransform.Anchor(
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(-32f, 48f));

            display = UIFactory.Text("CalculatorExpression", displayBackground.transform,
                "0", 18f, UIFactory.Ink, TextAlignmentOptions.MidlineRight);
            display.rectTransform.Anchor(Vector2.zero, Vector2.one,
                new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(-20f, -8f));
            display.enableWordWrapping = false;

            string[][] keys =
            {
                new[] { "sin(", "cos(", "tan(", "sqrt(" },
                new[] { "log(", "ln(", "abs(", "exp(" },
                new[] { "(", ")", "pi", "e" },
                new[] { "7", "8", "9", "/" },
                new[] { "4", "5", "6", "*" },
                new[] { "1", "2", "3", "-" },
                new[] { "0", ".", "DEL", "+" },
                new[] { "AC", "Ans", "=", "USE" }
            };

            for (int row = 0; row < keys.Length; row++)
            {
                for (int column = 0; column < keys[row].Length; column++)
                {
                    string key = keys[row][column];
                    var button = UIFactory.Button("Calc_" + row + "_" + column, popup,
                        key == "USE" ? Loc.Get("learn.calc.use") : key,
                        () => Press(key), 82f, 30f, 15f);
                    button.GetComponent<RectTransform>().Anchor(
                        new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(0f, 1f),
                        new Vector2(16f + column * 92f, -140f - row * 34f),
                        new Vector2(82f, 30f));
                }
            }

            popup.gameObject.SetActive(false);
        }

        public void SetAvailable(bool value)
        {
            available = value;
            if (toggleButton != null) toggleButton.gameObject.SetActive(value);
            if (popup != null) popup.gameObject.SetActive(false);
            if (value) Clear();
        }

        private void ClosePopup()
        {
            if (popup != null) popup.gameObject.SetActive(false);
        }

        private void TogglePopup()
        {
            if (!available || popup == null) return;
            bool open = !popup.gameObject.activeSelf;
            popup.gameObject.SetActive(open);
            if (open) RefreshDisplay();
        }

        private void Press(string key)
        {
            if (!available) return;
            switch (key)
            {
                case "AC":
                    Clear();
                    return;
                case "DEL":
                    if (expression.Length > 0)
                        expression = expression.Substring(0, expression.Length - 1);
                    RefreshDisplay();
                    return;
                case "=":
                    Calculate();
                    return;
                case "USE":
                    UseResult();
                    return;
                case "x²":
                    expression += "^2";
                    break;
                case "Ans":
                    if (hasLastResult) expression += Format(lastResult);
                    break;
                default:
                    expression += key;
                    break;
            }
            RefreshDisplay();
        }

        private void Clear()
        {
            expression = "";
            hasLastResult = false;
            RefreshDisplay();
        }

        private void RefreshDisplay()
        {
            if (display == null) return;
            display.text = string.IsNullOrEmpty(expression) ? "0" : expression;
        }

        private bool TryEvaluate(out double result)
        {
            result = 0d;
            if (string.IsNullOrWhiteSpace(expression)) return false;
            try
            {
                result = new ExpressionParser(expression).Parse();
                return !double.IsNaN(result) && !double.IsInfinity(result);
            }
            catch (FormatException)
            {
                return false;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private void Calculate()
        {
            if (!TryEvaluate(out double result))
            {
                display.text = Loc.Get("learn.calc.invalid");
                return;
            }

            lastResult = result;
            hasLastResult = true;
            display.text = expression + " = " + Format(result);
        }

        private void UseResult()
        {
            if (!TryEvaluate(out double result))
            {
                display.text = Loc.Get("learn.calc.invalid");
                return;
            }

            lastResult = result;
            hasLastResult = true;
            answerTarget.SetTextWithoutNotify(Format(result));
            answerTarget.caretPosition = answerTarget.text.Length;
            answerTarget.ActivateInputField();
        }

        private static string Format(double value)
        {
            return value.ToString("0.##########", CultureInfo.InvariantCulture);
        }

        /// <summary>Small expression parser with standard arithmetic precedence and scientific functions.</summary>
        private sealed class ExpressionParser
        {
            private readonly string source;
            private int position;

            public ExpressionParser(string source)
            {
                this.source = source ?? "";
            }

            public double Parse()
            {
                double value = ParseAddSubtract();
                SkipSpaces();
                if (position != source.Length) throw new FormatException("Unexpected input.");
                return value;
            }

            private double ParseAddSubtract()
            {
                double value = ParseMultiplyDivide();
                while (true)
                {
                    if (Take('+')) value += ParseMultiplyDivide();
                    else if (Take('-')) value -= ParseMultiplyDivide();
                    else return value;
                }
            }

            private double ParseMultiplyDivide()
            {
                double value = ParseUnary();
                while (true)
                {
                    if (Take('*')) value *= ParseUnary();
                    else if (Take('/'))
                    {
                        double divisor = ParseUnary();
                        if (Math.Abs(divisor) < 1e-15) throw new ArgumentException("Division by zero.");
                        value /= divisor;
                    }
                    else return value;
                }
            }

            private double ParseUnary()
            {
                if (Take('+')) return ParseUnary();
                if (Take('-')) return -ParseUnary();
                return ParsePower();
            }

            private double ParsePower()
            {
                double value = ParsePrimary();
                if (Take('^')) value = Math.Pow(value, ParseUnary());
                return value;
            }

            private double ParsePrimary()
            {
                SkipSpaces();
                if (Take('('))
                {
                    double nested = ParseAddSubtract();
                    Require(')');
                    return nested;
                }

                if (position < source.Length &&
                    (char.IsDigit(source[position]) || source[position] == '.'))
                    return ParseNumber();

                string name = ParseName();
                if (name.Length == 0) throw new FormatException("A number was expected.");
                if (string.Equals(name, "pi", StringComparison.OrdinalIgnoreCase)) return 3.14; // the questions say π = 3.14; Math.PI gave "wrong" answers
                if (string.Equals(name, "e", StringComparison.OrdinalIgnoreCase)) return Math.E;

                Require('(');
                double argument = ParseAddSubtract();
                Require(')');
                switch (name.ToLowerInvariant())
                {
                    case "sin": return Math.Sin(ToRadians(argument));
                    case "cos": return Math.Cos(ToRadians(argument));
                    case "tan": return Math.Tan(ToRadians(argument));
                    case "asin": return ToDegrees(Math.Asin(argument));
                    case "acos": return ToDegrees(Math.Acos(argument));
                    case "atan": return ToDegrees(Math.Atan(argument));
                    case "sqrt": return Math.Sqrt(argument);
                    case "log": return Math.Log10(argument);
                    case "ln": return Math.Log(argument);
                    case "abs": return Math.Abs(argument);
                    case "exp": return Math.Exp(argument);
                    default: throw new FormatException("Unknown function.");
                }
            }

            private double ParseNumber()
            {
                SkipSpaces();
                int start = position;
                bool hasDigit = false;
                while (position < source.Length && char.IsDigit(source[position]))
                {
                    hasDigit = true;
                    position++;
                }
                if (position < source.Length && source[position] == '.')
                {
                    position++;
                    while (position < source.Length && char.IsDigit(source[position]))
                    {
                        hasDigit = true;
                        position++;
                    }
                }
                if (!hasDigit) throw new FormatException("Invalid number.");

                if (position < source.Length && (source[position] == 'e' || source[position] == 'E'))
                {
                    int exponent = position++;
                    if (position < source.Length && (source[position] == '+' || source[position] == '-')) position++;
                    int exponentDigits = position;
                    while (position < source.Length && char.IsDigit(source[position])) position++;
                    if (exponentDigits == position) position = exponent;
                }

                string token = source.Substring(start, position - start);
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                    throw new FormatException("Invalid number.");
                return value;
            }

            private string ParseName()
            {
                SkipSpaces();
                int start = position;
                while (position < source.Length && char.IsLetter(source[position])) position++;
                return source.Substring(start, position - start);
            }

            private bool Take(char expected)
            {
                SkipSpaces();
                if (position >= source.Length || source[position] != expected) return false;
                position++;
                return true;
            }

            private void Require(char expected)
            {
                if (!Take(expected)) throw new FormatException("Missing " + expected + ".");
            }

            private void SkipSpaces()
            {
                while (position < source.Length && char.IsWhiteSpace(source[position])) position++;
            }

            private static double ToRadians(double degrees) => degrees * Math.PI / 180d;
            private static double ToDegrees(double radians) => radians * 180d / Math.PI;
        }
    }
}
