using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using WorkbenchUI.Wpf.Controls;

namespace WorkbenchUI.Wpf.Gallery.Pages;

public partial class Model3DPreviewPage : UserControl
{
    public Model3DPreviewPage()
    {
        InitializeComponent();
        Preview.Mesh = Model3DLoader.CreateTorus();

        PreviewExample.Xaml = """
            <wb:Model3DPreview x:Name="Preview" Height="400" />
            """;

        PreviewExample.CSharp = """
            Preview.Mesh = Model3DLoader.CreateTorus();
            // Or load lightweight CAD meshes without third-party dependencies:
            // Preview.Mesh = Model3DLoader.LoadFile("bracket.stl");
            """;
    }

    private void ShapeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Preview is null)
        {
            return;
        }

        Preview.Mesh = ShapeCombo.SelectedIndex switch
        {
            0 => Model3DLoader.CreateTorus(),
            1 => Model3DLoader.CreateSphere(),
            2 => Model3DLoader.CreateBox(1.4, 0.8, 1.0),
            3 => LoadSampleObj(),
            _ => null,
        };
    }

    private void ResetView_Click(object sender, RoutedEventArgs e) => Preview.ResetView();

    private static System.Windows.Media.Media3D.MeshGeometry3D LoadSampleObj()
    {
        const string obj = """
            v  0.0  1.0  0.0
            v -0.9 -0.5  0.5
            v  0.9 -0.5  0.5
            v  0.0 -0.5 -1.0
            f 1 2 3
            f 1 3 4
            f 1 4 2
            f 2 4 3
            """;
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(obj));
        return Model3DLoader.LoadObj(ms);
    }
}
