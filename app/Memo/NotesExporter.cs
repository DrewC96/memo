using System;
using System.IO;
using System.Text.Json;

namespace Memo;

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
}
