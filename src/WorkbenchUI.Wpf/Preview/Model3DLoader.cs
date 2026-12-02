using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace WorkbenchUI.Wpf.Controls;

/// <summary>
/// Dependency-free helper for loading lightweight 3D meshes (Wavefront <c>.obj</c> and ASCII/Binary <c>.stl</c>)
/// and generating primitive <see cref="MeshGeometry3D"/> shapes for <see cref="Model3DPreview"/>.
/// </summary>
public static class Model3DLoader
{
    /// <summary>Loads an <c>.obj</c> or <c>.stl</c> file from disk into a <see cref="MeshGeometry3D"/>.</summary>
    public static MeshGeometry3D LoadFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var ext = Path.GetExtension(path);
        using var stream = File.OpenRead(path);
        if (string.Equals(ext, ".obj", StringComparison.OrdinalIgnoreCase))
        {
            return LoadObj(stream);
        }

        if (string.Equals(ext, ".stl", StringComparison.OrdinalIgnoreCase))
        {
            return LoadStl(stream);
        }

        throw new NotSupportedException($"Unsupported 3D model extension '{ext}'. Only .obj and .stl are supported.");
    }

    /// <summary>Parses a Wavefront <c>.obj</c> stream (vertices and convex polygon faces) into a <see cref="MeshGeometry3D"/>.</summary>
    public static MeshGeometry3D LoadObj(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var vertices = new List<Point3D>();
        var positions = new Point3DCollection();
        var indices = new Int32Collection();

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed[0] == '#')
            {
                continue;
            }

            if (trimmed.StartsWith("v ", StringComparison.Ordinal) || trimmed.StartsWith("v\t", StringComparison.Ordinal))
            {
                var parts = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 4 &&
                    double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) &&
                    double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) &&
                    double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var z))
                {
                    vertices.Add(new Point3D(x, y, z));
                }
            }
            else if (trimmed.StartsWith("f ", StringComparison.Ordinal) || trimmed.StartsWith("f\t", StringComparison.Ordinal))
            {
                var parts = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 4)
                {
                    continue;
                }

                var faceIndices = new List<int>(parts.Length - 1);
                for (var i = 1; i < parts.Length; i++)
                {
                    var token = parts[i];
                    var slash = token.IndexOf('/');
                    var indexSpan = slash >= 0 ? token.AsSpan(0, slash) : token.AsSpan();
                    if (!int.TryParse(indexSpan, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rawIdx))
                    {
                        continue;
                    }

                    var resolved = rawIdx > 0 ? rawIdx - 1 : vertices.Count + rawIdx;
                    if (resolved >= 0 && resolved < vertices.Count)
                    {
                        faceIndices.Add(resolved);
                    }
                }

                if (faceIndices.Count < 3)
                {
                    continue;
                }

                // Fan triangulation with flat shading per face for sharp CAD edges
                for (var i = 1; i < faceIndices.Count - 1; i++)
                {
                    var baseIndex = positions.Count;
                    positions.Add(vertices[faceIndices[0]]);
                    positions.Add(vertices[faceIndices[i]]);
                    positions.Add(vertices[faceIndices[i + 1]]);
                    indices.Add(baseIndex);
                    indices.Add(baseIndex + 1);
                    indices.Add(baseIndex + 2);
                }
            }
        }

        var mesh = new MeshGeometry3D { Positions = positions, TriangleIndices = indices };
        mesh.Freeze();
        return mesh;
    }

    /// <summary>Parses either an ASCII or Binary <c>.stl</c> stream into a <see cref="MeshGeometry3D"/>.</summary>
    public static MeshGeometry3D LoadStl(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        byte[] bytes;
        using (var ms = new MemoryStream())
        {
            stream.CopyTo(ms);
            bytes = ms.ToArray();
        }

        if (IsBinaryStl(bytes))
        {
            return ParseBinaryStl(bytes);
        }

        var text = Encoding.UTF8.GetString(bytes);
        return ParseAsciiStl(text);
    }

    /// <summary>Generates a centered axis-aligned box <see cref="MeshGeometry3D"/>.</summary>
    public static MeshGeometry3D CreateBox(double sizeX = 1.0, double sizeY = 1.0, double sizeZ = 1.0)
    {
        var hx = sizeX * 0.5;
        var hy = sizeY * 0.5;
        var hz = sizeZ * 0.5;

        var positions = new Point3DCollection();
        var indices = new Int32Collection();

        void AddQuad(Point3D p0, Point3D p1, Point3D p2, Point3D p3)
        {
            var i = positions.Count;
            positions.Add(p0);
            positions.Add(p1);
            positions.Add(p2);
            positions.Add(p3);
            indices.Add(i);
            indices.Add(i + 1);
            indices.Add(i + 2);
            indices.Add(i);
            indices.Add(i + 2);
            indices.Add(i + 3);
        }

        AddQuad(new(-hx, -hy, hz), new(hx, -hy, hz), new(hx, hy, hz), new(-hx, hy, hz));     // +Z
        AddQuad(new(hx, -hy, -hz), new(-hx, -hy, -hz), new(-hx, hy, -hz), new(hx, hy, -hz)); // -Z
        AddQuad(new(hx, -hy, hz), new(hx, -hy, -hz), new(hx, hy, -hz), new(hx, hy, hz));     // +X
        AddQuad(new(-hx, -hy, -hz), new(-hx, -hy, hz), new(-hx, hy, hz), new(-hx, hy, -hz)); // -X
        AddQuad(new(-hx, hy, hz), new(hx, hy, hz), new(hx, hy, -hz), new(-hx, hy, -hz));     // +Y
        AddQuad(new(-hx, -hy, -hz), new(hx, -hy, -hz), new(hx, -hy, hz), new(-hx, -hy, hz)); // -Y

        var mesh = new MeshGeometry3D { Positions = positions, TriangleIndices = indices };
        mesh.Freeze();
        return mesh;
    }

    /// <summary>Generates a UV sphere <see cref="MeshGeometry3D"/> centered at the origin.</summary>
    public static MeshGeometry3D CreateSphere(double radius = 0.5, int slices = 24, int stacks = 16)
    {
        slices = Math.Max(3, slices);
        stacks = Math.Max(2, stacks);

        var positions = new Point3DCollection();
        var normals = new Vector3DCollection();
        var indices = new Int32Collection();

        for (var stack = 0; stack <= stacks; stack++)
        {
            var phi = Math.PI * stack / stacks;
            var sinPhi = Math.Sin(phi);
            var cosPhi = Math.Cos(phi);

            for (var slice = 0; slice <= slices; slice++)
            {
                var theta = 2.0 * Math.PI * slice / slices;
                var nx = sinPhi * Math.Cos(theta);
                var ny = cosPhi;
                var nz = sinPhi * Math.Sin(theta);

                positions.Add(new Point3D(radius * nx, radius * ny, radius * nz));
                normals.Add(new Vector3D(nx, ny, nz));
            }
        }

        var stride = slices + 1;
        for (var stack = 0; stack < stacks; stack++)
        {
            for (var slice = 0; slice < slices; slice++)
            {
                var a = stack * stride + slice;
                var b = (stack + 1) * stride + slice;
                var c = (stack + 1) * stride + (slice + 1);
                var d = stack * stride + (slice + 1);

                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
                indices.Add(a);
                indices.Add(c);
                indices.Add(d);
            }
        }

        var mesh = new MeshGeometry3D { Positions = positions, Normals = normals, TriangleIndices = indices };
        mesh.Freeze();
        return mesh;
    }

    /// <summary>Generates a torus <see cref="MeshGeometry3D"/> centered at the origin around the Y axis.</summary>
    public static MeshGeometry3D CreateTorus(
        double majorRadius = 0.65,
        double minorRadius = 0.22,
        int majorSegments = 32,
        int minorSegments = 16)
    {
        majorSegments = Math.Max(3, majorSegments);
        minorSegments = Math.Max(3, minorSegments);

        var positions = new Point3DCollection();
        var normals = new Vector3DCollection();
        var indices = new Int32Collection();

        for (var i = 0; i <= majorSegments; i++)
        {
            var u = 2.0 * Math.PI * i / majorSegments;
            var cosU = Math.Cos(u);
            var sinU = Math.Sin(u);

            for (var j = 0; j <= minorSegments; j++)
            {
                var v = 2.0 * Math.PI * j / minorSegments;
                var cosV = Math.Cos(v);
                var sinV = Math.Sin(v);

                var ring = majorRadius + minorRadius * cosV;
                positions.Add(new Point3D(ring * cosU, minorRadius * sinV, ring * sinU));
                normals.Add(new Vector3D(cosV * cosU, sinV, cosV * sinU));
            }
        }

        var stride = minorSegments + 1;
        for (var i = 0; i < majorSegments; i++)
        {
            for (var j = 0; j < minorSegments; j++)
            {
                var a = i * stride + j;
                var b = (i + 1) * stride + j;
                var c = (i + 1) * stride + (j + 1);
                var d = i * stride + (j + 1);

                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
                indices.Add(a);
                indices.Add(c);
                indices.Add(d);
            }
        }

        var mesh = new MeshGeometry3D { Positions = positions, Normals = normals, TriangleIndices = indices };
        mesh.Freeze();
        return mesh;
    }

    private static bool IsBinaryStl(byte[] bytes)
    {
        if (bytes.Length < 84)
        {
            return false;
        }

        var triCount = BitConverter.ToUInt32(bytes, 80);
        var expectedBinarySize = 84L + triCount * 50L;
        if (bytes.Length == expectedBinarySize)
        {
            // Even when a binary header starts with "solid", an exact byte-length match indicates Binary STL
            // unless the payload also contains valid ASCII "facet normal" tokens.
            var probeLen = Math.Min(bytes.Length, 256);
            var head = Encoding.ASCII.GetString(bytes, 0, probeLen);
            if (head.TrimStart().StartsWith("solid", StringComparison.OrdinalIgnoreCase) &&
                head.Contains("facet normal", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return true;
        }

        var prefix = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 64)).TrimStart();
        return !prefix.StartsWith("solid", StringComparison.OrdinalIgnoreCase);
    }

    private static MeshGeometry3D ParseBinaryStl(byte[] bytes)
    {
        if (bytes.Length < 84)
        {
            return new MeshGeometry3D();
        }

        var triCount = (int)Math.Min(BitConverter.ToUInt32(bytes, 80), (uint)((bytes.Length - 84) / 50));
        var positions = new Point3DCollection(triCount * 3);
        var indices = new Int32Collection(triCount * 3);

        var offset = 84;
        for (var t = 0; t < triCount; t++)
        {
            // Skip 12-byte facet normal; let WPF compute clean shading normals or match vertices directly
            offset += 12;
            var baseIndex = positions.Count;
            for (var v = 0; v < 3; v++)
            {
                var x = BitConverter.ToSingle(bytes, offset);
                var y = BitConverter.ToSingle(bytes, offset + 4);
                var z = BitConverter.ToSingle(bytes, offset + 8);
                positions.Add(new Point3D(x, y, z));
                offset += 12;
            }

            indices.Add(baseIndex);
            indices.Add(baseIndex + 1);
            indices.Add(baseIndex + 2);
            offset += 2; // attribute byte count
        }

        var mesh = new MeshGeometry3D { Positions = positions, TriangleIndices = indices };
        mesh.Freeze();
        return mesh;
    }

    private static MeshGeometry3D ParseAsciiStl(string text)
    {
        var positions = new Point3DCollection();
        var indices = new Int32Collection();

        using var reader = new StringReader(text);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("vertex ", StringComparison.OrdinalIgnoreCase) &&
                !trimmed.StartsWith("vertex\t", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var parts = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 4 &&
                double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) &&
                double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) &&
                double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var z))
            {
                positions.Add(new Point3D(x, y, z));
                indices.Add(positions.Count - 1);
            }
        }

        // Only emit complete triangles
        var validCount = (positions.Count / 3) * 3;
        while (positions.Count > validCount)
        {
            positions.RemoveAt(positions.Count - 1);
            indices.RemoveAt(indices.Count - 1);
        }

        var mesh = new MeshGeometry3D { Positions = positions, TriangleIndices = indices };
        mesh.Freeze();
        return mesh;
    }
}
