using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using WorkbenchUI.Wpf.Controls;
using WorkbenchUI.Wpf.Theming;

namespace WorkbenchUI.Wpf.Tests.Preview;

public class Model3DPreviewTests
{
    [Fact]
    public void LoadObj_ParsesQuadsAndNegativeIndices()
    {
        const string obj = """
            # simple quad + negative indexed triangle
            v 0 0 0
            v 1 0 0
            v 1 1 0
            v 0 1 0
            f 1/1/1 2/2/1 3/3/1 4/4/1
            f -4 -3 -2
            """;

        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(obj));
        var mesh = Model3DLoader.LoadObj(ms);

        // Quad yields 2 triangles + 1 explicit triangle = 3 triangles (9 indices)
        Assert.Equal(9, mesh.TriangleIndices.Count);
        Assert.Equal(9, mesh.Positions.Count);
    }

    [Fact]
    public void LoadStl_ParsesBothAsciiAndBinaryStlIncludingSolidHeaderEdgeCase()
    {
        const string ascii = """
            solid tri
              facet normal 0 0 1
                outer loop
                  vertex 0 0 0
                  vertex 1 0 0
                  vertex 0 1 0
                endloop
              endfacet
            endsolid tri
            """;

        using (var asciiStream = new MemoryStream(Encoding.ASCII.GetBytes(ascii)))
        {
            var mesh = Model3DLoader.LoadStl(asciiStream);
            Assert.Equal(3, mesh.Positions.Count);
            Assert.Equal(3, mesh.TriangleIndices.Count);
        }

        // Binary STL whose 80-byte header intentionally starts with "solid"
        var binary = new byte[84 + 50];
        Encoding.ASCII.GetBytes("solid binary-edge-case").CopyTo(binary, 0);
        BitConverter.GetBytes(1u).CopyTo(binary, 80);
        // Triangle vertices at bytes 96..131 (skipping 12-byte normal at 84..95)
        BitConverter.GetBytes(2.0f).CopyTo(binary, 96);
        BitConverter.GetBytes(3.0f).CopyTo(binary, 112);
        BitConverter.GetBytes(4.0f).CopyTo(binary, 128);

        using (var binStream = new MemoryStream(binary))
        {
            var mesh = Model3DLoader.LoadStl(binStream);
            Assert.Equal(3, mesh.Positions.Count);
            Assert.Equal(2.0, mesh.Positions[0].X, 5);
            Assert.Equal(3.0, mesh.Positions[1].Y, 5);
            Assert.Equal(4.0, mesh.Positions[2].Z, 5);
        }
    }

    [Fact]
    public void Primitives_AndPreviewProperties_ComputeCountsAndPresets()
    {
        StaTestRunner.Run(() =>
        {
            var box = Model3DLoader.CreateBox(2.0, 4.0, 6.0);
            Assert.Equal(36, box.TriangleIndices.Count); // 6 faces * 2 tris * 3 indices

            var sphere = Model3DLoader.CreateSphere(1.0, 12, 8);
            Assert.Equal(12 * 8 * 2 * 3, sphere.TriangleIndices.Count);

            var preview = new Model3DPreview { Mesh = box };
            Assert.True(preview.HasModel);
            Assert.Equal(12, preview.TriangleCount);
            Assert.Equal(24, preview.VertexCount);
            Assert.True(preview.Distance > 1.0);

            preview.SetCameraPreset(Model3DCameraPreset.Top);
            Assert.Equal(89.0, preview.Pitch);

            preview.SetCameraPreset(Model3DCameraPreset.Front);
            Assert.Equal(90.0, preview.Yaw);
            Assert.Equal(0.0, preview.Pitch);
        });
    }

    [Fact]
    public void Template_ResolvesViewportAndCamera()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var preview = new Model3DPreview
                {
                    Mesh = Model3DLoader.CreateTorus(),
                };
                preview.BeginInit();
                preview.EndInit();
                preview.Measure(new Size(520, 380));
                preview.Arrange(new Rect(0, 0, 520, 380));
                preview.UpdateLayout();

                Assert.NotNull(preview.Template);
                Assert.IsType<Viewport3D>(preview.Template.FindName("PART_Viewport3D", preview));
                Assert.IsType<PerspectiveCamera>(preview.Template.FindName("PART_Camera", preview));
                Assert.IsType<ModelVisual3D>(preview.Template.FindName("PART_ModelVisual", preview));
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }
}
