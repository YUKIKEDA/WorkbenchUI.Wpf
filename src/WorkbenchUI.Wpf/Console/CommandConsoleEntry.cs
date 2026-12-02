namespace WorkbenchUI.Wpf.Controls;

/// <summary>Identifies the severity or origin of an entry in <see cref="CommandConsole"/>.</summary>
public enum CommandConsoleEntryKind
{
    /// <summary>An echoed user command line.</summary>
    Command,

    /// <summary>Standard command result output.</summary>
    Output,

    /// <summary>Informational message.</summary>
    Info,

    /// <summary>Warning message.</summary>
    Warning,

    /// <summary>Error message.</summary>
    Error,
}

/// <summary>Immutable entry item displayed in <see cref="CommandConsole"/>.</summary>
public sealed class CommandConsoleEntry
{
    /// <summary>Initializes a new instance of the <see cref="CommandConsoleEntry"/> class.</summary>
    public CommandConsoleEntry(CommandConsoleEntryKind kind, string text, DateTimeOffset? timestamp = null)
    {
        Kind = kind;
        Text = text ?? string.Empty;
        Timestamp = timestamp ?? DateTimeOffset.Now;
    }

    /// <summary>Gets the entry kind.</summary>
    public CommandConsoleEntryKind Kind { get; }

    /// <summary>Gets the entry text.</summary>
    public string Text { get; }

    /// <summary>Gets the timestamp when the entry was recorded.</summary>
    public DateTimeOffset Timestamp { get; }
}
