using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WorkbenchUI.Wpf.Gallery.Pages;

public partial class ImageViewerPage : UserControl
{
    public ImageViewerPage()
    {
        InitializeComponent();
        Viewer.Source = CreateSampleHeatmap(512, 320);

        ViewerExample.Xaml = """
            <wb:ImageViewer x:Name="Viewer"
                            Source="{Binding PreviewImage}"
                            ShowCheckerboard="True"
                            Height="380" />
            """;

        ViewerExample.CSharp = """
            Viewer.FitToView();
            Viewer.RotateRight();
            """;
    }

    private void LoadPattern_Click(object sender, RoutedEventArgs e) =>
        Viewer.Source = CreateSampleHeatmap(512, 320);

    private void Unload_Click(object sender, RoutedEventArgs e) =>
        Viewer.Source = null;

    private static BitmapSource CreateSampleHeatmap(int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var idx = (y * width + x) * 4;
                var nx = (x - width * 0.5) / (width * 0.5);
                var ny = (y - height * 0.5) / (height * 0.5);
                var r2 = nx * nx + ny * ny;

                // Transparent outer ring to showcase the checkerboard backdrop
                if (r2 > 0.92)
                {
                    pixels[idx + 3] = 0;
                    continue;
                }

                var wave = 0.5 + 0.5 * Math.Sin(nx * 6.0) * Math.Cos(ny * 6.0);
                pixels[idx + 0] = (byte)(40 + 180 * (1.0 - wave)); // B
                pixels[idx + 1] = (byte)(60 + 140 * wave);         // G
                pixels[idx + 2] = (byte)(210 * wave + 30);         // R
                pixels[idx + 3] = 255;                             // A
            }
        }

        var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        bmp.Freeze();
        return bmp;
    }
}
