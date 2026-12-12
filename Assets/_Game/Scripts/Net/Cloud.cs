using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LastEmber.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace LastEmber.Net
{
    /// <summary>A cloud request failed. Message is ready to show the player.</summary>
    public class CloudException : Exception
    {
        public string Code { get; }
        public CloudException(string code) : base(Describe(code)) => Code = code;

        private static string Describe(string code)
        {
            string key = "cloud.error." + code;
            string text = Loc.Get(key);
            return text != key ? text : Loc.Format("cloud.error.other", code);
        }
    }

    /// <summary>
    /// The player's account (email + password) and user name, and plain access to the cloud database.
    /// Firebase is used through its web API, so nothing secret is in the game: the server rules decide what
    /// each signed-in player may touch. Staying signed in is remembered on this computer.
    /// </summary>
    public static class Cloud
    {
        private static readonly Regex NamePattern = new Regex("^[A-Za-z0-9_]{3,16}$");
        private static readonly Regex AuthCode = new Regex("^[A-Z_]{4,}(?=$|[ :])");

        private static string idToken, refreshToken;
        private static DateTime tokenExpiresUtc;

        public static bool SignedIn => !string.IsNullOrEmpty(refreshToken) && !string.IsNullOrEmpty(Uid);
        public static string Uid { get; private set; }
        public static string Email { get; private set; }

        /// <summary>The user name as the player typed it; empty until they choose one.</summary>
        public static string UserName { get; private set; } = "";

        /// <summary>Signed in, out, or the user name changed.</summary>
        public static event Action Changed;

        private static CloudSettings Settings => CloudSettings.Instance;
        private static string RefreshKey => "cloud.refresh" + CoopSession.CommandLineValue("-coopProfile");
        private static string Documents =>
            $"https://firestore.googleapis.com/v1/projects/{Settings.projectId}/databases/(default)/documents";

        public static bool IsValidUserName(string name) => name != null && NamePattern.IsMatch(name);

        // ---------- account ----------

        public static Task SignUp(string email, string password) => Account("accounts:signUp", email, password);

        public static Task SignIn(string email, string password) => Account("accounts:signInWithPassword", email, password);

        /// <summary>Signed in without an account (this computer only), for always-open worlds.</summary>
        public static bool IsAnonymous { get; private set; }

        private static string AnonKey => "cloud.anon" + CoopSession.CommandLineValue("-coopProfile");

        /// <summary>Signs in with no setup: the account remembered here, or else one without email for this computer.</summary>
        public static async Task SignInQuietly()
        {
            if (await Resume()) return;
            var reply = await Call("POST", AuthUrl("accounts:signUp"), new JObject { ["returnSecureToken"] = true }, null);
            TakeTokens((string)reply["idToken"], (string)reply["refreshToken"], (string)reply["localId"], (string)reply["expiresIn"]);
            Email = null;
            UserName = "";
            SetAnonymous(true);
            Changed?.Invoke();
        }

        private static void SetAnonymous(bool on)
        {
            IsAnonymous = on;
            if (on) PlayerPrefs.SetInt(AnonKey, 1);
            else PlayerPrefs.DeleteKey(AnonKey);
            PlayerPrefs.Save();
        }

        /// <summary>Signs in again with what this computer remembers. False when there is nothing to resume.</summary>
        public static async Task<bool> Resume()
        {
            if (SignedIn) return true;
            string saved = PlayerPrefs.GetString(RefreshKey, "");
            if (string.IsNullOrEmpty(saved)) return false;
            refreshToken = saved;
            IsAnonymous = PlayerPrefs.GetInt(AnonKey, 0) == 1;
            try
            {
                await RefreshToken();
                await LoadProfile();
                return true;
            }
            catch (CloudException e) when (e.Code != "offline")
            {
                SignOut(); // the account was removed or the password changed elsewhere
                return false;
            }
        }

        public static void SignOut()
        {
            idToken = refreshToken = Uid = Email = null;
            UserName = "";
            PlayerPrefs.DeleteKey(RefreshKey);
            SetAnonymous(false);
            Changed?.Invoke();
        }

        public static async Task SendPasswordReset(string email)
        {
            var body = new JObject { ["requestType"] = "PASSWORD_RESET", ["email"] = email.Trim() };
            await Call("POST", AuthUrl("accounts:sendOobCode"), body, null);
        }

        /// <summary>Takes a user name that nobody else has (letters, digits, _; 3-16 long; any case).</summary>
        public static async Task SetUserName(string name)
        {
            name = (name ?? "").Trim();
            if (!IsValidUserName(name)) throw new CloudException("NAME_INVALID");
            string id = name.ToLowerInvariant(), old = UserName.ToLowerInvariant();
            if (id != old)
            {
                try { await Create("names", id, new Dictionary<string, object> { { "uid", Uid } }); }
                catch (CloudException e) when (e.Code == "ALREADY_EXISTS")
                {
                    var owner = await Get("names/" + id);
                    if (Str(owner, "uid") != Uid) throw new CloudException("NAME_TAKEN");
                }
            }
            await Set("users/" + Uid, new Dictionary<string, object> { { "name", id }, { "display", name } });
            if (!string.IsNullOrEmpty(old) && old != id)
            {
                try { await Delete("names/" + old); }
                catch (CloudException) { } // shortcut: a stale old name stays taken; harmless
            }
            UserName = name;
            Changed?.Invoke();
        }

        /// <summary>The account behind a token another player sent (checked by the server, so it can't be faked).</summary>
        public static async Task<string> UidOfToken(string token)
        {
            var reply = await Call("POST", AuthUrl("accounts:lookup"), new JObject { ["idToken"] = token }, null);
            return (string)reply["users"]?[0]?["localId"];
        }

        /// <summary>A fresh token that proves who this player is (to the cloud, or to a host).</summary>
        public static async Task<string> Token()
        {
            if (!SignedIn) throw new CloudException("SIGNED_OUT");
            if (DateTime.UtcNow > tokenExpiresUtc) await RefreshToken();
            return idToken;
        }

        private static async Task Account(string action, string email, string password)
        {
            var body = new JObject { ["email"] = email.Trim(), ["password"] = password, ["returnSecureToken"] = true };
            var reply = await Call("POST", AuthUrl(action), body, null);
            TakeTokens((string)reply["idToken"], (string)reply["refreshToken"], (string)reply["localId"], (string)reply["expiresIn"]);
            Email = (string)reply["email"];
            SetAnonymous(false);
            await LoadProfile();
        }

        private static async Task RefreshToken()
        {
            var body = new JObject { ["grant_type"] = "refresh_token", ["refresh_token"] = refreshToken };
            var reply = await Call("POST", "https://securetoken.googleapis.com/v1/token?key=" + Settings.apiKey, body, null);
            TakeTokens((string)reply["id_token"], (string)reply["refresh_token"], (string)reply["user_id"], (string)reply["expires_in"]);
        }

        private static void TakeTokens(string id, string refresh, string uid, string expiresIn)
        {
            idToken = id;
            refreshToken = refresh;
            Uid = uid;
            int seconds = int.TryParse(expiresIn, NumberStyles.Integer, CultureInfo.InvariantCulture, out int s) ? s : 3600;
            tokenExpiresUtc = DateTime.UtcNow.AddSeconds(seconds - 120); // renew a little early
            PlayerPrefs.SetString(RefreshKey, refreshToken);
            PlayerPrefs.Save();
        }

        private static async Task LoadProfile()
        {
            var me = await Get("users/" + Uid);
            UserName = Str(me, "display") ?? "";
            Changed?.Invoke();
        }

        private static string AuthUrl(string action) => $"https://identitytoolkit.googleapis.com/v1/{action}?key={Settings.apiKey}";

        // ---------- database ----------

        /// <summary>A document, or null when there is none.</summary>
        public static async Task<JObject> Get(string path)
        {
            try { return await Call("GET", $"{Documents}/{path}", null, await Token()); }
            catch (CloudException e) when (e.Code == "NOT_FOUND") { return null; }
        }

        /// <summary>Creates a document; fails with ALREADY_EXISTS if the id is taken.</summary>
        public static async Task<JObject> Create(string collection, string id, Dictionary<string, object> fields) =>
            await Call("POST", $"{Documents}/{collection}?documentId={Uri.EscapeDataString(id)}", Fields(fields), await Token());

        /// <summary>
        /// Writes these fields, keeping the others. With mustBeAt (a document's updateTime), it fails with
        /// FAILED_PRECONDITION if someone else changed the document in between.
        /// </summary>
        public static async Task<JObject> Set(string path, Dictionary<string, object> fields, string mustBeAt = null)
        {
            var url = new StringBuilder($"{Documents}/{path}?");
            foreach (var key in fields.Keys) url.Append("updateMask.fieldPaths=").Append(Uri.EscapeDataString(key)).Append('&');
            if (mustBeAt != null) url.Append("currentDocument.updateTime=").Append(Uri.EscapeDataString(mustBeAt));
            return await Call("PATCH", url.ToString(), Fields(fields), await Token());
        }

        public static async Task Delete(string path) => await Call("DELETE", $"{Documents}/{path}", null, await Token());

        /// <summary>Documents of a collection whose field equals the value.</summary>
        public static async Task<List<JObject>> Query(string collection, string field, object value)
        {
            var query = new JObject
            {
                ["structuredQuery"] = new JObject
                {
                    ["from"] = new JArray(new JObject { ["collectionId"] = collection }),
                    ["where"] = new JObject
                    {
                        ["fieldFilter"] = new JObject
                        {
                            ["field"] = new JObject { ["fieldPath"] = field },
                            ["op"] = "EQUAL",
                            ["value"] = Value(value)
                        }
                    }
                }
            };
            var found = new List<JObject>();
            var reply = await CallRaw("POST", $"{Documents}:runQuery", query, await Token());
            foreach (var row in (JArray)Parse(reply))
                if (row["document"] is JObject doc) found.Add(doc);
            return found;
        }

        /// <summary>The last part of a document's path (its id).</summary>
        public static string IdOf(JObject doc)
        {
            string name = (string)doc?["name"] ?? "";
            return name.Substring(name.LastIndexOf('/') + 1);
        }

        public static string UpdateTimeOf(JObject doc) => (string)doc?["updateTime"];

        public static string Str(JObject doc, string field) => (string)doc?["fields"]?[field]?["stringValue"];

        public static bool Bool(JObject doc, string field) => (bool?)doc?["fields"]?[field]?["booleanValue"] ?? false;

        public static long Long(JObject doc, string field) =>
            long.TryParse((string)doc?["fields"]?[field]?["integerValue"], NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : 0;

        public static double Double(JObject doc, string field)
        {
            var v = doc?["fields"]?[field];
            return (double?)v?["doubleValue"] ?? Long(doc, field);
        }

        public static List<string> Strs(JObject doc, string field)
        {
            var list = new List<string>();
            if (doc?["fields"]?[field]?["arrayValue"]?["values"] is JArray values)
                foreach (var v in values) list.Add((string)v["stringValue"]);
            return list;
        }

        private static JObject Fields(Dictionary<string, object> fields)
        {
            var map = new JObject();
            foreach (var pair in fields) map[pair.Key] = Value(pair.Value);
            return new JObject { ["fields"] = map };
        }

        private static JObject Value(object v)
        {
            switch (v)
            {
                case null: return new JObject { ["nullValue"] = null };
                case string s: return new JObject { ["stringValue"] = s };
                case bool b: return new JObject { ["booleanValue"] = b };
                case int i: return new JObject { ["integerValue"] = i.ToString(CultureInfo.InvariantCulture) };
                case long l: return new JObject { ["integerValue"] = l.ToString(CultureInfo.InvariantCulture) };
                case float f: return new JObject { ["doubleValue"] = f };
                case double d: return new JObject { ["doubleValue"] = d };
                case IEnumerable list:
                    var values = new JArray();
                    foreach (var item in list) values.Add(Value(item));
                    return new JObject { ["arrayValue"] = new JObject { ["values"] = values } };
                default: throw new ArgumentException("Cannot store " + v.GetType().Name);
            }
        }

        // ---------- web ----------

        private static async Task<JObject> Call(string method, string url, JObject body, string token)
        {
            string text = await CallRaw(method, url, body, token);
            return string.IsNullOrWhiteSpace(text) ? new JObject() : (JObject)Parse(text);
        }

        // Times stay text exactly as the server sent them (a precondition must send updateTime back unchanged).
        private static JToken Parse(string text)
        {
            using var reader = new JsonTextReader(new System.IO.StringReader(text)) { DateParseHandling = DateParseHandling.None };
            return JToken.ReadFrom(reader);
        }

        private static async Task<string> CallRaw(string method, string url, JObject body, string token)
        {
            if (Settings == null || string.IsNullOrEmpty(Settings.apiKey)) throw new CloudException("offline");
            using var request = new UnityWebRequest(url, method) { downloadHandler = new DownloadHandlerBuffer() };
            if (body != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body.ToString(Newtonsoft.Json.Formatting.None)));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            if (token != null) request.SetRequestHeader("Authorization", "Bearer " + token);
            request.timeout = Settings.requestTimeoutSeconds;

            var sending = request.SendWebRequest();
            while (!sending.isDone) await Task.Yield();

            string text = request.downloadHandler.text;
            if (request.result == UnityWebRequest.Result.Success) return text;
            if (request.result == UnityWebRequest.Result.ConnectionError || request.responseCode == 0) throw new CloudException("offline");
            throw new CloudException(ErrorCode(text, request.responseCode));
        }

        // Sign-in errors look like "EMAIL_EXISTS" or "WEAK_PASSWORD : ..."; database errors carry a status.
        private static string ErrorCode(string text, long httpCode)
        {
            try
            {
                var json = JToken.Parse(text);
                if (json is JArray array) json = array.Count > 0 ? array[0] : null;
                var error = json?["error"];
                var code = AuthCode.Match((string)error?["message"] ?? "");
                if (code.Success) return code.Value;
                return (string)error?["status"] ?? httpCode.ToString(CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return httpCode.ToString(CultureInfo.InvariantCulture);
            }
        }
    }
}
