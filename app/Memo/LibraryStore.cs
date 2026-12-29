using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;

namespace Memo
{
    public static class LibraryStore
    {
        public static ObservableCollection<Notebook> Notebooks { get; } = Load();
        private static readonly string Root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Memo");
        private static readonly string LibraryPath = Path.Combine(Root, "library.json");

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
}
