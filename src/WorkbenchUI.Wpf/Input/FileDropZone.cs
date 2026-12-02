using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Microsoft.Win32;

namespace WorkbenchUI.Wpf.Controls;

/// <summary>Specifies what kinds of file-system items <see cref="FileDropZone"/> accepts.</summary>
public enum FileDropMode
{
    /// <summary>Accepts a single file (replaces any previous selection).</summary>
    SingleFile,

    /// <summary>Accepts one or more files.</summary>
    MultipleFiles,

    /// <summary>Accepts folders only.</summary>
    Folder,

    /// <summary>Accepts both files and folders.</summary>
    Any,
}

/// <summary>Provides data for the <see cref="FileDropZone.FilesDropped"/> routed event.</summary>
public sealed class FilesDroppedEventArgs : RoutedEventArgs
{
    /// <summary>Initializes a new instance of the <see cref="FilesDroppedEventArgs"/> class.</summary>
    public FilesDroppedEventArgs(RoutedEvent routedEvent, object source, IReadOnlyList<string> paths)
        : base(routedEvent, source)
    {
        Paths = paths;
    }

    /// <summary>Gets the accepted paths that were added or selected.</summary>
    public IReadOnlyList<string> Paths { get; }
}

/// <summary>
/// Drag-and-drop and click-to-browse file or folder drop zone.
/// Uses built-in <c>Microsoft.Win32</c> dialogs by default to stay dependency-free;
/// handle <see cref="BrowseRequested"/> with <c>e.Handled = true</c> to substitute a custom picker.
/// </summary>
[TemplatePart(Name = PartDropArea, Type = typeof(FrameworkElement))]
[TemplatePart(Name = PartBrowseButton, Type = typeof(ButtonBase))]
[TemplatePart(Name = PartClearButton, Type = typeof(ButtonBase))]
public class FileDropZone : Control
{
    private const string PartDropArea = "PART_DropArea";
    private const string PartBrowseButton = "PART_BrowseButton";
    private const string PartClearButton = "PART_ClearButton";
    private const string PartRemoveItemButton = "PART_RemoveItemButton";

    private FrameworkElement? _dropArea;
    private ButtonBase? _browseButton;
    private ButtonBase? _clearButton;
    private ObservableCollection<string>? _selectedPaths;
    private bool _syncingSelection;
    private IDataObject? _cachedDragData;
    private bool _cachedDragValid;

    static FileDropZone()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(FileDropZone), new FrameworkPropertyMetadata(typeof(FileDropZone)));
    }

    /// <summary>Initializes a new instance of the <see cref="FileDropZone"/> class.</summary>
    public FileDropZone()
    {
        SetCurrentValue(SelectedPathsProperty, new ObservableCollection<string>());
        AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnTemplateButtonClick));
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() =>
        new FrameworkElementAutomationPeer(this);

    private bool IsReplaceMode => Mode == FileDropMode.SingleFile || MaxFiles == 1;

    #region Dependency properties

    /// <summary>Identifies the <see cref="Mode"/> dependency property.</summary>
    public static readonly DependencyProperty ModeProperty = DependencyProperty.Register(
        nameof(Mode), typeof(FileDropMode), typeof(FileDropZone), new PropertyMetadata(FileDropMode.SingleFile, OnFilterRuleChanged));

    /// <summary>Gets or sets whether a single file, multiple files, folders, or any path is accepted.</summary>
    public FileDropMode Mode
    {
        get => (FileDropMode)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    /// <summary>Identifies the <see cref="AcceptExtensions"/> dependency property.</summary>
    public static readonly DependencyProperty AcceptExtensionsProperty = DependencyProperty.Register(
        nameof(AcceptExtensions), typeof(string), typeof(FileDropZone), new PropertyMetadata(null, OnFilterRuleChanged));

    /// <summary>
    /// Gets or sets accepted file extensions as a comma- or semicolon-separated list
    /// (for example <c>".png; .jpg"</c> or <c>"*.msh, *.inp"</c>).
    /// </summary>
    public string? AcceptExtensions
    {
        get => (string?)GetValue(AcceptExtensionsProperty);
        set => SetValue(AcceptExtensionsProperty, value);
    }

    /// <summary>Identifies the <see cref="SelectedPaths"/> dependency property.</summary>
    public static readonly DependencyProperty SelectedPathsProperty = DependencyProperty.Register(
        nameof(SelectedPaths), typeof(ObservableCollection<string>), typeof(FileDropZone),
        new PropertyMetadata(null, OnSelectedPathsPropertyChanged));

    /// <summary>Gets or sets the collection of selected file or folder paths.</summary>
    public ObservableCollection<string>? SelectedPaths
    {
        get => (ObservableCollection<string>?)GetValue(SelectedPathsProperty);
        set => SetValue(SelectedPathsProperty, value);
    }

    /// <summary>Identifies the <see cref="SelectedPath"/> dependency property.</summary>
    public static readonly DependencyProperty SelectedPathProperty = DependencyProperty.Register(
        nameof(SelectedPath), typeof(string), typeof(FileDropZone),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedPathChanged));

    /// <summary>Gets or sets the primary (first) selected path, or <see langword="null"/> when empty.</summary>
    public string? SelectedPath
    {
        get => (string?)GetValue(SelectedPathProperty);
        set => SetValue(SelectedPathProperty, value);
    }

    /// <summary>Identifies the <see cref="MaxFiles"/> dependency property.</summary>
    public static readonly DependencyProperty MaxFilesProperty = DependencyProperty.Register(
        nameof(MaxFiles), typeof(int), typeof(FileDropZone), new PropertyMetadata(0, OnFilterRuleChanged));

    /// <summary>Gets or sets the maximum number of retained paths, or <c>0</c> for unlimited.</summary>
    public int MaxFiles
    {
        get => (int)GetValue(MaxFilesProperty);
        set => SetValue(MaxFilesProperty, value);
    }

    /// <summary>Identifies the <see cref="Title"/> dependency property.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(FileDropZone), new PropertyMetadata("Drop files here or click to browse"));

    /// <summary>Gets or sets the primary headline text displayed inside the drop zone.</summary>
    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>Identifies the <see cref="Subtitle"/> dependency property.</summary>
    public static readonly DependencyProperty SubtitleProperty = DependencyProperty.Register(
        nameof(Subtitle), typeof(string), typeof(FileDropZone), new PropertyMetadata(null));

    /// <summary>Gets or sets optional secondary helper text shown below <see cref="Title"/>.</summary>
    public string? Subtitle
    {
        get => (string?)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    /// <summary>Identifies the <see cref="DialogTitle"/> dependency property.</summary>
    public static readonly DependencyProperty DialogTitleProperty = DependencyProperty.Register(
        nameof(DialogTitle), typeof(string), typeof(FileDropZone), new PropertyMetadata(null));

    /// <summary>Gets or sets the OS browse dialog title.</summary>
    public string? DialogTitle
    {
        get => (string?)GetValue(DialogTitleProperty);
        set => SetValue(DialogTitleProperty, value);
    }

    /// <summary>Identifies the <see cref="IsReadOnly"/> dependency property.</summary>
    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(
        nameof(IsReadOnly), typeof(bool), typeof(FileDropZone), new PropertyMetadata(false));

    /// <summary>Gets or sets whether dropping, browsing, and clearing paths are disabled.</summary>
    public bool IsReadOnly
    {
        get => (bool)GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    private static readonly DependencyPropertyKey HasSelectionPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(HasSelection), typeof(bool), typeof(FileDropZone), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="HasSelection"/> read-only dependency property.</summary>
    public static readonly DependencyProperty HasSelectionProperty = HasSelectionPropertyKey.DependencyProperty;

    /// <summary>Gets whether one or more paths are currently selected.</summary>
    public bool HasSelection => (bool)GetValue(HasSelectionProperty);

    private static readonly DependencyPropertyKey IsDragOverPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(IsDragOver), typeof(bool), typeof(FileDropZone), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="IsDragOver"/> read-only dependency property.</summary>
    public static readonly DependencyProperty IsDragOverProperty = IsDragOverPropertyKey.DependencyProperty;

    /// <summary>Gets whether a valid drag payload is currently hovering over the drop zone.</summary>
    public bool IsDragOver => (bool)GetValue(IsDragOverProperty);

    private static readonly DependencyPropertyKey IsDragInvalidPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(IsDragInvalid), typeof(bool), typeof(FileDropZone), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="IsDragInvalid"/> read-only dependency property.</summary>
    public static readonly DependencyProperty IsDragInvalidProperty = IsDragInvalidPropertyKey.DependencyProperty;

    /// <summary>Gets whether the currently dragged payload contains no accepted paths.</summary>
    public bool IsDragInvalid => (bool)GetValue(IsDragInvalidProperty);

    #endregion

    #region Routed events

    /// <summary>Identifies the <see cref="BrowseRequested"/> routed event.</summary>
    public static readonly RoutedEvent BrowseRequestedEvent = EventManager.RegisterRoutedEvent(
        nameof(BrowseRequested), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(FileDropZone));

    /// <summary>Raised before opening the built-in browse dialog. Set <c>e.Handled = true</c> to replace the dialog.</summary>
    public event RoutedEventHandler BrowseRequested
    {
        add => AddHandler(BrowseRequestedEvent, value);
        remove => RemoveHandler(BrowseRequestedEvent, value);
    }

    /// <summary>Identifies the <see cref="FilesDropped"/> routed event.</summary>
    public static readonly RoutedEvent FilesDroppedEvent = EventManager.RegisterRoutedEvent(
        nameof(FilesDropped), RoutingStrategy.Bubble, typeof(EventHandler<FilesDroppedEventArgs>), typeof(FileDropZone));

    /// <summary>Raised when paths are accepted via drag-and-drop, browsing, or <see cref="AddPaths"/>.</summary>
    public event EventHandler<FilesDroppedEventArgs> FilesDropped
    {
        add => AddHandler(FilesDroppedEvent, value);
        remove => RemoveHandler(FilesDroppedEvent, value);
    }

    #endregion

    /// <inheritdoc />
    public override void OnApplyTemplate()
    {
        if (_dropArea is not null)
        {
            _dropArea.MouseLeftButtonUp -= OnDropAreaMouseLeftButtonUp;
        }

        if (_browseButton is not null)
        {
            _browseButton.Click -= OnBrowseButtonClick;
        }

        if (_clearButton is not null)
        {
            _clearButton.Click -= OnClearButtonClick;
        }

        ClearDragState();

        base.OnApplyTemplate();

        _dropArea = GetTemplateChild(PartDropArea) as FrameworkElement;
        _browseButton = GetTemplateChild(PartBrowseButton) as ButtonBase;
        _clearButton = GetTemplateChild(PartClearButton) as ButtonBase;

        if (_dropArea is not null)
        {
            _dropArea.MouseLeftButtonUp += OnDropAreaMouseLeftButtonUp;
        }

        if (_browseButton is not null)
        {
            _browseButton.Click += OnBrowseButtonClick;
        }

        if (_clearButton is not null)
        {
            _clearButton.Click += OnClearButtonClick;
        }
    }

    #region Public methods

    /// <summary>Opens the OS file or folder picker matching <see cref="Mode"/> unless <see cref="BrowseRequested"/> handles it.</summary>
    public void Browse()
    {
        if (IsReadOnly || !IsEnabled)
        {
            return;
        }

        var args = new RoutedEventArgs(BrowseRequestedEvent, this);
        RaiseEvent(args);
        if (args.Handled)
        {
            return;
        }

        var owner = Window.GetWindow(this);
        if (Mode == FileDropMode.Folder)
        {
            var dialog = new OpenFolderDialog
            {
                Multiselect = MaxFiles != 1,
            };
            if (DialogTitle is { } title)
            {
                dialog.Title = title;
            }

            if (dialog.ShowDialog(owner) == true)
            {
                AddPaths(dialog.FolderNames);
            }

            return;
        }

        var fileDialog = new OpenFileDialog
        {
            Multiselect = !IsReplaceMode,
            Filter = BuildDialogFilter(AcceptExtensions),
        };
        if (DialogTitle is { } fileTitle)
        {
            fileDialog.Title = fileTitle;
        }

        if (fileDialog.ShowDialog(owner) == true)
        {
            AddPaths(fileDialog.FileNames);
        }
    }

    /// <summary>Adds filtered paths to <see cref="SelectedPaths"/> and raises <see cref="FilesDropped"/>.</summary>
    public void AddPaths(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (IsReadOnly)
        {
            return;
        }

        var accepted = FilterPaths(paths);
        if (accepted.Count == 0)
        {
            return;
        }

        ApplyAcceptedPaths(accepted);
    }

    /// <summary>Removes a single path from <see cref="SelectedPaths"/>.</summary>
    public bool RemovePath(string path)
    {
        if (IsReadOnly || string.IsNullOrEmpty(path) || _selectedPaths is null)
        {
            return false;
        }

        return _selectedPaths.Remove(path);
    }

    /// <summary>Clears all selected paths.</summary>
    public void Clear()
    {
        if (IsReadOnly || _selectedPaths is null || _selectedPaths.Count == 0)
        {
            return;
        }

        _selectedPaths.Clear();
    }

    /// <summary>Filters candidate paths according to <see cref="Mode"/>, <see cref="AcceptExtensions"/>, and <see cref="MaxFiles"/>.</summary>
    internal IReadOnlyList<string> FilterPaths(
        IEnumerable<string> candidatePaths,
        Func<string, bool>? isDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(candidatePaths);
        isDirectory ??= Directory.Exists;
        var extensions = ParseExtensions(AcceptExtensions);
        var results = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in candidatePaths)
        {
            if (string.IsNullOrWhiteSpace(raw) || !seen.Add(raw))
            {
                continue;
            }

            var isDir = isDirectory(raw);
            switch (Mode)
            {
                case FileDropMode.SingleFile:
                case FileDropMode.MultipleFiles:
                    if (isDir || !MatchesExtensions(raw, extensions))
                    {
                        continue;
                    }

                    break;

                case FileDropMode.Folder:
                    if (!isDir)
                    {
                        continue;
                    }

                    break;

                case FileDropMode.Any:
                    if (!isDir && !MatchesExtensions(raw, extensions))
                    {
                        continue;
                    }

                    break;
            }

            results.Add(raw);

            if (IsReplaceMode)
            {
                break;
            }

            if (MaxFiles > 0 && results.Count >= MaxFiles)
            {
                break;
            }
        }

        return results;
    }

    #endregion

    #region Drag-and-drop overrides

    /// <inheritdoc />
    protected override void OnDragEnter(DragEventArgs e)
    {
        base.OnDragEnter(e);
        UpdateDragState(e);
    }

    /// <inheritdoc />
    protected override void OnDragOver(DragEventArgs e)
    {
        base.OnDragOver(e);
        UpdateDragState(e);
    }

    /// <inheritdoc />
    protected override void OnDragLeave(DragEventArgs e)
    {
        base.OnDragLeave(e);

        // Suppress leave events triggered solely when moving between nested visual children inside the control.
        var pos = e.GetPosition(this);
        if (ActualWidth > 0 && ActualHeight > 0 &&
            pos.X > 0 && pos.Y > 0 && pos.X < ActualWidth && pos.Y < ActualHeight)
        {
            return;
        }

        ClearDragState();
    }

    /// <inheritdoc />
    protected override void OnDrop(DragEventArgs e)
    {
        base.OnDrop(e);
        try
        {
            if (IsReadOnly || !IsEnabled)
            {
                return;
            }

            var dropped = ExtractDroppedPaths(e.Data);
            var accepted = FilterPaths(dropped);
            if (accepted.Count > 0)
            {
                ApplyAcceptedPaths(accepted);
                e.Handled = true;
            }
        }
        finally
        {
            ClearDragState();
        }
    }

    #endregion

    private static void OnFilterRuleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((FileDropZone)d)._cachedDragData = null;

    private void UpdateDragState(DragEventArgs e)
    {
        if (IsReadOnly || !IsEnabled)
        {
            e.Effects = DragDropEffects.None;
            SetValue(IsDragOverPropertyKey, false);
            SetValue(IsDragInvalidPropertyKey, false);
            e.Handled = true;
            return;
        }

        bool isValid;
        if (ReferenceEquals(e.Data, _cachedDragData))
        {
            isValid = _cachedDragValid;
        }
        else
        {
            isValid = CanAcceptDroppedData(e.Data);
            _cachedDragData = e.Data;
            _cachedDragValid = isValid;
        }

        e.Effects = isValid ? DragDropEffects.Copy : DragDropEffects.None;
        SetValue(IsDragOverPropertyKey, isValid);
        SetValue(IsDragInvalidPropertyKey, !isValid);
        e.Handled = true;
    }

    private bool CanAcceptDroppedData(IDataObject? data)
    {
        var dropped = ExtractDroppedPaths(data);
        var accepted = FilterPaths(dropped);
        if (accepted.Count == 0)
        {
            return false;
        }

        if (IsReplaceMode)
        {
            return true;
        }

        if (MaxFiles > 0 && (_selectedPaths?.Count ?? 0) >= MaxFiles)
        {
            return false;
        }

        if (_selectedPaths is null || _selectedPaths.Count == 0)
        {
            return true;
        }

        var existing = new HashSet<string>(_selectedPaths, StringComparer.OrdinalIgnoreCase);
        return accepted.Any(existing.Add);
    }

    private void ClearDragState()
    {
        _cachedDragData = null;
        _cachedDragValid = false;
        SetValue(IsDragOverPropertyKey, false);
        SetValue(IsDragInvalidPropertyKey, false);
    }

    private static string[] ExtractDroppedPaths(IDataObject? data)
    {
        if (data is null || !data.GetDataPresent(DataFormats.FileDrop))
        {
            return [];
        }

        return data.GetData(DataFormats.FileDrop) as string[] ?? [];
    }

    private ObservableCollection<string> EnsureSelectedPaths()
    {
        if (_selectedPaths is null)
        {
            SetCurrentValue(SelectedPathsProperty, new ObservableCollection<string>());
        }

        return _selectedPaths!;
    }

    private void ApplyAcceptedPaths(IReadOnlyList<string> accepted)
    {
        var target = EnsureSelectedPaths();
        var added = new List<string>();
        _syncingSelection = true;
        try
        {
            if (IsReplaceMode)
            {
                target.Clear();
                target.Add(accepted[0]);
                added.Add(accepted[0]);
            }
            else
            {
                var existing = new HashSet<string>(target, StringComparer.OrdinalIgnoreCase);
                foreach (var path in accepted)
                {
                    if (MaxFiles > 0 && target.Count >= MaxFiles)
                    {
                        break;
                    }

                    if (existing.Add(path))
                    {
                        target.Add(path);
                        added.Add(path);
                    }
                }
            }
        }
        finally
        {
            _syncingSelection = false;
        }

        _cachedDragData = null;
        SyncDerivedSelectionProperties();

        if (added.Count > 0)
        {
            RaiseEvent(new FilesDroppedEventArgs(FilesDroppedEvent, this, added));
        }
    }

    private static void OnSelectedPathsPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var zone = (FileDropZone)d;
        if (e.OldValue is ObservableCollection<string> oldCol)
        {
            CollectionChangedEventManager.RemoveHandler(oldCol, zone.OnSelectedPathsCollectionChanged);
        }

        zone._selectedPaths = e.NewValue as ObservableCollection<string>;
        if (zone._selectedPaths is not null)
        {
            CollectionChangedEventManager.AddHandler(zone._selectedPaths, zone.OnSelectedPathsCollectionChanged);
        }

        zone._cachedDragData = null;
        if (!zone._syncingSelection)
        {
            zone.SyncDerivedSelectionProperties();
        }
    }

    private void OnSelectedPathsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        _cachedDragData = null;
        if (!_syncingSelection)
        {
            SyncDerivedSelectionProperties();
        }
    }

    private static void OnSelectedPathChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var zone = (FileDropZone)d;
        if (zone._syncingSelection)
        {
            return;
        }

        var value = e.NewValue as string;
        zone._syncingSelection = true;
        try
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                zone._selectedPaths?.Clear();
            }
            else
            {
                var target = zone.EnsureSelectedPaths();
                if (target.Count == 0 || !string.Equals(target[0], value, StringComparison.OrdinalIgnoreCase))
                {
                    target.Clear();
                    target.Add(value);
                }
            }
        }
        finally
        {
            zone._syncingSelection = false;
        }

        zone.SetValue(HasSelectionPropertyKey, (zone._selectedPaths?.Count ?? 0) > 0);
    }

    private void SyncDerivedSelectionProperties()
    {
        _syncingSelection = true;
        try
        {
            SetCurrentValue(SelectedPathProperty, _selectedPaths?.FirstOrDefault());
            SetValue(HasSelectionPropertyKey, (_selectedPaths?.Count ?? 0) > 0);
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    private void OnDropAreaMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (IsReadOnly || !IsEnabled)
        {
            return;
        }

        if (e.OriginalSource is DependencyObject source &&
            (IsDescendantOf(source, _browseButton) || IsDescendantOf(source, _clearButton)))
        {
            return;
        }

        Browse();
        e.Handled = true;
    }

    private static bool IsDescendantOf(DependencyObject element, DependencyObject? ancestor)
    {
        if (ancestor is null)
        {
            return false;
        }

        for (var current = element; current is not null;)
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }

            current = current is Visual or Visual3D
                ? VisualTreeHelper.GetParent(current) ?? LogicalTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return false;
    }

    private void OnBrowseButtonClick(object sender, RoutedEventArgs e) => Browse();

    private void OnClearButtonClick(object sender, RoutedEventArgs e) => Clear();

    private void OnTemplateButtonClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement { Name: PartRemoveItemButton, Tag: string path })
        {
            RemovePath(path);
            e.Handled = true;
        }
    }

    private static HashSet<string> ParseExtensions(string? raw)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return result;
        }

        foreach (var token in raw.Split([',', ';', '|', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var sanitized = token.TrimStart('*');
            if (sanitized.Length == 0 || sanitized == "." || sanitized == ".*")
            {
                // Wildcard ("*" / "*.*") disables extension filtering.
                return [];
            }

            var ext = sanitized.StartsWith('.') ? sanitized : "." + sanitized;
            if (ext.Length > 1)
            {
                result.Add(ext);
            }
        }

        return result;
    }

    private static bool MatchesExtensions(string path, HashSet<string> extensions)
    {
        if (extensions.Count == 0)
        {
            return true;
        }

        var ext = Path.GetExtension(path);
        return !string.IsNullOrEmpty(ext) && extensions.Contains(ext);
    }

    private static string BuildDialogFilter(string? acceptExtensions)
    {
        var extensions = ParseExtensions(acceptExtensions);
        if (extensions.Count == 0)
        {
            return "All files (*.*)|*.*";
        }

        var patterns = string.Join(";", extensions.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).Select(ext => $"*{ext}"));
        return $"Supported files ({patterns})|{patterns}|All files (*.*)|*.*";
    }
}
