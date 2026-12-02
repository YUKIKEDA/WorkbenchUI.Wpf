using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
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
            var echoed = Assert.Single(console.Entries!);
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

            Assert.Equal(3, console.Entries!.Count);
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

                Assert.Equal(3, console.Entries!.Count);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void AutoCompleteWithNullSuggestion_ShiftTabFocusEscape_AndEntriesBindingPreservation()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var console = new CommandConsole
                {
                    Suggestions = [null!, "solve", "status"],
                    InputText = "s",
                };
                Assert.True(console.ApplyAutoComplete());
                Assert.Equal("solve", console.InputText);

                console.BeginInit();
                console.EndInit();
                console.Measure(new Size(500, 260));
                console.Arrange(new Rect(0, 0, 500, 260));
                console.UpdateLayout();

                // Empty input + Tab should NOT trap keyboard focus traversal.
                var input = Assert.IsType<TextBox>(console.Template.FindName("PART_InputTextBox", console));
                console.InputText = string.Empty;
                var tabEvent = new KeyEventArgs(Keyboard.PrimaryDevice, new DummyPresentationSource(), 0, Key.Tab)
                {
                    RoutedEvent = UIElement.PreviewKeyDownEvent,
                };
                input.RaiseEvent(tabEvent);
                Assert.False(tabEvent.Handled);

                // Setting Entries to null via Binding must NOT destroy the Binding.
                var host = new ConsoleHost();
                console.DataContext = host;
                console.SetBinding(CommandConsole.EntriesProperty, new Binding(nameof(ConsoleHost.Entries)) { Mode = BindingMode.OneWay });
                Assert.Same(host.Entries, console.Entries);

                host.SetEntries(null);
                Assert.NotNull(BindingOperations.GetBinding(console, CommandConsole.EntriesProperty));
                Assert.Null(console.Entries);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void MaxHistory_ShrinkDuringHistoryNavigation_AdjustsHistoryIndexSafely()
    {
        StaTestRunner.Run(() =>
        {
            var console = new CommandConsole { MaxHistory = 10 };
            foreach (var cmd in new[] { "cmd0", "cmd1", "cmd2", "cmd3" })
            {
                console.InputText = cmd;
                console.Submit();
            }

            // Case 1: navigated to retained newest entry ("cmd3"), then shrink MaxHistory to 2 (["cmd2", "cmd3"]).
            console.InputText = "draft";
            Assert.True(console.NavigateHistoryPrevious());
            Assert.Equal("cmd3", console.InputText);

            console.MaxHistory = 2;
            Assert.Equal(["cmd2", "cmd3"], console.CommandHistory);

            Assert.True(console.NavigateHistoryPrevious());
            Assert.Equal("cmd2", console.InputText);
            Assert.False(console.NavigateHistoryPrevious());

            Assert.True(console.NavigateHistoryNext());
            Assert.Equal("cmd3", console.InputText);
            Assert.True(console.NavigateHistoryNext());
            Assert.Equal("draft", console.InputText);

            // Case 2: navigated to an entry that gets evicted ("cmd0"/"cmd1"), then shrink MaxHistory to 2.
            var console2 = new CommandConsole { MaxHistory = 10 };
            foreach (var cmd in new[] { "cmd0", "cmd1", "cmd2", "cmd3" })
            {
                console2.InputText = cmd;
                console2.Submit();
            }

            Assert.True(console2.NavigateHistoryPrevious()); // cmd3
            Assert.True(console2.NavigateHistoryPrevious()); // cmd2
            Assert.True(console2.NavigateHistoryPrevious()); // cmd1 (will be evicted)
            Assert.Equal("cmd1", console2.InputText);

            console2.MaxHistory = 2;
            Assert.Equal(["cmd2", "cmd3"], console2.CommandHistory);
            Assert.True(console2.NavigateHistoryPrevious());
            Assert.Equal("cmd3", console2.InputText);
        });
    }

    private sealed class ConsoleHost : System.ComponentModel.INotifyPropertyChanged
    {
        private ObservableCollection<CommandConsoleEntry>? _entries = [new(CommandConsoleEntryKind.Info, "Hi")];
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public ObservableCollection<CommandConsoleEntry>? Entries => _entries;

        public void SetEntries(ObservableCollection<CommandConsoleEntry>? next)
        {
            _entries = next;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Entries)));
        }
    }

    private sealed class DummyPresentationSource : PresentationSource
    {
        protected override System.Windows.Media.CompositionTarget GetCompositionTargetCore() => null!;
        public override System.Windows.Media.Visual RootVisual { get; set; } = null!;
        public override bool IsDisposed => false;
    }
}
