using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WorkbenchUI.Wpf.Controls;

/// <summary>
/// Virtualized engineering <see cref="DataGrid"/> control supporting multi-level grouped headers,
/// collapsible column groups, synchronized header column widths and horizontal scrolling, interactive sorting,
/// column resizing, and automatic <see langword="bool"/>/<see cref="Enum"/>/<see cref="ImageSource"/> cell templates.
/// </summary>
[TemplatePart(Name = PartDataGrid, Type = typeof(DataGrid))]
[TemplatePart(Name = PartHeaderScrollViewer, Type = typeof(ScrollViewer))]
[TemplatePart(Name = PartHeaderGrid, Type = typeof(Grid))]
[TemplatePart(Name = PartHeaderRightSpacer, Type = typeof(ColumnDefinition))]
public class MultiHeaderDataGrid : Control
{
    private const string PartDataGrid = "PART_DataGrid";
    private const string PartHeaderScrollViewer = "PART_HeaderScrollViewer";
    private const string PartHeaderGrid = "PART_HeaderGrid";
    private const string PartHeaderRightSpacer = "PART_HeaderRightSpacer";

    private static readonly Geometry AscendingSortGeometry = Geometry.Parse("M0,4 L4,0 L8,4 Z");
    private static readonly Geometry DescendingSortGeometry = Geometry.Parse("M0,0 L8,0 L4,4 Z");
    private static readonly SafeDoubleToGridLengthConverter ActualWidthConverter = new();
    private static readonly Style HeaderActionButtonStyle = CreateHeaderActionButtonStyle();
    private static readonly Style ResizeGripperStyle = CreateResizeGripperStyle();

    private readonly HashSet<MultiHeaderColumn> _trackedColumns = [];
    private readonly HashSet<ObservableCollection<MultiHeaderColumn>> _trackedCollections = [];
    private readonly List<LeafHeaderSortVisual> _leafSortVisuals = [];

    private ObservableCollection<MultiHeaderColumn>? _columns;
    private DataGrid? _dataGrid;
    private ScrollViewer? _headerScrollViewer;
    private Grid? _headerGrid;
    private ColumnDefinition? _headerRightSpacer;
    private ScrollViewer? _dataGridScrollViewer;
    private bool _isRebuilding;
    private int _batchUpdateDepth;
    private string? _sortMemberPath;
    private ListSortDirection? _sortDirection;

    static MultiHeaderDataGrid()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(MultiHeaderDataGrid),
            new FrameworkPropertyMetadata(typeof(MultiHeaderDataGrid)));
    }

    /// <summary>Initializes a new instance of the <see cref="MultiHeaderDataGrid"/> class.</summary>
    public MultiHeaderDataGrid()
    {
        SetCurrentValue(ColumnsProperty, new ObservableCollection<MultiHeaderColumn>());
        PreviewMouseWheel += OnPreviewMouseWheel;
    }

    #region Dependency properties

    /// <summary>Identifies the <see cref="ItemsSource"/> dependency property.</summary>
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(IEnumerable), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(null, OnItemsSourceChanged));

    /// <summary>Gets or sets the collection used to generate row data.</summary>
    public IEnumerable? ItemsSource
    {
        get => (IEnumerable?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    /// <summary>Identifies the <see cref="Columns"/> dependency property.</summary>
    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
        nameof(Columns), typeof(ObservableCollection<MultiHeaderColumn>), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(null, OnColumnsChanged));

    /// <summary>Gets or sets the hierarchical column definitions (supports nested groups and leaves).</summary>
    public ObservableCollection<MultiHeaderColumn>? Columns
    {
        get => (ObservableCollection<MultiHeaderColumn>?)GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    /// <summary>Identifies the <see cref="SelectedItem"/> dependency property.</summary>
    public static readonly DependencyProperty SelectedItemProperty = DependencyProperty.Register(
        nameof(SelectedItem), typeof(object), typeof(MultiHeaderDataGrid),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Gets or sets the currently selected row item.</summary>
    public object? SelectedItem
    {
        get => GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    /// <summary>Identifies the <see cref="SelectedIndex"/> dependency property.</summary>
    public static readonly DependencyProperty SelectedIndexProperty = DependencyProperty.Register(
        nameof(SelectedIndex), typeof(int), typeof(MultiHeaderDataGrid),
        new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Gets or sets the zero-based index of the currently selected row item.</summary>
    public int SelectedIndex
    {
        get => (int)GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    /// <summary>Identifies the <see cref="SelectionMode"/> dependency property.</summary>
    public static readonly DependencyProperty SelectionModeProperty = DependencyProperty.Register(
        nameof(SelectionMode), typeof(DataGridSelectionMode), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(DataGridSelectionMode.Extended));

    /// <summary>Gets or sets how rows are selected in the underlying grid.</summary>
    public DataGridSelectionMode SelectionMode
    {
        get => (DataGridSelectionMode)GetValue(SelectionModeProperty);
        set => SetValue(SelectionModeProperty, value);
    }

    /// <summary>Identifies the <see cref="SelectionUnit"/> dependency property.</summary>
    public static readonly DependencyProperty SelectionUnitProperty = DependencyProperty.Register(
        nameof(SelectionUnit), typeof(DataGridSelectionUnit), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(DataGridSelectionUnit.FullRow));

    /// <summary>Gets or sets whether selection applies to full rows, individual cells, or both.</summary>
    public DataGridSelectionUnit SelectionUnit
    {
        get => (DataGridSelectionUnit)GetValue(SelectionUnitProperty);
        set => SetValue(SelectionUnitProperty, value);
    }

    /// <summary>Identifies the <see cref="IsReadOnly"/> dependency property.</summary>
    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(
        nameof(IsReadOnly), typeof(bool), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(false, OnStructureAffectingPropertyChanged));

    /// <summary>Gets or sets whether cells are read-only unless overridden per column.</summary>
    public bool IsReadOnly
    {
        get => (bool)GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    /// <summary>Identifies the <see cref="CanUserAddRows"/> dependency property.</summary>
    public static readonly DependencyProperty CanUserAddRowsProperty = DependencyProperty.Register(
        nameof(CanUserAddRows), typeof(bool), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(false));

    /// <summary>Gets or sets whether users can add new rows directly in the grid.</summary>
    public bool CanUserAddRows
    {
        get => (bool)GetValue(CanUserAddRowsProperty);
        set => SetValue(CanUserAddRowsProperty, value);
    }

    /// <summary>Identifies the <see cref="CanUserDeleteRows"/> dependency property.</summary>
    public static readonly DependencyProperty CanUserDeleteRowsProperty = DependencyProperty.Register(
        nameof(CanUserDeleteRows), typeof(bool), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(false));

    /// <summary>Gets or sets whether users can delete selected rows via keyboard Delete.</summary>
    public bool CanUserDeleteRows
    {
        get => (bool)GetValue(CanUserDeleteRowsProperty);
        set => SetValue(CanUserDeleteRowsProperty, value);
    }

    /// <summary>Identifies the <see cref="CanUserSortColumns"/> dependency property.</summary>
    public static readonly DependencyProperty CanUserSortColumnsProperty = DependencyProperty.Register(
        nameof(CanUserSortColumns), typeof(bool), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(true, OnStructureAffectingPropertyChanged));

    /// <summary>Gets or sets whether clicking leaf column headers sorts the underlying collection view.</summary>
    public bool CanUserSortColumns
    {
        get => (bool)GetValue(CanUserSortColumnsProperty);
        set => SetValue(CanUserSortColumnsProperty, value);
    }

    /// <summary>Identifies the <see cref="CanUserResizeColumns"/> dependency property.</summary>
    public static readonly DependencyProperty CanUserResizeColumnsProperty = DependencyProperty.Register(
        nameof(CanUserResizeColumns), typeof(bool), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(true, OnStructureAffectingPropertyChanged));

    /// <summary>Gets or sets whether leaf columns expose right-edge resize grippers in the multi-tier header.</summary>
    public bool CanUserResizeColumns
    {
        get => (bool)GetValue(CanUserResizeColumnsProperty);
        set => SetValue(CanUserResizeColumnsProperty, value);
    }

    /// <summary>Identifies the <see cref="AutoGenerateCellTemplates"/> dependency property.</summary>
    public static readonly DependencyProperty AutoGenerateCellTemplatesProperty = DependencyProperty.Register(
        nameof(AutoGenerateCellTemplates), typeof(bool), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(true, OnStructureAffectingPropertyChanged));

    /// <summary>
    /// Gets or sets whether leaf columns without <see cref="MultiHeaderColumn.CellTemplate"/> automatically
    /// generate <see cref="CheckBox"/>, <see cref="ComboBox"/>, or <see cref="Image"/> cells for matching property types.
    /// </summary>
    public bool AutoGenerateCellTemplates
    {
        get => (bool)GetValue(AutoGenerateCellTemplatesProperty);
        set => SetValue(AutoGenerateCellTemplatesProperty, value);
    }

    /// <summary>Identifies the <see cref="RowHeight"/> dependency property.</summary>
    public static readonly DependencyProperty RowHeightProperty = DependencyProperty.Register(
        nameof(RowHeight), typeof(double), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(double.NaN, OnRowHeightChanged));

    /// <summary>Gets or sets the row height, or <see cref="double.NaN"/> for automatic height.</summary>
    public double RowHeight
    {
        get => (double)GetValue(RowHeightProperty);
        set => SetValue(RowHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="MinRowHeight"/> dependency property.</summary>
    public static readonly DependencyProperty MinRowHeightProperty = DependencyProperty.Register(
        nameof(MinRowHeight), typeof(double), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(24.0));

    /// <summary>Gets or sets the minimum row height.</summary>
    public double MinRowHeight
    {
        get => (double)GetValue(MinRowHeightProperty);
        set => SetValue(MinRowHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="HeaderRowMinHeight"/> dependency property.</summary>
    public static readonly DependencyProperty HeaderRowMinHeightProperty = DependencyProperty.Register(
        nameof(HeaderRowMinHeight), typeof(double), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(26.0, OnStructureAffectingPropertyChanged));

    /// <summary>Gets or sets the minimum height of each header tier row.</summary>
    public double HeaderRowMinHeight
    {
        get => (double)GetValue(HeaderRowMinHeightProperty);
        set => SetValue(HeaderRowMinHeightProperty, value);
    }

    /// <summary>Identifies the <see cref="HeaderBackground"/> dependency property.</summary>
    public static readonly DependencyProperty HeaderBackgroundProperty = DependencyProperty.Register(
        nameof(HeaderBackground), typeof(Brush), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(null));

    /// <summary>Gets or sets the background brush of multi-tier header cells.</summary>
    public Brush? HeaderBackground
    {
        get => (Brush?)GetValue(HeaderBackgroundProperty);
        set => SetValue(HeaderBackgroundProperty, value);
    }

    /// <summary>Identifies the <see cref="HeaderForeground"/> dependency property.</summary>
    public static readonly DependencyProperty HeaderForegroundProperty = DependencyProperty.Register(
        nameof(HeaderForeground), typeof(Brush), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(null));

    /// <summary>Gets or sets the foreground brush of multi-tier header labels.</summary>
    public Brush? HeaderForeground
    {
        get => (Brush?)GetValue(HeaderForegroundProperty);
        set => SetValue(HeaderForegroundProperty, value);
    }

    /// <summary>Identifies the <see cref="HeaderBorderBrush"/> dependency property.</summary>
    public static readonly DependencyProperty HeaderBorderBrushProperty = DependencyProperty.Register(
        nameof(HeaderBorderBrush), typeof(Brush), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(null));

    /// <summary>Gets or sets the border brush separating multi-tier header cells and grid lines.</summary>
    public Brush? HeaderBorderBrush
    {
        get => (Brush?)GetValue(HeaderBorderBrushProperty);
        set => SetValue(HeaderBorderBrushProperty, value);
    }

    /// <summary>Identifies the <see cref="GridLinesVisibility"/> dependency property.</summary>
    public static readonly DependencyProperty GridLinesVisibilityProperty = DependencyProperty.Register(
        nameof(GridLinesVisibility), typeof(DataGridGridLinesVisibility), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(DataGridGridLinesVisibility.All));

    /// <summary>Gets or sets which grid lines are displayed between rows and columns.</summary>
    public DataGridGridLinesVisibility GridLinesVisibility
    {
        get => (DataGridGridLinesVisibility)GetValue(GridLinesVisibilityProperty);
        set => SetValue(GridLinesVisibilityProperty, value);
    }

    /// <summary>Identifies the <see cref="AlternatingRowBackground"/> dependency property.</summary>
    public static readonly DependencyProperty AlternatingRowBackgroundProperty = DependencyProperty.Register(
        nameof(AlternatingRowBackground), typeof(Brush), typeof(MultiHeaderDataGrid),
        new PropertyMetadata(null));

    /// <summary>Gets or sets the background brush applied to alternating rows.</summary>
    public Brush? AlternatingRowBackground
    {
        get => (Brush?)GetValue(AlternatingRowBackgroundProperty);
        set => SetValue(AlternatingRowBackgroundProperty, value);
    }

    #endregion

    #region Routed events

    /// <summary>Identifies the <see cref="SelectionChanged"/> routed event.</summary>
    public static readonly RoutedEvent SelectionChangedEvent = EventManager.RegisterRoutedEvent(
        nameof(SelectionChanged), RoutingStrategy.Bubble, typeof(SelectionChangedEventHandler), typeof(MultiHeaderDataGrid));

    /// <summary>Occurs when the selected item or selection set changes.</summary>
    public event SelectionChangedEventHandler SelectionChanged
    {
        add => AddHandler(SelectionChangedEvent, value);
        remove => RemoveHandler(SelectionChangedEvent, value);
    }

    #endregion

    /// <inheritdoc />
    public override void OnApplyTemplate()
    {
        if (_dataGrid is not null)
        {
            _dataGrid.Loaded -= OnInnerDataGridLoaded;
            _dataGrid.SelectionChanged -= OnInnerDataGridSelectionChanged;
            _dataGrid.RemoveHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnInnerDataGridScrollChanged));
        }

        _dataGridScrollViewer = null;
        ClearHeaderGridBindings();

        base.OnApplyTemplate();

        _dataGrid = GetTemplateChild(PartDataGrid) as DataGrid;
        _headerScrollViewer = GetTemplateChild(PartHeaderScrollViewer) as ScrollViewer;
        _headerGrid = GetTemplateChild(PartHeaderGrid) as Grid;
        _headerRightSpacer = GetTemplateChild(PartHeaderRightSpacer) as ColumnDefinition;

        if (_dataGrid is not null)
        {
            _dataGrid.Loaded += OnInnerDataGridLoaded;
            _dataGrid.SelectionChanged += OnInnerDataGridSelectionChanged;
            _dataGrid.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnInnerDataGridScrollChanged));
            ApplyRowHeight(_dataGrid, RowHeight);
            HookDataGridScrollViewer();
        }

        RebuildStructure();
    }

    #region Public methods

    /// <summary>Returns the ordered list of leaf columns currently visible in the grid.</summary>
    public IReadOnlyList<MultiHeaderColumn> GetVisibleLeafColumns()
    {
        var leaves = new List<MultiHeaderColumn>();
        if (_columns is null)
        {
            return leaves;
        }

        CollectVisibleLeaves(_columns, leaves, new HashSet<MultiHeaderColumn>());
        return leaves;
    }

    /// <summary>Expands every group column in <see cref="Columns"/> in a single layout pass.</summary>
    public void ExpandAllGroups() => SetAllGroupsExpanded(expand: true);

    /// <summary>Collapses every collapsible group column in <see cref="Columns"/> in a single layout pass.</summary>
    public void CollapseAllGroups() => SetAllGroupsExpanded(expand: false);

    /// <summary>Clears any active column sort applied by clicking headers.</summary>
    public void ClearSort()
    {
        _sortMemberPath = null;
        _sortDirection = null;

        if (ItemsSource is not null)
        {
            var view = CollectionViewSource.GetDefaultView(ItemsSource);
            if (view is { CanSort: true })
            {
                view.SortDescriptions.Clear();
            }
        }

        UpdateSortIndicators();
    }

    #endregion

    private void SetAllGroupsExpanded(bool expand)
    {
        if (_columns is null)
        {
            return;
        }

        _batchUpdateDepth++;
        try
        {
            SetGroupExpandedRecursive(_columns, expand, new HashSet<MultiHeaderColumn>());
        }
        finally
        {
            _batchUpdateDepth--;
        }

        RebuildStructure();
    }

    private static void SetGroupExpandedRecursive(
        IEnumerable<MultiHeaderColumn> columns, bool expand, HashSet<MultiHeaderColumn> visited)
    {
        foreach (var col in columns)
        {
            if (col is null || !visited.Add(col))
            {
                continue;
            }

            if (col.IsGroup)
            {
                if (expand || col.IsCollapsible)
                {
                    col.IsExpanded = expand;
                }

                SetGroupExpandedRecursive(col.Children, expand, visited);
            }
        }
    }

    private static void OnItemsSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var grid = (MultiHeaderDataGrid)d;
        grid._sortMemberPath = null;
        grid._sortDirection = null;

        if (grid._dataGrid is not null)
        {
            grid._dataGrid.ItemsSource = e.NewValue as IEnumerable;
            if (grid.AutoGenerateCellTemplates)
            {
                grid.RebuildStructure();
            }
        }
    }

    private static void OnColumnsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var grid = (MultiHeaderDataGrid)d;
        grid._columns = e.NewValue as ObservableCollection<MultiHeaderColumn>;
        grid.ResyncColumnSubscriptions();
        grid.RebuildStructure();
    }

    private static void OnStructureAffectingPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var grid = (MultiHeaderDataGrid)d;
        grid.RebuildStructure();
    }

    private static void OnRowHeightChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var grid = (MultiHeaderDataGrid)d;
        if (grid._dataGrid is not null)
        {
            ApplyRowHeight(grid._dataGrid, (double)e.NewValue);
        }
    }

    private static void ApplyRowHeight(DataGrid dataGrid, double rowHeight)
    {
        if (double.IsFinite(rowHeight) && rowHeight > 0)
        {
            dataGrid.RowHeight = rowHeight;
        }
        else
        {
            dataGrid.ClearValue(DataGrid.RowHeightProperty);
        }
    }

    private void ResyncColumnSubscriptions()
    {
        foreach (var col in _trackedColumns)
        {
            PropertyChangedEventManager.RemoveHandler(col, OnColumnPropertyChanged, string.Empty);
        }

        foreach (var collection in _trackedCollections)
        {
            CollectionChangedEventManager.RemoveHandler(collection, OnColumnCollectionChanged);
        }

        _trackedColumns.Clear();
        _trackedCollections.Clear();

        if (_columns is null)
        {
            return;
        }

        SubscribeCollectionRecursive(_columns, new HashSet<MultiHeaderColumn>());
    }

    private void SubscribeCollectionRecursive(
        ObservableCollection<MultiHeaderColumn> collection, HashSet<MultiHeaderColumn> visited)
    {
        if (_trackedCollections.Add(collection))
        {
            CollectionChangedEventManager.AddHandler(collection, OnColumnCollectionChanged);
        }

        foreach (var col in collection)
        {
            if (col is null || !visited.Add(col))
            {
                continue;
            }

            if (_trackedColumns.Add(col))
            {
                PropertyChangedEventManager.AddHandler(col, OnColumnPropertyChanged, string.Empty);
            }

            SubscribeCollectionRecursive(col.Children, visited);
        }
    }

    private void OnColumnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        ResyncColumnSubscriptions();
        RebuildStructure();
    }

    private void OnColumnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isRebuilding || _batchUpdateDepth > 0)
        {
            return;
        }

        RebuildStructure();
    }

    private void OnInnerDataGridLoaded(object sender, RoutedEventArgs e) => HookDataGridScrollViewer();

    private void OnInnerDataGridSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        e.Handled = true;
        RaiseEvent(new SelectionChangedEventArgs(SelectionChangedEvent, e.RemovedItems, e.AddedItems));
    }

    private void RebuildStructure()
    {
        if (_isRebuilding || _batchUpdateDepth > 0 || _dataGrid is null || _headerGrid is null)
        {
            return;
        }

        _isRebuilding = true;
        try
        {
            ClearHeaderGridBindings();

            _dataGrid.ItemsSource = ItemsSource;
            var leaves = GetVisibleLeafColumns();
            BuildDataGridColumns(leaves);
            BuildHeaderGrid(leaves);
            UpdateSortIndicators();

            HookDataGridScrollViewer();
        }
        finally
        {
            _isRebuilding = false;
        }
    }

    private void ClearHeaderGridBindings()
    {
        _leafSortVisuals.Clear();
        if (_headerGrid is null)
        {
            return;
        }

        foreach (var colDef in _headerGrid.ColumnDefinitions)
        {
            BindingOperations.ClearBinding(colDef, ColumnDefinition.WidthProperty);
        }

        _headerGrid.Children.Clear();
        _headerGrid.RowDefinitions.Clear();
        _headerGrid.ColumnDefinitions.Clear();
    }

    private static void CollectVisibleLeaves(
        IEnumerable<MultiHeaderColumn> source, List<MultiHeaderColumn> leaves, HashSet<MultiHeaderColumn> visited)
    {
        foreach (var col in source)
        {
            if (col is null || !visited.Add(col))
            {
                continue;
            }

            if (col.IsGroup && col.IsExpanded)
            {
                CollectVisibleLeaves(col.Children, leaves, visited);
            }
            else if (col.IsGroup)
            {
                leaves.Add(col.GetCollapsedLeaf());
            }
            else
            {
                leaves.Add(col);
            }
        }
    }

    private void BuildDataGridColumns(IReadOnlyList<MultiHeaderColumn> leaves)
    {
        if (_dataGrid is null)
        {
            return;
        }

        _dataGrid.Columns.Clear();

        var itemType = AutoGenerateCellTemplates ? GetItemType(ItemsSource) : null;
        foreach (var leaf in leaves)
        {
            var effectiveReadOnly = leaf.IsReadOnly ?? IsReadOnly;
            DataGridColumn column;

            if (leaf.CellTemplate is not null)
            {
                column = new DataGridTemplateColumn
                {
                    CellTemplate = leaf.CellTemplate,
                    CellEditingTemplate = leaf.CellEditingTemplate,
                };
            }
            else if (itemType is not null &&
                     TryCreateAutoTemplate(itemType, leaf.BindingPath, effectiveReadOnly) is { } autoTemplate)
            {
                column = new DataGridTemplateColumn
                {
                    CellTemplate = autoTemplate,
                };
            }
            else
            {
                var binding = string.IsNullOrWhiteSpace(leaf.BindingPath)
                    ? new Binding { Mode = BindingMode.OneWay }
                    : new Binding(leaf.BindingPath)
                    {
                        Mode = effectiveReadOnly ? BindingMode.OneWay : BindingMode.TwoWay,
                        StringFormat = leaf.StringFormat,
                    };

                var textColumn = new DataGridTextColumn { Binding = binding };
                if (leaf.TextAlignment != TextAlignment.Left)
                {
                    textColumn.ElementStyle = CreateAlignedElementTextStyle(leaf.TextAlignment);
                }

                column = textColumn;
            }

            var minWidth = double.IsFinite(leaf.MinWidth) && leaf.MinWidth >= 0 ? leaf.MinWidth : 48.0;
            column.Header = leaf.Header;
            column.IsReadOnly = effectiveReadOnly;
            column.MinWidth = minWidth;
            column.Width = double.IsFinite(leaf.Width) && leaf.Width > 0
                ? new DataGridLength(leaf.Width)
                : new DataGridLength(1, DataGridLengthUnitType.SizeToCells);

            _dataGrid.Columns.Add(column);
        }
    }

    private Style CreateAlignedElementTextStyle(TextAlignment alignment)
    {
        var baseStyle = TryFindResource(DataGridAssist.ElementTextBlockStyleKey) as Style
                        ?? Application.Current?.TryFindResource(DataGridAssist.ElementTextBlockStyleKey) as Style;

        var style = baseStyle is not null
            ? new Style(typeof(TextBlock), baseStyle)
            : new Style(typeof(TextBlock));

        if (baseStyle is null)
        {
            style.Setters.Add(new Setter(VerticalAlignmentProperty, VerticalAlignment.Center));
            style.Setters.Add(new Setter(MarginProperty, new Thickness(6, 0, 6, 0)));
        }

        style.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, alignment));
        style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
        style.Seal();
        return style;
    }

    private void BuildHeaderGrid(IReadOnlyList<MultiHeaderColumn> visibleLeaves)
    {
        if (_headerGrid is null || _dataGrid is null)
        {
            return;
        }

        for (var i = 0; i < visibleLeaves.Count; i++)
        {
            var colDef = new ColumnDefinition();
            var binding = new Binding($"Columns[{i}].ActualWidth")
            {
                Source = _dataGrid,
                Mode = BindingMode.OneWay,
                Converter = ActualWidthConverter,
                FallbackValue = GridLength.Auto,
            };
            colDef.SetBinding(ColumnDefinition.WidthProperty, binding);
            _headerGrid.ColumnDefinitions.Add(colDef);
        }

        // Filler star column aligns unused header width cleanly with the DataGrid background.
        _headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var maxDepth = 1;
        if (_columns is { Count: > 0 })
        {
            foreach (var col in _columns)
            {
                if (col is not null)
                {
                    maxDepth = Math.Max(maxDepth, col.GetMaxDepth());
                }
            }
        }

        var rowMinHeight = double.IsFinite(HeaderRowMinHeight) && HeaderRowMinHeight > 0
            ? HeaderRowMinHeight
            : 26.0;

        for (var r = 0; r < maxDepth; r++)
        {
            _headerGrid.RowDefinitions.Add(new RowDefinition
            {
                Height = GridLength.Auto,
                MinHeight = rowMinHeight,
            });
        }

        if (_columns is not null)
        {
            var startColumn = 0;
            var visited = new HashSet<MultiHeaderColumn>();
            foreach (var col in _columns)
            {
                if (col is not null)
                {
                    startColumn = AddHeaderCellRecursive(col, 0, startColumn, maxDepth, visited);
                }
            }
        }

        var filler = new Border
        {
            BorderThickness = new Thickness(0, 0, 0, 1),
        };
        filler.SetBinding(Border.BackgroundProperty, new Binding(nameof(HeaderBackground)) { Source = this });
        filler.SetBinding(Border.BorderBrushProperty, new Binding(nameof(HeaderBorderBrush)) { Source = this });
        Grid.SetRow(filler, 0);
        Grid.SetRowSpan(filler, maxDepth);
        Grid.SetColumn(filler, visibleLeaves.Count);
        _headerGrid.Children.Add(filler);
    }

    private int AddHeaderCellRecursive(
        MultiHeaderColumn column, int level, int startColumn, int maxDepth, HashSet<MultiHeaderColumn> visited)
    {
        if (_headerGrid is null || !visited.Add(column))
        {
            return startColumn;
        }

        if (column.IsGroup && !column.IsExpanded)
        {
            var groupCell = CreateHeaderCell(column, actsAsLeaf: false, leafIndex: -1);
            Grid.SetRow(groupCell, level);
            Grid.SetColumn(groupCell, startColumn);
            Grid.SetColumnSpan(groupCell, 1);
            Grid.SetRowSpan(groupCell, level + 1 < maxDepth ? 1 : Math.Max(1, maxDepth - level));
            _headerGrid.Children.Add(groupCell);

            if (level + 1 < maxDepth)
            {
                var leaf = column.GetCollapsedLeaf();
                var leafCell = CreateHeaderCell(leaf, actsAsLeaf: true, leafIndex: startColumn);
                Grid.SetRow(leafCell, level + 1);
                Grid.SetColumn(leafCell, startColumn);
                Grid.SetColumnSpan(leafCell, 1);
                Grid.SetRowSpan(leafCell, Math.Max(1, maxDepth - (level + 1)));
                _headerGrid.Children.Add(leafCell);
            }

            return startColumn + 1;
        }

        var actsAsLeaf = !column.IsGroup;
        var span = column.IsGroup ? column.GetVisibleLeafCount() : 1;
        var rowSpan = actsAsLeaf ? Math.Max(1, maxDepth - level) : 1;

        var cell = CreateHeaderCell(column, actsAsLeaf, actsAsLeaf ? startColumn : -1);
        Grid.SetRow(cell, level);
        Grid.SetColumn(cell, startColumn);
        Grid.SetColumnSpan(cell, Math.Max(span, 1));
        Grid.SetRowSpan(cell, rowSpan);
        _headerGrid.Children.Add(cell);

        if (column.IsGroup && column.IsExpanded)
        {
            foreach (var child in column.Children)
            {
                if (child is not null)
                {
                    startColumn = AddHeaderCellRecursive(child, level + 1, startColumn, maxDepth, visited);
                }
            }
        }
        else
        {
            startColumn += Math.Max(span, 1);
        }

        return startColumn;
    }

    private UIElement CreateHeaderCell(MultiHeaderColumn column, bool actsAsLeaf, int leafIndex)
    {
        var border = new Border
        {
            BorderThickness = new Thickness(0, 0, 1, 1),
            SnapsToDevicePixels = true,
        };
        border.SetBinding(Border.BackgroundProperty, new Binding(nameof(HeaderBackground)) { Source = this });
        border.SetBinding(Border.BorderBrushProperty, new Binding(nameof(HeaderBorderBrush)) { Source = this });

        var tip = !string.IsNullOrWhiteSpace(column.ToolTip)
            ? column.ToolTip
            : actsAsLeaf && !string.IsNullOrWhiteSpace(column.BindingPath)
                ? column.BindingPath
                : null;
        if (tip is not null)
        {
            border.ToolTip = tip;
        }

        var contentContainer = new Grid();
        var sortPath = GetSortPath(column);
        var canToggleGroup = column.IsGroup && column.IsCollapsible;
        var canSortLeaf = actsAsLeaf && CanUserSortColumns && column.CanUserSort && !string.IsNullOrEmpty(sortPath);

        UIElement mainContent;
        Path? sortIndicator = null;

        if (actsAsLeaf)
        {
            var dock = new DockPanel();
            sortIndicator = new Path
            {
                Data = AscendingSortGeometry,
                Width = 8,
                Height = 4,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed,
            };
            sortIndicator.SetResourceReference(Shape.FillProperty, "Wb.Brush.Accent.Default");
            DockPanel.SetDock(sortIndicator, Dock.Right);
            dock.Children.Add(sortIndicator);

            dock.Children.Add(CreateHeaderLabelContent(column, isGroup: false));
            mainContent = dock;

            if (!string.IsNullOrEmpty(sortPath))
            {
                _leafSortVisuals.Add(new LeafHeaderSortVisual(sortPath, sortIndicator));
            }
        }
        else
        {
            var panel = new DockPanel();
            if (column.IsGroup && column.IsCollapsible)
            {
                var chevron = new Path
                {
                    Data = column.IsExpanded ? WorkbenchIcons.ChevronDown : WorkbenchIcons.ChevronRight,
                    Width = 10,
                    Height = 10,
                    Stretch = Stretch.Uniform,
                    StrokeThickness = 1.6,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                chevron.SetBinding(Shape.StrokeProperty, new Binding(nameof(HeaderForeground)) { Source = this });
                DockPanel.SetDock(chevron, Dock.Right);
                panel.Children.Add(chevron);
            }

            panel.Children.Add(CreateHeaderLabelContent(column, isGroup: true));
            mainContent = panel;
        }

        if (canToggleGroup || canSortLeaf)
        {
            var button = new Button
            {
                Style = HeaderActionButtonStyle,
                Content = mainContent,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
            };

            if (canToggleGroup)
            {
                button.Click += (_, e) =>
                {
                    column.IsExpanded = !column.IsExpanded;
                    e.Handled = true;
                };
            }
            else if (canSortLeaf && sortPath is not null)
            {
                button.Click += (_, e) =>
                {
                    ToggleSort(sortPath);
                    e.Handled = true;
                };
            }

            contentContainer.Children.Add(button);
        }
        else
        {
            contentContainer.Margin = new Thickness(8, 4, 8, 4);
            contentContainer.Children.Add(mainContent);
        }

        if (actsAsLeaf && CanUserResizeColumns && column.CanUserResize && leafIndex >= 0)
        {
            var gripper = new Thumb
            {
                Style = ResizeGripperStyle,
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            var capturedIndex = leafIndex;
            gripper.DragDelta += (_, e) => OnColumnResizeDragDelta(column, capturedIndex, e.HorizontalChange);
            contentContainer.Children.Add(gripper);
        }

        border.Child = contentContainer;
        return border;
    }

    private UIElement CreateHeaderLabelContent(MultiHeaderColumn column, bool isGroup)
    {
        if (column.HeaderTemplate is not null)
        {
            return new ContentPresenter
            {
                ContentTemplate = column.HeaderTemplate,
                Content = column,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        var textBlock = new TextBlock
        {
            Text = column.Header,
            FontWeight = isGroup ? FontWeights.SemiBold : FontWeights.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = isGroup ? TextAlignment.Left : column.TextAlignment,
        };
        textBlock.SetBinding(TextBlock.ForegroundProperty, new Binding(nameof(HeaderForeground)) { Source = this });
        return textBlock;
    }

    private static Style CreateHeaderActionButtonStyle()
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(BorderThicknessProperty, new Thickness(0)));
        style.Setters.Add(new Setter(PaddingProperty, new Thickness(8, 4, 8, 4)));
        style.Setters.Add(new Setter(CursorProperty, Cursors.Hand));

        var rootBorder = new FrameworkElementFactory(typeof(Border), "HeaderBtnRoot");
        rootBorder.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        rootBorder.SetValue(Border.PaddingProperty, new TemplateBindingExtension(PaddingProperty));

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(HorizontalAlignmentProperty, new TemplateBindingExtension(HorizontalContentAlignmentProperty));
        presenter.SetValue(VerticalAlignmentProperty, new TemplateBindingExtension(VerticalContentAlignmentProperty));
        rootBorder.AppendChild(presenter);

        var template = new ControlTemplate(typeof(Button)) { VisualTree = rootBorder };
        var hoverTrigger = new Trigger { Property = IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(
            Border.BackgroundProperty,
            new DynamicResourceExtension("Wb.Brush.Control.Hover"),
            "HeaderBtnRoot"));
        template.Triggers.Add(hoverTrigger);

        var pressedTrigger = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
        pressedTrigger.Setters.Add(new Setter(
            Border.BackgroundProperty,
            new DynamicResourceExtension("Wb.Brush.Control.Pressed"),
            "HeaderBtnRoot"));
        template.Triggers.Add(pressedTrigger);

        style.Setters.Add(new Setter(TemplateProperty, template));
        style.Seal();
        return style;
    }

    private static Style CreateResizeGripperStyle()
    {
        var style = new Style(typeof(Thumb));
        style.Setters.Add(new Setter(WidthProperty, 6.0));
        style.Setters.Add(new Setter(BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(CursorProperty, Cursors.SizeWE));
        style.Setters.Add(new Setter(FocusableProperty, false));
        style.Setters.Add(new Setter(IsTabStopProperty, false));

        var borderFactory = new FrameworkElementFactory(typeof(Border));
        borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        var template = new ControlTemplate(typeof(Thumb)) { VisualTree = borderFactory };
        style.Setters.Add(new Setter(TemplateProperty, template));
        style.Seal();
        return style;
    }

    private void OnColumnResizeDragDelta(MultiHeaderColumn leaf, int leafIndex, double delta)
    {
        if (_dataGrid is null || leafIndex < 0 || leafIndex >= _dataGrid.Columns.Count || !double.IsFinite(delta))
        {
            return;
        }

        var dgColumn = _dataGrid.Columns[leafIndex];
        var minWidth = double.IsFinite(leaf.MinWidth) && leaf.MinWidth >= 0 ? leaf.MinWidth : 48.0;
        var currentWidth = double.IsFinite(dgColumn.ActualWidth) && dgColumn.ActualWidth > 0
            ? dgColumn.ActualWidth
            : double.IsFinite(leaf.Width) && leaf.Width > 0
                ? leaf.Width
                : minWidth;

        var nextWidth = Math.Max(minWidth, currentWidth + delta);
        dgColumn.Width = new DataGridLength(nextWidth);

        // Sync column model width without triggering a full header rebuild during active dragging.
        _isRebuilding = true;
        try
        {
            leaf.Width = nextWidth;
        }
        finally
        {
            _isRebuilding = false;
        }
    }

    private void ToggleSort(string sortMemberPath)
    {
        if (ItemsSource is null)
        {
            return;
        }

        var view = CollectionViewSource.GetDefaultView(ItemsSource);
        if (view is not { CanSort: true })
        {
            return;
        }

        var nextDirection = string.Equals(_sortMemberPath, sortMemberPath, StringComparison.Ordinal) &&
                            _sortDirection == ListSortDirection.Ascending
            ? ListSortDirection.Descending
            : ListSortDirection.Ascending;

        view.SortDescriptions.Clear();
        view.SortDescriptions.Add(new SortDescription(sortMemberPath, nextDirection));

        _sortMemberPath = sortMemberPath;
        _sortDirection = nextDirection;
        UpdateSortIndicators();
    }

    private void UpdateSortIndicators()
    {
        foreach (var item in _leafSortVisuals)
        {
            if (string.Equals(item.SortPath, _sortMemberPath, StringComparison.Ordinal) &&
                _sortDirection is { } dir)
            {
                item.Indicator.Data = dir == ListSortDirection.Ascending
                    ? AscendingSortGeometry
                    : DescendingSortGeometry;
                item.Indicator.Visibility = Visibility.Visible;
            }
            else
            {
                item.Indicator.Visibility = Visibility.Collapsed;
            }
        }
    }

    private static string? GetSortPath(MultiHeaderColumn column) =>
        !string.IsNullOrWhiteSpace(column.SortMemberPath)
            ? column.SortMemberPath
            : !string.IsNullOrWhiteSpace(column.BindingPath)
                ? column.BindingPath
                : null;

    private void HookDataGridScrollViewer()
    {
        if (_dataGrid is null)
        {
            return;
        }

        var viewer = FindVisualChild<ScrollViewer>(_dataGrid);
        if (viewer is not null)
        {
            _dataGridScrollViewer = viewer;
            SyncHeaderScrollAndSpacer(viewer);
        }
    }

    private void OnInnerDataGridScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource is not ScrollViewer sv)
        {
            return;
        }

        // Ignore scroll events from nested cell editors (e.g. TextBox PART_ContentHost).
        if (_dataGridScrollViewer is null && string.Equals(sv.Name, "DG_ScrollViewer", StringComparison.Ordinal))
        {
            _dataGridScrollViewer = sv;
        }

        if (!ReferenceEquals(sv, _dataGridScrollViewer))
        {
            return;
        }

        SyncHeaderScrollAndSpacer(sv);
    }

    private void SyncHeaderScrollAndSpacer(ScrollViewer sv)
    {
        if (_headerRightSpacer is not null)
        {
            var vBar = sv.Template?.FindName("PART_VerticalScrollBar", sv) as ScrollBar;
            var vBarWidth = sv.ComputedVerticalScrollBarVisibility == Visibility.Visible
                ? (vBar is { ActualWidth: > 0 } ? vBar.ActualWidth : SystemParameters.VerticalScrollBarWidth)
                : 0.0;

            if (Math.Abs(_headerRightSpacer.Width.Value - vBarWidth) > 0.5)
            {
                _headerRightSpacer.Width = new GridLength(vBarWidth, GridUnitType.Pixel);
            }
        }

        _headerScrollViewer?.ScrollToHorizontalOffset(sv.HorizontalOffset);
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typed)
            {
                return typed;
            }

            if (FindVisualChild<T>(child) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Shift || _dataGridScrollViewer is null)
        {
            return;
        }

        var target = _dataGridScrollViewer.HorizontalOffset - (e.Delta / 3.0);
        target = Math.Clamp(target, 0, _dataGridScrollViewer.ScrollableWidth);
        _dataGridScrollViewer.ScrollToHorizontalOffset(target);
        e.Handled = true;
    }

    private static DataTemplate? TryCreateAutoTemplate(Type itemType, string? bindingPath, bool isReadOnly)
    {
        if (string.IsNullOrWhiteSpace(bindingPath))
        {
            return null;
        }

        var propType = ResolvePropertyType(itemType, bindingPath);
        if (propType is null)
        {
            return null;
        }

        var underlying = Nullable.GetUnderlyingType(propType) ?? propType;
        if (underlying == typeof(bool))
        {
            return CreateCheckTemplate(bindingPath, isReadOnly);
        }

        if (underlying.IsEnum)
        {
            return CreateEnumComboTemplate(bindingPath, underlying, isReadOnly);
        }

        if (typeof(ImageSource).IsAssignableFrom(propType))
        {
            return CreateImageTemplate(bindingPath);
        }

        return null;
    }

    private static Type? ResolvePropertyType(Type rootType, string bindingPath)
    {
        var current = rootType;
        foreach (var segment in bindingPath.Split('.'))
        {
            if (string.IsNullOrWhiteSpace(segment))
            {
                return null;
            }

            var prop = current.GetProperty(segment, BindingFlags.Public | BindingFlags.Instance);
            if (prop is null)
            {
                return null;
            }

            current = prop.PropertyType;
        }

        return current;
    }

    private static Type? GetItemType(IEnumerable? source)
    {
        if (source is null)
        {
            return null;
        }

        if (source is ITypedList typedList && typedList.GetItemProperties(null) is { Count: > 0 } props)
        {
            return props[0].ComponentType;
        }

        // Check generic IEnumerable<T> so auto-templates also resolve cleanly for typed empty collections.
        foreach (var iface in source.GetType().GetInterfaces())
        {
            if (iface.IsGenericType && iface.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            {
                var candidate = iface.GetGenericArguments()[0];
                if (candidate != typeof(object))
                {
                    return candidate;
                }
            }
        }

        var enumerator = source.GetEnumerator();
        using (enumerator as IDisposable)
        {
            if (enumerator.MoveNext() && enumerator.Current is not null)
            {
                return enumerator.Current.GetType();
            }
        }

        return null;
    }

    private static DataTemplate CreateCheckTemplate(string path, bool isReadOnly)
    {
        var factory = new FrameworkElementFactory(typeof(CheckBox));
        factory.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        factory.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        factory.SetValue(IsEnabledProperty, !isReadOnly);
        factory.SetBinding(ToggleButton.IsCheckedProperty, new Binding(path)
        {
            Mode = isReadOnly ? BindingMode.OneWay : BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
        });
        var template = new DataTemplate { VisualTree = factory };
        template.Seal();
        return template;
    }

    private static DataTemplate CreateEnumComboTemplate(string path, Type enumType, bool isReadOnly)
    {
        var factory = new FrameworkElementFactory(typeof(ComboBox));
        factory.SetValue(ItemsControl.ItemsSourceProperty, Enum.GetValues(enumType));
        factory.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        factory.SetValue(MarginProperty, new Thickness(2));
        factory.SetValue(IsEnabledProperty, !isReadOnly);
        factory.SetBinding(Selector.SelectedItemProperty, new Binding(path)
        {
            Mode = isReadOnly ? BindingMode.OneWay : BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
        });
        var template = new DataTemplate { VisualTree = factory };
        template.Seal();
        return template;
    }

    private static DataTemplate CreateImageTemplate(string path)
    {
        var factory = new FrameworkElementFactory(typeof(Image));
        factory.SetBinding(Image.SourceProperty, new Binding(path));
        factory.SetValue(MaxHeightProperty, 32.0);
        factory.SetValue(Image.StretchProperty, Stretch.Uniform);
        factory.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        factory.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        factory.SetValue(MarginProperty, new Thickness(2));
        var template = new DataTemplate { VisualTree = factory };
        template.Seal();
        return template;
    }

    private sealed record LeafHeaderSortVisual(string SortPath, Path Indicator);

    private sealed class SafeDoubleToGridLengthConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double width && double.IsFinite(width) && width > 0)
            {
                return new GridLength(width, GridUnitType.Pixel);
            }

            return GridLength.Auto;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            DependencyProperty.UnsetValue;
    }
}
