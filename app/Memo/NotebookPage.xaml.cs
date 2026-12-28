using System;
using System.Collections.Generic;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;
using System.Linq;
using System.Numerics;

namespace Memo
{
    public sealed partial class NotebookPage : Page
    {
        private record PageRow(Section Section, NotePage Page);
        private record AddRow(Section Section);

        // Static so the choice carries over between notebooks
        private static bool treeLayout;
        private static bool sidebarCollapsed;

        private readonly HashSet<Section> closedSections = new();
        private Notebook? notebook;
        private static readonly MemoEngine.Class engine = new();
        private bool needsRender;
        public NotebookPage()
        {
            this.InitializeComponent();

            engine.AttachPanel(InkPanel);
            System.Diagnostics.Debug.WriteLine(engine.Hello());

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
                        AddPage(a.Section);
                        break;
                }
                RebuildTree();
            });
        }

        // ---- Sections and pages ----

        private void AddSection_Click(object sender, RoutedEventArgs e)
        {
            AddSection();
            RebuildTree();
        }

        private void AddSection()
        {
            if (notebook is null) return;
            var section = new Section { Name = $"Section {notebook.Sections.Count + 1}" };
            section.Pages.Add(new NotePage());
            notebook.Sections.Add(section);
            SectionList.SelectedItem = section;
        }

        private void AddPage_Click(object sender, RoutedEventArgs e)
        {
            if (SectionList.SelectedItem is Section section) AddPage(section);
        }

        private void AddPage(Section section)
        {
            SectionList.SelectedItem = section;
            var page = new NotePage { Title = $"Page {section.Pages.Count + 1}" };
            section.Pages.Add(page);
            PageList.SelectedItem = page;
        }

        private void SectionList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var section = SectionList.SelectedItem as Section;
            PageList.ItemsSource = section?.Pages;
            PageList.SelectedIndex = (section?.Pages.Count ?? 0) > 0 ? 0 : -1;
        }

        private void PageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // NoteCanvasControl.ShowPage(PageList.SelectedItem as NotePage);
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
            // Eraser isn't in C++ yet, so ignore the eraser end
            if (!point.IsInContact || point.Properties.IsEraser) return;
            engine.AddPoint((float)point.Position.X, (float)point.Position.Y,
                            point.Properties.Pressure);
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
    }
}
