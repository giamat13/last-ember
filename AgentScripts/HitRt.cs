var asm = System.Linq.Enumerable.First(System.AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name == "LastEmber.Runtime");
var cT=asm.GetType("LastEmber.Net.CoopCombat"); var hT=asm.GetType("LastEmber.AI.HitInfo");
foreach(var c in UnityEngine.Object.FindObjectsByType(cT,UnityEngine.FindObjectsSortMode.None)) if(!(bool)cT.GetProperty("IsOwner").GetValue(c)){
 var h=System.Activator.CreateInstance(hT); hT.GetField("Damage").SetValue(h,20f); cT.GetMethod("TakeHit").Invoke(c,new object[]{h}); return "hit"; }
return "no other";
