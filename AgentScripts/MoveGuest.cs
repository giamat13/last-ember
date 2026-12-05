var asm = System.Linq.Enumerable.First(System.AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name == "LastEmber.Runtime");
var local = (UnityEngine.Component)asm.GetType("LastEmber.Player.PlayerContext").GetProperty("Local").GetValue(null);
var motor = local.GetType().GetProperty("Motor").GetValue(local);
var p = local.transform.position + new UnityEngine.Vector3(6f, 0f, 0f);
motor.GetType().GetMethod("Teleport").Invoke(motor, new object[]{ p });
return "moved to " + p;
