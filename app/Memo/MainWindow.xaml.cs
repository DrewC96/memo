using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Memo
{
    public sealed partial class MainWindow : Window
    {
        public MainWindow()
        {
            this.InitializeComponent();

            ExtendsContentIntoTitleBar = true;

            // Keep the minimize/maximize/close buttons readable on dark
            var titleBar = AppWindow.TitleBar;
            titleBar.PreferredHeightOption = TitleBarHeightOption.Tall; // 48, same as our top bar
            titleBar.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.ButtonForegroundColor = Microsoft.UI.Colors.White;

            SyncService.Pull();
            NotebookPage.ImportNotes();

            RootFrame.Navigate(typeof(HomePage));
            Closed += (_, _) => NotebookPage.CloseEngine();
            Closed += (_, _) => LibraryStore.Save(LibraryStore.Notebooks);
        }
    }
}
