# WorkbenchUI.Wpf

Zero-dependency theme foundation, semantic design tokens, built-in vector icons, and high-density engineering workbench controls for WPF on .NET 10.

## Highlights

- **Theme Foundation**: `WorkbenchTheme` (`Dark` / `Light`) and `ThemeManager` (`SetTheme`, `SetAccent`, `ResetAccent`, `GetSystemTheme`, `ThemeChanged`), plus `WorkbenchIcons` (100+ vector icons)
- **Windowing & Shell**: `WorkbenchWindow`, `WorkbenchDialogWindow`, `WorkbenchMessageBox`, `NavigationView`, `WorkbenchRibbon`, `InfoBar`, `ToastHost`, `BusyOverlay`
- **Engineering Inputs**: `NumericBox`, `NumericRangeBox`, `Vector3Box`, `MatrixBox`, `RangeSlider`, `PathBox`, `FileDropZone`, `EditableTextBox`, `SearchBox`, `CheckComboBox`, `KeyGestureBox`, `ToggleSwitch`, `ColorPicker`, `ColorEditor`, `DropDownButton`, `SplitButton`
- **Data & Workflow**: `PropertyGrid`, `ModelTree`, `MultiHeaderDataGrid` (`MultiHeaderColumn`), `ColorMapLegend`, `ColorScaleEditor`, `LogConsole` / `LogBuffer`, `PlaybackBar`, `ProcessRail`, `ChapterHost`, `Wizard`, `StepIndicator`, `ProgressDisplay`, `ProgressRing`
- **Interactive & Preview**: `CommandConsole`, `AgentChatView`, `ImageViewer`, `Model3DPreview` (`Model3DLoader`)
- **Styled Standard Controls**: `Button`, `TextBox`, `PasswordBox`, `RichTextBox`, `ComboBox`, `CheckBox`, `RadioButton`, `ListBox`, `ListView` (`GridView`), `TreeView`, `DataGrid`, `TabControl`, `Menu`, `ToolBar`, `StatusBar`, `Expander`, `GroupBox`, `Slider`, `ProgressBar`, `ScrollBar`, `ToolTip`, `GridSplitter`

## Quick Start

Add `WorkbenchTheme` to `App.xaml`:

```xml
<Application xmlns:wb="https://schemas.workbenchui.dev/wpf">
    <Application.Resources>
        <wb:WorkbenchTheme Theme="Dark" />
    </Application.Resources>
</Application>
```

Use `xmlns:wb="https://schemas.workbenchui.dev/wpf"` in your XAML windows and controls, and call `ThemeManager.SetTheme(...)` or `ThemeManager.SetAccent(...)` to customize colors at runtime.
