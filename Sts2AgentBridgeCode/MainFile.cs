using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace Sts2AgentBridge.Sts2AgentBridgeCode;

[ModInitializer(nameof(Initialize))]
public partial class MainFile : Node
{
    public const string ModId = "Sts2AgentBridge";
    public const string ResPath = $"res://{ModId}";

    public static MegaCrit.Sts2.Core.Logging.Logger Logger { get; } = new(ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);

    public static void Initialize()
    {
        Harmony harmony = new(ModId);
        harmony.PatchAll();

        if (Engine.GetMainLoop() is SceneTree tree)
        {
            BridgeNode node = new();
            tree.Root.CallDeferred(Node.MethodName.AddChild, node);
        }

        Logger.Info("STS2 Agent Bridge initialized.");
    }
}
