using System.Windows;
using System.Windows.Controls;
using WorkbenchUI.Wpf.Controls;

namespace WorkbenchUI.Wpf.Gallery.Pages;

public partial class CommandConsolePage : UserControl
{
    private static readonly string[] BuiltInCommands =
    [
        "help",
        "mesh refine",
        "mesh stats",
        "solve static",
        "solve modal",
        "status",
        "clear",
    ];

    public CommandConsolePage()
    {
        InitializeComponent();

        Console.Suggestions = BuiltInCommands;
        Console.AppendInfo("WorkbenchUI Engineering REPL ready. Type 'help' or press Tab to autocomplete.");

        ReplExample.Xaml = """
            <wb:CommandConsole x:Name="Console"
                               Height="320"
                               Prompt="cae> "
                               CommandSubmitted="Console_CommandSubmitted" />
            """;

        ReplExample.CSharp = """
            Console.Suggestions = ["help", "mesh refine", "solve static", "clear"];
            Console.CommandSubmitted += (s, e) =>
            {
                Console.AppendOutput($"Executed: {e.Command}");
            };
            """;
    }

    private void Console_CommandSubmitted(object? sender, CommandSubmittedEventArgs e)
    {
        var cmd = e.Command.Trim();
        if (string.Equals(cmd, "clear", StringComparison.OrdinalIgnoreCase))
        {
            Console.Clear();
            return;
        }

        if (string.Equals(cmd, "help", StringComparison.OrdinalIgnoreCase))
        {
            Console.AppendOutput("Commands: " + string.Join(", ", BuiltInCommands));
        }
        else if (cmd.StartsWith("mesh", StringComparison.OrdinalIgnoreCase))
        {
            Console.AppendInfo("Mesh nodes: 42,180 | Elements: 21,940 tet4");
        }
        else if (cmd.StartsWith("solve", StringComparison.OrdinalIgnoreCase))
        {
            Console.AppendOutput("Converged in 14 iterations (max von Mises = 284.6 MPa).");
        }
        else if (string.Equals(cmd, "status", StringComparison.OrdinalIgnoreCase))
        {
            Console.AppendWarning("Result cache contains unsaved boundary condition edits.");
        }
        else
        {
            Console.AppendError($"Unknown command '{cmd}'. Type 'help' for available commands.");
        }
    }

    private void RunSample_Click(object sender, RoutedEventArgs e)
    {
        Console.InputText = "solve static";
        Console.Submit();
    }

    private void Clear_Click(object sender, RoutedEventArgs e) => Console.Clear();
}
