namespace Sts2AgentBridge.Sts2AgentBridgeCode;

public sealed record CommandResult(bool Success, string Message, object? Data = null)
{
    public static CommandResult Ok(string message, object? data = null)
    {
        return new CommandResult(true, message, data);
    }

    public static CommandResult Fail(string message, object? data = null)
    {
        return new CommandResult(false, message, data);
    }
}
