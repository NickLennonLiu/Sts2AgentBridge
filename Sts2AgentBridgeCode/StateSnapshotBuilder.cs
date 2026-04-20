using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

namespace Sts2AgentBridge.Sts2AgentBridgeCode;

public sealed class StateSnapshotBuilder
{
    public Dictionary<string, object?> Build()
    {
        return Build(CombatManager.Instance?.DebugOnlyGetState());
    }

    public Dictionary<string, object?> Build(CombatState? combatState)
    {
        RunState? runState = RunManager.Instance?.DebugOnlyGetState();
        combatState ??= CombatManager.Instance?.DebugOnlyGetState();

        return new Dictionary<string, object?>
        {
            ["schema"] = "sts2.agent_bridge.snapshot.v1",
            ["captured_at"] = DateTimeOffset.UtcNow,
            ["run"] = Run(runState),
            ["players"] = Players(runState, combatState),
            ["combat"] = Combat(combatState),
            ["commands"] = new
            {
                supported = new[] { "snapshot", "end_turn", "play_card", "use_potion" },
                command_endpoint = "POST /command"
            }
        };
    }

    private static object? Run(RunState? run)
    {
        if (run == null)
        {
            return new { in_progress = false };
        }

        return new
        {
            in_progress = RunManager.Instance?.IsInProgress ?? false,
            game_mode = run.GameMode.ToString(),
            ascension = run.AscensionLevel,
            current_act_index = run.CurrentActIndex,
            act_floor = run.ActFloor,
            total_floor = run.TotalFloor,
            current_map_coord = run.CurrentMapCoord?.ToString(),
            current_room_type = run.CurrentRoom?.GetType().Name,
            map_point_history_count = run.MapPointHistory.Sum(act => act.Count)
        };
    }

    private static object Players(RunState? run, CombatState? combat)
    {
        IReadOnlyList<Player> players = combat?.Players ?? run?.Players ?? Array.Empty<Player>();
        return players.Select(player => new
        {
            net_id = player.NetId,
            character = SnapshotPrimitives.ModelId(player.Character.Id),
            hp = player.Creature.CurrentHp,
            max_hp = player.Creature.MaxHp,
            block = player.Creature.Block,
            gold = player.Gold,
            max_energy = player.MaxEnergy,
            deck = Cards(player.Deck),
            relics = player.Relics.Select(relic => new
            {
                id = SnapshotPrimitives.ModelId(relic.Id),
                type = relic.GetType().Name
            }).ToList(),
            potions = player.PotionSlots.Select((potion, index) => new
            {
                slot_index = index,
                empty = potion == null,
                id = potion == null ? null : SnapshotPrimitives.ModelId(potion.Id),
                type = potion?.GetType().Name
            }).ToList(),
            combat = PlayerCombat(player)
        }).ToList();
    }

    private static object? PlayerCombat(Player player)
    {
        PlayerCombatState? state = player.PlayerCombatState;
        if (state == null)
        {
            return null;
        }

        return new
        {
            energy = state.Energy,
            max_energy = state.MaxEnergy,
            stars = state.Stars,
            hand = Cards(state.Hand),
            draw_pile = Cards(state.DrawPile),
            discard_pile = Cards(state.DiscardPile),
            exhaust_pile = Cards(state.ExhaustPile),
            play_pile = Cards(state.PlayPile),
            pets = state.Pets.Select(SnapshotPrimitives.Creature).ToList()
        };
    }

    private static object Combat(CombatState? combat)
    {
        if (combat == null)
        {
            return new
            {
                in_progress = CombatManager.Instance?.IsInProgress ?? false
            };
        }

        return new
        {
            in_progress = CombatManager.Instance?.IsInProgress ?? false,
            is_play_phase = CombatManager.Instance?.IsPlayPhase ?? false,
            is_enemy_turn_started = CombatManager.Instance?.IsEnemyTurnStarted ?? false,
            player_actions_disabled = CombatManager.Instance?.PlayerActionsDisabled ?? false,
            round_number = combat.RoundNumber,
            current_side = combat.CurrentSide.ToString(),
            encounter = combat.Encounter == null ? null : SnapshotPrimitives.ModelId(combat.Encounter.Id),
            allies = combat.Allies.Select(SnapshotPrimitives.Creature).ToList(),
            enemies = combat.Enemies.Select(SnapshotPrimitives.Creature).ToList(),
            hittable_enemies = combat.HittableEnemies.Select(SnapshotPrimitives.CreatureRef).ToList()
        };
    }

    private static object Cards(CardPile pile)
    {
        return pile.Cards.Select((card, index) => new
        {
            index,
            id = SnapshotPrimitives.ModelId(card.Id),
            title = Safe(() => card.Title),
            type = card.Type.ToString(),
            rarity = card.Rarity.ToString(),
            upgraded = card.IsUpgraded,
            upgrade_level = card.CurrentUpgradeLevel,
            pile = pile.Type.ToString(),
            target_type = card.TargetType.ToString(),
            can_play = Safe(() => card.CanPlay(), false)
        }).ToList();
    }

    private static T? Safe<T>(Func<T> getter, T? fallback = default)
    {
        try
        {
            return getter();
        }
        catch
        {
            return fallback;
        }
    }
}
