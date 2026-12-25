using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace LastEmber.Crafting
{
    /// <summary>
    /// Items and recipes that an update added, until the player looks at them. Found by itself: whatever is in the game
    /// now and was not there in the last run. A first install has nothing new. Kept per computer, not per world.
    /// </summary>
    public static class NewThings
    {
        [Serializable]
        public class Memory
        {
            public List<string> known = new List<string>();
            public List<string> fresh = new List<string>();
        }

        private const string MarkedKey = "le.newmarks";
        private static Memory memory;

        // the editor is always ahead of the installed game, so it remembers apart
        private static string Location => Path.Combine(Application.persistentDataPath, Application.isEditor ? "things-editor.json" : "things.json");

        /// <summary>Whether to show the marks at all.</summary>
        public static bool Marked
        {
            get => PlayerPrefs.GetInt(MarkedKey, 0) == 1;
            set { PlayerPrefs.SetInt(MarkedKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static bool IsNew(ItemDefinition item) => Marked && Fresh(Key(item));
        public static bool IsNew(RecipeDefinition recipe) => Marked && Fresh(Key(recipe));
        public static void Seen(ItemDefinition item) => Forget(Key(item));
        public static void Seen(RecipeDefinition recipe) => Forget(Key(recipe));

        private static string Key(ItemDefinition item) => "item:" + item.id;
        private static string Key(RecipeDefinition recipe) => "recipe:" + recipe.id;
        private static bool Fresh(string key) => memory != null && memory.fresh.Contains(key);

        private static void Forget(string key)
        {
            if (memory != null && memory.fresh.Remove(key)) Write();
        }

        /// <summary>Once a run, also with the marks off, so turning them on later shows the right things.</summary>
        public static void Learn(ItemDatabase database)
        {
            if (memory != null || database == null) return;
            Memory old = null;
            try { if (File.Exists(Location)) old = JsonUtility.FromJson<Memory>(File.ReadAllText(Location)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { Debug.LogWarning("[LastEmber] New marks start over: " + e.Message); }
            memory = Compare(old, database.items.Where(i => i != null).Select(Key).Concat(database.recipes.Where(r => r != null).Select(Key)));
            Write();
        }

        public static Memory Compare(Memory old, IEnumerable<string> now)
        {
            var known = now.Distinct().ToList();
            if (old == null || old.known.Count == 0) return new Memory { known = known };
            var before = new HashSet<string>(old.known);
            var fresh = new HashSet<string>(old.fresh);
            return new Memory { known = known, fresh = known.Where(k => !before.Contains(k) || fresh.Contains(k)).ToList() };
        }

        private static void Write()
        {
            try { File.WriteAllText(Location, JsonUtility.ToJson(memory)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("[LastEmber] New marks not saved: " + e.Message); }
        }
    }
}
