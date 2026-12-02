using System.Collections.Specialized;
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
    private const string DefaultGeometrySummary =
        "Active assembly: PlateWithHole_Kirsch.step (Plate with Hole + Cylindrical Boss)";

    private bool _suppressNotifications;
    private double? _nominalLoadValue = ShellScenes.NominalStress;

    public StudySetupView()
    {
        InitializeComponent();
        if (CadDropZone.SelectedPaths is not null)
        {
            CollectionChangedEventManager.AddHandler(CadDropZone.SelectedPaths, OnCadSelectionChanged);
        }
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

    private void OnCadSelectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        var path = CadDropZone.SelectedPath;
        GeometrySummaryText.Text = string.IsNullOrWhiteSpace(path)
            ? DefaultGeometrySummary
            : $"Loaded input file: {Path.GetFileName(path)} (mapped to parametric Kirsch plate study)";

        if (!_suppressNotifications)
        {
            NotifyParametersChanged();
        }
    }

    private void OnMaterialChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AllowableRangeBox is null)
        {
            return;
        }

        if (MaterialCombo.SelectedItem is ComboBoxItem { Tag: string rawTag } &&
            double.TryParse(rawTag, NumberStyles.Float, CultureInfo.InvariantCulture, out var yieldMpa))
        {
            _suppressNotifications = true;
            try
            {
                // Adjust lower bound before setting upper bound so AutoOrder does not swap values.
                if (AllowableRangeBox.LowerValue is { } lo && lo > yieldMpa)
                {
                    AllowableRangeBox.LowerValue = 0.0;
                }

                AllowableRangeBox.UpperValue = yieldMpa;
            }
            finally
            {
                _suppressNotifications = false;
            }
        }

        if (IsLoaded)
        {
            NotifyParametersChanged();
        }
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
            GeometrySummaryText.Text = DefaultGeometrySummary;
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
