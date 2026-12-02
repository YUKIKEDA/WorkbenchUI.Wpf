using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace WorkbenchUI.Wpf.Controls;

/// <summary>Standard camera view presets supported by <see cref="Model3DPreview"/>.</summary>
public enum Model3DCameraPreset
{
    /// <summary>Three-quarter isometric view.</summary>
    Isometric,

    /// <summary>Front orthographic-aligned angle (+Z).</summary>
    Front,

    /// <summary>Back view (-Z).</summary>
    Back,

    /// <summary>Left side view (-X).</summary>
    Left,

    /// <summary>Right side view (+X).</summary>
    Right,

    /// <summary>Top-down view (+Y).</summary>
    Top,

    /// <summary>Bottom-up view (-Y).</summary>
    Bottom,
}

/// <summary>
/// Lightweight, zero-dependency 3D object preview control built on pure WPF <see cref="Viewport3D"/>.
/// Supports <see cref="MeshGeometry3D"/> or arbitrary <see cref="Model3D"/> scenes, orbit/pan/wheel camera navigation,
/// camera presets, bounding-box auto-fit, optional ground grid, and live triangle/vertex telemetry.
/// </summary>
[TemplatePart(Name = PartViewportHost, Type = typeof(FrameworkElement))]
[TemplatePart(Name = PartCamera, Type = typeof(PerspectiveCamera))]
[TemplatePart(Name = PartModelVisual, Type = typeof(ModelVisual3D))]
[TemplatePart(Name = PartGridVisual, Type = typeof(ModelVisual3D))]
[TemplatePart(Name = PartIsoButton, Type = typeof(ButtonBase))]
[TemplatePart(Name = PartFrontButton, Type = typeof(ButtonBase))]
[TemplatePart(Name = PartTopButton, Type = typeof(ButtonBase))]
[TemplatePart(Name = PartRightButton, Type = typeof(ButtonBase))]
[TemplatePart(Name = PartFitButton, Type = typeof(ButtonBase))]
public class Model3DPreview : Control
{
    private const string PartViewportHost = "PART_ViewportHost";
    private const string PartCamera = "PART_Camera";
    private const string PartModelVisual = "PART_ModelVisual";
    private const string PartGridVisual = "PART_GridVisual";
    private const string PartIsoButton = "PART_IsoButton";
    private const string PartFrontButton = "PART_FrontButton";
    private const string PartTopButton = "PART_TopButton";
    private const string PartRightButton = "PART_RightButton";
    private const string PartFitButton = "PART_FitButton";

    private FrameworkElement? _viewportHost;
    private PerspectiveCamera? _camera;
    private ModelVisual3D? _modelVisual;
    private ModelVisual3D? _gridVisual;
    private ButtonBase? _isoButton;
    private ButtonBase? _frontButton;
    private ButtonBase? _topButton;
    private ButtonBase? _rightButton;
    private ButtonBase? _fitButton;

    private bool _isDragging;
    private bool _isPanning;
    private Point _lastPointer;

    static Model3DPreview()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(Model3DPreview), new FrameworkPropertyMetadata(typeof(Model3DPreview)));
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() =>
        new FrameworkElementAutomationPeer(this);

    #region Dependency properties

    /// <summary>Identifies the <see cref="Model"/> dependency property.</summary>
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(
        nameof(Model), typeof(Model3D), typeof(Model3DPreview), new PropertyMetadata(null, OnContentChanged));

    /// <summary>Gets or sets the displayed <see cref="Model3D"/> scene. Takes precedence over <see cref="Mesh"/> when non-null.</summary>
    public Model3D? Model
    {
        get => (Model3D?)GetValue(ModelProperty);
        set => SetValue(ModelProperty, value);
    }

    /// <summary>Identifies the <see cref="Mesh"/> dependency property.</summary>
    public static readonly DependencyProperty MeshProperty = DependencyProperty.Register(
        nameof(Mesh), typeof(MeshGeometry3D), typeof(Model3DPreview), new PropertyMetadata(null, OnContentChanged));

    /// <summary>Gets or sets a standalone <see cref="MeshGeometry3D"/> wrapped automatically in a shaded <see cref="GeometryModel3D"/>.</summary>
    public MeshGeometry3D? Mesh
    {
        get => (MeshGeometry3D?)GetValue(MeshProperty);
        set => SetValue(MeshProperty, value);
    }

    /// <summary>Identifies the <see cref="SurfaceBrush"/> dependency property.</summary>
    public static readonly DependencyProperty SurfaceBrushProperty = DependencyProperty.Register(
        nameof(SurfaceBrush), typeof(Brush), typeof(Model3DPreview), new PropertyMetadata(null, OnSurfaceBrushChanged));

    /// <summary>Gets or sets the diffuse surface brush applied when rendering <see cref="Mesh"/>.</summary>
    public Brush? SurfaceBrush
    {
        get => (Brush?)GetValue(SurfaceBrushProperty);
        set => SetValue(SurfaceBrushProperty, value);
    }

    /// <summary>Identifies the <see cref="Yaw"/> dependency property.</summary>
    public static readonly DependencyProperty YawProperty = DependencyProperty.Register(
        nameof(Yaw), typeof(double), typeof(Model3DPreview), new PropertyMetadata(45.0, OnCameraPropertyChanged, CoerceYaw));

    /// <summary>Gets or sets the camera horizontal azimuth angle in degrees.</summary>
    public double Yaw
    {
        get => (double)GetValue(YawProperty);
        set => SetValue(YawProperty, value);
    }

    /// <summary>Identifies the <see cref="Pitch"/> dependency property.</summary>
    public static readonly DependencyProperty PitchProperty = DependencyProperty.Register(
        nameof(Pitch), typeof(double), typeof(Model3DPreview),
        new PropertyMetadata(30.0, OnCameraPropertyChanged, CoercePitch));

    /// <summary>Gets or sets the camera elevation angle in degrees (clamped to [-89, 89]).</summary>
    public double Pitch
    {
        get => (double)GetValue(PitchProperty);
        set => SetValue(PitchProperty, value);
    }

    /// <summary>Identifies the <see cref="Distance"/> dependency property.</summary>
    public static readonly DependencyProperty DistanceProperty = DependencyProperty.Register(
        nameof(Distance), typeof(double), typeof(Model3DPreview),
        new PropertyMetadata(5.0, OnCameraPropertyChanged, CoerceDistance));

    /// <summary>Gets or sets the camera distance from <see cref="Target"/>.</summary>
    public double Distance
    {
        get => (double)GetValue(DistanceProperty);
        set => SetValue(DistanceProperty, value);
    }

    /// <summary>Identifies the <see cref="Target"/> dependency property.</summary>
    public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(
        nameof(Target), typeof(Point3D), typeof(Model3DPreview), new PropertyMetadata(new Point3D(0, 0, 0), OnCameraPropertyChanged));

    /// <summary>Gets or sets the 3D orbit focus target point.</summary>
    public Point3D Target
    {
        get => (Point3D)GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    /// <summary>Identifies the <see cref="ShowGrid"/> dependency property.</summary>
    public static readonly DependencyProperty ShowGridProperty = DependencyProperty.Register(
        nameof(ShowGrid), typeof(bool), typeof(Model3DPreview), new PropertyMetadata(true, OnGridChanged));

    /// <summary>Gets or sets whether a reference ground grid is rendered under the model.</summary>
    public bool ShowGrid
    {
        get => (bool)GetValue(ShowGridProperty);
        set => SetValue(ShowGridProperty, value);
    }

    /// <summary>Identifies the <see cref="ShowToolbar"/> dependency property.</summary>
    public static readonly DependencyProperty ShowToolbarProperty = DependencyProperty.Register(
        nameof(ShowToolbar), typeof(bool), typeof(Model3DPreview), new PropertyMetadata(true));

    /// <summary>Gets or sets whether the camera preset toolbar is displayed.</summary>
    public bool ShowToolbar
    {
        get => (bool)GetValue(ShowToolbarProperty);
        set => SetValue(ShowToolbarProperty, value);
    }

    /// <summary>Identifies the <see cref="AutoFitOnModelChanged"/> dependency property.</summary>
    public static readonly DependencyProperty AutoFitOnModelChangedProperty = DependencyProperty.Register(
        nameof(AutoFitOnModelChanged), typeof(bool), typeof(Model3DPreview), new PropertyMetadata(true));

    /// <summary>Gets or sets whether updating <see cref="Model"/> or <see cref="Mesh"/> automatically fits the camera.</summary>
    public bool AutoFitOnModelChanged
    {
        get => (bool)GetValue(AutoFitOnModelChangedProperty);
        set => SetValue(AutoFitOnModelChangedProperty, value);
    }

    /// <summary>Identifies the <see cref="EmptyText"/> dependency property.</summary>
    public static readonly DependencyProperty EmptyTextProperty = DependencyProperty.Register(
        nameof(EmptyText), typeof(string), typeof(Model3DPreview), new PropertyMetadata("No 3D model loaded"));

    /// <summary>Gets or sets the empty state text displayed when no model is present.</summary>
    public string EmptyText
    {
        get => (string)GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    private static readonly DependencyPropertyKey HasModelPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(HasModel), typeof(bool), typeof(Model3DPreview), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="HasModel"/> read-only dependency property.</summary>
    public static readonly DependencyProperty HasModelProperty = HasModelPropertyKey.DependencyProperty;

    /// <summary>Gets whether a <see cref="Model"/> or <see cref="Mesh"/> is currently loaded.</summary>
    public bool HasModel => (bool)GetValue(HasModelProperty);

    private static readonly DependencyPropertyKey TriangleCountPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(TriangleCount), typeof(int), typeof(Model3DPreview), new PropertyMetadata(0));

    /// <summary>Identifies the <see cref="TriangleCount"/> read-only dependency property.</summary>
    public static readonly DependencyProperty TriangleCountProperty = TriangleCountPropertyKey.DependencyProperty;

    /// <summary>Gets the total triangle count in the active 3D content.</summary>
    public int TriangleCount => (int)GetValue(TriangleCountProperty);

    private static readonly DependencyPropertyKey VertexCountPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(VertexCount), typeof(int), typeof(Model3DPreview), new PropertyMetadata(0));

    /// <summary>Identifies the <see cref="VertexCount"/> read-only dependency property.</summary>
    public static readonly DependencyProperty VertexCountProperty = VertexCountPropertyKey.DependencyProperty;

    /// <summary>Gets the total vertex count in the active 3D content.</summary>
    public int VertexCount => (int)GetValue(VertexCountProperty);

    #endregion

    /// <inheritdoc />
    public override void OnApplyTemplate()
    {
        if (_viewportHost is not null)
        {
            _viewportHost.MouseDown -= OnViewportMouseDown;
            _viewportHost.MouseMove -= OnViewportMouseMove;
            _viewportHost.MouseUp -= OnViewportMouseUp;
            _viewportHost.LostMouseCapture -= OnViewportLostMouseCapture;
            _viewportHost.MouseWheel -= OnViewportMouseWheel;
        }

        _isDragging = false;
        _isPanning = false;
        DetachButton(_isoButton, OnIsoClick);
        DetachButton(_frontButton, OnFrontClick);
        DetachButton(_topButton, OnTopClick);
        DetachButton(_rightButton, OnRightClick);
        DetachButton(_fitButton, OnFitClick);

        base.OnApplyTemplate();

        _viewportHost = GetTemplateChild(PartViewportHost) as FrameworkElement;
        _camera = GetTemplateChild(PartCamera) as PerspectiveCamera;
        _modelVisual = GetTemplateChild(PartModelVisual) as ModelVisual3D;
        _gridVisual = GetTemplateChild(PartGridVisual) as ModelVisual3D;
        _isoButton = GetTemplateChild(PartIsoButton) as ButtonBase;
        _frontButton = GetTemplateChild(PartFrontButton) as ButtonBase;
        _topButton = GetTemplateChild(PartTopButton) as ButtonBase;
        _rightButton = GetTemplateChild(PartRightButton) as ButtonBase;
        _fitButton = GetTemplateChild(PartFitButton) as ButtonBase;

        if (_viewportHost is not null)
        {
            _viewportHost.MouseDown += OnViewportMouseDown;
            _viewportHost.MouseMove += OnViewportMouseMove;
            _viewportHost.MouseUp += OnViewportMouseUp;
            _viewportHost.LostMouseCapture += OnViewportLostMouseCapture;
            _viewportHost.MouseWheel += OnViewportMouseWheel;
        }

        AttachButton(_isoButton, OnIsoClick);
        AttachButton(_frontButton, OnFrontClick);
        AttachButton(_topButton, OnTopClick);
        AttachButton(_rightButton, OnRightClick);
        AttachButton(_fitButton, OnFitClick);

        RebuildVisuals(fitCamera: false);
        UpdateCameraTransform();
    }

    #region Public methods

    /// <summary>Centers <see cref="Target"/> on the model bounding box and adjusts <see cref="Distance"/> to frame it.</summary>
    public void FitToView() => FitToView(ResolveActiveModel());

    private void FitToView(Model3D? active)
    {
        if (active is null)
        {
            SetCurrentValue(TargetProperty, new Point3D(0, 0, 0));
            SetCurrentValue(DistanceProperty, 5.0);
            return;
        }

        var bounds = active.Bounds;
        if (bounds.IsEmpty)
        {
            SetCurrentValue(TargetProperty, new Point3D(0, 0, 0));
            SetCurrentValue(DistanceProperty, 5.0);
            return;
        }

        var center = new Point3D(
            bounds.X + bounds.SizeX * 0.5,
            bounds.Y + bounds.SizeY * 0.5,
            bounds.Z + bounds.SizeZ * 0.5);
        var radius = Math.Sqrt(bounds.SizeX * bounds.SizeX + bounds.SizeY * bounds.SizeY + bounds.SizeZ * bounds.SizeZ) * 0.5;
        if (!double.IsFinite(radius))
        {
            return;
        }

        var fovRad = (_camera?.FieldOfView ?? 45.0) * Math.PI / 180.0;
        var distance = Math.Max(0.25, radius / Math.Sin(fovRad * 0.5) * 1.15);

        SetCurrentValue(TargetProperty, center);
        SetCurrentValue(DistanceProperty, distance);
    }

    /// <summary>Moves the camera to a standard engineering orientation preset while preserving framing.</summary>
    public void SetCameraPreset(Model3DCameraPreset preset)
    {
        (double yaw, double pitch) = preset switch
        {
            Model3DCameraPreset.Isometric => (45.0, 30.0),
            Model3DCameraPreset.Front => (90.0, 0.0),
            Model3DCameraPreset.Back => (-90.0, 0.0),
            Model3DCameraPreset.Right => (0.0, 0.0),
            Model3DCameraPreset.Left => (180.0, 0.0),
            Model3DCameraPreset.Top => (90.0, 89.0),
            Model3DCameraPreset.Bottom => (90.0, -89.0),
            _ => (45.0, 30.0),
        };

        SetCurrentValue(YawProperty, yaw);
        SetCurrentValue(PitchProperty, pitch);
    }

    /// <summary>Resets to the isometric angle and fits the model into view.</summary>
    public void ResetView()
    {
        SetCameraPreset(Model3DCameraPreset.Isometric);
        FitToView();
    }

    #endregion

    private static object CoerceYaw(DependencyObject d, object baseValue)
    {
        var val = (double)baseValue;
        return double.IsFinite(val) ? val : 45.0;
    }

    private static object CoercePitch(DependencyObject d, object baseValue)
    {
        var val = (double)baseValue;
        return double.IsFinite(val) ? Math.Clamp(val, -89.0, 89.0) : 30.0;
    }

    private static object CoerceDistance(DependencyObject d, object baseValue)
    {
        var val = (double)baseValue;
        return double.IsFinite(val) ? Math.Max(0.05, val) : 5.0;
    }

    private static void OnContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var preview = (Model3DPreview)d;
        preview.RebuildVisuals(fitCamera: preview.AutoFitOnModelChanged);
    }

    private static void OnSurfaceBrushChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((Model3DPreview)d).RebuildVisuals(fitCamera: false);

    private static void OnGridChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((Model3DPreview)d).RebuildGridVisual(((Model3DPreview)d).ResolveActiveModel());

    private static void OnCameraPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((Model3DPreview)d).UpdateCameraTransform();

    private Model3D? ResolveActiveModel()
    {
        if (Model is not null)
        {
            return Model;
        }

        if (Mesh is { Positions.Count: > 0 } mesh)
        {
            var brush = SurfaceBrush ?? new SolidColorBrush(Color.FromRgb(0x70, 0x9C, 0xC8));
            var materialGroup = new MaterialGroup();
            materialGroup.Children.Add(new DiffuseMaterial(brush));
            materialGroup.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb(0x60, 0xFF, 0xFF, 0xFF)), 32.0));

            return new GeometryModel3D(mesh, materialGroup)
            {
                BackMaterial = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(0x52, 0x62, 0x74))),
            };
        }

        return null;
    }

    private void RebuildVisuals(bool fitCamera)
    {
        var active = ResolveActiveModel();
        var (triangles, vertices) = CountGeometry(active);
        SetValue(HasModelPropertyKey, active is not null);
        SetValue(TriangleCountPropertyKey, triangles);
        SetValue(VertexCountPropertyKey, vertices);

        if (_modelVisual is not null)
        {
            _modelVisual.Content = active;
        }

        RebuildGridVisual(active);

        if (fitCamera && active is not null)
        {
            FitToView(active);
        }
        else
        {
            UpdateCameraTransform();
        }
    }

    private void RebuildGridVisual(Model3D? active)
    {
        if (_gridVisual is null)
        {
            return;
        }

        if (!ShowGrid)
        {
            _gridVisual.Content = null;
            return;
        }

        var bounds = active?.Bounds ?? Rect3D.Empty;
        var y = bounds.IsEmpty ? 0.0 : bounds.Y - 0.002;
        var cx = bounds.IsEmpty ? 0.0 : bounds.X + bounds.SizeX * 0.5;
        var cz = bounds.IsEmpty ? 0.0 : bounds.Z + bounds.SizeZ * 0.5;
        var span = bounds.IsEmpty ? 4.0 : Math.Max(2.0, Math.Max(bounds.SizeX, bounds.SizeZ) * 1.6);
        var half = span * 0.5;
        var thickness = Math.Max(0.006, span * 0.003);
        const int divisions = 10;

        var mesh = new MeshGeometry3D();
        void AddStrip(Point3D a, Point3D b, Vector3D perp)
        {
            var idx = mesh.Positions.Count;
            mesh.Positions.Add(a - perp);
            mesh.Positions.Add(a + perp);
            mesh.Positions.Add(b + perp);
            mesh.Positions.Add(b - perp);
            mesh.TriangleIndices.Add(idx);
            mesh.TriangleIndices.Add(idx + 1);
            mesh.TriangleIndices.Add(idx + 2);
            mesh.TriangleIndices.Add(idx);
            mesh.TriangleIndices.Add(idx + 2);
            mesh.TriangleIndices.Add(idx + 3);
        }

        for (var i = 0; i <= divisions; i++)
        {
            var t = -half + span * i / divisions;
            AddStrip(new Point3D(cx - half, y, cz + t), new Point3D(cx + half, y, cz + t), new Vector3D(0, 0, thickness));
            AddStrip(new Point3D(cx + t, y, cz - half), new Point3D(cx + t, y, cz + half), new Vector3D(thickness, 0, 0));
        }

        mesh.Freeze();
        var material = new DiffuseMaterial(new SolidColorBrush(Color.FromArgb(0x55, 0x80, 0x88, 0x92)));
        _gridVisual.Content = new GeometryModel3D(mesh, material) { BackMaterial = material };
    }

    private void UpdateCameraTransform()
    {
        if (_camera is null)
        {
            return;
        }

        var yawRad = (double.IsFinite(Yaw) ? Yaw : 45.0) * Math.PI / 180.0;
        var pitchRad = Math.Clamp(double.IsFinite(Pitch) ? Pitch : 30.0, -89.0, 89.0) * Math.PI / 180.0;
        var cosPitch = Math.Cos(pitchRad);

        var offsetDir = new Vector3D(
            cosPitch * Math.Cos(yawRad),
            Math.Sin(pitchRad),
            cosPitch * Math.Sin(yawRad));

        var dist = double.IsFinite(Distance) ? Math.Max(0.05, Distance) : 5.0;
        _camera.NearPlaneDistance = Math.Clamp(dist * 0.01, 0.001, 0.125);
        _camera.FarPlaneDistance = Math.Max(1000.0, dist * 100.0);
        _camera.Position = Target + offsetDir * dist;
        _camera.LookDirection = -offsetDir;
        _camera.UpDirection = new Vector3D(0, 1, 0);
    }

    private static (int Triangles, int Vertices) CountGeometry(Model3D? model)
    {
        if (model is null)
        {
            return (0, 0);
        }

        if (model is GeometryModel3D { Geometry: MeshGeometry3D mesh })
        {
            var verts = mesh.Positions?.Count ?? 0;
            var tris = mesh.TriangleIndices is { Count: > 0 } idx ? idx.Count / 3 : verts / 3;
            return (tris, verts);
        }

        if (model is Model3DGroup group)
        {
            var totalTris = 0;
            var totalVerts = 0;
            foreach (var child in group.Children)
            {
                var (t, v) = CountGeometry(child);
                totalTris += t;
                totalVerts += v;
            }

            return (totalTris, totalVerts);
        }

        return (0, 0);
    }

    private void OnViewportMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_viewportHost is null)
        {
            return;
        }

        if (e.ClickCount == 2 && e.ChangedButton is MouseButton.Left or MouseButton.Middle)
        {
            FitToView();
            e.Handled = true;
            return;
        }

        var shift = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
        if (e.ChangedButton == MouseButton.Right || (shift && e.ChangedButton is MouseButton.Left or MouseButton.Middle))
        {
            _isPanning = true;
            _isDragging = true;
        }
        else if (e.ChangedButton is MouseButton.Left or MouseButton.Middle)
        {
            _isPanning = false;
            _isDragging = true;
        }
        else
        {
            return;
        }

        _lastPointer = e.GetPosition(_viewportHost);
        _viewportHost.CaptureMouse();
        e.Handled = true;
    }

    private void OnViewportMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging || _viewportHost is null)
        {
            return;
        }

        var current = e.GetPosition(_viewportHost);
        var dx = current.X - _lastPointer.X;
        var dy = current.Y - _lastPointer.Y;
        _lastPointer = current;

        if (_isPanning)
        {
            var yawRad = Yaw * Math.PI / 180.0;
            var pitchRad = Math.Clamp(Pitch, -89.0, 89.0) * Math.PI / 180.0;
            var look = new Vector3D(
                -Math.Cos(pitchRad) * Math.Cos(yawRad),
                -Math.Sin(pitchRad),
                -Math.Cos(pitchRad) * Math.Sin(yawRad));
            var right = Vector3D.CrossProduct(look, new Vector3D(0, 1, 0));
            if (right.LengthSquared > 1e-10)
            {
                right.Normalize();
            }

            var camUp = Vector3D.CrossProduct(right, look);
            if (camUp.LengthSquared > 1e-10)
            {
                camUp.Normalize();
            }

            var scale = Distance * 0.002;
            SetCurrentValue(TargetProperty, Target - right * (dx * scale) + camUp * (dy * scale));
        }
        else
        {
            SetCurrentValue(YawProperty, Yaw + dx * 0.45);
            SetCurrentValue(PitchProperty, Math.Clamp(Pitch + dy * 0.45, -89.0, 89.0));
        }
    }

    private void OnViewportMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging && _viewportHost is not null)
        {
            _isDragging = false;
            _isPanning = false;
            _viewportHost.ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    private void OnViewportLostMouseCapture(object sender, MouseEventArgs e)
    {
        _isDragging = false;
        _isPanning = false;
    }

    private void OnViewportMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var factor = e.Delta > 0 ? 0.88 : 1.14;
        SetCurrentValue(DistanceProperty, Math.Max(0.05, Distance * factor));
        e.Handled = true;
    }

    private void OnIsoClick(object sender, RoutedEventArgs e) => SetCameraPreset(Model3DCameraPreset.Isometric);
    private void OnFrontClick(object sender, RoutedEventArgs e) => SetCameraPreset(Model3DCameraPreset.Front);
    private void OnTopClick(object sender, RoutedEventArgs e) => SetCameraPreset(Model3DCameraPreset.Top);
    private void OnRightClick(object sender, RoutedEventArgs e) => SetCameraPreset(Model3DCameraPreset.Right);
    private void OnFitClick(object sender, RoutedEventArgs e) => FitToView();

    private static void AttachButton(ButtonBase? button, RoutedEventHandler handler)
    {
        if (button is not null)
        {
            button.Click += handler;
        }
    }

    private static void DetachButton(ButtonBase? button, RoutedEventHandler handler)
    {
        if (button is not null)
        {
            button.Click -= handler;
        }
    }
}
