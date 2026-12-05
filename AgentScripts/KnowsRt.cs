var asm = System.Linq.Enumerable.First(System.AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name == "LastEmber.Runtime");
var known=(System.Collections.Generic.IEnumerable<string>)asm.GetType("LastEmber.Crafting.ItemKnowledge").GetProperty("Known").GetValue(null);
return "knows test_secret: "+System.Linq.Enumerable.Contains(known,"test_secret");
