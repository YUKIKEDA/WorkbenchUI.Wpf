using System.Windows;
using WorkbenchUI.Wpf.Gallery.Infrastructure;
using WorkbenchUI.Wpf.Theming;

namespace WorkbenchUI.Wpf.Gallery;

public partial class App : Application
{
    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Contains("--light"))
        {
            ThemeManager.SetTheme(WorkbenchThemeVariant.Light);
        }

        if (e.Args.Contains("--smoke"))
        {
            try
            {
                var host = new MainWindow(isSmokeMode: true);
                host.ApplyTemplate();

                foreach (var descriptor in GalleryCatalog.AllNavigablePages)
                {
                    var page = descriptor.CreatePage(host);
                    if (page is FrameworkElement fe)
                    {
                        fe.ApplyTemplate();
                        fe.Measure(new Size(1280, 820));
                        fe.Arrange(new Rect(0, 0, 1280, 820));
                    }
                }

                var dockWindow = new DockingShellWindow();
                dockWindow.ApplyTemplate();
                Shutdown(0);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                Shutdown(1);
            }

            return;
        }

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();
    }
}
