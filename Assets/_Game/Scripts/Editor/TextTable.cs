using System.Collections.Generic;
using System.IO;
using System.Linq;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Writes every English text of the game (Loc.cs and the names in the assets) into the Unity Localization table, for translators.
    /// A new language: add its locale in the Localization Tables window and fill its column.
    /// </summary>
    public static class TextTable
    {
        private const string Dir = "Assets/_Game/Localization";

        /// <summary>Every text as it should be in the table.</summary>
        public static Dictionary<string, string> Collect()
        {
            var all = new Dictionary<string, string>();
            void Add(string kind, string id, string text) { if (!string.IsNullOrWhiteSpace(text)) all[Loc.TableKey(kind, id)] = text; }
            foreach (var p in Loc.Source) all[p.Key] = p.Value;
            foreach (var p in Loc.GamepadSource) Add("pad", p.Key, p.Value);
            foreach (var p in Loc.TouchSource) Add("touch", p.Key, p.Value);
            foreach (var i in Assets<ItemDefinition>()) { Add("item", i.id, i.displayName); Add("item.text", i.id, i.description); Add("item.unknown", i.id, i.unknownName); }
            foreach (var r in Assets<RecipeDefinition>()) { Add("recipe", r.id, r.displayName); Add("recipe.idea", r.id, r.idea); }
            foreach (var a in Assets<AnimalDefinition>()) Add("animal", a.id, a.displayName);
            foreach (var f in Assets<FishDefinition>()) Add("fish", f.id, f.displayName);
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs" }))
                foreach (var h in AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)).GetComponentsInChildren<Harvestable>(true))
                    Add("plant", h.displayName, h.displayName);
            return all;
        }

        private static IEnumerable<T> Assets<T>() where T : Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/_Game" }).Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g)));

        public static StringTable English()
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(Loc.Table);
            return collection == null ? null : collection.GetTable("en") as StringTable;
        }

        [MenuItem("Tools/Last Ember/Update Text Table")]
        public static void Export()
        {
            Directory.CreateDirectory(Dir);
            if (LocalizationEditorSettings.ActiveLocalizationSettings == null)
            {
                var settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                AssetDatabase.CreateAsset(settings, Dir + "/LocalizationSettings.asset");
                LocalizationEditorSettings.ActiveLocalizationSettings = settings;
            }
            if (LocalizationEditorSettings.GetLocale("en") == null)
            {
                var locale = Locale.CreateLocale("en");
                AssetDatabase.CreateAsset(locale, Dir + "/en.asset");
                LocalizationEditorSettings.AddLocale(locale);
            }
            var collection = LocalizationEditorSettings.GetStringTableCollection(Loc.Table)
                ?? LocalizationEditorSettings.CreateStringTableCollection(Loc.Table, Dir);
            var table = English() ?? (StringTable)collection.AddNewTable("en");
            var all = Collect();
            foreach (string old in collection.SharedData.Entries.Select(e => e.Key).Where(k => !all.ContainsKey(k)).ToList()) collection.RemoveEntry(old);
            foreach (var p in all) table.AddEntry(p.Key, p.Value);
            EditorUtility.SetDirty(table); EditorUtility.SetDirty(collection.SharedData); EditorUtility.SetDirty(collection);
            AssetDatabase.SaveAssets();
            Debug.Log($"[LastEmber] Text table: {all.Count} texts.");
        }
    }
}
