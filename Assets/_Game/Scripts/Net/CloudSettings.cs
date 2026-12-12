using UnityEngine;

namespace LastEmber.Net
{
    /// <summary>
    /// Where accounts and cloud worlds live (Firebase). The key is public by design: what a player may read or
    /// write is decided by the security rules on the server (Firebase/firestore.rules), not by keeping it secret.
    /// Loaded from Resources/CloudSettings.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Ember/Cloud Settings", fileName = "CloudSettings")]
    public class CloudSettings : ScriptableObject
    {
        public string apiKey;
        public string projectId;
        [Min(5)] public int requestTimeoutSeconds = 20;
        [Tooltip("A world is cut into parts this long (characters) to stay under the 1 MB document limit.")]
        [Min(10000)] public int worldPartChars = 700000;
        [Tooltip("While playing, the world is uploaded at most this often (minutes); always when leaving.")]
        [Min(1f)] public float uploadMinutes = 5f;
        [Tooltip("The player running an always-open world says so this often (seconds).")]
        [Min(5f)] public float heartbeatSeconds = 30f;
        [Tooltip("Without a heartbeat for this many beats, the world is taken as not running.")]
        [Min(2)] public int missedBeats = 3;
        [Tooltip("Opening an always-open world that someone is starting or leaving: wait this long between tries (seconds).")]
        [Min(1f)] public float joinRetrySeconds = 5f;
        [Tooltip("...and give up after this many tries (should outlast missedBeats x heartbeatSeconds).")]
        [Min(1)] public int joinRetries = 24;

        private static CloudSettings instance;
        public static CloudSettings Instance => instance != null ? instance : instance = Resources.Load<CloudSettings>("CloudSettings");
    }
}
