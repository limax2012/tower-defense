using MaximalBastion.Data;
using MaximalBastion.Effects;
using MaximalBastion.Rendering;

namespace MaximalBastion.UI;

/// <summary>Short explanations shared by the first campaign debuff tip and live Intel.</summary>
internal sealed record DebuffInfo(string Name, string Fact, string Detail)
{
    internal string Description { get; } = $"{Fact} {Detail}";

    private static readonly DebuffInfo Slow = new("Slow",
        "Slow cuts an enemy's speed.", "Towers get more time to fire.");
    private static readonly DebuffInfo Burn = new("Burn",
        "Burn deals damage over time.", "It also weakens armor.");
    private static readonly DebuffInfo ArmorBreak = new("Armor Break",
        "Armor Break lowers armor.", "Every tower benefits while it lasts.");
    private static readonly DebuffInfo Expose = new("Expose",
        "Exposed enemies take more damage.", "Focus fire before it wears off.");
    private static readonly DebuffInfo Stun = new("Stun",
        "Stun briefly stops an enemy.", "Towers can still hit it.");

    internal static DebuffInfo ForStatus(StatusType status) => status switch
    {
        StatusType.Slow => Slow,
        StatusType.Burn => Burn,
        StatusType.ArmorBreak => ArmorBreak,
        StatusType.Exposed => Expose,
        StatusType.Stun => Stun,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    internal static DebuffInfo? ForCondition(EnemyCondition condition) => condition switch
    {
        EnemyCondition.Slow => Slow,
        EnemyCondition.Burn => Burn,
        EnemyCondition.ArmorBreak => ArmorBreak,
        EnemyCondition.Exposed => Expose,
        EnemyCondition.Stun => Stun,
        _ => null
    };

    // Intel reserves cells for future upgrades, even when the current shot has no such effect.
    internal static DebuffInfo? ForStat(TowerLevelDefinition level, string label) => label switch
    {
        "SLOW" or "SLOW TIME" when level.SlowPercent > 0 => Slow,
        "BURN" or "BURN TIME" when level.BurnDamagePerSecond > 0 => Burn,
        "BREAK" or "BREAK TIME" when level.ArmorReduction > 0 => ArmorBreak,
        "EXPOSE" or "EXPOSE TIME" when level.ExposePercent > 0 => Expose,
        "STUN" when level.StunDuration > 0 => Stun,
        _ => null
    };
}
