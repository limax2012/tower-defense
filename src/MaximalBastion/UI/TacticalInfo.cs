using MaximalBastion.Data;
using MaximalBastion.Enemies;

namespace MaximalBastion.UI;

public static class TacticalInfo
{
    public const string ForgeProductionExplanation = "Produces plates during waves.";
    public const string PlatePurchaseExplanation = "Extra plates get pricier until the wave ends.";
    public const string PlateForgeExplanation = "The Forge makes plates during waves.";

    public static IReadOnlyList<TowerStatDisplay> ForgeStats(GeneratorLevelDefinition current,
        GeneratorLevelDefinition? preview = null)
    {
        var next = preview ?? current;
        return
        [
            TowerStatDisplay.Compare("TIME / PLATE", $"{current.ProductionSeconds:0.#}s", $"{next.ProductionSeconds:0.#}s",
                next.ProductionSeconds < current.ProductionSeconds),
            TowerStatDisplay.Compare("CAPACITY", current.Capacity.ToString(), next.Capacity.ToString(),
                next.Capacity > current.Capacity),
            TowerStatDisplay.Compare("PLATE DAMAGE", current.DefenseDamageBonus.ToString("+0%;-0%;+0%"),
                next.DefenseDamageBonus.ToString("+0%;-0%;+0%"), next.DefenseDamageBonus > current.DefenseDamageBonus)
        ];
    }

    public static IReadOnlyList<TowerStatDisplay> PlateStats(EmergencyDefenseDefinition definition, float damageBonus = 0) =>
    [
        new("DAMAGE", $"{definition.Damage * (1f + damageBonus):0.#}"),
        new("PULSES", definition.Charges.ToString()),
        new("AREA", $"{definition.BlastRadius:0.#}"),
        new("PUSH", $"{definition.KnockbackDistance:0.#}"),
        new("SLOW", $"{EnemyInstance.EffectiveSlowFraction(definition.SlowPercent):P0}"),
        new("SLOW TIME", $"{definition.SlowDuration:0.##}s"),
        new("PIERCE", $"{definition.ArmorPierce:0.#}"),
        new("STUN", $"{definition.StunDuration:0.##}s")
    ];
}
