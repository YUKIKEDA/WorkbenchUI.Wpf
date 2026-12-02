using System.Windows.Media;
using WorkbenchUI.Wpf.Controls;
using WorkbenchUI.Wpf.Gallery.Pages;

namespace WorkbenchUI.Wpf.Gallery.Infrastructure;

/// <summary>Represents a collapsible navigation category in the Gallery catalog.</summary>
public sealed record GalleryCategory(
    string Id,
    string Title,
    string Description,
    Geometry Icon,
    bool IsExpandedByDefault = false);

/// <summary>Describes a navigable page in the Gallery application.</summary>
public sealed record GalleryPageDescriptor(
    string Id,
    string Title,
    string Summary,
    string CategoryId,
    string PackageName,
    string Namespace,
    Geometry Icon,
    string[] Keywords,
    Func<IGalleryHost, object> CreatePage,
    bool IsFeatured = false,
    string? Badge = null,
    bool IsFullBleed = false);

/// <summary>Central registry of categories, pages, and keyword search across the Gallery.</summary>
public static class GalleryCatalog
{
    public const string HomePageId = "home";
    public const string SettingsPageId = "settings";

    public static IReadOnlyList<GalleryCategory> Categories { get; } =
    [
        new("foundation", "Foundation", "Design tokens, semantic brushes, typography, spacing, and built-in vector icons.", WorkbenchIcons.Layers, IsExpandedByDefault: true),
        new("basic-inputs", "Basic Inputs", "Core buttons, split actions, selection boxes, toggles, text entry, and sliders.", WorkbenchIcons.Edit, IsExpandedByDefault: true),
        new("engineering-inputs", "Engineering Inputs", "Precision numeric, vector, matrix, path, color, and shortcut capture controls.", WorkbenchIcons.Probe, IsExpandedByDefault: true),
        new("data-viz", "Data & Visualization", "Property inspectors, virtualized model trees, data grids, color maps, and diagnostic logs.", WorkbenchIcons.Grid, IsExpandedByDefault: false),
        new("nav-workflow", "Navigation & Workflow", "Shell navigation rails, command ribbons, tabs, expanders, process rails, wizards, and playback.", WorkbenchIcons.Menu, IsExpandedByDefault: true),
        new("feedback-windows", "Feedback & Windows", "Inline InfoBar banners, ToastHost notifications, progress indicators, windows, and shells.", WorkbenchIcons.Info, IsExpandedByDefault: false),
        new("interactive-preview", "Interactive & Preview", "Interactive command consoles, AI agent chat, image inspection, and lightweight 3D preview.", WorkbenchIcons.Sparkles, IsExpandedByDefault: true),
    ];

    public static GalleryPageDescriptor HomeDescriptor { get; } = new(
        Id: HomePageId,
        Title: "Home",
        Summary: "Overview of all WorkbenchUI.Wpf controls, packages, and interactive examples.",
        CategoryId: "gallery",
        PackageName: "WorkbenchUI.Wpf",
        Namespace: "WorkbenchUI.Wpf.Controls",
        Icon: WorkbenchIcons.Home,
        Keywords: ["home", "overview", "catalog", "components"],
        CreatePage: host => new HomePage(host),
        IsFullBleed: true);

    public static GalleryPageDescriptor SettingsDescriptor { get; } = new(
        Id: SettingsPageId,
        Title: "Settings",
        Summary: "Configure Dark/Light theme, dynamic accent colors, navigation pane mode, and keyboard shortcuts.",
        CategoryId: "gallery",
        PackageName: "WorkbenchUI.Wpf",
        Namespace: "WorkbenchUI.Wpf.Theming",
        Icon: WorkbenchIcons.Settings,
        Keywords: ["settings", "theme", "dark", "light", "accent", "preferences"],
        CreatePage: host => new SettingsPage(host),
        IsFullBleed: true);

    public static IReadOnlyList<GalleryPageDescriptor> Pages { get; } =
    [
        // Foundation (2)
        new("tokens", "Design Tokens", "Semantic surface/text/accent brushes, resolved live hex values, typography, and spacing scale.", "foundation",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Theming", WorkbenchIcons.Sun,
            ["tokens", "colors", "brushes", "accent", "typography", "spacing", "theme"],
            _ => new TokensPage(), IsFeatured: true, IsFullBleed: true),
        new("icons", "Icons", "Interactive browser for all built-in 16×16 stroke vector icons and XAML resource snippets.", "foundation",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Grid,
            ["icons", "vector", "geometry", "WorkbenchIcon", "WorkbenchIcons"],
            _ => new IconsPage(), IsFullBleed: true),

        // Basic Inputs (7)
        new("buttons", "Button & SplitButton", "Accent, Standard, Subtle, Danger, Icon buttons, DropDownButton, and SplitButton.", "basic-inputs",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.CursorClick,
            ["button", "accent", "subtle", "danger", "icon", "ButtonAssist", "DropDownButton", "SplitButton"],
            _ => new ButtonsPage(), IsFeatured: true, Badge: "Updated", IsFullBleed: true),
        new("check-radio", "CheckBox & RadioButton", "Two-state and three-state CheckBoxes paired with grouped RadioButtons.", "basic-inputs",
            "WorkbenchUI.Wpf", "System.Windows.Controls", WorkbenchIcons.Check,
            ["CheckBox", "RadioButton", "indeterminate", "choice", "option"],
            _ => new CheckRadioPage(), IsFullBleed: true),
        new("toggle-switch", "ToggleSwitch", "Immediate ON/OFF toggle control deriving from ToggleButton for live settings.", "basic-inputs",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.ToggleOn,
            ["ToggleSwitch", "switch", "toggle", "boolean"],
            _ => new ToggleSwitchPage(), IsFullBleed: true),
        new("combo-box", "ComboBox & CheckComboBox", "Standard and editable ComboBox alongside multi-select CheckComboBox with Select All.", "basic-inputs",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Checklist,
            ["ComboBox", "CheckComboBox", "dropdown", "multiselect", "SelectAll"],
            _ => new ComboBoxPage(), IsFullBleed: true),
        new("text-inputs", "TextBox & SearchBox", "TextBox validation, debounced SearchBox filtering, PasswordBox, RichTextBox, Label, and Hyperlink.", "basic-inputs",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Search,
            ["TextBox", "SearchBox", "PasswordBox", "RichTextBox", "Label", "Hyperlink", "validation"],
            _ => new TextInputsPage(), IsFullBleed: true),
        new("editable-text-box", "EditableTextBox", "Read-only display text with explicit Edit / Commit / Cancel toggle and double-click support.", "basic-inputs",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Rename,
            ["EditableTextBox", "readonly", "inline", "edit", "rename", "commit"],
            _ => new EditableTextBoxPage(), Badge: "New", IsFullBleed: true),
        new("sliders", "Slider & RangeSlider", "Single-value Slider with tick snapping and dual-thumb RangeSlider bound to ColorScale.", "basic-inputs",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Sliders,
            ["Slider", "RangeSlider", "range", "bounds", "interval"],
            _ => new SlidersPage(), IsFullBleed: true),

        // Engineering Inputs (8)
        new("numeric-box", "NumericBox", "Unit-aware numeric editor with spin buttons, scientific notation, validation, and IUnitProvider.", "engineering-inputs",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Hash,
            ["NumericBox", "number", "unit", "IUnitProvider", "scientific", "validation"],
            _ => new NumericBoxPage(), IsFeatured: true, Badge: "Updated", IsFullBleed: true),
        new("numeric-range-box", "NumericRangeBox", "Paired Min/Max NumericBox range input with shared unit conversion, AutoOrder, and AllowEqual validation.", "engineering-inputs",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Range,
            ["NumericRangeBox", "range", "bounds", "min", "max", "unit", "validation"],
            _ => new NumericRangeBoxPage(), IsFeatured: true, Badge: "New", IsFullBleed: true),
        new("vector3-box", "Vector3Box", "Composite nullable X/Y/Z vector editor with shared unit formatting and range limits.", "engineering-inputs",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Vector,
            ["Vector3Box", "vector", "xyz", "coordinates", "gravity"],
            _ => new Vector3BoxPage(), IsFullBleed: true),
        new("matrix-box", "MatrixBox", "Structured matrix cell grid supporting symmetric tensor mirroring and custom headers.", "engineering-inputs",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Matrix,
            ["MatrixBox", "matrix", "tensor", "symmetric", "stiffness"],
            _ => new MatrixBoxPage(), IsFullBleed: true),
        new("path-box", "PathBox", "File and folder path input with OS dialogs (OpenFile, SaveFile, Folder) and BrowseRequested hook.", "engineering-inputs",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.FolderOpen,
            ["PathBox", "file", "folder", "browse", "dialog"],
            _ => new PathBoxPage(), IsFullBleed: true),
        new("file-drop-zone", "FileDropZone", "Drag-and-drop and click-to-browse file or folder picker with extension filtering and multi-path chips.", "engineering-inputs",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.CloudUpload,
            ["FileDropZone", "drag", "drop", "upload", "file", "folder", "browse"],
            _ => new FileDropZonePage(), IsFeatured: true, Badge: "New", IsFullBleed: true),
        new("color-picker", "ColorPicker & ColorEditor", "Dropdown color swatch picker and embeddable HSV/RGB/Hex color editor with alpha support.", "engineering-inputs",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Palette,
            ["ColorPicker", "ColorEditor", "color", "palette", "alpha"],
            _ => new ColorPickerPage(), IsFullBleed: true),
        new("key-gesture-box", "KeyGestureBox", "Keyboard shortcut capture input with validation, Esc revert, and KeyGestureConverter serialization.", "engineering-inputs",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Keyboard,
            ["KeyGestureBox", "shortcut", "hotkey", "KeyGesture"],
            _ => new KeyGestureBoxPage(), IsFullBleed: true),

        // Data & Visualization (6)
        new("property-grid", "PropertyGrid", "Typed property inspector with search filtering, categories, and dynamic items.", "data-viz",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Properties,
            ["PropertyGrid", "inspector", "properties", "PropertyItem"],
            _ => new PropertyGridPage(), IsFeatured: true, IsFullBleed: true),
        new("model-tree", "ModelTree & TreeView", "Virtualized engineering ModelTree (2,000+ nodes, eye visibility, F2 rename) plus standard TreeView.", "data-viz",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Layers,
            ["ModelTree", "TreeView", "tree", "virtualized", "hierarchy", "TreeNode"],
            _ => new ModelTreePage(), IsFeatured: true, IsFullBleed: true),
        new("data-grid", "DataGrid & ListView", "High-density engineering table styling with grouping, RowDetails, IDataErrorInfo validation, and ListView.", "data-viz",
            "WorkbenchUI.Wpf", "System.Windows.Controls", WorkbenchIcons.Table,
            ["DataGrid", "ListView", "GridView", "table", "DataGridAssist", "validation"],
            _ => new DataGridPage(), IsFullBleed: true),
        new("multi-header-datagrid", "MultiHeaderDataGrid", "Virtualized table with multi-level grouped headers, collapsible column groups, header sorting/resizing, and auto cell templates.", "data-viz",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Layout,
            ["MultiHeaderDataGrid", "MultiHeaderColumn", "grouped", "multiheader", "DataGrid", "virtualized"],
            _ => new MultiHeaderDataGridPage(), IsFeatured: true, Badge: "New", IsFullBleed: true),
        new("color-map", "ColorMap & Scale", "Continuous/discrete LUT legends, live contour pixel preview, and paired ColorScaleEditor.", "data-viz",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Contour,
            ["ColorMap", "ColorMapLegend", "ColorScale", "ColorScaleEditor", "lut"],
            _ => new ColorMapPage(), IsFullBleed: true),
        new("log-console", "LogConsole", "Thread-safe 5,000-line diagnostic log console with timestamps, level filtering, and burst support.", "data-viz",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Terminal,
            ["LogConsole", "LogBuffer", "logging", "diagnostics"],
            _ => new LogConsolePage(), IsFullBleed: true),

        // Navigation & Workflow (7)
        new("navigation-view", "NavigationView", "Collapsible left navigation sidebar and compact icon rail with nested child flyouts.", "nav-workflow",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Sidebar,
            ["NavigationView", "NavigationViewItem", "sidebar", "rail", "flyout", "navigation"],
            _ => new NavigationViewPage(), IsFeatured: true, Badge: "New", IsFullBleed: true),
        new("ribbon", "Ribbon", "Compact contextual command ribbon with tabs, button groups, and quick actions.", "nav-workflow",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Ribbon,
            ["WorkbenchRibbon", "ribbon", "tabs", "commands"],
            _ => new RibbonPage(), IsFullBleed: true),
        new("navigation-menus", "TabControl & Menus", "Menu, ContextMenu, TabControl, ListBox, ScrollBar, and ToolTip styling.", "nav-workflow",
            "WorkbenchUI.Wpf", "System.Windows.Controls", WorkbenchIcons.Menu,
            ["Menu", "ContextMenu", "TabControl", "ListBox", "ScrollBar", "ToolTip"],
            _ => new NavigationPage(), IsFullBleed: true),
        new("expander-containers", "Expander & Containers", "Collapsible Expander sections, GroupBox framing, and layered panel surfaces.", "nav-workflow",
            "WorkbenchUI.Wpf", "System.Windows.Controls", WorkbenchIcons.ChevronDown,
            ["Expander", "GroupBox", "container", "accordion", "panel"],
            _ => new ExpanderPage(), IsFullBleed: true),
        new("process-rail", "ProcessRail & ChapterHost", "Guided sequential workflow stepper with Locked/Current/Completed/Stale states and chapter host.", "nav-workflow",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.ArrowRight,
            ["ProcessRail", "ProcessRailItem", "ChapterHost", "ChapterHostItem", "workflow"],
            _ => new ProcessRailPage(), Badge: "New", IsFullBleed: true),
        new("wizard", "Wizard & StepIndicator", "Multi-step guided configuration Wizard with CanGoNext gating and standalone StepIndicator.", "nav-workflow",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Sparkles,
            ["Wizard", "WizardStep", "StepIndicator", "steps"],
            _ => new WizardPage(), IsFullBleed: true),
        new("playback-bar", "PlaybackBar", "Index-based simulation animation transport bar with FPS control, looping, and keyboard shortcuts.", "nav-workflow",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Play,
            ["PlaybackBar", "animation", "playback", "frames", "transient"],
            _ => new PlaybackBarPage(), IsFullBleed: true),

        // Feedback & Windows (5)
        new("info-bar", "InfoBar", "Persistent inline notification banner with Info/Success/Warning/Error levels and ActionContent.", "feedback-windows",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Info,
            ["InfoBar", "banner", "alert", "notification"],
            _ => new InfoBarPage(), IsFullBleed: true),
        new("toast-host", "ToastHost", "Transient bottom-right toast notification stack with severity stripes and auto-dismiss timers.", "feedback-windows",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Bell,
            ["ToastHost", "toast", "notification", "alert"],
            _ => new ToastHostPage(), IsFullBleed: true),
        new("progress", "Progress & BusyOverlay", "ProgressBar, vector ProgressRing, cancellable ProgressDisplay, and BusyOverlay.", "feedback-windows",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Hourglass,
            ["ProgressBar", "ProgressRing", "ProgressDisplay", "BusyOverlay", "spinner", "loading"],
            _ => new ProgressPage(), IsFullBleed: true),
        new("windows-dialogs", "Windows & Dialogs", "Custom-chrome WorkbenchWindow, WorkbenchDialogWindow, and WorkbenchMessageBox.", "feedback-windows",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Window,
            ["WorkbenchWindow", "WorkbenchDialogWindow", "WorkbenchMessageBox", "dialog", "modal"],
            _ => new WindowsPage(), IsFullBleed: true),
        new("shell", "Shell & ToolBars", "ToolBarTray overflow handling, StatusBar telemetry, and GridSplitter multi-pane layout.", "feedback-windows",
            "WorkbenchUI.Wpf", "System.Windows.Controls", WorkbenchIcons.Toolbar,
            ["ToolBar", "ToolBarTray", "StatusBar", "GridSplitter", "shell"],
            _ => new ShellPage(), IsFullBleed: true),

        // Interactive & Preview (4)
        new("command-console", "CommandConsole", "Interactive engineering REPL with Up/Down history, Tab autocomplete, Ctrl+L clear, and severity coloring.", "interactive-preview",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Terminal,
            ["CommandConsole", "repl", "terminal", "cli", "console", "history", "autocomplete"],
            _ => new CommandConsolePage(), IsFeatured: true, Badge: "New", IsFullBleed: true),
        new("agent-chat-view", "AgentChatView", "Role-differentiated AI agent conversation view with tool call cards, streaming, and suggestion chips.", "interactive-preview",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Chat,
            ["AgentChatView", "ai", "agent", "chat", "assistant", "streaming", "tool"],
            _ => new AgentChatViewPage(), IsFeatured: true, Badge: "New", IsFullBleed: true),
        new("image-viewer", "ImageViewer", "Zoomable/pannable image previewer with cursor-centered scaling, rotation, and checkerboard backdrop.", "interactive-preview",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Image,
            ["ImageViewer", "image", "preview", "zoom", "pan", "rotate"],
            _ => new ImageViewerPage(), Badge: "New", IsFullBleed: true),
        new("model-3d-preview", "Model3DPreview", "Zero-dependency pure WPF Viewport3D preview with orbit/pan/zoom, camera presets, and OBJ/STL loader.", "interactive-preview",
            "WorkbenchUI.Wpf", "WorkbenchUI.Wpf.Controls", WorkbenchIcons.Wireframe,
            ["Model3DPreview", "Model3DLoader", "3d", "obj", "stl", "preview", "viewport"],
            _ => new Model3DPreviewPage(), Badge: "New", IsFullBleed: true),
    ];

    /// <summary>Gets all navigable pages including Home, catalog pages, and Settings.</summary>
    public static IEnumerable<GalleryPageDescriptor> AllNavigablePages
    {
        get
        {
            yield return HomeDescriptor;
            foreach (var page in Pages)
            {
                yield return page;
            }

            yield return SettingsDescriptor;
        }
    }

    /// <summary>Finds a descriptor by identifier, returning null if unknown.</summary>
    public static GalleryPageDescriptor? FindById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        if (string.Equals(id, HomePageId, StringComparison.OrdinalIgnoreCase))
        {
            return HomeDescriptor;
        }

        if (string.Equals(id, SettingsPageId, StringComparison.OrdinalIgnoreCase))
        {
            return SettingsDescriptor;
        }

        return Pages.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Looks up a category by identifier.</summary>
    public static GalleryCategory? GetCategory(string categoryId) =>
        Categories.FirstOrDefault(c => string.Equals(c.Id, categoryId, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Searches catalog pages (plus Settings) by title, summary, package, category, or keywords,
    /// returning up to 12 ranked matches.
    /// </summary>
    public static IReadOnlyList<GalleryPageDescriptor> Search(string? query)
    {
        var q = query?.Trim();
        if (string.IsNullOrEmpty(q))
        {
            return [];
        }

        var scored = new List<(int Score, GalleryPageDescriptor Descriptor)>();
        foreach (var page in AllNavigablePages)
        {
            var categoryTitle = GetCategory(page.CategoryId)?.Title ?? page.CategoryId;
            var score = 0;

            if (page.Title.StartsWith(q, StringComparison.OrdinalIgnoreCase))
            {
                score = 100;
            }
            else if (page.Title.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                score = 80;
            }
            else if (page.Keywords.Any(k => k.StartsWith(q, StringComparison.OrdinalIgnoreCase)))
            {
                score = 65;
            }
            else if (page.Keywords.Any(k => k.Contains(q, StringComparison.OrdinalIgnoreCase)))
            {
                score = 50;
            }
            else if (categoryTitle.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                     page.PackageName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                     page.Summary.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                score = 30;
            }

            if (score > 0)
            {
                scored.Add((score, page));
            }
        }

        return scored
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Descriptor.Title, StringComparer.OrdinalIgnoreCase)
            .Take(12)
            .Select(x => x.Descriptor)
            .ToList();
    }
}
