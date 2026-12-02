using System.Windows;
using System.Windows.Controls;
using WorkbenchUI.Wpf.Controls;

namespace WorkbenchUI.Wpf.Gallery.Pages;

public partial class FileDropZonePage : UserControl
{
    public FileDropZonePage()
    {
        InitializeComponent();

        MultiFileExample.Xaml = """
            <wb:FileDropZone Mode="MultipleFiles"
                             AcceptExtensions=".msh;.inp;.step"
                             Title="Drop solver meshes or STEP models here"
                             Subtitle="Accepted extensions: .msh, .inp, .step" />
            """;

        MultiFileExample.CSharp = """
            MeshDropZone.FilesDropped += (s, e) =>
            {
                foreach (var path in e.Paths)
                {
                    LoadMesh(path);
                }
            };
            """;

        ModesExample.Xaml = """
            <wb:FileDropZone Mode="Folder"
                             Title="Output Folder"
                             BrowseRequested="FolderZone_BrowseRequested" />
            """;
    }

    private void MeshDropZone_FilesDropped(object? sender, FilesDroppedEventArgs e)
    {
        DropStatusText.Text = $"Added {e.Paths.Count} path(s): {string.Join(", ", e.Paths.Select(System.IO.Path.GetFileName))}";
    }

    private void SimulateDrop_Click(object sender, RoutedEventArgs e)
    {
        MeshDropZone.AddPaths(
        [
            @"C:\Projects\Turbine\housing.step",
            @"C:\Projects\Turbine\blade_mesh_v3.msh",
            @"C:\Projects\Turbine\ignored_notes.txt",
        ]);
    }

    private void FolderZone_BrowseRequested(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        FolderZone.SelectedPath = @"C:\Simulations\Run_2026_12";
    }
}
