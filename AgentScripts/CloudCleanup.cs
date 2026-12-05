var t = await LastEmber.Net.Cloud.Token();
var r = new UnityEngine.Networking.UnityWebRequest("https://identitytoolkit.googleapis.com/v1/accounts:delete?key=" + LastEmber.Net.CloudSettings.Instance.apiKey, "POST");
r.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes("{\"idToken\":\"" + t + "\"}"));
r.SetRequestHeader("Content-Type", "application/json");
r.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
var op = r.SendWebRequest(); while (!op.isDone) await System.Threading.Tasks.Task.Yield();
LastEmber.Net.Cloud.SignOut();
return r.responseCode + "";
