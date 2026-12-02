using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace WorkbenchUI.Wpf.Controls;

/// <summary>Provides data for the <see cref="CommandConsole.CommandSubmitted"/> routed event.</summary>
public sealed class CommandSubmittedEventArgs : RoutedEventArgs
{
    /// <summary>Initializes a new instance of the <see cref="CommandSubmittedEventArgs"/> class.</summary>
    public CommandSubmittedEventArgs(RoutedEvent routedEvent, object source, string command)
        : base(routedEvent, source)
    {
        Command = command;
    }

    /// <summary>Gets the submitted command line text.</summary>
    public string Command { get; }
}

/// <summary>
/// Interactive REPL / command console control for CAD/CAE workflows.
/// Provides scrollable color-coded output entries, persistent Up/Down command history with draft preservation,
/// Tab autocomplete cycling, and <c>Ctrl+L</c> clearing.
/// </summary>
[TemplatePart(Name = PartOutputList, Type = typeof(ListBox))]
[TemplatePart(Name = PartInputTextBox, Type = typeof(TextBox))]
[TemplatePart(Name = PartSubmitButton, Type = typeof(ButtonBase))]
public class CommandConsole : Control
{
    private const string PartOutputList = "PART_OutputList";
    private const string PartInputTextBox = "PART_InputTextBox";
    private const string PartSubmitButton = "PART_SubmitButton";

    private readonly List<string> _history = [];
    private ListBox? _outputList;
    private TextBox? _inputTextBox;
    private ButtonBase? _submitButton;
    private ObservableCollection<CommandConsoleEntry>? _entries;
    private int _historyIndex = -1;
    private string _historyDraft = string.Empty;
    private List<string>? _autoCompleteMatches;
    private int _autoCompleteIndex = -1;
    private bool _applyingInternalInput;
    private bool _scrollPending;

    static CommandConsole()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(CommandConsole), new FrameworkPropertyMetadata(typeof(CommandConsole)));
    }

    /// <summary>Initializes a new instance of the <see cref="CommandConsole"/> class.</summary>
    public CommandConsole()
    {
        SetCurrentValue(EntriesProperty, new ObservableCollection<CommandConsoleEntry>());
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer() =>
        new FrameworkElementAutomationPeer(this);

    /// <summary>Gets the recorded command history list in chronological submission order.</summary>
    public IReadOnlyList<string> CommandHistory => _history;

    #region Dependency properties

    /// <summary>Identifies the <see cref="Entries"/> dependency property.</summary>
    public static readonly DependencyProperty EntriesProperty = DependencyProperty.Register(
        nameof(Entries), typeof(ObservableCollection<CommandConsoleEntry>), typeof(CommandConsole),
        new PropertyMetadata(null, OnEntriesPropertyChanged));

    /// <summary>Gets or sets the collection of console entries displayed in the output log.</summary>
    public ObservableCollection<CommandConsoleEntry>? Entries
    {
        get => (ObservableCollection<CommandConsoleEntry>?)GetValue(EntriesProperty);
        set => SetValue(EntriesProperty, value);
    }

    /// <summary>Identifies the <see cref="Prompt"/> dependency property.</summary>
    public static readonly DependencyProperty PromptProperty = DependencyProperty.Register(
        nameof(Prompt), typeof(string), typeof(CommandConsole), new PropertyMetadata("> "));

    /// <summary>Gets or sets the command prompt string displayed at the input line and command echo.</summary>
    public string Prompt
    {
        get => (string)GetValue(PromptProperty);
        set => SetValue(PromptProperty, value);
    }

    /// <summary>Identifies the <see cref="InputText"/> dependency property.</summary>
    public static readonly DependencyProperty InputTextProperty = DependencyProperty.Register(
        nameof(InputText), typeof(string), typeof(CommandConsole),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnInputTextChanged));

    /// <summary>Gets or sets the current command input line text.</summary>
    public string InputText
    {
        get => (string)GetValue(InputTextProperty);
        set => SetValue(InputTextProperty, value);
    }

    /// <summary>Identifies the <see cref="Placeholder"/> dependency property.</summary>
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
        nameof(Placeholder), typeof(string), typeof(CommandConsole),
        new PropertyMetadata("Enter command... (Up/Down history, Tab autocomplete)"));

    /// <summary>Gets or sets the watermark shown when <see cref="InputText"/> is empty.</summary>
    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    /// <summary>Identifies the <see cref="ShowTimestamps"/> dependency property.</summary>
    public static readonly DependencyProperty ShowTimestampsProperty = DependencyProperty.Register(
        nameof(ShowTimestamps), typeof(bool), typeof(CommandConsole), new PropertyMetadata(false));

    /// <summary>Gets or sets whether timestamps are displayed beside each entry.</summary>
    public bool ShowTimestamps
    {
        get => (bool)GetValue(ShowTimestampsProperty);
        set => SetValue(ShowTimestampsProperty, value);
    }

    /// <summary>Identifies the <see cref="AutoScroll"/> dependency property.</summary>
    public static readonly DependencyProperty AutoScrollProperty = DependencyProperty.Register(
        nameof(AutoScroll), typeof(bool), typeof(CommandConsole), new PropertyMetadata(true));

    /// <summary>Gets or sets whether adding new entries automatically scrolls to the latest entry.</summary>
    public bool AutoScroll
    {
        get => (bool)GetValue(AutoScrollProperty);
        set => SetValue(AutoScrollProperty, value);
    }

    /// <summary>Identifies the <see cref="EchoCommands"/> dependency property.</summary>
    public static readonly DependencyProperty EchoCommandsProperty = DependencyProperty.Register(
        nameof(EchoCommands), typeof(bool), typeof(CommandConsole), new PropertyMetadata(true));

    /// <summary>Gets or sets whether submitted commands are automatically echoed to <see cref="Entries"/>.</summary>
    public bool EchoCommands
    {
        get => (bool)GetValue(EchoCommandsProperty);
        set => SetValue(EchoCommandsProperty, value);
    }

    /// <summary>Identifies the <see cref="MaxEntries"/> dependency property.</summary>
    public static readonly DependencyProperty MaxEntriesProperty = DependencyProperty.Register(
        nameof(MaxEntries), typeof(int), typeof(CommandConsole), new PropertyMetadata(2000, OnMaxEntriesChanged));

    /// <summary>Gets or sets the maximum number of retained entries (0 disables trimming).</summary>
    public int MaxEntries
    {
        get => (int)GetValue(MaxEntriesProperty);
        set => SetValue(MaxEntriesProperty, value);
    }

    /// <summary>Identifies the <see cref="MaxHistory"/> dependency property.</summary>
    public static readonly DependencyProperty MaxHistoryProperty = DependencyProperty.Register(
        nameof(MaxHistory), typeof(int), typeof(CommandConsole), new PropertyMetadata(200, OnMaxHistoryChanged));

    /// <summary>Gets or sets the maximum number of retained command history items (0 disables trimming).</summary>
    public int MaxHistory
    {
        get => (int)GetValue(MaxHistoryProperty);
        set => SetValue(MaxHistoryProperty, value);
    }

    /// <summary>Identifies the <see cref="ExecuteCommand"/> dependency property.</summary>
    public static readonly DependencyProperty ExecuteCommandProperty = DependencyProperty.Register(
        nameof(ExecuteCommand), typeof(ICommand), typeof(CommandConsole), new PropertyMetadata(null));

    /// <summary>Gets or sets an optional <see cref="ICommand"/> invoked with the command string upon submission.</summary>
    public ICommand? ExecuteCommand
    {
        get => (ICommand?)GetValue(ExecuteCommandProperty);
        set => SetValue(ExecuteCommandProperty, value);
    }

    /// <summary>Identifies the <see cref="AutoCompleteProvider"/> dependency property.</summary>
    public static readonly DependencyProperty AutoCompleteProviderProperty = DependencyProperty.Register(
        nameof(AutoCompleteProvider), typeof(Func<string, IEnumerable<string>>), typeof(CommandConsole), new PropertyMetadata(null));

    /// <summary>Gets or sets an optional callback returning completion candidates for the current input prefix.</summary>
    public Func<string, IEnumerable<string>>? AutoCompleteProvider
    {
        get => (Func<string, IEnumerable<string>>?)GetValue(AutoCompleteProviderProperty);
        set => SetValue(AutoCompleteProviderProperty, value);
    }

    /// <summary>Identifies the <see cref="Suggestions"/> dependency property.</summary>
    public static readonly DependencyProperty SuggestionsProperty = DependencyProperty.Register(
        nameof(Suggestions), typeof(IEnumerable<string>), typeof(CommandConsole), new PropertyMetadata(null));

    /// <summary>Gets or sets static command names used for prefix autocomplete when <see cref="AutoCompleteProvider"/> is null.</summary>
    public IEnumerable<string>? Suggestions
    {
        get => (IEnumerable<string>?)GetValue(SuggestionsProperty);
        set => SetValue(SuggestionsProperty, value);
    }

    #endregion

    #region Routed events

    /// <summary>Identifies the <see cref="CommandSubmitted"/> routed event.</summary>
    public static readonly RoutedEvent CommandSubmittedEvent = EventManager.RegisterRoutedEvent(
        nameof(CommandSubmitted), RoutingStrategy.Bubble, typeof(EventHandler<CommandSubmittedEventArgs>), typeof(CommandConsole));

    /// <summary>Raised when a non-empty command line is submitted via Enter or the submit button.</summary>
    public event EventHandler<CommandSubmittedEventArgs> CommandSubmitted
    {
        add => AddHandler(CommandSubmittedEvent, value);
        remove => RemoveHandler(CommandSubmittedEvent, value);
    }

    #endregion

    /// <inheritdoc />
    public override void OnApplyTemplate()
    {
        if (_inputTextBox is not null)
        {
            _inputTextBox.PreviewKeyDown -= OnInputPreviewKeyDown;
        }

        if (_submitButton is not null)
        {
            _submitButton.Click -= OnSubmitButtonClick;
        }

        base.OnApplyTemplate();

        _outputList = GetTemplateChild(PartOutputList) as ListBox;
        _inputTextBox = GetTemplateChild(PartInputTextBox) as TextBox;
        _submitButton = GetTemplateChild(PartSubmitButton) as ButtonBase;

        if (_inputTextBox is not null)
        {
            _inputTextBox.PreviewKeyDown += OnInputPreviewKeyDown;
        }

        if (_submitButton is not null)
        {
            _submitButton.Click += OnSubmitButtonClick;
        }
    }

    #region Public methods

    /// <summary>Submits the current <see cref="InputText"/>, appends history/echo, clears the input box, and notifies listeners.</summary>
    public bool Submit()
    {
        var raw = InputText;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var command = raw.Trim();
        ResetAutoComplete();
        _historyIndex = -1;
        _historyDraft = string.Empty;

        if (_history.Count == 0 || !string.Equals(_history[^1], command, StringComparison.Ordinal))
        {
            _history.Add(command);
            TrimHistory();
        }

        if (EchoCommands)
        {
            AppendEntry(CommandConsoleEntryKind.Command, $"{Prompt}{command}");
        }

        SetInputInternal(string.Empty);

        RaiseEvent(new CommandSubmittedEventArgs(CommandSubmittedEvent, this, command));
        if (ExecuteCommand?.CanExecute(command) == true)
        {
            ExecuteCommand.Execute(command);
        }

        return true;
    }

    /// <summary>Appends a <see cref="CommandConsoleEntryKind.Output"/> line.</summary>
    public void AppendOutput(string text) => AppendEntry(CommandConsoleEntryKind.Output, text);

    /// <summary>Appends a <see cref="CommandConsoleEntryKind.Info"/> line.</summary>
    public void AppendInfo(string text) => AppendEntry(CommandConsoleEntryKind.Info, text);

    /// <summary>Appends a <see cref="CommandConsoleEntryKind.Warning"/> line.</summary>
    public void AppendWarning(string text) => AppendEntry(CommandConsoleEntryKind.Warning, text);

    /// <summary>Appends a <see cref="CommandConsoleEntryKind.Error"/> line.</summary>
    public void AppendError(string text) => AppendEntry(CommandConsoleEntryKind.Error, text);

    /// <summary>Appends an entry of the specified <paramref name="kind"/>.</summary>
    public void AppendEntry(CommandConsoleEntryKind kind, string text)
    {
        var target = EnsureEntries();
        if (MaxEntries > 0)
        {
            while (target.Count >= MaxEntries)
            {
                target.RemoveAt(0);
            }
        }

        target.Add(new CommandConsoleEntry(kind, text));
    }

    /// <summary>Clears all entries in the output log.</summary>
    public void Clear() => _entries?.Clear();

    /// <summary>Moves to the previous (older) item in <see cref="CommandHistory"/>.</summary>
    public bool NavigateHistoryPrevious()
    {
        if (_history.Count == 0)
        {
            return false;
        }

        if (_historyIndex < 0)
        {
            _historyDraft = InputText ?? string.Empty;
            _historyIndex = _history.Count - 1;
        }
        else if (_historyIndex > 0)
        {
            _historyIndex--;
        }
        else
        {
            return false;
        }

        SetInputInternal(_history[_historyIndex]);
        return true;
    }

    /// <summary>Moves to the next (newer) item in <see cref="CommandHistory"/>, or restores the draft line.</summary>
    public bool NavigateHistoryNext()
    {
        if (_historyIndex < 0)
        {
            return false;
        }

        if (_historyIndex < _history.Count - 1)
        {
            _historyIndex++;
            SetInputInternal(_history[_historyIndex]);
        }
        else
        {
            _historyIndex = -1;
            SetInputInternal(_historyDraft);
        }

        return true;
    }

    /// <summary>Applies or cycles the next completion match for the current input prefix.</summary>
    public bool ApplyAutoComplete()
    {
        if (_autoCompleteMatches is null)
        {
            var prefix = InputText ?? string.Empty;
            IEnumerable<string?>? rawMatches = AutoCompleteProvider is not null
                ? AutoCompleteProvider(prefix)
                : Suggestions?.Where(s => !string.IsNullOrEmpty(s) && s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

            var list = rawMatches?
                .Where(static s => !string.IsNullOrEmpty(s))
                .Select(static s => s!)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (list is null || list.Count == 0)
            {
                return false;
            }

            _autoCompleteMatches = list;
            _autoCompleteIndex = -1;
        }

        _autoCompleteIndex = (_autoCompleteIndex + 1) % _autoCompleteMatches.Count;
        SetInputInternal(_autoCompleteMatches[_autoCompleteIndex]);
        return true;
    }

    #endregion

    private ObservableCollection<CommandConsoleEntry> EnsureEntries()
    {
        if (_entries is null)
        {
            SetCurrentValue(EntriesProperty, new ObservableCollection<CommandConsoleEntry>());
        }

        return _entries!;
    }

    private void TrimHistory()
    {
        if (MaxHistory <= 0)
        {
            return;
        }

        var excess = _history.Count - MaxHistory;
        if (excess <= 0)
        {
            return;
        }

        for (var i = 0; i < excess; i++)
        {
            _history.RemoveAt(0);
        }

        if (_historyIndex >= 0)
        {
            _historyIndex -= excess;
            if (_historyIndex < 0)
            {
                _historyIndex = -1;
            }
        }
    }

    private void SetInputInternal(string value)
    {
        _applyingInternalInput = true;
        try
        {
            SetCurrentValue(InputTextProperty, value);
            if (_inputTextBox is not null)
            {
                _inputTextBox.CaretIndex = value.Length;
            }
        }
        finally
        {
            _applyingInternalInput = false;
        }
    }

    private void ResetAutoComplete()
    {
        _autoCompleteMatches = null;
        _autoCompleteIndex = -1;
    }

    private static void OnInputTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var console = (CommandConsole)d;
        if (!console._applyingInternalInput)
        {
            console.ResetAutoComplete();
        }
    }

    private static void OnMaxEntriesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((CommandConsole)d).TrimExcessEntries();

    private static void OnMaxHistoryChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((CommandConsole)d).TrimHistory();

    private static void OnEntriesPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var console = (CommandConsole)d;
        if (e.OldValue is ObservableCollection<CommandConsoleEntry> oldCol)
        {
            CollectionChangedEventManager.RemoveHandler(oldCol, console.OnEntriesCollectionChanged);
        }

        console._entries = e.NewValue as ObservableCollection<CommandConsoleEntry>;
        if (console._entries is not null)
        {
            CollectionChangedEventManager.AddHandler(console._entries, console.OnEntriesCollectionChanged);
        }
    }

    private void OnEntriesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_entries is null)
        {
            return;
        }

        if (MaxEntries > 0 && _entries.Count > MaxEntries)
        {
            Dispatcher.BeginInvoke(TrimExcessEntries);
        }

        // Defer scrolling so ListBox's ItemContainerGenerator finishes handling CollectionChanged first.
        if (AutoScroll && _outputList is not null && _entries.Count > 0 && !_scrollPending)
        {
            _scrollPending = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, ScrollToLatestEntry);
        }
    }

    private void ScrollToLatestEntry()
    {
        _scrollPending = false;
        if (AutoScroll && _outputList is not null && _entries is { Count: > 0 })
        {
            _outputList.ScrollIntoView(_entries[^1]);
        }
    }

    private void TrimExcessEntries()
    {
        if (_entries is null || MaxEntries <= 0)
        {
            return;
        }

        while (_entries.Count > MaxEntries)
        {
            _entries.RemoveAt(0);
        }
    }

    private void OnSubmitButtonClick(object sender, RoutedEventArgs e) => Submit();

    private void OnInputPreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                Submit();
                e.Handled = true;
                break;

            case Key.Up:
                e.Handled = NavigateHistoryPrevious();
                break;

            case Key.Down:
                e.Handled = NavigateHistoryNext();
                break;

            case Key.Tab when Keyboard.Modifiers == ModifierKeys.None && !string.IsNullOrWhiteSpace(InputText):
                if (ApplyAutoComplete())
                {
                    e.Handled = true;
                }

                break;

            case Key.L when Keyboard.Modifiers == ModifierKeys.Control:
                Clear();
                e.Handled = true;
                break;
        }
    }
}
