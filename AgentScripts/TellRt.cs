var asm = System.Linq.Enumerable.First(System.AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name == "LastEmber.Runtime");
var ctxT=asm.GetType("LastEmber.Player.PlayerContext"); var ctx=ctxT.GetProperty("Local").GetValue(null);
asm.GetType("LastEmber.Crafting.ItemKnowledge").GetMethod("Learn").Invoke(null,new object[]{"test_secret"});
var tT=asm.GetType("LastEmber.Net.CoopTeaching"); object other=null;
foreach(var t in UnityEngine.Object.FindObjectsByType(tT,UnityEngine.FindObjectsSortMode.None)) if(!(bool)tT.GetProperty("IsOwner").GetValue(t)) other=t;
if(other==null) return "no other";
tT.GetMethod("Interact").Invoke(other,new object[]{ctx}); return "told";
