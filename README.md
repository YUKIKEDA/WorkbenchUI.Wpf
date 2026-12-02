# WorkbenchUI.Wpf

A high-density, low-chroma, **zero-dependency** WPF UI library for engineering, CAD/CAE, and scientific desktop applications on .NET 10.

> **[日本語版 README (Japanese Overview)](README.ja.md)** | **[Architecture & Design Decisions (ADRs)](docs/design-decisions.md)** | **[License (MIT)](LICENSE)**

---

## Key Features

- **Zero external dependencies**: `WorkbenchUI.Wpf` relies strictly on built-in .NET 10 / WPF framework assemblies—no third-party NuGet dependencies and pure MIT licensing.
- **High-density, neutral-gray aesthetic**: Compact 26 px control height, 4 px spacing grid, 2 px corner radius, and low-saturation Dark & Light themes designed so UI chrome never competes with data visualizations or 3D viewports.
- **Runtime theming & dynamic accents**: Switch between `Dark` and `Light` variants, sync with the Windows system theme (`ThemeManager.GetSystemTheme`), or apply any custom accent color at runtime via `ThemeManager` with automatic HSL hover/pressed/muted shade derivation.
- **Unified XAML namespace**: Map every core control and theme element from a single URI: `xmlns:wb="https://schemas.workbenchui.dev/wpf"`.
- **Interactive Gallery & Integrated CAE Demo**:
  - `samples/WorkbenchUI.Wpf.Gallery` — interactive component browser covering all controls, design tokens, live XAML/C# snippets, and dynamic theme/accent previews (zero external dependencies).
  - `samples/WorkbenchUI.Wpf.Demo` — integrated CAE workflow application linking `Study Setup` → `Solver & Charts` (`ScottPlot.WPF`) → `3D Static/Transient Post-Processing` (`Silk.NET` Direct3D 11) → `Results Matrix` (`MultiHeaderDataGrid`), plus interactive `CommandConsole` REPL and `AgentChatView` inside `Dirkster.AvalonDock`.

---

## Quick Start

**Target Framework**: `.NET 10` (`net10.0-windows`)

1. Install or reference `WorkbenchUI.Wpf`.
2. Merge `WorkbenchTheme` into `App.xaml`:

```xml
<Application x:Class="MyApp.App"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:wb="https://schemas.workbenchui.dev/wpf">
    <Application.Resources>
        <wb:WorkbenchTheme Theme="Dark" />
    </Application.Resources>
</Application>
```

3. Use `xmlns:wb="https://schemas.workbenchui.dev/wpf"` in windows and views:

```xml
<wb:WorkbenchWindow x:Class="MyApp.MainWindow"
                    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    xmlns:wb="https://schemas.workbenchui.dev/wpf"
                    Title="Engineering Workbench" Width="1200" Height="800">
    <StackPanel Margin="12">
        <wb:NumericBox Value="1.5e-3" Unit="m" Width="160" />
        <Button Content="Run" Style="{DynamicResource Wb.Button.Accent}" Margin="0,8,0,0" />
    </StackPanel>
</wb:WorkbenchWindow>
```

4. Switch theme variants or accent colors at runtime:

```csharp
using System.Windows.Media;
using WorkbenchUI.Wpf.Theming;

ThemeManager.SetTheme(WorkbenchThemeVariant.Light);
ThemeManager.SetAccent(Color.FromRgb(0x2E, 0xA0, 0x43));
ThemeManager.ResetAccent();
```

---

## Semantic Design Tokens

Reference semantic brushes via `DynamicResource` so custom UI reacts automatically to runtime Dark/Light and accent switches:

| Token Key | Purpose |
| --- | --- |
| `Wb.Brush.Surface.Window`, `Wb.Brush.Surface.Panel`, `Wb.Brush.Surface.Elevated` | Window, panel, and elevated popup/card backgrounds |
| `Wb.Brush.Control.Background`, `Wb.Brush.Control.Hover`, `Wb.Brush.Control.Pressed` | Interactive control surface states |
| `Wb.Brush.Border.Default`, `Wb.Brush.Border.Focus` | Hairline dividers and keyboard focus rings |
| `Wb.Brush.Text.Primary`, `Muted`, `Secondary`, `Disabled`, `OnAccent` | High-contrast and muted neutral typography |
| `Wb.Brush.Accent.Default`, `Hover`, `Pressed`, `Muted` | Dynamic accent shades computed by `ThemeManager` |
| `Wb.Brush.Info`, `Wb.Brush.Success`, `Wb.Brush.Warning`, `Wb.Brush.Error` | Status badges, validation, and `InfoBar` / `ToastHost` states |
| `Wb.FontFamily.Default`, `Wb.FontFamily.Monospace`, `Wb.FontSize.S` / `M` / `L` | UI and numeric/monospace typography tokens |

---

## Controls Catalog (`WorkbenchUI.Wpf`)

| Category | Controls & Helpers |
| --- | --- |
| **Theming & Icons** | `WorkbenchTheme`, `ThemeManager`, `WorkbenchThemeVariant`, `WorkbenchIcon`, `WorkbenchIcons` (100+ vector icons), `ButtonAssist` |
| **Windows & Shell** | `WorkbenchWindow`, `WorkbenchDialogWindow`, `WorkbenchMessageBox`, `NavigationView` (`NavigationViewItem`, `NavigationViewItemHeader`, `NavigationViewItemSeparator`), `WorkbenchRibbon`, `InfoBar`, `ToastHost`, `BusyOverlay` |
| **Engineering Inputs** | `NumericBox` (`double?`, scientific notation, `IUnitProvider`), `NumericRangeBox`, `Vector3Box`, `MatrixBox`, `RangeSlider`, `PathBox`, `FileDropZone`, `EditableTextBox`, `SearchBox`, `CheckComboBox`, `KeyGestureBox`, `ToggleSwitch`, `ColorPicker`, `ColorEditor`, `DropDownButton`, `SplitButton` |
| **Data & Post-Processing** | `PropertyGrid` (`PropertyItem`, `TextPropertyItem`, `BoolPropertyItem`, `NumericPropertyItem`, `ChoicePropertyItem`, `PathPropertyItem`, `ColorPropertyItem`, `Vector3PropertyItem`), `ModelTree` (`TreeNode`, `ITreeNode`, `IRenamableNode`), `MultiHeaderDataGrid` (`MultiHeaderColumn`), `ColorMapLegend`, `ColorScale`, `ColorScaleEditor`, `LogConsole`, `LogBuffer`, `DataGridAssist` |
| **Workflow & Progress** | `PlaybackBar`, `ProcessRail`, `ChapterHost`, `Wizard`, `WizardStep`, `StepIndicator`, `ProgressDisplay`, `ProgressRing` |
| **Interactive & Preview** | `CommandConsole`, `AgentChatView` (`AgentChatMessage`, `AgentToolCall`), `ImageViewer`, `Model3DPreview`, `Model3DLoader` |
| **Styled Standard WPF Controls** | `Button`, `TextBox`, `PasswordBox`, `RichTextBox`, `ComboBox`, `CheckBox`, `RadioButton`, `ListBox`, `ListView` (`GridView`), `TreeView`, `DataGrid`, `TabControl`, `Menu`, `ToolBar`, `StatusBar`, `Expander`, `GroupBox`, `Slider`, `ProgressBar`, `ScrollBar`, `ToolTip`, `GridSplitter` |

---

## Building & Running Samples

```bash
dotnet build WorkbenchUI.Wpf.slnx -c Release
dotnet test WorkbenchUI.Wpf.slnx -c Release
```

Run the interactive **Core Component Gallery** (zero third-party dependencies):

```bash
dotnet run --project samples/WorkbenchUI.Wpf.Gallery
```

Run the **Integrated CAE Demo Application** (AvalonDock workspace + ScottPlot charts + Direct3D 11 3D viewport scenes):

```bash
dotnet run --project samples/WorkbenchUI.Wpf.Demo
```

> **Note**: `samples/WorkbenchUI.Wpf.Demo` references third-party packages (`ScottPlot.WPF`, `Silk.NET`, and `Dirkster.AvalonDock`, which carries the Ms-PL license) purely as an example of integrating domain libraries with `WorkbenchUI.Wpf`.

---

## License

All code in `WorkbenchUI.Wpf` is licensed under the [MIT License](LICENSE).
