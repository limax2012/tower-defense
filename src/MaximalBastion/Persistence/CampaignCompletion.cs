using System.Collections.Immutable;

namespace MaximalBastion.Persistence;

/// <summary>Career evidence frozen after the final campaign reward, independent of later defenses.</summary>
public sealed record CampaignCompletion
{
    public required bool IsCoOp { get; init; }
    public required int Lives { get; init; }
    public required int Leaks { get; init; }
    public required int CreditsRemaining { get; init; }
    public required int EarlyCallCredits { get; init; }
    public required float DefenseSeconds { get; init; }
    public required int ProtocolActivations { get; init; }
    public required int PlateKills { get; init; }
    public required int ForgedCharges { get; init; }
    public required bool DeployedPlate { get; init; }
    public required bool BoughtForge { get; init; }
    public required bool SoldTower { get; init; }
    public required bool UpgradedTower { get; init; }
    public required ImmutableArray<string> PurchasedTypes { get; init; }
    public required ImmutableArray<CampaignTower>? FinalTowers { get; init; }

    internal static CampaignCompletion Capture(GameSession session) => new()
    {
        IsCoOp = session.IsCoOp,
        Lives = session.Economy.Lives,
        Leaks = session.Economy.EscapedEnemies,
        CreditsRemaining = session.Economy.Credits,
        EarlyCallCredits = session.Economy.EarlyStartCreditsEarned,
        DefenseSeconds = session.Statistics.SimulatedSeconds,
        ProtocolActivations = session.Statistics.ProtocolActivations,
        PlateKills = session.Statistics.EmergencyKills,
        ForgedCharges = session.Statistics.GeneratedCharges,
        DeployedPlate = session.Statistics.EmergencyDeployments > 0,
        BoughtForge = session.Statistics.GeneratorPurchases > 0,
        SoldTower = session.Statistics.Towers.Any(t => t.Sales > 0),
        UpgradedTower = session.Statistics.Towers.Any(t => t.Upgrades > 0),
        PurchasedTypes = session.Statistics.Towers.Where(t => t.Purchases > 0)
            .Select(t => t.TowerId).Order(StringComparer.Ordinal).ToImmutableArray(),
        FinalTowers = session.Towers.Select(t => new CampaignTower(
            t.Definition.Id, t.DoctrineId, t.SpecializationId, t.IsApex)).ToImmutableArray()
    };

    // A terminal victory is itself evidence of the clear. An Endless defeat alone
    // cannot establish the earlier balance, time, or tower choices.
    internal static CampaignCompletion? ForHistory(RunHistoryEntry entry) =>
        entry.CampaignClear ?? (!entry.Victory ? null : new CampaignCompletion
        {
            IsCoOp = entry.IsCoOp,
            Lives = entry.Lives,
            Leaks = entry.Leaks,
            CreditsRemaining = entry.CreditsRemaining,
            EarlyCallCredits = entry.EarlyCallCredits,
            DefenseSeconds = entry.DefenseSeconds,
            ProtocolActivations = entry.ProtocolActivations,
            PlateKills = entry.PlateKills,
            ForgedCharges = entry.ForgedCharges,
            DeployedPlate = entry.PlateDeployments > 0,
            BoughtForge = entry.ForgePurchases > 0,
            SoldTower = entry.Towers.Any(t => t.Sales > 0),
            UpgradedTower = entry.Towers.Any(t => t.Upgrades > 0),
            PurchasedTypes = entry.Towers.Where(t => t.Purchases > 0)
                .Select(t => t.TowerId).Distinct(StringComparer.OrdinalIgnoreCase).ToImmutableArray(),
            FinalTowers = entry.FinalLayout?.Towers.Select(CampaignTower.FromHistory).ToImmutableArray()
        });

    internal bool IsValid() =>
        Lives >= 0 && Leaks >= 0 && CreditsRemaining >= 0 && EarlyCallCredits >= 0 &&
        float.IsFinite(DefenseSeconds) && DefenseSeconds >= 0 &&
        ProtocolActivations >= 0 && PlateKills >= 0 && ForgedCharges >= 0 &&
        !PurchasedTypes.IsDefault && PurchasedTypes.Length <= 128 && PurchasedTypes.All(ValidId) &&
        PurchasedTypes.Distinct(StringComparer.OrdinalIgnoreCase).Count() == PurchasedTypes.Length &&
        (FinalTowers is null || FinalTowers is { IsDefault: false, Length: <= 1024 } towers &&
            towers.All(ValidTower));

    internal static bool ValidTower(CampaignTower tower) =>
        tower is not null && ValidId(tower.DefinitionId) &&
        (tower.DoctrineId is null || ValidId(tower.DoctrineId)) &&
        (tower.SpecializationId is null || ValidId(tower.SpecializationId)) &&
        (!tower.IsApex || tower.SpecializationId is not null);

    internal void ValidateCheckpoint(bool cleared, bool victoryOrEndless)
    {
        if (!cleared || !victoryOrEndless || Lives <= 0 || FinalTowers is null || !IsValid())
            throw new InvalidDataException("Invalid campaign completion in checkpoint.");
    }

    private static bool ValidId(string? id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 128;
}

public sealed record CampaignTower(string DefinitionId, string? DoctrineId, string? SpecializationId, bool IsApex)
{
    internal static CampaignTower FromHistory(TowerSaveData tower) =>
        new(tower.DefinitionId, tower.DoctrineId, tower.SpecializationId, tower.IsApex);
}
