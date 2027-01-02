using System;
using System.Collections.Generic;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;
using System.Linq;
using System.Numerics;
using Microsoft.UI.Xaml.Controls.Primitives;
using System.Threading.Tasks;

namespace Memo
{
    public sealed partial class NotebookPage : Page
    {
        private record PageRow(Section Section, NotePage Page);
        private record AddRow(Section Section);

        // Static so the choice carries over between notebooks
        private static bool treeLayout;
        private static bool sidebarCollapsed;
        private bool eraserSelected;
        private bool lassoSelected;
        private readonly HashSet<Section> closedSections = new();
        private Notebook? notebook;
        private static bool notebookOpen;
        private static readonly MemoEngine.Class engine = new();
        private bool needsRender;
        private string? currentPageId;

        private static string DbPath => System.IO.Path.Combine(
            Windows.Storage.ApplicationData.Current.LocalFolder.Path, "test.db");

        // Lets the homepage read strokes before any notebook has been opened
        public static byte[] ReadPageData(string pageId)
        {
            if (!notebookOpen)
            {
                engine.OpenNotebook(DbPath);
                notebookOpen = true;
            }
            return engine.GetPageData(pageId);
        }

        private void MarkPageModified()
        {
            if (PageList.SelectedItem is NotePage page && page.Id.ToString() == currentPageId)
                page.LastModified = DateTime.Now;
        }

        public static void CloseEngine()
        {
            bool exported = notebookOpen && !SyncService.ViewOnly;
            if (exported)
                NotesExporter.ExportAll(id => engine.GetPageData(id));

            engine.CloseNotebook();
            notebookOpen = false;
            LibraryStore.Save(LibraryStore.Notebooks);
        }

        private void SaveCurrentPage()
        {
            if (currentPageId is not null) engine.SavePage(currentPageId);
        }
        public NotebookPage()
        {
            this.InitializeComponent();

            engine.AttachPanel(InkPanel);
            engine.OpenNotebook(System.IO.Path.Combine(
                Windows.Storage.ApplicationData.Current.LocalFolder.Path, "test.db"));
            notebookOpen = true;
            BuildToolTray();
            System.Diagnostics.Debug.WriteLine(engine.Hello());

            if (SyncService.ViewOnly) SyncButton.Visibility = Visibility.Collapsed;
            if (SyncService.ViewOnly) RefreshButton.Visibility = Visibility.Visible;

            // Ctrl + \  (220 is the backslash key)
            var shortcut = new KeyboardAccelerator
            {
                Key = (VirtualKey)220,
                Modifiers = VirtualKeyModifiers.Control
            };
            shortcut.Invoked += (_, args) => { ToggleSidebar(); args.Handled = true; };
            KeyboardAccelerators.Add(shortcut);
            KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += OnFrame;
            base.OnNavigatedTo(e);
            Load((Notebook)e.Parameter);
            ApplySidebar();
        }

        private void OnFrame(object? sender, object e)
        {
            if (!needsRender) return;
            needsRender = false;
            engine.Render();
            UpdateSelectionMenu();

        }

        private void Load(Notebook next)
        {
            notebook = next;
            NotebookTitle.Text = next.Name;
            ColorBar.Background = HomePage.ToBrush(next.Color);
            closedSections.Clear();
            SectionList.ItemsSource = next.Sections;

            if (next.Sections.Count == 0) AddSection();
            else SectionList.SelectedIndex = 0;

            ApplyLayout();
        }

        // ---- Top bar ----

        private void Home_Click(object sender, RoutedEventArgs e) => GoHome();

        private void GoHome()
        {
            if (Frame.CanGoBack) Frame.GoBack();
            else Frame.Navigate(typeof(HomePage));
        }

        // ---- Title bar ----

        private void TopBar_SizeChanged(object sender, SizeChangedEventArgs e) =>
            DispatcherQueue.TryEnqueue(UpdateTitleBar);

        // The top strip of the window drags it. Mark our buttons as clickable.
        private void UpdateTitleBar()
        {
            if (XamlRoot is null) return;
            var id = XamlRoot.ContentIslandEnvironment.AppWindowId;
            var window = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(id);
            double scale = XamlRoot.RasterizationScale;

            // Leave room for minimize, maximize and close
            RightTools.Margin = new Thickness(0, 0, window.TitleBar.RightInset / scale, 0);
            TopBar.UpdateLayout();

            InputNonClientPointerSource.GetForWindowId(id).SetRegionRects(
                NonClientRegionKind.Passthrough,
                new[] { Bounds(LeftTools, scale), Bounds(CenterTools, scale), Bounds(RightTools, scale) });
        }

        private static RectInt32 Bounds(FrameworkElement element, double scale)
        {
            Rect r = element.TransformToVisual(null).TransformBounds(
                new Rect(0, 0, element.ActualWidth, element.ActualHeight));
            return new RectInt32(
                (int)Math.Round(r.X * scale), (int)Math.Round(r.Y * scale),
                (int)Math.Round(r.Width * scale), (int)Math.Round(r.Height * scale));
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnFrame;
            if (XamlRoot is not null)
                InputNonClientPointerSource
                    .GetForWindowId(XamlRoot.ContentIslandEnvironment.AppWindowId)
                    .ClearRegionRects(NonClientRegionKind.Passthrough);
            LibraryStore.Save(LibraryStore.Notebooks); // keeps the new LastModified
            base.OnNavigatedFrom(e);
        }

        // ---- Header menu ----

        private void NotebookMenu_Opening(object? sender, object e)
        {
            var menu = (MenuFlyout)sender!;
            menu.Items.Clear();

            foreach (var book in HomePage.AppData.Notebooks)
            {
                var item = AddItem(menu, book.Name, "\uE82D", () => { if (book != notebook) Load(book); });
                item.Icon.Foreground = HomePage.ToBrush(book.Color); // the user's color
                if (book == notebook) item.KeyboardAcceleratorTextOverride = "\u2713";
            }

            menu.Items.Add(new MenuFlyoutSeparator());
            AddItem(menu, "New book", "\uE710", () =>
            {
                var book = new Notebook { Name = $"Notebook {HomePage.AppData.Notebooks.Count + 1}" };
                HomePage.AppData.Notebooks.Add(book);
                Load(book);
            });
            AddItem(menu, "Home", "\uE80F", GoHome);

            menu.Items.Add(new MenuFlyoutSeparator());
            var tree = AddItem(menu, "Tree layout", "\uE8FD", () =>
            {
                treeLayout = !treeLayout;
                ApplyLayout();
            });
            if (treeLayout) tree.KeyboardAcceleratorTextOverride = "\u2713";

            var collapse = AddItem(menu, "Collapse sidebar", "\uE89F", ToggleSidebar);
            collapse.KeyboardAcceleratorTextOverride = "Ctrl+\\";
        }

        private static MenuFlyoutItem AddItem(MenuFlyout menu, string text, string glyph, Action action)
        {
            var item = new MenuFlyoutItem
            {
                Text = text,
                Icon = new FontIcon { Glyph = glyph },
                MinHeight = 40
            };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
            return item;
        }

        // ---- Sidebar ----

        private void ToggleSidebar_Click(object sender, RoutedEventArgs e) => ToggleSidebar();

        private void ToggleSidebar()
        {
            sidebarCollapsed = !sidebarCollapsed;
            ApplySidebar();
        }

        private void ApplySidebar()
        {
            Sidebar.Visibility = sidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
            ExpandButton.Visibility = sidebarCollapsed ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ApplyLayout()
        {
            SplitView.Visibility = treeLayout ? Visibility.Collapsed : Visibility.Visible;
            TreeViewPanel.Visibility = treeLayout ? Visibility.Visible : Visibility.Collapsed;
            RebuildTree();
        }

        private void RebuildTree()
        {
            TreeList.Items.Clear();
            if (notebook is null) return;

            foreach (var section in notebook.Sections)
            {
                bool open = !closedSections.Contains(section);
                var header = Row($"{(open ? "⌄" : "›")}  {section.Name}", section, 12);
                header.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
                TreeList.Items.Add(header);
                if (!open) continue;

                foreach (var page in section.Pages)
                {
                    var row = Row(page.Title, new PageRow(section, page), 32);
                    TreeList.Items.Add(row);
                    if (page == PageList.SelectedItem) TreeList.SelectedItem = row;
                }
                var add = Row("+ New page", new AddRow(section), 32);
                add.Opacity = 0.6;
                TreeList.Items.Add(add);
            }
        }

        private static ListViewItem Row(string text, object tag, double indent) =>
            new() { Content = text, Tag = tag, Padding = new Thickness(indent, 0, 12, 0) };

        private void TreeList_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is not FrameworkElement row) return;

            // Wait for the click to finish before changing the list
            DispatcherQueue.TryEnqueue(() =>
            {
                switch (row.Tag)
                {
                    case Section section:
                        if (!closedSections.Remove(section)) closedSections.Add(section);
                        break;
                    case PageRow p:
                        SectionList.SelectedItem = p.Section;
                        PageList.SelectedItem = p.Page;
                        break;
                    case AddRow a:
                        _ = AddPageAsync(a.Section);
                        break;
                }
                RebuildTree();
            });
        }

        // ---- Sections and pages ----

        private async void AddSection_Click(object sender, RoutedEventArgs e)
        {
            if (notebook is null) return;
            var name = await PromptNameAsync("New section", $"Section {notebook.Sections.Count + 1}");
            if (name is null) return;
            AddSection(name);
            RebuildTree();
        }

        private void AddSection(string? name = null)
        {
            if (notebook is null) return;
            var section = new Section { Name = name ?? $"Section {notebook.Sections.Count + 1}" };
            section.Pages.Add(new NotePage { Title = "Page 1" });
            notebook.Sections.Add(section);
            SectionList.SelectedItem = section;
        }

        private async void AddPage_Click(object sender, RoutedEventArgs e)
        {
            if (SectionList.SelectedItem is Section section) await AddPageAsync(section);
        }

        private async Task AddPageAsync(Section section)
        {
            var title = await PromptNameAsync("New page", $"Page {section.Pages.Count + 1}");
            if (title is null) return;
            SectionList.SelectedItem = section;
            var page = new NotePage { Title = title };
            section.Pages.Add(page);
            PageList.SelectedItem = page;
            RebuildTree();
        }

        private async Task<string?> PromptNameAsync(string heading, string current)
        {
            var box = new TextBox { Text = current };
            box.SelectAll();
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = heading,
                Content = box,
                PrimaryButtonText = "OK",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary
            };
            bool ok = await dialog.ShowAsync() == ContentDialogResult.Primary;
            return ok && !string.IsNullOrWhiteSpace(box.Text) ? box.Text.Trim() : null;
        }

        private void Item_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            if (SyncService.ViewOnly) return;

            // Walk up from what was clicked to its row
            var element = e.OriginalSource as DependencyObject;
            while (element is not null and not ListViewItem)
                element = VisualTreeHelper.GetParent(element);
            if (element is not ListViewItem row) return;

            object item = row.Tag switch
            {
                PageRow p => p.Page,
                Section s => s,
                _ => ((ListView)sender).ItemFromContainer(row)
            };
            if (item is not (Section or NotePage)) return;

            var menu = new MenuFlyout();
            AddItem(menu, "Rename", "\uE8AC", () => _ = RenameAsync(item));
            AddItem(menu, "Delete", "\uE74D", () => _ = DeleteAsync(item));
            menu.ShowAt(row, e.GetPosition(row));
            e.Handled = true;
        }

        private async Task RenameAsync(object item)
        {
            if (item is Section section)
                section.Name = await PromptNameAsync("Rename section", section.Name) ?? section.Name;
            else if (item is NotePage page)
                page.Title = await PromptNameAsync("Rename page", page.Title) ?? page.Title;

            LibraryStore.Save(LibraryStore.Notebooks);
            RebuildTree();
        }

        private async Task DeleteAsync(object item)
        {
            if (notebook is null) return;
            var name = item is Section s ? s.Name : ((NotePage)item).Title;
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"Delete \"{name}\"?",
                Content = item is Section ? "This also deletes its pages." : "This deletes the page.",
                PrimaryButtonText = "Delete",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

            if (item is Section section)
            {
                notebook.Sections.Remove(section);
                if (notebook.Sections.Count == 0) AddSection();
                else if (SectionList.SelectedItem is null) SectionList.SelectedIndex = 0;
            }
            else if (item is NotePage page)
            {
                var owner = notebook.Sections.First(x => x.Pages.Contains(page));
                owner.Pages.Remove(page);
                if (owner.Pages.Count == 0) owner.Pages.Add(new NotePage { Title = "Page 1" });
                if (PageList.SelectedItem is null) PageList.SelectedIndex = 0;
            }

            LibraryStore.Save(LibraryStore.Notebooks);
            RebuildTree();
        }

        private void SectionList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var section = SectionList.SelectedItem as Section;
            PageList.ItemsSource = section?.Pages;
            PageList.SelectedIndex = (section?.Pages.Count ?? 0) > 0 ? 0 : -1;
        }

        private void PageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (PageList.SelectedItem is NotePage page)
            {
                currentPageId = page.Id.ToString();
                engine.SetPage(currentPageId);
                LibraryStore.Save(LibraryStore.Notebooks);
            }
        }

        // ---- Canvas ----
        private uint? penId;
        private readonly Dictionary<uint, Vector2> touches = new();

        private void InkPanel_SizeChanged(object sender, SizeChangedEventArgs e) => ResizeEngine();
        private void InkPanel_ScaleChanged(SwapChainPanel sender, object args) => ResizeEngine();

        private void ResizeEngine() =>
            engine.Resize((float)InkPanel.ActualWidth, (float)InkPanel.ActualHeight,
                          InkPanel.CompositionScaleX);

        private void Canvas_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            var type = e.Pointer.PointerDeviceType;
            if (type == PointerDeviceType.Mouse) return;

            var point = e.GetCurrentPoint(InkPanel);
            if (type == PointerDeviceType.Pen)
            {
                touches.Clear(); // palm rejection
                penId = e.Pointer.PointerId;
                AddInk(point);
                needsRender = true;
            }
            else if (penId is null)
            {
                touches[e.Pointer.PointerId] = ToVector(point);
            }
            InkPanel.CapturePointer(e.Pointer);
        }

        private void Canvas_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            uint id = e.Pointer.PointerId;
            if (id == penId)
            {
                var points = e.GetIntermediatePoints(InkPanel);
                for (int i = points.Count - 1; i >= 0; i--) AddInk(points[i]);
                needsRender = true;
            }
            else if (touches.ContainsKey(id))
            {
                var (oldCenter, oldSpread) = MeasureTouches();
                touches[id] = ToVector(e.GetCurrentPoint(InkPanel));
                var (center, spread) = MeasureTouches();

                if (oldSpread > 0 && spread > 0)
                    engine.Zoom(oldCenter.X, oldCenter.Y, spread / oldSpread);
                engine.PanBy(center.X - oldCenter.X, center.Y - oldCenter.Y);
                needsRender = true;
            }
        }

        private void Canvas_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            touches.Remove(e.Pointer.PointerId);
            if (e.Pointer.PointerId != penId) return;
            penId = null;
            engine.EndStroke();
            engine.LassoEnd();
            if (!lassoSelected) MarkPageModified();
            SaveCurrentPage();
            needsRender = true;
        }

        private void Canvas_PointerWheel(object sender, PointerRoutedEventArgs e)
        {
            var point = e.GetCurrentPoint(InkPanel);
            var pos = ToVector(point);
            int delta = point.Properties.MouseWheelDelta;

            if (e.KeyModifiers.HasFlag(VirtualKeyModifiers.Control))
                engine.Zoom(pos.X, pos.Y, MathF.Pow(1.1f, delta / 120f));
            else if (point.Properties.IsHorizontalMouseWheel)
                engine.PanBy(-delta * 0.5f, 0);
            else if (e.KeyModifiers.HasFlag(VirtualKeyModifiers.Shift))
                engine.PanBy(delta * 0.5f, 0);
            else
                engine.PanBy(0, delta * 0.5f);

            needsRender = true;
            e.Handled = true;
        }

        private void AddInk(PointerPoint point)
        {
            if (!point.IsInContact) return;
            if (point.Properties.IsEraser)
            {
                engine.EraseAt((float)point.Position.X, (float)point.Position.Y);
                return;
            }

            if (lassoSelected)
            {
                engine.LassoPoint((float)point.Position.X, (float)point.Position.Y);
                return;
            }

            engine.AddPoint((float)point.Position.X, (float)point.Position.Y,
                            point.Properties.Pressure, point.Timestamp);
        }

        private (Vector2 Center, float Spread) MeasureTouches()
        {
            var f = touches.Values.Take(2).ToArray();
            return f.Length == 2
                ? ((f[0] + f[1]) / 2, Vector2.Distance(f[0], f[1]))
                : (f[0], 0);
        }

        private static Vector2 ToVector(PointerPoint p) =>
            new((float)p.Position.X, (float)p.Position.Y);

        private record Tool(uint Color, bool Highlighter);

        // Static so added pens survive leaving the notebook
        private static readonly List<Tool> tools = new()
        {
            new(0xFFFFFF, false), // white
            new(0x831f20, false), // red
            new(0x963497, false), // pink
            new(0x469657, false), // green
            new(0x446797, false), // blue
            new(0xDFFF00, true)   // neon highlighter
        };

        private const string EraserIcon = "M21 21H8a2 2 0 0 1-1.42-0.587l-3.994-3.999a2 2 0 0 1 0-2.828l10-10a2 2 0 0 1 2.829 0l5.999 6a2 2 0 0 1 0 2.828L12.834 21 M5.082 11.09l8.828 8.828";
        private const string LassoIcon = "M3.704 14.467a10 8 0 1 1 3.115 2.375 M7 22a5 5 0 0 1-2-3.994 M3 16a2 2 0 1 0 4 0a2 2 0 1 0-4 0";
        private const string PenIcon = "M21.174 6.812a1 1 0 0 0-3.986-3.987L3.842 16.174a2 2 0 0 0-0.5 0.83l-1.321 4.352a0.5 0.5 0 0 0 0.623 0.622l4.353-1.32a2 2 0 0 0 0.83-0.497z M15 5l4 4";
        private const string HighlighterIcon = "M9 11l-6 6v3h9l3-3 M22 12l-4.6 4.6a2 2 0 0 1-2.8 0l-5.2-5.2a2 2 0 0 1 0-2.8L14 4";

        private void BuildToolTray()
        {
            var divider = new Border
            {
                Width = 1,
                Height = 28,
                Margin = new Thickness(6, 0, 6, 0),
                Background = Brush(0x303034)
            };

            ToolTray.Children.Insert(0, MakeButton(LassoIcon, null, "lasso"));
            ToolTray.Children.Insert(1, divider);
            ToolTray.Children.Insert(2, MakeButton(EraserIcon, null, "eraser"));

            foreach (var tool in tools) AddToTray(tool);

            // Start on the first pen
            SelectTool(ToolTray.Children.OfType<ToggleButton>().First(b => b.Tag is Tool));
        }

        private ToggleButton AddToTray(Tool tool)
        {
            var button = MakeButton(tool.Highlighter ? HighlighterIcon : PenIcon, tool.Color, tool);
            ToolTray.Children.Insert(ToolTray.Children.IndexOf(AddToolButton), button);
            return button;
        }

        private ToggleButton MakeButton(string icon, uint? color, object tag)
        {
            var path = new Microsoft.UI.Xaml.Shapes.Path
            {
                Data = (Microsoft.UI.Xaml.Media.Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper
                    .ConvertValue(typeof(Microsoft.UI.Xaml.Media.Geometry), icon),
                Stroke = Brush(0x8A8A90),
                StrokeThickness = 2,
                StrokeLineJoin = Microsoft.UI.Xaml.Media.PenLineJoin.Round,
                StrokeStartLineCap = Microsoft.UI.Xaml.Media.PenLineCap.Round,
                StrokeEndLineCap = Microsoft.UI.Xaml.Media.PenLineCap.Round
            };
            var canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(path);

            var stack = new StackPanel { Spacing = 4 };
            stack.Children.Add(new Viewbox { Width = 20, Height = 20, Child = canvas });
            if (color is uint c)
                stack.Children.Add(new Border { Width = 20, Height = 2, Background = Brush(c) });

            var button = new ToggleButton { Content = stack, Tag = tag };
            button.Click += Tool_Click;
            return button;
        }

        private static Microsoft.UI.Xaml.Media.SolidColorBrush Brush(uint rgb) =>
            new(Microsoft.UI.ColorHelper.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));

        private void Tool_Click(object sender, RoutedEventArgs e) => SelectTool((ToggleButton)sender);

        private void SelectTool(ToggleButton clicked)
        {
            foreach (var button in ToolTray.Children.OfType<ToggleButton>())
                button.IsChecked = button == clicked;

            eraserSelected = clicked.Tag as string == "eraser";
            lassoSelected = clicked.Tag as string == "lasso";
            if (clicked.Tag is Tool tool) engine.SetPen(tool.Color, tool.Highlighter);

            if (!lassoSelected)
            {
                engine.ClearSelection();
                needsRender = true;
            }
        }

        private void UpdateSelectionMenu()
        {
            var box = engine.SelectionBounds();
            if (box.Width == 0 || penId is not null)
            {
                SelectionMenu.Visibility = Visibility.Collapsed;
                return;
            }
            double left = Math.Max(0, box.X + box.Width / 2 - 22);
            double top = Math.Max(0, box.Y - 48);
            SelectionMenu.Margin = new Thickness(left, top, 0, 0);
            SelectionMenu.Visibility = Visibility.Visible;
        }

        private void DeleteSelected_Click(object sender, RoutedEventArgs e)
        {
            engine.DeleteSelected();
            MarkPageModified();
            SaveCurrentPage();
            needsRender = true;
        }

        private void AddPen_Click(object sender, RoutedEventArgs e) => AddTool(false);
        private void AddHighlighter_Click(object sender, RoutedEventArgs e) => AddTool(true);

        private void AddTool(bool highlighter)
        {
            var c = NewColor.Color;
            var tool = new Tool((uint)(c.R << 16 | c.G << 8 | c.B), highlighter);
            tools.Add(tool);
            SelectTool(AddToTray(tool));
            AddToolButton.Flyout.Hide();
        }

        public static void ImportNotes()
        {
            var db = System.IO.Path.Combine(
                Windows.Storage.ApplicationData.Current.LocalFolder.Path, "test.db");
            if (System.IO.File.Exists(db))
                System.IO.File.Copy(db, db + ".bak", true);

            engine.OpenNotebook(db);
            notebookOpen = true;
            NotesExporter.ImportAll((id, data) => engine.SetPageData(id, data));
        }

        public static Task<bool> SyncNowAsync()
        {
            if (!notebookOpen) return Task.FromResult(false);
            NotesExporter.ExportAll(id => engine.GetPageData(id));
            return SyncService.PushAsync();
        }

        private async void Sync_Click(object sender, RoutedEventArgs e)
        {
            var button = (Button)sender;
            var icon = button.Content;
            button.IsEnabled = false;

            bool ok = await SyncNowAsync();   // NotebookPage.SyncNowAsync() on the homepage

            button.Content = new FontIcon { Glyph = ok ? "\uE73E" : "\uE7BA" };
            button.IsEnabled = true;
            await System.Threading.Tasks.Task.Delay(2000);
            button.Content = icon;
        }

        public static async Task<bool> RefreshNotesAsync()
        {
            if (!notebookOpen || !await SyncService.PullAsync()) return false;
            NotesExporter.ImportAll((id, data) => engine.SetPageData(id, data));
            return true;
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            var button = (Button)sender;
            var icon = button.Content;
            button.IsEnabled = false;

            bool ok = await RefreshNotesAsync();
            if (ok)
            {
                if (SectionList.SelectedItem is null)
                    SectionList.SelectedIndex = notebook?.Sections.Count > 0 ? 0 : -1;

                if (PageList.SelectedItem is null && PageList.Items.Count > 0)
                    PageList.SelectedIndex = 0;
                else if (currentPageId is not null)
                    engine.SetPage(currentPageId);   // redraw

                RebuildTree();
            }

            button.Content = new FontIcon { Glyph = ok ? "\uE73E" : "\uE7BA" };
            button.IsEnabled = true;
            await Task.Delay(2000);
            button.Content = icon;
        }
    }
}
