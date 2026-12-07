using UnityEngine;

namespace LastEmber.UI
{
    public enum LearnTopic
    {
        Percentages = 0,
        Circles = 1,
        Volumes = 2,
        Statistics = 3,
        Equations = 4,
        Functions = 5
    }

    public enum LearnDepth
    {
        DeepStudy = 0,
        Balanced = 1,
        GameFocused = 2
    }

    /// <summary>Local Learn Ember preferences and lesson progress. Learning is opt-in; topic switches default on.</summary>
    public static class LearnEmberSettings
    {
        private const string EnabledKey = "le.learn.enabled";
        private const string DepthKey = "le.learn.depth";
        private const string TopicPrefix = "le.learn.topic.";
        private const string ProgressPrefix = "le.learn.progress.";

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(EnabledKey, 0) == 1;
            set { PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static LearnDepth Depth
        {
            get => (LearnDepth)Mathf.Clamp(PlayerPrefs.GetInt(DepthKey, (int)LearnDepth.DeepStudy),
                (int)LearnDepth.DeepStudy, (int)LearnDepth.GameFocused);
            set { PlayerPrefs.SetInt(DepthKey, Mathf.Clamp((int)value, 0, 2)); PlayerPrefs.Save(); }
        }

        public static bool TopicEnabled(LearnTopic topic)
        {
            return PlayerPrefs.GetInt(TopicPrefix + topic, 1) == 1;
        }

        public static void SetTopicEnabled(LearnTopic topic, bool enabled)
        {
            PlayerPrefs.SetInt(TopicPrefix + topic, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static int Progress(LearnTopic topic)
        {
            return Mathf.Max(0, PlayerPrefs.GetInt(ProgressPrefix + topic, 0));
        }

        public static void SetProgress(LearnTopic topic, int value)
        {
            PlayerPrefs.SetInt(ProgressPrefix + topic, Mathf.Max(0, value));
            PlayerPrefs.Save();
        }

        public static int LessonCount(LearnTopic topic)
        {
            switch (topic)
            {
                case LearnTopic.Percentages: return 2;
                case LearnTopic.Circles: return 4;
                case LearnTopic.Volumes: return 3;
                case LearnTopic.Statistics: return 5;
                case LearnTopic.Equations: return 3;
                case LearnTopic.Functions: return 2;
                default: return 0;
            }
        }

        public static string TopicLocalizationKey(LearnTopic topic)
        {
            return "learn.topic." + topic.ToString().ToLowerInvariant();
        }
    }
}
