using System.Text.Json;
using MaximalBastion.Core;
using Microsoft.Xna.Framework;

namespace MaximalBastion.Data;

public sealed class GameContent
{
    public required Dictionary<string, TowerDefinition> Towers { get; init; }
    public required Dictionary<string, EnemyDefinition> Enemies { get; init; }
    public required MapDefinition Map { get; init; }
    public required WaveSetDefinition Waves { get; init; }
    public List<WaveDefinition> AdvancedDefenseWaves { get; init; } = new();
    public Dictionary<string, MapDefinition> Maps { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, WaveSetDefinition> WaveSets { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, DifficultyDefinition> Difficulties { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, ChallengeDefinition> Challenges { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public TacticsDefinition Tactics { get; init; } = new();
    public ReleaseNotesCatalog ReleaseNotes { get; init; } = new();
}

public sealed class ReleaseNotesCatalog
{
    public List<ReleaseNoteDefinition> Releases { get; set; } = new();
    public ReleaseNoteDefinition? Latest => Releases.FirstOrDefault(release => release.Date.HasValue);
}

public sealed class ReleaseNoteDefinition
{
    public string Version { get; set; } = "";
    public required DateOnly? Date { get; init; }
    public List<string> Changes { get; set; } = new();
}

public sealed class DifficultyDefinition
{
    public string Id { get; set; } = "hard";
    public string DisplayName { get; set; } = "Hard";
    public string Description { get; set; } = "The original uncompromised defense.";
    public float EnemyHealthMultiplier { get; set; } = 1f;
    public float EnemySpeedMultiplier { get; set; } = 1f;
    public float StartingCreditsMultiplier { get; set; } = 1f;
    public int StartingLives { get; set; } = 20;
    public string Accent { get; set; } = "#EC5062";
    public Color AccentColor => TowerVisualData.ParseColor(Accent);
    public string ModifierSummary =>
        $"ENEMY HP {EnemyHealthMultiplier * 100:0.#}% | SPEED {EnemySpeedMultiplier * 100:0.#}% | " +
        $"START CREDITS {StartingCreditsMultiplier * 100:0.#}% | " +
        $"{StartingLives} {(StartingLives == 1 ? "LIFE" : "LIVES")} | {GameConstants.CampaignWaveCount} WAVES";
}

public static class DifficultyCatalog
{
    public const string DefaultId = "normal";
    public const string LegacyId = "hard";

    private static readonly DifficultyDefinition LegacyDifficulty = new();

    public static DifficultyDefinition Resolve(GameContent content, string? difficultyId)
    {
        var requested = string.IsNullOrWhiteSpace(difficultyId) ? LegacyId : difficultyId;
        if (content.Difficulties.TryGetValue(requested, out var difficulty)) return difficulty;
        if (content.Difficulties.Count > 0) throw new ArgumentException($"Unknown difficulty profile '{requested}'.", nameof(difficultyId));
        return LegacyDifficulty;
    }

    public static int StartingCredits(MapDefinition map, DifficultyDefinition difficulty)
    {
        var baseCredits = map.StartingCredits > 0 ? map.StartingCredits : Core.GameConstants.StartingCredits;
        return Math.Max(0, (int)MathF.Round(baseCredits * difficulty.StartingCreditsMultiplier / 5f) * 5);
    }
}

public sealed class ChallengeDefinition
{
    public string Id { get; set; } = "standard";
    public string DisplayName { get; set; } = "Standard";
    public string MenuLabel { get; set; } = "Standard";
    public string Description { get; set; } = "All towers and tactical reserves are available.";
    public float StartingCreditsMultiplier { get; set; } = 1f;
    public bool TacticalSystemsEnabled { get; set; } = true;
    public bool ProtocolsEnabled { get; set; } = true;
    public bool SellingEnabled { get; set; } = true;
    public bool CounterPressureEnabled { get; set; }
    public float CounterPressureRadius { get; set; } = 118f;
    public float CounterPressureDuration { get; set; } = 1.1f;
    public float CounterPressureInterval { get; set; } = 7.5f;
    public float CounterSupportRadius { get; set; } = 92f;
    public float CounterHasteBonus { get; set; } = 0.12f;
    public float CounterRepairFraction { get; set; } = 0.03f;
    public float CounterShieldFraction { get; set; } = 0.04f;
    public float CounterShieldCapacityFraction { get; set; } = 0.10f;
    public float CounterSuppressionRadius { get; set; } = 148f;
    public float CounterSuppressionDuration { get; set; } = 2.6f;
    public float CounterSuppressionRatePenalty { get; set; } = 0.28f;
    public float CounterSuppressionDamagePenalty { get; set; } = 0.14f;
    public bool IsSandbox { get; set; }
    public List<string> ExcludedTowerIds { get; set; } = new();
    public string Accent { get; set; } = "#2192AA";
    public Color AccentColor => TowerVisualData.ParseColor(Accent);
}

public static class ChallengeCatalog
{
    public const string DefaultId = "standard";
    public const string SignalGauntletId = "close_quarters";
    private static readonly ChallengeDefinition Standard = new();

    public static ChallengeDefinition Resolve(GameContent content, string? challengeId)
    {
        var requested = string.IsNullOrWhiteSpace(challengeId) ? DefaultId : challengeId;
        if (content.Challenges.TryGetValue(requested, out var challenge)) return challenge;
        if (content.Challenges.Count > 0) throw new ArgumentException($"Unknown mode '{requested}'.", nameof(challengeId));
        return Standard;
    }

    public static int StartingCredits(MapDefinition map, DifficultyDefinition difficulty, ChallengeDefinition challenge)
    {
        var baseCredits = DifficultyCatalog.StartingCredits(map, difficulty);
        return Math.Max(0, (int)MathF.Round(baseCredits * challenge.StartingCreditsMultiplier / 5f) * 5);
    }
}

public sealed class TacticsDefinition
{
    public EmergencyDefenseDefinition EmergencyDefense { get; set; } = new();
    public GeneratorDefinition Generator { get; set; } = new();
}

public sealed class EmergencyDefenseDefinition
{
    public string Id { get; set; } = "pulse_plate";
    public string DisplayName { get; set; } = "Pulse Plate";
    public int PurchaseCost { get; set; } = 60;
    public int DirectPurchaseCostIncrease { get; set; } = 15;
    public int StartingInventory { get; set; } = 1;
    public int MaximumActive { get; set; } = 16;
    public int Charges { get; set; } = 2;
    public float Damage { get; set; } = 38;
    public float BlastRadius { get; set; } = 52;
    public float TriggerRadius { get; set; } = 22;
    public float ArmTime { get; set; } = 0.2f;
    public float TriggerCooldown { get; set; } = 0.12f;
    public float StunDuration { get; set; } = 0.35f;
    public float SlowPercent { get; set; } = 0.30f;
    public float SlowDuration { get; set; } = 1.5f;
    public float KnockbackDistance { get; set; } = 28;
    public float KnockbackGraceSeconds { get; set; } = 0.75f;
    public float EliteKnockbackMultiplier { get; set; } = 0.60f;
    public float BossKnockbackMultiplier { get; set; } = 0.25f;
    public float ArmorPierce { get; set; } = 2;
    public float PlacementRoadTolerance { get; set; } = 4;
    public float MinimumSpacing { get; set; } = 28;
    public float EndpointClearance { get; set; } = 48;
    public TowerVisualData Visual { get; set; } = new() { Shape = "diamond", Primary = "#E8B637", Accent = "#EC5062", Radius = 13, Marks = 2, Ring = true };
}

public sealed class GeneratorDefinition
{
    public string Id { get; set; } = "charge_forge";
    public string DisplayName { get; set; } = "Plate Forge";
    public int PurchaseCost { get; set; } = 320;
    public TowerVisualData Visual { get; set; } = new() { Shape = "hexagon", Primary = "#2AC275", Accent = "#E8B637", Radius = 22, Marks = 3, Ring = true };
    public List<GeneratorLevelDefinition> Levels { get; set; } =
    [
        new() { ProductionSeconds = 34, Capacity = 3, DefenseDamageBonus = 0, UpgradeCost = 180 },
        new() { ProductionSeconds = 26, Capacity = 4, DefenseDamageBonus = 0.15f, UpgradeCost = 250 },
        new() { ProductionSeconds = 20, Capacity = 5, DefenseDamageBonus = 0.30f }
    ];
}

public sealed class GeneratorLevelDefinition
{
    public float ProductionSeconds { get; set; }
    public int Capacity { get; set; }
    public float DefenseDamageBonus { get; set; }
    public int? UpgradeCost { get; set; }
}

public sealed class TowerDefinition
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Role { get; set; } = "";
    public string Behavior { get; set; } = "single_projectile";
    public int PurchaseCost { get; set; }
    public string DefaultTargetMode { get; set; } = "First";
    public TowerVisualData Visual { get; set; } = new();
    public TowerProtocolDefinition Protocol { get; set; } = new();
    public List<TowerLevelDefinition> Levels { get; set; } = new();
    public List<TowerDoctrineDefinition> Tier2Doctrines { get; set; } = new();
    public List<TowerSpecializationDefinition> Specializations { get; set; } = new();
    public TowerApexDefinition? Apex { get; set; }
}

public sealed class TowerApexDefinition
{
    public int UpgradeCost { get; set; }
    public float DamageMultiplier { get; set; } = 1f;
    public float AttackSpeedMultiplier { get; set; } = 1f;
    public float RangeMultiplier { get; set; } = 1f;
    public float ProjectileSpeedMultiplier { get; set; } = 1f;
    public float UtilityMultiplier { get; set; } = 1f;
}

public sealed class TowerProtocolDefinition
{
    public string DisplayName { get; set; } = "Overdrive";
    public string Summary { get; set; } = "Temporarily increases attack speed.";
    public float DurationSeconds { get; set; } = GameConstants.OverdriveDurationSeconds;
    public float CooldownSeconds { get; set; } = GameConstants.OverdriveCooldownSeconds;
    public float AttackSpeedBonus { get; set; } = GameConstants.OverdriveAttackSpeedBonus;
    public float DamageBonus { get; set; }
    public float RangeBonus { get; set; }
    public float ArmorPierceBonus { get; set; }
    public float AuraAttackSpeedBonus { get; set; }
    public float AuraRangeBonus { get; set; }
    public string AutoTriggerMode { get; set; } = ProtocolAutoTriggerModes.Coverage;
    public int AutoTriggerCount { get; set; } = 4;
    public int AutoTriggerTargetCount { get; set; }
    public bool FireOnActivation { get; set; }
    public float BurstRadius { get; set; }
    public float BurstDamage { get; set; }
    public string BurstStatus { get; set; } = "";
    public float BurstStatusMagnitude { get; set; }
    public float BurstStatusDuration { get; set; }
}

public static class ProtocolAutoTriggerModes
{
    public const string Coverage = "coverage";
    public const string ProtocolArea = "protocol_area";
    public const string PriorityTargets = "priority_targets";
    public const string DenseCluster = "dense_cluster";
    public const string EngagedRecipients = "engaged_recipients";

    public static string Normalize(string? mode) => mode?.Trim().ToLowerInvariant() switch
    {
        ProtocolArea => ProtocolArea,
        PriorityTargets => PriorityTargets,
        DenseCluster => DenseCluster,
        EngagedRecipients => EngagedRecipients,
        _ => Coverage
    };

    public static bool IsKnown(string? mode) => string.IsNullOrWhiteSpace(mode) || mode.Trim().ToLowerInvariant() is
        Coverage or ProtocolArea or PriorityTargets or DenseCluster or EngagedRecipients;
}

public sealed class TowerSpecializationDefinition
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string ShortLabel { get; set; } = "";
    public string Summary { get; set; } = "";
    public int UpgradeCost { get; set; }
    public TowerLevelDefinition Level { get; set; } = new();
}

public sealed class TowerDoctrineDefinition
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string ShortLabel { get; set; } = "";
    public string Summary { get; set; } = "";
    public int UpgradeCost { get; set; }
    public float DamageMultiplier { get; set; } = 1f;
    public float AttackSpeedMultiplier { get; set; } = 1f;
    public float RangeMultiplier { get; set; } = 1f;
    public float UtilityMultiplier { get; set; } = 1f;
    public int PelletCountBonus { get; set; }
    public int ChainCountBonus { get; set; }
    public int SplashTargetLimitBonus { get; set; }
}

public sealed class TowerLevelDefinition
{
    public float Range { get; set; }
    public float Damage { get; set; }
    public float AttacksPerSecond { get; set; }
    public float ProjectileSpeed { get; set; }
    public int? UpgradeCost { get; set; }
    public int PelletCount { get; set; } = 1;
    public float PelletSpreadDegrees { get; set; }
    public float SplashRadius { get; set; }
    public int SplashTargetLimit { get; set; }
    public bool HomingSplash { get; set; }
    public float RicochetRange { get; set; }
    public float RicochetDamageMultiplier { get; set; }
    public int ChainCount { get; set; }
    public float ChainDamage { get; set; }
    public float ChainRange { get; set; }
    public float SlowPercent { get; set; }
    public float SlowDuration { get; set; }
    public float BurnDamagePerSecond { get; set; }
    public float BurnDuration { get; set; }
    public float BurnTickInterval { get; set; } = 0.5f;
    public float ArmorPierce { get; set; }
    public float ArmorReduction { get; set; }
    public float ArmorReductionDuration { get; set; }
    public float PriorityDamageMultiplier { get; set; } = 1f;
    public float ExposePercent { get; set; }
    public float ExposeDuration { get; set; }
    public float StunDuration { get; set; }
    public float AuraRange { get; set; }
    public float AuraAttackSpeedBonus { get; set; }
    public float AuraRangeBonus { get; set; }
    public bool IgnoreShield { get; set; }

    public TowerLevelDefinition WithDoctrine(TowerDoctrineDefinition? doctrine)
    {
        if (doctrine is null) return this;
        var damage = MathF.Max(0.01f, doctrine.DamageMultiplier);
        var rate = MathF.Max(0.01f, doctrine.AttackSpeedMultiplier);
        var range = MathF.Max(0.01f, doctrine.RangeMultiplier);
        var utility = MathF.Max(0.01f, doctrine.UtilityMultiplier);
        return new TowerLevelDefinition
        {
            Range = Range * range,
            Damage = Damage * damage,
            AttacksPerSecond = AttacksPerSecond * rate,
            ProjectileSpeed = ProjectileSpeed,
            UpgradeCost = UpgradeCost,
            PelletCount = Math.Max(1, PelletCount + doctrine.PelletCountBonus),
            PelletSpreadDegrees = PelletSpreadDegrees,
            SplashRadius = SplashRadius * utility,
            SplashTargetLimit = Math.Max(0, SplashTargetLimit + doctrine.SplashTargetLimitBonus),
            HomingSplash = HomingSplash,
            RicochetRange = RicochetRange * utility,
            RicochetDamageMultiplier = RicochetDamageMultiplier,
            ChainCount = Math.Max(0, ChainCount + doctrine.ChainCountBonus),
            ChainDamage = ChainDamage * damage,
            ChainRange = ChainRange * range,
            SlowPercent = SlowPercent * utility,
            SlowDuration = SlowDuration * utility,
            BurnDamagePerSecond = BurnDamagePerSecond * damage,
            BurnDuration = BurnDuration * utility,
            BurnTickInterval = BurnTickInterval,
            ArmorPierce = ArmorPierce * utility,
            ArmorReduction = ArmorReduction * utility,
            ArmorReductionDuration = ArmorReductionDuration * utility,
            PriorityDamageMultiplier = PriorityDamageMultiplier,
            ExposePercent = ExposePercent * utility,
            ExposeDuration = ExposeDuration * utility,
            StunDuration = StunDuration * utility,
            AuraRange = AuraRange * range,
            AuraAttackSpeedBonus = AuraAttackSpeedBonus * utility,
            AuraRangeBonus = AuraRangeBonus * utility,
            IgnoreShield = IgnoreShield
        };
    }

    public TowerLevelDefinition WithApex(TowerApexDefinition? apex)
    {
        if (apex is null) return this;
        var damage = MathF.Max(0.01f, apex.DamageMultiplier);
        var rate = MathF.Max(0.01f, apex.AttackSpeedMultiplier);
        var range = MathF.Max(0.01f, apex.RangeMultiplier);
        var projectileSpeed = MathF.Max(0.01f, apex.ProjectileSpeedMultiplier);
        var utility = MathF.Max(0.01f, apex.UtilityMultiplier);
        return new TowerLevelDefinition
        {
            Range = Range * range,
            Damage = Damage * damage,
            AttacksPerSecond = AttacksPerSecond * rate,
            ProjectileSpeed = ProjectileSpeed * projectileSpeed,
            PelletCount = PelletCount,
            PelletSpreadDegrees = PelletSpreadDegrees,
            SplashRadius = SplashRadius * utility,
            SplashTargetLimit = SplashTargetLimit,
            HomingSplash = HomingSplash,
            RicochetRange = RicochetRange * utility,
            RicochetDamageMultiplier = MathF.Min(1f, RicochetDamageMultiplier * utility),
            ChainCount = ChainCount,
            ChainDamage = ChainDamage * damage,
            ChainRange = ChainRange * range,
            SlowPercent = MathF.Min(0.75f, SlowPercent * utility),
            SlowDuration = SlowDuration * utility,
            BurnDamagePerSecond = BurnDamagePerSecond * damage,
            BurnDuration = BurnDuration * utility,
            BurnTickInterval = BurnTickInterval,
            ArmorPierce = ArmorPierce * utility,
            ArmorReduction = ArmorReduction * utility,
            ArmorReductionDuration = ArmorReductionDuration * utility,
            PriorityDamageMultiplier = PriorityDamageMultiplier,
            ExposePercent = MathF.Min(0.50f, ExposePercent * utility),
            ExposeDuration = ExposeDuration * utility,
            StunDuration = MathF.Min(1.5f, StunDuration * utility),
            AuraRange = AuraRange * range,
            AuraAttackSpeedBonus = AuraAttackSpeedBonus * utility,
            AuraRangeBonus = AuraRangeBonus * utility,
            IgnoreShield = IgnoreShield
        };
    }
}

public sealed class TowerVisualData
{
    public string Shape { get; set; } = "circle";
    public string Primary { get; set; } = "#FFFFFF";
    public string Accent { get; set; } = "#FFFFFF";
    public int Radius { get; set; } = 18;
    public int Marks { get; set; }
    public bool Ring { get; set; }

    public Color PrimaryColor => ParseColor(Primary);
    public Color AccentColor => ParseColor(Accent);

    public static Color ParseColor(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return Color.White;
        var hex = value.Trim().TrimStart('#');
        if (hex.Length == 6 && uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var rgb))
            return new Color((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return Color.White;
    }
}

public sealed class EnemyDefinition
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public float MaxHealth { get; set; }
    public float Speed { get; set; }
    public int Reward { get; set; }
    public int LivesLost { get; set; } = 1;
    public float Armor { get; set; }
    public float Shield { get; set; }
    public float RegenerationPerSecond { get; set; }
    public EnemyVisualData Visual { get; set; } = new();
}

public sealed class EnemyVisualData
{
    public string Shape { get; set; } = "circle";
    public string Primary { get; set; } = "#FFFFFF";
    public string Accent { get; set; } = "#FFFFFF";
    public int Radius { get; set; } = 14;
    public int Marks { get; set; }
    public bool Ring { get; set; }

    public Color PrimaryColor => TowerVisualData.ParseColor(Primary);
    public Color AccentColor => TowerVisualData.ParseColor(Accent);
}

public sealed class MapDefinition
{
    public int SchemaVersion { get; set; } = 1;
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Description { get; set; } = "A balanced tactical arena.";
    public LogicalSizeData LogicalSize { get; set; } = new();
    public BackgroundData Background { get; set; } = new();
    public PathVisualData PathVisual { get; set; } = new();
    public PointData Spawn { get; set; } = new();
    public PointData Goal { get; set; } = new();
    public int PathWidth { get; set; } = 56;
    public List<PointData> Path { get; set; } = new();
    public List<RectangleData> BuildableRegions { get; set; } = new();
    public List<RectangleData> RestrictedRegions { get; set; } = new();
    public List<PowerNodeData> PowerNodes { get; set; } = new();
    public string WaveSet { get; set; } = "";
    public int StartingLives { get; set; } = 20;
    public int StartingCredits { get; set; } = 300;
}

public sealed class PathVisualData
{
    public string Style { get; set; } = "road";
    public string Base { get; set; } = "#384E65";
    public string Accent { get; set; } = "#E8B637";
    public string Secondary { get; set; } = "#2192AA";
    public Color BaseColor => TowerVisualData.ParseColor(Base);
    public Color AccentColor => TowerVisualData.ParseColor(Accent);
    public Color SecondaryColor => TowerVisualData.ParseColor(Secondary);
}

public sealed class PowerNodeData
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "Surge Node";
    public PointData Position { get; set; } = new();
    public float Radius { get; set; } = 80;
    public float AttackSpeedBonus { get; set; }
    public float RangeBonus { get; set; }
    public float DamageBonus { get; set; }
    public float ArmorPierceBonus { get; set; }
    public string Color { get; set; } = "#2192AA";
    public Color NodeColor => TowerVisualData.ParseColor(Color);
}

public sealed class LogicalSizeData
{
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 720;
}

public sealed class BackgroundData
{
    public string Base { get; set; } = "#152D36";
    public string Accent { get; set; } = "#254A57";
    public string Motif { get; set; } = "none";
    public Color BaseColor => TowerVisualData.ParseColor(Base);
    public Color AccentColor => TowerVisualData.ParseColor(Accent);
}

public sealed class PointData
{
    public float X { get; set; }
    public float Y { get; set; }
    public Vector2 ToVector2() => new(X, Y);
}

public sealed class RectangleData
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public Rectangle ToRectangle() => new(X, Y, Width, Height);
}

public sealed class WaveSetDefinition
{
    public int SchemaVersion { get; set; } = 1;
    public string Id { get; set; } = "";
    public string MapId { get; set; } = "";
    public List<WaveDefinition> Waves { get; set; } = new();
}

public sealed class WaveDefinition
{
    public int Number { get; set; }
    public string Archetype { get; set; } = "Standard";
    public string Briefing { get; set; } = "";
    public float HealthMultiplier { get; set; } = 1f;
    public float SpeedMultiplier { get; set; } = 1f;
    public List<WaveGroupDefinition> Groups { get; set; } = new();
}

public sealed class WaveGroupDefinition
{
    public string EnemyId { get; set; } = "";
    public string Rank { get; set; } = "Standard";
    public int Count { get; set; }
    public float SpawnInterval { get; set; } = 1f;
    public float DelayBefore { get; set; }
}

public static class ContentJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };
}
