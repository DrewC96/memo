using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Foundation.Collections;

namespace Memo
{
    public sealed partial class EngineCanvas : UserControl
    {
        private readonly MemoEngine.Class engine = new();
        public EngineCanvas()
        {
            InitializeComponent();
            Panel.Loaded += (_, _) =>
            {
                engine.AttachPanel(Panel);
                ResizeEngine();
            };
            Panel.SizeChanged += (_, _) => ResizeEngine();
            Panel.CompositionScaleChanged += (_, _) => ResizeEngine();
        }

        private void ResizeEngine() =>
            engine.Resize((float)Panel.ActualWidth,
                  (float)Panel.ActualHeight,
                  Panel.CompositionScaleX);
    }
}
