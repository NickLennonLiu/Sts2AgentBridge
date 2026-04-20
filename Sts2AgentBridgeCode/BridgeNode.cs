using Godot;

namespace Sts2AgentBridge.Sts2AgentBridgeCode;

public partial class BridgeNode : Node
{
    private readonly BridgeRuntime _runtime = new();

    public override void _Ready()
    {
        Name = MainFile.ModId;
        _runtime.Start();
    }

    public override void _Process(double delta)
    {
        _runtime.Pump();
    }

    public override void _ExitTree()
    {
        _runtime.Dispose();
    }
}
