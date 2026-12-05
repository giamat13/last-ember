var asm = System.Linq.Enumerable.First(System.AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name == "LastEmber.Runtime");
var menuT = asm.GetType("LastEmber.UI.MainMenuUI"); var coopT = asm.GetType("LastEmber.Net.CoopSession");
var F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
var menu = UnityEngine.Object.FindFirstObjectByType(menuT);
var coop = menuT.GetProperty("Coop", F).GetValue(menu);
var task = (System.Threading.Tasks.Task)coopT.GetMethod("FindPublic").Invoke(coop, null);
await task;
var list = (System.Collections.IEnumerable)task.GetType().GetProperty("Result").GetValue(task);
string id = null, names = "";
foreach (object s in list) { var t = s.GetType(); string n = (string)t.GetProperty("Name").GetValue(s); names += n + ","; if (n == "Coop Test") id = (string)t.GetProperty("Id").GetValue(s); }
if (id == null) return "not found: " + names;
menuT.GetMethod("JoinPublic", F).Invoke(menu, new object[]{ id });
return "joining " + names;
