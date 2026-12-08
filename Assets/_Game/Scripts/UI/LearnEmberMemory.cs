using System;
using UnityEngine;

namespace LastEmber.UI
{
    /// <summary>
    /// What the player gets wrong and right. Missed question patterns come back more often until they are
    /// answered correctly twice; first-try answers build a streak and earn sparks.
    /// </summary>
    public static class LearnEmberMemory
    {
        public const int CorrectToMend = 2;
        public const int SparksPerRank = 50;
        private const int BaseSparks = 10, StreakSparks = 2, StreakCap = 10, LuckyFactor = 3;
        private const float LuckyChance = 0.15f;
        private const float GameWeight = 8f; // questions with real game numbers come up most
        private const string Prefix = "learn-ember.";

        public static int Streak => PlayerPrefs.GetInt(Prefix + "streak");
        public static int Best => PlayerPrefs.GetInt(Prefix + "best");
        public static int Sparks => PlayerPrefs.GetInt(Prefix + "sparks");

        /// <summary>Correct first-try answers still needed before this pattern stops being a mistake.</summary>
        public static int Owed(string topic, int variant) => PlayerPrefs.GetInt(Key("owed", topic, variant));
        public static bool Mastered(string topic, int variant) => PlayerPrefs.GetInt(Key("ok", topic, variant)) > 0;

        public static float Weight(int owed, bool mastered) => owed > 0 ? 12f : mastered ? 1f : 4f;

        public static int Pick(string topic, int count, int last, int gameFrom)
        {
            var weights = new float[count];
            float total = 0f;
            for (int i = 0; i < count; i++)
            {
                weights[i] = i == last && count > 1 ? 0f : Weight(Owed(topic, i), Mastered(topic, i)) * (i >= gameFrom ? GameWeight : 1f);
                total += weights[i];
            }
            float roll = UnityEngine.Random.value * total;
            for (int i = 0; i < count; i++)
                if (weights[i] > 0f && (roll -= weights[i]) <= 0f) return i;
            return count - 1 == last ? 0 : count - 1;
        }

        public static void RecordMistake(string topic, int variant)
        {
            PlayerPrefs.SetInt(Key("owed", topic, variant), CorrectToMend);
            PlayerPrefs.SetInt(Prefix + "streak", 0);
            PlayerPrefs.Save();
        }

        /// <summary>Returns the sparks earned. A retry after a mistake earns the base amount only.</summary>
        public static int RecordCorrect(string topic, int variant, bool firstTry, out bool lucky, out bool mended)
        {
            lucky = mended = false;
            int sparks = BaseSparks;
            if (firstTry)
            {
                int owed = Owed(topic, variant);
                mended = owed == 1;
                if (owed > 0) PlayerPrefs.SetInt(Key("owed", topic, variant), owed - 1);
                PlayerPrefs.SetInt(Key("ok", topic, variant), 1);
                int streak = Streak + 1;
                PlayerPrefs.SetInt(Prefix + "streak", streak);
                PlayerPrefs.SetInt(Prefix + "best", Math.Max(Best, streak));
                sparks += StreakSparks * Math.Min(streak - 1, StreakCap);
                lucky = UnityEngine.Random.value < LuckyChance;
                if (lucky) sparks *= LuckyFactor;
            }
            PlayerPrefs.SetInt(Prefix + "sparks", Sparks + sparks);
            PlayerPrefs.Save();
            return sparks;
        }

        /// <summary>Guesses what went wrong from the number typed. Returns a localization key, or null.</summary>
        public static string Diagnose(double typed, double answer, bool usesPi)
        {
            if (Math.Abs(answer) < 1e-9) return null;
            if (usesPi && Near(typed, answer * Math.PI / LearnEmberQuestionGenerator.Pi, 0.0001)) return "learn.why.pi";
            double ratio = typed / answer;
            if (Near(ratio, -1, 0.001)) return "learn.why.sign";
            if (Near(ratio, 2, 0.001) || Near(ratio, 0.5, 0.001)) return "learn.why.half";
            if (Near(ratio, 4, 0.001) || Near(ratio, 0.25, 0.001)) return "learn.why.radius";
            if (Near(ratio, 3, 0.001) || Near(ratio, 1.0 / 3, 0.001)) return "learn.why.third";
            foreach (double power in new[] { 0.01, 0.1, 10.0, 100.0 })
                if (Near(ratio, power, 0.001)) return "learn.why.decimal";
            if (Near(ratio, 1, 0.03)) return "learn.why.close";
            return null;
        }

        private static bool Near(double a, double b, double relative) => Math.Abs(a - b) <= Math.Abs(b) * relative;
        private static string Key(string what, string topic, int variant) => Prefix + what + "." + topic + "." + variant;
    }
}
