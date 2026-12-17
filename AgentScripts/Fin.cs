using UnityEngine; using LastEmber.UI;
public static class FinGame { public static string Go() {
 var c = Object.FindObjectOfType<CharacterCreator>(); if (c==null) return "no creator";
 c.GetType().GetMethod("Finish", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(c,null); return "done"; } }
