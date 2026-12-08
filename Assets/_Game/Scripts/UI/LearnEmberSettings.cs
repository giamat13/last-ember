using UnityEngine;

namespace LastEmber.UI
{
    /// <summary>Player-wide preferences for automatic study. Disabled by default; all topics start selected.</summary>
    public static class LearnEmberSettings
    {
        private const string EnabledKey = "learn-ember.enabled";
        private const string BalanceKey = "learn-ember.balance";
        private const string CalculatorKey = "learn-ember.allow-calc";
        private const string TopicPrefix = "learn-ember.topic.";

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(EnabledKey, 0) == 1;
            set { PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>0 = mostly uninterrupted game, 1 = learning on nearly every eligible trigger.</summary>
        public static float LearningRatio
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(BalanceKey, 0.8f));
            set { PlayerPrefs.SetFloat(BalanceKey, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        /// <summary>Whether the optional scientific calculator is available during exercises.</summary>
        public static bool ALLOW_CALC
        {
            get => PlayerPrefs.GetInt(CalculatorKey, 0) == 1;
            set { PlayerPrefs.SetInt(CalculatorKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static bool TopicEnabled(string id)
        {
            return !string.IsNullOrWhiteSpace(id) && PlayerPrefs.GetInt(TopicPrefix + id, 1) == 1;
        }

        public static void SetTopicEnabled(string id, bool enabled)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            PlayerPrefs.SetInt(TopicPrefix + id, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
