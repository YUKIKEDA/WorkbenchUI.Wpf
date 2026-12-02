# WorkbenchUI.Wpf

.NET 10 / WPF 向けの、**ゼロ依存**・高密度・無彩色 UI コンポーネントライブラリです（CAD / CAE・科学技術・エンジニアリングツール向け）。

> **[English README](README.md)** | **[設計意思決定ドキュメント (ADRs)](docs/design-decisions.md)** | **[ライセンス (MIT)](LICENSE)**

---

## 特長

- **外部依存ゼロ (`WorkbenchUI.Wpf`)**: .NET 10 / WPF 標準アセンブリのみで構成され、サードパーティ NuGet 依存を持たない純粋な MIT ライセンスライブラリです。
- **高密度・低彩度デザイン**: コントロール高さ 26 px・4 px スペーシンググリッド・角丸 2 px を基調とし、コンター色や 3D ビューポートの視認性を妨げない Dark / Light テーマを提供します。
- **実行時テーマ・アクセント切替**: `ThemeManager`（`SetTheme` / `SetAccent` / `ResetAccent` / `GetSystemTheme`）により、テーマおよびアクセントカラー（Hover / Pressed / Muted を HSL で自動派生）を動的に切り替えられます。
- **統一 XAML 名前空間**: `xmlns:wb="https://schemas.workbenchui.dev/wpf"` の 1 行ですべてのコアコントロールとテーマ機能を利用できます。
- **ライブ確認用 Gallery & 統合 CAE デモアプリ**:
  - `samples/WorkbenchUI.Wpf.Gallery` — 全コアコントロール・デザイントークン・XAML/C# スニペット・テーマ/アクセント変更を対話的に試せるコンポーネントギャラリー（外部依存ゼロ）。
  - `samples/WorkbenchUI.Wpf.Demo` — `Study Setup` → `Solver & Charts`（`ScottPlot.WPF`）→ `3D Static/Transient 結果表示`（`Silk.NET` Direct3D 11）→ `Results Matrix`（`MultiHeaderDataGrid`）と `CommandConsole` REPL・`AgentChatView` を一貫連携させた `Dirkster.AvalonDock` 統合 CAE ワークフローアプリ。

---

## クイックスタート

**対象フレームワーク**: `.NET 10` (`net10.0-windows`)

1. `WorkbenchUI.Wpf` を参照します。
2. `App.xaml` に `WorkbenchTheme` を追加します。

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

3. XAML で `xmlns:wb="https://schemas.workbenchui.dev/wpf"` を宣言して利用します。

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

4. 実行時のテーマ・アクセント切り替え:

```csharp
using System.Windows.Media;
using WorkbenchUI.Wpf.Theming;

ThemeManager.SetTheme(WorkbenchThemeVariant.Light);
ThemeManager.SetAccent(Color.FromRgb(0x2E, 0xA0, 0x43));
ThemeManager.ResetAccent();
```

---

## 主なセマンティックトークン (`DynamicResource`)

- **サーフェス**: `Wb.Brush.Surface.Window`, `Wb.Brush.Surface.Panel`, `Wb.Brush.Surface.Elevated`
- **コントロール状態**: `Wb.Brush.Control.Background`, `Wb.Brush.Control.Hover`, `Wb.Brush.Control.Pressed`
- **境界・フォーカス**: `Wb.Brush.Border.Default`, `Wb.Brush.Border.Focus`
- **テキスト**: `Wb.Brush.Text.Primary`, `Muted`, `Secondary`, `Disabled`, `OnAccent`
- **アクセント**: `Wb.Brush.Accent.Default`, `Hover`, `Pressed`, `Muted`
- **ステータス**: `Wb.Brush.Info`, `Wb.Brush.Success`, `Wb.Brush.Warning`, `Wb.Brush.Error`
- **タイポグラフィ**: `Wb.FontFamily.Default`, `Wb.FontFamily.Monospace`, `Wb.FontSize.S` / `M` / `L`

---

## コントロール一覧 (`WorkbenchUI.Wpf`)

| カテゴリ | コントロール / API |
| --- | --- |
| **テーマ・アイコン** | `WorkbenchTheme`, `ThemeManager`, `WorkbenchThemeVariant`, `WorkbenchIcon`, `WorkbenchIcons` (100 種以上のベクタアイコン), `ButtonAssist` |
| **ウィンドウ・シェル** | `WorkbenchWindow`, `WorkbenchDialogWindow`, `WorkbenchMessageBox`, `NavigationView` (`NavigationViewItem`, `NavigationViewItemHeader`, `NavigationViewItemSeparator`), `WorkbenchRibbon`, `InfoBar`, `ToastHost`, `BusyOverlay` |
| **技術・数値入力** | `NumericBox` (`double?`・指数表記・`IUnitProvider`), `NumericRangeBox`, `Vector3Box`, `MatrixBox`, `RangeSlider`, `PathBox`, `FileDropZone`, `EditableTextBox`, `SearchBox`, `CheckComboBox`, `KeyGestureBox`, `ToggleSwitch`, `ColorPicker`, `ColorEditor`, `DropDownButton`, `SplitButton` |
| **データ・可視化・ログ** | `PropertyGrid` (`PropertyItem`, `TextPropertyItem`, `BoolPropertyItem`, `NumericPropertyItem`, `ChoicePropertyItem`, `PathPropertyItem`, `ColorPropertyItem`, `Vector3PropertyItem`), `ModelTree` (`TreeNode`, `ITreeNode`, `IRenamableNode`), `MultiHeaderDataGrid` (`MultiHeaderColumn`), `ColorMapLegend`, `ColorScale`, `ColorScaleEditor`, `LogConsole`, `LogBuffer`, `DataGridAssist` |
| **ワークフロー・進捗** | `PlaybackBar`, `ProcessRail`, `ChapterHost`, `Wizard`, `WizardStep`, `StepIndicator`, `ProgressDisplay`, `ProgressRing` |
| **インタラクティブ・プレビュー** | `CommandConsole`, `AgentChatView` (`AgentChatMessage`, `AgentToolCall`), `ImageViewer`, `Model3DPreview`, `Model3DLoader` |
| **標準コントロールスタイル** | `Button`, `TextBox`, `PasswordBox`, `RichTextBox`, `ComboBox`, `CheckBox`, `RadioButton`, `ListBox`, `ListView` (`GridView`), `TreeView`, `DataGrid`, `TabControl`, `Menu`, `ToolBar`, `StatusBar`, `Expander`, `GroupBox`, `Slider`, `ProgressBar`, `ScrollBar`, `ToolTip`, `GridSplitter` |

---

## ビルド・テスト・サンプル起動

```bash
dotnet build WorkbenchUI.Wpf.slnx -c Release
dotnet test WorkbenchUI.Wpf.slnx -c Release
```

**コンポーネントギャラリー**（ゼロ依存コアの対話カタログ）:

```bash
dotnet run --project samples/WorkbenchUI.Wpf.Gallery
```

**統合 CAE デモアプリ**（AvalonDock + ScottPlot + Direct3D 11 3D ビューポート連携例）:

```bash
dotnet run --project samples/WorkbenchUI.Wpf.Demo
```

> **補足**: `samples/WorkbenchUI.Wpf.Demo` は外部ライブラリ連携の実装例として `ScottPlot.WPF`・`Silk.NET`・`Dirkster.AvalonDock`（Ms-PL ライセンス）を参照しています。コアライブラリ `src/WorkbenchUI.Wpf` 自体は一切の外部依存を持ちません。

---

## ライセンス

[MIT License](LICENSE)
