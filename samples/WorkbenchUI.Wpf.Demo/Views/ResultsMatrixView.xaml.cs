using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using WorkbenchUI.Wpf.Controls;

namespace WorkbenchUI.Wpf.Demo.Views;

/// <summary>Load-case post-processing table built on <see cref="MultiHeaderDataGrid"/>.</summary>
public partial class ResultsMatrixView : UserControl
{
    private readonly ObservableCollection<LoadCaseResult> _rows = [];
    private readonly ObservableCollection<MultiHeaderColumn> _columns = [];
    private bool _isStale;

    public ResultsMatrixView()
    {
        InitializeComponent();

        BuildColumns();
        SeedLoadCases();

        MatrixGrid.Columns = _columns;
        MatrixGrid.ItemsSource = _rows;

        Recalculate(ShellScenes.NominalStress, 350.0, solved: true);
    }

    /// <summary>Gets the maximum von Mises stress across active load cases [MPa].</summary>
    public double PeakVonMises { get; private set; }

    /// <summary>Gets the minimum safety factor across active load cases (NaN when no cases are active).</summary>
    public double MinSafetyFactor { get; private set; } = double.NaN;

    /// <summary>Marks rows as pending re-solve after upstream study parameters change.</summary>
    public void MarkStale()
    {
        _isStale = true;
        foreach (var row in _rows)
        {
            row.Status = CaseStatus.Stale;
        }

        SummaryText.Text = "Study parameters changed — run Solve to refresh stresses and margins.";
    }

    /// <summary>Recomputes scaled load-case stresses, displacements, statuses, and safety factors.</summary>
    public void Recalculate(double nominalStress, double allowableStress, bool solved)
    {
        var safeNominal = double.IsFinite(nominalStress) && nominalStress > 0 ? nominalStress : ShellScenes.NominalStress;
        var safeAllowable = double.IsFinite(allowableStress) && allowableStress > 0 ? allowableStress : 350.0;

        var scale = Math.Max(0.05, safeNominal / ShellScenes.NominalStress);
        var yield = Math.Max(1.0, safeAllowable);

        _isStale = !solved;
        foreach (var row in _rows)
        {
            row.Sigma1 = Math.Round(row.BaseSigma1 * scale, 1);
            row.Sigma2 = Math.Round(row.BaseSigma2 * scale, 1);
            row.VonMises = Math.Round(row.BaseVonMises * scale, 1);
            row.MaxDisplacement = Math.Round(row.BaseDisp * scale, 2);

            var sf = row.VonMises > 1e-6 ? yield / row.VonMises : 99.0;
            row.SafetyFactor = Math.Round(sf, 2);
            row.Status = !solved
                ? CaseStatus.Stale
                : row.IsCritical
                    ? CaseStatus.Critical
                    : CaseStatus.Pass;
        }

        RefreshSummary();
    }

    private void SeedLoadCases()
    {
        LoadCaseResult[] defaults =
        [
            new("LC-01", "Uniaxial Tension (1.0x)", 312.0, 42.0, 300.0, 0.42, true),
            new("LC-02", "Gust Peak (+1.2x)", 374.4, 50.4, 360.0, 0.51, true),
            new("LC-03", "Biaxial Thermal + Load", 338.0, 118.0, 296.4, 0.48, true),
            new("LC-04", "Preload Assembly", 142.0, 24.0, 132.5, 0.16, true),
            new("LC-05", "Off-Axis Shear (0.7x)", 218.4, -74.0, 261.2, 0.34, false),
        ];

        foreach (var row in defaults)
        {
            row.PropertyChanged += OnRowPropertyChanged;
            _rows.Add(row);
        }
    }

    private void OnRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LoadCaseResult.IsActive))
        {
            RefreshSummary();
        }
    }

    private void RefreshSummary()
    {
        var active = _rows.Where(r => r.IsActive).ToList();
        if (active.Count == 0)
        {
            PeakVonMises = 0.0;
            MinSafetyFactor = double.NaN;
            SummaryText.Text = _isStale
                ? "No active load cases selected (parameters modified — run Solve)."
                : "No active load cases selected.";
            MarginWarningBar.IsOpen = false;
            return;
        }

        PeakVonMises = active.Max(r => r.VonMises);
        MinSafetyFactor = active.Min(r => r.SafetyFactor);
        var hasCritical = active.Any(r => r.IsCritical);

        SummaryText.Text = _isStale
            ? $"Active Cases: {active.Count}/{_rows.Count} | Parameters modified — run Solve to refresh."
            : string.Create(
                CultureInfo.InvariantCulture,
                $"Active Cases: {active.Count}/{_rows.Count} | Peak σ_vM = {PeakVonMises:0.0} MPa | Min Safety = {MinSafetyFactor:0.00}x");
        MarginWarningBar.IsOpen = hasCritical;
    }

    private void BuildColumns()
    {
        var badgeTemplate = (DataTemplate)Resources["MarginBadgeTemplate"];

        var caseGroup = new MultiHeaderColumn { Header = "Load Case", IsCollapsible = false };
        caseGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "Active",
            BindingPath = nameof(LoadCaseResult.IsActive),
            Width = 54,
            MinWidth = 44,
            CanUserResize = false,
            CanUserSort = false,
        });
        caseGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "ID",
            BindingPath = nameof(LoadCaseResult.Id),
            Width = 66,
            IsReadOnly = true,
        });
        caseGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "Case",
            BindingPath = nameof(LoadCaseResult.Name),
            Width = 175,
        });
        caseGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "Status",
            BindingPath = nameof(LoadCaseResult.Status),
            Width = 96,
            IsReadOnly = true,
        });

        var principalGroup = new MultiHeaderColumn { Header = "Principal" };
        principalGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "σ_1",
            BindingPath = nameof(LoadCaseResult.Sigma1),
            StringFormat = "F1",
            TextAlignment = TextAlignment.Right,
            Width = 76,
            IsReadOnly = true,
        });
        principalGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "σ_2",
            BindingPath = nameof(LoadCaseResult.Sigma2),
            StringFormat = "F1",
            TextAlignment = TextAlignment.Right,
            Width = 76,
            IsReadOnly = true,
        });

        var stressGroup = new MultiHeaderColumn { Header = "Stress [MPa]" };
        stressGroup.Children.Add(principalGroup);
        stressGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "σ_vM",
            BindingPath = nameof(LoadCaseResult.VonMises),
            StringFormat = "F1",
            TextAlignment = TextAlignment.Right,
            Width = 82,
            IsReadOnly = true,
        });

        var marginGroup = new MultiHeaderColumn { Header = "Response & Margin" };
        marginGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "|u|_max [mm]",
            BindingPath = nameof(LoadCaseResult.MaxDisplacement),
            StringFormat = "F2",
            TextAlignment = TextAlignment.Right,
            Width = 96,
            IsReadOnly = true,
        });
        marginGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "Safety Factor",
            BindingPath = nameof(LoadCaseResult.SafetyFactor),
            SortMemberPath = nameof(LoadCaseResult.SafetyFactor),
            CellTemplate = badgeTemplate,
            Width = 96,
            IsReadOnly = true,
        });

        _columns.Add(caseGroup);
        _columns.Add(stressGroup);
        _columns.Add(marginGroup);
    }

    private void OnExpandAllClick(object sender, RoutedEventArgs e) => MatrixGrid.ExpandAllGroups();

    private void OnCollapseAllClick(object sender, RoutedEventArgs e) => MatrixGrid.CollapseAllGroups();

    private void OnClearSortClick(object sender, RoutedEventArgs e) => MatrixGrid.ClearSort();

    public enum CaseStatus
    {
        Pass,
        Critical,
        Stale,
    }

    public sealed class LoadCaseResult : INotifyPropertyChanged
    {
        private bool _isActive;
        private string _name;
        private CaseStatus _status;
        private double _sigma1;
        private double _sigma2;
        private double _vonMises;
        private double _maxDisplacement;
        private double _safetyFactor;

        internal LoadCaseResult(
            string id, string name,
            double baseSigma1, double baseSigma2, double baseVonMises, double baseDisp,
            bool isActive)
        {
            Id = id;
            _name = name;
            BaseSigma1 = baseSigma1;
            BaseSigma2 = baseSigma2;
            BaseVonMises = baseVonMises;
            BaseDisp = baseDisp;
            _isActive = isActive;
        }

        internal double BaseSigma1 { get; }
        internal double BaseSigma2 { get; }
        internal double BaseVonMises { get; }
        internal double BaseDisp { get; }

        public string Id { get; }

        public string Name
        {
            get => _name;
            set => SetField(ref _name, value);
        }

        public bool IsActive
        {
            get => _isActive;
            set => SetField(ref _isActive, value);
        }

        public CaseStatus Status
        {
            get => _status;
            set => SetField(ref _status, value);
        }

        public double Sigma1
        {
            get => _sigma1;
            set => SetField(ref _sigma1, value);
        }

        public double Sigma2
        {
            get => _sigma2;
            set => SetField(ref _sigma2, value);
        }

        public double VonMises
        {
            get => _vonMises;
            set => SetField(ref _vonMises, value);
        }

        public double MaxDisplacement
        {
            get => _maxDisplacement;
            set => SetField(ref _maxDisplacement, value);
        }

        public double SafetyFactor
        {
            get => _safetyFactor;
            set
            {
                if (SetField(ref _safetyFactor, value))
                {
                    OnPropertyChanged(nameof(IsCritical));
                }
            }
        }

        public bool IsCritical => SafetyFactor is >= 0 and < 1.25;

        public event PropertyChangedEventHandler? PropertyChanged;

        private bool SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return false;
            }

            field = value;
            OnPropertyChanged(name);
            return true;
        }

        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
