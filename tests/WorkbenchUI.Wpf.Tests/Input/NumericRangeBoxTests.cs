using System.Windows;
using WorkbenchUI.Wpf.Controls;
using WorkbenchUI.Wpf.Theming;

namespace WorkbenchUI.Wpf.Tests.Input;

public class NumericRangeBoxTests
{
    [Fact]
    public void Validation_InvertedBounds_SetsInvalidWhenAutoOrderDisabled()
    {
        StaTestRunner.Run(() =>
        {
            var box = new NumericRangeBox
            {
                AutoOrder = false,
                LowerValue = 100.0,
                UpperValue = 20.0,
            };

            Assert.False(box.IsRangeValid);
            Assert.NotNull(box.ValidationError);
        });
    }

    [Fact]
    public void Validation_AllowEqualFalse_RejectsEqualBounds()
    {
        StaTestRunner.Run(() =>
        {
            var box = new NumericRangeBox
            {
                AllowEqual = true,
                LowerValue = 50.0,
                UpperValue = 50.0,
            };
            Assert.True(box.IsRangeValid);

            box.AllowEqual = false;
            Assert.False(box.IsRangeValid);
            Assert.NotNull(box.ValidationError);
        });
    }

    [Fact]
    public void AutoOrder_InvertedBounds_SwapsAutomaticallyOnce()
    {
        StaTestRunner.Run(() =>
        {
            var rangeEvents = 0;
            var box = new NumericRangeBox { AutoOrder = true };
            box.RangeChanged += (_, _) => rangeEvents++;

            box.LowerValue = 10.0;
            box.UpperValue = 50.0;
            Assert.Equal(2, rangeEvents);

            // Setting Lower > Upper triggers swap inside single SynchronizeAndNotify call
            box.LowerValue = 80.0;
            Assert.Equal(50.0, box.LowerValue);
            Assert.Equal(80.0, box.UpperValue);
            Assert.True(box.IsRangeValid);
            Assert.Equal(3, rangeEvents);
        });
    }

    [Fact]
    public void SwapAndClear_UpdateBoundsAndRaiseSingleRangeChangedEach()
    {
        StaTestRunner.Run(() =>
        {
            var rangeEvents = 0;
            var box = new NumericRangeBox
            {
                LowerValue = 5.0,
                UpperValue = 15.0,
            };
            box.RangeChanged += (_, _) => rangeEvents++;

            box.Swap();
            Assert.Equal(15.0, box.LowerValue);
            Assert.Equal(5.0, box.UpperValue);
            Assert.False(box.IsRangeValid);
            Assert.Equal(1, rangeEvents);

            box.Clear();
            Assert.Null(box.LowerValue);
            Assert.Null(box.UpperValue);
            Assert.True(box.IsRangeValid);
            Assert.Equal(2, rangeEvents);
        });
    }

    [Fact]
    public void Template_ResolvesLowerAndUpperNumericBoxes()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var box = new NumericRangeBox();
                box.BeginInit();
                box.EndInit();
                box.Measure(new Size(400, 40));
                box.Arrange(new Rect(0, 0, 400, 40));
                box.UpdateLayout();

                Assert.NotNull(box.Template);
                Assert.IsType<NumericBox>(box.Template.FindName("PART_LowerBox", box));
                Assert.IsType<NumericBox>(box.Template.FindName("PART_UpperBox", box));
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }
}
