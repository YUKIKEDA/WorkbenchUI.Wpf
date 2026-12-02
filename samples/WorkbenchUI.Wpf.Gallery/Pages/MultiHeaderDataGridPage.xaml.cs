using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using WorkbenchUI.Wpf.Controls;

namespace WorkbenchUI.Wpf.Gallery.Pages;

public partial class MultiHeaderDataGridPage : UserControl, INotifyPropertyChanged
{
    private readonly ObservableCollection<LoadCaseRow> _loadCases = [];
    private readonly ObservableCollection<MultiHeaderColumn> _columns = [];
    private bool _syncingSelectAll;

    public MultiHeaderDataGridPage()
    {
        InitializeComponent();

        SeedLoadCases();
        BuildEngineeringColumns();

        LoadCaseGrid.Columns = _columns;
        LoadCaseGrid.ItemsSource = _loadCases;
        SensorGrid.ItemsSource = CreateSensorRows(1000);

        UpdateSelectAllState();

        EngineeringExample.Xaml = """
            <wb:MultiHeaderDataGrid x:Name="LoadCaseGrid"
                                    Height="320"
                                    RowHeight="30"
                                    ItemsSource="{Binding LoadCases}"
                                    Columns="{Binding Columns}" />
            """;

        EngineeringExample.CSharp = """
            var stressGroup = new MultiHeaderColumn { Header = "Stress [MPa]" };
            var normalGroup = new MultiHeaderColumn { Header = "Normal" };
            normalGroup.Children.Add(new MultiHeaderColumn
            {
                Header = "σ_xx", BindingPath = "SigmaX", StringFormat = "F1", TextAlignment = TextAlignment.Right
            });
            normalGroup.Children.Add(new MultiHeaderColumn
            {
                Header = "σ_yy", BindingPath = "SigmaY", StringFormat = "F1", TextAlignment = TextAlignment.Right
            });
            stressGroup.Children.Add(normalGroup);
            stressGroup.Children.Add(new MultiHeaderColumn
            {
                Header = "σ_vM", BindingPath = "VonMises", StringFormat = "F1", TextAlignment = TextAlignment.Right
            });
            Columns.Add(stressGroup);
            """;

        XamlColumnsExample.Xaml = """
            <wb:MultiHeaderDataGrid ItemsSource="{Binding SensorRows}" IsReadOnly="True" RowHeight="26">
                <wb:MultiHeaderDataGrid.Columns>
                    <wb:MultiHeaderColumn Header="Probe ID" BindingPath="ProbeId" Width="88" />
                    <wb:MultiHeaderColumn Header="Coordinates [mm]">
                        <wb:MultiHeaderColumn Header="X" BindingPath="X" StringFormat="F1" TextAlignment="Right" Width="76" />
                        <wb:MultiHeaderColumn Header="Y" BindingPath="Y" StringFormat="F1" TextAlignment="Right" Width="76" />
                        <wb:MultiHeaderColumn Header="Z" BindingPath="Z" StringFormat="F1" TextAlignment="Right" Width="76" />
                    </wb:MultiHeaderColumn>
                </wb:MultiHeaderDataGrid.Columns>
            </wb:MultiHeaderDataGrid>
            """;
    }

    public bool? SelectAllState
    {
        get
        {
            if (_loadCases.Count == 0)
            {
                return false;
            }

            var selectedCount = _loadCases.Count(r => r.IsIncluded);
            return selectedCount == 0
                ? false
                : selectedCount == _loadCases.Count
                    ? true
                    : null;
        }
        set
        {
            if (_syncingSelectAll || !value.HasValue)
            {
                return;
            }

            _syncingSelectAll = true;
            try
            {
                foreach (var row in _loadCases)
                {
                    row.IsIncluded = value.Value;
                }
            }
            finally
            {
                _syncingSelectAll = false;
            }

            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectAllState)));
            UpdateSelectionSummary();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SeedLoadCases()
    {
        LoadCaseRow[] rows =
        [
            new("LC-01", "Cruise 1.0g Sym", SolverStatus.Converged, 112.4, 28.6, 101.3, 1.42, 2.86, true),
            new("LC-02", "Gust +2.5g Peak", SolverStatus.Converged, 294.8, 74.1, 265.2, 3.88, 1.18, true),
            new("LC-03", "Landing Impact", SolverStatus.Warning, 318.2, 82.0, 289.4, 4.15, 1.09, true),
            new("LC-04", "Thermal ΔT +120K", SolverStatus.Converged, 148.0, 91.5, 129.7, 2.04, 2.34, false),
            new("LC-05", "Hard Turn 2.0g", SolverStatus.Converged, 211.5, 53.2, 189.6, 2.91, 1.65, true),
            new("LC-06", "Emergency Brake", SolverStatus.Warning, 276.4, 67.3, 248.1, 3.44, 1.29, false),
            new("LC-07", "Preload Bolt M12", SolverStatus.Converged, 86.2, 19.4, 78.5, 0.74, 3.92, true),
            new("LC-08", "Fatigue Spectrum A", SolverStatus.Pending, 0.0, 0.0, 0.0, 0.0, 0.0, false),
        ];

        foreach (var row in rows)
        {
            row.PropertyChanged += OnLoadCaseRowChanged;
            _loadCases.Add(row);
        }
    }

    private void OnLoadCaseRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LoadCaseRow.IsIncluded) && !_syncingSelectAll)
        {
            UpdateSelectAllState();
        }
    }

    private void UpdateSelectAllState()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectAllState)));
        UpdateSelectionSummary();
    }

    private void BuildEngineeringColumns()
    {
        var selectAllTemplate = (DataTemplate)Resources["SelectAllHeaderTemplate"];
        var sfTemplate = (DataTemplate)Resources["SafetyFactorCellTemplate"];

        var caseGroup = new MultiHeaderColumn { Header = "Load Case", IsCollapsible = false };
        caseGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "Active",
            BindingPath = nameof(LoadCaseRow.IsIncluded),
            HeaderTemplate = selectAllTemplate,
            Width = 52,
            MinWidth = 44,
            CanUserResize = false,
            CanUserSort = false,
        });
        caseGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "ID",
            BindingPath = nameof(LoadCaseRow.Id),
            Width = 68,
            IsReadOnly = true,
        });
        caseGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "Name",
            BindingPath = nameof(LoadCaseRow.Name),
            Width = 148,
        });
        caseGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "Status",
            BindingPath = nameof(LoadCaseRow.Status),
            Width = 110,
        });

        var normalGroup = new MultiHeaderColumn { Header = "Normal" };
        normalGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "σ_xx",
            BindingPath = nameof(LoadCaseRow.SigmaX),
            StringFormat = "F1",
            TextAlignment = TextAlignment.Right,
            Width = 76,
        });
        normalGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "σ_yy",
            BindingPath = nameof(LoadCaseRow.SigmaY),
            StringFormat = "F1",
            TextAlignment = TextAlignment.Right,
            Width = 76,
        });

        var stressGroup = new MultiHeaderColumn { Header = "Stress [MPa]" };
        stressGroup.Children.Add(normalGroup);
        stressGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "σ_vM",
            BindingPath = nameof(LoadCaseRow.VonMises),
            StringFormat = "F1",
            TextAlignment = TextAlignment.Right,
            Width = 82,
        });

        var responseGroup = new MultiHeaderColumn { Header = "Response & Margin" };
        responseGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "|u|_max [mm]",
            BindingPath = nameof(LoadCaseRow.MaxDisplacement),
            StringFormat = "F2",
            TextAlignment = TextAlignment.Right,
            Width = 96,
        });
        responseGroup.Children.Add(new MultiHeaderColumn
        {
            Header = "Safety",
            BindingPath = nameof(LoadCaseRow.SafetyFactor),
            SortMemberPath = nameof(LoadCaseRow.SafetyFactor),
            CellTemplate = sfTemplate,
            IsReadOnly = true,
            Width = 84,
        });

        _columns.Add(caseGroup);
        _columns.Add(stressGroup);
        _columns.Add(responseGroup);
    }

    private static List<SensorRow> CreateSensorRows(int count)
    {
        var list = new List<SensorRow>(count);
        for (var i = 1; i <= count; i++)
        {
            var angle = i * 0.17;
            list.Add(new SensorRow(
                $"P-{i:0000}",
                Math.Round(100.0 * Math.Cos(angle), 1),
                Math.Round(60.0 * Math.Sin(angle), 1),
                Math.Round(0.5 * (i % 40), 1),
                Math.Round(12.5 + 3.2 * (i % 19), 2),
                Math.Round(1.8 + 0.15 * (i % 12), 2),
                Math.Round((i * 23.0) % 360.0 - 180.0, 1),
                Math.Round(140.0 + 160.0 * Math.Abs(Math.Sin(angle)), 1)));
        }

        return list;
    }

    private void LoadCaseGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        UpdateSelectionSummary();

    private void UpdateSelectionSummary()
    {
        var activeCount = _loadCases.Count(r => r.IsIncluded);
        if (LoadCaseGrid.SelectedItem is LoadCaseRow selected)
        {
            SelectionSummary.Text = $"Row: {selected.Id} ({selected.Name}) | Checked: {activeCount}/{_loadCases.Count}";
        }
        else
        {
            SelectionSummary.Text = $"Row: (none) | Checked: {activeCount}/{_loadCases.Count}";
        }
    }

    private void ExpandAll_Click(object sender, RoutedEventArgs e) => LoadCaseGrid.ExpandAllGroups();

    private void CollapseAll_Click(object sender, RoutedEventArgs e) => LoadCaseGrid.CollapseAllGroups();

    private void ClearSort_Click(object sender, RoutedEventArgs e) => LoadCaseGrid.ClearSort();

    public enum SolverStatus
    {
        Converged,
        Warning,
        Pending,
    }

    public sealed class LoadCaseRow : INotifyPropertyChanged
    {
        private string _name;
        private SolverStatus _status;
        private double _sigmaX;
        private double _sigmaY;
        private double _vonMises;
        private double _maxDisplacement;
        private double _safetyFactor;
        private bool _isIncluded;

        public LoadCaseRow(
            string id, string name, SolverStatus status,
            double sigmaX, double sigmaY, double vonMises,
            double maxDisplacement, double safetyFactor, bool isIncluded)
        {
            Id = id;
            _name = name;
            _status = status;
            _sigmaX = sigmaX;
            _sigmaY = sigmaY;
            _vonMises = vonMises;
            _maxDisplacement = maxDisplacement;
            _safetyFactor = safetyFactor;
            _isIncluded = isIncluded;
        }

        public string Id { get; }

        public string Name
        {
            get => _name;
            set => SetField(ref _name, value);
        }

        public SolverStatus Status
        {
            get => _status;
            set => SetField(ref _status, value);
        }

        public double SigmaX
        {
            get => _sigmaX;
            set => SetField(ref _sigmaX, value);
        }

        public double SigmaY
        {
            get => _sigmaY;
            set => SetField(ref _sigmaY, value);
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

        public bool IsCritical => SafetyFactor is > 0 and < 1.25;

        public bool IsIncluded
        {
            get => _isIncluded;
            set => SetField(ref _isIncluded, value);
        }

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

    public sealed record SensorRow(
        string ProbeId,
        double X,
        double Y,
        double Z,
        double FrequencyHz,
        double DampingPct,
        double PhaseDeg,
        double PeakStress);
}
