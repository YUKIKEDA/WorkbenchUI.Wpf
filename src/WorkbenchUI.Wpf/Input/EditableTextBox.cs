using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace WorkbenchUI.Wpf.Controls;

/// <summary>
/// Read-only display text control with an explicit edit toggle (<see cref="IsEditing"/>).
/// In view mode (<c>IsEditing = false</c>), displays read-only text alongside an edit button (or double-click).
/// Switching to edit mode reveals an inline <see cref="TextBox"/> with Commit (Enter) and Cancel (Esc) actions.
/// </summary>
[TemplatePart(Name = PartTextBox, Type = typeof(TextBox))]
[TemplatePart(Name = PartEditButton, Type = typeof(ButtonBase))]
[TemplatePart(Name = PartCommitButton, Type = typeof(ButtonBase))]
[TemplatePart(Name = PartCancelButton, Type = typeof(ButtonBase))]
[TemplatePart(Name = PartDisplayArea, Type = typeof(FrameworkElement))]
public class EditableTextBox : Control
{
    private const string PartTextBox = "PART_TextBox";
    private const string PartEditButton = "PART_EditButton";
    private const string PartCommitButton = "PART_CommitButton";
    private const string PartCancelButton = "PART_CancelButton";
    private const string PartDisplayArea = "PART_DisplayArea";

    private TextBox? _textBox;
    private ButtonBase? _editButton;
    private ButtonBase? _commitButton;
    private ButtonBase? _cancelButton;
    private FrameworkElement? _displayArea;
    private string? _originalText;

    static EditableTextBox()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(EditableTextBox), new FrameworkPropertyMetadata(typeof(EditableTextBox)));
    }

    /// <summary>Initializes a new instance of the <see cref="EditableTextBox"/> class.</summary>
    public EditableTextBox()
    {
        IsEnabledChanged += OnIsEnabledChanged;
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() =>
        new FrameworkElementAutomationPeer(this);

    #region Dependency properties

    /// <summary>Identifies the <see cref="Text"/> dependency property.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(EditableTextBox),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Gets or sets the text value.</summary>
    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>Identifies the <see cref="IsEditing"/> dependency property.</summary>
    public static readonly DependencyProperty IsEditingProperty = DependencyProperty.Register(
        nameof(IsEditing), typeof(bool), typeof(EditableTextBox),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnIsEditingChanged, CoerceIsEditing));

    /// <summary>Gets or sets whether the control is currently in inline edit mode.</summary>
    public bool IsEditing
    {
        get => (bool)GetValue(IsEditingProperty);
        set => SetValue(IsEditingProperty, value);
    }

    /// <summary>Identifies the <see cref="Placeholder"/> dependency property.</summary>
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
        nameof(Placeholder), typeof(string), typeof(EditableTextBox), new PropertyMetadata(null));

    /// <summary>Gets or sets placeholder text shown when <see cref="Text"/> is empty in view mode.</summary>
    public string? Placeholder
    {
        get => (string?)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    /// <summary>Identifies the <see cref="IsReadOnly"/> dependency property.</summary>
    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(
        nameof(IsReadOnly), typeof(bool), typeof(EditableTextBox), new PropertyMetadata(false, OnIsReadOnlyChanged));

    /// <summary>Gets or sets whether editing is disallowed.</summary>
    public bool IsReadOnly
    {
        get => (bool)GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowDoubleClickToEdit"/> dependency property.</summary>
    public static readonly DependencyProperty AllowDoubleClickToEditProperty = DependencyProperty.Register(
        nameof(AllowDoubleClickToEdit), typeof(bool), typeof(EditableTextBox), new PropertyMetadata(true));

    /// <summary>Gets or sets whether double-clicking the display text enters edit mode.</summary>
    public bool AllowDoubleClickToEdit
    {
        get => (bool)GetValue(AllowDoubleClickToEditProperty);
        set => SetValue(AllowDoubleClickToEditProperty, value);
    }

    /// <summary>Identifies the <see cref="CommitOnLostFocus"/> dependency property.</summary>
    public static readonly DependencyProperty CommitOnLostFocusProperty = DependencyProperty.Register(
        nameof(CommitOnLostFocus), typeof(bool), typeof(EditableTextBox), new PropertyMetadata(false));

    /// <summary>Gets or sets whether losing focus while editing commits the changes automatically.</summary>
    public bool CommitOnLostFocus
    {
        get => (bool)GetValue(CommitOnLostFocusProperty);
        set => SetValue(CommitOnLostFocusProperty, value);
    }

    /// <summary>Identifies the <see cref="EditButtonToolTip"/> dependency property.</summary>
    public static readonly DependencyProperty EditButtonToolTipProperty = DependencyProperty.Register(
        nameof(EditButtonToolTip), typeof(string), typeof(EditableTextBox), new PropertyMetadata("Edit"));

    /// <summary>Gets or sets the tooltip shown on the edit button.</summary>
    public string EditButtonToolTip
    {
        get => (string)GetValue(EditButtonToolTipProperty);
        set => SetValue(EditButtonToolTipProperty, value);
    }

    /// <summary>Identifies the <see cref="CommitButtonToolTip"/> dependency property.</summary>
    public static readonly DependencyProperty CommitButtonToolTipProperty = DependencyProperty.Register(
        nameof(CommitButtonToolTip), typeof(string), typeof(EditableTextBox), new PropertyMetadata("Commit (Enter)"));

    /// <summary>Gets or sets the tooltip shown on the commit button.</summary>
    public string CommitButtonToolTip
    {
        get => (string)GetValue(CommitButtonToolTipProperty);
        set => SetValue(CommitButtonToolTipProperty, value);
    }

    /// <summary>Identifies the <see cref="CancelButtonToolTip"/> dependency property.</summary>
    public static readonly DependencyProperty CancelButtonToolTipProperty = DependencyProperty.Register(
        nameof(CancelButtonToolTip), typeof(string), typeof(EditableTextBox), new PropertyMetadata("Cancel (Esc)"));

    /// <summary>Gets or sets the tooltip shown on the cancel button.</summary>
    public string CancelButtonToolTip
    {
        get => (string)GetValue(CancelButtonToolTipProperty);
        set => SetValue(CancelButtonToolTipProperty, value);
    }

    #endregion

    #region Routed events

    /// <summary>Identifies the <see cref="TextCommitted"/> routed event.</summary>
    public static readonly RoutedEvent TextCommittedEvent = EventManager.RegisterRoutedEvent(
        nameof(TextCommitted), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(EditableTextBox));

    /// <summary>Raised when edits are committed via <see cref="CommitEdit"/>, Enter, or the commit button.</summary>
    public event RoutedEventHandler TextCommitted
    {
        add => AddHandler(TextCommittedEvent, value);
        remove => RemoveHandler(TextCommittedEvent, value);
    }

    /// <summary>Identifies the <see cref="EditCancelled"/> routed event.</summary>
    public static readonly RoutedEvent EditCancelledEvent = EventManager.RegisterRoutedEvent(
        nameof(EditCancelled), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(EditableTextBox));

    /// <summary>Raised when editing is cancelled via <see cref="CancelEdit"/>, Esc, or the cancel button.</summary>
    public event RoutedEventHandler EditCancelled
    {
        add => AddHandler(EditCancelledEvent, value);
        remove => RemoveHandler(EditCancelledEvent, value);
    }

    #endregion

    /// <inheritdoc />
    public override void OnApplyTemplate()
    {
        if (_textBox is not null)
        {
            _textBox.PreviewKeyDown -= OnTextBoxPreviewKeyDown;
        }

        if (_editButton is not null)
        {
            _editButton.Click -= OnEditButtonClick;
        }

        if (_commitButton is not null)
        {
            _commitButton.Click -= OnCommitButtonClick;
        }

        if (_cancelButton is not null)
        {
            _cancelButton.Click -= OnCancelButtonClick;
        }

        if (_displayArea is not null)
        {
            _displayArea.MouseLeftButtonDown -= OnDisplayMouseLeftButtonDown;
        }

        base.OnApplyTemplate();

        _textBox = GetTemplateChild(PartTextBox) as TextBox;
        _editButton = GetTemplateChild(PartEditButton) as ButtonBase;
        _commitButton = GetTemplateChild(PartCommitButton) as ButtonBase;
        _cancelButton = GetTemplateChild(PartCancelButton) as ButtonBase;
        _displayArea = GetTemplateChild(PartDisplayArea) as FrameworkElement;

        if (_textBox is not null)
        {
            _textBox.PreviewKeyDown += OnTextBoxPreviewKeyDown;
        }

        if (_editButton is not null)
        {
            _editButton.Click += OnEditButtonClick;
        }

        if (_commitButton is not null)
        {
            _commitButton.Click += OnCommitButtonClick;
        }

        if (_cancelButton is not null)
        {
            _cancelButton.Click += OnCancelButtonClick;
        }

        if (_displayArea is not null)
        {
            _displayArea.MouseLeftButtonDown += OnDisplayMouseLeftButtonDown;
        }

        if (IsEditing)
        {
            SyncTextBoxForEdit(focusTextBox: true);
        }
    }

    #region Public methods

    /// <summary>Enters edit mode unless <see cref="IsReadOnly"/> is <see langword="true"/> or the control is disabled.</summary>
    public void BeginEdit()
    {
        if (IsReadOnly || !IsEnabled || IsEditing)
        {
            return;
        }

        SetCurrentValue(IsEditingProperty, true);
    }

    /// <summary>Commits the current text and exits edit mode.</summary>
    public void CommitEdit()
    {
        if (!IsEditing)
        {
            return;
        }

        if (_textBox is not null)
        {
            SetCurrentValue(TextProperty, _textBox.Text);
        }

        _originalText = Text;
        SetCurrentValue(IsEditingProperty, false);
        RaiseEvent(new RoutedEventArgs(TextCommittedEvent, this));
    }

    /// <summary>Discards unsaved edits, restores the original text (including <see langword="null"/>), and exits edit mode.</summary>
    public void CancelEdit()
    {
        if (!IsEditing)
        {
            return;
        }

        if (!Equals(Text, _originalText))
        {
            SetCurrentValue(TextProperty, _originalText);
        }

        if (_textBox is not null)
        {
            _textBox.Text = _originalText ?? string.Empty;
        }

        SetCurrentValue(IsEditingProperty, false);
        RaiseEvent(new RoutedEventArgs(EditCancelledEvent, this));
    }

    #endregion

    private static object CoerceIsEditing(DependencyObject d, object baseValue)
    {
        var box = (EditableTextBox)d;
        return box.IsReadOnly || !box.IsEnabled ? false : baseValue;
    }

    private static void OnIsReadOnlyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var box = (EditableTextBox)d;
        if ((bool)e.NewValue && box.IsEditing)
        {
            box.CancelEdit();
        }
    }

    private void OnIsEnabledChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!(bool)e.NewValue && IsEditing)
        {
            CancelEdit();
        }
    }

    private static void OnIsEditingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var box = (EditableTextBox)d;
        if ((bool)e.NewValue)
        {
            box.SyncTextBoxForEdit(focusTextBox: true);
        }
    }

    private void SyncTextBoxForEdit(bool focusTextBox)
    {
        _originalText = Text;
        if (_textBox is null)
        {
            return;
        }

        _textBox.Text = _originalText ?? string.Empty;
        if (!focusTextBox)
        {
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            if (IsEditing && _textBox is not null)
            {
                _textBox.Focus();
                _textBox.SelectAll();
            }
        });
    }

    private void OnEditButtonClick(object sender, RoutedEventArgs e) => BeginEdit();

    private void OnCommitButtonClick(object sender, RoutedEventArgs e) => CommitEdit();

    private void OnCancelButtonClick(object sender, RoutedEventArgs e) => CancelEdit();

    private void OnDisplayMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (AllowDoubleClickToEdit && !IsReadOnly && IsEnabled && e.ClickCount == 2)
        {
            BeginEdit();
            e.Handled = true;
        }
    }

    private void OnTextBoxPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitEdit();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CancelEdit();
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        TryCommitOnExternalFocusLoss(e.NewFocus as DependencyObject);
    }

    /// <inheritdoc />
    protected override void OnIsKeyboardFocusWithinChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnIsKeyboardFocusWithinChanged(e);
        if (e.NewValue is false)
        {
            TryCommitOnExternalFocusLoss(Keyboard.FocusedElement as DependencyObject);
        }
    }

    private void TryCommitOnExternalFocusLoss(DependencyObject? newFocus)
    {
        if (!CommitOnLostFocus || !IsEditing)
        {
            return;
        }

        if (_textBox?.ContextMenu is { IsOpen: true })
        {
            return;
        }

        // Ignore focus moving into internal template buttons or an open context menu.
        if (newFocus is not null &&
            (IsDescendantOf(newFocus, this) || IsInsideContextMenu(newFocus)))
        {
            return;
        }

        CommitEdit();
    }

    private static bool IsInsideContextMenu(DependencyObject element)
    {
        for (var current = element; current is not null; current = GetParent(current))
        {
            if (current is System.Windows.Controls.ContextMenu)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsDescendantOf(DependencyObject element, DependencyObject ancestor)
    {
        for (var current = element; current is not null; current = GetParent(current))
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }
        }

        return false;
    }

    private static DependencyObject? GetParent(DependencyObject current) =>
        current is Visual or Visual3D
            ? VisualTreeHelper.GetParent(current) ?? LogicalTreeHelper.GetParent(current)
            : LogicalTreeHelper.GetParent(current);
}
