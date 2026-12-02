using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Markup;

namespace WorkbenchUI.Wpf.Controls;

/// <summary>
/// Represents a column or collapsible column group in a <see cref="MultiHeaderDataGrid"/>.
/// Leaf columns bind to row data via <see cref="BindingPath"/> or <see cref="CellTemplate"/>;
/// group columns contain <see cref="Children"/> and span multiple header tiers.
/// </summary>
[ContentProperty(nameof(Children))]
public class MultiHeaderColumn : INotifyPropertyChanged
{
    private string _header = string.Empty;
    private string? _bindingPath;
    private string? _stringFormat;
    private TextAlignment _textAlignment = TextAlignment.Left;
    private double _width = double.NaN;
    private double _minWidth = 48.0;
    private bool _isExpanded = true;
    private bool _isCollapsible = true;
    private bool? _isReadOnly;
    private bool _canUserSort = true;
    private string? _sortMemberPath;
    private bool _canUserResize = true;
    private DataTemplate? _cellTemplate;
    private DataTemplate? _cellEditingTemplate;
    private DataTemplate? _headerTemplate;
    private string? _toolTip;
    private bool _wasGroup;

    /// <summary>Initializes a new instance of the <see cref="MultiHeaderColumn"/> class.</summary>
    public MultiHeaderColumn()
    {
        Children.CollectionChanged += (_, _) =>
        {
            var isGroup = IsGroup;
            if (isGroup != _wasGroup)
            {
                _wasGroup = isGroup;
                OnPropertyChanged(nameof(IsGroup));
            }
        };
    }

    /// <summary>Gets the child columns nested under this group column.</summary>
    public ObservableCollection<MultiHeaderColumn> Children { get; } = [];

    /// <summary>Gets or sets the header text displayed for this column or group.</summary>
    public string Header
    {
        get => _header;
        set => SetField(ref _header, value ?? string.Empty);
    }

    /// <summary>Gets or sets the property binding path used for leaf cell display, editing, and auto-templates.</summary>
    public string? BindingPath
    {
        get => _bindingPath;
        set => SetField(ref _bindingPath, value);
    }

    /// <summary>Gets or sets an optional format string applied to default text column bindings.</summary>
    public string? StringFormat
    {
        get => _stringFormat;
        set => SetField(ref _stringFormat, value);
    }

    /// <summary>Gets or sets horizontal text alignment applied to default text cells and leaf headers.</summary>
    public TextAlignment TextAlignment
    {
        get => _textAlignment;
        set => SetField(ref _textAlignment, value);
    }

    /// <summary>Gets or sets the pixel width of a leaf column, or <see cref="double.NaN"/> for automatic sizing.</summary>
    public double Width
    {
        get => _width;
        set => SetField(ref _width, value);
    }

    /// <summary>Gets or sets the minimum pixel width allowed for a leaf column.</summary>
    public double MinWidth
    {
        get => _minWidth;
        set => SetField(ref _minWidth, value);
    }

    /// <summary>Gets or sets whether a group column displays all children (<see langword="true"/>) or collapses to its representative leaf.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetField(ref _isExpanded, value);
    }

    /// <summary>Gets or sets whether clicking the group header toggles <see cref="IsExpanded"/>.</summary>
    public bool IsCollapsible
    {
        get => _isCollapsible;
        set => SetField(ref _isCollapsible, value);
    }

    /// <summary>Gets or sets an optional per-column read-only override (<see langword="null"/> inherits the grid setting).</summary>
    public bool? IsReadOnly
    {
        get => _isReadOnly;
        set => SetField(ref _isReadOnly, value);
    }

    /// <summary>Gets or sets whether clicking this leaf column header toggles sorting.</summary>
    public bool CanUserSort
    {
        get => _canUserSort;
        set => SetField(ref _canUserSort, value);
    }

    /// <summary>Gets or sets the property path used for sorting (defaults to <see cref="BindingPath"/> when omitted).</summary>
    public string? SortMemberPath
    {
        get => _sortMemberPath;
        set => SetField(ref _sortMemberPath, value);
    }

    /// <summary>Gets or sets whether this leaf column exposes a header resize gripper.</summary>
    public bool CanUserResize
    {
        get => _canUserResize;
        set => SetField(ref _canUserResize, value);
    }

    /// <summary>Gets or sets an optional custom cell display template for a leaf column.</summary>
    public DataTemplate? CellTemplate
    {
        get => _cellTemplate;
        set => SetField(ref _cellTemplate, value);
    }

    /// <summary>Gets or sets an optional custom cell editing template for a leaf column.</summary>
    public DataTemplate? CellEditingTemplate
    {
        get => _cellEditingTemplate;
        set => SetField(ref _cellEditingTemplate, value);
    }

    /// <summary>Gets or sets an optional custom header content template.</summary>
    public DataTemplate? HeaderTemplate
    {
        get => _headerTemplate;
        set => SetField(ref _headerTemplate, value);
    }

    /// <summary>Gets or sets an optional tooltip shown on this header cell (defaults to <see cref="BindingPath"/> on leaves).</summary>
    public string? ToolTip
    {
        get => _toolTip;
        set => SetField(ref _toolTip, value);
    }

    /// <summary>Gets whether this column acts as a parent group containing non-null child columns.</summary>
    public bool IsGroup => Children.Any(static c => c is not null);

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Counts the number of visible leaf columns currently represented by this subtree.</summary>
    public int GetVisibleLeafCount() => GetVisibleLeafCountCore(new HashSet<MultiHeaderColumn>());

    /// <summary>Computes the full structural header depth of this subtree regardless of collapse state.</summary>
    public int GetMaxDepth() => GetMaxDepthCore(new HashSet<MultiHeaderColumn>());

    /// <summary>Computes the currently visible header depth of this subtree respecting <see cref="IsExpanded"/>.</summary>
    public int GetVisibleDepth() => GetVisibleDepthCore(new HashSet<MultiHeaderColumn>());

    /// <summary>Returns the representative leftmost leaf column displayed when a group is collapsed.</summary>
    public MultiHeaderColumn GetCollapsedLeaf() => GetCollapsedLeafCore(new HashSet<MultiHeaderColumn>());

    private int GetVisibleLeafCountCore(HashSet<MultiHeaderColumn> ancestors)
    {
        if (!ancestors.Add(this))
        {
            return 0;
        }

        try
        {
            if (!IsGroup || !IsExpanded)
            {
                return 1;
            }

            var count = 0;
            foreach (var child in Children)
            {
                if (child is not null)
                {
                    count += child.GetVisibleLeafCountCore(ancestors);
                }
            }

            return Math.Max(count, 1);
        }
        finally
        {
            ancestors.Remove(this);
        }
    }

    private int GetMaxDepthCore(HashSet<MultiHeaderColumn> ancestors)
    {
        if (!ancestors.Add(this))
        {
            return 0;
        }

        try
        {
            if (!IsGroup)
            {
                return 1;
            }

            var max = 0;
            foreach (var child in Children)
            {
                if (child is not null)
                {
                    max = Math.Max(max, child.GetMaxDepthCore(ancestors));
                }
            }

            return 1 + max;
        }
        finally
        {
            ancestors.Remove(this);
        }
    }

    private int GetVisibleDepthCore(HashSet<MultiHeaderColumn> ancestors)
    {
        if (!ancestors.Add(this))
        {
            return 0;
        }

        try
        {
            if (!IsGroup || !IsExpanded)
            {
                return 1;
            }

            var max = 0;
            foreach (var child in Children)
            {
                if (child is not null)
                {
                    max = Math.Max(max, child.GetVisibleDepthCore(ancestors));
                }
            }

            return 1 + max;
        }
        finally
        {
            ancestors.Remove(this);
        }
    }

    private MultiHeaderColumn GetCollapsedLeafCore(HashSet<MultiHeaderColumn> ancestors)
    {
        if (!ancestors.Add(this))
        {
            return this;
        }

        try
        {
            if (!IsGroup)
            {
                return this;
            }

            foreach (var child in Children)
            {
                if (child is not null)
                {
                    return child.GetCollapsedLeafCore(ancestors);
                }
            }

            return this;
        }
        finally
        {
            ancestors.Remove(this);
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
