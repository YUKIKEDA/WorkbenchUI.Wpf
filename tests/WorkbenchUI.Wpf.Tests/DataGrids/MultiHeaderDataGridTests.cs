using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WorkbenchUI.Wpf.Controls;
using WorkbenchUI.Wpf.Theming;

namespace WorkbenchUI.Wpf.Tests.DataGrids;

public class MultiHeaderDataGridTests
{
    public enum MaterialKind
    {
        Metal,
        Composite,
        Polymer,
    }

    private sealed class SampleRow
    {
        public string Name { get; set; } = string.Empty;
        public double Stress { get; set; }
        public double Strain { get; set; }
        public bool IsActive { get; set; }
        public MaterialKind Kind { get; set; }
        public ImageSource? Icon { get; set; }
    }

    private sealed class ColumnsHost : INotifyPropertyChanged
    {
        private ObservableCollection<MultiHeaderColumn>? _columns =
        [
            new MultiHeaderColumn { Header = "Name", BindingPath = nameof(SampleRow.Name) },
        ];

        public ObservableCollection<MultiHeaderColumn>? Columns => _columns;

        public event PropertyChangedEventHandler? PropertyChanged;

        public void SetColumns(ObservableCollection<MultiHeaderColumn>? next)
        {
            _columns = next;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Columns)));
        }
    }

    private static MultiHeaderDataGrid CreateTemplatedGrid(out Grid headerGrid, out DataGrid innerDataGrid)
    {
        var grid = new MultiHeaderDataGrid();
        grid.BeginInit();
        grid.EndInit();
        grid.Measure(new Size(800, 400));
        grid.Arrange(new Rect(0, 0, 800, 400));
        grid.UpdateLayout();

        headerGrid = Assert.IsType<Grid>(grid.Template.FindName("PART_HeaderGrid", grid));
        innerDataGrid = Assert.IsType<DataGrid>(grid.Template.FindName("PART_DataGrid", grid));
        return grid;
    }

    [Fact]
    public void ColumnTreeHelpers_ComputeLeafCountDepthAndCollapsedLeaf_AndGuardCycles()
    {
        var leafA = new MultiHeaderColumn { Header = "σ_xx", BindingPath = "SigmaX" };
        var leafB = new MultiHeaderColumn { Header = "σ_yy", BindingPath = "SigmaY" };
        var normal = new MultiHeaderColumn { Header = "Normal" };
        normal.Children.Add(leafA);
        normal.Children.Add(leafB);

        var leafVm = new MultiHeaderColumn { Header = "σ_vM", BindingPath = "VonMises" };
        var stress = new MultiHeaderColumn { Header = "Stress" };
        stress.Children.Add(normal);
        stress.Children.Add(leafVm);

        Assert.True(stress.IsGroup);
        Assert.False(leafA.IsGroup);
        Assert.Equal(3, stress.GetVisibleLeafCount());
        Assert.Equal(3, stress.GetMaxDepth());
        Assert.Equal(3, stress.GetVisibleDepth());
        Assert.Same(leafA, stress.GetCollapsedLeaf());

        stress.IsExpanded = false;
        Assert.Equal(1, stress.GetVisibleLeafCount());
        Assert.Equal(3, stress.GetMaxDepth());
        Assert.Equal(1, stress.GetVisibleDepth());

        // Cyclic graph must terminate safely without StackOverflowException.
        var cycleA = new MultiHeaderColumn { Header = "A" };
        var cycleB = new MultiHeaderColumn { Header = "B" };
        cycleA.Children.Add(cycleB);
        cycleB.Children.Add(cycleA);
        Assert.True(cycleA.GetMaxDepth() >= 1);
        Assert.True(cycleA.GetVisibleLeafCount() >= 1);
        Assert.NotNull(cycleA.GetCollapsedLeaf());
    }

    [Fact]
    public void Template_BuildsMultiLevelHeaderSpans_AndSyncsDataGridColumns()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var grid = CreateTemplatedGrid(out var headerGrid, out var innerGrid);

                var idCol = new MultiHeaderColumn { Header = "ID", BindingPath = nameof(SampleRow.Name), Width = 80 };
                var metricsGroup = new MultiHeaderColumn { Header = "Metrics" };
                var sCol = new MultiHeaderColumn { Header = "Stress", BindingPath = nameof(SampleRow.Stress), Width = 100 };
                var eCol = new MultiHeaderColumn { Header = "Strain", BindingPath = nameof(SampleRow.Strain), Width = 100 };
                metricsGroup.Children.Add(sCol);
                metricsGroup.Children.Add(eCol);

                grid.Columns!.Add(idCol);
                grid.Columns.Add(metricsGroup);
                grid.ItemsSource = new ObservableCollection<SampleRow>
                {
                    new() { Name = "Part-A", Stress = 120.5, Strain = 0.002 },
                };

                Assert.Equal(3, innerGrid.Columns.Count);
                Assert.Equal(2, headerGrid.RowDefinitions.Count);
                // 3 visible leaf columns + 1 trailing star filler column
                Assert.Equal(4, headerGrid.ColumnDefinitions.Count);

                var headerBorders = headerGrid.Children.OfType<Border>().ToList();
                // 1 ID (RowSpan=2) + 1 Metrics (ColSpan=2) + 2 leaf headers + 1 trailing filler = 5 borders
                Assert.Equal(5, headerBorders.Count);

                var idBorder = headerBorders[0];
                Assert.Equal(0, Grid.GetRow(idBorder));
                Assert.Equal(2, Grid.GetRowSpan(idBorder));
                Assert.Equal(0, Grid.GetColumn(idBorder));

                var metricsBorder = headerBorders[1];
                Assert.Equal(0, Grid.GetRow(metricsBorder));
                Assert.Equal(1, Grid.GetRowSpan(metricsBorder));
                Assert.Equal(1, Grid.GetColumn(metricsBorder));
                Assert.Equal(2, Grid.GetColumnSpan(metricsBorder));
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void GroupCollapseAndExpand_UpdatesVisibleLeafCount_WhileKeepingHeaderDepthFixed()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var grid = CreateTemplatedGrid(out var headerGrid, out var innerGrid);

                var group = new MultiHeaderColumn { Header = "Tensor" };
                group.Children.Add(new MultiHeaderColumn { Header = "σ_xx", BindingPath = nameof(SampleRow.Stress) });
                group.Children.Add(new MultiHeaderColumn { Header = "σ_yy", BindingPath = nameof(SampleRow.Strain) });
                grid.Columns!.Add(group);

                Assert.Equal(2, grid.GetVisibleLeafColumns().Count);
                Assert.Equal(2, innerGrid.Columns.Count);
                Assert.Equal(2, headerGrid.RowDefinitions.Count);

                group.IsExpanded = false;
                Assert.Single(grid.GetVisibleLeafColumns());
                Assert.Single(innerGrid.Columns);
                Assert.Equal(2, headerGrid.RowDefinitions.Count);

                group.IsExpanded = true;
                Assert.Equal(2, grid.GetVisibleLeafColumns().Count);
                Assert.Equal(2, innerGrid.Columns.Count);
                Assert.Equal(2, headerGrid.RowDefinitions.Count);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void ExpandAllAndCollapseAll_RespectIsCollapsibleFlag()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var grid = CreateTemplatedGrid(out _, out var innerGrid);

                var fixedGroup = new MultiHeaderColumn { Header = "Identity", IsCollapsible = false };
                fixedGroup.Children.Add(new MultiHeaderColumn { Header = "Name", BindingPath = nameof(SampleRow.Name) });
                fixedGroup.Children.Add(new MultiHeaderColumn { Header = "Active", BindingPath = nameof(SampleRow.IsActive) });

                var dynamicGroup = new MultiHeaderColumn { Header = "Metrics", IsCollapsible = true };
                dynamicGroup.Children.Add(new MultiHeaderColumn { Header = "Stress", BindingPath = nameof(SampleRow.Stress) });
                dynamicGroup.Children.Add(new MultiHeaderColumn { Header = "Strain", BindingPath = nameof(SampleRow.Strain) });

                grid.Columns!.Add(fixedGroup);
                grid.Columns.Add(dynamicGroup);
                Assert.Equal(4, innerGrid.Columns.Count);

                grid.CollapseAllGroups();
                Assert.True(fixedGroup.IsExpanded);
                Assert.False(dynamicGroup.IsExpanded);
                Assert.Equal(3, innerGrid.Columns.Count);

                grid.ExpandAllGroups();
                Assert.True(dynamicGroup.IsExpanded);
                Assert.Equal(4, innerGrid.Columns.Count);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void ColumnsBinding_SettingNullPreservesBinding_AndClearsColumnsSafely()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var host = new ColumnsHost();
                var grid = CreateTemplatedGrid(out var headerGrid, out var innerGrid);
                grid.DataContext = host;
                grid.SetBinding(MultiHeaderDataGrid.ColumnsProperty, new Binding(nameof(ColumnsHost.Columns))
                {
                    Mode = BindingMode.OneWay,
                });

                Assert.Same(host.Columns, grid.Columns);
                Assert.Single(innerGrid.Columns);

                host.SetColumns(null);
                Assert.NotNull(BindingOperations.GetBinding(grid, MultiHeaderDataGrid.ColumnsProperty));
                Assert.Null(grid.Columns);
                Assert.Empty(innerGrid.Columns);
                Assert.Single(headerGrid.ColumnDefinitions); // Trailing filler only

                var replacement = new ObservableCollection<MultiHeaderColumn>
                {
                    new() { Header = "Stress", BindingPath = nameof(SampleRow.Stress) },
                    new() { Header = "Strain", BindingPath = nameof(SampleRow.Strain) },
                };
                host.SetColumns(replacement);
                Assert.Same(replacement, grid.Columns);
                Assert.Equal(2, innerGrid.Columns.Count);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void Sorting_ClickingLeafHeader_TogglesAscendingDescending_AndClearSortResets()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var grid = CreateTemplatedGrid(out var headerGrid, out _);
                grid.Columns!.Add(new MultiHeaderColumn { Header = "Name", BindingPath = nameof(SampleRow.Name) });
                grid.Columns.Add(new MultiHeaderColumn { Header = "Stress", BindingPath = nameof(SampleRow.Stress) });

                var items = new ObservableCollection<SampleRow>
                {
                    new() { Name = "B", Stress = 200 },
                    new() { Name = "A", Stress = 100 },
                    new() { Name = "C", Stress = 300 },
                };
                grid.ItemsSource = items;

                var stressHeaderButton = headerGrid.Children
                    .OfType<Border>()
                    .Select(b => (b.Child as Grid)?.Children.OfType<Button>().FirstOrDefault())
                    .Where(btn => btn is not null)
                    .ElementAt(1)!;

                // First click -> Ascending
                stressHeaderButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                var view = CollectionViewSource.GetDefaultView(items);
                var sortDesc = Assert.Single(view.SortDescriptions);
                Assert.Equal(nameof(SampleRow.Stress), sortDesc.PropertyName);
                Assert.Equal(ListSortDirection.Ascending, sortDesc.Direction);

                // Second click -> Descending
                stressHeaderButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                sortDesc = Assert.Single(view.SortDescriptions);
                Assert.Equal(ListSortDirection.Descending, sortDesc.Direction);

                // ClearSort resets SortDescriptions
                grid.ClearSort();
                Assert.Empty(view.SortDescriptions);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void AutoGenerateCellTemplates_CreatesTemplatesForBoolEnumImage_EvenWhenInitiallyEmpty_AndRespectsReadOnly()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var grid = CreateTemplatedGrid(out _, out var innerGrid);
                grid.Columns!.Add(new MultiHeaderColumn { Header = "Active", BindingPath = nameof(SampleRow.IsActive) });
                grid.Columns.Add(new MultiHeaderColumn { Header = "Kind", BindingPath = nameof(SampleRow.Kind) });
                grid.Columns.Add(new MultiHeaderColumn { Header = "Icon", BindingPath = nameof(SampleRow.Icon) });
                grid.Columns.Add(new MultiHeaderColumn { Header = "Name", BindingPath = nameof(SampleRow.Name) });

                // Empty typed collection should still resolve IEnumerable<SampleRow>.
                grid.ItemsSource = new ObservableCollection<SampleRow>();

                var activeCol = Assert.IsType<DataGridTemplateColumn>(innerGrid.Columns[0]);
                var kindCol = Assert.IsType<DataGridTemplateColumn>(innerGrid.Columns[1]);
                var iconCol = Assert.IsType<DataGridTemplateColumn>(innerGrid.Columns[2]);
                Assert.IsType<DataGridTextColumn>(innerGrid.Columns[3]);

                var rowObj = new SampleRow
                {
                    IsActive = true,
                    Kind = MaterialKind.Composite,
                    Icon = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 0, 0, 0, 255 }, 4),
                    Name = "Test",
                };

                var checkBox = Assert.IsType<CheckBox>(activeCol.CellTemplate!.LoadContent());
                checkBox.DataContext = rowObj;
                Assert.True(checkBox.IsEnabled);

                var combo = Assert.IsType<ComboBox>(kindCol.CellTemplate!.LoadContent());
                Assert.Equal(3, combo.Items.Count);

                Assert.IsType<Image>(iconCol.CellTemplate!.LoadContent());

                // ReadOnly disables auto-generated editor widgets.
                grid.IsReadOnly = true;
                var roActiveCol = Assert.IsType<DataGridTemplateColumn>(innerGrid.Columns[0]);
                var roCheckBox = Assert.IsType<CheckBox>(roActiveCol.CellTemplate!.LoadContent());
                Assert.False(roCheckBox.IsEnabled);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void InvalidWidths_NaNInfinityAndNegative_DoNotThrow()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var grid = CreateTemplatedGrid(out _, out var innerGrid);
                grid.RowHeight = double.NaN;
                grid.HeaderRowMinHeight = double.PositiveInfinity;

                grid.Columns!.Add(new MultiHeaderColumn
                {
                    Header = "InfWidth",
                    BindingPath = nameof(SampleRow.Name),
                    Width = double.PositiveInfinity,
                    MinWidth = -10,
                });
                grid.Columns.Add(new MultiHeaderColumn
                {
                    Header = "NegWidth",
                    BindingPath = nameof(SampleRow.Stress),
                    Width = -50,
                    MinWidth = double.NaN,
                });

                grid.ItemsSource = new ObservableCollection<SampleRow> { new() { Name = "OK", Stress = 1.0 } };

                Assert.Equal(2, innerGrid.Columns.Count);
                Assert.True(innerGrid.Columns[0].Width.IsSizeToCells);
                Assert.True(innerGrid.Columns[1].Width.IsSizeToCells);
                Assert.True(innerGrid.Columns[0].MinWidth >= 0);
                Assert.True(innerGrid.Columns[1].MinWidth >= 0);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void NonNegativeDoubleConverter_ClampsNegativeAndNonFiniteResiduals()
    {
        var converter = new NonNegativeDoubleConverter();

        Assert.Equal(0.0, converter.Convert(-0.08352668213465408, typeof(double), null, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(0.0, converter.Convert(-2.842170943040401E-14, typeof(double), null, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(0.0, converter.Convert(double.NaN, typeof(double), null, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(0.0, converter.Convert(double.PositiveInfinity, typeof(double), null, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(0.0, converter.Convert(0.0, typeof(double), null, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(18.0, converter.Convert(18.0, typeof(double), null, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void HeaderChrome_UsesCustomTransparentResizeThumb_AndHidesChevronWhenNotCollapsible()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var grid = CreateTemplatedGrid(out var headerGrid, out _);

                var fixedGroup = new MultiHeaderColumn { Header = "FixedGroup", IsCollapsible = false };
                fixedGroup.Children.Add(new MultiHeaderColumn { Header = "ColA", BindingPath = nameof(SampleRow.Name), Width = 100 });
                fixedGroup.Children.Add(new MultiHeaderColumn { Header = "ColB", BindingPath = nameof(SampleRow.Stress), Width = 100 });
                grid.Columns!.Add(fixedGroup);

                var borders = headerGrid.Children.OfType<Border>().ToList();
                Assert.True(grid.UseLayoutRounding);
                Assert.True(headerGrid.UseLayoutRounding);
                Assert.All(borders, b => Assert.Equal(Brushes.Transparent, b.Background));

                var fixedGroupBorder = borders[0];
                // Non-collapsible group must NOT draw a chevron Path inside its header DockPanel.
                Assert.Null(FindDescendant<System.Windows.Shapes.Path>(fixedGroupBorder));

                // Leaf header resize Thumb must have an explicit custom ControlTemplate (transparent border, not default Aero white bar).
                var leafBorder = borders[1];
                var thumb = FindDescendant<Thumb>(leafBorder);
                Assert.NotNull(thumb);
                Assert.NotNull(thumb.Template);
                Assert.Equal(Brushes.Transparent, thumb.Background);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void ScrollSync_IgnoresNestedCellScrollViewerEvents_AndSyncsDataGridScrollViewerOffset()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var cellSvFactory = new FrameworkElementFactory(typeof(ScrollViewer));
                cellSvFactory.SetValue(FrameworkElement.NameProperty, "NestedCellScroll");
                cellSvFactory.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
                var cellBody = new FrameworkElementFactory(typeof(Border));
                cellBody.SetValue(FrameworkElement.WidthProperty, 400.0);
                cellBody.SetValue(FrameworkElement.HeightProperty, 20.0);
                cellSvFactory.AppendChild(cellBody);
                var cellTemplate = new DataTemplate { VisualTree = cellSvFactory };
                cellTemplate.Seal();

                var grid = CreateTemplatedGrid(out _, out var innerGrid);
                grid.Columns!.Add(new MultiHeaderColumn
                {
                    Header = "Nested",
                    BindingPath = nameof(SampleRow.Name),
                    CellTemplate = cellTemplate,
                    Width = 100,
                });
                for (var i = 1; i < 6; i++)
                {
                    grid.Columns.Add(new MultiHeaderColumn
                    {
                        Header = $"Column {i}",
                        BindingPath = nameof(SampleRow.Name),
                        Width = 220,
                    });
                }

                grid.ItemsSource = new ObservableCollection<SampleRow>
                {
                    new() { Name = "LongValue_01", Stress = 100 },
                    new() { Name = "LongValue_02", Stress = 200 },
                };
                grid.Measure(new Size(600, 300));
                grid.Arrange(new Rect(0, 0, 600, 300));
                grid.UpdateLayout();

                var headerScroll = Assert.IsType<ScrollViewer>(grid.Template.FindName("PART_HeaderScrollViewer", grid));
                var dgScroll = Assert.IsType<ScrollViewer>(innerGrid.Template.FindName("DG_ScrollViewer", innerGrid)
                                ?? FindDescendant<ScrollViewer>(innerGrid));

                // Scroll DataGrid horizontally and flush layout so DG_ScrollViewer syncs PART_HeaderScrollViewer.
                dgScroll.ScrollToHorizontalOffset(120);
                grid.UpdateLayout();
                Assert.True(dgScroll.HorizontalOffset > 0);
                Assert.Equal(dgScroll.HorizontalOffset, headerScroll.HorizontalOffset, precision: 2);

                // Trigger a real ScrollChanged event on the nested cell ScrollViewer at offset 40.
                var nestedCellScroll = FindDescendantByName<ScrollViewer>(innerGrid, "NestedCellScroll");
                Assert.NotNull(nestedCellScroll);
                nestedCellScroll.ScrollToHorizontalOffset(40);
                grid.UpdateLayout();

                // Header scroll offset must track DG_ScrollViewer rather than following the nested cell ScrollViewer.
                Assert.Equal(dgScroll.HorizontalOffset, headerScroll.HorizontalOffset, precision: 2);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    private static T? FindDescendantByName<T>(DependencyObject root, string name) where T : FrameworkElement
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T typed && string.Equals(typed.Name, name, StringComparison.Ordinal))
            {
                return typed;
            }

            if (FindDescendantByName<T>(child, name) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

    private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T typed)
            {
                return typed;
            }

            if (FindDescendant<T>(child) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }
}
