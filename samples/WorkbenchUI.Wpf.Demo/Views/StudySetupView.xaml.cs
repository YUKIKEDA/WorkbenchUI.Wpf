using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using WorkbenchUI.Wpf.Controls;

namespace WorkbenchUI.Wpf.Demo.Views;

/// <summary>Pre-processing study setup view configuring geometry input, material, load, and allowable stress limits.</summary>
public partial class StudySetupView : UserControl, INotifyPropertyChanged
{
    private bool _suppressNotifications;
    private double? _nominalLoadValue = ShellScenes.NominalStress;

    public StudySetupView()
    {
        InitializeComponent();
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Occurs when any study parameter changes and downstream results become stale.</summary>
    public event EventHandler? ParametersChanged;

    /// <summary>Occurs when the user clicks Run Structural Solve.</summary>
    public event EventHandler? SolveRequested;

    /// <summary>Gets or sets the bound nominal tensile load [MPa].</summary>
    public double? NominalLoadValue
    {
        get => _nominalLoadValue;
        set
        {
            if (_nominalLoadValue == value)
            {
                return;
            }

            _nominalLoadValue = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NominalLoadValue)));
            NotifyParametersChanged();
        }
    }

    /// <summary>Gets the configured far-field nominal tensile load [MPa].</summary>
    public double NominalStress =>
        NominalLoadValue is { } v && double.IsFinite(v) && v > 0 ? v : ShellScenes.NominalStress;

    /// <summary>Gets the configured upper allowable / yield stress limit [MPa].</summary>
    public double AllowableStressMax =>
        AllowableRangeBox.UpperValue is { } v && double.IsFinite(v) && v > 0 ? v : 350.0;

    /// <summary>Gets the display name of the selected structural material.</summary>
    public string SelectedMaterialName =>
        (MaterialCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Steel SS400 (Yield 350 MPa)";

    /// <summary>Gets the optional imported CAD/mesh path.</summary>
    public string? ImportedFilePath => CadDropZone.SelectedPath;

    /// <summary>Updates <see cref="NominalLoadBox"/> programmatically without triggering a duplicate stale notification.</summary>
    public void SetNominalStress(double nominalStress)
    {
        if (!double.IsFinite(nominalStress))
        {
            return;
        }

        _suppressNotifications = true;
        try
        {
            NominalLoadValue = Math.Clamp(nominalStress, NominalLoadBox.Minimum, NominalLoadBox.Maximum);
        }
        finally
        {
            _suppressNotifications = false;
        }
    }

    private void OnCadFilesDropped(object? sender, FilesDroppedEventArgs e)
    {
        if (e.Paths.Count > 0)
        {
            GeometrySummaryText.Text = $"Loaded input file: {Path.GetFileName(e.Paths[0])} (mapped to parametric Kirsch plate study)";
        }

        NotifyParametersChanged();
    }

    private void OnMaterialChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        if (MaterialCombo.SelectedItem is ComboBoxItem { Tag: string rawTag } &&
            double.TryParse(rawTag, NumberStyles.Float, CultureInfo.InvariantCulture, out var yieldMpa))
        {
            _suppressNotifications = true;
            try
            {
                AllowableRangeBox.UpperValue = yieldMpa;
            }
            finally
            {
                _suppressNotifications = false;
            }
        }

        NotifyParametersChanged();
    }

    private void OnAllowableRangeChanged(object sender, RoutedEventArgs e)
    {
        if (IsLoaded)
        {
            NotifyParametersChanged();
        }
    }

    private void OnRunSolveClick(object sender, RoutedEventArgs e) =>
        SolveRequested?.Invoke(this, EventArgs.Empty);

    private void OnResetDefaultsClick(object sender, RoutedEventArgs e)
    {
        _suppressNotifications = true;
        try
        {
            CadDropZone.Clear();
            GeometrySummaryText.Text = "Active assembly: PlateWithHole_Kirsch.step (Plate with Hole + Cylindrical Boss)";
            MaterialCombo.SelectedIndex = 0;
            NominalLoadValue = ShellScenes.NominalStress;
            AllowableRangeBox.LowerValue = 0.0;
            AllowableRangeBox.UpperValue = 350.0;
        }
        finally
        {
            _suppressNotifications = false;
        }

        NotifyParametersChanged();
    }

    private void NotifyParametersChanged()
    {
        if (!_suppressNotifications)
        {
            ParametersChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
