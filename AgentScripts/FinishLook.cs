var asm = System.Linq.Enumerable.First(System.AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name == "LastEmber.Runtime");
var T=asm.GetType("LastEmber.UI.CharacterCreator"); var c=UnityEngine.Object.FindFirstObjectByType(T);
if(c==null) return "no creator";
T.GetMethod("Finish",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(c,null); return "done";
