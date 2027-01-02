using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using System;
using System.IO;
using System.Numerics;
using Color = Windows.UI.Color;

namespace Memo
{
    public static class PageThumbnail
    {
        // Size of the picture on the card
        private const float Width = 152, Height = 192;

        // How many page units fit across it. Smaller = more zoomed in.
        private const float RegionWidth = 400;

        public static ImageSource? Create(string pageId)
        {
            try
            {
                var image = new CanvasImageSource(CanvasDevice.GetSharedDevice(), Width, Height, 192);
                using var ds = image.CreateDrawingSession(Rgb(0x10131A)); // canvas background
                ds.Transform = Matrix3x2.CreateScale(Width / RegionWidth); // page origin = top left
                Draw(ds, NotebookPage.ReadPageData(pageId));
                return image;
            }
            catch (Exception ex)
            {
                // A bad page shouldn't take down the homepage
                System.Diagnostics.Debug.WriteLine($"Thumbnail failed: {ex.Message}");
                return null;
            }
        }

        // Must match Serialize() in Class.cpp (PageVersion 1)
        private static void Draw(CanvasDrawingSession ds, byte[] data)
        {
            using var reader = new BinaryReader(new MemoryStream(data));
            using var round = new CanvasStrokeStyle
            {
                StartCap = CanvasCapStyle.Round,
                EndCap = CanvasCapStyle.Round
            };

            if (reader.ReadUInt32() != 1) return;
            uint strokes = reader.ReadUInt32();

            for (uint i = 0; i < strokes; i++)
            {
                reader.ReadBytes(16);                       // id
                var color = Rgb(reader.ReadUInt32());
                bool highlighter = reader.ReadByte() != 0;
                reader.ReadInt64();                         // created
                reader.ReadInt64();                         // modified
                bool deleted = reader.ReadByte() != 0;
                uint count = reader.ReadUInt32();

                using var layer = highlighter ? ds.CreateLayer(0.4f) : null;
                var last = Vector2.Zero;

                for (uint p = 0; p < count; p++)
                {
                    var next = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                    float pressure = reader.ReadSingle();
                    reader.ReadUInt32();                    // time

                    // A bit thicker than on the canvas, so it survives shrinking
                    float width = highlighter ? 18f : 1.5f * (1f + 3f * pressure);
                    if (p > 0 && !deleted) ds.DrawLine(last, next, color, width, round);
                    last = next;
                }
            }
        }

        private static Color Rgb(uint v) =>
            Color.FromArgb(255, (byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }
}
