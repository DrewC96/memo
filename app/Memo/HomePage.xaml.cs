using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Numerics;

namespace Memo
{
    public sealed partial class HomePage : Page
    {
        public ObservableCollection<RecentPage> RecentPages { get; } = new();

        public HomePage()
        {
            this.InitializeComponent();
            RefreshShelves();
            RefreshRecentPages();

            if (SyncService.ViewOnly)
            {
                SyncButton.Visibility = Visibility.Collapsed;
                RefreshButton.Visibility = Visibility.Visible;
            }
        }

        private void RefreshRecentPages()
        {
            var recent = AppData.Notebooks
                .SelectMany(n => n.Sections
                    .SelectMany(s => s.Pages)
                    .Select(p => new RecentPage(p, n.Name, n.Color)))
                .OrderByDescending(r => r.Note.LastModified)
                .Take(10);

            RecentPages.Clear();
            foreach (var r in recent)
            {
                r.Thumbnail = PageThumbnail.Create(r.Note.Id.ToString());
                RecentPages.Add(r);
            }
        }

        public static string FormatDate(DateTime d)
        {
            var age = DateTime.Now - d;
            if (age.TotalMinutes < 1) return "Just now";
            if (age.TotalHours < 1) return $"{(int)age.TotalMinutes}m ago";
            if (age.TotalDays < 1) return $"{(int)age.TotalHours}h ago";
            return d.ToString("MMM d");
        }

        public static string FormatSectionCount(int count) =>
            count == 1 ? "1 section" : $"{count} sections";

        private void RefreshShelves()
        {
            var shelves = LibraryStore.Shelves.OrderBy(s => s.SortOrder).ToList();
            var ids = shelves.Select(s => s.Id).ToHashSet();

            var groups = shelves.Select(s => MakeGroup(s.Id, s.Name,
                AppData.Notebooks.Where(n => n.ShelfId == s.Id))).ToList();

            // Anything without a (still existing) shelf goes at the bottom
            var loose = AppData.Notebooks
                .Where(n => n.ShelfId == null || !ids.Contains(n.ShelfId)).ToList();
            if (loose.Count > 0 || shelves.Count == 0)
                groups.Add(MakeGroup(null, shelves.Count == 0 ? "My notebooks" : "Unsorted", loose));

            ShelfList.ItemsSource = groups;
        }

        private static ShelfGroup MakeGroup(string? id, string name, IEnumerable<Notebook> notebooks)
        {
            var items = notebooks.Cast<object>().ToList();
            items.Add(new NewNotebookTile(id));
            return new ShelfGroup(id, name, items, !LibraryStore.Collapsed.Contains(id ?? ""));
        }

        private void NotebookGrid_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is NewNotebookTile tile) AddNotebook(tile.ShelfId);
            else Frame.Navigate(typeof(NotebookPage), e.ClickedItem);
        }

        private void NewNotebook_Click(object sender, RoutedEventArgs e) => AddNotebook(null);

        private void AddNotebook(string? shelfId)
        {
            AppData.Notebooks.Add(new Notebook
            {
                Name = $"Notebook {AppData.Notebooks.Count + 1}",
                ShelfId = shelfId
            });
            LibraryStore.Save(LibraryStore.Notebooks);
            RefreshShelves();
        }

        private async System.Threading.Tasks.Task<string?> PromptNameAsync(string title, string current)
        {
            var box = new TextBox { Text = current, PlaceholderText = "e.g. Spring 2027" };
            box.SelectAll();
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = title,
                Content = box,
                PrimaryButtonText = "Save",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary
            };

            return await dialog.ShowAsync() == ContentDialogResult.Primary
                && !string.IsNullOrWhiteSpace(box.Text) ? box.Text.Trim() : null;
        }

        private static Shelf ShelfFor(object sender)
        {
            var group = (ShelfGroup)((FrameworkElement)sender).Tag;
            return LibraryStore.Shelves.First(s => s.Id == group.Id);
        }

        private void SaveAndRefreshShelves()
        {
            LibraryStore.SaveShelves();
            RefreshShelves();
        }

        private async void NewShelf_Click(object sender, RoutedEventArgs e)
        {
            var name = await PromptNameAsync("New shelf", "");
            if (name == null) return;

            // New shelves go on top, so the newest semester is first
            var top = LibraryStore.Shelves.Select(s => s.SortOrder).DefaultIfEmpty(0).Min();
            LibraryStore.Shelves.Add(new Shelf { Name = name, SortOrder = top - 1 });
            SaveAndRefreshShelves();
        }

        private async void RenameShelf_Click(object sender, RoutedEventArgs e)
        {
            var shelf = ShelfFor(sender);
            var name = await PromptNameAsync("Rename shelf", shelf.Name);
            if (name == null) return;

            shelf.Name = name;
            SaveAndRefreshShelves();
        }

        private void ShelfUp_Click(object sender, RoutedEventArgs e) => MoveShelf(ShelfFor(sender), -1);

        private void ShelfDown_Click(object sender, RoutedEventArgs e) => MoveShelf(ShelfFor(sender), 1);

        private void MoveShelf(Shelf shelf, int step)
        {
            var ordered = LibraryStore.Shelves.OrderBy(s => s.SortOrder).ToList();
            int from = ordered.IndexOf(shelf), to = from + step;
            if (to < 0 || to >= ordered.Count) return;

            (ordered[from], ordered[to]) = (ordered[to], ordered[from]);
            for (int i = 0; i < ordered.Count; i++) ordered[i].SortOrder = i;
            SaveAndRefreshShelves();
        }

        private void DeleteShelf_Click(object sender, RoutedEventArgs e)
        {
            var shelf = ShelfFor(sender);
            foreach (var n in AppData.Notebooks.Where(n => n.ShelfId == shelf.Id)) n.ShelfId = null;
            LibraryStore.Shelves.Remove(shelf);
            LibraryStore.Save(LibraryStore.Notebooks);
            SaveAndRefreshShelves();
        }

        private void ToggleShelf_Click(object sender, RoutedEventArgs e)
        {
            var key = ((ShelfGroup)((FrameworkElement)sender).Tag).Id ?? "";
            if (!LibraryStore.Collapsed.Remove(key)) LibraryStore.Collapsed.Add(key);
            LibraryStore.SaveCollapsed();
            RefreshShelves();
        }

        private async void MoveNotebook_Click(object sender, RoutedEventArgs e)
        {
            var notebook = (Notebook)((FrameworkElement)sender).Tag;
            var shelves = LibraryStore.Shelves.OrderBy(s => s.SortOrder).ToList();

            var picker = new ComboBox { MinWidth = 240 };
            picker.Items.Add("Unsorted");
            foreach (var s in shelves) picker.Items.Add(s.Name);
            picker.SelectedIndex = shelves.FindIndex(s => s.Id == notebook.ShelfId) + 1;

            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"Move \"{notebook.Name}\"",
                Content = picker,
                PrimaryButtonText = "Move",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary
            };

            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

            notebook.ShelfId = picker.SelectedIndex > 0 ? shelves[picker.SelectedIndex - 1].Id : null;
            LibraryStore.Save(LibraryStore.Notebooks);
            RefreshShelves();
        }

        private void NewNotebookButton_PointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            ((UIElement)sender).Translation = new Vector3(0, -3, 0);
        }

        private void NewNotebookButton_PointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            ((UIElement)sender).Translation = Vector3.Zero;
        }

        private async void DeleteNotebook_Click(object sender, RoutedEventArgs e)
        {
            var notebook = (Notebook)((FrameworkElement)sender).Tag;

            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"Delete \"{notebook.Name}\"?",
                Content = "This removes the notebook and all its sections.",
                PrimaryButtonText = "Delete",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close
            };

            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            {
                AppData.Notebooks.Remove(notebook); // your ObservableCollection
                RefreshRecentPages(); // refresh the recent pages after deletion
                RefreshShelves();
                LibraryStore.Save(LibraryStore.Notebooks);
            }
        }

        private static readonly string[] CoverColors =
        {
            "#3F6B4F", "#2F6F73", "#2E5A88", "#3D4A8A", "#664A86",
            "#8A3F64", "#9B3D3D", "#A65A2E", "#7A5C43", "#4A5058"
        };

        public static SolidColorBrush ToBrush(string hex)
        {
            var v = Convert.ToUInt32(hex.TrimStart('#'), 16);
            return new SolidColorBrush(Windows.UI.Color.FromArgb(
                255, (byte)(v >> 16), (byte)(v >> 8), (byte)v));
        }

        private async void ColorNotebook_Click(object sender, RoutedEventArgs e)
        {
            var notebook = (Notebook)((FrameworkElement)sender).Tag;

            var swatches = new GridView
            {
                SelectionMode = ListViewSelectionMode.Single,
                MaxWidth = 240 // wraps into two rows of five
            };
            foreach (var hex in CoverColors)
            {
                swatches.Items.Add(new Border
                {
                    Width = 40,
                    Height = 40,
                    CornerRadius = new CornerRadius(4),
                    Background = ToBrush(hex),
                    Tag = hex
                });
            }
            swatches.SelectedIndex = Array.IndexOf(CoverColors, notebook.Color);

            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"Change color for \"{notebook.Name}\"",
                Content = swatches,
                PrimaryButtonText = "Apply",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary
            };

            if (await dialog.ShowAsync() == ContentDialogResult.Primary
                && swatches.SelectedItem is Border picked)
            {
                notebook.Color = (string)picked.Tag;
                LibraryStore.Save(LibraryStore.Notebooks);
            }
        }

        private async void RenameNotebook_Click(object sender, RoutedEventArgs e)
        {
            var notebook = (Notebook)((FrameworkElement)sender).Tag;
            var box = new TextBox { Text = notebook.Name };
            box.SelectAll();

            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Rename notebook",
                Content = box,
                PrimaryButtonText = "Rename",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary
            };

            if (await dialog.ShowAsync() == ContentDialogResult.Primary
                && !string.IsNullOrWhiteSpace(box.Text))
            {
                notebook.Name = box.Text.Trim();
                LibraryStore.Save(LibraryStore.Notebooks);
            }
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            var button = (Button)sender;
            var icon = button.Content;
            button.IsEnabled = false;

            bool ok = await NotebookPage.RefreshNotesAsync();
            RefreshShelves();
            RefreshRecentPages();

            button.Content = new FontIcon { Glyph = ok ? "\uE73E" : "\uE7BA" };
            button.IsEnabled = true;
            await System.Threading.Tasks.Task.Delay(2000);
            button.Content = icon;
        }

        private async void Sync_Click(object sender, RoutedEventArgs e)
        {
            var button = (Button)sender;
            var icon = button.Content;
            button.IsEnabled = false;

            bool ok = await NotebookPage.SyncNowAsync();
            RefreshShelves();
            RefreshRecentPages();

            button.Content = new FontIcon { Glyph = ok ? "\uE73E" : "\uE7BA" };
            button.IsEnabled = true;
            await System.Threading.Tasks.Task.Delay(2000);
            button.Content = icon;
        }

        public static class AppData
        {
            public static ObservableCollection<Notebook> Notebooks => LibraryStore.Notebooks;
        }
    }

    public class RecentPage
    {
        public RecentPage(NotePage note, string notebookName, string color)
        {
            Note = note;
            NotebookName = notebookName;
            Color = color;
        }

        public NotePage Note { get; }
        public string NotebookName { get; }
        public string Color { get; }
        public ImageSource? Thumbnail { get; set; }
    }

    public class NewNotebookTile
    {
        public NewNotebookTile(string? shelfId) => ShelfId = shelfId;
        public string? ShelfId { get; }
    }

    public class ShelfGroup
    {
        public ShelfGroup(string? id, string name, List<object> items, bool expanded)
        {
            Id = id;
            Name = name;
            Items = items;
            IsExpanded = expanded;
        }

        public string? Id { get; }
        public string Name { get; }
        public List<object> Items { get; }
        public bool IsExpanded { get; }
        public string Chevron => IsExpanded ? "\uE70D" : "\uE76C";
        public Visibility BodyVisibility => IsExpanded ? Visibility.Visible : Visibility.Collapsed;
        public Visibility MenuVisibility => Id == null ? Visibility.Collapsed : Visibility.Visible;
    }

    public partial class ShelfItemSelector : DataTemplateSelector
    {
        public DataTemplate? NotebookTemplate { get; set; }
        public DataTemplate? NewTileTemplate { get; set; }

        protected override DataTemplate SelectTemplateCore(object item) =>
            item is NewNotebookTile ? NewTileTemplate! : NotebookTemplate!;

        protected override DataTemplate SelectTemplateCore(object item, DependencyObject container) =>
            SelectTemplateCore(item);
    }
}
