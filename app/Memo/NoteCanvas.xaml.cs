using System;
using System.Collections.Generic;
using System.Numerics;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Memo
{
    public sealed partial class NoteCanvas : UserControl
    {
        private record struct InkPoint(Vector2 Position, float Pressure);

        // Static so ink survives leaving the notebook (not yet saved to disk)
        private static readonly Dictionary<Guid, List<List<InkPoint>>> Pages = new();

        private readonly CanvasStrokeStyle round = new()
        {
            StartCap = CanvasCapStyle.Round,
            EndCap = CanvasCapStyle.Round
        };

        private List<List<InkPoint>>? strokes;
        private List<InkPoint>? current;
        private Vector2 offset;
        private float zoom = 1f;
        private uint? activeId;
        private Vector2 lastTouch;

        public NoteCanvas()
        {
            this.InitializeComponent();
        }

        public void ShowPage(NotePage? page)
        {
            Label.Text = page?.Title ?? "No page selected";
            current = null;
            activeId = null;
            strokes = null;
            if (page is not null && !Pages.TryGetValue(page.Id, out strokes))
                Pages[page.Id] = strokes = new();
            offset = Vector2.Zero;
            zoom = 1f;
            Surface.Invalidate();
        }

        private void Canvas_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            var type = e.Pointer.PointerDeviceType;
            // One pointer at a time; the pen takes over from a resting palm
            if (strokes is null || (activeId is not null && type != PointerDeviceType.Pen)) return;
            if (type == PointerDeviceType.Mouse) return;

            activeId = e.Pointer.PointerId;
            Surface.CapturePointer(e.Pointer);
            var point = e.GetCurrentPoint(Surface);
            lastTouch = ToVector(point);
            current = null;

            if (type == PointerDeviceType.Pen) HandlePen(point);
        }

        private void Canvas_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (e.Pointer.PointerId != activeId) return;

            if (e.Pointer.PointerDeviceType == PointerDeviceType.Pen)
            {
                // Intermediate points arrive newest first
                var points = e.GetIntermediatePoints(Surface);
                for (int i = points.Count - 1; i >= 0; i--) HandlePen(points[i]);
            }
            else
            {
                var position = ToVector(e.GetCurrentPoint(Surface));
                offset += position - lastTouch;
                lastTouch = position;
                Surface.Invalidate();
            }
        }

        private void Canvas_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (e.Pointer.PointerId != activeId) return;
            activeId = null;
            current = null;
        }

        private void Canvas_PointerWheel(object sender, PointerRoutedEventArgs e)
        {
            var point = e.GetCurrentPoint(Surface);
            int delta = point.Properties.MouseWheelDelta;

            if (e.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Control))
            {
                // Zoom around the cursor
                var cursor = ToVector(point);
                var world = (cursor - offset) / zoom;
                zoom = Math.Clamp(zoom * (delta > 0 ? 1.1f : 1 / 1.1f), 0.25f, 4f);
                offset = cursor - world * zoom;
            }
            else offset.Y += delta * 0.5f;

            Surface.Invalidate();
            e.Handled = true;
        }

        private void HandlePen(PointerPoint point)
        {
            if (strokes is null || !point.IsInContact) return;
            var world = (ToVector(point) - offset) / zoom;

            if (point.Properties.IsEraser || EraserToggle.IsChecked == true)
            {
                current = null;
                float radius = 10 / zoom;
                strokes.RemoveAll(s => s.Exists(p => Vector2.Distance(p.Position, world) < radius));
            }
            else
            {
                if (current is null) strokes.Add(current = new());
                current.Add(new InkPoint(world, point.Properties.Pressure));
            }
            Surface.Invalidate();
        }

        private void Surface_Draw(CanvasControl sender, CanvasDrawEventArgs args)
        {
            var ds = args.DrawingSession;

            // Dot grid, in screen space
            var dot = Microsoft.UI.ColorHelper.FromArgb(255, 48, 52, 62);
            float gap = 32 * zoom;
            float startX = ((offset.X % gap) + gap) % gap;
            float startY = ((offset.Y % gap) + gap) % gap;
            for (float x = startX; x < sender.ActualWidth; x += gap)
                for (float y = startY; y < sender.ActualHeight; y += gap)
                    ds.FillCircle(x, y, 1.2f, dot);

            if (strokes is null) return;
            ds.Transform = Matrix3x2.CreateScale(zoom) * Matrix3x2.CreateTranslation(offset);

            foreach (var s in strokes)
            {
                if (s.Count == 1)
                    ds.FillCircle(s[0].Position, 1.5f, Microsoft.UI.Colors.White);
                for (int i = 1; i < s.Count; i++)
                    ds.DrawLine(s[i - 1].Position, s[i].Position, Microsoft.UI.Colors.White,
                                1f + 3f * s[i].Pressure, round);
            }
        }

        private static Vector2 ToVector(PointerPoint p) =>
            new((float)p.Position.X, (float)p.Position.Y);
    }
}
