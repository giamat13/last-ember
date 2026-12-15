using System.Reflection;
using UnityEngine;
using LastEmber.Core;
using LastEmber.UI;
public static class CreatorShot
{
    static CharacterCreator C => Object.FindFirstObjectByType<CharacterCreator>(FindObjectsInactive.Include);
    static FieldInfo F(string n) => typeof(CharacterCreator).GetField(n, BindingFlags.NonPublic | BindingFlags.Instance);
    public static string Section(int i) { typeof(CharacterCreator).GetMethod("Select", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(C, new object[] { i }); return "ok " + C.Showing; }
    public static string Set(string field, float v)
    {
        var look = (CharacterLook)F("look").GetValue(C);
        var f = typeof(CharacterLook).GetField(field);
        if (f.FieldType == typeof(int)) f.SetValue(look, (int)v); else if (f.FieldType == typeof(bool)) f.SetValue(look, v > 0.5f); else f.SetValue(look, v);
        typeof(CharacterCreator).GetMethod("Change", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(C, new object[] { (System.Action<CharacterLook>)(l => { }) });
        return field + "=" + v;
    }
    public static string Turn(float t) { F("turn").SetValue(C, t); return "turn"; }
    public static string Random() { typeof(CharacterCreator).GetMethod("Randomize", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(C, null); return "rnd"; }
}
public static class StrengthTune
{
    public static string Set(string name, float v)
    {
        var art = LastEmber.Player.CharacterArt.Instance;
        for (int i = 0; i < art.shapeStrength.Length; i++) if (art.shapeStrength[i].shape == name) { art.shapeStrength[i].strength = v; return name + "=" + v; }
        var l = new System.Collections.Generic.List<LastEmber.Player.CharacterArt.ShapeStrength>(art.shapeStrength) { new LastEmber.Player.CharacterArt.ShapeStrength(name, v) };
        art.shapeStrength = l.ToArray(); return "added " + name;
    }
}
