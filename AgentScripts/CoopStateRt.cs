var asm = System.Linq.Enumerable.First(System.AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name == "LastEmber.Runtime");
var avT = asm.GetType("LastEmber.Net.CoopAvatar");
string av = "";
foreach (UnityEngine.Component a in UnityEngine.Object.FindObjectsByType(avT, UnityEngine.FindObjectsSortMode.None)) av += $" [{a.transform.position} body={a.transform.GetChild(0).gameObject.activeSelf}]";
var ctxT = asm.GetType("LastEmber.Player.PlayerContext"); var local = (UnityEngine.Component)ctxT.GetProperty("Local").GetValue(null);
var clock = asm.GetType("LastEmber.Core.GameClock").GetProperty("TotalHours").GetValue(null);
return $"scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} player={(local? local.transform.position.ToString():"none")} hours={clock} avatars:{av}";
