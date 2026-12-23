using System.Text.Json;
using AGUI.Abstractions;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.AgUi;

// Lets a server-side tool pause and ask the user (human in the loop).
// Registered as a scoped service, so every request gets its own instance.
//
// - First call: the tool calls Suspend(...) and returns a placeholder result.
//   ToolSuspensionAgent turns this into an AG-UI interrupt.
// - Second call (after the user picked an option): ResumeData holds the
//   payload of that option and the tool can finish its job.
public class ToolSuspension
{
    private readonly Dictionary<string, InterruptRequestContent> interrupts = [];

    // The user's answer while a suspended tool call is resumed; otherwise null.
    public JsonElement? ResumeData { get; set; }

    public T? GetResumeData<T>() => ResumeData is { } data
        ? data.Deserialize<T>(JsonSerializerOptions.Web)
        : default;

    // Stops the agent's tool loop and asks the user. The client renders the
    // message with one button per option.
    public void Suspend(string message, params SuspendOption[] options)
    {
        var context = FunctionInvokingChatClient.CurrentContext
            ?? throw new InvalidOperationException("Suspend can only be called from within a tool call.");

        context.Terminate = true;

        var callId = context.CallContent.CallId;
        interrupts[callId] = new InterruptRequestContent(callId)
        {
            Reason = "tool_suspend",
            Message = message,
            ToolCallId = callId,
            // The Angular client was written against Mastra's AG-UI adapter
            // and reads the buttons from metadata.mastra.suspendPayload.options.
            Metadata = JsonSerializer.SerializeToElement(
                new { mastra = new { suspendPayload = new { message, options } } },
                JsonSerializerOptions.Web),
        };
    }

    // Returns the interrupt for a tool call that was suspended during this request.
    public InterruptRequestContent? TakeInterrupt(string callId) =>
        interrupts.Remove(callId, out var interrupt) ? interrupt : null;
}

public record SuspendOption(string Label, object Payload);
