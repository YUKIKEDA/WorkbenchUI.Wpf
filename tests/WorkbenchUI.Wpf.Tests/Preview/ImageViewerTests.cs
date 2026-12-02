using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WorkbenchUI.Wpf.Controls;
using WorkbenchUI.Wpf.Theming;

namespace WorkbenchUI.Wpf.Tests.Preview;

public class ImageViewerTests
{
    private static BitmapSource CreateSolidImage(int width, int height)
    {
        var pixels = new byte[width * height * 4];
        var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        bmp.Freeze();
        return bmp;
    }

    [Fact]
    public void Zoom_ClampsToMinAndMaxZoom_AndZoomAtPreservesPivot()
    {
        StaTestRunner.Run(() =>
        {
            var viewer = new ImageViewer
            {
                MinZoom = 0.25,
                MaxZoom = 4.0,
                Zoom = 1.0,
                OffsetX = 10.0,
                OffsetY = 20.0,
            };

            viewer.Zoom = 100.0;
            Assert.Equal(4.0, viewer.Zoom);

            viewer.Zoom = 0.01;
            Assert.Equal(0.25, viewer.Zoom);

            viewer.Zoom = 1.0;
            viewer.OffsetX = 0.0;
            viewer.OffsetY = 0.0;

            var pivot = new Point(100, 50);
            viewer.ZoomAt(2.0, pivot);
            Assert.Equal(2.0, viewer.Zoom);
            Assert.Equal(-100.0, viewer.OffsetX, 6);
            Assert.Equal(-50.0, viewer.OffsetY, 6);
        });
    }

    [Fact]
    public void RotateAndZeroSizeFitToView_DoNotProduceNaN()
    {
        StaTestRunner.Run(() =>
        {
            var viewer = new ImageViewer();
            viewer.Source = CreateSolidImage(200, 100);
            Assert.True(viewer.HasImage);
            Assert.Equal(200, viewer.ImageWidth);
            Assert.Equal(100, viewer.ImageHeight);

            viewer.FitToView();
            Assert.False(double.IsNaN(viewer.Zoom));
            Assert.False(double.IsNaN(viewer.OffsetX));
            Assert.False(double.IsNaN(viewer.OffsetY));

            viewer.RotateRight();
            Assert.Equal(90.0, viewer.RotationAngle);
            viewer.RotateLeft();
            Assert.Equal(0.0, viewer.RotationAngle);
            viewer.RotateLeft();
            Assert.Equal(270.0, viewer.RotationAngle);

            viewer.ResetZoom();
            Assert.Equal(1.0, viewer.Zoom);
        });
    }

    [Fact]
    public void Template_ResolvesViewportAndToolbarButtons_AndFitsImage()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var viewer = new ImageViewer
                {
                    Source = CreateSolidImage(800, 400),
                };
                viewer.BeginInit();
                viewer.EndInit();
                viewer.Measure(new Size(420, 320));
                viewer.Arrange(new Rect(0, 0, 420, 320));
                viewer.UpdateLayout();

                Assert.NotNull(viewer.Template);
                Assert.IsAssignableFrom<FrameworkElement>(viewer.Template.FindName("PART_Viewport", viewer));
                Assert.IsAssignableFrom<ButtonBase>(viewer.Template.FindName("PART_FitButton", viewer));
                Assert.IsAssignableFrom<ButtonBase>(viewer.Template.FindName("PART_ZoomInButton", viewer));
                Assert.IsAssignableFrom<ButtonBase>(viewer.Template.FindName("PART_ZoomOutButton", viewer));

                viewer.FitToView();
                Assert.InRange(viewer.Zoom, 0.4, 0.6);

                // Changing MinZoom/MaxZoom re-coerces active Zoom cleanly.
                viewer.MinZoom = 1.5;
                Assert.Equal(1.5, viewer.Zoom);

                // ResetZoom clamps to MinZoom and centers using actualZoom without NaN.
                viewer.ResetZoom();
                Assert.Equal(1.5, viewer.Zoom);
                Assert.True(double.IsFinite(viewer.OffsetX) && double.IsFinite(viewer.OffsetY));

                viewer.Zoom = double.NaN;
                Assert.True(double.IsFinite(viewer.Zoom));

                var vp = Assert.IsAssignableFrom<FrameworkElement>(viewer.Template.FindName("PART_Viewport", viewer));
                vp.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.LostMouseCaptureEvent });
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }
}
