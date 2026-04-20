using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;

namespace Sts2AgentBridge.Sts2AgentBridgeCode;

public static class SnapshotPrimitives
{
    public static string ModelId(ModelId id)
    {
        return id.ToString();
    }

    public static object CreatureRef(Creature? creature)
    {
        if (creature == null)
        {
            return new { combat_id = (uint?)null };
        }

        return new
        {
            combat_id = creature.CombatId,
            model_id = ModelId(creature.ModelId),
            name = Safe(() => creature.Name),
            side = creature.Side.ToString(),
            is_player = creature.IsPlayer,
            is_enemy = creature.IsEnemy
        };
    }

    public static object Creature(Creature creature)
    {
        return new
        {
            combat_id = creature.CombatId,
            model_id = ModelId(creature.ModelId),
            name = Safe(() => creature.Name),
            side = creature.Side.ToString(),
            is_player = creature.IsPlayer,
            is_enemy = creature.IsEnemy,
            hp = creature.CurrentHp,
            max_hp = creature.MaxHp,
            block = creature.Block,
            alive = creature.IsAlive,
            hittable = Safe(() => creature.IsHittable, false),
            powers = creature.Powers.Select(power => new
            {
                id = ModelId(power.Id),
                type = power.GetType().Name,
                amount = Safe(() => power.Amount, 0m)
            }).ToList(),
            intent = creature.IsMonster
                ? new
                {
                    monster_type = creature.Monster?.GetType().Name,
                    next_move = Safe(() => creature.Monster?.NextMove?.ToString())
                }
                : null
        };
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
