using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace WorkbenchUI.Wpf.Controls;

/// <summary>Execution state of a tool invocation attached to an <see cref="AgentChatMessage"/>.</summary>
public enum AgentToolCallStatus
{
    /// <summary>The tool call is currently executing.</summary>
    Running,

    /// <summary>The tool call finished successfully.</summary>
    Succeeded,

    /// <summary>The tool call failed with an error.</summary>
    Failed,
}

/// <summary>Represents a tool or function invocation emitted by an AI agent message.</summary>
public sealed class AgentToolCall : INotifyPropertyChanged
{
    private string _toolName = string.Empty;
    private AgentToolCallStatus _status = AgentToolCallStatus.Running;
    private string? _arguments;
    private string? _result;

    /// <summary>Initializes a new instance of the <see cref="AgentToolCall"/> class.</summary>
    public AgentToolCall()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="AgentToolCall"/> class.</summary>
    public AgentToolCall(string toolName, AgentToolCallStatus status = AgentToolCallStatus.Running, string? arguments = null, string? result = null)
    {
        _toolName = toolName ?? string.Empty;
        _status = status;
        _arguments = arguments;
        _result = result;
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gets or sets the tool name displayed in the collapsible header.</summary>
    public string ToolName
    {
        get => _toolName;
        set => SetField(ref _toolName, value ?? string.Empty);
    }

    /// <summary>Gets or sets the execution status.</summary>
    public AgentToolCallStatus Status
    {
        get => _status;
        set => SetField(ref _status, value);
    }

    /// <summary>Gets or sets optional serialized arguments text.</summary>
    public string? Arguments
    {
        get => _arguments;
        set
        {
            if (SetField(ref _arguments, value))
            {
                OnPropertyChanged(nameof(HasArguments));
            }
        }
    }

    /// <summary>Gets or sets optional result summary text.</summary>
    public string? Result
    {
        get => _result;
        set
        {
            if (SetField(ref _result, value))
            {
                OnPropertyChanged(nameof(HasResult));
            }
        }
    }

    /// <summary>Gets whether <see cref="Arguments"/> contains non-empty content.</summary>
    public bool HasArguments => !string.IsNullOrEmpty(_arguments);

    /// <summary>Gets whether <see cref="Result"/> contains non-empty content.</summary>
    public bool HasResult => !string.IsNullOrEmpty(_result);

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
