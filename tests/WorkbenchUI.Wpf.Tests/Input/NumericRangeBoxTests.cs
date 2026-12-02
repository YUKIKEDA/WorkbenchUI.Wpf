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

    [Fact]
    public void Validation_SingleSidedNaN_AndMinimumGreaterThanMaximum_AreRejectedSafely()
    {
        StaTestRunner.Run(() =>
        {
            var nanLower = new NumericRangeBox { LowerValue = double.NaN, UpperValue = null };
            Assert.False(nanLower.IsRangeValid);

            var nanUpper = new NumericRangeBox { LowerValue = null, UpperValue = double.NaN };
            Assert.False(nanUpper.IsRangeValid);

            var nanLowerWithValue = new NumericRangeBox { LowerValue = double.NaN, UpperValue = 10.0 };
            Assert.False(nanLowerWithValue.IsRangeValid);

            var nanUpperWithValue = new NumericRangeBox { LowerValue = 1.0, UpperValue = double.NaN };
            Assert.False(nanUpperWithValue.IsRangeValid);

            var badLimits = new NumericRangeBox { Minimum = 100.0, Maximum = 10.0, LowerValue = 20.0, UpperValue = 50.0 };
            Assert.False(badLimits.IsRangeValid);

            var outOfRange = new NumericRangeBox { Minimum = 0.0, Maximum = 100.0, LowerValue = -5.0, UpperValue = 50.0 };
            Assert.False(outOfRange.IsRangeValid);

            // NumericBox with Minimum > Maximum must not throw during Spin keyboard interaction.
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var nb = new NumericBox { Minimum = 100.0, Maximum = 10.0, Value = 50.0 };
                nb.BeginInit();
                nb.EndInit();
                nb.Measure(new Size(160, 32));
                nb.Arrange(new Rect(0, 0, 160, 32));
                nb.UpdateLayout();

                var tb = Assert.IsType<System.Windows.Controls.TextBox>(nb.Template.FindName("PART_TextBox", nb));
                var upArgs = new System.Windows.Input.KeyEventArgs(
                    System.Windows.Input.Keyboard.PrimaryDevice,
                    new DummyPresentationSource(),
                    0,
                    System.Windows.Input.Key.Up)
                {
                    RoutedEvent = UIElement.PreviewKeyDownEvent,
                };
                tb.RaiseEvent(upArgs);
                Assert.True(upArgs.Handled);

                var downArgs = new System.Windows.Input.KeyEventArgs(
                    System.Windows.Input.Keyboard.PrimaryDevice,
                    new DummyPresentationSource(),
                    0,
                    System.Windows.Input.Key.Down)
                {
                    RoutedEvent = UIElement.PreviewKeyDownEvent,
                };
                tb.RaiseEvent(downArgs);
                Assert.True(downArgs.Handled);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void AutoOrder_EnablingOnInvertedRange_SwapsRaisesRangeChangedAndUpdatesChildBoxes()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var box = new NumericRangeBox { LowerValue = 80.0, UpperValue = 20.0 };
                box.BeginInit();
                box.EndInit();
                box.Measure(new Size(400, 40));
                box.Arrange(new Rect(0, 0, 400, 40));
                box.UpdateLayout();

                var events = 0;
                box.RangeChanged += (_, _) => events++;

                box.AutoOrder = true;

                Assert.Equal(20.0, box.LowerValue);
                Assert.Equal(80.0, box.UpperValue);
                Assert.True(box.IsRangeValid);
                Assert.Equal(1, events);

                var lowerChild = Assert.IsType<NumericBox>(box.Template.FindName("PART_LowerBox", box));
                var upperChild = Assert.IsType<NumericBox>(box.Template.FindName("PART_UpperBox", box));
                Assert.Equal(20.0, lowerChild.Value);
                Assert.Equal(80.0, upperChild.Value);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void ReadOnly_BlocksSwapAndClear()
    {
        StaTestRunner.Run(() =>
        {
            var box = new NumericRangeBox { LowerValue = 10.0, UpperValue = 50.0, IsReadOnly = true };
            box.Swap();
            Assert.Equal(10.0, box.LowerValue);
            Assert.Equal(50.0, box.UpperValue);

            box.Clear();
            Assert.Equal(10.0, box.LowerValue);
            Assert.Equal(50.0, box.UpperValue);
        });
    }

    private sealed class DummyPresentationSource : PresentationSource
    {
        protected override System.Windows.Media.CompositionTarget GetCompositionTargetCore() => null!;
        public override System.Windows.Media.Visual RootVisual { get; set; } = null!;
        public override bool IsDisposed => false;
    }
}
