using System;
using System.Linq;
using System.Text.Json;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

namespace Sts2AgentBridge.Sts2AgentBridgeCode;

public sealed class CommandDispatcher
{
    private readonly StateSnapshotBuilder _snapshotBuilder;
    private readonly EventLog _eventLog;

    public CommandDispatcher(StateSnapshotBuilder snapshotBuilder, EventLog eventLog)
    {
        _snapshotBuilder = snapshotBuilder;
        _eventLog = eventLog;
    }

    public CommandResult Execute(JsonDocument command)
    {
        try
        {
            string type = GetRequiredString(command.RootElement, "type");
            CommandResult result = type switch
            {
                "snapshot" => Snapshot(),
                "end_turn" => EndTurn(),
                "play_card" => PlayCard(command.RootElement),
                "use_potion" => UsePotion(command.RootElement),
                _ => CommandResult.Fail($"Unsupported command type '{type}'.")
            };
            _eventLog.Append("command_executed", new { command = command.RootElement.Clone(), result });
            return result;
        }
        catch (Exception ex)
        {
            CommandResult result = CommandResult.Fail(ex.Message);
            _eventLog.Append("command_failed", new { error = ex.ToString() });
            return result;
        }
    }

    private CommandResult Snapshot()
    {
        object snapshot = _snapshotBuilder.Build();
        _eventLog.AppendSnapshot(snapshot);
        return CommandResult.Ok("snapshot captured", snapshot);
    }

    private static CommandResult EndTurn()
    {
        Player? player = LocalPlayer();
        if (player == null)
        {
            return CommandResult.Fail("No local player is available.");
        }

        if (!CombatManager.Instance.IsInProgress)
        {
            return CommandResult.Fail("Cannot end turn outside combat.");
        }

        PlayerCmd.EndTurn(player, canBackOut: true);
        return CommandResult.Ok("end_turn queued");
    }

    private static CommandResult PlayCard(JsonElement root)
    {
        Player? player = LocalPlayer();
        if (player?.PlayerCombatState == null)
        {
            return CommandResult.Fail("No local player combat state is available.");
        }

        if (!CombatManager.Instance.IsPlayPhase)
        {
            return CommandResult.Fail("Cards can only be played during the play phase.");
        }

        int handIndex = GetRequiredInt(root, "hand_index");
        if (handIndex < 0 || handIndex >= player.PlayerCombatState.Hand.Cards.Count)
        {
            return CommandResult.Fail($"hand_index {handIndex} is outside the hand range.");
        }

        CardModel card = player.PlayerCombatState.Hand.Cards[handIndex];
        Creature? target = null;
        uint? targetId = GetOptionalUInt(root, "target_combat_id");
        if (targetId.HasValue)
        {
            target = CombatManager.Instance.DebugOnlyGetState()?.GetCreature(targetId.Value);
            if (target == null)
            {
                return CommandResult.Fail($"No creature with combat id {targetId.Value} exists.");
            }
        }

        RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(new PlayCardAction(card, target));
        return CommandResult.Ok("play_card queued", new
        {
            hand_index = handIndex,
            card = SnapshotPrimitives.ModelId(card.Id),
            target_combat_id = target?.CombatId
        });
    }

    private static CommandResult UsePotion(JsonElement root)
    {
        Player? player = LocalPlayer();
        if (player == null)
        {
            return CommandResult.Fail("No local player is available.");
        }

        int slotIndex = GetRequiredInt(root, "slot_index");
        if (slotIndex < 0 || slotIndex >= player.PotionSlots.Count)
        {
            return CommandResult.Fail($"slot_index {slotIndex} is outside the potion slot range.");
        }

        PotionModel? potion = player.PotionSlots[slotIndex];
        if (potion == null)
        {
            return CommandResult.Fail($"Potion slot {slotIndex} is empty.");
        }

        Creature? target = null;
        uint? targetId = GetOptionalUInt(root, "target_combat_id");
        if (targetId.HasValue)
        {
            target = CombatManager.Instance.DebugOnlyGetState()?.GetCreature(targetId.Value);
            if (target == null)
            {
                return CommandResult.Fail($"No creature with combat id {targetId.Value} exists.");
            }
        }

        RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(new UsePotionAction(potion, target, CombatManager.Instance.IsInProgress));
        return CommandResult.Ok("use_potion queued", new
        {
            slot_index = slotIndex,
            potion = SnapshotPrimitives.ModelId(potion.Id),
            target_combat_id = target?.CombatId
        });
    }

    private static Player? LocalPlayer()
    {
        RunState? run = RunManager.Instance?.DebugOnlyGetState();
        if (run == null)
        {
            return null;
        }

        try
        {
            return LocalContext.GetMe(run);
        }
        catch
        {
            return run.Players.FirstOrDefault();
        }
    }

    private static string GetRequiredString(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out JsonElement value) || value.ValueKind != JsonValueKind.String)
        {
            throw new ArgumentException($"Command must include string property '{property}'.");
        }

        return value.GetString() ?? "";
    }

    private static int GetRequiredInt(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out JsonElement value) || !value.TryGetInt32(out int result))
        {
            throw new ArgumentException($"Command must include integer property '{property}'.");
        }

        return result;
    }

    private static uint? GetOptionalUInt(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.TryGetUInt32(out uint result))
        {
            return result;
        }

        throw new ArgumentException($"Property '{property}' must be an unsigned integer or null.");
    }
}
