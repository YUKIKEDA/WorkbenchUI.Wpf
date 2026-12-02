using System.Windows;
using AvalonDock.Layout;
using WorkbenchUI.Wpf.Controls;
using WorkbenchUI.Wpf.Demo.Views;
using WorkbenchUI.Wpf.Theming;

namespace WorkbenchUI.Wpf.Demo.Tests.Workflow;

public class StudyWorkflowTests
{
    [Fact]
    public void ShellScenes_ParameterizedKirschAndCantileverSpectra_ComputeExpectedPhysics()
    {
        var scene200 = ShellScenes.CreateStaticScene(200.0);
        Assert.NotNull(scene200.Plate.ScalarValues);
        var maxStress = scene200.Plate.ScalarValues!.Max();
        Assert.InRange(maxStress, 580.0, 620.0); // Kirsch SCF ≈ 3.0 × 200 MPa = 600 MPa

        var directScalars = ShellScenes.ComputeKirschScalars(200.0);
        Assert.Equal(scene200.Plate.ScalarValues.Length, directScalars.Length);
        Assert.Equal(maxStress, directScalars.Max(), precision: 6);

        var (time, tip) = ShellScenes.ComputeCantileverTipHistory();
        Assert.Equal(ShellScenes.TransientFrameCount, time.Length);
        Assert.Equal(ShellScenes.TransientFrameCount, tip.Length);
        Assert.All(tip, v => Assert.True(double.IsFinite(v)));

        var (freqs, mag, phase) = ShellScenes.ComputeCantileverFrf();
        Assert.Equal(300, freqs.Length);
        Assert.Equal(300, mag.Length);
        Assert.Equal(300, phase.Length);
        Assert.All(mag, v => Assert.True(double.IsFinite(v) && v >= 0));
    }

    private static void RunWithDemoResources(Action action)
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            var demoStyles = new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/WorkbenchUI.Wpf.Demo;component/Styles/DemoStyles.xaml", UriKind.Absolute),
            };
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            Application.Current.Resources.MergedDictionaries.Add(demoStyles);
            try
            {
                action();
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(demoStyles);
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void WorkflowViews_InstantiateAndRecalculateEndToEnd()
    {
        RunWithDemoResources(() =>
        {
            var setup = new StudySetupView();
            Assert.Equal(ShellScenes.NominalStress, setup.NominalStress);
            Assert.Equal(350.0, setup.AllowableStressMax);

            setup.SetNominalStress(150.0);
            Assert.Equal(150.0, setup.NominalStress);

            var monitor = new SolverMonitorView();
            monitor.ResetConvergenceTraces();
            monitor.DisplacementResidual.Append(0.5);
            monitor.ForceResidual.Append(1.2);
            monitor.UpdateStressDistribution(ShellScenes.ComputeKirschScalars(150.0));
            monitor.SetSolvingState(false, "Converged (150 MPa)");

            var matrix = new ResultsMatrixView();
            // At 100 MPa / 350 MPa allowable -> Gust Peak 1.2x yields SF = 350 / 360 = 0.97 (< 1.25 warning).
            Assert.True(matrix.MinSafetyFactor < 1.25);
            Assert.True(matrix.MarginWarningBar.IsOpen);

            // Raising allowable stress to Titanium 880 MPa clears the low-margin warning.
            matrix.Recalculate(100.0, 880.0, solved: true);
            Assert.True(matrix.MinSafetyFactor >= 2.0);
            Assert.False(matrix.MarginWarningBar.IsOpen);

            matrix.MarkStale();
            var rows = Assert.IsAssignableFrom<IEnumerable<ResultsMatrixView.LoadCaseResult>>(matrix.MatrixGrid.ItemsSource).ToList();
            Assert.All(rows, r => Assert.Equal(ResultsMatrixView.CaseStatus.Stale, r.Status));

            // Toggling Active while stale preserves stale summary message.
            rows[0].IsActive = false;
            Assert.Contains("run Solve", matrix.SummaryText.Text);
            rows[0].IsActive = true;

            // Extreme overload producing SF == 0.00x MUST still be flagged Critical.
            matrix.Recalculate(500.0, 1.0, solved: true);
            Assert.Equal(0.0, matrix.MinSafetyFactor);
            Assert.True(rows[1].IsCritical);
            Assert.Equal(ResultsMatrixView.CaseStatus.Critical, rows[1].Status);
            Assert.True(matrix.MarginWarningBar.IsOpen);

            // Disabling all active load cases avoids Infinityx and closes warning banner.
            foreach (var r in rows)
            {
                r.IsActive = false;
            }
            Assert.True(double.IsNaN(matrix.MinSafetyFactor));
            Assert.False(matrix.MarginWarningBar.IsOpen);

            // Switching material to Aluminum (215 MPa) when LowerValue is 400 avoids AutoOrder inversion.
            setup.AllowableRangeBox.LowerValue = 400.0;
            setup.MaterialCombo.SelectedIndex = 1;
            Assert.Equal(0.0, setup.AllowableRangeBox.LowerValue);
            Assert.Equal(215.0, setup.AllowableRangeBox.UpperValue);
            Assert.Equal(215.0, setup.AllowableStressMax);
        });
    }

    [Fact]
    public void DockingShellWindow_ConstructsMeasuresAndValidatesWorkflowGuards()
    {
        RunWithDemoResources(() =>
        {
            var shell = new DockingShellWindow();
            shell.ApplyTemplate();
            shell.Measure(new Size(1280, 800));
            shell.Arrange(new Rect(0, 0, 1280, 800));
            shell.UpdateLayout();

            Assert.NotNull(shell.SetupView);
            Assert.NotNull(shell.MonitorView);
            Assert.NotNull(shell.ResultsView);

            // Starter suggestions are visible when chat starts empty, and workflow docs cannot be closed.
            Assert.False(shell.AssistantChat.HasMessages);
            Assert.Equal(ProcessChapterState.Completed, shell.RailResults3DItem.State);
            var docs = shell.Dock.Layout.Descendents().OfType<LayoutDocument>().ToList();
            Assert.Equal(5, docs.Count);
            Assert.All(docs, d => Assert.False(d.CanClose));

            // REPL rejects invalid inputs without mutating state.
            var initialLoad = shell.SetupView.NominalStress;
            var initialTheme = ThemeManager.CurrentTheme;
            shell.ExecuteReplCommandAsync("load NaN").GetAwaiter().GetResult();
            shell.ExecuteReplCommandAsync("load -10").GetAwaiter().GetResult();
            shell.ExecuteReplCommandAsync("section invalid").GetAwaiter().GetResult();
            shell.ExecuteReplCommandAsync("theme blue").GetAwaiter().GetResult();

            Assert.Equal(initialLoad, shell.SetupView.NominalStress);
            Assert.Equal(initialTheme, ThemeManager.CurrentTheme);
            Assert.Equal(4, shell.ReplConsole.Entries!.Count(e => e.Kind == CommandConsoleEntryKind.Error));

            shell.Close();
        });
    }
}
