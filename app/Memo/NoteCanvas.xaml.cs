using System;
using System.Collections.Generic;
using System.Linq;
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
        private uint? activeId; // the pen currently writing
        private readonly Dictionary<uint, Vector2> touches = new();

        public NoteCanvas()
        {
            this.InitializeComponent();
        }

        public void ShowPage(NotePage? page)
        { 
            current = null;
            activeId = null;
            touches.Clear();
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
            if (strokes is null || type == PointerDeviceType.Mouse) return;

            var point = e.GetCurrentPoint(Surface);
            if (type == PointerDeviceType.Pen)
            {
                touches.Clear(); // the pen takes over from a resting palm
                activeId = e.Pointer.PointerId;
                current = null;
                Surface.CapturePointer(e.Pointer);
                HandlePen(point);
            }
            else if (activeId is null)
            {
                touches[e.Pointer.PointerId] = ToVector(point);
                Surface.CapturePointer(e.Pointer);
            }
        }

        private void Canvas_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            uint id = e.Pointer.PointerId;

            if (id == activeId)
            {
                // Intermediate points arrive newest first
                var points = e.GetIntermediatePoints(Surface);
                for (int i = points.Count - 1; i >= 0; i--) HandlePen(points[i]);
            }
            else if (touches.ContainsKey(id))
            {
                var (oldCenter, oldSpread) = MeasureTouches();
                touches[id] = ToVector(e.GetCurrentPoint(Surface));
                var (center, spread) = MeasureTouches();

                // Two fingers: zoom by how far apart they moved
                if (oldSpread > 0 && spread > 0) ZoomAt(oldCenter, spread / oldSpread);
                offset += center - oldCenter; // drag with one or two fingers
                Surface.Invalidate();
            }
        }

        private void Canvas_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            touches.Remove(e.Pointer.PointerId);
            if (e.Pointer.PointerId != activeId) return;
            activeId = null;
            current = null;
        }

        // Midpoint of the first two fingers, and the distance between them
        private (Vector2 Center, float Spread) MeasureTouches()
        {
            var fingers = touches.Values.Take(2).ToArray();
            return fingers.Length == 2
                ? ((fingers[0] + fingers[1]) / 2, Vector2.Distance(fingers[0], fingers[1]))
                : (fingers[0], 0);
        }

        // Keeps the spot under "center" fixed while zooming
        private void ZoomAt(Vector2 center, float factor)
        {
            var world = (center - offset) / zoom;
            zoom = Math.Clamp(zoom * factor, 0.25f, 4f);
            offset = center - world * zoom;
        }

        private void Canvas_PointerWheel(object sender, PointerRoutedEventArgs e)
        {
            var point = e.GetCurrentPoint(Surface);
            int delta = point.Properties.MouseWheelDelta;

            if (e.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Control))
            {
                ZoomAt(ToVector(point), delta > 0 ? 1.1f : 1 / 1.1f);
            }
            else if (point.Properties.IsHorizontalMouseWheel)
            {
                offset.X -= delta * 0.5f; // touchpad swipe or tilt wheel
            }
            else if (e.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Shift))
            {
                offset.X += delta * 0.5f;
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
