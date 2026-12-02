using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace WorkbenchUI.Wpf.Controls;

/// <summary>Provides data for the <see cref="AgentChatView.MessageSubmitted"/> routed event.</summary>
public sealed class AgentMessageSubmittedEventArgs : RoutedEventArgs
{
    /// <summary>Initializes a new instance of the <see cref="AgentMessageSubmittedEventArgs"/> class.</summary>
    public AgentMessageSubmittedEventArgs(RoutedEvent routedEvent, object source, string message)
        : base(routedEvent, source)
    {
        Message = message;
    }

    /// <summary>Gets the submitted prompt text.</summary>
    public string Message { get; }
}

/// <summary>
/// Structured AI assistant / agent conversation surface for engineering tools.
/// Renders role-differentiated message cards (<see cref="AgentChatRole.User"/>, <see cref="AgentChatRole.Assistant"/>,
/// <see cref="AgentChatRole.System"/>), collapsible tool call details (<see cref="AgentToolCall"/>), streaming progress,
/// starter suggestion chips, and a multi-line prompt composer (<c>Enter</c> to send, <c>Shift+Enter</c> for newline).
/// </summary>
[TemplatePart(Name = PartScrollViewer, Type = typeof(ScrollViewer))]
[TemplatePart(Name = PartInputTextBox, Type = typeof(TextBox))]
[TemplatePart(Name = PartSendButton, Type = typeof(ButtonBase))]
[TemplatePart(Name = PartCancelButton, Type = typeof(ButtonBase))]
public class AgentChatView : Control
{
    private const string PartScrollViewer = "PART_ScrollViewer";
    private const string PartInputTextBox = "PART_InputTextBox";
    private const string PartSendButton = "PART_SendButton";
    private const string PartCancelButton = "PART_CancelButton";
    private const string PartSuggestionButton = "PART_SuggestionButton";

    private readonly HashSet<AgentChatMessage> _subscribedMessages = new(ReferenceEqualityComparer.Instance);
    private ScrollViewer? _scrollViewer;
    private TextBox? _inputTextBox;
    private ButtonBase? _sendButton;
    private ButtonBase? _cancelButton;
    private ObservableCollection<AgentChatMessage>? _messages;
    private bool _scrollPending;

    static AgentChatView()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(AgentChatView), new FrameworkPropertyMetadata(typeof(AgentChatView)));
    }

    /// <summary>Initializes a new instance of the <see cref="AgentChatView"/> class.</summary>
    public AgentChatView()
    {
        SetCurrentValue(MessagesProperty, new ObservableCollection<AgentChatMessage>());
        AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnTemplateButtonClick));
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() =>
        new FrameworkElementAutomationPeer(this);

    #region Dependency properties

    /// <summary>Identifies the <see cref="Messages"/> dependency property.</summary>
    public static readonly DependencyProperty MessagesProperty = DependencyProperty.Register(
        nameof(Messages), typeof(ObservableCollection<AgentChatMessage>), typeof(AgentChatView),
        new PropertyMetadata(null, OnMessagesPropertyChanged));

    /// <summary>Gets or sets the observable list of conversation messages.</summary>
    public ObservableCollection<AgentChatMessage>? Messages
    {
        get => (ObservableCollection<AgentChatMessage>?)GetValue(MessagesProperty);
        set => SetValue(MessagesProperty, value);
    }

    /// <summary>Identifies the <see cref="InputText"/> dependency property.</summary>
    public static readonly DependencyProperty InputTextProperty = DependencyProperty.Register(
        nameof(InputText), typeof(string), typeof(AgentChatView),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    /// <summary>Gets or sets the composer draft text.</summary>
    public string InputText
    {
        get => (string)GetValue(InputTextProperty);
        set => SetValue(InputTextProperty, value);
    }

    /// <summary>Identifies the <see cref="Placeholder"/> dependency property.</summary>
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
        nameof(Placeholder), typeof(string), typeof(AgentChatView),
        new PropertyMetadata("Ask the assistant... (Enter to send, Shift+Enter for newline)"));

    /// <summary>Gets or sets the placeholder displayed inside the empty prompt composer.</summary>
    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    /// <summary>Identifies the <see cref="IsBusy"/> dependency property.</summary>
    public static readonly DependencyProperty IsBusyProperty = DependencyProperty.Register(
        nameof(IsBusy), typeof(bool), typeof(AgentChatView), new PropertyMetadata(false));

    /// <summary>Gets or sets whether an agent response is currently in progress (switches Send to Cancel and shows <see cref="BusyText"/>).</summary>
    public bool IsBusy
    {
        get => (bool)GetValue(IsBusyProperty);
        set => SetValue(IsBusyProperty, value);
    }

    /// <summary>Identifies the <see cref="BusyText"/> dependency property.</summary>
    public static readonly DependencyProperty BusyTextProperty = DependencyProperty.Register(
        nameof(BusyText), typeof(string), typeof(AgentChatView), new PropertyMetadata("Thinking..."));

    /// <summary>Gets or sets the status indicator text displayed while <see cref="IsBusy"/> is <see langword="true"/>.</summary>
    public string BusyText
    {
        get => (string)GetValue(BusyTextProperty);
        set => SetValue(BusyTextProperty, value);
    }

    /// <summary>Identifies the <see cref="AutoAppendUserMessage"/> dependency property.</summary>
    public static readonly DependencyProperty AutoAppendUserMessageProperty = DependencyProperty.Register(
        nameof(AutoAppendUserMessage), typeof(bool), typeof(AgentChatView), new PropertyMetadata(false));

    /// <summary>Gets or sets whether <see cref="Send"/> appends a <see cref="AgentChatRole.User"/> message automatically before raising <see cref="MessageSubmitted"/>.</summary>
    public bool AutoAppendUserMessage
    {
        get => (bool)GetValue(AutoAppendUserMessageProperty);
        set => SetValue(AutoAppendUserMessageProperty, value);
    }

    /// <summary>Identifies the <see cref="Suggestions"/> dependency property.</summary>
    public static readonly DependencyProperty SuggestionsProperty = DependencyProperty.Register(
        nameof(Suggestions), typeof(IEnumerable<string>), typeof(AgentChatView), new PropertyMetadata(null));

    /// <summary>Gets or sets clickable starter prompt chips displayed in the empty state.</summary>
    public IEnumerable<string>? Suggestions
    {
        get => (IEnumerable<string>?)GetValue(SuggestionsProperty);
        set => SetValue(SuggestionsProperty, value);
    }

    /// <summary>Identifies the <see cref="EmptyStateTitle"/> dependency property.</summary>
    public static readonly DependencyProperty EmptyStateTitleProperty = DependencyProperty.Register(
        nameof(EmptyStateTitle), typeof(string), typeof(AgentChatView), new PropertyMetadata("Engineering Assistant"));

    /// <summary>Gets or sets the heading shown when <see cref="Messages"/> is empty.</summary>
    public string EmptyStateTitle
    {
        get => (string)GetValue(EmptyStateTitleProperty);
        set => SetValue(EmptyStateTitleProperty, value);
    }

    /// <summary>Identifies the <see cref="EmptyStateDescription"/> dependency property.</summary>
    public static readonly DependencyProperty EmptyStateDescriptionProperty = DependencyProperty.Register(
        nameof(EmptyStateDescription), typeof(string), typeof(AgentChatView),
        new PropertyMetadata("Inspect solver diagnostics, script boundary conditions, or summarize results."));

    /// <summary>Gets or sets the subtitle shown when <see cref="Messages"/> is empty.</summary>
    public string EmptyStateDescription
    {
        get => (string)GetValue(EmptyStateDescriptionProperty);
        set => SetValue(EmptyStateDescriptionProperty, value);
    }

    /// <summary>Identifies the <see cref="AutoScroll"/> dependency property.</summary>
    public static readonly DependencyProperty AutoScrollProperty = DependencyProperty.Register(
        nameof(AutoScroll), typeof(bool), typeof(AgentChatView), new PropertyMetadata(true));

    /// <summary>Gets or sets whether the transcript scrolls to the newest message automatically.</summary>
    public bool AutoScroll
    {
        get => (bool)GetValue(AutoScrollProperty);
        set => SetValue(AutoScrollProperty, value);
    }

    /// <summary>Identifies the <see cref="SendCommand"/> dependency property.</summary>
    public static readonly DependencyProperty SendCommandProperty = DependencyProperty.Register(
        nameof(SendCommand), typeof(ICommand), typeof(AgentChatView), new PropertyMetadata(null));

    /// <summary>Gets or sets an optional <see cref="ICommand"/> executed with the submitted message text.</summary>
    public ICommand? SendCommand
    {
        get => (ICommand?)GetValue(SendCommandProperty);
        set => SetValue(SendCommandProperty, value);
    }

    /// <summary>Identifies the <see cref="CancelCommand"/> dependency property.</summary>
    public static readonly DependencyProperty CancelCommandProperty = DependencyProperty.Register(
        nameof(CancelCommand), typeof(ICommand), typeof(AgentChatView), new PropertyMetadata(null));

    /// <summary>Gets or sets an optional <see cref="ICommand"/> executed when cancellation is requested.</summary>
    public ICommand? CancelCommand
    {
        get => (ICommand?)GetValue(CancelCommandProperty);
        set => SetValue(CancelCommandProperty, value);
    }

    private static readonly DependencyPropertyKey HasMessagesPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(HasMessages), typeof(bool), typeof(AgentChatView), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="HasMessages"/> read-only dependency property.</summary>
    public static readonly DependencyProperty HasMessagesProperty = HasMessagesPropertyKey.DependencyProperty;

    /// <summary>Gets whether <see cref="Messages"/> contains at least one item.</summary>
    public bool HasMessages => (bool)GetValue(HasMessagesProperty);

    #endregion

    #region Routed events

    /// <summary>Identifies the <see cref="MessageSubmitted"/> routed event.</summary>
    public static readonly RoutedEvent MessageSubmittedEvent = EventManager.RegisterRoutedEvent(
        nameof(MessageSubmitted), RoutingStrategy.Bubble, typeof(EventHandler<AgentMessageSubmittedEventArgs>), typeof(AgentChatView));

    /// <summary>Raised when a non-empty prompt is submitted.</summary>
    public event EventHandler<AgentMessageSubmittedEventArgs> MessageSubmitted
    {
        add => AddHandler(MessageSubmittedEvent, value);
        remove => RemoveHandler(MessageSubmittedEvent, value);
    }

    /// <summary>Identifies the <see cref="CancelRequested"/> routed event.</summary>
    public static readonly RoutedEvent CancelRequestedEvent = EventManager.RegisterRoutedEvent(
        nameof(CancelRequested), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(AgentChatView));

    /// <summary>Raised when the user requests cancellation of an active response.</summary>
    public event RoutedEventHandler CancelRequested
    {
        add => AddHandler(CancelRequestedEvent, value);
        remove => RemoveHandler(CancelRequestedEvent, value);
    }

    #endregion

    /// <inheritdoc />
    public override void OnApplyTemplate()
    {
        if (_inputTextBox is not null)
        {
            _inputTextBox.PreviewKeyDown -= OnInputPreviewKeyDown;
        }

        if (_sendButton is not null)
        {
            _sendButton.Click -= OnSendButtonClick;
        }

        if (_cancelButton is not null)
        {
            _cancelButton.Click -= OnCancelButtonClick;
        }

        base.OnApplyTemplate();

        _scrollViewer = GetTemplateChild(PartScrollViewer) as ScrollViewer;
        _inputTextBox = GetTemplateChild(PartInputTextBox) as TextBox;
        _sendButton = GetTemplateChild(PartSendButton) as ButtonBase;
        _cancelButton = GetTemplateChild(PartCancelButton) as ButtonBase;

        if (_inputTextBox is not null)
        {
            _inputTextBox.PreviewKeyDown += OnInputPreviewKeyDown;
        }

        if (_sendButton is not null)
        {
            _sendButton.Click += OnSendButtonClick;
        }

        if (_cancelButton is not null)
        {
            _cancelButton.Click += OnCancelButtonClick;
        }
    }

    #region Public methods

    /// <summary>Submits the trimmed <see cref="InputText"/> unless busy or empty.</summary>
    public bool Send()
    {
        if (IsBusy || string.IsNullOrWhiteSpace(InputText))
        {
            return false;
        }

        var message = InputText.Trim();
        SetCurrentValue(InputTextProperty, string.Empty);

        if (AutoAppendUserMessage)
        {
            EnsureMessages().Add(new AgentChatMessage(AgentChatRole.User, message));
        }

        RaiseEvent(new AgentMessageSubmittedEventArgs(MessageSubmittedEvent, this, message));
        if (SendCommand?.CanExecute(message) == true)
        {
            SendCommand.Execute(message);
        }

        if (AutoScroll)
        {
            RequestDeferredScroll();
        }

        return true;
    }

    /// <summary>Raises <see cref="CancelRequested"/> and invokes <see cref="CancelCommand"/> if set.</summary>
    public void RequestCancel()
    {
        RaiseEvent(new RoutedEventArgs(CancelRequestedEvent, this));
        if (CancelCommand?.CanExecute(null) == true)
        {
            CancelCommand.Execute(null);
        }
    }

    /// <summary>Scrolls the message transcript viewport to the end.</summary>
    public void ScrollToBottom()
    {
        _scrollViewer?.ScrollToEnd();
    }

    #endregion

    private ObservableCollection<AgentChatMessage> EnsureMessages()
    {
        if (_messages is null)
        {
            SetCurrentValue(MessagesProperty, new ObservableCollection<AgentChatMessage>());
        }

        return _messages!;
    }

    private static void OnMessagesPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var view = (AgentChatView)d;
        if (e.OldValue is ObservableCollection<AgentChatMessage> oldCol)
        {
            CollectionChangedEventManager.RemoveHandler(oldCol, view.OnMessagesCollectionChanged);
        }

        view.DetachAllMessageHandlers();

        view._messages = e.NewValue as ObservableCollection<AgentChatMessage>;
        if (view._messages is not null)
        {
            CollectionChangedEventManager.AddHandler(view._messages, view.OnMessagesCollectionChanged);
            foreach (var message in view._messages)
            {
                view.AttachMessageHandler(message);
            }
        }

        view.SetValue(HasMessagesPropertyKey, (view._messages?.Count ?? 0) > 0);
        if (view.AutoScroll && view._messages is { Count: > 0 })
        {
            view.RequestDeferredScroll();
        }
    }

    private void OnMessagesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            DetachAllMessageHandlers();
            if (_messages is not null)
            {
                foreach (var message in _messages)
                {
                    AttachMessageHandler(message);
                }
            }
        }
        else
        {
            if (e.OldItems is not null)
            {
                foreach (var item in e.OldItems.OfType<AgentChatMessage>())
                {
                    DetachMessageHandler(item);
                }
            }

            if (e.NewItems is not null)
            {
                foreach (var item in e.NewItems.OfType<AgentChatMessage>())
                {
                    AttachMessageHandler(item);
                }
            }
        }

        SetValue(HasMessagesPropertyKey, (_messages?.Count ?? 0) > 0);

        if (AutoScroll)
        {
            RequestDeferredScroll();
        }
    }

    private void AttachMessageHandler(AgentChatMessage? message)
    {
        if (message is null)
        {
            return;
        }

        if (_subscribedMessages.Add(message))
        {
            PropertyChangedEventManager.AddHandler(message, OnMessagePropertyChanged, string.Empty);
        }
    }

    private void DetachMessageHandler(AgentChatMessage? message)
    {
        if (message is null)
        {
            return;
        }

        if (_subscribedMessages.Remove(message))
        {
            PropertyChangedEventManager.RemoveHandler(message, OnMessagePropertyChanged, string.Empty);
        }
    }

    private void DetachAllMessageHandlers()
    {
        foreach (var message in _subscribedMessages)
        {
            PropertyChangedEventManager.RemoveHandler(message, OnMessagePropertyChanged, string.Empty);
        }

        _subscribedMessages.Clear();
    }

    private void OnMessagePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (AutoScroll && e.PropertyName is nameof(AgentChatMessage.Content) or nameof(AgentChatMessage.HasToolCalls))
        {
            RequestDeferredScroll();
        }
    }

    private void RequestDeferredScroll()
    {
        if (_scrollPending)
        {
            return;
        }

        _scrollPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, PerformDeferredScroll);
    }

    private void PerformDeferredScroll()
    {
        _scrollPending = false;
        if (AutoScroll)
        {
            ScrollToBottom();
        }
    }

    private void OnSendButtonClick(object sender, RoutedEventArgs e) => Send();

    private void OnCancelButtonClick(object sender, RoutedEventArgs e) => RequestCancel();

    private void OnTemplateButtonClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement { Name: PartSuggestionButton, Tag: string suggestion })
        {
            SetCurrentValue(InputTextProperty, suggestion);
            Send();
            e.Handled = true;
        }
    }

    private void OnInputPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
        {
            if (_inputTextBox is not null)
            {
                var start = _inputTextBox.SelectionStart;
                _inputTextBox.SelectedText = Environment.NewLine;
                _inputTextBox.Select(start + Environment.NewLine.Length, 0);
                e.Handled = true;
            }

            return;
        }

        Send();
        e.Handled = true;
    }
}
