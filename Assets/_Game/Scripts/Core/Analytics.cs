using System;
using UnityEngine;
using UnityEngine.Networking;

namespace LastEmber.Core
{
    /// <summary>
    /// Anonymous "the game was opened" count, only if the player said yes. Sent to our website (worker.js), which
    /// passes it on to Google Analytics, so the Google key is never in the game.
    /// </summary>
    public static class Analytics
    {
        private const string Url = "https://lastember.giamat13.com/stats";
        private const string ChoiceKey = "le.stats", IdKey = "le.stats.id";

        [Serializable] private class Ping { public string id, version, platform; }

        private static bool sent;

        public static bool Asked => PlayerPrefs.HasKey(ChoiceKey);
        public static bool Allowed => PlayerPrefs.GetInt(ChoiceKey, 0) == 1;

        public static void Choose(bool allow)
        {
            PlayerPrefs.SetInt(ChoiceKey, allow ? 1 : 0);
            if (!allow) PlayerPrefs.DeleteKey(IdKey);
            PlayerPrefs.Save();
            GameStarted();
        }

        /// <summary>Once per run. Offline or refused: nothing happens.</summary>
        public static void GameStarted()
        {
            if (sent || !Allowed || Application.isEditor) return;
            sent = true;
            string id = PlayerPrefs.GetString(IdKey);
            if (id.Length == 0) PlayerPrefs.SetString(IdKey, id = Guid.NewGuid().ToString("N")); // random, not tied to the computer
            var body = JsonUtility.ToJson(new Ping { id = id, version = Application.version, platform = Application.platform.ToString() });
            var request = UnityWebRequest.Post(Url, body, "application/json");
            request.timeout = 10;
            request.SendWebRequest().completed += _ => request.Dispose();
        }
    }
}
