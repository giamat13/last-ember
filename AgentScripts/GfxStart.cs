// Starts (or continues) the photo world of GfxShot.cs.
var menu = UnityEngine.Object.FindFirstObjectByType<LastEmber.UI.MainMenuUI>();
if (menu == null) return "no menu";
var w = System.Linq.Enumerable.FirstOrDefault(LastEmber.Core.WorldLibrary.GetWorlds(), x => x.name == "Look Test") ?? LastEmber.Core.WorldLibrary.CreateWorld("Look Test", 777, LastEmber.Core.HumanSpecies.HomoSapiens);
typeof(LastEmber.UI.MainMenuUI).GetMethod("PlayWorld", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(menu, new object[]{ w });
return "started " + w.id;
