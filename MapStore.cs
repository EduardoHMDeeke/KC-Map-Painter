using System;
using System.Collections.Generic;
using UnityEngine;

namespace EddsMapPainter
{
    // Saved maps. The game does not allow mods to write files, so they are kept
    // where the game keeps its settings.
    public static class MapStore
    {
        public const string LastPainting = "Last painting";
        public const int LongestName = 24;

        private const string Root = "EddsMapPainter.";
        private const string NamesKey = Root + "names";

        public static List<string> SavedNames()
        {
            string all = PlayerPrefs.GetString(NamesKey, "");
            List<string> names = new List<string>(all.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries));
            names.Sort(StringComparer.CurrentCultureIgnoreCase);
            return names;
        }

        // The name as it will be saved, or null if it cannot be used.
        public static string CleanName(string name)
        {
            name = (name ?? "").Replace("\n", " ").Replace("\r", " ").Replace("\t", " ").Trim();
            if (name.Length > LongestName) name = name.Substring(0, LongestName).Trim();
            if (name.Length == 0 || SameName(name, LastPainting)) return null;
            return name;
        }

        // The saved name that is the same apart from capital letters, or null.
        public static string Find(string name)
        {
            return SavedNames().Find(delegate(string other) { return SameName(other, name); });
        }

        private static bool SameName(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        private static string KeyFor(string name) { return Root + (name == LastPainting ? "last" : "map." + name); }

        public static bool Has(string name) { return PlayerPrefs.HasKey(KeyFor(name)); }
        public static string Load(string name) { return PlayerPrefs.GetString(KeyFor(name), ""); }

        public static void Save(string name, PaintMap map)
        {
            string old = Find(name);
            if (old != null) Remove(old);
            PlayerPrefs.SetString(KeyFor(name), MapCode.Write(map));
            if (name != LastPainting) SetNames(SavedNames(), name);
            PlayerPrefs.Save();
        }

        public static void Delete(string name)
        {
            Remove(name);
            PlayerPrefs.Save();
        }

        private static void Remove(string name)
        {
            PlayerPrefs.DeleteKey(KeyFor(name));
            List<string> names = SavedNames();
            names.Remove(name);
            SetNames(names, null);
        }

        private static void SetNames(List<string> names, string extra)
        {
            if (extra != null) names.Add(extra);
            PlayerPrefs.SetString(NamesKey, string.Join("\n", names.ToArray()));
        }
    }
}
