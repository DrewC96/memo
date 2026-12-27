using System;
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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
                }
            }

        public static class AppData
        {
            public static ObservableCollection<Notebook> Notebooks { get; } = new();
        }
    }
}
