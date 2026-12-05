var menu = UnityEngine.Object.FindFirstObjectByType<LastEmber.UI.MainMenuUI>();
var w = LastEmber.Core.WorldLibrary.CreateWorld("Coop Test", 12345, LastEmber.Core.HumanSpecies.HomoSapiens);
typeof(LastEmber.UI.MainMenuUI).GetMethod("HostWorld", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(menu, new object[]{ w, true });
return "started " + w.id;
