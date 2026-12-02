using System.Windows;
using System.Windows.Controls;

namespace WorkbenchUI.Wpf.Gallery.Pages;

public partial class NumericRangeBoxPage : UserControl
{
    public NumericRangeBoxPage()
    {
        InitializeComponent();

        PlaygroundExample.Xaml = """
            <wb:NumericRangeBox LowerValue="0"
                                UpperValue="250"
                                Unit="MPa"
                                AutoOrder="False"
                                AllowEqual="True" />
            """;

        PlaygroundExample.CSharp = """
            if (StressRange.IsRangeValid)
            {
                RunSweep(StressRange.LowerValue, StressRange.UpperValue);
            }
            """;

        LabelsExample.Xaml = """
            <wb:NumericRangeBox LowerLabel="f₀"
                                UpperLabel="f₁"
                                Separator="→"
                                LowerValue="10"
                                UpperValue="2000"
                                Unit="Hz" />
            """;
    }

    private void StressRange_RangeChanged(object sender, RoutedEventArgs e)
    {
    }

    private void Swap_Click(object sender, RoutedEventArgs e) => StressRange.Swap();

    private void Invert_Click(object sender, RoutedEventArgs e)
    {
        StressRange.LowerValue = 300;
        StressRange.UpperValue = 100;
    }

    private void Clear_Click(object sender, RoutedEventArgs e) => StressRange.Clear();
}
