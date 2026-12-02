using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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

    [Fact]
    public void CreateSphereAndTorus_HaveOutwardCcwWindingForAllTriangles()
    {
        static void AssertOutwardWinding(MeshGeometry3D mesh, Func<Point3D, Vector3D> expectedNormalAt)
        {
            for (var i = 0; i < mesh.TriangleIndices.Count; i += 3)
            {
                var p0 = mesh.Positions[mesh.TriangleIndices[i]];
                var p1 = mesh.Positions[mesh.TriangleIndices[i + 1]];
                var p2 = mesh.Positions[mesh.TriangleIndices[i + 2]];
                var faceNormal = Vector3D.CrossProduct(p1 - p0, p2 - p0);
                if (faceNormal.LengthSquared < 1e-12)
                {
                    continue; // degenerate pole cap triangle
                }

                var centroid = new Point3D((p0.X + p1.X + p2.X) / 3.0, (p0.Y + p1.Y + p2.Y) / 3.0, (p0.Z + p1.Z + p2.Z) / 3.0);
                var expected = expectedNormalAt(centroid);
                Assert.True(Vector3D.DotProduct(faceNormal, expected) > 0, $"Triangle {i / 3} wound inward at {centroid}");
            }
        }

        var sphere = Model3DLoader.CreateSphere(1.0, 12, 8);
        AssertOutwardWinding(sphere, p => new Vector3D(p.X, p.Y, p.Z));

        var torus = Model3DLoader.CreateTorus(0.65, 0.22, 16, 12);
        AssertOutwardWinding(torus, p =>
        {
            var radialXZ = new Vector3D(p.X, 0, p.Z);
            radialXZ.Normalize();
            var ringCenter = new Point3D(radialXZ.X * 0.65, 0, radialXZ.Z * 0.65);
            return p - ringCenter;
        });
    }

    [Fact]
    public void LoadStlAndObj_HandleUtf8BomCommentsAndNonFiniteCoordsSafely()
    {
        // ASCII STL with UTF-8 BOM
        var asciiWithBom = string.Concat(
            Encoding.UTF8.GetString(Encoding.UTF8.GetPreamble()),
            "solid bom\nfacet normal 0 0 1\nouter loop\nvertex 0 0 0\nvertex 1 0 0\nvertex 0 1 0\nendloop\nendfacet\nendsolid bom\n");
        var bomBytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(asciiWithBom.TrimStart('\uFEFF'))).ToArray();
        using (var s = new MemoryStream(bomBytes))
        {
            var mesh = Model3DLoader.LoadStl(s);
            Assert.Equal(3, mesh.Positions.Count);
            Assert.Equal(3, mesh.TriangleIndices.Count);
        }

        // OBJ with inline '#' comments and a NaN vertex (must skip face referencing NaN without breaking valid indices)
        const string obj = """
            v 0 0 0 # origin
            v 1 0 0
            v 0 1 0
            v NaN 0 0
            f 1 2 3 # valid tri
            f 1 2 4 # references NaN
            """;
        using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(obj)))
        {
            var mesh = Model3DLoader.LoadObj(ms);
            Assert.Equal(3, mesh.TriangleIndices.Count);
            Assert.All(mesh.Positions, p => Assert.True(double.IsFinite(p.X) && double.IsFinite(p.Y) && double.IsFinite(p.Z)));
        }
    }

    [Fact]
    public void SurfaceBrushChange_PreservesCamera_AndNearPlaneAdaptsToMinDistance()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var preview = new Model3DPreview { Mesh = Model3DLoader.CreateBox() };
                preview.BeginInit();
                preview.EndInit();
                preview.Measure(new Size(400, 300));
                preview.Arrange(new Rect(0, 0, 400, 300));
                preview.UpdateLayout();

                preview.Yaw = 123.0;
                preview.Pitch = -15.0;
                preview.Distance = 0.05;
                preview.SurfaceBrush = Brushes.Orange;

                Assert.Equal(123.0, preview.Yaw);
                Assert.Equal(-15.0, preview.Pitch);
                Assert.Equal(0.05, preview.Distance);

                var camera = Assert.IsType<PerspectiveCamera>(preview.Template.FindName("PART_Camera", preview));
                Assert.True(camera.NearPlaneDistance < preview.Distance);

                // Verify NaN distance/pitch are coerced safely.
                preview.Pitch = double.NaN;
                preview.Distance = double.PositiveInfinity;
                Assert.True(double.IsFinite(preview.Pitch));
                Assert.True(double.IsFinite(preview.Distance));

                // LostMouseCapture must not throw and resets drag state.
                var host = Assert.IsAssignableFrom<FrameworkElement>(preview.Template.FindName("PART_ViewportHost", preview));
                host.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.LostMouseCaptureEvent });
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }
}
