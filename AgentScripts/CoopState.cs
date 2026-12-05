var c = LastEmber.Net.CoopSession.Instance; var nm = Unity.Netcode.NetworkManager.Singleton;
var p = LastEmber.Player.PlayerContext.Local;
string avatars = "";
foreach (var a in UnityEngine.Object.FindObjectsByType<LastEmber.Net.CoopAvatar>(UnityEngine.FindObjectsSortMode.None)) avatars += $" [{a.OwnerClientId} {a.transform.position} bodyOn={a.transform.GetChild(0).gameObject.activeSelf}]";
var errs = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
return $"scene={errs} active={LastEmber.Net.CoopSession.Active} guest={LastEmber.Net.CoopSession.IsGuest} code={c?.Code} host={nm?.IsHost} client={nm?.IsConnectedClient} clients={(nm!=null && nm.IsServer ? nm.ConnectedClientsIds.Count : -1)} player={(p? p.transform.position.ToString():"none")} hours={LastEmber.Core.GameClock.TotalHours:F3} save={LastEmber.Core.SaveService.SavingDisabled} avatars:{avatars}";
