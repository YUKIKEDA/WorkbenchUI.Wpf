using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Threading;

namespace WorkbenchUI.Wpf.Controls;

/// <summary>
/// Composite numeric range input control with paired lower and upper <see cref="NumericBox"/> editors.
/// Exposes <see cref="LowerValue"/> and <see cref="UpperValue"/> as nullable <see cref="double"/> values
/// (where <see langword="null"/> indicates an unbounded/unset side), shared <see cref="UnitProvider"/> and bounds,
/// optional automatic swap (<see cref="AutoOrder"/>), strict-inequality validation (<see cref="AllowEqual"/>),
/// and inline validation feedback via <see cref="IsRangeValid"/> and <see cref="ValidationError"/>.
/// </summary>
[TemplatePart(Name = PartLowerBox, Type = typeof(NumericBox))]
[TemplatePart(Name = PartUpperBox, Type = typeof(NumericBox))]
public class NumericRangeBox : Control
{
    private const string PartLowerBox = "PART_LowerBox";
    private const string PartUpperBox = "PART_UpperBox";

    private NumericBox? _lowerBox;
    private NumericBox? _upperBox;
    private bool _suppressUpdate;

    static NumericRangeBox()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(NumericRangeBox), new FrameworkPropertyMetadata(typeof(NumericRangeBox)));
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() =>
        new FrameworkElementAutomationPeer(this);

    #region Dependency properties

    /// <summary>Identifies the <see cref="LowerValue"/> dependency property.</summary>
    public static readonly DependencyProperty LowerValueProperty = DependencyProperty.Register(
        nameof(LowerValue), typeof(double?), typeof(NumericRangeBox),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnBoundChanged));

    /// <summary>Gets or sets the lower bound value in base units, or <see langword="null"/> when unset.</summary>
    public double? LowerValue
    {
        get => (double?)GetValue(LowerValueProperty);
        set => SetValue(LowerValueProperty, value);
    }

    /// <summary>Identifies the <see cref="UpperValue"/> dependency property.</summary>
    public static readonly DependencyProperty UpperValueProperty = DependencyProperty.Register(
        nameof(UpperValue), typeof(double?), typeof(NumericRangeBox),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnBoundChanged));

    /// <summary>Gets or sets the upper bound value in base units, or <see langword="null"/> when unset.</summary>
    public double? UpperValue
    {
        get => (double?)GetValue(UpperValueProperty);
        set => SetValue(UpperValueProperty, value);
    }

    /// <summary>Identifies the <see cref="Minimum"/> dependency property.</summary>
    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum), typeof(double), typeof(NumericRangeBox), new PropertyMetadata(double.NegativeInfinity, OnRuleChanged));

    /// <summary>Gets or sets the shared minimum value (in base units) allowed in either bound.</summary>
    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    /// <summary>Identifies the <see cref="Maximum"/> dependency property.</summary>
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(NumericRangeBox), new PropertyMetadata(double.PositiveInfinity, OnRuleChanged));

    /// <summary>Gets or sets the shared maximum value (in base units) allowed in either bound.</summary>
    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    /// <summary>Identifies the <see cref="Increment"/> dependency property.</summary>
    public static readonly DependencyProperty IncrementProperty = DependencyProperty.Register(
        nameof(Increment), typeof(double), typeof(NumericRangeBox), new PropertyMetadata(1.0));

    /// <summary>Gets or sets the step size (in display units) for spin buttons and keyboard stepping.</summary>
    public double Increment
    {
        get => (double)GetValue(IncrementProperty);
        set => SetValue(IncrementProperty, value);
    }

    /// <summary>Identifies the <see cref="Unit"/> dependency property.</summary>
    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(
        nameof(Unit), typeof(string), typeof(NumericRangeBox), new PropertyMetadata(null));

    /// <summary>Gets or sets the display-only unit label (no conversion). <see cref="UnitProvider"/> takes precedence when set.</summary>
    public string? Unit
    {
        get => (string?)GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    /// <summary>Identifies the <see cref="UnitProvider"/> dependency property.</summary>
    public static readonly DependencyProperty UnitProviderProperty = DependencyProperty.Register(
        nameof(UnitProvider), typeof(IUnitProvider), typeof(NumericRangeBox), new PropertyMetadata(null));

    /// <summary>Gets or sets the shared unit provider for converting between display and base units.</summary>
    public IUnitProvider? UnitProvider
    {
        get => (IUnitProvider?)GetValue(UnitProviderProperty);
        set => SetValue(UnitProviderProperty, value);
    }

    /// <summary>Identifies the <see cref="Format"/> dependency property.</summary>
    public static readonly DependencyProperty FormatProperty = DependencyProperty.Register(
        nameof(Format), typeof(string), typeof(NumericRangeBox), new PropertyMetadata("G"));

    /// <summary>Gets or sets the numeric format string used for display.</summary>
    public string Format
    {
        get => (string)GetValue(FormatProperty);
        set => SetValue(FormatProperty, value);
    }

    /// <summary>Identifies the <see cref="IsReadOnly"/> dependency property.</summary>
    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(
        nameof(IsReadOnly), typeof(bool), typeof(NumericRangeBox), new PropertyMetadata(false));

    /// <summary>Gets or sets whether the control is read-only.</summary>
    public bool IsReadOnly
    {
        get => (bool)GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    /// <summary>Identifies the <see cref="LowerLabel"/> dependency property.</summary>
    public static readonly DependencyProperty LowerLabelProperty = DependencyProperty.Register(
        nameof(LowerLabel), typeof(string), typeof(NumericRangeBox), new PropertyMetadata("Min"));

    /// <summary>Gets or sets the label displayed before the lower value box.</summary>
    public string LowerLabel
    {
        get => (string)GetValue(LowerLabelProperty);
        set => SetValue(LowerLabelProperty, value);
    }

    /// <summary>Identifies the <see cref="UpperLabel"/> dependency property.</summary>
    public static readonly DependencyProperty UpperLabelProperty = DependencyProperty.Register(
        nameof(UpperLabel), typeof(string), typeof(NumericRangeBox), new PropertyMetadata("Max"));

    /// <summary>Gets or sets the label displayed before the upper value box.</summary>
    public string UpperLabel
    {
        get => (string)GetValue(UpperLabelProperty);
        set => SetValue(UpperLabelProperty, value);
    }

    /// <summary>Identifies the <see cref="Separator"/> dependency property.</summary>
    public static readonly DependencyProperty SeparatorProperty = DependencyProperty.Register(
        nameof(Separator), typeof(string), typeof(NumericRangeBox), new PropertyMetadata("–"));

    /// <summary>Gets or sets the separator displayed between lower and upper boxes.</summary>
    public string Separator
    {
        get => (string)GetValue(SeparatorProperty);
        set => SetValue(SeparatorProperty, value);
    }

    /// <summary>Identifies the <see cref="AutoOrder"/> dependency property.</summary>
    public static readonly DependencyProperty AutoOrderProperty = DependencyProperty.Register(
        nameof(AutoOrder), typeof(bool), typeof(NumericRangeBox), new PropertyMetadata(false, OnRuleChanged));

    /// <summary>Gets or sets whether <see cref="LowerValue"/> and <see cref="UpperValue"/> are swapped automatically when Lower &gt; Upper.</summary>
    public bool AutoOrder
    {
        get => (bool)GetValue(AutoOrderProperty);
        set => SetValue(AutoOrderProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowEqual"/> dependency property.</summary>
    public static readonly DependencyProperty AllowEqualProperty = DependencyProperty.Register(
        nameof(AllowEqual), typeof(bool), typeof(NumericRangeBox), new PropertyMetadata(true, OnRuleChanged));

    /// <summary>Gets or sets whether equal bounds (<c>LowerValue == UpperValue</c>) are considered valid.</summary>
    public bool AllowEqual
    {
        get => (bool)GetValue(AllowEqualProperty);
        set => SetValue(AllowEqualProperty, value);
    }

    /// <summary>Identifies the <see cref="InvalidBoundErrorText"/> dependency property.</summary>
    public static readonly DependencyProperty InvalidBoundErrorTextProperty = DependencyProperty.Register(
        nameof(InvalidBoundErrorText), typeof(string), typeof(NumericRangeBox),
        new PropertyMetadata("Range bounds cannot be NaN.", OnRuleChanged));

    /// <summary>Gets or sets the error message used when a bound is <see cref="double.NaN"/>.</summary>
    public string InvalidBoundErrorText
    {
        get => (string)GetValue(InvalidBoundErrorTextProperty);
        set => SetValue(InvalidBoundErrorTextProperty, value);
    }

    /// <summary>Identifies the <see cref="InvertedRangeErrorText"/> dependency property.</summary>
    public static readonly DependencyProperty InvertedRangeErrorTextProperty = DependencyProperty.Register(
        nameof(InvertedRangeErrorText), typeof(string), typeof(NumericRangeBox),
        new PropertyMetadata("Lower bound must be less than or equal to upper bound.", OnRuleChanged));

    /// <summary>Gets or sets the error message used when <see cref="LowerValue"/> exceeds <see cref="UpperValue"/>.</summary>
    public string InvertedRangeErrorText
    {
        get => (string)GetValue(InvertedRangeErrorTextProperty);
        set => SetValue(InvertedRangeErrorTextProperty, value);
    }

    /// <summary>Identifies the <see cref="EqualRangeErrorText"/> dependency property.</summary>
    public static readonly DependencyProperty EqualRangeErrorTextProperty = DependencyProperty.Register(
        nameof(EqualRangeErrorText), typeof(string), typeof(NumericRangeBox),
        new PropertyMetadata("Lower bound must be strictly less than upper bound.", OnRuleChanged));

    /// <summary>Gets or sets the error message used when equal bounds violate <see cref="AllowEqual"/>.</summary>
    public string EqualRangeErrorText
    {
        get => (string)GetValue(EqualRangeErrorTextProperty);
        set => SetValue(EqualRangeErrorTextProperty, value);
    }

    /// <summary>Identifies the <see cref="OutOfRangeErrorText"/> dependency property.</summary>
    public static readonly DependencyProperty OutOfRangeErrorTextProperty = DependencyProperty.Register(
        nameof(OutOfRangeErrorText), typeof(string), typeof(NumericRangeBox),
        new PropertyMetadata("Value is outside the allowed Minimum/Maximum range.", OnRuleChanged));

    /// <summary>Gets or sets the error message used when a bound lies outside [<see cref="Minimum"/>, <see cref="Maximum"/>].</summary>
    public string OutOfRangeErrorText
    {
        get => (string)GetValue(OutOfRangeErrorTextProperty);
        set => SetValue(OutOfRangeErrorTextProperty, value);
    }

    /// <summary>Identifies the <see cref="InvalidLimitsErrorText"/> dependency property.</summary>
    public static readonly DependencyProperty InvalidLimitsErrorTextProperty = DependencyProperty.Register(
        nameof(InvalidLimitsErrorText), typeof(string), typeof(NumericRangeBox),
        new PropertyMetadata("Minimum must be less than or equal to Maximum.", OnRuleChanged));

    /// <summary>Gets or sets the error message used when <see cref="Minimum"/> exceeds <see cref="Maximum"/>.</summary>
    public string InvalidLimitsErrorText
    {
        get => (string)GetValue(InvalidLimitsErrorTextProperty);
        set => SetValue(InvalidLimitsErrorTextProperty, value);
    }

    private static readonly DependencyPropertyKey IsRangeValidPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(IsRangeValid), typeof(bool), typeof(NumericRangeBox), new PropertyMetadata(true));

    /// <summary>Identifies the <see cref="IsRangeValid"/> read-only dependency property.</summary>
    public static readonly DependencyProperty IsRangeValidProperty = IsRangeValidPropertyKey.DependencyProperty;

    /// <summary>Gets whether the current <see cref="LowerValue"/> and <see cref="UpperValue"/> pair satisfies range constraints.</summary>
    public bool IsRangeValid => (bool)GetValue(IsRangeValidProperty);

    private static readonly DependencyPropertyKey ValidationErrorPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(ValidationError), typeof(string), typeof(NumericRangeBox), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="ValidationError"/> read-only dependency property.</summary>
    public static readonly DependencyProperty ValidationErrorProperty = ValidationErrorPropertyKey.DependencyProperty;

    /// <summary>Gets the validation message when <see cref="IsRangeValid"/> is <see langword="false"/>, or <see langword="null"/>.</summary>
    public string? ValidationError => (string?)GetValue(ValidationErrorProperty);

    #endregion

    #region Routed events

    /// <summary>Identifies the <see cref="RangeChanged"/> routed event.</summary>
    public static readonly RoutedEvent RangeChangedEvent = EventManager.RegisterRoutedEvent(
        nameof(RangeChanged), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(NumericRangeBox));

    /// <summary>Raised when <see cref="LowerValue"/> or <see cref="UpperValue"/> changes (once per settled range update).</summary>
    public event RoutedEventHandler RangeChanged
    {
        add => AddHandler(RangeChangedEvent, value);
        remove => RemoveHandler(RangeChangedEvent, value);
    }

    #endregion

    /// <inheritdoc />
    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _lowerBox = GetTemplateChild(PartLowerBox) as NumericBox;
        _upperBox = GetTemplateChild(PartUpperBox) as NumericBox;
    }

    #region Public methods

    /// <summary>Swaps <see cref="LowerValue"/> and <see cref="UpperValue"/> unless read-only or disallowed by <see cref="AutoOrder"/>.</summary>
    public void Swap()
    {
        if (IsReadOnly)
        {
            return;
        }

        var lower = LowerValue;
        var upper = UpperValue;
        if (lower == upper)
        {
            return;
        }

        if (AutoOrder && lower is { } l && upper is { } u && l <= u)
        {
            return;
        }

        _suppressUpdate = true;
        try
        {
            SetCurrentValue(LowerValueProperty, upper);
            SetCurrentValue(UpperValueProperty, lower);
        }
        finally
        {
            _suppressUpdate = false;
        }

        SyncChildBoxes();
        ReevaluateValidation();
        RaiseEvent(new RoutedEventArgs(RangeChangedEvent, this));
    }

    /// <summary>Clears both <see cref="LowerValue"/> and <see cref="UpperValue"/> to <see langword="null"/> unless read-only.</summary>
    public void Clear()
    {
        if (IsReadOnly || (LowerValue is null && UpperValue is null))
        {
            return;
        }

        _suppressUpdate = true;
        try
        {
            SetCurrentValue(LowerValueProperty, null);
            SetCurrentValue(UpperValueProperty, null);
        }
        finally
        {
            _suppressUpdate = false;
        }

        SyncChildBoxes();
        ReevaluateValidation();
        RaiseEvent(new RoutedEventArgs(RangeChangedEvent, this));
    }

    #endregion

    private static void OnBoundChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var box = (NumericRangeBox)d;
        if (box._suppressUpdate)
        {
            return;
        }

        box.SynchronizeAndNotify(raiseEvent: true);
    }

    private static void OnRuleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((NumericRangeBox)d).SynchronizeAndNotify(raiseEvent: false);
    }

    private void SynchronizeAndNotify(bool raiseEvent)
    {
        var swapped = false;
        if (AutoOrder && LowerValue is { } lo && UpperValue is { } hi && lo > hi)
        {
            _suppressUpdate = true;
            try
            {
                SetCurrentValue(LowerValueProperty, hi);
                SetCurrentValue(UpperValueProperty, lo);
                swapped = true;
            }
            finally
            {
                _suppressUpdate = false;
            }

            // Refresh child NumericBoxes cleanly even when one of them currently owns keyboard focus.
            SyncChildBoxes();
            Dispatcher.BeginInvoke(DispatcherPriority.DataBind, SyncChildBoxes);
        }

        ReevaluateValidation();

        if (raiseEvent || swapped)
        {
            RaiseEvent(new RoutedEventArgs(RangeChangedEvent, this));
        }
    }

    private void SyncChildBoxes()
    {
        if (_lowerBox is not null)
        {
            _lowerBox.SetCurrentValue(NumericBox.ValueProperty, LowerValue);
            _lowerBox.RefreshDisplayText();
        }

        if (_upperBox is not null)
        {
            _upperBox.SetCurrentValue(NumericBox.ValueProperty, UpperValue);
            _upperBox.RefreshDisplayText();
        }
    }

    private void ReevaluateValidation()
    {
        var lo = LowerValue;
        var hi = UpperValue;

        if ((lo is { } l0 && double.IsNaN(l0)) ||
            (hi is { } h0 && double.IsNaN(h0)) ||
            double.IsNaN(Minimum) ||
            double.IsNaN(Maximum))
        {
            SetValue(IsRangeValidPropertyKey, false);
            SetValue(ValidationErrorPropertyKey, InvalidBoundErrorText);
            return;
        }

        if (Minimum > Maximum)
        {
            SetValue(IsRangeValidPropertyKey, false);
            SetValue(ValidationErrorPropertyKey, InvalidLimitsErrorText);
            return;
        }

        if ((lo is { } lBound && (lBound < Minimum || lBound > Maximum)) ||
            (hi is { } hBound && (hBound < Minimum || hBound > Maximum)))
        {
            SetValue(IsRangeValidPropertyKey, false);
            SetValue(ValidationErrorPropertyKey, OutOfRangeErrorText);
            return;
        }

        if (lo is { } l && hi is { } h)
        {
            if (l > h)
            {
                SetValue(IsRangeValidPropertyKey, false);
                SetValue(ValidationErrorPropertyKey, InvertedRangeErrorText);
                return;
            }

            if (!AllowEqual && l == h)
            {
                SetValue(IsRangeValidPropertyKey, false);
                SetValue(ValidationErrorPropertyKey, EqualRangeErrorText);
                return;
            }
        }

        SetValue(IsRangeValidPropertyKey, true);
        SetValue(ValidationErrorPropertyKey, null);
    }
}
