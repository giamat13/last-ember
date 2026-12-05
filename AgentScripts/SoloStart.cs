var menu = UnityEngine.Object.FindFirstObjectByType<LastEmber.UI.MainMenuUI>();
var w = LastEmber.Core.WorldLibrary.CreateWorld("Look Test", 777, LastEmber.Core.HumanSpecies.HomoSapiens);
typeof(LastEmber.UI.MainMenuUI).GetMethod("PlayWorld", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(menu, new object[]{ w });
return "started " + w.id;
