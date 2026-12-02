using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using WorkbenchUI.Wpf.Controls;
using WorkbenchUI.Wpf.Theming;

namespace WorkbenchUI.Wpf.Tests.Console;

public class CommandConsoleTests
{
    [Fact]
    public void Submit_RecordsHistoryEchoesCommandRaisesEventAndClearsInput()
    {
        StaTestRunner.Run(() =>
        {
            var console = new CommandConsole { Prompt = "$ ", EchoCommands = true };
            string? received = null;
            console.CommandSubmitted += (_, e) => received = e.Command;

            console.InputText = "   ";
            Assert.False(console.Submit());
            Assert.Empty(console.CommandHistory);

            console.InputText = "solve static";
            Assert.True(console.Submit());

            Assert.Equal("solve static", received);
            Assert.Equal(string.Empty, console.InputText);
            Assert.Equal(["solve static"], console.CommandHistory);
            var echoed = Assert.Single(console.Entries);
            Assert.Equal(CommandConsoleEntryKind.Command, echoed.Kind);
            Assert.Equal("$ solve static", echoed.Text);
        });
    }

    [Fact]
    public void HistoryNavigation_MovesUpAndDownAndRestoresLiveDraft()
    {
        StaTestRunner.Run(() =>
        {
            var console = new CommandConsole();
            console.InputText = "first";
            console.Submit();
            console.InputText = "second";
            console.Submit();

            console.InputText = "wip";
            Assert.True(console.NavigateHistoryPrevious());
            Assert.Equal("second", console.InputText);

            Assert.True(console.NavigateHistoryPrevious());
            Assert.Equal("first", console.InputText);

            Assert.False(console.NavigateHistoryPrevious());

            Assert.True(console.NavigateHistoryNext());
            Assert.Equal("second", console.InputText);

            Assert.True(console.NavigateHistoryNext());
            Assert.Equal("wip", console.InputText);

            Assert.False(console.NavigateHistoryNext());
        });
    }

    [Fact]
    public void ApplyAutoComplete_CyclesMatchingSuggestionsCircularly()
    {
        StaTestRunner.Run(() =>
        {
            var console = new CommandConsole
            {
                Suggestions = ["mesh refine", "mesh stats", "solve"],
                InputText = "me",
            };

            Assert.True(console.ApplyAutoComplete());
            Assert.Equal("mesh refine", console.InputText);

            Assert.True(console.ApplyAutoComplete());
            Assert.Equal("mesh stats", console.InputText);

            Assert.True(console.ApplyAutoComplete());
            Assert.Equal("mesh refine", console.InputText);
        });
    }

    [Fact]
    public void MaxEntries_AndClear_WorkAsExpected()
    {
        StaTestRunner.Run(() =>
        {
            var console = new CommandConsole { MaxEntries = 3 };
            console.AppendInfo("1");
            console.AppendOutput("2");
            console.AppendWarning("3");
            console.AppendError("4");

            Assert.Equal(3, console.Entries.Count);
            Assert.Equal("2", console.Entries[0].Text);
            Assert.Equal(CommandConsoleEntryKind.Error, console.Entries[^1].Kind);

            console.Clear();
            Assert.Empty(console.Entries);
        });
    }

    [Fact]
    public void Template_ResolvesListInputAndSubmitButton()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var console = new CommandConsole();
                console.BeginInit();
                console.EndInit();
                console.Measure(new Size(600, 300));
                console.Arrange(new Rect(0, 0, 600, 300));
                console.UpdateLayout();

                Assert.NotNull(console.Template);
                Assert.IsType<ListBox>(console.Template.FindName("PART_OutputList", console));
                Assert.IsType<TextBox>(console.Template.FindName("PART_InputTextBox", console));
                Assert.IsAssignableFrom<ButtonBase>(console.Template.FindName("PART_SubmitButton", console));
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void Submit_WithRealizedListBoxAndAppendedOutput_DoesNotThrowItemContainerGeneratorError()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var console = new CommandConsole { Prompt = "cae> " };
                console.AppendInfo("Ready.");
                console.BeginInit();
                console.EndInit();
                console.Measure(new Size(600, 300));
                console.Arrange(new Rect(0, 0, 600, 300));
                console.UpdateLayout();

                console.CommandSubmitted += (_, e) => console.AppendOutput($"Executed: {e.Command}");

                console.InputText = "solve static";
                Assert.True(console.Submit());

                // Flush deferred Loaded-priority ScrollIntoView without throwing ItemContainerGenerator consistency errors.
                console.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                console.UpdateLayout();

                Assert.Equal(3, console.Entries.Count);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }
}
