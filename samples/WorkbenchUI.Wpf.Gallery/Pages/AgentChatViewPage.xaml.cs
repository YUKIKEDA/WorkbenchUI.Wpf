using System.Windows;
using System.Windows.Controls;
using WorkbenchUI.Wpf.Controls;

namespace WorkbenchUI.Wpf.Gallery.Pages;

public partial class AgentChatViewPage : UserControl
{
    private CancellationTokenSource? _replyCts;

    public AgentChatViewPage()
    {
        InitializeComponent();

        ChatView.Suggestions =
        [
            "Check peak von Mises stress",
            "Suggest mesh refinement around hole",
            "Summarize boundary conditions",
        ];

        Unloaded += (_, _) =>
        {
            _replyCts?.Cancel();
            _replyCts?.Dispose();
            _replyCts = null;
        };

        ChatExample.Xaml = """
            <wb:AgentChatView x:Name="ChatView"
                              Height="440"
                              AutoAppendUserMessage="True"
                              MessageSubmitted="ChatView_MessageSubmitted"
                              CancelRequested="ChatView_CancelRequested" />
            """;

        ChatExample.CSharp = """
            var reply = new AgentChatMessage(AgentChatRole.Assistant, string.Empty) { IsStreaming = true };
            reply.ToolCalls.Add(new AgentToolCall("query_solver_stats", AgentToolCallStatus.Succeeded,
                arguments: "{ case: 'Static_Kirsch' }", result: "max_vm = 300.0 MPa"));
            ChatView.Messages.Add(reply);
            reply.AppendDelta("Peak stress occurs at theta = 90 deg on the hole boundary.");
            reply.IsStreaming = false;
            """;
    }

    private async void ChatView_MessageSubmitted(object? sender, AgentMessageSubmittedEventArgs e)
    {
        _replyCts?.Cancel();
        _replyCts?.Dispose();
        var cts = new CancellationTokenSource();
        _replyCts = cts;

        ChatView.IsBusy = true;
        ChatView.BusyText = "Inspecting simulation model...";

        var assistant = new AgentChatMessage(AgentChatRole.Assistant, string.Empty) { IsStreaming = true };
        var tool = new AgentToolCall("inspect_model", AgentToolCallStatus.Running,
            arguments: $"{{\"query\":\"{e.Message}\"}}");
        assistant.ToolCalls.Add(tool);
        ChatView.Messages?.Add(assistant);

        try
        {
            await Task.Delay(250, cts.Token);
            tool.Result = "Matched 2 parts (KirschPlate, Boss), max SCF = 3.00";
            tool.Status = AgentToolCallStatus.Succeeded;

            var chunks = new[]
            {
                "Analyzed active case: ",
                "peak von Mises stress is 300.0 MPa near the circular hole edge (SCF = 3.0). ",
                "Consider refining edge sizing to 0.5 mm for convergence verification.",
            };
            foreach (var chunk in chunks)
            {
                await Task.Delay(120, cts.Token);
                assistant.AppendDelta(chunk);
            }
        }
        catch (OperationCanceledException)
        {
            tool.Status = AgentToolCallStatus.Failed;
            tool.Result = "Cancelled by user.";
            assistant.AppendDelta("\n[Cancelled]");
        }
        finally
        {
            assistant.IsStreaming = false;
            if (ReferenceEquals(_replyCts, cts))
            {
                ChatView.IsBusy = false;
            }
        }
    }

    private void ChatView_CancelRequested(object sender, RoutedEventArgs e) => _replyCts?.Cancel();

    private void LoadDemo_Click(object sender, RoutedEventArgs e)
    {
        _replyCts?.Cancel();
        ChatView.IsBusy = false;
        ChatView.Messages?.Clear();

        ChatView.Messages?.Add(new AgentChatMessage(AgentChatRole.System, "Session attached to WingRib_Static_04.wbpj"));
        ChatView.Messages?.Add(new AgentChatMessage(AgentChatRole.User, "Where is the maximum stress concentration located?"));

        var reply = new AgentChatMessage(
            AgentChatRole.Assistant,
            "The maximum stress (298.4 MPa) sits on the inner cutout fillet at node #14820. Margin of safety against 350 MPa yield is +17.3%.");
        reply.ToolCalls.Add(new AgentToolCall(
            "get_peak_nodal_field",
            AgentToolCallStatus.Succeeded,
            arguments: "{\"field\":\"von_mises\",\"top_k\":3}",
            result: "[{\"node\":14820,\"value_mpa\":298.4},{\"node\":14821,\"value_mpa\":291.7}]"));
        ChatView.Messages?.Add(reply);
    }

    private void ClearChat_Click(object sender, RoutedEventArgs e)
    {
        _replyCts?.Cancel();
        ChatView.IsBusy = false;
        ChatView.Messages?.Clear();
    }
}
