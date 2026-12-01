using System.Windows;
using WorkbenchUI.Wpf.Demo.Views;
using WorkbenchUI.Wpf.Theming;

namespace WorkbenchUI.Wpf.Demo;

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
                var shell = new DockingShellWindow();
                shell.ApplyTemplate();
                shell.Measure(new Size(1280, 800));
                shell.Arrange(new Rect(0, 0, 1280, 800));

                UserControlSmokeHelper.VerifyViews(
                    new ChartsView(),
                    new Viewport3DView(),
                    new ViewportBenchmarkView(),
                    new ViewportDeformationView(),
                    new ViewportGlyphsView(),
                    new ViewportProbeView(),
                    new ViewportSectionView(),
                    new ViewportVoxelsView());

                Shutdown(0);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                Shutdown(1);
            }

            return;
        }

        var window = new DockingShellWindow();
        MainWindow = window;
        window.Show();
    }
}

internal static class UserControlSmokeHelper
{
    internal static void VerifyViews(params FrameworkElement[] views)
    {
        foreach (var view in views)
        {
            view.ApplyTemplate();
            view.Measure(new Size(1040, 760));
            view.Arrange(new Rect(0, 0, 1040, 760));
        }
    }
}
