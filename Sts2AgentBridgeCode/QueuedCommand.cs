using System.Text.Json;
using System.Threading.Tasks;

namespace Sts2AgentBridge.Sts2AgentBridgeCode;

public sealed class QueuedCommand
{
    private readonly TaskCompletionSource<CommandResult> _completion = new();

    public JsonDocument Command { get; }

    public Task<CommandResult> Completion => _completion.Task;

    public QueuedCommand(JsonDocument command)
    {
        Command = command;
    }

    public void Complete(CommandResult result)
    {
        _completion.TrySetResult(result);
    }
}
