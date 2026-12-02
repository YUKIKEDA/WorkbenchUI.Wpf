using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace WorkbenchUI.Wpf.Controls;

/// <summary>Identifies the participant role of a message in <see cref="AgentChatView"/>.</summary>
public enum AgentChatRole
{
    /// <summary>Message authored by the human user.</summary>
    User,

    /// <summary>Response authored by the AI assistant/agent.</summary>
    Assistant,

    /// <summary>System notice or status divider.</summary>
    System,
}

/// <summary>Observable chat message item displayed inside <see cref="AgentChatView"/>.</summary>
public sealed class AgentChatMessage : INotifyPropertyChanged
{
    private AgentChatRole _role;
    private string? _author;
    private string _content = string.Empty;
    private DateTimeOffset _timestamp = DateTimeOffset.Now;
    private bool _isStreaming;
    private bool _isError;

    /// <summary>Initializes a new instance of the <see cref="AgentChatMessage"/> class.</summary>
    public AgentChatMessage()
    {
        ToolCalls.CollectionChanged += OnToolCallsChanged;
    }

    /// <summary>Initializes a new instance of the <see cref="AgentChatMessage"/> class.</summary>
    public AgentChatMessage(AgentChatRole role, string content, string? author = null)
        : this()
    {
        _role = role;
        _content = content ?? string.Empty;
        _author = author;
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gets or sets the participant role.</summary>
    public AgentChatRole Role
    {
        get => _role;
        set
        {
            if (SetField(ref _role, value))
            {
                OnPropertyChanged(nameof(DisplayAuthor));
            }
        }
    }

    /// <summary>Gets or sets an optional custom author name. Falls back to the role name when null.</summary>
    public string? Author
    {
        get => _author;
        set
        {
            if (SetField(ref _author, value))
            {
                OnPropertyChanged(nameof(DisplayAuthor));
            }
        }
    }

    /// <summary>Gets the resolved author label shown in the message header.</summary>
    public string DisplayAuthor => !string.IsNullOrWhiteSpace(_author)
        ? _author
        : Role switch
        {
            AgentChatRole.User => "You",
            AgentChatRole.Assistant => "Assistant",
            _ => "System",
        };

    /// <summary>Gets or sets the message body text.</summary>
    public string Content
    {
        get => _content;
        set => SetField(ref _content, value ?? string.Empty);
    }

    /// <summary>Gets or sets the message timestamp.</summary>
    public DateTimeOffset Timestamp
    {
        get => _timestamp;
        set => SetField(ref _timestamp, value);
    }

    /// <summary>Gets or sets whether tokens are currently streaming into this message.</summary>
    public bool IsStreaming
    {
        get => _isStreaming;
        set => SetField(ref _isStreaming, value);
    }

    /// <summary>Gets or sets whether this message represents an error condition.</summary>
    public bool IsError
    {
        get => _isError;
        set => SetField(ref _isError, value);
    }

    /// <summary>Gets the collection of tool calls associated with this message.</summary>
    public ObservableCollection<AgentToolCall> ToolCalls { get; } = [];

    /// <summary>Gets whether <see cref="ToolCalls"/> contains any items.</summary>
    public bool HasToolCalls => ToolCalls.Count > 0;

    /// <summary>Appends a streamed text fragment to <see cref="Content"/>.</summary>
    public void AppendDelta(string delta)
    {
        if (string.IsNullOrEmpty(delta))
        {
            return;
        }

        Content = _content + delta;
    }

    private void OnToolCallsChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        OnPropertyChanged(nameof(HasToolCalls));

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
