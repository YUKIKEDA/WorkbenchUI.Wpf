using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WorkbenchUI.Wpf.Controls;

/// <summary>
/// Interactive image preview control with cursor-centered mouse wheel zoom, drag-to-pan,
/// 90-degree rotation, optional checkerboard transparency backdrop, fit/reset actions, and double-click fit.
/// </summary>
[TemplatePart(Name = PartViewport, Type = typeof(FrameworkElement))]
[TemplatePart(Name = PartFitButton, Type = typeof(ButtonBase))]
[TemplatePart(Name = PartResetZoomButton, Type = typeof(ButtonBase))]
[TemplatePart(Name = PartZoomInButton, Type = typeof(ButtonBase))]
[TemplatePart(Name = PartZoomOutButton, Type = typeof(ButtonBase))]
[TemplatePart(Name = PartRotateLeftButton, Type = typeof(ButtonBase))]
[TemplatePart(Name = PartRotateRightButton, Type = typeof(ButtonBase))]
public class ImageViewer : Control
{
    private const string PartViewport = "PART_Viewport";
    private const string PartFitButton = "PART_FitButton";
    private const string PartResetZoomButton = "PART_ResetZoomButton";
    private const string PartZoomInButton = "PART_ZoomInButton";
    private const string PartZoomOutButton = "PART_ZoomOutButton";
    private const string PartRotateLeftButton = "PART_RotateLeftButton";
    private const string PartRotateRightButton = "PART_RotateRightButton";

    private FrameworkElement? _viewport;
    private ButtonBase? _fitButton;
    private ButtonBase? _resetZoomButton;
    private ButtonBase? _zoomInButton;
    private ButtonBase? _zoomOutButton;
    private ButtonBase? _rotateLeftButton;
    private ButtonBase? _rotateRightButton;
    private bool _isPanning;
    private bool _needsInitialFit;
    private Point _lastPanPoint;

    static ImageViewer()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(ImageViewer), new FrameworkPropertyMetadata(typeof(ImageViewer)));
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() =>
        new FrameworkElementAutomationPeer(this);

    #region Dependency properties

    /// <summary>Identifies the <see cref="Source"/> dependency property.</summary>
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(ImageSource), typeof(ImageViewer), new PropertyMetadata(null, OnSourceChanged));

    /// <summary>Gets or sets the displayed <see cref="ImageSource"/>.</summary>
    public ImageSource? Source
    {
        get => (ImageSource?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>Identifies the <see cref="Zoom"/> dependency property.</summary>
    public static readonly DependencyProperty ZoomProperty = DependencyProperty.Register(
        nameof(Zoom), typeof(double), typeof(ImageViewer),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, null, CoerceZoom));

    /// <summary>Gets or sets the current zoom magnification factor (1.0 = 100%).</summary>
    public double Zoom
    {
        get => (double)GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    /// <summary>Identifies the <see cref="MinZoom"/> dependency property.</summary>
    public static readonly DependencyProperty MinZoomProperty = DependencyProperty.Register(
        nameof(MinZoom), typeof(double), typeof(ImageViewer), new PropertyMetadata(0.05, OnZoomBoundsChanged));

    /// <summary>Gets or sets the minimum allowed zoom factor.</summary>
    public double MinZoom
    {
        get => (double)GetValue(MinZoomProperty);
        set => SetValue(MinZoomProperty, value);
    }

    /// <summary>Identifies the <see cref="MaxZoom"/> dependency property.</summary>
    public static readonly DependencyProperty MaxZoomProperty = DependencyProperty.Register(
        nameof(MaxZoom), typeof(double), typeof(ImageViewer), new PropertyMetadata(32.0, OnZoomBoundsChanged));

    /// <summary>Gets or sets the maximum allowed zoom factor.</summary>
    public double MaxZoom
    {
        get => (double)GetValue(MaxZoomProperty);
        set => SetValue(MaxZoomProperty, value);
    }

    /// <summary>Identifies the <see cref="ZoomFactor"/> dependency property.</summary>
    public static readonly DependencyProperty ZoomFactorProperty = DependencyProperty.Register(
        nameof(ZoomFactor), typeof(double), typeof(ImageViewer), new PropertyMetadata(1.25));

    /// <summary>Gets or sets the multiplicative step applied by wheel and toolbar zoom actions.</summary>
    public double ZoomFactor
    {
        get => (double)GetValue(ZoomFactorProperty);
        set => SetValue(ZoomFactorProperty, value);
    }

    /// <summary>Identifies the <see cref="OffsetX"/> dependency property.</summary>
    public static readonly DependencyProperty OffsetXProperty = DependencyProperty.Register(
        nameof(OffsetX), typeof(double), typeof(ImageViewer),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, null, CoerceFiniteZero));

    /// <summary>Gets or sets the horizontal viewport pan offset in DIPs.</summary>
    public double OffsetX
    {
        get => (double)GetValue(OffsetXProperty);
        set => SetValue(OffsetXProperty, value);
    }

    /// <summary>Identifies the <see cref="OffsetY"/> dependency property.</summary>
    public static readonly DependencyProperty OffsetYProperty = DependencyProperty.Register(
        nameof(OffsetY), typeof(double), typeof(ImageViewer),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, null, CoerceFiniteZero));

    /// <summary>Gets or sets the vertical viewport pan offset in DIPs.</summary>
    public double OffsetY
    {
        get => (double)GetValue(OffsetYProperty);
        set => SetValue(OffsetYProperty, value);
    }

    /// <summary>Identifies the <see cref="RotationAngle"/> dependency property.</summary>
    public static readonly DependencyProperty RotationAngleProperty = DependencyProperty.Register(
        nameof(RotationAngle), typeof(double), typeof(ImageViewer), new PropertyMetadata(0.0, null, CoerceFiniteZero));

    /// <summary>Gets or sets the image clockwise rotation angle in degrees.</summary>
    public double RotationAngle
    {
        get => (double)GetValue(RotationAngleProperty);
        set => SetValue(RotationAngleProperty, value);
    }

    /// <summary>Identifies the <see cref="ShowCheckerboard"/> dependency property.</summary>
    public static readonly DependencyProperty ShowCheckerboardProperty = DependencyProperty.Register(
        nameof(ShowCheckerboard), typeof(bool), typeof(ImageViewer), new PropertyMetadata(true));

    /// <summary>Gets or sets whether a subtle checkerboard transparency backdrop is drawn behind the image.</summary>
    public bool ShowCheckerboard
    {
        get => (bool)GetValue(ShowCheckerboardProperty);
        set => SetValue(ShowCheckerboardProperty, value);
    }

    /// <summary>Identifies the <see cref="ShowToolbar"/> dependency property.</summary>
    public static readonly DependencyProperty ShowToolbarProperty = DependencyProperty.Register(
        nameof(ShowToolbar), typeof(bool), typeof(ImageViewer), new PropertyMetadata(true));

    /// <summary>Gets or sets whether the top zoom/rotation toolbar is visible.</summary>
    public bool ShowToolbar
    {
        get => (bool)GetValue(ShowToolbarProperty);
        set => SetValue(ShowToolbarProperty, value);
    }

    /// <summary>Identifies the <see cref="AutoFitOnSourceChanged"/> dependency property.</summary>
    public static readonly DependencyProperty AutoFitOnSourceChangedProperty = DependencyProperty.Register(
        nameof(AutoFitOnSourceChanged), typeof(bool), typeof(ImageViewer), new PropertyMetadata(true));

    /// <summary>Gets or sets whether changing <see cref="Source"/> automatically fits the image to the viewport.</summary>
    public bool AutoFitOnSourceChanged
    {
        get => (bool)GetValue(AutoFitOnSourceChangedProperty);
        set => SetValue(AutoFitOnSourceChangedProperty, value);
    }

    /// <summary>Identifies the <see cref="EmptyText"/> dependency property.</summary>
    public static readonly DependencyProperty EmptyTextProperty = DependencyProperty.Register(
        nameof(EmptyText), typeof(string), typeof(ImageViewer), new PropertyMetadata("No image loaded"));

    /// <summary>Gets or sets the message displayed when <see cref="Source"/> is <see langword="null"/>.</summary>
    public string EmptyText
    {
        get => (string)GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    private static readonly DependencyPropertyKey HasImagePropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(HasImage), typeof(bool), typeof(ImageViewer), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="HasImage"/> read-only dependency property.</summary>
    public static readonly DependencyProperty HasImageProperty = HasImagePropertyKey.DependencyProperty;

    /// <summary>Gets whether a non-null <see cref="Source"/> is set.</summary>
    public bool HasImage => (bool)GetValue(HasImageProperty);

    private static readonly DependencyPropertyKey ImageWidthPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(ImageWidth), typeof(int), typeof(ImageViewer), new PropertyMetadata(0));

    /// <summary>Identifies the <see cref="ImageWidth"/> read-only dependency property.</summary>
    public static readonly DependencyProperty ImageWidthProperty = ImageWidthPropertyKey.DependencyProperty;

    /// <summary>Gets the width of <see cref="Source"/> in pixels/DIPs rounded to integer, or 0.</summary>
    public int ImageWidth => (int)GetValue(ImageWidthProperty);

    private static readonly DependencyPropertyKey ImageHeightPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(ImageHeight), typeof(int), typeof(ImageViewer), new PropertyMetadata(0));

    /// <summary>Identifies the <see cref="ImageHeight"/> read-only dependency property.</summary>
    public static readonly DependencyProperty ImageHeightProperty = ImageHeightPropertyKey.DependencyProperty;

    /// <summary>Gets the height of <see cref="Source"/> in pixels/DIPs rounded to integer, or 0.</summary>
    public int ImageHeight => (int)GetValue(ImageHeightProperty);

    #endregion

    /// <inheritdoc />
    public override void OnApplyTemplate()
    {
        if (_viewport is not null)
        {
            _viewport.MouseWheel -= OnViewportMouseWheel;
            _viewport.MouseLeftButtonDown -= OnViewportMouseLeftButtonDown;
            _viewport.MouseMove -= OnViewportMouseMove;
            _viewport.MouseLeftButtonUp -= OnViewportMouseLeftButtonUp;
            _viewport.LostMouseCapture -= OnViewportLostMouseCapture;
            _viewport.SizeChanged -= OnViewportSizeChanged;
        }

        _isPanning = false;
        DetachButton(_fitButton, OnFitClick);
        DetachButton(_resetZoomButton, OnResetZoomClick);
        DetachButton(_zoomInButton, OnZoomInClick);
        DetachButton(_zoomOutButton, OnZoomOutClick);
        DetachButton(_rotateLeftButton, OnRotateLeftClick);
        DetachButton(_rotateRightButton, OnRotateRightClick);

        base.OnApplyTemplate();

        _viewport = GetTemplateChild(PartViewport) as FrameworkElement;
        _fitButton = GetTemplateChild(PartFitButton) as ButtonBase;
        _resetZoomButton = GetTemplateChild(PartResetZoomButton) as ButtonBase;
        _zoomInButton = GetTemplateChild(PartZoomInButton) as ButtonBase;
        _zoomOutButton = GetTemplateChild(PartZoomOutButton) as ButtonBase;
        _rotateLeftButton = GetTemplateChild(PartRotateLeftButton) as ButtonBase;
        _rotateRightButton = GetTemplateChild(PartRotateRightButton) as ButtonBase;

        if (_viewport is not null)
        {
            _viewport.MouseWheel += OnViewportMouseWheel;
            _viewport.MouseLeftButtonDown += OnViewportMouseLeftButtonDown;
            _viewport.MouseMove += OnViewportMouseMove;
            _viewport.MouseLeftButtonUp += OnViewportMouseLeftButtonUp;
            _viewport.LostMouseCapture += OnViewportLostMouseCapture;
            _viewport.SizeChanged += OnViewportSizeChanged;
        }

        AttachButton(_fitButton, OnFitClick);
        AttachButton(_resetZoomButton, OnResetZoomClick);
        AttachButton(_zoomInButton, OnZoomInClick);
        AttachButton(_zoomOutButton, OnZoomOutClick);
        AttachButton(_rotateLeftButton, OnRotateLeftClick);
        AttachButton(_rotateRightButton, OnRotateRightClick);
    }

    #region Public methods

    /// <summary>Scales and centers the image so its full extent fits inside the viewport.</summary>
    public void FitToView()
    {
        if (Source is null)
        {
            return;
        }

        var (vw, vh) = GetViewportDimensions();
        var (iw, ih) = (Source.Width, Source.Height);
        if (vw <= 0 || vh <= 0 || iw <= 0 || ih <= 0 || !double.IsFinite(iw) || !double.IsFinite(ih))
        {
            return;
        }

        var quarterTurns = Math.Abs((int)Math.Round(RotationAngle / 90.0)) % 2;
        var effectiveW = quarterTurns == 1 ? ih : iw;
        var effectiveH = quarterTurns == 1 ? iw : ih;

        var padding = 16.0;
        var availW = Math.Max(1.0, vw - padding);
        var availH = Math.Max(1.0, vh - padding);
        var fitZoom = ClampZoom(Math.Min(availW / effectiveW, availH / effectiveH));

        _needsInitialFit = false;
        SetCurrentValue(ZoomProperty, fitZoom);
        SetCurrentValue(OffsetXProperty, (vw - iw * fitZoom) * 0.5);
        SetCurrentValue(OffsetYProperty, (vh - ih * fitZoom) * 0.5);
    }

    /// <summary>Resets <see cref="Zoom"/> to 1.0 (100%, clamped to bounds) and centers the image in the viewport.</summary>
    public void ResetZoom()
    {
        _needsInitialFit = false;
        SetCurrentValue(ZoomProperty, 1.0);
        var actualZoom = Zoom;

        var (vw, vh) = GetViewportDimensions();
        if (Source is not null && vw > 0 && vh > 0 && Source.Width > 0 && Source.Height > 0 &&
            double.IsFinite(Source.Width) && double.IsFinite(Source.Height))
        {
            SetCurrentValue(OffsetXProperty, (vw - Source.Width * actualZoom) * 0.5);
            SetCurrentValue(OffsetYProperty, (vh - Source.Height * actualZoom) * 0.5);
        }
        else
        {
            SetCurrentValue(OffsetXProperty, 0.0);
            SetCurrentValue(OffsetYProperty, 0.0);
        }
    }

    /// <summary>Zooms in around the viewport center.</summary>
    public void ZoomIn() => ZoomAt(Zoom * SafeZoomFactor(), GetViewportCenter());

    /// <summary>Zooms out around the viewport center.</summary>
    public void ZoomOut() => ZoomAt(Zoom / SafeZoomFactor(), GetViewportCenter());

    /// <summary>Sets <see cref="Zoom"/> to <paramref name="targetZoom"/> while keeping the pixel under <paramref name="pivot"/> anchored.</summary>
    public void ZoomAt(double targetZoom, Point pivot)
    {
        var oldZoom = Zoom;
        var newZoom = ClampZoom(targetZoom);
        if (oldZoom <= 0 || Math.Abs(newZoom - oldZoom) < 1e-9 || !double.IsFinite(pivot.X) || !double.IsFinite(pivot.Y))
        {
            return;
        }

        _needsInitialFit = false;
        var ratio = newZoom / oldZoom;
        var newOffsetX = pivot.X - (pivot.X - OffsetX) * ratio;
        var newOffsetY = pivot.Y - (pivot.Y - OffsetY) * ratio;

        SetCurrentValue(ZoomProperty, newZoom);
        SetCurrentValue(OffsetXProperty, newOffsetX);
        SetCurrentValue(OffsetYProperty, newOffsetY);
    }

    /// <summary>Rotates the image counter-clockwise by 90 degrees.</summary>
    public void RotateLeft() => SetCurrentValue(RotationAngleProperty, NormalizeAngle(RotationAngle - 90.0));

    /// <summary>Rotates the image clockwise by 90 degrees.</summary>
    public void RotateRight() => SetCurrentValue(RotationAngleProperty, NormalizeAngle(RotationAngle + 90.0));

    #endregion

    private static object CoerceFiniteZero(DependencyObject d, object baseValue)
    {
        var v = (double)baseValue;
        return double.IsFinite(v) ? v : 0.0;
    }

    private static void OnZoomBoundsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((ImageViewer)d).CoerceValue(ZoomProperty);

    private static object CoerceZoom(DependencyObject d, object baseValue)
    {
        var viewer = (ImageViewer)d;
        return viewer.ClampZoom((double)baseValue);
    }

    private double SafeZoomFactor() =>
        double.IsFinite(ZoomFactor) && ZoomFactor > 1.01 ? ZoomFactor : 1.25;

    private double ClampZoom(double value)
    {
        if (!double.IsFinite(value))
        {
            value = 1.0;
        }

        var min = double.IsFinite(MinZoom) ? Math.Max(0.001, MinZoom) : 0.05;
        var max = double.IsFinite(MaxZoom) ? Math.Max(min, MaxZoom) : Math.Max(min, 32.0);
        return Math.Clamp(value, min, max);
    }

    private static double NormalizeAngle(double angle)
    {
        if (!double.IsFinite(angle))
        {
            return 0.0;
        }

        var result = angle % 360.0;
        return result < 0 ? result + 360.0 : result;
    }

    private (double Width, double Height) GetViewportDimensions() =>
        _viewport is not null
            ? (_viewport.ActualWidth, _viewport.ActualHeight)
            : (ActualWidth, ActualHeight);

    private Point GetViewportCenter()
    {
        var (vw, vh) = GetViewportDimensions();
        return vw > 0 && vh > 0 ? new Point(vw * 0.5, vh * 0.5) : new Point(0, 0);
    }

    private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var viewer = (ImageViewer)d;
        var src = e.NewValue as ImageSource;

        viewer.SetValue(HasImagePropertyKey, src is not null);
        viewer.SetValue(ImageWidthPropertyKey, ResolvePixelDimension(src, isWidth: true));
        viewer.SetValue(ImageHeightPropertyKey, ResolvePixelDimension(src, isWidth: false));
        viewer.SetCurrentValue(RotationAngleProperty, 0.0);
        viewer._needsInitialFit = src is not null && viewer.AutoFitOnSourceChanged;

        if (viewer._needsInitialFit)
        {
            viewer.FitToView();
        }
    }

    private static int ResolvePixelDimension(ImageSource? src, bool isWidth)
    {
        if (src is BitmapSource bmp)
        {
            return isWidth ? bmp.PixelWidth : bmp.PixelHeight;
        }

        if (src is null)
        {
            return 0;
        }

        var val = isWidth ? src.Width : src.Height;
        return double.IsFinite(val) && val >= 0 && val <= int.MaxValue ? (int)Math.Round(val) : 0;
    }

    private void OnViewportSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_needsInitialFit && AutoFitOnSourceChanged && Source is not null)
        {
            FitToView();
        }
    }

    private void OnViewportMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Source is null || _viewport is null)
        {
            return;
        }

        var step = SafeZoomFactor();
        var factor = e.Delta > 0 ? step : 1.0 / step;
        ZoomAt(Zoom * factor, e.GetPosition(_viewport));
        e.Handled = true;
    }

    private void OnViewportMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Source is null || _viewport is null)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            FitToView();
            e.Handled = true;
            return;
        }

        _needsInitialFit = false;
        _isPanning = true;
        _lastPanPoint = e.GetPosition(_viewport);
        _viewport.CaptureMouse();
        e.Handled = true;
    }

    private void OnViewportMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPanning || _viewport is null)
        {
            return;
        }

        var current = e.GetPosition(_viewport);
        var delta = current - _lastPanPoint;
        _lastPanPoint = current;

        SetCurrentValue(OffsetXProperty, OffsetX + delta.X);
        SetCurrentValue(OffsetYProperty, OffsetY + delta.Y);
    }

    private void OnViewportMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isPanning && _viewport is not null)
        {
            _isPanning = false;
            _viewport.ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    private void OnViewportLostMouseCapture(object sender, MouseEventArgs e) =>
        _isPanning = false;

    private void OnFitClick(object sender, RoutedEventArgs e) => FitToView();
    private void OnResetZoomClick(object sender, RoutedEventArgs e) => ResetZoom();
    private void OnZoomInClick(object sender, RoutedEventArgs e) => ZoomIn();
    private void OnZoomOutClick(object sender, RoutedEventArgs e) => ZoomOut();
    private void OnRotateLeftClick(object sender, RoutedEventArgs e) => RotateLeft();
    private void OnRotateRightClick(object sender, RoutedEventArgs e) => RotateRight();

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
