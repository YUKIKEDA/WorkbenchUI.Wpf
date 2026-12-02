using System.Windows.Media;
using WorkbenchUI.Wpf.Viewport3D;

namespace WorkbenchUI.Wpf.Demo;

/// <summary>
/// Generates consistent analytical engineering scenes for the CAE workflow demo:
/// static Kirsch plate stress concentration, Euler-Bernoulli cantilever damped transient frames,
/// tip time history, and frequency response spectra.
/// </summary>
internal static class ShellScenes
{
    // ---- Static analysis: Plate with circular hole (Kirsch) ----
    private const double PlateHalfWidth = 60.0;   // [mm]
    private const double PlateHalfHeight = 40.0;  // [mm]
    private const double HoleRadius = 10.0;       // [mm]
    internal const double NominalStress = 100.0;  // [MPa]

    // ---- Transient response: Cantilever beam ----
    private const double BeamLength = 100.0;  // [mm]
    private const double BeamWidth = 40.0;    // [mm]
    internal const double TipAmplitude = 1.0; // [mm]
    private const int DivisionsX = 50;
    private const int DivisionsY = 20;
    internal const int TransientFrameCount = 90;
    internal const double TransientDuration = 3.0; // [s]

    private static readonly double[] ModeAmplitudes = [0.7, 0.22, 0.08];
    private const double ModalDamping = 0.04;
    private const double FundamentalOmega = 2.0 * Math.PI;

    /// <summary>Bending eigenvalues βL of a cantilever beam (roots of cosh·cos = -1).</summary>
    private static readonly double[] BetaL = [1.8751040687, 4.6940911330, 7.8547574382];

    internal sealed record StaticScene(ViewportMesh Plate, ViewportMesh Boss);

    internal sealed record TransientScene(ViewportMesh Plate, double[][] Frames);

    // ================= Static scene =================

    internal static StaticScene CreateStaticScene(double nominalStress = NominalStress) =>
        new(CreatePlateWithHole(nominalStress), CreateBoss());

    /// <summary>
    /// Computes nodal von Mises scalars [MPa] matching <see cref="CreatePlateWithHole"/> vertex ordering
    /// for a given uniaxial far-field tensile stress.
    /// </summary>
    internal static double[] ComputeKirschScalars(double nominalStress)
    {
        const int radialDivisions = 24;
        const int angularDivisions = 96;

        var scalars = new double[(radialDivisions + 1) * angularDivisions];
        for (var a = 0; a < angularDivisions; a++)
        {
            var theta = 2.0 * Math.PI * a / angularDivisions;
            var (cos, sin) = (Math.Cos(theta), Math.Sin(theta));

            var kx = Math.Abs(cos) < 1e-12 ? double.MaxValue : PlateHalfWidth / Math.Abs(cos);
            var ky = Math.Abs(sin) < 1e-12 ? double.MaxValue : PlateHalfHeight / Math.Abs(sin);
            var boundaryRadius = Math.Min(kx, ky);

            for (var r = 0; r <= radialDivisions; r++)
            {
                var t = (double)r / radialDivisions;
                var radius = HoleRadius + (boundaryRadius - HoleRadius) * t * t;
                scalars[a * (radialDivisions + 1) + r] = KirschVonMises(radius, theta, nominalStress);
            }
        }

        return scalars;
    }

    private static ViewportMesh CreatePlateWithHole(double nominalStress)
    {
        const int radialDivisions = 24;   // Hole -> outer boundary
        const int angularDivisions = 96;  // Circumferential (closed)

        var vertexCount = (radialDivisions + 1) * angularDivisions;
        var positions = new double[vertexCount * 3];
        var scalars = new double[vertexCount];

        for (var a = 0; a < angularDivisions; a++)
        {
            var theta = 2.0 * Math.PI * a / angularDivisions;
            var (cos, sin) = (Math.Cos(theta), Math.Sin(theta));

            var kx = Math.Abs(cos) < 1e-12 ? double.MaxValue : PlateHalfWidth / Math.Abs(cos);
            var ky = Math.Abs(sin) < 1e-12 ? double.MaxValue : PlateHalfHeight / Math.Abs(sin);
            var boundaryRadius = Math.Min(kx, ky);

            for (var r = 0; r <= radialDivisions; r++)
            {
                // Concentrate radial divisions near the hole where the stress gradient is steep.
                var t = (double)r / radialDivisions;
                var radius = HoleRadius + (boundaryRadius - HoleRadius) * t * t;

                var index = (a * (radialDivisions + 1) + r) * 3;
                positions[index] = radius * cos;
                positions[index + 1] = radius * sin;
                positions[index + 2] = 0.0;

                scalars[a * (radialDivisions + 1) + r] = KirschVonMises(radius, theta, nominalStress);
            }
        }

        var triangles = new List<int>(radialDivisions * angularDivisions * 6);
        for (var a = 0; a < angularDivisions; a++)
        {
            var nextA = (a + 1) % angularDivisions;
            for (var r = 0; r < radialDivisions; r++)
            {
                var i00 = a * (radialDivisions + 1) + r;
                var i01 = a * (radialDivisions + 1) + r + 1;
                var i10 = nextA * (radialDivisions + 1) + r;
                var i11 = nextA * (radialDivisions + 1) + r + 1;

                triangles.Add(i00);
                triangles.Add(i10);
                triangles.Add(i11);
                triangles.Add(i00);
                triangles.Add(i11);
                triangles.Add(i01);
            }
        }

        return new ViewportMesh
        {
            Name = "Plate with Hole",
            Positions = positions,
            TriangleIndices = [.. triangles],
            ScalarValues = scalars,
        };
    }

    private static double KirschVonMises(double r, double theta, double nominalStress)
    {
        var s = nominalStress;
        var a2 = HoleRadius * HoleRadius / (r * r);
        var a4 = a2 * a2;
        var cos2T = Math.Cos(2.0 * theta);
        var sin2T = Math.Sin(2.0 * theta);

        var sigmaR = s / 2.0 * (1.0 - a2) + s / 2.0 * (1.0 - 4.0 * a2 + 3.0 * a4) * cos2T;
        var sigmaT = s / 2.0 * (1.0 + a2) - s / 2.0 * (1.0 + 3.0 * a4) * cos2T;
        var tauRT = -s / 2.0 * (1.0 + 2.0 * a2 - 3.0 * a4) * sin2T;

        return Math.Sqrt(sigmaR * sigmaR + sigmaT * sigmaT - sigmaR * sigmaT + 3.0 * tauRT * tauRT);
    }

    private static ViewportMesh CreateBoss()
    {
        const int segments = 48;
        const double radius = HoleRadius * 0.72;
        const double halfLength = 18.0;

        var vertexCount = segments * 2 + 2;
        var positions = new double[vertexCount * 3];
        for (var i = 0; i < segments; i++)
        {
            var theta = 2.0 * Math.PI * i / segments;
            var (x, y) = (radius * Math.Cos(theta), radius * Math.Sin(theta));
            positions[i * 3] = x;
            positions[i * 3 + 1] = y;
            positions[i * 3 + 2] = halfLength;
            positions[(segments + i) * 3] = x;
            positions[(segments + i) * 3 + 1] = y;
            positions[(segments + i) * 3 + 2] = -halfLength;
        }

        var topCenter = segments * 2;
        var bottomCenter = segments * 2 + 1;
        positions[topCenter * 3 + 2] = halfLength;
        positions[bottomCenter * 3 + 2] = -halfLength;

        var triangles = new List<int>(segments * 12);
        for (var i = 0; i < segments; i++)
        {
            var next = (i + 1) % segments;

            triangles.Add(i);
            triangles.Add(segments + i);
            triangles.Add(segments + next);
            triangles.Add(i);
            triangles.Add(segments + next);
            triangles.Add(next);

            triangles.Add(topCenter);
            triangles.Add(i);
            triangles.Add(next);
            triangles.Add(bottomCenter);
            triangles.Add(segments + next);
            triangles.Add(segments + i);
        }

        return new ViewportMesh
        {
            Name = "Cylindrical Boss",
            Positions = positions,
            TriangleIndices = [.. triangles],
            Color = Color.FromRgb(0x8A, 0x9B, 0xB0),
            ShowEdges = false,
        };
    }

    // ================= Transient scene & response curves =================

    internal static TransientScene CreateTransientScene()
    {
        var (mesh, nodeX) = CreateCantileverPlate();
        var modeShapes = BetaL.Select(bl => ComputeModeShape(bl, nodeX)).ToArray();
        var frames = ComputeTransientFrames(nodeX, modeShapes);

        var shape = modeShapes[0];
        var displacements = new double[shape.Length * 3];
        var scalars = new double[shape.Length];
        for (var node = 0; node < shape.Length; node++)
        {
            var w = TipAmplitude * shape[node];
            displacements[node * 3 + 2] = w;
            scalars[node] = Math.Abs(w);
        }

        mesh.ScalarValues = scalars;
        mesh.Displacements = displacements;
        return new TransientScene(mesh, frames);
    }

    /// <summary>Computes tip deflection time history [s], [mm] matching the 3D transient cantilever frames.</summary>
    internal static (double[] TimeSeconds, double[] TipDisplacementMm) ComputeCantileverTipHistory()
    {
        var time = new double[TransientFrameCount];
        var tip = new double[TransientFrameCount];
        for (var f = 0; f < TransientFrameCount; f++)
        {
            var t = TransientDuration * f / (TransientFrameCount - 1);
            time[f] = t;

            var w = 0.0;
            for (var mode = 0; mode < BetaL.Length; mode++)
            {
                var omega = FundamentalOmega * (BetaL[mode] * BetaL[mode]) / (BetaL[0] * BetaL[0]);
                w += ModeAmplitudes[mode] * TipAmplitude * Math.Cos(omega * t) * Math.Exp(-ModalDamping * omega * t);
            }

            tip[f] = w;
        }

        return (time, tip);
    }

    /// <summary>Computes frequency response magnitude and phase across the first three cantilever bending resonances.</summary>
    internal static (double[] FrequenciesHz, double[] Magnitude, double[] PhaseDeg) ComputeCantileverFrf()
    {
        const int count = 300;
        var freqs = new double[count];
        var mag = new double[count];
        var phase = new double[count];

        double[] resonances =
        [
            1.0,
            (BetaL[1] * BetaL[1]) / (BetaL[0] * BetaL[0]),
            (BetaL[2] * BetaL[2]) / (BetaL[0] * BetaL[0]),
        ];

        for (var i = 0; i < count; i++)
        {
            var f = 0.2 * Math.Pow(150.0, i / (double)(count - 1));
            freqs[i] = f;

            var real = 0.0;
            var imag = 0.0;
            for (var m = 0; m < resonances.Length; m++)
            {
                var fn = resonances[m];
                var r = f / fn;
                var denomRe = 1.0 - r * r;
                var denomIm = 2.0 * ModalDamping * r;
                var denomSq = denomRe * denomRe + denomIm * denomIm;
                var weight = ModeAmplitudes[m];
                real += weight * denomRe / denomSq;
                imag -= weight * denomIm / denomSq;
            }

            mag[i] = Math.Sqrt(real * real + imag * imag);
            phase[i] = Math.Atan2(imag, real) * (180.0 / Math.PI);
        }

        return (freqs, mag, phase);
    }

    private static (ViewportMesh Mesh, double[] NodeX) CreateCantileverPlate()
    {
        var vertexCount = (DivisionsX + 1) * (DivisionsY + 1);
        var positions = new double[vertexCount * 3];
        var nodeX = new double[vertexCount];

        for (var i = 0; i <= DivisionsX; i++)
        {
            var x = BeamLength * i / DivisionsX;
            for (var j = 0; j <= DivisionsY; j++)
            {
                var node = i * (DivisionsY + 1) + j;
                positions[node * 3] = x;
                positions[node * 3 + 1] = -BeamWidth / 2.0 + BeamWidth * j / DivisionsY;
                positions[node * 3 + 2] = 0.0;
                nodeX[node] = x;
            }
        }

        var triangles = new List<int>(DivisionsX * DivisionsY * 6);
        for (var i = 0; i < DivisionsX; i++)
        {
            for (var j = 0; j < DivisionsY; j++)
            {
                var i00 = i * (DivisionsY + 1) + j;
                var i01 = i00 + 1;
                var i10 = (i + 1) * (DivisionsY + 1) + j;
                var i11 = i10 + 1;

                triangles.Add(i00);
                triangles.Add(i10);
                triangles.Add(i11);
                triangles.Add(i00);
                triangles.Add(i11);
                triangles.Add(i01);
            }
        }

        var mesh = new ViewportMesh
        {
            Name = "Cantilever Plate",
            Positions = positions,
            TriangleIndices = [.. triangles],
        };
        return (mesh, nodeX);
    }

    private static double[] ComputeModeShape(double betaL, double[] nodeX)
    {
        var beta = betaL / BeamLength;
        var sigma = (Math.Sinh(betaL) - Math.Sin(betaL)) / (Math.Cosh(betaL) + Math.Cos(betaL));

        double Phi(double x) =>
            Math.Cosh(beta * x) - Math.Cos(beta * x)
            - sigma * (Math.Sinh(beta * x) - Math.Sin(beta * x));

        var tip = Phi(BeamLength);
        return [.. nodeX.Select(x => Phi(x) / tip)];
    }

    private static double[][] ComputeTransientFrames(double[] nodeX, double[][] modeShapes)
    {
        var frames = new double[TransientFrameCount][];
        for (var f = 0; f < TransientFrameCount; f++)
        {
            var t = TransientDuration * f / (TransientFrameCount - 1);
            var displacements = new double[nodeX.Length * 3];

            for (var mode = 0; mode < BetaL.Length; mode++)
            {
                var omega = FundamentalOmega * (BetaL[mode] * BetaL[mode]) / (BetaL[0] * BetaL[0]);
                var factor = ModeAmplitudes[mode] * TipAmplitude
                    * Math.Cos(omega * t) * Math.Exp(-ModalDamping * omega * t);
                var shape = modeShapes[mode];
                for (var node = 0; node < nodeX.Length; node++)
                {
                    displacements[node * 3 + 2] += factor * shape[node];
                }
            }

            frames[f] = displacements;
        }

        return frames;
    }
}
