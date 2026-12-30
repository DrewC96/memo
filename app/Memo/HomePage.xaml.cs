using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Numerics;

namespace Memo
{
    public sealed partial class HomePage : Page
    {
        public ObservableCollection<NotePage> RecentPages { get; } = new();

        public HomePage()
        {
            this.InitializeComponent();
            NotebookGrid.ItemsSource = AppData.Notebooks;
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
                .SelectMany(n => n.Sections)
                .SelectMany(s => s.Pages)
                .OrderByDescending(p => p.LastModified)
                .Take(10);

            RecentPages.Clear();
            foreach (var p in recent) RecentPages.Add(p);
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

        private void NotebookGrid_ItemClick(object sender, ItemClickEventArgs e)
        {
            Frame.Navigate(typeof(NotebookPage), e.ClickedItem);
        }

        private void NewNotebook_Click(object sender, RoutedEventArgs e)
        {
            AppData.Notebooks.Add(new Notebook { Name = $"Notebook {AppData.Notebooks.Count + 1}" });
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
}
