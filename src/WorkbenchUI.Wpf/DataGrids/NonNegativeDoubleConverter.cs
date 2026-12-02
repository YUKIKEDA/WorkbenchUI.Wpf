using System.Globalization;
using System.Windows.Data;

namespace WorkbenchUI.Wpf.Controls;

/// <summary>
/// Clamps numeric values to non-negative finite <see cref="double"/> values so WPF layout properties such as
/// <c>Width</c> do not emit binding errors on negative floating-point residuals (e.g., <c>DataGrid.CellsPanelHorizontalOffset</c>).
/// </summary>
public sealed class NonNegativeDoubleConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is double d && double.IsFinite(d) && d > 0)
        {
            return d;
        }

        return 0.0;
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
