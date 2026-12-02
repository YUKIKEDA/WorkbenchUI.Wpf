using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Threading;
using WorkbenchUI.Wpf.Controls;
using WorkbenchUI.Wpf.Theming;

namespace WorkbenchUI.Wpf.Tests.Chat;

public class AgentChatViewTests
{
    [Fact]
    public void AgentChatMessage_AndToolCall_RaiseNotificationsAndAppendDelta()
    {
        var tool = new AgentToolCall("inspect_mesh");
        var toolProps = new List<string?>();
        tool.PropertyChanged += (_, e) => toolProps.Add(e.PropertyName);

        tool.Arguments = "{id:1}";
        tool.Result = "ok";
        tool.Status = AgentToolCallStatus.Succeeded;
        Assert.Contains(nameof(AgentToolCall.HasArguments), toolProps);
        Assert.Contains(nameof(AgentToolCall.HasResult), toolProps);
        Assert.True(tool.HasArguments);
        Assert.True(tool.HasResult);

        var msg = new AgentChatMessage(AgentChatRole.Assistant, "Hello");
        var msgProps = new List<string?>();
        msg.PropertyChanged += (_, e) => msgProps.Add(e.PropertyName);

        msg.ToolCalls.Add(tool);
        msg.AppendDelta(" world");
        Assert.Equal("Hello world", msg.Content);
        Assert.True(msg.HasToolCalls);
        Assert.Contains(nameof(AgentChatMessage.HasToolCalls), msgProps);
        Assert.Contains(nameof(AgentChatMessage.Content), msgProps);
    }

    [Fact]
    public void Send_AndRequestCancel_BehaveCorrectlyWithBusyStateAndAutoAppend()
    {
        StaTestRunner.Run(() =>
        {
            var view = new AgentChatView { AutoAppendUserMessage = true };
            string? submitted = null;
            var cancelCount = 0;
            view.MessageSubmitted += (_, e) => submitted = e.Message;
            view.CancelRequested += (_, _) => cancelCount++;

            Assert.False(view.HasMessages);
            view.InputText = "Analyze stress";
            Assert.True(view.Send());

            Assert.Equal("Analyze stress", submitted);
            Assert.Equal(string.Empty, view.InputText);
            Assert.True(view.HasMessages);
            var added = Assert.Single(view.Messages!);
            Assert.Equal(AgentChatRole.User, added.Role);
            Assert.Equal("Analyze stress", added.Content);

            view.IsBusy = true;
            view.InputText = "Blocked while busy";
            Assert.False(view.Send());

            view.RequestCancel();
            Assert.Equal(1, cancelCount);
        });
    }

    [Fact]
    public void Template_ResolvesTranscriptComposerAndButtons()
    {
        StaTestRunner.Run(() =>
        {
            var theme = new WorkbenchTheme();
            Application.Current!.Resources.MergedDictionaries.Add(theme);
            try
            {
                var view = new AgentChatView();
                view.BeginInit();
                view.EndInit();
                view.Measure(new Size(640, 420));
                view.Arrange(new Rect(0, 0, 640, 420));
                view.UpdateLayout();

                Assert.NotNull(view.Template);
                Assert.IsType<ScrollViewer>(view.Template.FindName("PART_ScrollViewer", view));
                Assert.IsType<TextBox>(view.Template.FindName("PART_InputTextBox", view));
                Assert.IsAssignableFrom<ButtonBase>(view.Template.FindName("PART_SendButton", view));
                Assert.IsAssignableFrom<ButtonBase>(view.Template.FindName("PART_CancelButton", view));

                // Streaming delta and Messages null via Binding preserve Binding & scroll safely.
                var streaming = new AgentChatMessage(AgentChatRole.Assistant, string.Empty) { IsStreaming = true };
                view.Messages!.Add(streaming);
                streaming.AppendDelta("Token chunk");
                view.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                Assert.True(view.HasMessages);

                var host = new MessagesHost();
                view.DataContext = host;
                view.SetBinding(AgentChatView.MessagesProperty, new Binding(nameof(MessagesHost.Messages)) { Mode = BindingMode.OneWay });
                Assert.True(view.HasMessages);

                host.SetMessages(null);
                Assert.NotNull(BindingOperations.GetBinding(view, AgentChatView.MessagesProperty));
                Assert.Null(view.Messages);
                Assert.False(view.HasMessages);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(theme);
            }
        });
    }

    [Fact]
    public void Messages_WithNullItems_ReplaceAddAndResetDoNotThrow()
    {
        StaTestRunner.Run(() =>
        {
            var initial = new ObservableCollection<AgentChatMessage>
            {
                null!,
                new AgentChatMessage(AgentChatRole.User, "Hello"),
            };

            var view = new AgentChatView { Messages = initial };
            initial.Add(null!);
            initial.Clear();

            Assert.Empty(initial);
            Assert.False(view.HasMessages);
        });
    }

    private sealed class MessagesHost : System.ComponentModel.INotifyPropertyChanged
    {
        private ObservableCollection<AgentChatMessage>? _messages = [new(AgentChatRole.User, "Hello")];
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public ObservableCollection<AgentChatMessage>? Messages => _messages;

        public void SetMessages(ObservableCollection<AgentChatMessage>? next)
        {
            _messages = next;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Messages)));
        }
    }
}
