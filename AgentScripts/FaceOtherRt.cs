var asm = System.Linq.Enumerable.First(System.AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name == "LastEmber.Runtime");
var avT = asm.GetType("LastEmber.Net.CoopAvatar");
var ctxT = asm.GetType("LastEmber.Player.PlayerContext"); var local = (UnityEngine.Component)ctxT.GetProperty("Local").GetValue(null);
UnityEngine.Transform other = null;
foreach (UnityEngine.Component a in UnityEngine.Object.FindObjectsByType(avT, UnityEngine.FindObjectsSortMode.None)) if (a.transform.GetChild(0).gameObject.activeSelf) other = a.transform;
if (other == null || local == null) return "no other";
var d = other.position - local.transform.position; d.y = 0;
var motor = ctxT.GetProperty("Motor").GetValue(local);
if (d.magnitude < 3f) { var p = other.position - d.normalized * 3.5f; motor.GetType().GetMethod("Teleport").Invoke(motor, new object[]{ p }); d = other.position - p; d.y = 0; }
local.transform.rotation = UnityEngine.Quaternion.LookRotation(d.normalized);
var look = ctxT.GetProperty("Look").GetValue(local); look.GetType().GetProperty("Pitch").SetValue(look, 6f);
return "facing " + d.magnitude;
