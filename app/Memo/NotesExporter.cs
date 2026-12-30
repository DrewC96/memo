using System;
using System.IO;
using System.Text.Json;
using System.Linq;

namespace Memo;

public record PageInfo(Guid NotebookId, string NotebookName, string? NotebookColor,
                       Guid SectionId, string SectionName, NotePage Page);

public static class NotesExporter
{
    public static string NotesRoot = @"C:\MemoNotes";

    public static void ExportAll(Func<string, byte[]> getPageData)
    {
        var folder = Path.Combine(NotesRoot, "pages");
        Directory.CreateDirectory(folder);

        foreach (var notebook in LibraryStore.Notebooks)
            foreach (var section in notebook.Sections)
                foreach (var page in section.Pages)
                {
                    var id = page.Id.ToString();
                    var info = new
                    {
                        NotebookId = notebook.Id,
                        NotebookName = notebook.Name,
                        NotebookColor = notebook.Color,
                        SectionId = section.Id,
                        SectionName = section.Name,
                        Page = page
                    };
                    File.WriteAllText(Path.Combine(folder, id + ".json"),
                        JsonSerializer.Serialize(info));
                    File.WriteAllBytes(Path.Combine(folder, id + ".ink"),
                        getPageData(id));
                }
    }

    public static void ImportAll(Action<string, byte[]> setPageData)
    {
        var folder = Path.Combine(NotesRoot, "pages");
        if (!Directory.Exists(folder)) return;

        foreach (var file in Directory.GetFiles(folder, "*.json"))
        {
            var info = JsonSerializer.Deserialize<PageInfo>(File.ReadAllText(file));
            var ink = Path.ChangeExtension(file, ".ink");
            if (info is null || !File.Exists(ink)) continue;

            var notebook = LibraryStore.Notebooks.FirstOrDefault(n => n.Id == info.NotebookId);
            if (notebook is null)
                LibraryStore.Notebooks.Add(notebook =
                    new Notebook { Id = info.NotebookId, Name = info.NotebookName });
            notebook.Name = info.NotebookName;
            if (info.NotebookColor is not null) notebook.Color = info.NotebookColor;

            var section = notebook.Sections.FirstOrDefault(s => s.Id == info.SectionId);
            if (section is null)
                notebook.Sections.Add(section =
                    new Section { Id = info.SectionId, Name = info.SectionName });

            section.Name = info.SectionName;

            var existing = section.Pages.FirstOrDefault(p => p.Id == info.Page.Id);
            if (existing is null) section.Pages.Add(info.Page);
            else existing.Title = info.Page.Title;

            setPageData(info.Page.Id.ToString(), File.ReadAllBytes(ink));
        }
        LibraryStore.Save(LibraryStore.Notebooks);
    }
}
