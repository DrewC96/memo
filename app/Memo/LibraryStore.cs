using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;

namespace Memo
{
    public static class LibraryStore
    {
        private static readonly string Root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Memo");
        private static readonly string LibraryPath = Path.Combine(Root, "library.json");
        private static readonly string ShelvesPath = Path.Combine(Root, "shelves.json");
        private static readonly string CollapsedPath = Path.Combine(Root, "collapsed.json");

        public static ObservableCollection<Notebook> Notebooks { get; } = Load();
        public static List<Shelf> Shelves { get; } = Read<List<Shelf>>(ShelvesPath);
        public static HashSet<string> Collapsed { get; } = Read<HashSet<string>>(CollapsedPath);

        public static void SaveShelves() => Write(ShelvesPath, Shelves);
        public static void SaveCollapsed() => Write(CollapsedPath, Collapsed);

        private static T Read<T>(string path) where T : new() =>
            File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path)) ?? new() : new();

        private static void Write<T>(string path, T value)
        {
            Directory.CreateDirectory(Root);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(value));
            File.Move(tmp, path, overwrite: true);
        }

        public static void Save(ObservableCollection<Notebook> notebooks)
        {
            Directory.CreateDirectory(Root);
            var tmp = LibraryPath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(notebooks));
            File.Move(tmp, LibraryPath, overwrite: true);
        }

        public static ObservableCollection<Notebook> Load()
        {
            if (!File.Exists(LibraryPath)) return new();

            var json = File.ReadAllText(LibraryPath);
            return JsonSerializer.Deserialize<ObservableCollection<Notebook>>(json) ?? new();
        }
    }

    public class Shelf
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Name { get; set; } = "";
        public int SortOrder { get; set; }
    }
}
