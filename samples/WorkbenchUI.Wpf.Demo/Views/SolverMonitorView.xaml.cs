using System.Windows;
using System.Windows.Controls;
using WorkbenchUI.Wpf.Charts;

namespace WorkbenchUI.Wpf.Demo.Views;

/// <summary>Solver convergence dashboard paired with live stress distribution, transient tip history, and structural FRF charts.</summary>
public partial class SolverMonitorView : UserControl
{
    public SolverMonitorView()
    {
        InitializeComponent();

        Convergence.SeriesSource = new[] { DisplacementResidual, ForceResidual };

        var (time, tip) = ShellScenes.ComputeCantileverTipHistory();
        TipHistory.SeriesSource = new[]
        {
            new ChartSeries { Name = "Tip w(L, t)", X = time, Y = tip },
        };

        var (freqs, mag, phase) = ShellScenes.ComputeCantileverFrf();
        ModalFrf.SeriesSource = new[]
        {
            new FrequencyResponseSeries
            {
                Name = "Tip Receptance",
                Frequencies = freqs,
                Magnitudes = mag,
                Phases = phase,
            },
        };

        // Pre-populate an initial converged trace matching initial study load.
        SeedInitialConvergence();
        UpdateStressDistribution(ShellScenes.ComputeKirschScalars(ShellScenes.NominalStress));
    }

    /// <summary>Gets the displacement residual series updated by the study solver.</summary>
    public ConvergenceSeries DisplacementResidual { get; } = new("Displacement");

    /// <summary>Gets the force residual series updated by the study solver.</summary>
    public ConvergenceSeries ForceResidual { get; } = new("Force");

    /// <summary>Occurs when the user clicks Solve inside the monitor view.</summary>
    public event EventHandler? SolveRequested;

    /// <summary>Occurs when the user clicks Stop inside the monitor view.</summary>
    public event EventHandler? StopRequested;

    /// <summary>Clears previous residual points before starting a fresh solver run.</summary>
    public void ResetConvergenceTraces()
    {
        DisplacementResidual.Clear();
        ForceResidual.Clear();
    }

    /// <summary>Updates solver button states and telemetry status badge.</summary>
    public void SetSolvingState(bool isSolving, string statusText)
    {
        SolveButton.IsEnabled = !isSolving;
        StopButton.IsEnabled = isSolving;
        StatusBadgeText.Text = statusText;
    }

    /// <summary>Refreshes the nodal stress distribution histogram from the solved mesh scalars.</summary>
    public void UpdateStressDistribution(double[] scalarValues)
    {
        StressHistogram.Values = scalarValues;
    }

    private void SeedInitialConvergence()
    {
        var disp = 1.0;
        var force = 4.5;
        for (var i = 0; i < 48; i++)
        {
            DisplacementResidual.Append(disp);
            ForceResidual.Append(force);
            disp *= 0.72;
            force *= 0.71;
        }
    }

    private void OnSolveClick(object sender, RoutedEventArgs e) =>
        SolveRequested?.Invoke(this, EventArgs.Empty);

    private void OnStopClick(object sender, RoutedEventArgs e) =>
        StopRequested?.Invoke(this, EventArgs.Empty);
}
