using UnityEngine; using LastEmber.Core; using LastEmber.UI;
public static class StartGame { public static string Go() {
 GameSession.NewGame(4242);
 var m = Object.FindObjectOfType<MainMenuUI>(); if (m==null) return "no menu";
 m.GetType().GetMethod("LoadWorld", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(m,null); return "started"; } }
