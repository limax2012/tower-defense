using MaximalBastion;
using MaximalBastion.Analytics;
using MaximalBastion.Audio;
using MaximalBastion.Combat;
using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Diagnostics;
using MaximalBastion.Economy;
using MaximalBastion.Effects;
using MaximalBastion.Enemies;
using MaximalBastion.Maps;
using MaximalBastion.Multiplayer;
using MaximalBastion.Persistence;
using MaximalBastion.Rendering;
using MaximalBastion.Simulation;
using MaximalBastion.Towers;
using MaximalBastion.Tactics;
using MaximalBastion.UI;
using MaximalBastion.Waves;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System.Text.Json;
using System.Text.Json.Nodes;
using EconomyService = MaximalBastion.Economy.Economy;

namespace MaximalBastion.Tests;

internal static class Program
{
    private static void ProductStorageMigrationTest()
    {
        var root = Path.Combine(Path.GetTempPath(), "MaximalBastionMigration-" + Guid.NewGuid());
        var source = Path.Combine(root, "source");
        var destination = Path.Combine(root, "destination");
        try
        {
            Directory.CreateDirectory(Path.Combine(source, "Saves"));
            Directory.CreateDirectory(destination);
            File.WriteAllText(Path.Combine(source, "Saves", "slot-1.json"), "checkpoint");
            File.WriteAllText(Path.Combine(source, "Saves", "slot-1.json.bak"), "backup");
            File.WriteAllText(Path.Combine(source, "settings.json"), "old settings");
            File.WriteAllText(Path.Combine(destination, "settings.json"), "current settings");
            File.WriteAllText(Path.Combine(source, "unrelated.log"), "log");
            ProductStorageMigration.CopyFromLegacy(source, destination);
            if (File.ReadAllText(Path.Combine(destination, "Saves", "slot-1.json")) != "checkpoint" ||
                File.ReadAllText(Path.Combine(destination, "Saves", "slot-1.json.bak")) != "backup" ||
                File.ReadAllText(Path.Combine(destination, "settings.json")) != "current settings" ||
                File.Exists(Path.Combine(destination, "unrelated.log")))
                throw new Exception("Migration must preserve saves, backups, and newer settings.");
            File.Delete(Path.Combine(destination, "Saves", "slot-1.json"));
            ProductStorageMigration.CopyFromLegacy(source, destination);
            if (File.Exists(Path.Combine(destination, "Saves", "slot-1.json")) ||
                !File.Exists(Path.Combine(source, "Saves", "slot-1.json")))
                throw new Exception("Migration must leave the source intact without restoring deleted saves.");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0].Equals("--export-audio-cores", StringComparison.OrdinalIgnoreCase))
            return AudioVerificationCli.ExportCores(args);

        if (args.Length > 0 && args[0].Equals("--verify-audio", StringComparison.OrdinalIgnoreCase))
            return AudioVerificationCli.Run(args);

        if (args.Any(x => x.StartsWith("--planner", StringComparison.OrdinalIgnoreCase)))
            return PlannerCli.Run(new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load(), args);

        if (args.Any(x => x.Equals("--simulate", StringComparison.OrdinalIgnoreCase) ||
                          x.Equals("--simulate-full", StringComparison.OrdinalIgnoreCase) ||
                          x.Equals("--optimize-strategy", StringComparison.OrdinalIgnoreCase)))
        {
            var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
            return SimulationCli.Run(new ContentLoader(root).Load(), args, args.Any(x => x.Equals("--simulate-full", StringComparison.OrdinalIgnoreCase)));
        }

        if (args.Length > 0 && args.Any(x => x.Equals("--balance", StringComparison.OrdinalIgnoreCase)))
        {
            var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
            BalanceSimulation.Run(new ContentLoader(root).Load());
            return 0;
        }

        var tests = new (string Name, Action Test)[]
        {
            ("fixed gameplay cadence and frame pacing", SimulationCadenceTests.Run),
            ("wave checkpoints and retry", WaveCheckpointTests.Run),
            ("campaign and Endless accomplishments", CampaignProgressionTests.Run),
            ("planner checkpoint and replay", PlannerAdapterTests.Run),
            ("authenticated visual trace playback", PlanningTracePlayerTests.Run),
            ("strategy replay export options", StrategyReplayOptionsTests.Run),
            ("autoplayer command dispatch", AutoPlayerCommandTests.Run),
            ("planner candidates and scenarios", PlanningCandidateTests.Run),
            ("planner finite competence puzzles", PlanningCompetenceTests.Run),
            ("planner frontier and backtracking", PlannerSearchTests.Run),
            ("planner joint Apex allocations", ApexAllocationSearchTests.Run),
            ("planner tactical forecasts", TacticalForecastTests.Run),
            ("fixed tactical segment schedules", TacticalSegmentRunnerTests.Run),
            ("planner selectable threat focus", SelectableThreatFocusTests.Run),
            ("Cinderworks campaign and standing Endless calibration", CinderworksCalibrationTests.Run),
            ("planner ordered layout allocation", LayoutBlueprintTests.Run),
            ("planner layout campaign alternatives", LayoutCampaignRunnerTests.Run),
            ("planner campaign to Endless continuation", EndlessLayoutContinuationTests.Run),
            ("Helix Bastion Signal campaign certificate", HelixCalibrationTests.Run),
            ("history layout import", HistoryLayoutImportTests.Run),
            ("Prism Bastion Signal campaign certificate", PrismCalibrationTests.Run),
            ("Rainline Bastion Signal campaign and Endless certificate", RainlineCalibrationTests.Run),
            ("content counts", ContentCounts),
            ("mobile shared-engine bridge", MobileControllerTests.Run),
            ("release identity and notes", ReleaseIdentityAndNotes),
            ("high-resolution viewport", HighResolutionViewport),
            ("window focus input suppression", InputFocusTests.Run),
            ("Windows native window focus", WindowInputFocusTests.Run),
            ("persistent display and audio settings", PersistentUserSettings),
            ("product storage migration", ProductStorageMigrationTest),
            ("procedural audio mastering", ProceduralAudioMastering),
            ("interface audio navigation", UiAudioFeedbackTests.Run),
            ("layered sound bank and voice budgets", SoundscapeTests.Run),
            ("Protocol activation signal reference", ProtocolReferenceTests.Run),
            ("audio mix priorities and lifecycle", AudioMixTests.Run),
            ("combat audio event timing", CombatAudioEventTests.Run),
            ("browser one-shot audio parameters", BrowserOneShotAudioParameters),
            ("gameplay music shuffle bag", GameplayMusicShuffleBag),
            ("crash report fallback", CrashReportFallback),
            ("tactical color palette", TacticalColorPalette),
            ("map roster and power nodes", MapRosterAndPowerNodes),
            ("difficulty profiles and persistence", DifficultyProfilesAndPersistence),
            ("challenge directives and persistence", ChallengeDirectivesAndPersistence),
            ("Signal Gauntlet disruption", SignalGauntletDisruption),
            ("live Beacon support presentation", BeaconSupportTests.Run),
            ("sandbox tower laboratory", SandboxTowerLaboratory),
            ("sandbox selected Protocol isolation", SandboxSelectedProtocolIsolation),
            ("tower sell keyboard shortcuts", TowerSellKeyboardShortcuts),
            ("sandbox pulse plates", SandboxPulsePlates),
            ("profile matrix state reconstruction", ProfileMatrixStateReconstruction),
            ("power node tower intel", PowerNodeTowerIntel),
            ("pause control flow", PauseControlFlow),
            ("opening wave balance", OpeningWaveBalance),
            ("path progress", PathProgress),
            ("target modes", TargetModes),
            ("damage and armor", DamageAndArmor),
            ("damage over time floor", DamageOverTimeFloor),
            ("ember piercing burn", EmberPiercingBurn),
            ("status effects", StatusEffects),
            ("shared slow strength and duration", SlowStatusTests.Run),
            ("burn selection by armor-adjusted damage", BurnSelectionTests.Run),
            ("effective slow display", EffectiveSlowDisplayTests.Run),
            ("enemy breach display", EnemyBreachDisplayTests.Run),
            ("enemy readability and local transitions", EnemyReadabilityTests.Run),
            ("enemy health-hit presentation", EnemyHitPresentationTests.Run),
            ("enemy short-circuit presentation", EnemyStunPresentationTests.Run),
            ("enemy material lifecycle and world particles", EnemyMaterialTimelineTests.Run),
            ("planted enemy contacts and corner gait", EnemyLocomotionTests.Run),
            ("effect budget", EffectBudget),
            ("elite and boss ranks", EliteAndBossRanks),
            ("supported enemy rank roster", EnemyRosterTests.Run),
            ("enemy rank artwork and footprints", EnemyRankArtTests.Run),
            ("economy", EconomyRules),
            ("late campaign income steps", LateCampaignIncomeSteps),
            ("placement rules", PlacementRules),
            ("wave final group", WaveFinalGroup),
            ("endless wave continuation", EndlessWaveContinuation),
            ("early wave call reward", EarlyWaveCallReward),
            ("mixed wave composition", MixedWaveComposition),
            ("final campaign act pressure curve", FinalCampaignActPressureCurve),
            ("arc relay chain", ArcRelayChain),
            ("tower attack appearance lifecycle", TowerAttackAppearanceLifecycle),
            ("frost area control", FrostAreaControl),
            ("needle rapid ricochet", NeedleRapidRicochet),
            ("breaker breach punch through", BreakerBreachPunchThrough),
            ("mortar predictive aim", MortarPredictiveAim),
            ("economy telemetry", EconomyTelemetry),
            ("run statistics", RunStatistics),
            ("deep-run telemetry saturation", DeepRunTelemetrySaturation),
            ("sold tower utility persistence", SoldTowerUtilityPersistence),
            ("defeat field inspection", DefeatFieldInspection),
            ("co-op shared control commands", CoOpOwnershipCommands),
            ("network deterministic commands", NetworkDeterministicCommands),
            ("co-op command history bounds", CoOpCommandHistoryBounds),
            ("co-op buffered jitter commands", CoOpBufferedJitterCommands),
            ("co-op active state snapshot", CoOpActiveStateSnapshot),
            ("co-op granted shield reconstruction", CoOpGrantedShieldReconstruction),
            ("co-op tower path reconstruction", CoOpTowerPathReconstruction),
            ("co-op tactical state reconstruction", CoOpTacticalStateReconstruction),
            ("co-op malformed snapshot rejection", CoOpMalformedSnapshotRejection),
            ("co-op checksum coverage", CoOpChecksumCoverage),
            ("retained burn network snapshots", BurnSnapshotTests.Run),
            ("co-op reconnect combat soak", CoOpReconnectCombatSoak),
            ("co-op wave ready", CoOpWaveReady),
            ("co-op cursor presence", CoOpCursorPresence),
            ("online co-op transport", CoOpLoopbackTransport),
            ("online co-op framing bounds", CoOpFramingBounds),
            ("online co-op heartbeat", CoOpHeartbeat),
            ("online co-op reconnect transport", CoOpReconnectTransport),
            ("co-op invalid code", CoOpInvalidCode),
            ("co-op incompatible build", CoOpIncompatibleBuild),
            ("build fingerprint content coverage", BuildFingerprintContentCoverage),
            ("content identity validation", ContentIdentityValidation),
            ("online endpoint parsing", OnlineEndpointParsing),
            ("tower information", TowerInformation),
            ("tower stat reference", TowerStatReference),
            ("tower tier two doctrines", TowerTierTwoDoctrines),
            ("balance benchmark doctrine coverage", BalanceBenchmarkDoctrineCoverage),
            ("tower specializations", TowerSpecializations),
            ("endless Apex upgrades", EndlessApexUpgrades),
            ("tower overdrive", TowerOverdrive),
            ("authored tower protocols", AuthoredTowerProtocols),
            ("Shard Fan activation volley", ShardFanActivationVolley),
            ("emergency pulse plates", EmergencyPulsePlates),
            ("plate forge production", ChargeForgeProduction),
            ("checkpoint round trip", CheckpointRoundTrip),
            ("independent solo and co-op save slots", IndependentSaveSlots),
            ("double-click checkpoint loading", DoubleClickCheckpointLoading),
            ("save slot recovery backup", SaveSlotRecoveryBackup),
            ("persistent run history", PersistentRunHistory),
            ("career medals and records", CareerMedalsAndRecords),
            ("strategy artifact round trip", StrategyArtifactRoundTrip),
            ("single-wave checkpoint simulation", SingleWaveCheckpointSimulation),
            ("deterministic checkpoint beam search", DeterministicCheckpointBeamSearch),
            ("deterministic campaign candidate family", DeterministicCampaignCandidateFamily),
            ("campaign failure ranking", CampaignFailureRanking),
            ("campaign partial beam broadening", CampaignPartialBeamBroadening),
            ("campaign full beam stops broadening", CampaignFullBeamStopsBroadening),
            ("multi-wave campaign search artifacts", MultiWaveCampaignSearchArtifacts),
            ("compact campaign search trace", CompactCampaignSearchTrace),
            ("campaign search retry frontier", CampaignSearchRetryFrontier),
            ("campaign search backtrack recovery", CampaignSearchBacktrackRecovery),
            ("campaign search completion", CampaignSearchCompletion),
            ("headless simulation deterministic", HeadlessSimulationDeterministic),
            ("pulse plate deployment telemetry", PulsePlateDeploymentTelemetry),
            ("experienced sale limits", ExperiencedSaleLimits),
            ("simulation footprint hold", SimulationFootprintHold),
            ("forced build completion summary", ForcedBuildCompletionSummary),
            ("simulation campaign default", SimulationCampaignDefault)
        };

        var failed = 0;
        foreach (var test in tests)
        {
            try
            {
                test.Test();
                Console.WriteLine($"PASS {test.Name}");
            }
            catch (Exception exception)
            {
                failed++;
                Console.Error.WriteLine($"FAIL {test.Name}: {exception.Message}");
            }
        }
        Console.WriteLine($"{tests.Length - failed}/{tests.Length} tests passed");
        return failed == 0 ? 0 : 1;
    }

    private static void SimulationCampaignDefault()
    {
        Check.Equal(20, SimulationCli.ResolveMaximumWave(["--simulate-full"], 20), "default simulation wave cap");
        Check.Equal(30, SimulationCli.ResolveMaximumWave(["--simulate-full", "--max-wave", "30"], 20), "explicit full-campaign wave cap");
        Check.Equal(1, SimulationCli.ResolveMaximumWave(["--simulate", "--max-wave=0"], 20), "minimum explicit wave cap");
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        var defaultDifficulties = SimulationCli.ResolveDifficulties(null, content);
        Check.Equal(1, defaultDifficulties.Count, "simulation defaults to one difficulty");
        Check.Equal(DifficultyCatalog.LegacyId, defaultDifficulties[0], "simulation retains normal default");
        var allDifficulties = SimulationCli.ResolveDifficulties("all", content);
        Check.Equal(content.Difficulties.Count, allDifficulties.Count, "simulation can sweep every difficulty");
        Check.True(allDifficulties.Distinct(StringComparer.OrdinalIgnoreCase).Count() == content.Difficulties.Count,
            "difficulty sweep contains each profile once");
        Check.True(allDifficulties.SequenceEqual(content.Difficulties.Values.Select(x => x.Id), StringComparer.OrdinalIgnoreCase),
            "difficulty sweep follows the authored menu order");
        var defaultChallenges = SimulationCli.ResolveChallenges(null, content);
        Check.Equal(1, defaultChallenges.Count, "simulation defaults to one challenge directive");
        Check.Equal(ChallengeCatalog.DefaultId, defaultChallenges[0], "simulation retains standard directive default");
        var allChallenges = SimulationCli.ResolveChallenges("all", content);
        var simulatedChallenges = content.Challenges.Values.Where(x => !x.IsSandbox).Select(x => x.Id).ToArray();
        Check.Equal(simulatedChallenges.Length, allChallenges.Count, "simulation excludes the non-competitive sandbox");
        Check.True(allChallenges.SequenceEqual(simulatedChallenges, StringComparer.OrdinalIgnoreCase),
            "challenge sweep follows the authored competitive menu order");
        var path = SimulationCli.ParseForcedBuild("siege_mortar:mortar_loader>quake_shell", content);
        Check.Equal("siege_mortar", path!.TowerId, "forced build parser tower");
        Check.Equal("mortar_loader", path.DoctrineId, "forced build parser doctrine");
        Check.Equal("quake_shell", path.SpecializationId, "forced build parser final role");
        var mortarPaths = SimulationCli.ResolveForcedBuilds("siege_mortar:all", content);
        Check.Equal(4, mortarPaths.Count, "single-tower forced sweep covers every doctrine and final-role pairing");
        Check.True(mortarPaths.All(candidate => candidate!.TowerId == "siege_mortar"),
            "single-tower forced sweep stays on the requested tower");
        var allPaths = SimulationCli.ResolveForcedBuilds("all", content);
        Check.Equal(40, allPaths.Count, "complete forced sweep covers all forty finished build paths");
        Check.Equal(40, allPaths.Select(candidate => $"{candidate!.TowerId}:{candidate.DoctrineId}>{candidate.SpecializationId}")
            .Distinct(StringComparer.OrdinalIgnoreCase).Count(), "complete forced sweep has no duplicate build paths");
    }

    private static void ForcedBuildCompletionSummary()
    {
        const string towerId = "needle_turret";
        const string doctrineId = "cycler_feed";
        const string specializationId = "rapid_array";
        const string branchPath = doctrineId + ">" + specializationId;

        static SimulationRunResult Run(bool won, bool completed, int completedTowers, int seed, string mapId = "foundry_loop")
        {
            var metrics = new TowerRunMetrics
            {
                TowerId = towerId,
                Purchases = 2,
                CreditsSpent = completed ? 200 : 90,
                Damage = completed ? 160 : 45,
                SupportDamageEquivalent = completed ? 40 : 0
            };
            if (completed) metrics.BuildPaths[branchPath] = completedTowers;
            return new SimulationRunResult
            {
                MapId = mapId,
                DifficultyId = "hard",
                ChallengeId = "standard",
                Strategy = AutoPlayerStrategy.Adaptive,
                Seed = seed,
                ForcedTowerId = towerId,
                ForcedDoctrineId = doctrineId,
                ForcedSpecializationId = specializationId,
                Result = won ? "Victory" : "Defeat",
                WaveReached = won ? 20 : 12,
                LivesRemaining = won ? 5 : 0,
                Kills = 0,
                EscapedEnemies = 0,
                CreditsEarned = 0,
                CreditsSpent = metrics.CreditsSpent,
                CreditsUnspent = 0,
                SaleCreditsRecovered = 0,
                SimulatedSeconds = 60,
                Towers = new Dictionary<string, TowerRunMetrics>(StringComparer.OrdinalIgnoreCase)
                {
                    [towerId] = metrics
                },
                EnemyKills = new Dictionary<string, int>(),
                EnemyLeaks = new Dictionary<string, int>(),
                Waves = Array.Empty<WaveRunMetrics>()
            };
        }

        var summary = SimulationCli.SummarizeForcedBuilds([
            Run(true, true, 2, 1),
            Run(false, false, 0, 2),
            Run(false, true, 1, 3, "relay_divide")
        ]).Single();
        Check.Equal($"{towerId}:{branchPath}", summary.Path, "forced summary path identity");
        Check.Equal(3, summary.Runs, "forced summary total runs");
        Check.Equal(1, summary.Wins, "forced summary overall wins");
        Check.Equal(2, summary.CompletedRuns, "forced summary completion coverage");
        Check.Equal(1, summary.CompletedWins, "forced summary wins among completed runs");
        Check.Equal(3, summary.CompletedTowers, "forced summary completed tower count");
        Check.Nearly(1, summary.CompletedImpactPerCredit, "forced summary excludes incomplete-run efficiency");

        var arenas = SimulationCli.SummarizeForcedBuildsByArena([
            Run(true, true, 2, 1),
            Run(false, false, 0, 2),
            Run(false, true, 1, 3, "relay_divide")
        ]);
        Check.Equal(2, arenas.Count, "forced summary separates authored arenas");
        var foundry = arenas.Single(row => row.MapId == "foundry_loop");
        Check.Equal(2, foundry.Runs, "forced arena summary run count");
        Check.Equal(1, foundry.Wins, "forced arena summary win count");
        Check.Equal(1, foundry.CompletedRuns, "forced arena summary completion count");
        var surge = arenas.Single(row => row.MapId == "relay_divide");
        Check.Equal(0, surge.Wins, "forced arena summary preserves loss");
        Check.Equal(1, surge.CompletedRuns, "forced arena summary preserves completed loss");
    }

    private static void CrashReportFallback()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"MaximalBastionCrash-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "latest-crash.log");
        try
        {
            Check.Equal(path, CrashReporter.TryWrite(new InvalidOperationException("diagnostic sentinel"), path)!,
                "crash reporter returns the written destination");
            var report = File.ReadAllText(path);
            Check.True(report.Contains("MAXIMAL BASTION CRASH REPORT", StringComparison.Ordinal) &&
                report.Contains("InvalidOperationException", StringComparison.Ordinal) &&
                report.Contains("diagnostic sentinel", StringComparison.Ordinal),
                "crash report contains build context and the complete exception");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static void BalanceBenchmarkDoctrineCoverage()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        Check.Equal(70, BalanceSimulation.ValidateTierConfigurations(content),
            "balance benchmark covers L1, two doctrines, and four final combinations for every tower");
    }

    private static void ContentCounts()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        Check.Equal(10, content.Towers.Count, "tower count");
        Check.Equal(5, content.Enemies.Count, "enemy count");
        Check.Equal(30, content.Waves.Waves.Count, "authored wave count");
        Check.Equal(4, content.Maps.Count, "map count");
        Check.Equal(5, content.Challenges.Count, "challenge directive count including the solo sandbox");
        Check.True(!content.Challenges["no_reserves"].ProtocolsEnabled &&
            content.Challenges.Where(pair => !pair.Key.Equals("no_reserves", StringComparison.OrdinalIgnoreCase))
                .All(pair => pair.Value.ProtocolsEnabled),
            "Entrenched is the only Protocol-free directive");
        Check.Equal(2158, content.Waves.Waves.Take(GameConstants.CampaignWaveCount).SelectMany(x => x.Groups).Sum(x => x.Count), "enemy count in the complete campaign");
        Check.True(content.Waves.Waves.SelectMany(x => x.Groups).Count(x => x.Rank.Equals("Elite", StringComparison.OrdinalIgnoreCase)) >= 5, "elite encounter groups");
        Check.Equal(2, content.Waves.Waves.Take(GameConstants.CampaignWaveCount).SelectMany(x => x.Groups).Count(x => x.Rank.Equals("Boss", StringComparison.OrdinalIgnoreCase)), "campaign boss groups");
        var rangedWeaponIds = new[] { "needle_turret", "watchtower", "shard_fan", "frost_spire", "ember_coil", "breaker_cannon", "siege_mortar", "prism_beam" };
        Check.Equal(rangedWeaponIds.Length, rangedWeaponIds.Select(id => content.Towers[id].Visual.PrimaryColor).Distinct().Count(),
            "projectile weapons and Prism Beam retain distinct color signatures");
        Check.True(content.Enemies.Values.Select(x => x.Visual.Primary).Distinct(StringComparer.OrdinalIgnoreCase).Count() >= 5, "enemy palette");
        Check.True(!content.Map.Background.Base.Equals("#FFFFFF", StringComparison.OrdinalIgnoreCase), "map palette");
        Check.Equal(2, content.Tactics.EmergencyDefense.Charges, "pulse plate charges");
        Check.Equal(60, content.Tactics.EmergencyDefense.PurchaseCost, "pulse plate direct cost");
        Check.Equal(15, content.Tactics.EmergencyDefense.DirectPurchaseCostIncrease, "pulse plate escalating direct cost");
        Check.Equal(16, content.Tactics.EmergencyDefense.MaximumActive, "pulse plate field capacity");
        Check.True(content.Tactics.EmergencyDefense.SlowPercent > 0, "pulse plate disruption slow");
        Check.True(content.Tactics.EmergencyDefense.KnockbackDistance <= content.Tactics.EmergencyDefense.MinimumSpacing,
            "pulse plate push cannot leap backward across a packed plate field");
        Check.True(content.Tactics.EmergencyDefense.KnockbackGraceSeconds >= 0.5f,
            "pulse plate anti-chain grace");
        Check.True(content.Tactics.EmergencyDefense.BossKnockbackMultiplier < content.Tactics.EmergencyDefense.EliteKnockbackMultiplier,
            "boss knockback resistance exceeds elite resistance");
        Check.Equal("Plate Forge", content.Tactics.Generator.DisplayName, "forge display name");
        Check.Equal(3, content.Tactics.Generator.Levels.Count, "plate forge levels");
        Check.True(content.Tactics.Generator.Levels.Select(x => x.ProductionSeconds).SequenceEqual(new[] { 34f, 26f, 20f }),
            "plate forge production curve");
        Check.True(content.Towers["prism_beam"].Levels.Select(x => x.ArmorPierce).SequenceEqual(new[] { 3f, 5f, 8f }), "prism beam penetration curve");
        Check.Equal(20, content.Towers.Values.Sum(x => x.Specializations.Count), "specialization count");
        Check.True(content.Towers.Values.All(x => x.Specializations.Count == 2), "every tower has two final roles");
        Check.Equal(20, content.Towers.Values.Sum(x => x.Tier2Doctrines.Count), "tier two doctrine count");
        Check.True(content.Towers.Values.All(x => x.Tier2Doctrines.Count == 2), "every tower has two tier two doctrines");
        Check.True(content.Towers.Values.All(x => x.Apex is { UpgradeCost: > 0 }),
            "every tower has an authored Apex upgrade");
        var apexCosts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["needle_turret"] = 400,
            ["shard_fan"] = 650,
            ["watchtower"] = 850,
            ["frost_spire"] = 650,
            ["ember_coil"] = 900,
            ["breaker_cannon"] = 1100,
            ["arc_relay"] = 1450,
            ["siege_mortar"] = 1600,
            ["prism_beam"] = 2000,
            ["signal_beacon"] = 1250
        };
        Check.True(apexCosts.All(pair => content.Towers[pair.Key].Apex!.UpgradeCost == pair.Value),
            "Apex prices support final-act promotion without replacing their tower-type cost hierarchy");
        Check.True(content.Towers.Values.All(tower => tower.Tier2Doctrines.Any(x => x.AttackSpeedMultiplier > 1 || x.UtilityMultiplier > 1) &&
                                                     tower.Tier2Doctrines.Any(x => x.DamageMultiplier > 1 || x.RangeMultiplier > 1)),
            "doctrines offer distinct tempo/utility and power/reach tradeoffs");
        Check.Equal(10, content.Towers.Values.Select(x => x.Protocol.DisplayName).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            "every tower has a distinct named protocol");
        Check.True(content.Towers["signal_beacon"].Protocol.AuraAttackSpeedBonus > 0 &&
            content.Towers["frost_spire"].Protocol.BurstStatus.Equals("Slow", StringComparison.OrdinalIgnoreCase),
            "support and control protocols expose thematic effects");

        var shard = content.Towers["shard_fan"];
        var watchtower = content.Towers["watchtower"];
        Check.True(TowerInfo.RawDps(shard.Levels[^1]) > TowerInfo.RawDps(watchtower.Levels[^1]),
            "short-range swarm tower earns higher peak slot DPS than Watchtower");
        Check.True(shard.Levels[^1].Range < watchtower.Levels[0].Range,
            "Watchtower retains a distinct range advantage");
        Check.True(shard.Levels.All(level => level.ArmorPierce > 0),
            "Shard Fan retains a short-range payoff into mixed armored crowds");
        Check.True(shard.Protocol.FireOnActivation && shard.Protocol.BurstDamage == 0 && shard.Protocol.BurstRadius == 0 &&
                   ProtocolAutoTriggerModes.Normalize(shard.Protocol.AutoTriggerMode) == ProtocolAutoTriggerModes.Coverage,
            "Shard Fan Protocol uses its scalable fan attack and waits for targets in firing range");

        var frost = content.Towers["frost_spire"];
        var permafrost = frost.Specializations.Single(x => x.Id == "permafrost").Level;
        var hail = frost.Specializations.Single(x => x.Id == "hail_lancer").Level;
        Check.True(permafrost.SlowPercent >= hail.SlowPercent + 0.20f && permafrost.SlowDuration >= hail.SlowDuration + 1f,
            "Permafrost owns sustained control");
        Check.True(TowerInfo.RawDps(hail) >= TowerInfo.RawDps(permafrost) * 3f,
            "Hail Barrage owns direct area damage");

        var ember = content.Towers["ember_coil"];
        var wildfire = ember.Specializations.Single(x => x.Id == "wildfire_matrix").Level;
        var searing = ember.Specializations.Single(x => x.Id == "searing_brand").Level;
        Check.True(wildfire.SplashRadius >= searing.SplashRadius + 40f, "Wildfire owns clustered burn");
        Check.True(searing.BurnDamagePerSecond >= wildfire.BurnDamagePerSecond * 2f && searing.ArmorPierce > 0,
            "Searing owns durable single-target burn");
        var shardBloom = shard.Specializations.Single(x => x.Id == "razor_bloom").Level;
        var shardLance = shard.Specializations.Single(x => x.Id == "lance_fan").Level;
        Check.True(shardBloom.PelletCount > shardLance.PelletCount && shardBloom.Damage * shardBloom.PelletCount > shardLance.Damage * shardLance.PelletCount &&
                   shardLance.ArmorPierce > shardBloom.ArmorPierce,
            "Shard branches separate crowd coverage from armor pressure");
        var mortar = content.Towers["siege_mortar"];
        var salvo = mortar.Specializations.Single(x => x.Id == "salvo_rack").Level;
        var quake = mortar.Specializations.Single(x => x.Id == "quake_shell").Level;
        Check.True(salvo.AttacksPerSecond > quake.AttacksPerSecond && quake.SplashRadius > salvo.SplashRadius && quake.SlowPercent > 0,
            "Mortar branches separate frequent shells from wide control");
        Check.True(mortar.Levels.Select(level => level.SplashTargetLimit).SequenceEqual(new[] { 6, 7, 8 }) &&
            salvo.SplashTargetLimit == 7 && quake.SplashTargetLimit == 10,
            "Mortar impact caps bound extreme crowd scaling while Quake owns wider control");
        var breaker = content.Towers["breaker_cannon"];
        var breach = breaker.Specializations.Single(x => x.Id == "breach_round").Level;
        Check.Nearly(1.5f, breach.PriorityDamageMultiplier,
            "Piercing Round has an explicit armored, elite, and boss role");
        Check.True(breach.HomingSplash && breach.SplashTargetLimit == 2 && breach.SplashRadius == 20,
            "Piercing Round gains tightly capped tracking punch-through without matching Armor Shatter crowd coverage");
        Check.Equal(4, breaker.Specializations.Single(x => x.Id == "shatter_shell").Level.SplashTargetLimit,
            "Armor Shatter crowd throughput is bounded");
        var beacon = content.Towers["signal_beacon"];
        Check.True(beacon.Specializations.Any(x => x.Level.AuraAttackSpeedBonus >= 0.45f) &&
            beacon.Specializations.Any(x => x.Level.AuraRangeBonus >= 0.35f),
            "Beacon branches separate tempo from reach");
    }

    private static void ReleaseIdentityAndNotes()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        Check.Equal("0.2.0", BuildInfo.Version, "formal release version");
        Check.True(content.ReleaseNotes.Latest is not null, "release notes contain a current entry");
        Check.Equal(BuildInfo.Version, content.ReleaseNotes.Latest!.Version,
            "release notes match the compiled build version");
        var notes = content.ReleaseNotes.Releases;
        Check.True(notes.Select(entry => entry.Version).SequenceEqual(["0.3.0", "0.2.0", "0.1.0"]) &&
            notes[0].Date is null && notes[1].Date == new DateOnly(2026, 9, 26) &&
            notes[2].Date == new DateOnly(2026, 8, 31) && notes.All(entry => entry.Changes.Count == 1),
            "the changelog shows one upcoming summary followed by the two dated releases");
        DataValidator.ValidateReleaseNotes(new ReleaseNotesCatalog { Releases = [notes[1], notes[2]] });
        Check.Throws<InvalidDataException>(() => DataValidator.ValidateReleaseNotes(
            new ReleaseNotesCatalog { Releases = [notes[1], notes[0]] }),
            "unreleased notes cannot appear behind a published version");
        Check.Throws<InvalidDataException>(() => DataValidator.ValidateReleaseNotes(
            new ReleaseNotesCatalog { Releases = [notes[0], notes[2]] }),
            "an upcoming entry cannot replace the compiled build's release notes");

        var ui = new UIManager(null!);
        ui.ConfigureReleaseNotes(content.ReleaseNotes);
        var bounds = ui.MainMenuReleaseNotesBounds;
        Check.Equal(UiAction.ReleaseNotes,
            ui.HandleMainMenu(WorldInput(new Vector2(bounds.Center.X, bounds.Center.Y)) with { LeftPressed = true }),
            "title-screen version opens release notes");
        Check.Equal(UiAction.MainMenu,
            ui.HandleReleaseNotes(WorldInput(Vector2.Zero) with { EscapePressed = true }),
            "release notes return to the title screen");
    }

    private static void DifficultyProfilesAndPersistence()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        Check.Equal(4, content.Difficulties.Count, "difficulty count");

        var hard = new GameSession(content, "foundry_loop", "hard");
        var normal = new GameSession(content, "foundry_loop", "normal");
        var easy = new GameSession(content, "foundry_loop", "easy");
        var bastion = new GameSession(content, "foundry_loop", "bastion");
        Check.Equal(400, hard.Economy.Credits, "hard starting credits");
        Check.Equal(6, hard.Economy.StartingLives, "hard starting lives");
        Check.Equal(400, normal.Economy.Credits, "medium starting credits");
        Check.Equal(12, normal.Economy.StartingLives, "medium starting lives");
        Check.Equal(400, easy.Economy.Credits, "easy preserves the authored starting economy");
        Check.Equal(20, easy.Economy.StartingLives, "easy starting lives");
        Check.Equal(400, bastion.Economy.Credits, "bastion preserves the uncompromised starting economy");
        Check.Equal(1, bastion.Economy.StartingLives, "bastion ends on the first breach");
        Check.True(new[] { easy, normal, hard, bastion }.All(session => session.TotalWaves == GameConstants.CampaignWaveCount),
            "every difficulty includes the complete authored campaign");
        var bastionCampaign = WaveIntel.AnalyzeCampaign(content.WaveSets[bastion.Map.Definition.WaveSet],
            content.Enemies, bastion.TotalWaves);
        Check.Equal(GameConstants.CampaignWaveCount, bastionCampaign.WaveCount,
            "setup intel includes every authored campaign wave");
        Check.True(bastionCampaign.TotalContacts > 1090 && bastionCampaign.BossWave == GameConstants.CampaignWaveCount,
            "setup intel includes the final campaign act and capstone boss");
        Check.Nearly(1.12f, bastion.Difficulty.EnemyHealthMultiplier, "bastion health pressure");
        Check.Nearly(1.02f, bastion.Difficulty.EnemySpeedMultiplier, "bastion speed pressure");
        Check.Nearly(1.06f, hard.Difficulty.EnemyHealthMultiplier, "hard health pressure");
        Check.Nearly(1.01f, hard.Difficulty.EnemySpeedMultiplier, "hard speed pressure");
        Check.Nearly(0.94f, easy.Difficulty.EnemyHealthMultiplier, "easy health pressure");
        Check.Nearly(0.99f, easy.Difficulty.EnemySpeedMultiplier, "easy speed pressure");
        Check.Nearly(1f, easy.Difficulty.StartingCreditsMultiplier, "easy uses the authored starting economy");
        Check.True(easy.Difficulty.ModifierSummary.Contains("ENEMY HP 94%") &&
            easy.Difficulty.ModifierSummary.Contains("SPEED 99%") &&
            easy.Difficulty.ModifierSummary.Contains("START CREDITS 100%") &&
            easy.Difficulty.ModifierSummary.EndsWith("20 LIVES | 30 WAVES"),
            "easy selector exposes its lower combat-pressure profile");
        Check.True(hard.Difficulty.ModifierSummary.Contains("ENEMY HP 106%") &&
            hard.Difficulty.ModifierSummary.Contains("SPEED 101%") &&
            hard.Difficulty.ModifierSummary.EndsWith("6 LIVES | 30 WAVES"),
            "hard selector exposes a distinct pressure profile below bastion");
        Check.True(bastion.Difficulty.ModifierSummary.Contains("ENEMY HP 112%") &&
            bastion.Difficulty.ModifierSummary.Contains("SPEED 102%") &&
            bastion.Difficulty.ModifierSummary.EndsWith("1 LIFE | 30 WAVES"),
            "bastion selector exposes the tuned expert profile exactly");
        var foundryWave11 = content.WaveSets[bastion.Map.Definition.WaveSet].Waves[10];
        bastion.OnWaveStarted(foundryWave11);
        bastion.OnWaveCompleted(11);
        Check.True(bastion.AnnouncementSubtitle?.StartsWith("+150 ", StringComparison.Ordinal) == true,
            "wave 11 preserves the authored completion reward");
        Check.True(content.Difficulties["normal"].ModifierSummary.Contains("ENEMY HP 100%") &&
            content.Difficulties["normal"].ModifierSummary.Contains("START CREDITS 100%") &&
            content.Difficulties["normal"].ModifierSummary.EndsWith("12 LIVES | 30 WAVES"),
            "difficulty selector exposes exact mechanical modifiers");

        hard.SpawnEnemy("t1_crawler", 1, 1);
        normal.SpawnEnemy("t1_crawler", 1, 1);
        easy.SpawnEnemy("t1_crawler", 1, 1);
        Check.Nearly(74.2f, hard.Enemies[0].MaxHealth, "hard applies its enemy health profile");
        Check.Nearly(70, normal.Enemies[0].MaxHealth, "medium keeps authored enemy health");
        Check.Nearly(70, normal.Enemies[0].CurrentSpeed, "medium keeps authored enemy speed");
        Check.Nearly(65.8f, easy.Enemies[0].MaxHealth, "easy applies its enemy health profile");
        Check.Nearly(69.3f, easy.Enemies[0].CurrentSpeed, "easy applies its enemy speed profile");

        var normalPersist = new GameSession(content, "foundry_loop", "normal");
        var normalSave = normalPersist.CaptureSaveGame();
        Check.Equal("normal", normalSave.DifficultyId, "save captures difficulty");
        Check.Equal("normal", GameSession.RestoreSaveGame(content, normalSave).DifficultyId, "save restores difficulty");
        var snapshot = normalPersist.CaptureCoOpState(4, 0, false);
        Check.Equal("normal", GameSession.RestoreCoOpState(content, snapshot, 2).DifficultyId, "co-op snapshot restores difficulty");

        var bastionAtFinalAct = bastion.CaptureSaveGame();
        bastionAtFinalAct.Waves.CurrentWaveNumber = GameConstants.ApexUnlockWave - 1;
        var restoredBastionAtFinalAct = GameSession.RestoreSaveGame(content, bastionAtFinalAct);
        Check.True(restoredBastionAtFinalAct.ApexUpgradesUnlocked,
            "Apex unlocks before authored wave 21 without entering endless mode");

        var preRetuneBastionSave = bastion.CaptureSaveGame();
        preRetuneBastionSave.Economy.Lives = 16;
        Check.Equal(1, GameSession.RestoreSaveGame(content, preRetuneBastionSave).Economy.Lives,
            "older checkpoints clamp safely to a reduced difficulty life limit");

        normalSave.DifficultyId = "";
        Check.Equal("hard", GameSession.RestoreSaveGame(content, normalSave).DifficultyId, "legacy saves retain original hard rules");
        Check.True(SessionChecksum.Compute(hard, 0) != SessionChecksum.Compute(easy, 0), "difficulty identity contributes to checksum");
        var nextIntel = WaveIntel.Analyze(normal.Waves.NextWave!, content.Enemies);
        Check.Equal("HP x1.00 | SPD x1.00",
            nextIntel.ScalingSummary(normal.Difficulty.EnemyHealthMultiplier, normal.Difficulty.EnemySpeedMultiplier),
            "live threat intel exposes effective wave and difficulty scaling");
        normal.OnWaveCompleted(GameConstants.ApexUnlockWave - 1);
        Check.True(normal.AnnouncementTitle == "FINAL ESCALATION",
            "wave 20 announces the final campaign act on every difficulty");
        Check.True(normal.AnnouncementSubtitle?.Contains("10 WAVES REMAIN", StringComparison.Ordinal) == true,
            "the final-act announcement states the remaining campaign length");

        var ui = new UIManager(null!);
        ui.ConfigureDifficulties(content.Difficulties.Values);
        Check.Equal("normal", ui.SelectedDifficultyId, "new game UI defaults to normal");
        Check.Equal("Medium", ui.SelectedDifficultyName, "the baseline profile is clearly named Medium");
        Check.Equal(UiAction.None, ui.HandleMainMenu(WorldInput(Vector2.Zero) with { EnterPressed = true }),
            "title ignores keyboard activation so it has no hidden focus state");
        Check.Equal(UiAction.None, ui.HandleMainMenu(WorldInput(Vector2.Zero) with { NavigateDownPressed = true }),
            "title ignores keyboard navigation so mouse choices remain unambiguous");
        Check.Equal(UiAction.OpenSoloSetup, ui.HandleMainMenu(WorldInput(ui.MainMenuActionBounds(UiAction.OpenSoloSetup).Center.ToVector2()) with { LeftPressed = true }),
            "title mouse opens the new-game setup");
        Check.Equal(UiAction.CoOp, ui.HandleMainMenu(WorldInput(ui.MainMenuActionBounds(UiAction.CoOp).Center.ToVector2()) with { LeftPressed = true }),
            "title mouse opens the online connection screen directly");
        ui.ConfigureMaps(content.Maps.Values);
        ui.PrepareGameSetup(false);
        Check.Equal(UiAction.None, ui.HandleGameSetup(WorldInput(Vector2.Zero) with { NavigateRightPressed = true }),
            "setup ignores keyboard navigation and preserves the visible mouse selections");
        ui.HandleGameSetup(WorldInput(UIManager.SetupCardRectangle(1, 2, 4).Center.ToVector2()) with { LeftPressed = true });
        Check.Equal("hard", ui.SelectedDifficultyId, "difficulty row selects profiles directly");
        Check.Equal(UiAction.Play, ui.HandleGameSetup(WorldInput(new Vector2(560, 609)) with { LeftPressed = true }),
            "solo setup confirms the selected profile");
        ui.PrepareGameSetup(true);
        Check.Equal(UiAction.HostCoOp, ui.HandleGameSetup(WorldInput(new Vector2(560, 609)) with { LeftPressed = true }),
            "online host setup starts hosting with the selected profile");
        Check.Equal(UiAction.CoOp, ui.HandleGameSetup(WorldInput(Vector2.Zero) with { EscapePressed = true }),
            "online host setup returns to the connection screen");
    }

    private static void ChallengeDirectivesAndPersistence()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        var standard = new GameSession(content, "foundry_loop", "hard", "standard");
        var close = new GameSession(content, "foundry_loop", "hard", "close_quarters");
        var core = new GameSession(content, "foundry_loop", "hard", "core_six");
        var fundamentals = new GameSession(content, "foundry_loop", "hard", "no_reserves");

        Check.Equal(400, standard.Economy.Credits, "standard directive preserves starting economy");
        Check.Equal(400, close.Economy.Credits, "Signal Gauntlet uses the uncompensated starting economy");
        Check.True(close.CounterPressureEnabled && content.Towers.Keys.All(close.IsTowerAvailable),
            "Signal Gauntlet preserves the full roster and enables enemy disruption pressure");
        Check.True(!standard.AvailableTargetModes.Contains(TargetMode.Support) &&
                   close.AvailableTargetModes.Contains(TargetMode.Support),
            "Support targeting is exclusive to Signal Gauntlet");
        Check.True(standard.TryPlaceTower("needle_turret", new Vector2(45, 200)),
            "standard targeting test places a tower");
        Check.True(!standard.TrySetTargetMode(standard.Towers.Single().Id, TargetMode.Support),
            "standard rejects Support targeting authoritatively");
        Check.True(close.TryPlaceTower("needle_turret", new Vector2(45, 200)),
            "Signal Gauntlet targeting test places a tower");
        Check.True(close.TrySetTargetMode(close.Towers.Single().Id, TargetMode.Support),
            "Signal Gauntlet accepts Support targeting");
        var legacySupportSave = standard.CaptureSaveGame();
        legacySupportSave.Towers[0].TargetMode = TargetMode.Support;
        Check.Equal(TargetMode.First, GameSession.RestoreSaveGame(content, legacySupportSave).Towers.Single().TargetMode,
            "legacy Support targeting outside Signal Gauntlet restores the authored default");
        Check.True(core.IsTowerAvailable("ember_coil") && !core.IsTowerAvailable("prism_beam"),
            "core-six roster retains its authored compact arsenal");
        Check.Equal(400, core.Economy.Credits, "core-six uses the standard opening economy");
        Check.Equal("Entrenched", fundamentals.Challenge.DisplayName, "stable directive id exposes its player-facing name");
        Check.True(!fundamentals.TacticalSystemsEnabled && fundamentals.EmergencyInventory == 0,
            "fundamentals disables tactical inventory");
        Check.True(!fundamentals.ProtocolsEnabled, "fundamentals disables manual and automatic Protocols");
        Check.Equal(400, fundamentals.Economy.Credits, "Entrenched uses the uncompensated starting economy");
        Check.Equal(PlacementFailure.TacticalSystemsDisabled,
            fundamentals.ValidateTacticalPlacement(TacticalPlacementKind.PulsePlate, new Vector2(200, 30)),
            "fundamentals rejects pulse placement explicitly");
        Check.True(fundamentals.TryPlaceTower("needle_turret", new Vector2(45, 200)),
            "fundamentals retains the complete permanent tower roster");
        var fundamentalsTower = fundamentals.Towers.Single();
        Check.True(!fundamentals.SellingEnabled && !fundamentals.TrySellTower(fundamentalsTower.Id),
            "Entrenched makes permanent tower commitments irreversible");
        Check.True(!fundamentals.TryOverdriveTower(fundamentalsTower.Id),
            "fundamentals rejects manual Protocol activation");
        Check.True(!fundamentals.TryToggleAutoProtocol(fundamentalsTower.Id),
            "fundamentals rejects automatic Protocol arming");
        Check.True(!GameCommandProcessor.Apply(fundamentals, new GameCommand
        {
            Sequence = 1,
            PlayerId = 2,
            Type = GameCommandType.OverdriveTower,
            EntityId = fundamentalsTower.Id
        }).Accepted, "fundamentals rejects remote co-op Protocol commands authoritatively");

        var restrictedSave = fundamentals.CaptureSaveGame();
        restrictedSave.OverdriveCooldownRemaining = 9;
        restrictedSave.AutoOverdriveTowerId = fundamentalsTower.Id;
        restrictedSave.Towers[0].OverdriveRemaining = 4;
        var normalizedEntrenched = GameSession.RestoreSaveGame(content, restrictedSave);
        Check.Equal(0, normalizedEntrenched.AutoOverdriveTowerId, "Entrenched auto Protocol state is cleared");
        Check.Nearly(0, normalizedEntrenched.OverdriveCooldownRemaining, "Entrenched Protocol cooldown is cleared");
        Check.True(!normalizedEntrenched.Towers[0].IsOverdriven, "Entrenched active Protocol state is cleared");

        var saved = close.CaptureSaveGame();
        Check.Equal("close_quarters", saved.ChallengeId, "save captures challenge directive");
        Check.Equal("close_quarters", GameSession.RestoreSaveGame(content, saved).ChallengeId, "save restores challenge directive");
        var snapshot = core.CaptureCoOpState(8, 0, false);
        Check.Equal("core_six", GameSession.RestoreCoOpState(content, snapshot, 2).ChallengeId,
            "co-op snapshot restores challenge directive");
        Check.True(SessionChecksum.Compute(standard, 0) != SessionChecksum.Compute(close, 0),
            "challenge identity contributes to deterministic checksum");

        var ui = new UIManager(null!);
        ui.ConfigureChallenges(content.Challenges.Values);
        Check.Equal("standard", ui.SelectedChallengeId, "challenge UI defaults to standard");
        ui.PrepareGameSetup(false);
        ui.HandleGameSetup(WorldInput(UIManager.SetupCardRectangle(2, 3, 5).Center.ToVector2()) with { LeftPressed = true });
        Check.Equal("close_quarters", ui.SelectedChallengeId, "mode row selects Signal Gauntlet directly");
        ui.HandleGameSetup(WorldInput(UIManager.SetupCardRectangle(2, 4, 5).Center.ToVector2()) with { LeftPressed = true });
        Check.Equal("sandbox_lab", ui.SelectedChallengeId, "Sandbox remains the final solo mode choice");
    }

    private static void SignalGauntletDisruption()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        var session = new GameSession(content, "foundry_loop", "hard", "close_quarters");
        var wave1 = session.Waves.GetAuthoredWave(1)!;
        var wave2 = session.Waves.GetAuthoredWave(2)!;
        var wave3 = session.Waves.GetAuthoredWave(3)!;
        var wave4 = session.Waves.GetAuthoredWave(4)!;
        var wave5 = session.Waves.GetAuthoredWave(5)!;
        var wave6 = session.Waves.GetAuthoredWave(6)!;
        Check.Equal(EnemySignalRole.None,
            session.ResolveEnemySignalRole(wave1, 0, 3, wave1.Groups[0]),
            "Gauntlet wave one remains a clean baseline");
        Check.Equal(EnemySignalRole.Accelerator,
            session.ResolveEnemySignalRole(wave2, 0, (wave2.Groups[0].Count - 1) / 2, wave2.Groups[0]),
            "Gauntlet introduces an accelerator carrier on wave two");
        Check.Equal(EnemySignalRole.Restorer,
            session.ResolveEnemySignalRole(wave3, 1, (wave3.Groups[1].Count - 1) / 2, wave3.Groups[1]),
            "Gauntlet introduces a repair carrier on wave three");
        Check.Equal(EnemySignalRole.Bulwark,
            session.ResolveEnemySignalRole(wave4, 2, (wave4.Groups[2].Count - 1) / 2, wave4.Groups[2]),
            "Gauntlet introduces a shield carrier on wave four");
        Check.Equal(EnemySignalRole.Jammer,
            session.ResolveEnemySignalRole(wave5, 3, (wave5.Groups[3].Count - 1) / 2, wave5.Groups[3]),
            "Gauntlet introduces an area jammer on wave five");
        Check.Equal(EnemySignalRole.None,
            session.ResolveEnemySignalRole(wave5, 3, 0, wave5.Groups[3]),
            "ordinary formation members do not inherit the carrier signal");
        Check.True(session.ResolveEnemySignalRole(wave6, 0, (wave6.Groups[0].Count - 1) / 2, wave6.Groups[0]) !=
                   EnemySignalRole.None,
            "mature Gauntlet waves retain a carrier in alternating formations");
        Check.Equal(EnemySignalRole.None,
            session.ResolveEnemySignalRole(wave6, 1, (wave6.Groups[1].Count - 1) / 2, wave6.Groups[1]),
            "mature Gauntlet waves leave room between carrier formations");

        var surgeSession = new GameSession(content, "relay_divide", "bastion", "close_quarters");
        var surgeWave14 = surgeSession.Waves.GetAuthoredWave(14)!;
        var surgeWave14Signals = surgeWave14.Groups.Select((group, groupIndex) =>
                surgeSession.ResolveEnemySignalRole(surgeWave14, groupIndex, (group.Count - 1) / 2, group))
            .Where(role => role != EnemySignalRole.None)
            .ToArray();
        Check.Equal(1, surgeWave14Signals.Count(role => role == EnemySignalRole.Jammer),
            "mature Gauntlet rotation includes a jammer on Surge Divide wave fourteen");
        Check.Equal(3, surgeWave14Signals.Count(role => role == EnemySignalRole.Bulwark),
            "mature Gauntlet rotation does not turn every eligible ordinary group into a bulwark");
        foreach (var mapId in content.Maps.Keys)
        {
            var mapSession = new GameSession(content, mapId, "bastion", "close_quarters");
            var wave20 = mapSession.Waves.GetAuthoredWave(20)!;
            var wave20Signals = wave20.Groups.Select((group, groupIndex) =>
                    mapSession.ResolveEnemySignalRole(wave20, groupIndex, (group.Count - 1) / 2, group))
                .Where(role => role != EnemySignalRole.None)
                .ToArray();
            Check.Equal(3, wave20Signals.Length,
                $"Gauntlet wave twenty uses a focused three-carrier formation on {mapId}");
            Check.Equal(1, wave20Signals.Count(role => role == EnemySignalRole.Restorer),
                $"Gauntlet wave twenty includes one Restorer on {mapId}");
            Check.Equal(1, wave20Signals.Count(role => role == EnemySignalRole.Jammer),
                $"Gauntlet wave twenty includes one Jammer on {mapId}");
            Check.Equal(1, wave20Signals.Count(role => role == EnemySignalRole.Disruptor),
                $"Gauntlet wave twenty preserves the boss Disruptor on {mapId}");
        }
        var matureRoles = Enum.GetValues<EnemySignalRole>().Where(role => role is not
            (EnemySignalRole.None or EnemySignalRole.Disruptor));
        foreach (var mapId in content.Maps.Keys)
        {
            var mapSession = new GameSession(content, mapId, "bastion", "close_quarters");
            var mapSignals = Enumerable.Range(6, GameConstants.CampaignWaveCount - 5)
                .SelectMany(waveNumber =>
                {
                    var wave = mapSession.Waves.GetAuthoredWave(waveNumber)!;
                    return wave.Groups.Select((group, groupIndex) => mapSession.ResolveEnemySignalRole(
                        wave, groupIndex, (group.Count - 1) / 2, group));
                })
                .ToHashSet();
            Check.True(matureRoles.All(mapSignals.Contains),
                $"mature Gauntlet waves rotate through every support and jammer role on {mapId}");
        }

        session.SpawnEnemy("t1_crawler", 1, 1, signalRole: EnemySignalRole.Accelerator);
        session.SpawnEnemy("t1_crawler", 1, 1);
        session.RefreshEnemySignalFormation();
        Check.Nearly(1f, session.Enemies[0].FormationSpeedMultiplier,
            "accelerator does not multiply its own movement");
        Check.Nearly(1f + session.Challenge.CounterHasteBonus, session.Enemies[1].FormationSpeedMultiplier,
            "accelerator increases movement for nearby formation members");
        Check.Nearly(5f, session.Challenge.CounterPressureInterval,
            "Gauntlet support and jammer pulses recur every five seconds");
        Check.Nearly(0.20f, session.Challenge.CounterHasteBonus,
            "Gauntlet accelerator creates a pronounced formation threat");
        Check.Nearly(0.10f, session.Challenge.CounterRepairFraction,
            "Gauntlet restorer repairs ten percent of maximum health");
        Check.Nearly(0.10f, session.Challenge.CounterShieldFraction,
            "Gauntlet bulwark grants ten percent of maximum health as shield");

        var repairSession = new GameSession(content, "foundry_loop", "hard", "close_quarters");
        repairSession.SpawnEnemy("t1_crawler", 1, 1);
        repairSession.SpawnEnemy("t1_crawler", 1, 1, signalRole: EnemySignalRole.Restorer);
        var repairTarget = repairSession.Enemies[0];
        repairTarget.ApplyHealthDamage(repairTarget.MaxHealth * 0.25f);
        var damagedHealth = repairTarget.Health;
        repairSession.Enemies[1].ArmSignalAbility(0);
        repairSession.TryActivateEnemySignal(repairSession.Enemies[1]);
        Check.Nearly(5f, repairSession.Enemies[1].SignalAbilityCooldownRemaining,
            "restorer repeats on the shared five-second signal cadence");
        Check.Nearly(repairTarget.MaxHealth * repairSession.Challenge.CounterRepairFraction,
            repairTarget.Health - damagedHealth, "restorer repairs its authored share of nearby health");
        Check.True(repairSession.Effects.Effects.Any(effect => effect.Kind == EffectKind.Splash &&
                       effect.Signal.SourceEnemyId == repairSession.Enemies[1].Id &&
                       effect.Signal.Role == EnemySignalRole.Restorer) &&
                   repairSession.Effects.Effects.Count(effect => effect.Kind == EffectKind.Flash &&
                       effect.Signal.TargetEnemyId == repairTarget.Id &&
                       effect.Signal.SourceEnemyId == repairSession.Enemies[1].Id) == 1 &&
                   repairSession.Effects.Effects.All(effect => effect.Kind != EffectKind.Beam),
            "restorer emits one source wave and acknowledges the recipient's actual health gain");

        var shieldSession = new GameSession(content, "foundry_loop", "hard", "close_quarters");
        shieldSession.SpawnEnemy("t1_crawler", 1, 1);
        shieldSession.SpawnEnemy("t1_crawler", 1, 1, signalRole: EnemySignalRole.Bulwark);
        shieldSession.Enemies[1].ArmSignalAbility(0);
        shieldSession.TryActivateEnemySignal(shieldSession.Enemies[1]);
        Check.Nearly(5f, shieldSession.Enemies[1].SignalAbilityCooldownRemaining,
            "bulwark repeats on the shared five-second signal cadence");
        Check.Nearly(shieldSession.Enemies[0].MaxHealth * shieldSession.Challenge.CounterShieldFraction,
            shieldSession.Enemies[0].Shield, "bulwark grants its authored shield share to nearby threats");
        Check.True(shieldSession.Effects.Effects.Any(effect => effect.Kind == EffectKind.Splash &&
                       effect.Signal.SourceEnemyId == shieldSession.Enemies[1].Id &&
                       effect.Signal.Role == EnemySignalRole.Bulwark) &&
                   shieldSession.Effects.Effects.Count(effect => effect.Kind == EffectKind.Flash &&
                       effect.Signal.SourceEnemyId == shieldSession.Enemies[1].Id &&
                       shieldSession.Enemies.Any(enemy => enemy.Id == effect.Signal.TargetEnemyId && enemy.Shield > 0)) == 2 &&
                   shieldSession.Effects.Effects.All(effect => effect.Kind != EffectKind.Beam),
            "bulwark emits one source wave and acknowledges each actual shield grant");

        var jammerSession = new GameSession(content, "foundry_loop", "hard", "close_quarters");
        Check.True(jammerSession.TryPlaceTower("needle_turret", new Vector2(190, 335)) &&
                   jammerSession.TryPlaceTower("needle_turret", new Vector2(230, 335)) &&
                   jammerSession.TryPlaceTower("needle_turret", new Vector2(270, 335)) &&
                   jammerSession.TryPlaceTower("needle_turret", new Vector2(310, 335)),
            "Gauntlet jammer test places a compact tower cluster beside the route");
        var jammerTower = jammerSession.Towers[0];
        var unsuppressedRate = jammerSession.GetEffectiveAttacksPerSecond(jammerTower);
        var unsuppressedDamage = jammerSession.GetEffectiveDamage(jammerTower, jammerTower.Level.Damage);
        jammerSession.SpawnEnemy("t1_crawler", 1, 1, signalRole: EnemySignalRole.Jammer);
        var jammer = jammerSession.Enemies.Single();
        jammer.UpdateMovement(5.7f, jammerSession.Map.Path);
        jammer.ArmSignalAbility(0);
        jammerSession.TryActivateEnemySignal(jammer);
        Check.Nearly(5f, jammer.SignalAbilityCooldownRemaining,
            "jammer repeats on the shared five-second signal cadence");
        var towersInsideJammerPulse = jammerSession.Towers.Count(tower => !tower.IsSupport &&
            Vector2.DistanceSquared(tower.Position, jammer.Position) <=
            jammerSession.Challenge.CounterSuppressionRadius * jammerSession.Challenge.CounterSuppressionRadius);
        Check.True(towersInsideJammerPulse >= 4,
            "Gauntlet jammer test covers more towers than the former bounded cluster");
        Check.Equal(towersInsideJammerPulse, jammerSession.Towers.Count(tower => tower.IsSuppressed),
            "jammer weakens every combat tower inside its pulse radius");
        Check.True(jammerSession.Effects.Effects.Any(effect => effect.Kind == EffectKind.Splash) &&
                   jammerSession.Effects.Effects.Count(effect => effect.Kind == EffectKind.Beam &&
                       effect.Signal.Role == EnemySignalRole.Jammer) == towersInsideJammerPulse,
            "jammer interference links every affected tower to its source");
        Check.True(jammerSession.GetEffectiveAttacksPerSecond(jammerTower) < unsuppressedRate &&
                   jammerSession.GetEffectiveDamage(jammerTower, jammerTower.Level.Damage) < unsuppressedDamage,
            "jammer suppression reduces both attack rate and damage without pausing the tower");

        var sessionWithDisruptor = new GameSession(content, "foundry_loop", "hard", "close_quarters");
        Check.True(sessionWithDisruptor.TryPlaceTower("needle_turret", new Vector2(45, 200)) &&
                   sessionWithDisruptor.TryPlaceTower("frost_spire", new Vector2(190, 190)),
            "Gauntlet disruptor test places two towers beside the opening route");
        sessionWithDisruptor.SpawnEnemy("t4_aegis", 1, 1, "Elite", EnemySignalRole.Disruptor);
        var pressureSource = sessionWithDisruptor.Enemies.Single();
        pressureSource.UpdateMovement(3f, sessionWithDisruptor.Map.Path);
        pressureSource.ArmSignalAbility(0);
        sessionWithDisruptor.TryActivateEnemySignal(pressureSource);

        Check.Equal(1, sessionWithDisruptor.Towers.Count(tower => tower.IsDisrupted),
            "a disruptor pauses exactly one nearby tower");
        Check.True(sessionWithDisruptor.Towers.Single(tower => tower.Definition.Id == "frost_spire").IsDisrupted,
            "a disruptor prioritizes the highest-investment tower in reach");
        Check.Nearly(sessionWithDisruptor.Challenge.CounterPressureInterval,
            pressureSource.SignalAbilityCooldownRemaining,
            "disruptors use the same five-second pulse interval as other active signals");
        Check.Nearly(1.35f, sessionWithDisruptor.Towers.Single(tower => tower.IsDisrupted).DisruptionRemaining,
            "an Elite disruptor applies a short single-target pause");
        Check.True(sessionWithDisruptor.Effects.Effects.Any(effect => effect.Kind == EffectKind.Beam) &&
                   sessionWithDisruptor.Effects.Effects.All(effect => effect.Kind != EffectKind.Splash),
            "disruptor interference is presented as a direct attack without a radial pulse");

        var snapshot = jammerSession.CaptureCoOpState(12, 0, false);
        var restored = GameSession.RestoreCoOpState(content, snapshot, 2);
        Check.Nearly(jammerTower.SuppressionRemaining, restored.Towers[0].SuppressionRemaining,
            "co-op resynchronization restores tower suppression time");
        Check.Nearly(jammerTower.SuppressionLockoutRemaining, restored.Towers[0].SuppressionLockoutRemaining,
            "co-op resynchronization restores tower suppression recovery time");
        Check.Equal(EnemySignalRole.Jammer, restored.Enemies[0].SignalRole,
            "co-op resynchronization restores the enemy carrier role");
        Check.Nearly(jammer.SignalAbilityCooldownRemaining, restored.Enemies[0].SignalAbilityCooldownRemaining,
            "co-op resynchronization restores enemy signal timing");
        Check.Equal(SessionChecksum.Compute(jammerSession, 12), SessionChecksum.Compute(restored, 12),
            "Gauntlet signal state participates in the authoritative checksum");

        var archivedTower = RunHistoryLayoutSnapshot.FromSession(jammerSession).Towers[0];
        Check.Nearly(0, archivedTower.DisruptionRemaining,
            "the final-layout diagram omits terminal-frame disruption animation state");
        Check.Nearly(0, archivedTower.DisruptionLockoutRemaining,
            "the final-layout diagram omits terminal-frame disruption recovery state");
        Check.Nearly(0, archivedTower.SuppressionRemaining,
            "the final-layout diagram omits terminal-frame suppression animation state");

        jammerSession.OnWaveCompleted(1);
        sessionWithDisruptor.OnWaveCompleted(1);
        Check.True(!jammerTower.IsSuppressed && !sessionWithDisruptor.Towers[0].IsDisrupted,
            "intermission clears residual signal interference");
    }

    private static void TowerSellKeyboardShortcuts()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        foreach (var key in new[] { Keys.Delete, Keys.Decimal })
        {
            var pressed = new KeyboardState(key);
            Check.True(InputRouter.IsSellShortcutPressed(pressed, default), $"{key} triggers selling");
            Check.True(!InputRouter.IsSellShortcutPressed(pressed, pressed), $"holding {key} does not repeat selling");
            Check.True(!InputRouter.IsSellShortcutPressed(default, pressed), $"releasing {key} does not sell");
            foreach (var directive in new[] { "standard", "sandbox_lab", "no_reserves" })
            {
                var session = new GameSession(content, "foundry_loop", "normal", directive);
                Check.True(session.TryPlaceTower("needle_turret", new Vector2(45, 200)), "place tower for sell shortcut");
                var tower = session.SelectedTower!;
                var credits = session.Economy.Credits;
                var input = WorldInput(Vector2.Zero) with
                {
                    SellPressed = InputRouter.IsSellShortcutPressed(pressed, default)
                };
                new UIManager(null!).HandleGameplayInput(input, session);
                var canSell = session.SellingEnabled;
                Check.Equal(canSell ? 0 : 1, session.Towers.Count, $"{key} respects {directive} removal rules");
                Check.Equal(credits + (canSell ? tower.SellValue : 0), session.Economy.Credits,
                    $"{key} applies the normal sale refund in {directive}");
            }
        }
        Check.True(!InputRouter.IsSellShortcutPressed(new KeyboardState(Keys.OemPeriod), default),
            "the ordinary period key does not sell towers");
    }

    private static void SandboxTowerLaboratory()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        var session = new GameSession(content, "foundry_loop", "hard", "sandbox_lab");

        Check.True(session.IsSandbox, "sandbox content creates a laboratory session");
        Check.True(session.CounterPressureEnabled && session.SupportTargetingEnabled &&
                   session.AvailableTargetModes.Contains(TargetMode.Support),
            "sandbox exposes complete Signal Gauntlet behavior and targeting for experiments");
        Check.True(!session.SandboxWaveSignalsEnabled,
            "sandbox campaign-wave signals start disabled");
        Check.True(session.Economy.UnlimitedCredits && session.Economy.UnlimitedLives,
            "sandbox economy explicitly exposes unlimited resources");
        Check.True(!session.CanSaveCheckpoint && !session.StartNextWave(),
            "sandbox cannot enter campaign persistence or sequential campaign progression");
        var credits = session.Economy.Credits;
        Check.True(session.TryPlaceTower("needle_turret", new Vector2(45, 200)), "sandbox places normal towers");
        Check.Equal(credits, session.Economy.Credits, "sandbox placement does not consume its displayed economy");
        var tower = session.Towers.Single();

        Check.True(session.SpawnSandboxTargets("t1_crawler", 5, 1f, "Standard", true),
            "sandbox creates a compact immortal target pack");
        Check.Equal(5, session.Enemies.Count, "manual target count is exact");
        Check.True(session.Enemies.All(enemy => enemy.IsSandboxImmortal && MathF.Abs(enemy.HealthScale - 1f) < 0.001f),
            "manual base targets ignore campaign difficulty scaling");
        var target = session.Enemies[0];
        var targetHealth = target.Health;
        session.DamageResolver.Apply(target, new DamagePayload { Damage = 500, SourceTowerId = tower.Id });
        Check.Nearly(targetHealth, target.Health, "immortal targets retain health while receiving real hits");
        Check.True(tower.LifetimeDamage > 0, "immortal target hits still populate tower telemetry");

        Check.True(session.TryOverdriveTower(tower.Id), "sandbox retains the authored Protocol behavior");
        var sharedProtocolCooldown = session.OverdriveCooldownRemaining;
        Check.True(session.ResetSandboxProtocol(tower.Id), "sandbox can ready another Protocol test without clearing targets");
        Check.Nearly(sharedProtocolCooldown, session.OverdriveCooldownRemaining,
            "selected Protocol reset preserves the shared cooldown");
        Check.True(!tower.IsOverdriven && session.Enemies.Count == 5,
            "Protocol-only reset preserves targets while ending the active effect");
        session.ResetSandboxExperiment();
        Check.Equal(0, session.Enemies.Count, "lab reset clears test targets");
        Check.Nearly(0, tower.LifetimeDamage, "lab reset clears tower damage telemetry");
        Check.Nearly(0, session.OverdriveCooldownRemaining, "lab reset readies Protocol testing");
        Check.True(!tower.IsOverdriven, "lab reset clears active Protocol state");

        var sandboxUi = new UIManager(null!);
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxToggleTowerPressed = true }, session);
        Check.True(tower.IsSandboxDisabled,
            "sandbox D hotkey disables an individual tower without removing it");
        Check.True(!session.TryOverdriveTower(tower.Id), "disabled sandbox towers cannot run Protocols");
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxToggleTowerPressed = true }, session);
        Check.True(!tower.IsSandboxDisabled,
            "sandbox D hotkey re-enables an individual tower");
        Check.True(session.TestSandboxProtocol(tower.Id) && tower.IsOverdriven,
            "sandbox Protocol test always starts the selected Protocol from a clean timer");

        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { OverdrivePressed = true }, session);
        Check.True(!tower.IsOverdriven && session.OverdriveCooldownRemaining <= 0,
            "sandbox E ends the selected Protocol test without starting a shared cooldown");
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { OverdrivePressed = true }, session);
        Check.True(tower.IsOverdriven,
            "sandbox E starts the selected Protocol again once the test is reset");

        Check.Equal(1, sandboxUi.SelectedSandboxWave, "sandbox authored-wave selection starts at wave one");
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxWavePreviousPressed = true }, session);
        Check.Equal(session.AuthoredWaveCount, sandboxUi.SelectedSandboxWave,
            "sandbox minus hotkey wraps to the final authored wave");
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxWaveNextPressed = true }, session);
        Check.Equal(1, sandboxUi.SelectedSandboxWave,
            "sandbox plus hotkey wraps to the first authored wave");

        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxEnemyNextPressed = true }, session);
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxEnemyPreviousPressed = true }, session);
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { GeneratorPressed = true }, session);
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxRankPressed = true }, session);
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxHealthPressed = true }, session);
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxSignalPressed = true }, session);
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxSignalPressed = true }, session);
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxSpawnPressed = true }, session);
        Check.Equal(5, session.Enemies.Count, "sandbox G and F hotkeys spawn the configured five-target group");
        Check.True(session.Enemies.All(enemy => enemy.Rank == EnemyRank.Elite),
            "sandbox K hotkey advances the configured target rank");
        Check.True(session.Enemies.All(enemy => MathF.Abs(enemy.HealthScale - session.SandboxHealthMultiplierForWave(10)) < 0.001f),
            "sandbox H hotkey advances the configured target health");
        Check.True(session.Enemies.All(enemy => enemy.SignalRole == EnemySignalRole.Restorer),
            "sandbox J hotkey assigns the selected signal role to manual targets");
        var sandboxRepairTarget = session.Enemies[0];
        sandboxRepairTarget.ApplyHealthDamage(sandboxRepairTarget.MaxHealth * 0.25f);
        var sandboxDamagedHealth = sandboxRepairTarget.Health;
        session.Enemies[1].ArmSignalAbility(0);
        session.TryActivateEnemySignal(session.Enemies[1]);
        Check.True(sandboxRepairTarget.Health > sandboxDamagedHealth,
            "manually spawned sandbox signals execute their normal game behavior");
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxResetPressed = true }, session);
        Check.Equal(0, session.Enemies.Count, "sandbox R hotkey resets test targets");
        Check.True(!tower.IsOverdriven && session.OverdriveCooldownRemaining <= 0,
            "sandbox R hotkey also resets Protocol state");

        var waveSignals = new List<EnemySignalRole>();
        session.EnemySpawned += enemy => waveSignals.Add(enemy.SignalRole);
        Check.True(session.StartSandboxWave(10), "sandbox can replay a selected campaign wave");
        Check.True(session.SandboxWaveActive && session.SandboxQueuedEnemies > 0,
            "campaign test wave exposes deployment progress");
        for (var step = 0; step < 4000 && session.SandboxWaveActive; step++) session.Update(0.05f);
        Check.True(waveSignals.Count > 0, "campaign test wave uses normal timed enemy spawning");
        Check.True(session.Enemies.All(enemy => !enemy.IsSandboxImmortal), "campaign wave targets remain destructible");
        Check.True(waveSignals.All(role => role == EnemySignalRole.None),
            "sandbox campaign waves use their normal lineup while Wave Signals is off");
        session.ClearSandboxTargets();

        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxWaveSignalsPressed = true }, session);
        Check.True(session.SandboxWaveSignalsEnabled,
            "sandbox L hotkey enables Signal Gauntlet roles for campaign-wave tests");
        waveSignals.Clear();
        Check.True(session.StartSandboxWave(10), "sandbox can replay the same campaign wave with signals enabled");
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxWaveSignalsPressed = true }, session);
        Check.True(session.SandboxWaveSignalsEnabled,
            "Wave Signals cannot change partway through an active deployment");
        for (var step = 0; step < 4000 && waveSignals.All(role => role == EnemySignalRole.None); step++)
            session.Update(0.05f);
        Check.True(waveSignals.Any(role => role != EnemySignalRole.None),
            "enabled Wave Signals apply Signal Gauntlet roles to campaign-wave tests");
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SellPressed = true }, session);
        Check.Equal(0, session.Towers.Count, "sandbox Delete hotkey removes only the selected tower");
        Check.True(session.Enemies.Count > 0, "removing one sandbox tower preserves active test targets");
        Check.True(session.TryPlaceTower("needle_turret", new Vector2(45, 200)),
            "sandbox can rebuild independently after removing one tower");
        sandboxUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { SandboxClearTowersPressed = true }, session);
        Check.Equal(0, session.Towers.Count, "sandbox can clear the entire tower layout independently of its targets");
        Check.True(session.Enemies.Count > 0, "sandbox C hotkey clears towers while preserving active test targets");

        var ui = new UIManager(null!);
        ui.ConfigureChallenges(content.Challenges.Values);
        ui.PrepareGameSetup(false);
        ui.HandleGameSetup(WorldInput(UIManager.SetupCardRectangle(2, 4, 5).Center.ToVector2()) with { LeftPressed = true });
        Check.Equal("sandbox_lab", ui.SelectedChallengeId, "solo setup exposes Sandbox Lab as a direct mode choice");
        ui.PrepareGameSetup(true);
        Check.Equal("standard", ui.SelectedChallengeId, "online setup excludes and safely leaves the solo-only sandbox");
    }

    private static void SandboxSelectedProtocolIsolation()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        var selected = Place(new Vector2(45, 200), true);
        var active = Place(new Vector2(190, 175), true);
        var cooling = Place(new Vector2(245, 175), true);
        var ready = Place(new Vector2(190, 340), true);
        var ordinary = Place(new Vector2(245, 340), false);
        var sharedAuto = Place(new Vector2(300, 340), false);
        var activations = new List<int>();
        session.TowerOverdriven += tower => activations.Add(tower.Id);

        active.ActivateOverdrive();
        cooling.ActivateOverdrive();
        cooling.TickVisual(cooling.Protocol.DurationSeconds + .5f);
        Check.True(!cooling.IsOverdriven && cooling.ApexProtocolCooldownRemaining > 0,
            "Apex fixture includes an inactive tower still on its individual cooldown");
        Check.True(session.TryToggleAutoProtocol(sharedAuto.Id) && session.TryOverdriveTower(sharedAuto.Id),
            "an unrelated ordinary tower owns the shared automatic slot and cooldown");
        Check.True(session.SpawnSandboxTargets("t1_crawler", 1, 1, "Elite", true),
            "deploy a durable priority target for natural Apex activation");
        session.Enemies.Single().SetSandboxPathDistance(280, session.Map.Path);
        Check.True(session.StartSandboxWave(1) && session.SandboxWaveActive,
            "Protocol isolation is exercised during a running authored Sandbox wave");
        activations.Clear();

        var activeDuration = active.OverdriveRemaining;
        var activeCooldown = active.ApexProtocolCooldownRemaining;
        var coolingCooldown = cooling.ApexProtocolCooldownRemaining;
        var sharedCooldown = session.OverdriveCooldownRemaining;
        Check.True(session.TestSandboxProtocol(selected.Id), "start only the selected Apex Protocol test");
        Check.True(selected.IsOverdriven && activations.SequenceEqual(new[] { selected.Id }),
            "manual Sandbox activation emits exactly the selected tower's activation");
        AssertOtherTimers(activeDuration, activeCooldown, coolingCooldown, sharedCooldown);
        Check.True(!ready.IsOverdriven && ready.ApexProtocolCooldownRemaining == 0,
            "manual testing does not activate an unrelated ready Apex tower");

        const float step = DeterministicSessionRunner.FixedStepSeconds;
        session.Update(step);
        Check.True(ready.IsOverdriven && activations.SequenceEqual(new[] { selected.Id, ready.Id }),
            "the next live-wave tick preserves natural activation of a ready Apex without retriggering its neighbors");
        AssertOtherTimers(activeDuration - step, activeCooldown - step,
            coolingCooldown - step, sharedCooldown - step);

        activeDuration = active.OverdriveRemaining;
        activeCooldown = active.ApexProtocolCooldownRemaining;
        coolingCooldown = cooling.ApexProtocolCooldownRemaining;
        sharedCooldown = session.OverdriveCooldownRemaining;
        var readyDuration = ready.OverdriveRemaining;
        var readyCooldown = ready.ApexProtocolCooldownRemaining;
        Check.True(session.ResetSandboxProtocol(selected.Id), "reset only the selected Apex Protocol test");
        Check.True(!selected.IsOverdriven && selected.ApexProtocolCooldownRemaining == 0,
            "the selected Apex's active duration and individual cooldown are reset");
        AssertOtherTimers(activeDuration, activeCooldown, coolingCooldown, sharedCooldown);
        Check.Nearly(readyDuration, ready.OverdriveRemaining, "reset preserves the naturally activated Apex duration");
        Check.Nearly(readyCooldown, ready.ApexProtocolCooldownRemaining, "reset preserves the naturally activated Apex cooldown");
        session.Update(step);
        Check.True(activations.SequenceEqual(new[] { selected.Id, ready.Id, selected.Id }),
            "only the reset Apex may naturally reactivate on the next live-wave tick");
        Check.True(!cooling.IsOverdriven && cooling.ApexProtocolCooldownRemaining > 0,
            "an unrelated cooling Apex is not rearmed by selected activation or reset");

        var ui = new UIManager(null!);
        Check.True(session.TrySelectTower(ordinary.Id), "select an ordinary tower while other Apex Protocols are active");
        activeDuration = active.OverdriveRemaining;
        activeCooldown = active.ApexProtocolCooldownRemaining;
        coolingCooldown = cooling.ApexProtocolCooldownRemaining;
        sharedCooldown = session.OverdriveCooldownRemaining;
        ui.HandleGameplayInput(WorldInput(Vector2.Zero) with { OverdrivePressed = true }, session);
        Check.True(ordinary.IsOverdriven && activations[^1] == ordinary.Id,
            "Sandbox E starts the selected ordinary tower despite unrelated active Apex Protocols and a shared cooldown");
        AssertOtherTimers(activeDuration, activeCooldown, coolingCooldown, sharedCooldown);
        ui.HandleGameplayInput(WorldInput(Vector2.Zero) with { OverdrivePressed = true }, session);
        Check.True(!ordinary.IsOverdriven, "Sandbox E resets the selected ordinary tower's active test");
        AssertOtherTimers(activeDuration, activeCooldown, coolingCooldown, sharedCooldown);

        Check.True(session.TrySelectTower(cooling.Id), "select a cooling Apex tower");
        ui.HandleGameplayInput(WorldInput(Vector2.Zero) with { OverdrivePressed = true }, session);
        Check.True(!cooling.IsOverdriven && cooling.ApexProtocolCooldownRemaining == 0,
            "Sandbox E resets a selected Apex's individual cooldown without restarting it");
        Check.Nearly(activeDuration, active.OverdriveRemaining, "cooldown reset preserves unrelated active Apex duration");
        Check.Nearly(activeCooldown, active.ApexProtocolCooldownRemaining, "cooldown reset preserves unrelated active Apex cooldown");
        Check.Nearly(sharedCooldown, session.OverdriveCooldownRemaining, "cooldown reset preserves the unrelated shared timer");

        session.BeginPlacement("needle_turret");
        Check.True(session.SelectedTower is null, "placement clears the Protocol selection");
        var beforeNoSelection = session.Towers.Select(tower => (tower.OverdriveRemaining, tower.ApexProtocolCooldownRemaining)).ToArray();
        var activationCount = activations.Count;
        ui.HandleGameplayInput(WorldInput(Vector2.Zero) with { OverdrivePressed = true }, session);
        Check.True(beforeNoSelection.SequenceEqual(session.Towers.Select(tower => (tower.OverdriveRemaining, tower.ApexProtocolCooldownRemaining))),
            "Sandbox E without a selected tower leaves every Protocol timer unchanged");
        Check.Equal(activationCount, activations.Count, "Sandbox E without selection emits no Protocol activation");
        Check.Nearly(sharedCooldown, session.OverdriveCooldownRemaining, "Sandbox E without selection leaves shared cooldown unchanged");
        Check.Equal(sharedAuto.Id, session.AutoOverdriveTowerId, "selected Protocol tests preserve an unrelated shared automatic slot");
        Check.True(session.SandboxWaveActive, "selected Protocol controls preserve the live Sandbox wave");

        TowerInstance Place(Vector2 position, bool apex)
        {
            Check.True(session.TryPlaceTower("needle_turret", position), "place a Protocol isolation fixture");
            var tower = session.SelectedTower!;
            if (apex)
                Check.True(tower.TryChooseDoctrine("needle_cycler") && tower.TrySpecialize("rail_pin") && tower.TryApexUpgrade(),
                    "prepare an authored Apex Needle Turret");
            return tower;
        }

        void AssertOtherTimers(float expectedActiveDuration, float expectedActiveCooldown,
            float expectedCoolingCooldown, float expectedSharedCooldown)
        {
            Check.Nearly(expectedActiveDuration, active.OverdriveRemaining, "unrelated active Apex duration is preserved");
            Check.Nearly(expectedActiveCooldown, active.ApexProtocolCooldownRemaining, "unrelated active Apex cooldown is preserved");
            Check.True(!cooling.IsOverdriven, "unrelated cooling Apex remains inactive");
            Check.Nearly(expectedCoolingCooldown, cooling.ApexProtocolCooldownRemaining, "unrelated cooling Apex cooldown is preserved");
            Check.Nearly(expectedSharedCooldown, session.OverdriveCooldownRemaining, "unrelated shared cooldown is preserved");
            Check.Equal(sharedAuto.Id, session.AutoOverdriveTowerId, "unrelated shared automatic assignment is preserved");
        }
    }

    private static void SandboxPulsePlates()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var session = new GameSession(content, "foundry_loop", "hard", "sandbox_lab");
        var ui = new UIManager(null!);
        var position = session.Map.Path.GetPosition(100);
        var credits = session.Economy.Credits;

        Check.True(session.PulsePlatesEnabled && !session.TacticalSystemsEnabled,
            "sandbox exposes Pulse Plates independently of reserve production");
        Check.True(!session.CanDirectPurchaseEmergencyDefense && session.EmergencyInventory == 0,
            "sandbox plate access does not rely on purchased or stored inventory");
        ui.HandleGameplayInput(WorldInput(position) with { EmergencyPressed = true }, session);
        Check.Equal(TacticalPlacementKind.PulsePlate, session.TacticalPlacement,
            "sandbox Q hotkey selects the normal plate placement tool");
        session.HandleWorldInput(WorldInput(position));
        Check.True(session.HasPlacementPreview && session.PlacementFailure == PlacementFailure.None,
            "sandbox plates expose a legal snapped preview before any targets are active");
        var commands = new List<GameCommand>();
        session.HandleWorldInput(WorldInput(position) with { LeftPressed = true }, commands.Add);
        Check.Equal(1, commands.Count, "sandbox placement emits one ordinary defense command");
        Check.True(GameCommandProcessor.Apply(session, commands[0]).Accepted,
            "sandbox plate placement uses the validated defense command");
        Check.Equal(credits, session.Economy.Credits, "sandbox plate placement is free");
        Check.True(session.EmergencyInventory == 0 && session.EmergencyDirectPurchasesThisWave == 0,
            "sandbox plate placement leaves campaign reserve accounting untouched");
        Check.Equal(PlacementFailure.OverlapsDefense,
            session.ValidateTacticalPlacement(TacticalPlacementKind.PulsePlate, position),
            "sandbox retains plate spacing restrictions");
        Check.Equal(PlacementFailure.MustBeOnPath,
            session.ValidateTacticalPlacement(TacticalPlacementKind.PulsePlate, new Vector2(45, 200)),
            "sandbox plates still require a road position");
        Check.Equal(PlacementFailure.TacticalSystemsDisabled,
            session.ValidateTacticalPlacement(TacticalPlacementKind.ChargeForge, new Vector2(45, 200)),
            "sandbox plate access does not enable the Plate Forge");

        var plate = session.EmergencyDefenses.Single();
        Check.True(session.SpawnSandboxTargets("t1_crawler", 1, 1, "Standard", true),
            "sandbox creates a durable plate test target");
        for (var step = 0; step < 200 && plate.ChargesRemaining == plate.Definition.Charges; step++)
            session.Update(0.05f);
        Check.True(plate.ChargesRemaining < plate.Definition.Charges,
            "sandbox targets trigger normal plate damage and control during session updates");
        Check.True(session.Enemies[0].StatusEffects.SlowFactor < 1,
            "sandbox plate pulses retain their normal slow effect");
        session.ClearSandboxTargets();
        Check.True(session.EmergencyDefenses.Contains(plate),
            "clearing sandbox targets preserves the plate layout");
        session.ResetSandboxExperiment();
        Check.Equal(0, session.EmergencyDefenses.Count, "sandbox experiment reset clears deployed plates");
        Check.True(session.TryDeployEmergencyDefense(position),
            "sandbox can replace plates after an experiment reset without buying inventory");
        Check.True(session.StartSandboxWave(1), "sandbox starts a wave with a deployed plate");
        Check.True(session.TryDeployEmergencyDefense(session.Map.Path.GetPosition(200)),
            "sandbox also deploys plates during authored-wave tests");

        session.ResetSandboxExperiment();
        var definition = content.Tactics.EmergencyDefense;
        for (var distance = definition.EndpointClearance;
             distance < session.Map.Path.TotalLength - definition.EndpointClearance &&
             session.EmergencyDefenses.Count < definition.MaximumActive;
             distance += definition.MinimumSpacing + 8)
        {
            var candidate = session.Map.Path.GetPosition(distance);
            if (session.ValidateTacticalPlacement(TacticalPlacementKind.PulsePlate, candidate) == PlacementFailure.None)
                Check.True(session.TryDeployEmergencyDefense(candidate), "sandbox fills valid plate slots");
        }
        Check.Equal(definition.MaximumActive, session.EmergencyDefenses.Count,
            "sandbox supports the full authored plate capacity");
        Check.Equal(PlacementFailure.DefenseCapacityReached,
            session.ValidateTacticalPlacement(TacticalPlacementKind.PulsePlate, position),
            "unlimited sandbox availability preserves the active plate cap");
        session.BeginPlacement("needle_turret");
        ui.HandleGameplayInput(WorldInput(position) with { EmergencyPressed = true }, session);
        Check.True(session.PlacementTowerId == "needle_turret" && session.TacticalPlacement == TacticalPlacementKind.None,
            "Q leaves the current Sandbox tool selected when the Plate field is full");
    }

    private static void ProfileMatrixStateReconstruction()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        var combinations = 0;
        foreach (var map in content.Maps.Values)
        foreach (var difficulty in content.Difficulties.Values)
        foreach (var challenge in content.Challenges.Values.Where(challenge => !challenge.IsSandbox))
        {
            var session = new GameSession(content, map.Id, difficulty.Id, challenge.Id);
            var saved = GameSession.RestoreSaveGame(content, session.CaptureSaveGame());
            Check.Equal(map.Id, saved.Map.Definition.Id, $"{map.Id}/{difficulty.Id}/{challenge.Id} save map");
            Check.Equal(difficulty.Id, saved.DifficultyId, $"{map.Id}/{difficulty.Id}/{challenge.Id} save difficulty");
            Check.Equal(challenge.Id, saved.ChallengeId, $"{map.Id}/{difficulty.Id}/{challenge.Id} save directive");
            Check.Equal(SessionChecksum.Compute(session, 0), SessionChecksum.Compute(saved, 0),
                $"{map.Id}/{difficulty.Id}/{challenge.Id} save checksum");

            session.ConfigureCoOp(1);
            var snapshot = session.CaptureCoOpState(17, 0, false);
            Check.True(CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope
            {
                Type = CoOpMessageType.StateSnapshot,
                PlayerId = 1,
                Tick = snapshot.Tick,
                State = snapshot
            }), $"{map.Id}/{difficulty.Id}/{challenge.Id} snapshot envelope");
            var peer = GameSession.RestoreCoOpState(content, snapshot, 2);
            Check.Equal(SessionChecksum.Compute(session, 17), SessionChecksum.Compute(peer, 17),
                $"{map.Id}/{difficulty.Id}/{challenge.Id} peer checksum");

            Check.True(session.StartNextWave(), $"{map.Id}/{difficulty.Id}/{challenge.Id} starts authored opener");
            for (var step = 0; step < 100 && session.Enemies.Count == 0; step++) session.Update(0.05f);
            Check.True(session.Waves.IsActive && session.Enemies.Count > 0,
                $"{map.Id}/{difficulty.Id}/{challenge.Id} opener enters live combat");
            var activeSnapshot = session.CaptureCoOpState(31, 0, false);
            Check.True(CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope
            {
                Type = CoOpMessageType.StateSnapshot,
                PlayerId = 1,
                Tick = activeSnapshot.Tick,
                State = activeSnapshot
            }), $"{map.Id}/{difficulty.Id}/{challenge.Id} active snapshot envelope");
            var activePeer = GameSession.RestoreCoOpState(content, activeSnapshot, 2);
            Check.Equal(SessionChecksum.Compute(session, 31), SessionChecksum.Compute(activePeer, 31),
                $"{map.Id}/{difficulty.Id}/{challenge.Id} active peer checksum");
            combinations++;
        }

        Check.Equal(content.Maps.Count * content.Difficulties.Count * content.Challenges.Values.Count(challenge => !challenge.IsSandbox), combinations,
            "every competitive gameplay profile reconstructs through save and co-op state");
    }

    private static void HighResolutionViewport()
    {
        Check.True(!PlatformCapabilities.StagedRuntimeTransitions,
            "desktop transitions directly into a prepared defense");
        Check.Equal(2560, GameConstants.RenderWidth, "supersampled render width");
        Check.Equal(1440, GameConstants.RenderHeight, "supersampled render height");
        Check.Equal(2, GameConstants.RenderScaleForOutput(1280, 720),
            "small outputs retain the 2x supersampled scene");
        Check.Equal(2, GameConstants.RenderScaleForOutput(2560, 1440),
            "QHD output uses the canonical 2x scene");
        Check.Equal(3, GameConstants.RenderScaleForOutput(3840, 2160),
            "4K output uses a native 3x scene");
        Check.Equal(2, GameConstants.RenderScaleForOutput(5120, 1440),
            "ultrawide letterboxing does not allocate an unnecessary 4K scene");
        Check.Equal(3, GameConstants.RenderScaleForOutput(7680, 4320),
            "render density remains capped at 4K");
        var transform = new ViewportTransform();
        transform.Update(2048, 1125);
        Check.Equal(new Rectangle(24, 0, 2000, 1125), transform.DestinationRectangle, "centered fullscreen letterbox");
        Check.Nearly(0, transform.ScreenToLogical(new Point(24, 0)).X, "left canvas edge maps to logical zero");
        Check.Nearly(GameConstants.LogicalWidth, transform.ScreenToLogical(new Point(2024, 1125)).X, "right canvas edge maps to logical width");
        Check.Equal(new Point(320, 180),
            WindowLayout.Recenter(new Rectangle(640, 360, 1280, 720), 1920, 1080, 2560, 1440),
            "window size changes preserve the previous window center");
        Check.Equal(new Point(960, 540),
            WindowLayout.Recenter(new Rectangle(1700, 800, 800, 450), 1600, 900, 2560, 1440),
            "window growth clamps to the desktop instead of expanding offscreen");
        Check.Equal(new Microsoft.Xna.Framework.Point(0, 0),
            WindowLayout.Recenter(new Rectangle(100, 100, 1280, 720), 2560, 1440, 1920, 1080),
            "oversized window output anchors safely to the desktop origin");
        Check.Equal((1920, 1080),
            WindowLayout.FitClientInsideDesktop(1920, 1080, 2560, 1440),
            "ordinary windowed presets retain their exact client resolution");
        Check.Equal((2389, 1344),
            WindowLayout.FitClientInsideDesktop(2560, 1440, 2560, 1440),
            "desktop-sized windowed presets reserve room for window decorations");
    }

    private static void PersistentUserSettings()
    {
        var settings = new UserSettings { WindowWidth = 10, WindowHeight = 9000, SfxVolume = -2, MusicVolume = 4 };
        settings.Normalize();
        Check.Equal(320, settings.WindowWidth, "minimum persisted window width");
        Check.Equal(4320, settings.WindowHeight, "maximum persisted window height");
        Check.Nearly(0, settings.SfxVolume, "sound volume clamp");
        Check.Nearly(1, settings.MusicVolume, "music volume clamp");
        Check.True(!settings.ShowHotkeyBadges, "hotkey badges are hidden by default");
        Check.Nearly(0.68f, AudioManager.MusicActivityTarget(false, 200, true),
            "downtime music remains restrained regardless of queued pressure");
        Check.True(AudioManager.MusicActivityTarget(true, 70, false) >
                   AudioManager.MusicActivityTarget(true, 0, false),
            "active music rises with live battlefield pressure");
        Check.Nearly(1, AudioManager.MusicActivityTarget(true, 70, true),
            "boss pressure reaches the bounded music peak");
        Check.True(AudioManager.CombatCueCooldown("needle_turret") < AudioManager.CombatCueCooldown("siege_mortar"),
            "rapid and heavy tower impact cues use different anti-crowding cadences");
        Check.True(AudioManager.CombatCueCooldown("signal_beacon") >= 0.4f,
            "support contribution chimes stay sparse in dense defenses");

        settings.CaptureWindowedClientSize(1280, 720);
        Check.Equal((1280, 720), settings.ResolveBackBufferSize(2560, 1440),
            "windowed output uses the remembered client size");
        Check.True(settings.CaptureWindowedClientSize(1475, 830),
            "manual window resizing updates the persisted client size");
        Check.True(!settings.CaptureWindowedClientSize(1475, 830),
            "unchanged client bounds do not trigger redundant persistence");
        settings.CaptureWindowedClientSize(1280, 720);

        var ui = new UIManager(null!);
        ui.ConfigureSettings(settings);
        Check.Equal(UiAction.Settings,
            ui.HandleMainMenu(WorldInput(ui.MainMenuActionBounds(UiAction.Settings).Center.ToVector2()) with { LeftPressed = true }),
            "main menu settings button");
        Check.Equal(UiAction.ApplySettings,
            ui.HandleSettingsInput(WorldInput(new Vector2(500, 245)) with { LeftPressed = true }),
            "display mode changes apply immediately");
        Check.True(UIManager.RestartPreservationLabel.Contains("Manual saves are kept", StringComparison.Ordinal),
            "restart confirmation explicitly preserves manual saves");
        Check.True(settings.Fullscreen, "settings UI toggles fullscreen");
        Check.Equal(UiAction.None,
            ui.HandleSettingsInput(WorldInput(Vector2.Zero) with { NavigateLeftPressed = true }),
            "settings ignores keyboard adjustment so there is no hidden focus");
        Check.Equal(0, ui.SelectedSettingsIndex, "settings keyboard input does not move selection");
        Check.Equal(1280, settings.WindowWidth, "fullscreen preserves the selected windowed size");
        Check.Equal((2560, 1440), settings.ResolveBackBufferSize(2560, 1440),
            "fullscreen resolves to the desktop-sized backbuffer");
        Check.Equal(UiAction.ApplySettings,
            ui.HandleSettingsInput(WorldInput(new Vector2(500, 245)) with { LeftPressed = true }),
            "display mode returns to windowed operation");
        Check.True(!settings.Fullscreen, "windowed display mode is restored");
        Check.Equal(UiAction.None,
            ui.HandleSettingsInput(WorldInput(Vector2.Zero) with { EnterPressed = true }),
            "settings ignores keyboard activation");
        ui.HandleSettingsInput(WorldInput(UIManager.SettingsCategoryBounds(2).Center.ToVector2()) with { LeftPressed = true });
        Check.Equal(UiAction.ApplySettings,
            ui.HandleSettingsInput(WorldInput(new Vector2(640, 269)) with { LeftPressed = true }),
            "auto-start setting applies immediately");
        Check.True(settings.AutoStartWaves, "auto-start setting toggles on");
        Check.Equal(0, settings.AutoStartDelaySeconds, "auto-start begins with the instant cadence");
        ui.HandleSettingsInput(WorldInput(new Vector2(640, 269)) with { LeftPressed = true });
        Check.Equal(3, settings.AutoStartDelaySeconds, "auto-start cycles to a short planning break");
        ui.HandleSettingsInput(WorldInput(new Vector2(640, 269)) with { LeftPressed = true });
        Check.Equal(5, settings.AutoStartDelaySeconds, "auto-start cycles to a medium planning break");
        ui.HandleSettingsInput(WorldInput(new Vector2(640, 269)) with { LeftPressed = true });
        Check.Equal(10, settings.AutoStartDelaySeconds, "auto-start preserves the full planning-break option");
        ui.HandleSettingsInput(WorldInput(new Vector2(640, 269)) with { LeftPressed = true });
        Check.True(!settings.AutoStartWaves, "auto-start cadence cycle returns to off");
        ui.HandleSettingsInput(WorldInput(new Vector2(790, 269)) with { LeftPressed = true });
        Check.True(settings.AutoStartWaves && settings.AutoStartDelaySeconds == 10,
            "the previous cadence arrow wraps from off to the longest delay");
        ui.HandleSettingsInput(WorldInput(new Vector2(894, 269)) with { LeftPressed = true });
        Check.True(!settings.AutoStartWaves, "the next cadence arrow wraps back to off");
        Check.Equal(5, ui.SelectedSettingsIndex, "clicked auto-start control remains identifiable");
        Check.Equal(UiAction.ApplySettings,
            ui.HandleSettingsInput(WorldInput(new Vector2(640, 339)) with { LeftPressed = true }),
            "hotkey badge setting applies immediately");
        Check.True(settings.ShowHotkeyBadges, "hotkey badges can be shown without changing shortcuts");
        Check.Equal(6, ui.SelectedSettingsIndex, "clicked hotkey badge control remains identifiable");
        ui.HandleSettingsInput(WorldInput(UIManager.SettingsCategoryBounds(1).Center.ToVector2()) with { LeftPressed = true });
        var initialMusic = settings.MusicVolume;
        foreach (var point in new[] { new Vector2(370, 339), new Vector2(902, 339), new Vector2(700, 316) })
        {
            Check.Equal(UiAction.None, ui.HandleSettingsInput(WorldInput(point) with { LeftPressed = true, LeftDown = true }),
                "the label and margins do not start a drag");
            Check.Nearly(initialMusic, settings.MusicVolume, "clicks outside the slider preserve the volume");
        }
        Check.Equal(UiAction.PreviewSettings,
            ui.HandleSettingsInput(WorldInput(new Vector2(700, 339)) with { LeftPressed = true, LeftDown = true }),
            "pressing the music slider previews its value immediately");
        Check.Equal(4, ui.SelectedSettingsIndex, "clicked music control remains identifiable");
        Check.Nearly(0.5f, settings.MusicVolume, "music slider snaps to five-percent intervals");
        Check.Equal(UiAction.PreviewSettings,
            ui.HandleSettingsInput(WorldInput(new Vector2(770, 339)) with { LeftDown = true }),
            "dragging the music slider continues to preview volume");
        Check.Nearly(0.75f, settings.MusicVolume, "music slider follows the held pointer");
        Check.Equal(UiAction.ApplySettings,
            ui.HandleSettingsInput(WorldInput(new Vector2(840, 339)) with { LeftReleased = true }),
            "releasing the music slider commits its value");
        Check.Nearly(1, settings.MusicVolume, "music slider reaches full volume without wrapping");
        ui.HandleSettingsInput(WorldInput(new Vector2(560, 339)) with { LeftPressed = true, LeftDown = true });
        Check.Nearly(0, settings.MusicVolume, "pressing the left endpoint mutes the channel");
        ui.HandleSettingsInput(WorldInput(new Vector2(902, 339)) with { LeftReleased = true });
        Check.Nearly(1, settings.MusicVolume, "a drag released beyond the rail reaches the far endpoint");
        Check.Equal(UiAction.CloseSettings,
            ui.HandleSettingsInput(WorldInput(Vector2.Zero) with { EscapePressed = true }),
            "escape closes settings safely");

        var directory = Path.Combine(Path.GetTempPath(), $"MaximalBastionSettings-{Guid.NewGuid():N}");
        try
        {
            var repository = new UserSettingsRepository(directory);
            Directory.CreateDirectory(directory);
            File.WriteAllText(repository.SettingsPath, "{\"SchemaVersion\":1,\"WindowWidth\":1280,\"WindowHeight\":720}");
            Check.True(!repository.Load().ShowHotkeyBadges,
                "settings without a badge preference default to hidden badges");
            repository.Save(new UserSettings { WindowWidth = 1600, WindowHeight = 900, SfxVolume = 0.25f, MusicVolume = 0.10f, ShowHotkeyBadges = false, AutoStartWaves = true, AutoStartDelaySeconds = 5 });
            repository.Save(new UserSettings { WindowWidth = 1920, WindowHeight = 1080, SfxVolume = 0.75f, MusicVolume = 0.35f });
            Check.Equal(1920, repository.Load().WindowWidth, "settings repository loads its current generation");
            File.WriteAllText(repository.SettingsPath, "{ interrupted");
            var recovered = repository.Load();
            Check.Equal(1600, recovered.WindowWidth, "corrupt settings recover from the previous valid generation");
            Check.Nearly(0.25f, recovered.SfxVolume, "settings recovery preserves audio choices");
            Check.Nearly(0.10f, recovered.MusicVolume, "settings recovery preserves music choices");
            Check.True(!recovered.ShowHotkeyBadges, "settings recovery preserves the hotkey badge preference");
            Check.True(recovered.AutoStartWaves, "settings recovery preserves auto-start preference");
            Check.Equal(5, recovered.AutoStartDelaySeconds, "settings recovery preserves auto-start cadence");

            repository.Save(new UserSettings { WindowWidth = 2560, WindowHeight = 1440, SfxVolume = float.NaN, MusicVolume = float.NaN });
            Check.Nearly(0.65f, repository.Load().SfxVolume, "nonfinite runtime volume normalizes before persistence");
            Check.Nearly(0.20f, repository.Load().MusicVolume, "nonfinite music volume normalizes before persistence");
            File.WriteAllText(repository.SettingsPath, "not json");
            Check.Equal(1600, repository.Load().WindowWidth,
                "saving after corruption does not overwrite the last known-good settings backup");
            using (var oversized = File.Create(repository.SettingsPath))
                oversized.SetLength(UserSettingsRepository.MaximumSettingsFileBytes + 1);
            Check.Equal(1600, repository.Load().WindowWidth,
                "oversized settings primary is rejected before allocation and recovers from backup");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static void ProceduralAudioMastering()
    {
        const float standardTonePeak = 0.34f;
        var routineGain = AudioManager.MasteredOneShotGain(standardTonePeak, 0.72f);
        var routinePeak = standardTonePeak * routineGain;
        Check.True(routinePeak > AudioManager.OneShotCompressionThreshold,
            "routine event cues remain present after mastering");
        Check.True(routinePeak <= AudioManager.OneShotPeakLimit,
            "routine event cues retain mix headroom");

        var loudGain = AudioManager.MasteredOneShotGain(standardTonePeak, 1);
        Check.Nearly(AudioManager.OneShotPeakLimit, standardTonePeak * loudGain,
            "loud one-shot cues meet the shared peak ceiling");

        const float killPeak = 0.211f;
        const float killGain = 0.24f;
        Check.Nearly(killGain, AudioManager.MasteredOneShotGain(killPeak, killGain),
            "quiet frequent cues remain below the compressor threshold");
        Check.Nearly(0, AudioManager.MasteredOneShotGain(float.NaN, 1),
            "invalid source levels are muted safely");
    }

    private static void BrowserOneShotAudioParameters()
    {
        var previous = PlatformServices.ImmediateOneShotAudioParametersSetter;
        try
        {
            var transitions = new List<bool>();
            var played = false;
            PlatformServices.ImmediateOneShotAudioParametersSetter = enabled => transitions.Add(enabled);
            PlatformServices.PlayWithImmediateOneShotAudioParameters(() => played = true);
            Check.True(played, "one-shot playback runs inside the browser parameter guard");
            Check.Equal(2, transitions.Count, "one-shot playback brackets the browser gain update");
            Check.True(transitions[0] && !transitions[1],
                "browser gain updates enable immediate assignment only around one-shot playback");

            played = false;
            PlatformServices.ImmediateOneShotAudioParametersSetter = enabled =>
            {
                if (enabled) throw new InvalidOperationException("browser audio bridge unavailable");
            };
            PlatformServices.PlayWithImmediateOneShotAudioParameters(() => played = true);
            Check.True(played, "one-shot playback remains available if the browser gain guard is unavailable");
        }
        finally
        {
            PlatformServices.ImmediateOneShotAudioParametersSetter = previous;
        }
    }

    private static void TacticalColorPalette()
    {
        Check.Equal(new Color(6, 11, 22), ColorPalette.Canvas, "night-grid foundation is resolution independent");
        Check.True(ColorPalette.ContrastRatio(ColorPalette.Paper, ColorPalette.PanelAlt) >= 10,
            "primary HUD text has strong contrast on raised panels");
        Check.True(ColorPalette.ContrastRatio(ColorPalette.Muted, ColorPalette.PanelAlt) >= 4.5f,
            "secondary HUD text remains readable");
        foreach (var accent in new[] { ColorPalette.Cyan, ColorPalette.Gold, ColorPalette.Coral,
                     ColorPalette.Violet, ColorPalette.Auto, ColorPalette.GreenText })
        {
            Check.True(ColorPalette.ContrastRatio(accent, ColorPalette.PanelAlt) >= 4.5f,
                "semantic neon text is readable on dark panels");
            Check.True(ColorPalette.ContrastRatio(ColorPalette.Paper, ColorPalette.Surface(accent, .24f)) >= 4.5f,
                "hovered controls retain readable text");
        }
        Check.Equal(ColorPalette.Paper, ColorPalette.AutoMarker, "automation uses a neutral white battlefield marker");
        Check.True(ColorPalette.Auto != ColorPalette.Cyan && ColorPalette.Auto != ColorPalette.Coral,
            "automation remains distinct from both co-op players");
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        foreach (var tower in content.Towers.Values)
        {
            Check.Equal(NightGridArt.TowerAccent(tower.Id), tower.Visual.PrimaryColor,
                $"{tower.Id} combat light and hardware share the same palette");
            Check.True(ColorPalette.ContrastRatio(tower.Visual.AccentColor, ColorPalette.PanelAlt) >= 3,
                $"{tower.Id} tower accent contrasts with panel surfaces");
        }
    }


    private static void MapRosterAndPowerNodes()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        var relay = content.Maps["relay_divide"];
        var prism = content.Maps["prism_circuit"];
        var crosswind = content.Maps["crosswind_basin"];
        Check.Equal(4, content.Maps.Values.Select(map => map.Background.Motif).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            "each arena has a distinct background motif");
        Check.Equal(4, content.Maps.Values.Select(map => map.PathVisual.Style).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            "each arena has a distinct route treatment");
        Check.Equal(content.Maps.Count,
            content.Maps.Values.Select(map => map.WaveSet).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            "each arena references a distinct campaign identity");
        Check.Equal(content.Maps.Count,
            content.Maps.Values
                .Select(map => JsonSerializer.Serialize(content.WaveSets[map.WaveSet].Waves, ContentJson.Options))
                .Distinct(StringComparer.Ordinal)
                .Count(),
            "each arena has an independently authored wave roster");
        Check.True(content.Maps.Values.All(map => !map.Background.Motif.Equals("none", StringComparison.OrdinalIgnoreCase)),
            "every arena opts into a visual identity motif");
        var foundry = content.Maps["foundry_loop"];
        Check.Equal("foundry_floor", foundry.Background.Motif, "Foundry uses its distinct industrial floor motif");
        Check.True(foundry.Description.Contains("furnace", StringComparison.OrdinalIgnoreCase) &&
            foundry.Description.Contains("transfer lanes", StringComparison.OrdinalIgnoreCase) &&
            foundry.Description.Contains("work decks", StringComparison.OrdinalIgnoreCase),
            "Cinderworks describes its furnace complex and transfer lanes");
        var mapNames = new Dictionary<string, string>
        {
            ["foundry_loop"] = "Cinderworks", ["crosswind_basin"] = "Rainline Heights",
            ["prism_circuit"] = "Prism Nullspace", ["relay_divide"] = "Helix Reactor"
        };
        foreach (var map in content.Maps.Values)
        {
            Check.Equal(mapNames[map.Id], map.DisplayName, "district names preserve persistent map IDs");
            var palette = ColorPalette.Environment(map.PathVisual.Style);
            Check.Equal(palette.Ground, map.Background.BaseColor, $"{map.Id} authored ground matches its environment");
            Check.Equal(palette.Lane, map.PathVisual.BaseColor, $"{map.Id} authored lane matches its environment");
            Check.True(ColorPalette.ContrastRatio(palette.Edge, palette.Ground) >= 3,
                $"{map.Id} lane and deck edges are legible against the environment");
        }
        Check.Equal("foundry", content.Maps["foundry_loop"].PathVisual.Style, "Foundry uses a molten industrial channel");
        Check.Equal("prism", prism.PathVisual.Style, "Prism uses a continuous refracted light ribbon");
        Check.Equal("trail", crosswind.PathVisual.Style, "Crosswind preserves its authored route style identifier");
        Check.Equal("surge", relay.PathVisual.Style, "Surge uses a static energy trench");
        Check.True(content.Maps.Values.All(map => map.Background.Motif is not ("braces" or "currents" or "facets" or "traces")),
            "legacy repeated arrow, trace, and square-dash motifs are removed");
        foreach (var map in content.Maps.Values)
        {
            var regions = map.BuildableRegions.Select(region => region.ToRectangle()).ToArray();
            for (var first = 0; first < regions.Length; first++)
            for (var second = first + 1; second < regions.Length; second++)
                Check.True(!regions[first].Intersects(regions[second]),
                    $"{map.Id} build zones {first} and {second} do not visually overlap");
        }
        Check.Equal(0, crosswind.PowerNodes.Count, "Crosswind relies on crossfire geometry rather than power nodes");
        Check.Equal("crosswind_waves", crosswind.WaveSet, "Crosswind has its own campaign");
        Check.True(content.WaveSets[crosswind.WaveSet].Waves[1].Groups.Any(x => x.EnemyId == "t2_runner"),
            "Crosswind introduces its runner theme immediately");
        var crosswindSession = new GameSession(content, crosswind.Id, "hard");
        Check.True(crosswindSession.TryPlaceTower("needle_turret", new Vector2(250, 320)),
            "Crosswind interior island accepts a practical tower placement");
        var crosswindNeedleRange = content.Towers["needle_turret"].Levels[0].Range;
        var crosswindCrossfirePoint = new Vector2(250, 320);
        Check.True(Vector2.Distance(crosswindCrossfirePoint, new Vector2(130, 320)) <= crosswindNeedleRange &&
            Vector2.Distance(crosswindCrossfirePoint, new Vector2(370, 320)) <= crosswindNeedleRange,
            "Crosswind rewards a centered opening Needle with dual-lane crossfire");
        Check.True(Vector2.Distance(new Vector2(238, 320), new Vector2(370, 320)) > crosswindNeedleRange,
            "Crosswind's opening crossfire remains a deliberate placement decision");
        var crosswindShardRange = content.Towers["shard_fan"].Levels[0].Range;
        Check.True(Vector2.Distance(crosswindCrossfirePoint, new Vector2(130, 320)) > crosswindShardRange,
            "Crosswind's base Shard Fan commits to one lane until its reach improves");
        var crosswindIntel = WaveIntel.AnalyzeCampaign(content.WaveSets[crosswind.WaveSet], content.Enemies);
        Check.Equal(2173, crosswindIntel.TotalContacts, "Crosswind campaign intel counts the authored roster");
        Check.Equal(139, crosswindIntel.PeakContacts, "Crosswind campaign intel identifies peak density");
        Check.True(crosswindIntel.OpeningThreats.Contains("FAST", StringComparison.Ordinal) && crosswindIntel.BossWave == 30,
            "Crosswind campaign intel exposes its opening identity and boss timing");
        var mapUi = new UIManager(null!);
        mapUi.ConfigureMaps(content.Maps.Values);
        Check.Equal("foundry_loop", mapUi.SelectedMapId, "arena selector starts on Foundry");
        mapUi.PrepareGameSetup(false);
        mapUi.HandleGameSetup(WorldInput(new Vector2(500, 150)) with { LeftPressed = true });
        Check.Equal("crosswind_basin", mapUi.SelectedMapId, "arena selector follows the authored order");
        Check.Equal(3, prism.PowerNodes.Count, "Prism has a restrained node roster");
        Check.Equal("prism_waves", prism.WaveSet, "Prism has its own campaign");
        Check.Equal("surge_waves", relay.WaveSet, "surge map has its own campaign");
        Check.True(content.WaveSets[relay.WaveSet].Waves[1].Groups.Any(x => x.EnemyId == "t2_runner"),
            "surge campaign introduces runners earlier than Foundry");
        Check.True(JsonSerializer.Serialize(content.WaveSets[relay.WaveSet].Waves) != JsonSerializer.Serialize(content.Waves.Waves),
            "map campaigns are authored independently");
        Check.Equal(9, relay.PowerNodes.Count, "surge node count");
        Check.True(relay.PowerNodes.All(x => x.Radius <= 42), "surge nodes stay compact");
        Check.True(relay.PowerNodes.Any(x => x.DamageBonus > 0), "damage node exists");
        Check.True(relay.PowerNodes.Any(x => x.ArmorPierceBonus > 0), "armor-pierce node exists");
        Check.True(content.Maps.Values.SelectMany(map => map.PowerNodes.Select(node => (map, node)))
                .All(entry => new MapRuntime(entry.map).IsBuildable(entry.node.Position.ToVector2())),
            "every advertised node center is directly placeable");

        var invalidNodeMap = JsonSerializer.Deserialize<MapDefinition>(
            JsonSerializer.Serialize(relay, ContentJson.Options), ContentJson.Options)!;
        invalidNodeMap.PowerNodes[0].Position = relay.Path[1];
        Check.Throws<InvalidDataException>(() => DataValidator.Validate(
                content.Towers.Values.ToList(), content.Enemies.Values.ToList(), invalidNodeMap,
                content.WaveSets[relay.WaveSet], content.Tactics),
            "content validation rejects an unusable node center");
        var session = new GameSession(content, relay.Id);
        Check.Equal("relay_divide", session.Map.Definition.Id, "selected map session");
        Check.True(session.TryPlaceTower("needle_turret", new Vector2(72, 285)), "tower on accelerator node");
        Check.Nearly(2.36f, session.GetEffectiveAttacksPerSecond(session.Towers[0]), "accelerator attack speed");
        Check.True(session.TryPlaceTower("needle_turret", new Vector2(285, 330)), "tower on amplifier node");
        Check.Nearly(9.2f, session.GetEffectiveDamage(session.Towers[1], 8), "amplifier damage");
        Check.True(session.TryPlaceTower("needle_turret", new Vector2(500, 330)), "tower on wideband node");
        Check.Nearly(137.5f, session.GetEffectiveRange(session.Towers[2]), "wideband range bonus");
        var defaultSession = new GameSession(content, "foundry_loop");
        Check.True(SessionChecksum.Compute(defaultSession, 0) != SessionChecksum.Compute(session, 0), "map identity contributes to checksum");
    }

    private static void PowerNodeTowerIntel()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        var session = new GameSession(content, "relay_divide");
        var position = new Vector2(285, 330);
        var nodes = session.Map.GetPowerNodes(position);
        Check.Equal(1, nodes.Count, "amplifier overlap count");
        Check.Equal("Amplifier Node", nodes[0].DisplayName, "specific overlapping node");
        Check.Equal("DAMAGE +15%", TowerInfo.PowerNodeBonus(nodes[0]), "node bonus label");
        Check.Equal("ON AMPLIFIER NODE", TowerInfo.ActiveBoostSources(default, nodes), "placed tower names its node");
        var beaconBuff = new TowerBuff(0.15f, 0.10f);
        Check.Equal("BEACON + AMPLIFIER NODE", TowerInfo.ActiveBoostSources(beaconBuff, nodes), "combined boost sources remain distinct");
        Check.Equal("BEACON", TowerInfo.ActiveBoostSources(beaconBuff, Array.Empty<PowerNodeData>()), "beacon-only source label");
        Check.Equal("DAMAGE 8>9.2", TowerInfo.PowerNodeStatChange(content.Towers["needle_turret"], content.Towers["needle_turret"].Levels[0], session.Map.GetPowerBuff(position)), "node stat delta");
        session.BeginPlacement("needle_turret");
        session.HandleWorldInput(WorldInput(position));
        var needle = content.Towers["needle_turret"];
        var placement = TowerInfo.PlacementStats(session, needle);
        Check.Equal("8 -> 9.2", TowerInfo.ComparisonStatValueText(placement.Single(s => s.Label == "DAMAGE")),
            "the Amplifier preview shows base and effective damage");
        Check.True(session.TryPlaceTower(needle.Id, position), "place the previewed Needle on the Amplifier");
        var placed = TowerInfo.ComparisonStats(needle, needle.Levels[0], powerBuff: session.Map.GetPowerBuff(position));
        Check.True(placement.Select(s => (s.Label, s.Value)).SequenceEqual(placed.Select(s => (s.Label, s.Value))),
            "placement values and order match purchased Intel");

        var covered = new GameSession(content, "foundry_loop");
        covered.Economy.AddCredits(500);
        Check.True(covered.TryPlaceTower("signal_beacon", new Vector2(190, 175)), "place a Beacon near the preview");
        covered.BeginPlacement(needle.Id);
        var pad = new Vector2(245, 175);
        covered.HandleWorldInput(WorldInput(pad));
        Check.Equal(137.5f, covered.PlacementRange(needle, pad), "preview range includes live Beacon support");
        var rangeStat = TowerInfo.PlacementStats(covered, needle).Single(s => s.Label == "RANGE");
        Check.Equal(covered.PlacementRange(needle, pad).ToString("0"), rangeStat.Value, "radius and Intel agree");
        Check.True(covered.TryPlaceTower(needle.Id, pad), "buy the covered Needle");
        covered.Update(1f / 60f);
        Check.Equal(covered.PlacementRange(needle, pad), covered.GetEffectiveRange(covered.SelectedTower!),
            "preview radius matches effective range after construction");
        Check.Equal("NO COMPATIBLE COMBAT STAT CHANGE", TowerInfo.PowerNodeStatChange(content.Towers["signal_beacon"], content.Towers["signal_beacon"].Levels[0], session.Map.GetPowerBuff(position)), "support compatibility warning");
    }

    private static void PauseControlFlow()
    {
        Check.Equal(UiAction.None,
            new UIManager(null!).HandlePausedInput(WorldInput(Vector2.Zero) with { EnterPressed = true }, Session()),
            "pause Enter cannot activate a command");
        var mouseOnlyUi = new UIManager(null!);
        Check.Equal(UiAction.None,
            mouseOnlyUi.HandlePausedInput(WorldInput(Vector2.Zero) with { NavigateDownPressed = true }, Session()),
            "pause Down cannot select a command");
        Check.Equal(UiAction.None,
            mouseOnlyUi.HandlePausedInput(WorldInput(Vector2.Zero) with { NavigateUpPressed = true, EnterPressed = true }, Session()),
            "pause arrow and Enter combinations remain inert");
        Check.Equal(UiAction.None,
            mouseOnlyUi.HandlePausedInput(WorldInput(Vector2.Zero) with { TabPressed = true }, Session()),
            "pause Tab cannot create keyboard focus");
        Check.Equal(UiAction.Resume,
            mouseOnlyUi.HandlePausedInput(WorldInput(UIManager.PauseResumeBounds.Center.ToVector2()) with { LeftPressed = true }, Session()),
            "pause Resume still requires and accepts a left click");
        var restartUi = new UIManager(null!);
        Check.Equal(UiAction.None,
            restartUi.HandlePausedInput(WorldInput(UIManager.PauseRestartBounds.Center.ToVector2()) with { LeftPressed = true }, Session()),
            "first pause-menu restart click arms confirmation");
        Check.Equal(UiAction.Restart,
            restartUi.HandlePausedInput(WorldInput(UIManager.PauseRestartBounds.Center.ToVector2()) with { LeftPressed = true }, Session()),
            "second pause-menu restart click confirms the reset");
        var coOpSession = SessionWithWave();
        coOpSession.ConfigureCoOp(2);
        Check.True(coOpSession.StartNextWave(), "co-op pause test enters an active wave");
        GameCommand? pauseRequest = null;
        Check.Equal(UiAction.None,
            new UIManager(null!).HandleGameplayInput(
                WorldInput(Vector2.Zero) with { EscapePressed = true }, coOpSession, command => pauseRequest = command, 2),
            "co-op Escape requests a shared pause without opening a divergent local overlay");
        Check.True(pauseRequest is { Type: GameCommandType.SetPaused, PlayerId: 2, Paused: true },
            "co-op pause request carries the desired authoritative state");

        var coOpUi = new UIManager(null!);
        Check.True(coOpSession.SetCoOpPaused(true, 1), "co-op test enters authoritative pause");
        GameCommand? blockedPauseCommand = null;
        Check.Equal(UiAction.None,
            coOpUi.HandleGameplayInput(
                WorldInput(new Vector2(50, 200)) with { LeftPressed = true, TowerHotkey = 1, EmergencyPressed = true },
                coOpSession, command => blockedPauseCommand = command, 2),
            "shared pause consumes battlefield construction input");
        Check.True(blockedPauseCommand is null,
            "shared pause does not emit construction or tactical commands");
        Check.True(!GameCommandProcessor.Apply(coOpSession, new GameCommand
        {
            PlayerId = 2,
            Type = GameCommandType.PlaceTower,
            TowerDefinitionId = "tower",
            X = 50,
            Y = 200
        }).Accepted, "authoritative rules reject battlefield mutations during shared pause");
        GameCommand? resumeRequest = null;
        Check.Equal(UiAction.None,
            coOpUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { EscapePressed = true }, coOpSession,
                command => resumeRequest = command, 2),
            "Escape requests synchronized resume during shared pause");
        Check.True(resumeRequest is { Type: GameCommandType.SetPaused, Paused: false },
            "co-op resume carries the desired authoritative state");
    }

    private static void OpeningWaveBalance()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var session = new GameSession(new ContentLoader(root).Load(), difficultyId: "normal");
        var positions = new[]
        {
            new Vector2(50, 200),
            new Vector2(220, 190),
            new Vector2(220, 350),
            new Vector2(460, 200)
        };

        foreach (var position in positions)
            Check.True(session.TryPlaceTower("needle_turret", position), $"opening placement at {position}");
        Check.Equal(40, session.Economy.Credits, "opening reserve");
        Check.True(session.StartNextWave(), "start opening wave");
        for (var elapsed = 0f; elapsed < 45f && !session.IsDefeat; elapsed += 0.02f)
            session.Update(0.02f);

        Check.Equal(0, session.Economy.EscapedEnemies, "opening wave leaks");

        var relay = new GameSession(new ContentLoader(root).Load(), "relay_divide", "normal");
        foreach (var position in new[] { new Vector2(50, 270), new Vector2(100, 350), new Vector2(285, 330), new Vector2(285, 410) })
            Check.True(relay.TryPlaceTower("needle_turret", position), $"relay opening placement at {position}");
        Check.Equal(0, relay.Economy.Credits, "relay opening budget uses four needles");
        Check.True(relay.StartNextWave(), "start relay opening wave");
        for (var elapsed = 0f; elapsed < 45f && !relay.IsDefeat; elapsed += 0.02f)
            relay.Update(0.02f);
        Check.Equal(0, relay.Economy.EscapedEnemies, "relay opening wave leaks");
    }

    private static void PathProgress()
    {
        var path = new PathRuntime(new[] { Point(0, 0), Point(100, 0), Point(100, 100) });
        Check.Nearly(0, path.GetProgress(0), "start progress");
        Check.Nearly(0.5f, path.GetProgress(100), "corner progress");
        Check.Nearly(0.75f, path.GetProgress(150), "second segment progress");
        Check.Nearly(50, path.GetPosition(150).Y, "position y");
        Check.True(path.DistanceToPath(new Vector2(50, 20)) <= 20.01f, "distance to segment");

        var session = Session();
        var enemy = new EnemyInstance(1, Enemy("smooth", 100, 60, 1, 0, 0), session.Map.Path, 1, 1);
        var presentation = PresentationFrame.Create(session, DeterministicSessionRunner.FixedStepSeconds * 0.5f);
        var presentedPosition = presentation.EnemyPosition(enemy);
        Check.True(presentedPosition.X > enemy.Position.X,
            "presentation extrapolates enemy motion between authoritative ticks");
        Check.Nearly(enemy.Position.Y, presentedPosition.Y,
            "presentation follows the authored path without mutating its geometry");
        Check.Nearly(0, enemy.DistanceAlongPath,
            "presentation smoothing never mutates authoritative enemy progress");
    }

    private static void TargetModes()
    {
        var path = new PathRuntime(new[] { Point(0, 0), Point(500, 0) });
        var definition = Enemy("target", 100, 10, 1, 0, 0);
        var first = new EnemyInstance(1, definition, path, 1, 1);
        var second = new EnemyInstance(2, definition, path, 1, 1);
        second.UpdateMovement(20, path);
        var selector = new TargetSelector();
        var enemies = new[] { first, second };
        Check.Equal(2, selector.Select(Vector2.Zero, 500, TargetMode.First, enemies)!.Id, "first");
        Check.Equal(1, selector.Select(Vector2.Zero, 500, TargetMode.Last, enemies)!.Id, "last");
        Check.Equal(1, selector.Select(Vector2.Zero, 5, TargetMode.Nearest, enemies)!.Id, "nearest");
        var fast = new EnemyInstance(3, Enemy("fast", 100, 20, 1, 0, 0), path, 1, 1);
        var armored = new EnemyInstance(4, Enemy("armor", 100, 8, 1, 7, 0), path, 1, 1);
        Check.Equal(3, selector.Select(Vector2.Zero, 500, TargetMode.Fastest, new[] { first, fast, armored })!.Id, "fastest");
        Check.Equal(4, selector.Select(Vector2.Zero, 500, TargetMode.Armored, new[] { first, fast, armored })!.Id, "armored");
        var support = new EnemyInstance(5, Enemy("support", 100, 8, 1, 0, 0), path, 1, 1,
            signalRole: EnemySignalRole.Restorer);
        var strong = new EnemyInstance(6, Enemy("strong", 300, 8, 1, 0, 0), path, 1, 1);
        Check.Equal(5, selector.Select(Vector2.Zero, 500, TargetMode.Support, new[] { strong, support })!.Id,
            "support mode prioritizes a signal carrier over a stronger ordinary target");
        Check.Equal(6, selector.Select(Vector2.Zero, 500, TargetMode.Support, new[] { second, strong })!.Id,
            "support mode falls back to strongest when no signal carrier is in range");
    }

    private static void GameplayMusicShuffleBag()
    {
        const int trackCount = 10;
        var bag = new ShuffleBag(trackCount, new Random(8192));
        int[]? firstCycle = null;
        for (var cycle = 0; cycle < 12; cycle++)
        {
            var played = Enumerable.Range(0, trackCount).Select(_ => bag.Next()).ToArray();
            Check.Equal(trackCount, played.Distinct().Count(), $"shuffle cycle {cycle + 1} plays every track once");
            if (firstCycle is null) firstCycle = played;
            else Check.True(played.SequenceEqual(firstCycle), $"shuffle cycle {cycle + 1} preserves the startup order");
        }
    }

    private static void DamageAndArmor()
    {
        var session = Session();
        var path = session.Map.Path;
        var enemy = new EnemyInstance(1, Enemy("armored", 100, 10, 1, 4, 0), path, 1, 1);
        session.DamageResolver.Apply(enemy, new DamagePayload { Damage = 20, ArmorPierce = 0 });
        Check.Nearly(84, enemy.Health, "armor damage");
        session.DamageResolver.Apply(enemy, new DamagePayload { Damage = 10, ArmorPierce = 4 });
        Check.Nearly(74, enemy.Health, "pierced damage");
        var priority = new EnemyInstance(4, Enemy("priority", 100, 10, 1, 0, 0), path, 1, 1, "Elite");
        session.DamageResolver.Apply(priority, new DamagePayload { Damage = 10, ArmorPierce = 2, PriorityDamageMultiplier = 1.5f });
        Check.Nearly(170, priority.Health, "priority multiplier boosts direct damage against elites");
        var heavy = new EnemyInstance(6, Enemy("heavy", 100, 10, 1, 4, 0), path, 1, 1);
        session.DamageResolver.Apply(heavy, new DamagePayload { Damage = 10, ArmorPierce = 4, PriorityDamageMultiplier = 1.5f });
        Check.Nearly(85, heavy.Health, "priority multiplier boosts direct damage against armored standards");
        var ordinary = new EnemyInstance(5, Enemy("ordinary", 100, 10, 1, 0, 0), path, 1, 1);
        session.DamageResolver.Apply(ordinary, new DamagePayload { Damage = 10, ArmorPierce = 2, PriorityDamageMultiplier = 1.5f });
        Check.Nearly(90, ordinary.Health, "priority multiplier does not alter ordinary targets");
        var shielded = new EnemyInstance(2, Enemy("shielded", 100, 10, 1, 0, 20), path, 1, 1);
        session.DamageResolver.Apply(shielded, new DamagePayload { Damage = 12 });
        Check.Nearly(100, shielded.Health, "shield prevents health damage");
        Check.Nearly(8, shielded.Shield, "shield remaining");

        var assisted = new EnemyInstance(3, Enemy("assisted", 100, 10, 1, 4, 0), path, 1, 1);
        assisted.StatusEffects.Apply(new StatusApplication { Type = StatusType.ArmorBreak, Duration = 2, Magnitude = 2, SourceId = 7 });
        assisted.StatusEffects.Apply(new StatusApplication { Type = StatusType.Exposed, Duration = 2, Magnitude = 0.5f, SourceId = 8 });
        DamageReport? report = null;
        session.DamageResolver.DamageApplied += value => report = value;
        session.DamageResolver.Apply(assisted, new DamagePayload { Damage = 10, SourceTowerId = 9 });
        Check.Nearly(87, assisted.Health, "combined utility modifies actual damage once");
        Check.Equal(8, report!.Value.ExposeSourceTowerId, "damage report identifies expose source");
        Check.Nearly(5, report.Value.ExposeDamageEquivalent, "damage report measures marginal expose damage");
        Check.Equal(7, report.Value.ArmorBreakSourceTowerId, "damage report identifies armor-break source");
        Check.Nearly(2, report.Value.ArmorBreakDamageEquivalent, "damage report measures marginal armor-break damage without double counting");
    }

    private static void DamageOverTimeFloor()
    {
        var session = Session();
        var path = session.Map.Path;
        var enemy = new EnemyInstance(1, Enemy("armored_dot", 100, 10, 1, 4, 0), path, 1, 1);
        session.DamageResolver.Apply(enemy, new DamagePayload { Damage = 0.5f, IsDamageOverTime = true });
        Check.Nearly(100, enemy.Health, "small DOT is absorbed by armor without the hit floor");
        enemy.StatusEffects.Apply(new StatusApplication { Type = StatusType.Burn, Duration = 2, Magnitude = 4, SourceId = 7 });
        Check.Nearly(2, enemy.EffectiveArmor, "burning temporarily scorches two armor");
        session.DamageResolver.Apply(enemy, new DamagePayload { Damage = 4, IsDamageOverTime = true });
        Check.Nearly(98, enemy.Health, "scorched armor improves damage over time");
        session.DamageResolver.Apply(enemy, new DamagePayload { Damage = 0.5f });
        Check.Nearly(97, enemy.Health, "normal hit retains one damage floor");
    }

    private static void EmberPiercingBurn()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        var session = new GameSession(content, "relay_divide");
        var definition = content.Towers["ember_coil"];
        var target = new EnemyInstance(1, content.Enemies["t3_brute"], session.Map.Path, 1, 1);

        var amplifierTower = new TowerInstance(101, definition, new Vector2(285, 330));
        Check.True(amplifierTower.TryChooseDoctrine("ember_hot_core") && amplifierTower.TrySpecialize("searing_brand"),
            "create completed Piercing Burn on an Amplifier Node");
        TowerBehaviorRegistry.Create("burn_projectile").Attack(new TowerInstanceContext
        {
            Tower = amplifierTower,
            Target = target,
            Session = session
        });
        var amplified = session.Projectiles.Projectiles.Single().Payload;
        Check.Nearly(session.GetEffectiveDamage(amplifierTower, amplifierTower.Level.BurnDamagePerSecond),
            amplified.Status!.Magnitude, "Amplifier Node scales Piercing Burn damage");
        Check.Nearly(session.GetEffectiveArmorPierce(amplifierTower, amplifierTower.Level.ArmorPierce),
            amplified.ArmorPierce, "Piercing Burn applies its authored pierce to the impact");
        Check.Nearly(amplified.ArmorPierce, amplified.Status.ArmorPierce,
            "Piercing Burn carries its authored pierce into damage-over-time ticks");

        session.Projectiles.Clear();
        var breachTower = new TowerInstance(102, definition, new Vector2(290, 425));
        Check.True(breachTower.TryChooseDoctrine("ember_hot_core") && breachTower.TrySpecialize("searing_brand"),
            "create completed Piercing Burn on a Breach Node");
        TowerBehaviorRegistry.Create("burn_projectile").Attack(new TowerInstanceContext
        {
            Tower = breachTower,
            Target = target,
            Session = session
        });
        var breached = session.Projectiles.Projectiles.Single().Payload;
        Check.Nearly(session.GetEffectiveArmorPierce(breachTower, breachTower.Level.ArmorPierce),
            breached.Status!.ArmorPierce, "Breach Node pierce carries into burn ticks");
        Check.True(breached.Status.ArmorPierce > amplifierTower.Level.ArmorPierce,
            "Breach Node improves Piercing Burn beyond its authored pierce");
        Check.True(TowerInfo.PowerNodeStatChange(definition, amplifierTower.Level,
                session.Map.GetPowerBuff(amplifierTower.Position)).Contains("BURN", StringComparison.Ordinal),
            "Amplifier Node preview exposes its burn damage increase");
    }

    private static void StatusEffects()
    {
        var statuses = new StatusEffectController();
        statuses.Apply(new StatusApplication { Type = StatusType.Slow, Duration = 2, Magnitude = 0.3f, SourceId = 1 });
        statuses.Apply(new StatusApplication { Type = StatusType.Slow, Duration = 1, Magnitude = 0.5f, SourceId = 2 });
        Check.Nearly(0.5f, statuses.SlowFactor, "strongest slow");
        Check.Equal(2, statuses.Active.Single(status => status.Type == StatusType.Slow).SourceId,
            "stronger status transfers utility attribution to its source");
        statuses.Apply(new StatusApplication { Type = StatusType.Burn, Duration = 2, Magnitude = 5, SourceId = 1 });
        statuses.Apply(new StatusApplication { Type = StatusType.Burn, Duration = 2, Magnitude = 7, SourceId = 2 });
        statuses.Apply(new StatusApplication { Type = StatusType.Burn, Duration = 2, Magnitude = 9, SourceId = 3 });
        Check.Equal(3, statuses.Active.Count(x => x.Type == StatusType.Burn), "unexpired burn sources are retained");
        Check.Equal(2, statuses.GetActiveBurns().Count, "two burn sources deal damage at once");
        Check.Nearly(16, statuses.ConsumeBurnDamage(1), "burn tick");
        statuses.Update(2.1f);
        Check.Equal(0, statuses.Active.Count, "status expiry");

        var restored = new StatusEffectController();
        restored.RestoreState(new[]
        {
            new ActiveStatus
            {
                Type = StatusType.Burn,
                RemainingSeconds = 2,
                Magnitude = 5,
                TickInterval = 0.5f,
                TickProgress = float.MaxValue
            }
        });
        Check.True(restored.ConsumeBurnTicks(0.05f).Count <= 1,
            "restored burn phase cannot expand into an unbounded tick loop");
    }

    private static void EffectBudget()
    {
        var deathEffects = new EffectSystem();
        deathEffects.AddShatter(new Vector2(12, 12), Color.Cyan, 18);
        Check.Equal(1, deathEffects.Effects.Count(effect => effect.Kind == EffectKind.Shatter),
            "enemy defeat receives one bounded geometric shatter");
        deathEffects.Update(0.2f);
        Check.Equal(0, deathEffects.Effects.Count, "defeat shatter expires promptly");

        var effects = new EffectSystem();
        effects.AddPing(new Vector2(10, 10), Color.Cyan);
        for (var index = 0; index < EffectSystem.MaximumEffects * 2; index++)
            effects.AddBeam(Vector2.Zero, Vector2.One * index, Color.Coral, 0.2f);

        Check.Equal(EffectSystem.MaximumEffects, effects.Effects.Count, "dense transient effects remain hard-capped");
        Check.Equal(1, effects.Effects.Count(effect => effect.Kind == EffectKind.Ping),
            "co-op ping survives transient-effect pressure");
        effects.AddFlash(new Vector2(20, 20), Color.Gold, 0.4f, 80);
        Check.Equal(1, effects.Effects.Count(effect => effect.Kind == EffectKind.Flash),
            "large tactical flash displaces beam noise at capacity");
        effects.AddSplash(new Vector2(21, 20), Color.Orange, 52);
        Check.Equal(1, effects.Effects.Count(effect => effect.Kind == EffectKind.Splash),
            "area impact receives a distinct bounded geometric cue at capacity");

        var impactCount = effects.Effects.Count(effect => effect.Kind == EffectKind.Impact);
        effects.AddImpact(new Vector2(22, 20), Color.Coral);
        Check.Equal(impactCount, effects.Effects.Count(effect => effect.Kind == EffectKind.Impact),
            "minor impact cues yield instead of displacing major effects at capacity");
        effects.AddShatter(new Vector2(23, 20), Color.Cyan, 18);
        Check.Equal(0, effects.Effects.Count(effect => effect.Kind == EffectKind.Shatter),
            "defeat shatters yield instead of displacing major effects at capacity");

        for (var index = 0; index < EffectSystem.MaximumPings * 2; index++)
            effects.AddPing(new Vector2(index, index), Color.Cyan);
        Check.Equal(EffectSystem.MaximumPings, effects.Effects.Count(effect => effect.Kind == EffectKind.Ping),
            "co-op ping history has its own bounded budget");
        Check.True(effects.Effects.Count <= EffectSystem.MaximumEffects, "combined effect budget remains bounded");

        effects.Update(2f);
        Check.Equal(0, effects.Effects.Count, "expired effects are released after the budgeted burst");
    }

    private static void EliteAndBossRanks()
    {
        var path = new PathRuntime(new[] { Point(0, 0), Point(1000, 0) });
        var definition = Enemy("ranked", 100, 100, 10, 1, 0);
        var elite = new EnemyInstance(1, definition, path, 1, 1, "Elite");
        Check.True(elite.IsElite, "elite rank parsed");
        Check.Nearly(185, elite.MaxHealth, "elite health multiplier");
        Check.Nearly(3, elite.BaseArmor, "elite armor reinforcement");
        Check.Equal(20, elite.Reward, "elite reward");
        Check.Equal(2, elite.LivesLost, "elite leak penalty");

        var boss = new EnemyInstance(2, definition, path, 1, 1, "Boss");
        Check.True(boss.IsBoss, "boss rank parsed");
        Check.Nearly(450, boss.MaxHealth, "boss health multiplier");
        Check.Nearly(5, boss.BaseArmor, "boss armor reinforcement");
        Check.Equal(50, boss.Reward, "boss reward");
        Check.Equal(10, boss.LivesLost, "boss leak penalty");
        boss.ApplyStatus(new StatusApplication { Type = StatusType.Slow, Duration = 10, Magnitude = 0.5f, SourceId = 1 });
        Check.Nearly(4, boss.StatusEffects.Active.Single().RemainingSeconds, "boss status resistance");
        var prePhaseSpeed = boss.CurrentSpeed;
        boss.ApplyHealthDamage(230);
        Check.True(boss.BossPhaseActive, "boss enters overdrive below half health");
        Check.True(boss.Shield >= boss.MaxHealth * 0.12f, "boss restores phase shield");
        Check.True(boss.CurrentSpeed > prePhaseSpeed, "boss overdrive accelerates");
        Check.True(boss.ConsumeBossPhasePulse(), "boss phase pulse emitted once");
        Check.True(!boss.ConsumeBossPhasePulse(), "boss phase pulse does not repeat");
    }

    private static void EconomyRules()
    {
        var economy = new EconomyService(300, 20);
        Check.True(economy.TrySpend(90), "purchase");
        Check.Equal(210, economy.Credits, "purchase balance");
        economy.AwardKill(8);
        economy.AwardWave(1);
        Check.Equal(268, economy.Credits, "rewards");
        Check.Nearly(1f, EconomyService.CalculateKillRewardMultiplier(10), "opening kill rewards stay at full value");
        Check.Nearly(0.8f, EconomyService.CalculateKillRewardMultiplier(20), "campaign kill rewards taper smoothly");
        Check.Nearly(2f / 3f, EconomyService.CalculateKillRewardMultiplier(30), "late-campaign kill rewards taper smoothly");
        Check.Nearly(0.4f, EconomyService.CalculateKillRewardMultiplier(100), "deep Endless kill reward floor");
        Check.Equal(8, EconomyService.CalculateKillReward(8, 10), "opening crawler reward");
        Check.Equal(3, EconomyService.CalculateKillReward(8, 20), "second-act crawler reward");
        Check.Equal(1, EconomyService.CalculateKillReward(1, 100), "positive rewards retain a one-credit floor");
        Check.Equal(150, EconomyService.CalculateKillReward(375, 20), "boss bounty follows the half-income step");
        Check.Equal(68, EconomyService.CalculateKillReward(375, 25), "boss bounty follows the quarter-income step");
        economy.LoseLives(3);
        Check.Equal(17, economy.Lives, "lives");
        Check.Equal(1, economy.EscapedEnemies, "escape count");

        var saturated = new EconomyService(1, 20);
        saturated.AddCredits(int.MaxValue);
        saturated.AwardKill(int.MaxValue);
        saturated.AwardWave(int.MaxValue);
        saturated.RecoverSale(int.MaxValue);
        var extremeWaveReward = EconomyService.CalculateWaveReward(int.MaxValue);
        Check.Equal(int.MaxValue, saturated.Credits, "deep-run credits saturate instead of wrapping negative");
        Check.Equal(int.MaxValue, saturated.TotalCreditsEarned, "deep-run earned total saturates");
        Check.Equal(int.MaxValue, saturated.KillCreditsEarned, "deep-run kill income saturates");
        Check.Equal(extremeWaveReward, saturated.WaveCreditsEarned, "deep-run wave income remains bounded");
        Check.Equal(int.MaxValue, saturated.SaleCreditsRecovered, "deep-run sale recovery saturates");
        Check.True(extremeWaveReward > 0, "extreme wave reward remains positive");
    }

    private static void LateCampaignIncomeSteps()
    {
        Check.Nearly(1f, EconomyService.CalculateIncomeMultiplier(14), "wave 14 preserves authored rewards");
        Check.Nearly(0.5f, EconomyService.CalculateIncomeMultiplier(15), "wave 15 starts half rewards");
        Check.Nearly(0.5f, EconomyService.CalculateIncomeMultiplier(24), "wave 24 remains at half rewards");
        Check.Nearly(0.25f, EconomyService.CalculateIncomeMultiplier(25), "wave 25 starts quarter rewards");
        Check.Nearly(0.25f, EconomyService.CalculateIncomeMultiplier(100), "Endless retains quarter rewards");
        Check.Equal(180, EconomyService.CalculateWaveReward(14), "wave 14 completion reward");
        Check.Equal(95, EconomyService.CalculateWaveReward(15), "wave 15 completion reward");
        Check.Equal(100, EconomyService.CalculateWaveReward(16), "wave 16 completion reward");
        Check.Equal(140, EconomyService.CalculateWaveReward(24), "wave 24 completion reward");
        Check.Equal(73, EconomyService.CalculateWaveReward(25), "wave 25 completion reward");
        Check.Equal(85, EconomyService.CalculateWaveReward(30), "wave 30 completion reward");
    }

    private static void EconomyTelemetry()
    {
        var economy = new EconomyService(300, 20);
        Check.True(economy.TrySpend(90), "telemetry spend");
        economy.AwardKill(8);
        economy.AwardWave(2);
        economy.AwardEarlyStart();
        economy.RecoverSale(54);
        Check.Equal(90, economy.TotalCreditsSpent, "total spent");
        Check.Equal(8, economy.KillCreditsEarned, "kill income");
        Check.Equal(60, economy.WaveCreditsEarned, "wave income");
        Check.Equal(20, economy.EarlyStartCreditsEarned, "early income");
        Check.Equal(88, economy.TotalCreditsEarned, "earned excludes recycled sale credits");
        Check.Equal(54, economy.SaleCreditsRecovered, "sale recovery");
    }

    private static void RunStatistics()
    {
        var session = Session();
        session.Content.Towers["beacon"] = new TowerDefinition
        {
            Id = "beacon",
            DisplayName = "Test Beacon",
            Behavior = "aura",
            PurchaseCost = 0,
            Levels = new List<TowerLevelDefinition>
            {
                new() { AuraRange = 200, AuraAttackSpeedBonus = 0.5f, AuraRangeBonus = 0.1f }
            }
        };
        Check.True(session.TryPlaceTower("tower", new Vector2(50, 200)), "stats tower placement");
        var tower = session.Towers[0];
        Check.True(session.TryPlaceTower("tower", new Vector2(50, 90)), "second stats tower placement");
        var idleTower = session.Towers[1];
        Check.True(session.TryPlaceTower("beacon", new Vector2(110, 200)), "stats beacon placement");
        var beacon = session.Towers[2];
        session.StepFixed();
        var buff = session.GetSupportBuff(tower);
        Check.Equal(beacon.Id, buff.AttackSpeedSourceTowerId, "support buff identifies its attack-rate source");
        Check.Equal(beacon.Id, buff.RangeSourceTowerId, "support buff identifies its range source");
        var target = new EnemyInstance(1, session.Content.Enemies["enemy"], session.Map.Path, 1, 1);
        session.DamageResolver.Apply(target, new DamagePayload { Damage = 120, SourceTowerId = tower.Id });
        var towerStats = session.Statistics.Towers.Single(metrics => metrics.TowerId == "tower");
        var beaconStats = session.Statistics.Towers.Single(metrics => metrics.TowerId == "beacon");
        Check.Equal(2, towerStats.Purchases, "stats purchases");
        Check.Equal(1, towerStats.Kills, "stats attributed kills");
        Check.Nearly(100, towerStats.Damage, "stats effective damage");
        Check.Nearly(100, tower.LifetimeDamage, "source tower tracks its own effective damage");
        Check.Equal(1, tower.LifetimeKills, "source tower tracks its own kill");
        Check.Nearly(0, idleTower.LifetimeDamage, "other instances do not inherit aggregate damage");
        Check.Equal(0, idleTower.LifetimeKills, "other instances do not inherit aggregate kills");
        Check.Nearly(100f / 3f, beaconStats.SupportDamageEquivalent, "beacon receives marginal attack-rate contribution credit");
        Check.Nearly(100f / 3f, beaconStats.ContributionDamage, "support contribution participates in run impact");
        Check.Nearly(100f / 3f, beacon.LifetimeSupportDamageEquivalent, "individual beacon retains its assisted damage");
        var utilityTarget = new EnemyInstance(4, session.Content.Enemies["armored"], session.Map.Path, 1, 1);
        utilityTarget.StatusEffects.Apply(new StatusApplication { Type = StatusType.ArmorBreak, Duration = 2, Magnitude = 2, SourceId = idleTower.Id });
        utilityTarget.StatusEffects.Apply(new StatusApplication { Type = StatusType.Exposed, Duration = 2, Magnitude = 0.5f, SourceId = idleTower.Id });
        session.DamageResolver.Apply(utilityTarget, new DamagePayload { Damage = 10, SourceTowerId = tower.Id });
        Check.Nearly(5, idleTower.LifetimeExposeDamageEquivalent, "individual source retains expose assist damage");
        Check.Nearly(2, idleTower.LifetimeArmorBreakDamageEquivalent, "individual source retains armor-break assist damage");
        Check.Nearly(5, towerStats.ExposeDamageEquivalent, "run telemetry attributes expose assist damage");
        Check.Nearly(2, towerStats.ArmorBreakDamageEquivalent, "run telemetry attributes armor-break assist damage");
        var statusTarget = new EnemyInstance(3, session.Content.Enemies["armored"], session.Map.Path, 1, 1);
        statusTarget.StatusEffects.Apply(new StatusApplication
        {
            Type = StatusType.Slow,
            Duration = 1,
            Magnitude = 0.4f,
            SourceId = tower.Id
        });
        session.Enemies.Add(statusTarget);
        session.Statistics.Advance(0.2f);
        Check.Nearly(0.2f, towerStats.ControlSeconds, "run telemetry attributes source control uptime");
        Check.Nearly(0.2f, tower.LifetimeControlSeconds, "individual tower retains control uptime");
        session.Enemies.Remove(statusTarget);
        var beaconAssistBeforeSave = beacon.LifetimeSupportDamageEquivalent;
        var beaconAggregateBeforeSave = beaconStats.SupportDamageEquivalent;
        var restoredSession = GameSession.RestoreSaveGame(session.Content, session.CaptureSaveGame());
        var restoredStatistics = restoredSession.Statistics;
        Check.Nearly(beaconAggregateBeforeSave, restoredStatistics.Towers.Single(metrics => metrics.TowerId == "beacon").SupportDamageEquivalent,
            "support contribution survives save restoration");
        Check.Nearly(beaconAssistBeforeSave, restoredSession.Towers.Single(candidate => candidate.Definition.Id == "beacon").LifetimeSupportDamageEquivalent,
            "individual support contribution survives save restoration");
        Check.Nearly(0.2f, restoredSession.Towers.Single(candidate => candidate.Id == tower.Id).LifetimeControlSeconds,
            "individual control uptime survives save restoration");
        Check.Nearly(5, restoredSession.Towers.Single(candidate => candidate.Id == idleTower.Id).LifetimeExposeDamageEquivalent,
            "individual expose assist survives save restoration");

        var escaped = new EnemyInstance(2, session.Content.Enemies["armored"], session.Map.Path, 1, 1);
        session.OnEnemyEscaped(escaped);
        var escapedStats = session.Statistics.Enemies.Single(metrics => metrics.EnemyId == "armored");
        Check.Equal(1, escapedStats.Escapes, "stats retain escaped enemy counts");
        Check.Equal(1, escapedStats.LivesLost, "stats retain lives lost by enemy type");
        session.Update(0.05f);
        Check.Nearly(0.26f, session.Statistics.SimulatedSeconds, "stats defense time");
    }

    private static void DeepRunTelemetrySaturation()
    {
        var session = Session();
        session.Statistics.RestoreSaveData(new RunStatisticsSaveData
        {
            SimulatedSeconds = float.MaxValue,
            EmergencyDeployments = int.MaxValue,
            EmergencyDirectPurchases = int.MaxValue,
            EmergencyTriggers = int.MaxValue,
            EmergencyHits = int.MaxValue,
            EmergencyKills = int.MaxValue,
            EmergencyDamage = float.MaxValue,
            GeneratedCharges = int.MaxValue,
            GeneratorPurchases = int.MaxValue,
            GeneratorUpgrades = int.MaxValue,
            Towers = new List<RunTowerStatisticsSaveData>
            {
                new()
                {
                    TowerId = "tower",
                    DisplayName = "Tower",
                    Purchases = int.MaxValue,
                    Upgrades = int.MaxValue,
                    Sales = int.MaxValue,
                    CreditsSpent = int.MaxValue,
                    CreditsRecovered = int.MaxValue,
                    Hits = int.MaxValue,
                    Kills = int.MaxValue,
                    Overdrives = int.MaxValue,
                    Damage = float.MaxValue,
                    SupportDamageEquivalent = float.MaxValue,
                    ExposeDamageEquivalent = float.MaxValue,
                    ArmorBreakDamageEquivalent = float.MaxValue,
                    ControlSeconds = float.MaxValue,
                    ExposeSeconds = float.MaxValue,
                    ArmorBreakSeconds = float.MaxValue,
                    ArmorAbsorbed = float.MaxValue,
                    Overkill = float.MaxValue,
                    Specializations = new Dictionary<string, int> { ["test"] = int.MaxValue }
                }
            },
            Enemies = new List<RunEnemyStatisticsSaveData>
            {
                new() { EnemyId = "enemy", DisplayName = "Enemy", Kills = int.MaxValue, Escapes = int.MaxValue, LivesLost = int.MaxValue }
            }
        }, Array.Empty<TowerInstance>());

        Check.True(session.TryPlaceTower("tower", new Vector2(50, 200)), "deep-run telemetry source placement");
        var tower = session.Towers.Single();
        var target = new EnemyInstance(1, session.Content.Enemies["enemy"], session.Map.Path, 1, 1);
        session.DamageResolver.Apply(target, new DamagePayload { Damage = 120, SourceTowerId = tower.Id });
        session.OnEnemyEscaped(new EnemyInstance(2, session.Content.Enemies["enemy"], session.Map.Path, 1, 1));
        session.OnEmergencyDefenseTriggered(null!, int.MaxValue);
        session.OnEmergencyChargeProduced();
        session.Statistics.Advance(1);

        var towerMetrics = session.Statistics.Towers.Single(metrics => metrics.TowerId == "tower");
        var enemyMetrics = session.Statistics.Enemies.Single(metrics => metrics.EnemyId == "enemy");
        Check.Equal(int.MaxValue, towerMetrics.Purchases, "tower purchases saturate");
        Check.Equal(int.MaxValue, towerMetrics.Hits, "tower hits saturate");
        Check.Equal(int.MaxValue, towerMetrics.Kills, "tower kills saturate");
        Check.Equal(int.MaxValue, towerMetrics.CreditsSpent, "tower spending telemetry saturates");
        Check.True(float.IsFinite(towerMetrics.ContributionDamage) && towerMetrics.ContributionDamage == float.MaxValue,
            "tower contribution remains finite when all assist channels are saturated");
        Check.Equal(int.MaxValue, enemyMetrics.Kills, "enemy kills saturate");
        Check.Equal(int.MaxValue, enemyMetrics.Escapes, "enemy escapes saturate");
        Check.Equal(int.MaxValue, enemyMetrics.LivesLost, "enemy leak damage saturates");
        Check.Equal(int.MaxValue, session.Statistics.EmergencyTriggers, "plate trigger telemetry saturates");
        Check.Equal(int.MaxValue, session.Statistics.EmergencyHits, "plate hit telemetry saturates");
        Check.Equal(int.MaxValue, session.Statistics.GeneratedCharges, "forge output telemetry saturates");
        Check.True(float.IsFinite(session.Statistics.SimulatedSeconds) && session.Statistics.SimulatedSeconds == float.MaxValue,
            "defense time remains finite at its telemetry limit");

        var save = session.CaptureSaveGame();
        var savedTower = save.Towers.Single();
        savedTower.LifetimeDamage = float.MaxValue;
        savedTower.LifetimeKills = int.MaxValue;
        savedTower.LifetimeSupportDamageEquivalent = float.MaxValue;
        var restored = GameSession.RestoreSaveGame(session.Content, save);
        var restoredTower = restored.Towers.Single();
        var restoredTarget = new EnemyInstance(3, restored.Content.Enemies["enemy"], restored.Map.Path, 1, 1);
        restored.DamageResolver.Apply(restoredTarget, new DamagePayload { Damage = 120, SourceTowerId = restoredTower.Id });
        Check.Equal(int.MaxValue, restoredTower.LifetimeKills, "individual tower kills saturate");
        Check.True(float.IsFinite(restoredTower.LifetimeDamage) && restoredTower.LifetimeDamage == float.MaxValue,
            "individual tower damage remains finite");
        Check.True(float.IsFinite(restoredTower.LifetimeSupportDamageEquivalent) && restoredTower.LifetimeSupportDamageEquivalent == float.MaxValue,
            "individual tower assist remains finite");

        var active = SessionWithWave();
        Check.True(active.StartNextWave(), "start extreme direct-purchase wave");
        var extremeState = active.CaptureCoOpState(0, 0, false);
        extremeState.EmergencyInventory = 0;
        extremeState.EmergencyDirectPurchasesThisWave = int.MaxValue;
        extremeState.Economy.Credits = int.MaxValue;
        var extremePurchases = GameSession.RestoreCoOpState(active.Content, extremeState, 1);
        Check.Equal(int.MaxValue, extremePurchases.CurrentEmergencyDirectPurchaseCost,
            "extreme direct Plate price saturates before purchase");
        Check.True(extremePurchases.TryDeployEmergencyDefense(new Vector2(100, 30)),
            "extreme run can spend its final capped direct-purchase price");
        Check.Equal(int.MaxValue, extremePurchases.EmergencyDirectPurchasesThisWave,
            "direct Plate purchase count saturates instead of wrapping negative");
        Check.Equal(int.MaxValue, extremePurchases.CurrentEmergencyDirectPurchaseCost,
            "saturated purchase count keeps the next Plate price valid");

        var identityState = session.CaptureSaveGame();
        identityState.NextEnemyId = int.MaxValue;
        identityState.NextTowerId = int.MaxValue;
        identityState.NextEmergencyDefenseId = GameConstants.ExhaustedPulsePlateNextId;
        var exhausted = GameSession.RestoreSaveGame(session.Content, identityState);
        Check.Equal(PlacementFailure.IdentityCapacityReached,
            exhausted.ValidatePlacement("tower", new Vector2(110, 200)),
            "exhausted tower identity space rejects placement before spending");
        Check.Equal(PlacementFailure.IdentityCapacityReached,
            exhausted.ValidateTacticalPlacement(TacticalPlacementKind.PulsePlate, new Vector2(100, 30)),
            "exhausted Plate identity space reports a bounded terminal state");
        exhausted.SpawnEnemy("enemy", 1, 1);
        Check.Equal(0, exhausted.Enemies.Count,
            "exhausted enemy identity space cannot wrap into duplicate runtime IDs");
        Check.Equal(int.MaxValue, exhausted.NextEnemyId,
            "exhausted enemy identity remains saturated after a rejected spawn");

        var lastSafePlate = new PulsePlateInstance(GameConstants.MaximumPulsePlateId, new Vector2(100, 30),
            session.Content.Tactics.EmergencyDefense);
        Check.Equal(int.MinValue, lastSafePlate.DamageSourceId,
            "the final Pulse Plate identity remains in its reserved negative damage-source namespace");
        Check.Throws<ArgumentOutOfRangeException>(() => new PulsePlateInstance(
                GameConstants.MaximumPulsePlateId + 1, new Vector2(100, 30), session.Content.Tactics.EmergencyDefense),
            "Pulse Plate construction rejects identities that could collide with tower attribution");

        var overflowedPlateIdentity = session.CaptureSaveGame();
        overflowedPlateIdentity.NextEmergencyDefenseId = GameConstants.ExhaustedPulsePlateNextId + 1;
        var identityExhausted = GameSession.RestoreSaveGame(session.Content, overflowedPlateIdentity);
        Check.Equal(PlacementFailure.IdentityCapacityReached,
            identityExhausted.ValidateTacticalPlacement(TacticalPlacementKind.PulsePlate, new Vector2(100, 30)),
            "direct state restore cannot deploy a Pulse Plate whose source identity would wrap");
    }

    private static void SoldTowerUtilityPersistence()
    {
        var original = Session();
        Check.True(original.TryPlaceTower("tower", new Vector2(50, 200)), "sold utility source placement");
        var sourceId = original.Towers.Single().Id;
        var lingering = new EnemyInstance(87, original.Content.Enemies["enemy"], original.Map.Path, 1, 1);
        lingering.StatusEffects.Apply(new StatusApplication
        {
            Type = StatusType.Slow,
            Duration = 1,
            Magnitude = 0.3f,
            SourceId = sourceId
        });
        original.Enemies.Add(lingering);
        Check.True(original.TrySellTower(sourceId), "sold utility source removal");
        Check.Equal(0, original.Statistics.TrackedTowerObjectCount, "sold tower object is released immediately");
        var savedStatistics = original.Statistics.CaptureSaveData();
        Check.Equal("tower", savedStatistics.TowerDefinitionByInstance[sourceId],
            "sold source definition is retained while its utility is active");

        var restored = Session();
        restored.Statistics.RestoreSaveData(savedStatistics, Array.Empty<TowerInstance>());
        var target = new EnemyInstance(88, restored.Content.Enemies["enemy"], restored.Map.Path, 1, 1);
        target.StatusEffects.Apply(new StatusApplication
        {
            Type = StatusType.Slow,
            Duration = 1,
            Magnitude = 0.3f,
            SourceId = sourceId
        });
        restored.Enemies.Add(target);
        restored.Statistics.Advance(0.25f);
        Check.Nearly(0.25f, restored.Statistics.Towers.Single(value => value.TowerId == "tower").ControlSeconds,
            "lingering sold-tower utility remains attributed after restoration");
        target.StatusEffects.Update(2);
        restored.Statistics.Advance(2.1f);
        Check.True(!restored.Statistics.TowerDefinitionByInstance.ContainsKey(sourceId),
            "expired sold-tower attribution is compacted");

        var churn = Session();
        for (var index = 0; index < 300; index++)
        {
            churn.Economy.AddCredits(100);
            Check.True(churn.TryPlaceTower("tower", new Vector2(50, 200)), "endless churn tower placement");
            Check.True(churn.TrySellTower(churn.Towers.Single().Id), "endless churn tower sale");
        }
        churn.Statistics.Advance(2.1f);
        Check.Equal(0, churn.Statistics.TowerDefinitionByInstance.Count,
            "historical source IDs do not grow under repeated sell/rebuild churn");
        Check.Equal(0, churn.Statistics.TrackedTowerObjectCount,
            "historical sold tower objects do not remain referenced");
    }

    private static void DefeatFieldInspection()
    {
        var ui = new UIManager(null!);
        Check.Equal(UiAction.ViewField,
            ui.HandleResultInput(WorldInput(new Vector2(375, 603)) with { LeftPressed = true }, false),
            "defeat results expose the field-inspection action");
        Check.Equal(UiAction.ContinueEndless,
            ui.HandleResultInput(WorldInput(Vector2.Zero) with { EnterPressed = true }, true),
            "victory Enter continues into endless defense");
        Check.Equal(UiAction.ViewField,
            ui.HandleResultInput(WorldInput(Vector2.Zero) with { EnterPressed = true }, false),
            "defeat Enter opens read-only field inspection");
        Check.Equal(UiAction.None,
            ui.HandleResultInput(WorldInput(new Vector2(551, 603)) with { LeftPressed = true }, false),
            "retry stays disabled without a matching pre-wave autosave");
        Check.Equal(UiAction.None,
            ui.HandleResultInput(WorldInput(new Vector2(727, 603)) with { LeftPressed = true }, false),
            "first result restart click arms confirmation");
        Check.Equal(UiAction.Restart,
            ui.HandleResultInput(WorldInput(new Vector2(727, 603)) with { LeftPressed = true }, false),
            "second result restart click confirms the reset");
        var keyboardResults = new UIManager(null!);
        keyboardResults.HandleResultInput(WorldInput(Vector2.Zero) with { NavigateRightPressed = true }, false);
        Check.Equal(UiAction.None,
            keyboardResults.HandleResultInput(WorldInput(Vector2.Zero) with { EnterPressed = true }, false),
            "focused result restart arms confirmation");
        Check.Equal(UiAction.Restart,
            keyboardResults.HandleResultInput(WorldInput(Vector2.Zero) with { EnterPressed = true }, false),
            "focused result restart requires a second activation");
        keyboardResults.PrepareResultScreen();
        Check.Equal(UiAction.ViewField,
            keyboardResults.HandleResultInput(WorldInput(Vector2.Zero) with { EnterPressed = true }, false),
            "a later result screen safely resets focus to its primary action");
        foreach (var won in new[] { false, true })
        {
            keyboardResults.PrepareResultScreen();
            var key = WorldInput(Vector2.Zero);
            keyboardResults.HandleResultInput(key with { NavigateLeftPressed = true }, won);
            keyboardResults.HandleResultInput(key with { EnterPressed = true }, won);
            Check.True(keyboardResults.ResultDetailsVisible, "results keyboard navigation reaches Statistics");
            Check.Equal(UiAction.None, keyboardResults.HandleResultInput(key with { EscapePressed = true }, won),
                "Escape leaves Statistics without exiting results");
            Check.True(!keyboardResults.ResultDetailsVisible, "results return to the overview");
            keyboardResults.HandleResultInput(key with { TabPressed = true }, won);
            Check.Equal(won ? UiAction.ContinueEndless : UiAction.ViewField,
                keyboardResults.HandleResultInput(key with { EnterPressed = true }, won),
                "Tab from Statistics returns to the primary result action");
        }
        var retryResults = new UIManager(null!);
        retryResults.PrepareResultScreen(20, retryContinuesSolo: true);
        Check.Equal("RETRY SOLO", retryResults.RetryActionLabel, "co-op retry labels the solo continuation");
        Check.Equal(UiAction.RetryWave,
            retryResults.HandleResultInput(WorldInput(new Vector2(551, 603)) with { LeftPressed = true }, false),
            "a matching autosave enables direct retry from the defeat screen");
        retryResults.PrepareResultScreen(20);
        retryResults.HandleResultInput(WorldInput(Vector2.Zero) with { NavigateRightPressed = true }, false);
        Check.Equal(UiAction.RetryWave,
            retryResults.HandleResultInput(WorldInput(Vector2.Zero) with { EnterPressed = true }, false),
            "keyboard navigation reaches retry without changing the current result first");
        Check.Equal(UiAction.ViewResults,
            ui.HandleDefeatFieldInput(WorldInput(Vector2.Zero) with { EscapePressed = true }),
            "inspection escape returns to results");

        var defeated = SessionWithWaves(2);
        var checkpoint = defeated.CaptureSaveGame();
        Check.True(defeated.StartNextWave(), "retry policy test starts its first wave");
        defeated.Economy.LoseLives(defeated.Economy.Lives);
        defeated.StepFixed();
        Check.True(defeated.IsDefeat && defeated.CurrentWave == 1, "retry policy test reaches a first-wave defeat");
        Check.True(SaveGameStore.IsRetryCheckpointFor(checkpoint, defeated),
            "the exact checkpoint immediately before the failed wave is eligible");
        checkpoint.Waves.CurrentWaveNumber = defeated.CurrentWave;
        Check.True(!SaveGameStore.IsRetryCheckpointFor(checkpoint, defeated),
            "a checkpoint from the failed wave is not mistaken for its pre-wave state");
        checkpoint.Waves.CurrentWaveNumber = defeated.CurrentWave - 1;
        checkpoint.RunId = Guid.NewGuid().ToString("N");
        Check.True(!SaveGameStore.IsRetryCheckpointFor(checkpoint, defeated),
            "an autosave belonging to another run cannot replace the failed defense");

        var session = Session();
        Check.True(session.TryPlaceTower("tower", new Vector2(50, 200)), "inspection tower placement");
        var tower = session.Towers.Single();
        session.BeginPlacement("tower");

        session.HandleInspectionInput(WorldInput(tower.Position) with { LeftPressed = true });

        Check.True(session.PlacementTowerId is null, "inspection cancels placement tools");
        Check.Equal(tower.Id, session.SelectedTower!.Id, "inspection can select a placed tower");
        var credits = session.Economy.Credits;
        session.HandleInspectionInput(WorldInput(tower.Position) with { RightPressed = true });
        Check.True(session.SelectedTower is null, "inspection can clear tower selection");
        Check.Equal(credits, session.Economy.Credits, "inspection never mutates economy");
    }

    private static void CoOpOwnershipCommands()
    {
        var session = Session();
        var placement = GameCommandProcessor.Apply(session, new GameCommand
        {
            Sequence = 1,
            PlayerId = 2,
            Type = GameCommandType.PlaceTower,
            TowerDefinitionId = "tower",
            X = 50,
            Y = 200
        });
        Check.True(placement.Accepted, "player two placement command");
        Check.Equal(2, session.Towers[0].OwnerPlayerId, "tower ownership");

        var target = GameCommandProcessor.Apply(session, new GameCommand
        {
            Sequence = 2,
            PlayerId = 1,
            Type = GameCommandType.SetTargetMode,
            EntityId = session.Towers[0].Id,
            TargetMode = TargetMode.Armored
        });
        Check.True(target.Accepted, "other player targeting command");
        Check.Equal(TargetMode.Armored, session.Towers[0].TargetMode, "shared targeting applied");
        Check.True(GameCommandProcessor.Apply(session, new GameCommand
        {
            Sequence = 3,
            PlayerId = 1,
            Type = GameCommandType.UpgradeTower,
            EntityId = session.Towers[0].Id
        }).Accepted, "other player upgrade command");
        Check.True(GameCommandProcessor.Apply(session, new GameCommand
        {
            Sequence = 4,
            PlayerId = 1,
            Type = GameCommandType.SpecializeTower,
            EntityId = session.Towers[0].Id,
            SpecializationId = "alpha"
        }).Accepted, "other player specialization command");
        Check.Equal("alpha", session.Towers[0].SpecializationId!, "shared branch synchronized");
        Check.True(GameCommandProcessor.Apply(session, new GameCommand
        {
            Sequence = 5,
            PlayerId = 2,
            Type = GameCommandType.OverdriveTower,
            EntityId = session.Towers[0].Id
        }).Accepted, "owner overdrive command");
        Check.True(GameCommandProcessor.Apply(session, new GameCommand
        {
            Sequence = 6,
            PlayerId = 1,
            Type = GameCommandType.ToggleAutoProtocol,
            EntityId = session.Towers[0].Id
        }).Accepted, "other player arms shared automatic protocol");
        Check.Equal(session.Towers[0].Id, session.AutoOverdriveTowerId, "automatic protocol selection is shared");
        Check.True(GameCommandProcessor.Apply(session, new GameCommand
        {
            Sequence = 7,
            PlayerId = 1,
            Type = GameCommandType.SellTower,
            EntityId = session.Towers[0].Id
        }).Accepted, "other player can sell tower");
        Check.Equal(0, session.Towers.Count, "shared sale removes tower");
        Check.Equal(0, session.AutoOverdriveTowerId, "selling armed tower clears automation");
        session.Economy.AddCredits(1_000);
        Check.True(session.TryPlaceGenerator(new Vector2(50, 200), 2), "player two places forge");
        Check.True(session.TryUpgradeGenerator(1), "other player upgrades forge");
        Check.True(session.TrySellGenerator(1), "other player sells forge");
        Check.True(session.Generator is null, "shared forge sale removes forge");

        var sequencedSession = Session();
        var host = new AuthoritativeCommandHost();
        var request = new GameCommand
        {
            ClientRequestId = 42,
            PlayerId = 2,
            Type = GameCommandType.PlaceTower,
            TowerDefinitionId = "tower",
            X = 50,
            Y = 200
        };
        var accepted = host.Submit(sequencedSession, request);
        var duplicate = host.Submit(sequencedSession, request);
        Check.True(accepted.Accepted, "host accepts legal command");
        Check.Equal(1L, accepted.Command.Sequence, "host assigns sequence");
        Check.True(duplicate.Duplicate, "duplicate request identified");
        Check.Equal(1, sequencedSession.Towers.Count, "duplicate command not applied twice");

        var malformed = new GameCommand
        {
            ClientRequestId = 43,
            PlayerId = 2,
            Type = GameCommandType.PlaceTower,
            TowerDefinitionId = null!,
            X = float.NaN,
            Y = 200
        };
        Check.True(!GameCommandProcessor.Apply(sequencedSession, malformed).Accepted,
            "malformed live command is rejected before gameplay lookup");
        Check.True(!host.Sequence(malformed).Accepted,
            "authority refuses to sequence malformed client input");
    }

    private static void NetworkDeterministicCommands()
    {
        Check.Equal(60, DeterministicSessionRunner.SimulationTicksPerSecond,
            "co-op deterministic simulation runs locally at 60 Hz");
        var cadenceRunner = new DeterministicSessionRunner(Session());
        Check.Equal(0, cadenceRunner.Advance(DeterministicSessionRunner.FixedStepSeconds * 0.5f),
            "a high-refresh half-frame remains a presentation-only sub-tick");
        Check.Nearly(DeterministicSessionRunner.FixedStepSeconds * 0.5f, cadenceRunner.PresentationLeadSeconds,
            "runner exposes local sub-tick time for smooth high-refresh rendering");
        Check.Equal(1, cadenceRunner.Advance(DeterministicSessionRunner.FixedStepSeconds * 0.5f),
            "two high-refresh half-frames advance exactly one authoritative tick");

        var first = SessionWithWave();
        var second = SessionWithWave();
        first.ConfigureCoOp(1);
        second.ConfigureCoOp(2);
        var firstRunner = new DeterministicSessionRunner(first);
        var secondRunner = new DeterministicSessionRunner(second);
        var placement = new GameCommand
        {
            Sequence = 1,
            ClientRequestId = 1,
            PlayerId = 2,
            Type = GameCommandType.PlaceTower,
            TowerDefinitionId = "tower",
            X = 50,
            Y = 200
        };
        var start = new GameCommand { Sequence = 2, ClientRequestId = 2, PlayerId = 1, Type = GameCommandType.StartWave };
        var auto = new GameCommand { Sequence = 3, ClientRequestId = 3, PlayerId = 1, Type = GameCommandType.ToggleAutoProtocol, EntityId = 1 };
        var overdrive = new GameCommand { Sequence = 4, ClientRequestId = 4, PlayerId = 2, Type = GameCommandType.OverdriveTower, EntityId = 1 };
        Check.True(firstRunner.Schedule(0, placement) && secondRunner.Schedule(0, placement), "schedule mirrored placement");
        Check.True(firstRunner.Schedule(1, start) && secondRunner.Schedule(1, start), "schedule mirrored wave");
        Check.True(firstRunner.Schedule(2, auto) && secondRunner.Schedule(2, auto), "schedule mirrored protocol automation");
        Check.True(firstRunner.Schedule(3, overdrive) && secondRunner.Schedule(3, overdrive), "schedule mirrored protocol activation");
        firstRunner.RunTicks(80);
        secondRunner.RunTicks(80);
        Check.Equal(SessionChecksum.Compute(first, firstRunner.Tick), SessionChecksum.Compute(second, secondRunner.Tick), "mirrored state checksum");
        Check.Equal(2, first.Towers[0].OwnerPlayerId, "mirrored ownership");
        Check.True(first.Towers[0].IsOverdriven, "mirrored active ability state");
        Check.True(first.OverdriveCooldownRemaining > 0, "mirrored cooldown state");
        Check.Equal(1, first.AutoOverdriveTowerId, "mirrored auto protocol state");

        var paused = Session();
        paused.ConfigureCoOp(1);
        var pausedRunner = new DeterministicSessionRunner(paused);
        Check.True(pausedRunner.Schedule(0, new GameCommand
        {
            Sequence = 1,
            PlayerId = 2,
            Type = GameCommandType.SetPaused,
            Paused = true
        }), "remote shared pause schedules authoritatively");
        pausedRunner.RunTicks(20);
        Check.True(paused.IsCoOpPaused, "shared pause remains active on both-player simulation state");
        Check.Equal(2, paused.CoOpPausePlayerId, "shared pause identifies the requesting player");
        Check.Nearly(0, paused.Statistics.SimulatedSeconds, "fixed ticks continue while shared gameplay time is frozen");
        paused.Content.Towers["beacon"] = new TowerDefinition
        {
            Id = "beacon",
            DisplayName = "Planning Beacon",
            Behavior = "aura",
            PurchaseCost = 0,
            Levels = new List<TowerLevelDefinition>
            {
                new() { AuraRange = 100, AuraAttackSpeedBonus = 0.25f, AuraRangeBonus = 0.1f }
            }
        };
        Check.True(pausedRunner.Schedule(pausedRunner.Tick, new GameCommand
        {
            Sequence = 2,
            PlayerId = 1,
            Type = GameCommandType.PlaceTower,
            TowerDefinitionId = "tower",
            X = 50,
            Y = 200
        }), "late tower placement remains deterministic while shared combat is paused");
        Check.True(pausedRunner.Schedule(pausedRunner.Tick, new GameCommand
        {
            Sequence = 3,
            PlayerId = 2,
            Type = GameCommandType.PlaceTower,
            TowerDefinitionId = "beacon",
            X = 110,
            Y = 200
        }), "late support placement remains deterministic while shared combat is paused");
        pausedRunner.RunTicks(1);
        Check.Equal(0, paused.Towers.Count,
            "authoritative pause rejects queued tower and support placement");
        Check.Nearly(0, paused.Statistics.SimulatedSeconds,
            "rejected paused commands do not advance gameplay time");
        Check.True(pausedRunner.Schedule(pausedRunner.Tick, new GameCommand
        {
            Sequence = 4,
            PlayerId = 1,
            Type = GameCommandType.SetPaused,
            Paused = false
        }), "either player can resume the shared defense");
        pausedRunner.RunTicks(1);
        Check.True(!paused.IsCoOpPaused && paused.Statistics.SimulatedSeconds > 0,
            "resuming restarts deterministic gameplay time on the command tick");
        Check.Equal(0, paused.CoOpPausePlayerId, "resuming clears stale pause attribution");
        Check.True(pausedRunner.Schedule(pausedRunner.Tick, new GameCommand
        {
            Sequence = 5,
            PlayerId = 1,
            Type = GameCommandType.PlaceTower,
            TowerDefinitionId = "tower",
            X = 50,
            Y = 200
        }) && pausedRunner.Schedule(pausedRunner.Tick, new GameCommand
        {
            Sequence = 6,
            PlayerId = 2,
            Type = GameCommandType.PlaceTower,
            TowerDefinitionId = "beacon",
            X = 110,
            Y = 200
        }), "construction commands can be issued after shared play resumes");
        pausedRunner.RunTicks(1);
        Check.True(paused.GetSupportBuff(paused.Towers.Single(tower => tower.Definition.Id == "tower")).IsActive,
            "resumed construction refreshes Beacon coverage normally");
    }

    private static void CoOpCommandHistoryBounds()
    {
        var authority = new AuthoritativeCommandHost();
        for (var requestId = 1; requestId <= AuthoritativeCommandHost.ReceiptHistoryLimit + 300; requestId++)
            Check.True(authority.Sequence(new GameCommand { PlayerId = 1, ClientRequestId = requestId, Type = GameCommandType.SetSpeed }).Accepted,
                "sequential authoritative request accepted");
        Check.True(authority.ReceiptHistoryCount <= AuthoritativeCommandHost.ReceiptHistoryLimit,
            "authoritative receipt cache remains bounded");
        Check.True(authority.AcceptedCommands.Count <= AuthoritativeCommandHost.AcceptedCommandHistoryLimit,
            "accepted-command diagnostics remain bounded");
        var expired = authority.Sequence(new GameCommand { PlayerId = 1, ClientRequestId = 1, Type = GameCommandType.SetSpeed });
        Check.True(expired.Duplicate && !expired.Accepted, "evicted request IDs remain protected from replay");
        var recentId = AuthoritativeCommandHost.ReceiptHistoryLimit + 300L;
        var recent = authority.Sequence(new GameCommand { PlayerId = 1, ClientRequestId = recentId, Type = GameCommandType.SetSpeed });
        Check.True(recent.Duplicate && recent.Accepted, "recent duplicate returns its original receipt");
        Check.True(authority.Sequence(new GameCommand { PlayerId = 2, ClientRequestId = 1, Type = GameCommandType.SetSpeed }).Accepted,
            "player two request is accepted before reconnect");
        var sequenceBeforeReconnect = authority.LastSequence;
        authority.BeginRequestSession(2);
        var restartedClient = authority.Sequence(new GameCommand { PlayerId = 2, ClientRequestId = 1, Type = GameCommandType.SetSpeed });
        Check.True(restartedClient.Accepted && !restartedClient.Duplicate && authority.LastSequence == sequenceBeforeReconnect + 1,
            "reconnected player can restart request numbering without resetting authoritative sequence");
        recent = authority.Sequence(new GameCommand { PlayerId = 1, ClientRequestId = recentId, Type = GameCommandType.SetSpeed });
        Check.True(recent.Duplicate && recent.Accepted,
            "rotating player two request history preserves host replay protection");
        Check.Throws<ArgumentOutOfRangeException>(() => authority.BeginRequestSession(3),
            "request-session rotation rejects an unknown player");

        var capacityRunner = new DeterministicSessionRunner(Session());
        for (var sequence = 1L; sequence <= DeterministicSessionRunner.MaximumPendingCommands; sequence++)
            Check.True(capacityRunner.Schedule(0,
                new GameCommand { Sequence = sequence, PlayerId = 1, Type = GameCommandType.SetSpeed, Speed = 1 }),
                "pending command fits bounded authority window");
        Check.Equal(DeterministicSessionRunner.MaximumPendingCommands, capacityRunner.PendingCommandCount,
            "pending-command count reaches but does not exceed its bound");
        Check.True(!capacityRunner.Schedule(0, new GameCommand
        {
            Sequence = DeterministicSessionRunner.MaximumPendingCommands + 1L,
            PlayerId = 1,
            Type = GameCommandType.SetSpeed,
            Speed = 1
        }), "pending command overflow is rejected");

        var session = Session();
        var runner = new DeterministicSessionRunner(session);
        Check.True(!runner.Schedule(DeterministicSessionRunner.MaximumFutureTicks + 1,
            new GameCommand { Sequence = 1, PlayerId = 1, Type = GameCommandType.SetSpeed, Speed = 2 }),
            "commands beyond the repair window are rejected");
        Check.True(runner.Schedule(0, new GameCommand { Sequence = 1, PlayerId = 1, Type = GameCommandType.SetSpeed, Speed = 2 }),
            "near-term command schedules");
        Check.True(!runner.Schedule(1, new GameCommand { Sequence = 1, PlayerId = 1, Type = GameCommandType.SetSpeed, Speed = 1 }),
            "pending duplicate sequence is rejected across ticks");
        runner.RunTicks(1);
        Check.True(!runner.Schedule(1, new GameCommand { Sequence = 1, PlayerId = 1, Type = GameCommandType.SetSpeed, Speed = 1 }),
            "applied duplicate sequence is rejected");

        for (var sequence = 2L; sequence <= DeterministicSessionRunner.AppliedSequenceHistoryLimit + 300L; sequence++)
        {
            Check.True(runner.Schedule(runner.Tick,
                new GameCommand { Sequence = sequence, PlayerId = 1, Type = GameCommandType.SetSpeed, Speed = sequence % 2 == 0 ? 1 : 2 }),
                "rolling sequence command schedules");
            runner.RunTicks(1);
        }
        Check.True(runner.AppliedSequenceHistoryCount <= DeterministicSessionRunner.AppliedSequenceHistoryLimit,
            "applied sequence history remains bounded");
        Check.True(runner.ExpiredAppliedSequenceFloor > 0 &&
            !runner.Schedule(runner.Tick, new GameCommand { Sequence = 1, PlayerId = 1, Type = GameCommandType.SetSpeed, Speed = 1 }),
            "compacted sequence floor still rejects ancient replay");
    }

    private static void CoOpBufferedJitterCommands()
    {
        var host = SessionWithWaves(2);
        var client = SessionWithWaves(2);
        host.ConfigureCoOp(1);
        client.ConfigureCoOp(2);
        host.Economy.AddCredits(1_500);
        client.Economy.AddCredits(1_500);
        var hostRunner = new DeterministicSessionRunner(host);
        var clientRunner = new DeterministicSessionRunner(client);
        var deliveries = new[]
        {
            (Target: 8L, Delay: 5L, Command: new GameCommand { Sequence = 1, ClientRequestId = 1, PlayerId = 2, Type = GameCommandType.PlaceTower, TowerDefinitionId = "tower", X = 50, Y = 200 }),
            (Target: 12L, Delay: 0L, Command: new GameCommand { Sequence = 2, ClientRequestId = 2, PlayerId = 1, Type = GameCommandType.PlaceTower, TowerDefinitionId = "tower", X = 50, Y = 90 }),
            (Target: 18L, Delay: 3L, Command: new GameCommand { Sequence = 3, ClientRequestId = 3, PlayerId = 1, Type = GameCommandType.UpgradeTower, EntityId = 1 }),
            (Target: 24L, Delay: 1L, Command: new GameCommand { Sequence = 4, ClientRequestId = 4, PlayerId = 2, Type = GameCommandType.SpecializeTower, EntityId = 1, SpecializationId = "alpha" }),
            (Target: 30L, Delay: 4L, Command: new GameCommand { Sequence = 5, ClientRequestId = 5, PlayerId = 1, Type = GameCommandType.SetTargetMode, EntityId = 1, TargetMode = TargetMode.Armored }),
            (Target: 36L, Delay: 2L, Command: new GameCommand { Sequence = 6, ClientRequestId = 6, PlayerId = 2, Type = GameCommandType.OverdriveTower, EntityId = 1 }),
            (Target: 38L, Delay: 5L, Command: new GameCommand { Sequence = 7, ClientRequestId = 7, PlayerId = 2, Type = GameCommandType.ToggleAutoProtocol, EntityId = 2 }),
            (Target: 42L, Delay: 0L, Command: new GameCommand { Sequence = 8, ClientRequestId = 8, PlayerId = 1, Type = GameCommandType.StartWave }),
            (Target: 50L, Delay: 3L, Command: new GameCommand { Sequence = 9, ClientRequestId = 9, PlayerId = 2, Type = GameCommandType.SetSpeed, Speed = 2f }),
            (Target: 90L, Delay: 5L, Command: new GameCommand { Sequence = 10, ClientRequestId = 10, PlayerId = 1, Type = GameCommandType.SellTower, EntityId = 2 })
        };
        foreach (var delivery in deliveries)
            Check.True(hostRunner.Schedule(delivery.Target, delivery.Command), "host schedules buffered command");

        for (var tick = 0L; tick < 220; tick++)
        {
            foreach (var delivery in deliveries.Where(delivery => delivery.Target - delivery.Delay == tick))
                Check.True(clientRunner.Schedule(delivery.Target, delivery.Command), "jittered command arrives inside six-tick buffer");
            hostRunner.RunTicks(1);
            clientRunner.RunTicks(1);
        }

        Check.Equal(SessionChecksum.Compute(host, hostRunner.Tick), SessionChecksum.Compute(client, clientRunner.Tick),
            "zero-to-five-tick delivery jitter preserves authoritative state");
        Check.Equal(1, host.Towers.Count, "shared remote sale applied once");
        Check.Equal(2, host.Towers[0].OwnerPlayerId, "original placer survives shared cross-player operations");
        Check.Equal("alpha", host.Towers[0].SpecializationId!, "jittered specialization applied");
        Check.Equal(TargetMode.Armored, host.Towers[0].TargetMode, "jittered target mode applied");
        Check.Equal(0, host.AutoOverdriveTowerId, "selling the armed tower clears shared automation");

        var lateRunner = new DeterministicSessionRunner(Session());
        lateRunner.RunTicks(2);
        Check.True(!lateRunner.Schedule(1, new GameCommand { Sequence = 99, PlayerId = 2, Type = GameCommandType.SetSpeed, Speed = 2 }),
            "a command arriving after its authoritative tick is rejected for resynchronization");
    }

    private static void CoOpActiveStateSnapshot()
    {
        var host = SessionWithWave();
        host.ConfigureCoOp(1);
        var hostRunner = new DeterministicSessionRunner(host);
        var place = new GameCommand
        {
            Sequence = 1,
            ClientRequestId = 1,
            PlayerId = 2,
            Type = GameCommandType.PlaceTower,
            TowerDefinitionId = "tower",
            X = 50,
            Y = 200
        };
        var start = new GameCommand { Sequence = 2, ClientRequestId = 2, PlayerId = 1, Type = GameCommandType.StartWave };
        Check.True(hostRunner.Schedule(0, place), "snapshot placement scheduled");
        Check.True(hostRunner.Schedule(1, start), "snapshot wave scheduled");
        hostRunner.RunTicks(8);
        Check.True(host.Waves.IsActive && host.Enemies.Count > 0, "snapshot captured during active wave");
        host.Enemies[0].ApplyStatus(new StatusApplication { Type = StatusType.Slow, Duration = 2, Magnitude = 0.25f, SourceId = 1 });
        host.Enemies[0].ApplyStatus(new StatusApplication
        {
            Type = StatusType.Burn,
            Duration = 2,
            Magnitude = 4,
            SourceId = 1,
            ArmorPierce = 3
        });
        Check.True(host.TryDeployEmergencyDefense(new Vector2(200, 30)), "snapshot stored plate deployment");
        Check.True(host.TryDeployEmergencyDefense(new Vector2(300, 30)), "snapshot direct plate deployment");
        Check.True(host.Enemies[0].TryApplyKnockback(4, 0.75f, host.Map.Path), "snapshot enemy knockback grace");
        Check.True(host.TryToggleAutoProtocol(host.Towers[0].Id, 2), "snapshot automatic protocol armed");
        Check.True(host.TryOverdriveTower(host.Towers[0].Id, 2), "snapshot captures a remote-activated Protocol");
        Check.True(host.SetCoOpPaused(true), "snapshot captures a shared paused match");

        var future = new GameCommand { Sequence = 3, ClientRequestId = 3, PlayerId = 2, Type = GameCommandType.SetPaused, Paused = false };
        Check.True(hostRunner.Schedule(hostRunner.Tick + 3, future), "future resume command scheduled before snapshot");
        var state = host.CaptureCoOpState(hostRunner.Tick, 0, false);
        state.PendingCommands = hostRunner.CapturePendingCommands();
        var json = JsonSerializer.Serialize(state);
        var transferred = JsonSerializer.Deserialize<CoOpStateSnapshot>(json)!;
        var client = GameSession.RestoreCoOpState(host.Content, transferred, 2);
        var clientRunner = new DeterministicSessionRunner(client, transferred.Tick);
        clientRunner.RestorePendingCommands(transferred.PendingCommands);

        Check.Equal(SessionChecksum.Compute(host, hostRunner.Tick), SessionChecksum.Compute(client, clientRunner.Tick), "snapshot checksum matches immediately");
        Check.Equal(2, client.Towers[0].OwnerPlayerId, "snapshot preserves original placer");
        Check.Equal(host.Towers[0].Id, client.AutoOverdriveTowerId, "snapshot restores automatic protocol tower");
        Check.True(client.Towers[0].IsOverdriven, "snapshot restores the remote Protocol animation state");
        Check.Nearly(host.Towers[0].OverdriveRemaining, client.Towers[0].OverdriveRemaining,
            "snapshot restores the exact Protocol animation timer");
        Check.Nearly(host.GetEffectiveAttacksPerSecond(host.Towers[0]), client.GetEffectiveAttacksPerSecond(client.Towers[0]),
            "snapshot restores the active Protocol stat package");
        Check.True(client.IsCoOpPaused, "snapshot restores synchronized pause state");
        Check.Equal(1, client.CoOpPausePlayerId, "snapshot restores the host's pause attribution");
        Check.Equal(2, client.Enemies[0].StatusEffects.Active.Count, "snapshot restores status effects");
        Check.Nearly(3, client.Enemies[0].StatusEffects.Active.Single(status => status.Type == StatusType.Burn).ArmorPierce,
            "snapshot restores burn armor pierce");
        Check.Equal(1, client.EmergencyDirectPurchasesThisWave, "snapshot restores escalating plate purchase count");
        Check.Nearly(host.Enemies[0].KnockbackGraceRemaining, client.Enemies[0].KnockbackGraceRemaining, "snapshot restores plate knockback grace");
        Check.Equal(1, clientRunner.CapturePendingCommands().Count, "snapshot restores future commands");
        hostRunner.RunTicks(20);
        clientRunner.RunTicks(20);
        Check.Equal(SessionChecksum.Compute(host, hostRunner.Tick), SessionChecksum.Compute(client, clientRunner.Tick), "restored sessions remain deterministic");
        Check.True(!client.IsCoOpPaused, "restored future resume command executes");

        var intermissionHost = SessionWithWave();
        Check.True(intermissionHost.StartNextWave(), "start wave for intermission snapshot");
        ResolveSingleEnemyWave(intermissionHost);
        var intermissionState = intermissionHost.CaptureCoOpState(40, 0, false);
        Check.Equal(0, intermissionState.Waves.GroupIndex, "completed wave clears inactive group index");
        Check.Equal(0, intermissionState.Waves.SpawnedInGroup, "completed wave clears inactive spawn progress");
        Check.Nearly(0, intermissionState.Waves.GroupTimer, "completed wave clears inactive group timer");
        Check.Nearly(0, intermissionState.Waves.DelayRemaining, "completed wave clears inactive group delay");
        var intermissionClient = GameSession.RestoreCoOpState(intermissionHost.Content, intermissionState, 2);
        Check.Equal(SessionChecksum.Compute(intermissionHost, 40), SessionChecksum.Compute(intermissionClient, 40),
            "intermission reconnect preserves the complete authoritative checksum");

        var compactionHost = Session();
        Check.True(compactionHost.TryPlaceTower("tower", new Vector2(50, 200)),
            "place tower for attribution-phase reconnect");
        for (var index = 0; index < 15; index++) compactionHost.Update(0.05f);
        var compactionState = compactionHost.CaptureCoOpState(50, 0, false);
        var compactionClient = GameSession.RestoreCoOpState(compactionHost.Content, compactionState, 2);
        Check.Nearly(compactionHost.Statistics.AttributionCompactionRemaining,
            compactionClient.Statistics.AttributionCompactionRemaining,
            "reconnect preserves telemetry compaction phase");
        Check.True(compactionHost.TrySellTower(compactionHost.Towers[0].Id), "sell host tower after reconnect capture");
        Check.True(compactionClient.TrySellTower(compactionClient.Towers[0].Id), "sell client tower after reconnect capture");
        for (var index = 0; index < 26; index++)
        {
            compactionHost.Update(0.05f);
            compactionClient.Update(0.05f);
        }
        Check.Equal(0, compactionHost.Statistics.TowerDefinitionByInstance.Count,
            "host prunes sold attribution source on restored phase");
        Check.Equal(0, compactionClient.Statistics.TowerDefinitionByInstance.Count,
            "client prunes sold attribution source on restored phase");
        Check.Equal(SessionChecksum.Compute(compactionHost, 51), SessionChecksum.Compute(compactionClient, 51),
            "sold-source cleanup remains synchronized after reconnect");
    }

    private static void CoOpTowerPathReconstruction()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        var map = content.Maps["foundry_loop"];
        var region = map.BuildableRegions[0];
        var position = new Vector2(region.X + region.Width * 0.5f, region.Y + region.Height * 0.5f);
        var pathCount = 0;

        foreach (var definition in content.Towers.Values)
        foreach (var doctrine in definition.Tier2Doctrines)
        foreach (var specialization in definition.Specializations)
        {
            var session = new GameSession(content, map.Id, "hard");
            session.ConfigureCoOp(1);
            session.Economy.AddCredits(5_000);
            Check.True(session.TryPlaceTower(definition.Id, position, 2, false),
                $"place {definition.Id} for {doctrine.Id}>{specialization.Id}");
            var tower = session.Towers.Single();
            Check.True(session.TryChooseTowerDoctrine(tower.Id, doctrine.Id, 1),
                $"shared doctrine {definition.Id}:{doctrine.Id}");
            Check.True(session.TrySpecializeTower(tower.Id, specialization.Id, 1),
                $"shared final role {definition.Id}:{specialization.Id}");
            if (!tower.IsSupport)
                Check.True(session.TrySetTargetMode(tower.Id, TargetMode.Armored, 1),
                    $"shared targeting {definition.Id}:{specialization.Id}");
            Check.True(session.TryToggleAutoProtocol(tower.Id, 1),
                $"automatic Protocol assignment {definition.Id}:{specialization.Id}");
            Check.True(session.TryOverdriveTower(tower.Id, 2),
                $"shared Protocol activation {definition.Id}:{specialization.Id}");

            var snapshot = session.CaptureCoOpState(23, 0, false);
            Check.True(CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope
            {
                Type = CoOpMessageType.StateSnapshot,
                PlayerId = 1,
                Tick = snapshot.Tick,
                State = snapshot
            }), $"{definition.Id}:{doctrine.Id}>{specialization.Id} envelope");
            var peer = GameSession.RestoreCoOpState(content, snapshot, 2);
            var restored = peer.Towers.Single();
            Check.Equal(2, restored.OwnerPlayerId, $"{definition.Id} original owner");
            Check.Equal(doctrine.Id, restored.DoctrineId!, $"{definition.Id} doctrine identity");
            Check.Equal(specialization.Id, restored.SpecializationId!, $"{definition.Id} final-role identity");
            Check.True(restored.IsOverdriven && peer.AutoOverdriveTowerId == restored.Id,
                $"{definition.Id} Protocol state");
            Check.Equal(SessionChecksum.Compute(session, 23), SessionChecksum.Compute(peer, 23),
                $"{definition.Id}:{doctrine.Id}>{specialization.Id} checksum");
            pathCount++;
        }

        Check.Equal(40, pathCount, "every complete tower path reconstructs through co-op");
    }

    private static void CoOpTacticalStateReconstruction()
    {
        var host = SessionWithWave();
        host.ConfigureCoOp(1);
        host.Economy.AddCredits(1_000);
        var runner = new DeterministicSessionRunner(host);
        var commands = new[]
        {
            new GameCommand { Sequence = 1, ClientRequestId = 1, PlayerId = 2, Type = GameCommandType.PlaceGenerator, X = 50, Y = 200 },
            new GameCommand { Sequence = 2, ClientRequestId = 1, PlayerId = 1, Type = GameCommandType.UpgradeGenerator },
            new GameCommand { Sequence = 3, ClientRequestId = 2, PlayerId = 2, Type = GameCommandType.UpgradeGenerator },
            new GameCommand { Sequence = 4, ClientRequestId = 3, PlayerId = 2, Type = GameCommandType.DeployEmergencyDefense, X = 200, Y = 30 },
            new GameCommand { Sequence = 5, ClientRequestId = 2, PlayerId = 1, Type = GameCommandType.StartWave }
        };
        for (var index = 0; index < commands.Length; index++)
            Check.True(runner.Schedule(index, commands[index]), $"schedule tactical co-op command {index + 1}");
        runner.RunTicks(commands.Length);

        Check.True(host.Waves.IsActive && host.Enemies.Count > 0, "tactical reconnect captures active combat");
        Check.Equal(2, host.Generator!.OwnerPlayerId, "player two owns the reconstructed Forge");
        Check.Equal(2, host.Generator.LevelIndex, "shared upgrades advance the Forge to level three");
        Check.Equal(2, host.EmergencyDefenses.Single().OwnerPlayerId, "player two owns the reconstructed Plate");

        var plate = host.EmergencyDefenses.Single();
        var enemy = host.Enemies[0];
        var travelSeconds = MathF.Max(0, (plate.Position.X - enemy.DistanceAlongPath) / enemy.CurrentSpeed);
        enemy.UpdateMovement(travelSeconds, host.Map.Path);
        new TacticalDefenseSystem().Update(0.25f, host);
        Check.Equal(1, plate.ChargesRemaining, "captured Plate has spent exactly one pulse");
        Check.True(plate.CooldownRemaining > 0 && plate.HandledEnemyIds.Contains(enemy.Id),
            "captured Plate retains its trigger cooldown and handled enemy identity");
        Check.True(host.Generator.ProductionRemaining > 0 &&
            host.Generator.ProductionRemaining < host.Generator.Level.ProductionSeconds,
            "captured Forge retains partial wave-powered production progress");

        var snapshot = host.CaptureCoOpState(runner.Tick, 0, false);
        var transferred = JsonSerializer.Deserialize<CoOpStateSnapshot>(JsonSerializer.Serialize(snapshot))!;
        var peer = GameSession.RestoreCoOpState(host.Content, transferred, 2);
        var peerRunner = new DeterministicSessionRunner(peer, transferred.Tick);
        Check.Equal(SessionChecksum.Compute(host, runner.Tick), SessionChecksum.Compute(peer, peerRunner.Tick),
            "partially spent tactical state reconstructs exactly");
        Check.Equal(2, peer.Generator!.OwnerPlayerId, "Forge owner survives reconnect");
        Check.Equal(2, peer.Generator.LevelIndex, "Forge level survives reconnect");
        Check.Nearly(host.Generator.ProductionRemaining, peer.Generator.ProductionRemaining,
            "Forge production phase survives reconnect");
        Check.True(peer.EmergencyDefenses.Single().HandledEnemyIds.Contains(enemy.Id),
            "Plate handled-enemy identity survives reconnect");

        runner.RunTicks(80);
        peerRunner.RunTicks(80);
        Check.Equal(SessionChecksum.Compute(host, runner.Tick), SessionChecksum.Compute(peer, peerRunner.Tick),
            "reconnected tactical systems remain deterministic through rearming and production");
    }

    private static void CoOpGrantedShieldReconstruction()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        foreach (var definition in content.Enemies.Values)
        foreach (var rank in new[] { "Standard", "Elite", "Boss" })
        {
            var host = new GameSession(content, "foundry_loop", "normal", "close_quarters");
            host.ConfigureCoOp(1);
            host.SpawnEnemy(definition.Id, 1.3f, 1, rank);
            var recipient = host.Enemies.Single();
            host.SpawnEnemy("t1_crawler", 1, 1, signalRole: EnemySignalRole.Bulwark);
            var carrier = host.Enemies.Last();
            for (var pulse = 0; pulse < 2; pulse++)
            {
                carrier.ArmSignalAbility(0);
                host.TryActivateEnemySignal(carrier);
            }
            var shieldCapacity = definition.Shield + recipient.MaxHealth * host.Challenge.CounterShieldCapacityFraction;
            Check.Nearly(shieldCapacity, recipient.Shield,
                $"{definition.Id} {rank}: real Bulwark pulses reach the authored shield cap");
            Check.Equal(EnemySignalRole.None, recipient.SignalRole,
                "shield recipients do not need a signal role");
            host.Enemies.Remove(carrier);
            var snapshot = host.CaptureCoOpState(18, 0, false);
            var transferred = JsonSerializer.Deserialize<CoOpStateSnapshot>(JsonSerializer.Serialize(snapshot))!;
            var peer = GameSession.RestoreCoOpState(content, transferred, 2);
            Check.Nearly(recipient.Shield, peer.Enemies.Single().Shield,
                $"{definition.Id} {rank}: granted shields survive reconnect after their carrier is gone");
            Check.Equal(SessionChecksum.Compute(host, 18), SessionChecksum.Compute(peer, 18),
                $"{definition.Id} {rank}: granted-shield snapshot preserves the synchronized checksum");
            transferred.Enemies.Single().Shield = shieldCapacity + 1;
            Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(content, transferred, 2),
                $"{definition.Id} {rank}: Gauntlet rejects shields above its authored cap");

            foreach (var challenge in new[] { "standard", "core_six", "no_reserves" })
            {
                var ordinary = new GameSession(content, "foundry_loop", "normal", challenge);
                ordinary.ConfigureCoOp(1);
                ordinary.SpawnEnemy(definition.Id, 1.3f, 1, rank);
                var native = ordinary.Enemies.Single();
                var nativeSnapshot = ordinary.CaptureCoOpState(18, 0, false);
                var nativePeer = GameSession.RestoreCoOpState(content, nativeSnapshot, 2);
                Check.Nearly(native.Shield, nativePeer.Enemies.Single().Shield,
                    $"{challenge} {definition.Id} {rank}: native and boss shields remain valid");
                Check.Equal(SessionChecksum.Compute(ordinary, 18), SessionChecksum.Compute(nativePeer, 18),
                    $"{challenge} {definition.Id} {rank}: native shield reconstruction preserves the checksum");
                nativeSnapshot.Enemies.Single().Shield = native.Shield + 1;
                Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(content, nativeSnapshot, 2),
                    $"{challenge} {definition.Id} {rank}: a mode without Bulwark rejects any shield above its native cap");
            }
        }
    }

    private static void CoOpMalformedSnapshotRejection()
    {
        var session = SessionWithWave();

        var invalidPauseOwner = session.CaptureCoOpState(0, 0, false);
        invalidPauseOwner.IsPaused = true;
        invalidPauseOwner.PausedByPlayerId = 0;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, invalidPauseOwner, 2),
            "paused snapshot requires a valid requesting player");

        var stalePauseOwner = session.CaptureCoOpState(0, 0, false);
        stalePauseOwner.PausedByPlayerId = 1;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, stalePauseOwner, 2),
            "running snapshot rejects stale pause attribution");

        var normalizedSpeed = session.CaptureCoOpState(0, 0, false);
        normalizedSpeed.Speed = 1.2f;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, normalizedSpeed, 2),
            "reconnect rejects speed values that reconstruction would normalize differently");

        var excessLives = session.CaptureCoOpState(0, 0, false);
        excessLives.Economy.Lives = session.Economy.StartingLives + 1;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, excessLives, 2),
            "reconnect rejects lives above the selected difficulty limit");

        var oversizedHeader = session.CaptureCoOpState(0, 0, false);
        oversizedHeader.AnnouncementSubtitle = new string('X', 513);
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, oversizedHeader, 2),
            "oversized presentational snapshot strings are rejected before reaching the UI");

        var missingCollection = session.CaptureCoOpState(0, 0, false);
        missingCollection.Towers = null!;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, missingCollection, 2),
            "missing snapshot collections fail with a data error");

        var impossibleBranchSession = Session();
        Check.True(impossibleBranchSession.TryPlaceTower("tower", new Vector2(50, 200)),
            "place tower for malformed branch test");
        var impossibleBranch = impossibleBranchSession.CaptureCoOpState(0, 0, false);
        impossibleBranch.Towers[0].SpecializationId = "alpha";
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, impossibleBranch, 2),
            "a final specialization cannot restore onto a level-one tower");

        var oversizedBranch = impossibleBranchSession.CaptureCoOpState(0, 0, false);
        oversizedBranch.Towers[0].DoctrineId = new string('X', 129);
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, oversizedBranch, 2),
            "oversized branch identity is rejected at the snapshot boundary");

        var duplicateEnemies = session.CaptureCoOpState(0, 0, false);
        duplicateEnemies.Enemies.Add(new EnemyRuntimeState { Id = 7, DefinitionId = "enemy" });
        duplicateEnemies.Enemies.Add(new EnemyRuntimeState { Id = 7, DefinitionId = "enemy" });
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, duplicateEnemies, 2),
            "duplicate network enemy identities are rejected before dictionary restoration");

        var staleIdentity = session.CaptureCoOpState(0, 0, false);
        staleIdentity.Enemies.Add(new EnemyRuntimeState { Id = staleIdentity.NextEnemyId, DefinitionId = "enemy" });
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, staleIdentity, 2),
            "stale next-entity identities are rejected instead of silently changing the client checksum");

        var overflowedPlateIdentity = session.CaptureCoOpState(0, 0, false);
        overflowedPlateIdentity.NextEmergencyDefenseId = GameConstants.ExhaustedPulsePlateNextId + 1;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, overflowedPlateIdentity, 2),
            "reconnect rejects Pulse Plate identities outside the reserved damage-source namespace");

        var onePlayerReady = session.CaptureCoOpState(0, 0b01, false);
        _ = GameSession.RestoreCoOpState(session.Content, onePlayerReady, 2);

        var bothPlayersReady = session.CaptureCoOpState(0, 0b11, true, true);
        _ = GameSession.RestoreCoOpState(session.Content, bothPlayersReady, 2);

        var startWithoutBothPlayers = session.CaptureCoOpState(0, 0b01, true);
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, startWithoutBothPlayers, 2),
            "queued co-op wave start requires both ready players");

        var strandedBothPlayers = session.CaptureCoOpState(0, 0b11, false);
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, strandedBothPlayers, 2),
            "both ready players cannot restore without their queued wave start");

        var orphanedEarlyBonus = session.CaptureCoOpState(0, 0, false, true);
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, orphanedEarlyBonus, 2),
            "early-call eligibility cannot restore without a queued co-op wave start");

        var displacedTowerSession = Session();
        Check.True(displacedTowerSession.TryPlaceTower("tower", new Vector2(50, 200)),
            "place tower for malformed layout test");
        var displacedTower = displacedTowerSession.CaptureCoOpState(0, 0, false);
        displacedTower.Towers[0].X = 500;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, displacedTower, 2),
            "reconnect rejects towers outside the selected map's buildable area");

        var underfundedTower = displacedTowerSession.CaptureCoOpState(0, 0, false);
        underfundedTower.Towers[0].InvestedCredits = displacedTowerSession.Content.Towers["tower"].PurchaseCost - 1;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, underfundedTower, 2),
            "reconnect rejects tower investment that reconstruction would increase");

        var displacedPlateSession = Session();
        Check.True(displacedPlateSession.TryDeployEmergencyDefense(new Vector2(200, 30)),
            "place Pulse Plate for malformed layout test");
        var displacedPlate = displacedPlateSession.CaptureCoOpState(0, 0, false);
        displacedPlate.PulsePlates[0].Y = 200;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, displacedPlate, 2),
            "reconnect rejects Pulse Plates outside the selected map's road");

        var excessPlateCharge = displacedPlateSession.CaptureCoOpState(0, 0, false);
        excessPlateCharge.PulsePlates[0].ChargesRemaining =
            displacedPlateSession.Content.Tactics.EmergencyDefense.Charges + 1;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, excessPlateCharge, 2),
            "reconnect rejects Pulse Plate charges that reconstruction would clamp");

        var displacedForgeSession = Session();
        displacedForgeSession.Economy.AddCredits(20);
        Check.True(displacedForgeSession.TryPlaceGenerator(new Vector2(50, 200)),
            "place Plate Forge for malformed layout test");
        var displacedForge = displacedForgeSession.CaptureCoOpState(0, 0, false);
        displacedForge.Generator!.Y = 30;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, displacedForge, 2),
            "reconnect rejects a Plate Forge restored onto the road");

        var excessForgeTimer = displacedForgeSession.CaptureCoOpState(0, 0, false);
        excessForgeTimer.Generator!.ProductionRemaining =
            displacedForgeSession.Content.Tactics.Generator.Levels[0].ProductionSeconds + 1;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, excessForgeTimer, 2),
            "reconnect rejects Plate Forge timers that reconstruction would clamp");

        var inconsistentWaveSession = SessionWithWave();
        Check.True(inconsistentWaveSession.StartNextWave(), "start active wave for malformed progress test");
        var activeWaveReady = inconsistentWaveSession.CaptureCoOpState(0, 0b01, false);
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, activeWaveReady, 2),
            "active combat cannot retain stale co-op readiness");
        var inconsistentWave = inconsistentWaveSession.CaptureCoOpState(0, 0, false);
        inconsistentWave.Waves.QueuedEnemies++;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, inconsistentWave, 2),
            "queued enemies must agree with authoritative group progress");

        var staleInactiveProgress = session.CaptureCoOpState(0, 0, false);
        staleInactiveProgress.Waves.GroupIndex = 1;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, staleInactiveProgress, 2),
            "inactive reconnect snapshots cannot retain stale group progress that restoration would reset");

        var invalidProgress = session.CaptureCoOpState(0, 0, false);
        invalidProgress.Enemies.Add(new EnemyRuntimeState
        {
            Id = 1,
            DefinitionId = "enemy",
            DistanceAlongPath = session.Map.Path.TotalLength + 1
        });
        invalidProgress.NextEnemyId = 2;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, invalidProgress, 2),
            "enemy progress beyond the map path is rejected instead of clamped into divergence");

        var invalidBurnPhaseSession = SessionWithWave();
        invalidBurnPhaseSession.SpawnEnemy("enemy", 1, 1);
        invalidBurnPhaseSession.Enemies[0].ApplyStatus(new StatusApplication
        {
            Type = StatusType.Burn,
            Duration = 2,
            Magnitude = 5,
            SourceId = 1,
            TickInterval = 0.5f
        });
        var invalidBurnPhase = invalidBurnPhaseSession.CaptureCoOpState(0, 0, false);
        invalidBurnPhase.Enemies[0].Statuses[0].TickProgress = float.MaxValue;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, invalidBurnPhase, 2),
            "impossible burn phase is rejected before it can create an unbounded tick loop");

        var clampedBurnInterval = invalidBurnPhaseSession.CaptureCoOpState(0, 0, false);
        clampedBurnInterval.Enemies[0].Statuses[0].TickInterval = 0.01f;
        clampedBurnInterval.Enemies[0].Statuses[0].TickProgress = 0;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, clampedBurnInterval, 2),
            "reconnect rejects burn intervals that status reconstruction would clamp");

        var excessEnemyHealth = invalidBurnPhaseSession.CaptureCoOpState(0, 0, false);
        excessEnemyHealth.Enemies[0].Health = invalidBurnPhaseSession.Enemies[0].MaxHealth + 1;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, excessEnemyHealth, 2),
            "reconnect rejects enemy health above its authored scaled maximum");

        var nonfiniteProjectile = session.CaptureCoOpState(0, 0, false);
        nonfiniteProjectile.Projectiles.Add(new ProjectileRuntimeState
        {
            X = float.NaN,
            Kind = (int)ProjectileKind.Straight,
            Speed = 100,
            Damage = 10,
            Radius = 2
        });
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, nonfiniteProjectile, 2),
            "nonfinite network combat state is rejected");

        var clampedProjectile = session.CaptureCoOpState(0, 0, false);
        clampedProjectile.Projectiles.Add(new ProjectileRuntimeState
        {
            Kind = (int)ProjectileKind.Straight,
            Speed = 100,
            Damage = 10,
            PriorityDamageMultiplier = 0.5f,
            Radius = 2
        });
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, clampedProjectile, 2),
            "reconnect rejects projectile priority multipliers that reconstruction would raise");

        var orphanedHomingProjectile = session.CaptureCoOpState(0, 0, false);
        orphanedHomingProjectile.Projectiles.Add(new ProjectileRuntimeState
        {
            TargetEnemyId = 99,
            Kind = (int)ProjectileKind.Homing,
            Speed = 100,
            Damage = 10,
            Radius = 2
        });
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, orphanedHomingProjectile, 2),
            "orphaned homing targets are rejected instead of becoming silent client-only misses");

        var excessivePending = session.CaptureCoOpState(0, 0, false);
        excessivePending.PendingCommands = Enumerable.Range(1, DeterministicSessionRunner.MaximumPendingCommands + 1)
            .Select(sequence => new ScheduledCommandState
            {
                Tick = 1,
                Command = new GameCommand { Sequence = sequence, PlayerId = 1, Type = GameCommandType.SetSpeed, Speed = 1 }
            }).ToList();
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, excessivePending, 2),
            "oversized network command state is rejected before allocation into the runner");

        var missingStatistics = session.CaptureCoOpState(0, 0, false);
        missingStatistics.Statistics.Towers = null!;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, missingStatistics, 2),
            "missing nested telemetry state is rejected cleanly");

        var invalidCompactionPhase = session.CaptureCoOpState(0, 0, false);
        invalidCompactionPhase.Statistics.AttributionCompactionRemaining = 0;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, invalidCompactionPhase, 2),
            "current reconnect snapshots cannot omit the telemetry maintenance phase");
    }

    private static void CoOpChecksumCoverage()
    {
        Check.True(!CoOpChecksumWindow.IsAcceptable(100, 100, 100),
            "checksum from the repaired snapshot tick is fenced as pre-repair traffic");
        Check.True(CoOpChecksumWindow.IsAcceptable(120, 100, 120),
            "fresh post-snapshot checksum is accepted");
        Check.True(!CoOpChecksumWindow.IsAcceptable(
                DeterministicSessionRunner.MaximumFutureTicks + 500, 100, 200),
            "stale checksum outside the bounded history window is ignored");
        Check.True(!CoOpChecksumWindow.IsAcceptable(100, -1, 100 + DeterministicSessionRunner.MaximumFutureTicks + 1),
            "far-future checksum cannot accumulate while a peer catches up");

        var host = SessionWithWave();
        host.Content.Towers["tower"].Tier2Doctrines = new List<TowerDoctrineDefinition>
        {
            new() { Id = "tempo", DisplayName = "Tempo", ShortLabel = "TEMPO", Summary = "Fast", UpgradeCost = 50, AttackSpeedMultiplier = 1.1f },
            new() { Id = "focus", DisplayName = "Focus", ShortLabel = "FOCUS", Summary = "Hard", UpgradeCost = 50, DamageMultiplier = 1.1f }
        };
        Check.True(host.TryPlaceTower("tower", new Vector2(50, 200)), "checksum coverage places tower");
        Check.True(host.TryChooseTowerDoctrine(host.Towers[0].Id, "tempo"), "checksum coverage chooses doctrine");
        Check.True(host.StartNextWave(), "checksum coverage starts wave");
        host.Update(0.05f);
        Check.True(host.Enemies.Count > 0, "checksum coverage has active enemy");
        host.Projectiles.Add(new ProjectileInstance(
            new Vector2(40, 40),
            host.Enemies[0].Position,
            host.Enemies[0],
            120,
            ProjectileKind.Homing,
            0,
            new DamagePayload { Damage = 5, SourceTowerId = host.Towers[0].Id },
            Color.Cyan,
            3));
        var tick = 1L;
        var baseline = SessionChecksum.Compute(host, tick);

        var speedState = host.CaptureCoOpState(tick, 0, false);
        speedState.Enemies[0].SpeedMultiplier += 0.05f;
        var speedDrift = GameSession.RestoreCoOpState(host.Content, speedState, 2);
        Check.True(baseline != SessionChecksum.Compute(speedDrift, tick),
            "checksum detects hidden enemy speed-scale drift before positions diverge");

        var statisticsState = host.CaptureCoOpState(tick, 0, false);
        statisticsState.Statistics.GeneratedCharges++;
        var statisticsDrift = GameSession.RestoreCoOpState(host.Content, statisticsState, 2);
        Check.True(baseline != SessionChecksum.Compute(statisticsDrift, tick),
            "checksum detects run-analysis drift before the results screen");

        var identityState = host.CaptureCoOpState(tick, 0, false);
        identityState.NextTowerId += 10;
        var identityDrift = GameSession.RestoreCoOpState(host.Content, identityState, 2);
        Check.True(baseline != SessionChecksum.Compute(identityDrift, tick),
            "checksum detects latent future-entity identity drift");

        var investmentState = host.CaptureCoOpState(tick, 0, false);
        investmentState.Towers[0].InvestedCredits += 10;
        var investmentDrift = GameSession.RestoreCoOpState(host.Content, investmentState, 2);
        Check.True(baseline != SessionChecksum.Compute(investmentDrift, tick),
            "checksum detects latent sale-value drift");

        var doctrineState = host.CaptureCoOpState(tick, 0, false);
        doctrineState.Towers[0].DoctrineId = "focus";
        var doctrineDrift = GameSession.RestoreCoOpState(host.Content, doctrineState, 2);
        Check.True(baseline != SessionChecksum.Compute(doctrineDrift, tick),
            "checksum detects tier two doctrine drift");

        var deathState = host.CaptureCoOpState(tick, 0, false);
        deathState.Enemies[0].IsDead = true;
        var deathDrift = GameSession.RestoreCoOpState(host.Content, deathState, 2);
        Check.True(baseline != SessionChecksum.Compute(deathDrift, tick),
            "checksum detects enemy death-transition drift before cleanup");

        var escapeState = host.CaptureCoOpState(tick, 0, false);
        escapeState.Enemies[0].HasEscaped = true;
        var escapeDrift = GameSession.RestoreCoOpState(host.Content, escapeState, 2);
        Check.True(baseline != SessionChecksum.Compute(escapeDrift, tick),
            "checksum detects enemy escape-transition drift before cleanup");

        var bossPulseState = host.CaptureCoOpState(tick, 0, false);
        bossPulseState.Enemies[0].BossPhasePulsePending = true;
        var bossPulseDrift = GameSession.RestoreCoOpState(host.Content, bossPulseState, 2);
        Check.True(baseline != SessionChecksum.Compute(bossPulseDrift, tick),
            "checksum detects pending boss-phase feedback drift");

        var projectileVisualState = host.CaptureCoOpState(tick, 0, false);
        projectileVisualState.Projectiles[0].PackedColor = Color.Coral.PackedValue;
        var projectileVisualDrift = GameSession.RestoreCoOpState(host.Content, projectileVisualState, 2);
        Check.True(baseline != SessionChecksum.Compute(projectileVisualDrift, tick),
            "checksum detects projectile visual identity drift");

        var projectileRadiusState = host.CaptureCoOpState(tick, 0, false);
        projectileRadiusState.Projectiles[0].Radius += 1;
        var projectileRadiusDrift = GameSession.RestoreCoOpState(host.Content, projectileRadiusState, 2);
        Check.True(baseline != SessionChecksum.Compute(projectileRadiusDrift, tick),
            "checksum detects projectile radius drift");
    }

    private static void CoOpReconnectCombatSoak()
    {
        var host = SessionWithWaves(3);
        host.ConfigureCoOp(1);
        host.Economy.AddCredits(1_000);
        var hostRunner = new DeterministicSessionRunner(host);
        var commands = new[]
        {
            (Tick: 0L, Command: new GameCommand { Sequence = 1, ClientRequestId = 1, PlayerId = 1, Type = GameCommandType.PlaceTower, TowerDefinitionId = "tower", X = 50, Y = 200 }),
            (Tick: 1L, Command: new GameCommand { Sequence = 2, ClientRequestId = 2, PlayerId = 2, Type = GameCommandType.PlaceTower, TowerDefinitionId = "tower", X = 50, Y = 90 }),
            (Tick: 2L, Command: new GameCommand { Sequence = 3, ClientRequestId = 3, PlayerId = 2, Type = GameCommandType.UpgradeTower, EntityId = 1 }),
            (Tick: 3L, Command: new GameCommand { Sequence = 4, ClientRequestId = 4, PlayerId = 1, Type = GameCommandType.StartWave }),
            (Tick: 12L, Command: new GameCommand { Sequence = 5, ClientRequestId = 5, PlayerId = 2, Type = GameCommandType.SetTargetMode, EntityId = 1, TargetMode = TargetMode.Strongest }),
            (Tick: 14L, Command: new GameCommand { Sequence = 6, ClientRequestId = 6, PlayerId = 1, Type = GameCommandType.ToggleAutoProtocol, EntityId = 2 }),
            (Tick: 90L, Command: new GameCommand { Sequence = 7, ClientRequestId = 7, PlayerId = 2, Type = GameCommandType.SetSpeed, Speed = 2f })
        };
        foreach (var scheduled in commands)
            Check.True(hostRunner.Schedule(scheduled.Tick, scheduled.Command), "host schedules reconnect soak command");

        hostRunner.RunTicks(35);
        Check.True(host.Waves.IsActive && host.Enemies.Count > 0, "reconnect soak snapshots active combat");
        var snapshot = host.CaptureCoOpState(hostRunner.Tick, 0, false);
        snapshot.PendingCommands = hostRunner.CapturePendingCommands();
        var transferred = JsonSerializer.Deserialize<CoOpStateSnapshot>(JsonSerializer.Serialize(snapshot))!;
        var client = GameSession.RestoreCoOpState(host.Content, transferred, 2);
        var clientRunner = new DeterministicSessionRunner(client, transferred.Tick);
        clientRunner.RestorePendingCommands(transferred.PendingCommands);

        Check.Equal(SessionChecksum.Compute(host, hostRunner.Tick), SessionChecksum.Compute(client, clientRunner.Tick),
            "reconnect soak starts from identical authoritative state");
        hostRunner.RunTicks(500);
        clientRunner.RunTicks(500);
        Check.Equal(SessionChecksum.Compute(host, hostRunner.Tick), SessionChecksum.Compute(client, clientRunner.Tick),
            "reconnected peers remain identical through combat, kills, cooldowns, and a future command");
        Check.Equal(host.Economy.TotalKills, client.Economy.TotalKills, "reconnect soak preserves shared kills");
        Check.Equal(host.Statistics.Towers.Sum(value => value.Damage), client.Statistics.Towers.Sum(value => value.Damage),
            "reconnect soak preserves final tower telemetry");
    }

    private static void CoOpLoopbackTransport()
    {
        CoOpLoopbackTransportAsync().GetAwaiter().GetResult();
    }

    private static void CoOpCursorPresence()
    {
        var tracker = new CoOpCursorTracker();
        Check.True(tracker.TryCaptureLocal(new Vector2(300, 220), true, 0, out var first),
            "first local battlefield cursor sample sends immediately");
        Check.Equal(new Vector2(300, 220), first, "local cursor sample preserves logical coordinates");
        Check.True(!tracker.TryCaptureLocal(new Vector2(302, 222), true, 0, out _),
            "cursor traffic is rate limited between samples");
        tracker.Advance(CoOpCursorTracker.SendIntervalSeconds);
        Check.True(tracker.TryCaptureLocal(new Vector2(302, 222), true, 0, out _),
            "cursor sampling resumes at its bounded presence cadence");
        tracker.Advance(CoOpCursorTracker.SendIntervalSeconds);
        Check.True(!tracker.TryCaptureLocal(new Vector2(302, 222), true, 0, out _),
            "stationary cursor waits for its slower heartbeat");
        tracker.Advance(CoOpCursorTracker.SendIntervalSeconds);
        Check.True(tracker.TryCaptureLocal(new Vector2(302, 222), true, 42, out _),
            "tower selection changes send without waiting for the idle heartbeat");
        Check.True(tracker.TryCaptureLocal(new Vector2(302, 222), true, 0, "needle_turret", out _),
            "starting tower placement sends its ghost without waiting for the cursor cadence");
        var snappedPreview = new Vector2(340, 250);
        Check.True(tracker.TryCaptureLocal(new Vector2(302, 222), true, 0, "needle_turret", true,
                snappedPreview, out var snappedPresence),
            "acquiring a legal snapped preview sends without waiting for the cursor cadence");
        Check.Equal(new Vector2(302, 222), snappedPresence.Position,
            "co-op presence keeps the raw pointer coordinate");
        Check.Equal(snappedPreview, snappedPresence.PlacementPreviewPosition,
            "co-op presence separately carries the legal tower coordinate");
        Check.Equal(TacticalPlacementKind.None, snappedPresence.TacticalPlacement,
            "tower placement presence remains distinct from tactical placement");
        Check.True(tracker.TryCaptureLocal(new Vector2(302, 222), true, 0, "frost_spire", out _),
            "switching placement towers updates the remote ghost immediately");
        var platePreview = new Vector2(360, 250);
        Check.True(tracker.TryCaptureLocal(new Vector2(302, 222), true, 0, "",
                TacticalPlacementKind.PulsePlate, true, platePreview, out var platePresence),
            "starting pulse-plate placement sends its snapped ghost immediately");
        Check.Equal(TacticalPlacementKind.PulsePlate, platePresence.TacticalPlacement,
            "pulse-plate context survives local presence capture");
        Check.Equal(platePreview, platePresence.PlacementPreviewPosition,
            "pulse-plate presence carries the snapped road coordinate");
        Check.True(tracker.TryCaptureLocal(new Vector2(302, 222), true, 0, "", out _),
            "canceling tower or tactical placement clears the remote ghost immediately");
        tracker.Advance(CoOpCursorTracker.IdleHeartbeatSeconds);
        Check.True(tracker.TryCaptureLocal(new Vector2(302, 222), true, 0, "", out _),
            "stationary cursor heartbeat keeps remote presence alive");
        Check.True(!tracker.TryCaptureLocal(new Vector2(GameConstants.MapWidth + 10, 220), true, 0, out _),
            "sidebar positions are excluded from battlefield presence traffic");

        var remotePreview = new Vector2(430, 330);
        Check.True(tracker.Receive(new Vector2(400, 300), 2, 0, "needle_turret", true, remotePreview),
            "valid remote cursor and snapped placement are accepted");
        Check.Equal(new Vector2(400, 300), tracker.RemotePosition!.Value, "remote cursor position is exposed for drawing");
        Check.Equal(2, tracker.RemotePlayerId, "remote cursor retains player identity");
        Check.Equal("needle_turret", tracker.RemotePlacementTowerId, "remote cursor retains placement ghost context");
        Check.True(tracker.RemoteHasPlacementPreview, "remote placement reports that its ghost is legal");
        Check.Equal(remotePreview, tracker.RemotePlacementPreviewPosition,
            "remote placement ghost remains separate from the pointer");
        Check.True(tracker.Receive(new Vector2(400, 300), 2, 0, "", TacticalPlacementKind.PulsePlate,
                true, platePreview),
            "valid remote pulse-plate cursor and snapped placement are accepted");
        Check.Equal(TacticalPlacementKind.PulsePlate, tracker.RemoteTacticalPlacement,
            "remote pulse-plate context is exposed for drawing");
        Check.Equal(platePreview, tracker.RemotePlacementPreviewPosition,
            "remote pulse-plate ghost retains its snapped road position");
        Check.True(tracker.Receive(new Vector2(400, 300), 2, 17), "selected deployed tower replaces placement context");
        Check.Equal(17, tracker.RemoteEntityId, "remote cursor retains selected tower context");
        Check.Equal("", tracker.RemotePlacementTowerId, "selected deployed tower clears the placement ghost");
        Check.True(!tracker.Receive(new Vector2(float.NaN, 300), 2), "nonfinite remote cursor is ignored");
        tracker.Advance(CoOpCursorTracker.RemoteTimeoutSeconds + 0.01f);
        Check.True(tracker.RemotePosition is null && tracker.RemotePlayerId == 0 && tracker.RemoteEntityId == 0 &&
                   tracker.RemotePlacementTowerId.Length == 0 &&
                   tracker.RemoteTacticalPlacement == TacticalPlacementKind.None &&
                   !tracker.RemoteHasPlacementPreview,
            "stale remote presence disappears instead of freezing on the battlefield");
    }

    private static async Task CoOpLoopbackTransportAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var host = new LanCoOpHost(0, "TEST42");
        host.Start();
        var acceptTask = host.AcceptPlayerAsync(timeout.Token);
        var client = await LanCoOpClient.ConnectAsync("localhost", host.Port, "test42", timeout.Token);
        await using var server = await acceptTask;
        var request = new GameCommand { ClientRequestId = 7, PlayerId = 2, Type = GameCommandType.SetSpeed, Speed = 2f };
        await client.SendAsync(new CoOpEnvelope { Type = CoOpMessageType.CommandRequest, PlayerId = 2, Command = request }, timeout.Token);
        var received = await server.ReceiveAsync(timeout.Token);
        Check.Equal(CoOpMessageType.CommandRequest, received!.Type, "server receives command envelope");
        Check.Equal(7L, received.Command!.ClientRequestId, "command request id survives transport");
        await server.SendAsync(new CoOpEnvelope { Type = CoOpMessageType.CommandReceipt, PlayerId = 2, Receipt = new CommandReceipt(request with { Sequence = 3 }, true, "Accepted", false) }, timeout.Token);
        var receipt = await client.ReceiveAsync(timeout.Token);
        Check.True(receipt!.Receipt!.Value.Accepted, "client receives accepted receipt");
        Check.Equal(3L, receipt.Receipt.Value.Command.Sequence, "authoritative sequence survives transport");
        await client.SendAsync(new CoOpEnvelope
        {
            Type = CoOpMessageType.Cursor,
            PlayerId = 2,
            X = 321,
            Y = 222,
            TowerDefinitionId = "needle_turret",
            HasPlacementPreview = true,
            PlacementX = 345,
            PlacementY = 250
        }, timeout.Token);
        var cursor = await server.ReceiveAsync(timeout.Token);
        Check.Equal(CoOpMessageType.Cursor, cursor!.Type, "remote cursor update survives transport");
        Check.Nearly(321, cursor.X, "remote cursor x survives transport");
        Check.Nearly(222, cursor.Y, "remote cursor y survives transport");
        Check.Equal(0, cursor.EntityId, "placement presence stays distinct from deployed-tower selection");
        Check.Equal("needle_turret", cursor.TowerDefinitionId, "remote placement ghost survives presence transport");
        Check.True(cursor.HasPlacementPreview, "remote legal-preview flag survives presence transport");
        Check.Nearly(345, cursor.PlacementX, "remote snapped placement x survives transport");
        Check.Nearly(250, cursor.PlacementY, "remote snapped placement y survives transport");
        await client.SendAsync(new CoOpEnvelope
        {
            Type = CoOpMessageType.Cursor,
            PlayerId = 2,
            X = 350,
            Y = 240,
            TacticalPlacement = TacticalPlacementKind.PulsePlate,
            HasPlacementPreview = true,
            PlacementX = 360,
            PlacementY = 250
        }, timeout.Token);
        var plateCursor = await server.ReceiveAsync(timeout.Token);
        Check.Equal(TacticalPlacementKind.PulsePlate, plateCursor!.TacticalPlacement,
            "remote pulse-plate identity survives transport");
        Check.True(plateCursor.HasPlacementPreview, "remote pulse-plate legal-preview flag survives transport");
        Check.Nearly(360, plateCursor.PlacementX, "remote pulse-plate snapped x survives transport");
        Check.Nearly(250, plateCursor.PlacementY, "remote pulse-plate snapped y survives transport");
        var pause = new GameCommand
        {
            ClientRequestId = 8,
            PlayerId = 2,
            Type = GameCommandType.SetPaused,
            Paused = true
        };
        await client.SendAsync(new CoOpEnvelope { Type = CoOpMessageType.CommandRequest, PlayerId = 2, Command = pause }, timeout.Token);
        var receivedPause = await server.ReceiveAsync(timeout.Token);
        Check.True(receivedPause?.Command is { Type: GameCommandType.SetPaused, Paused: true },
            "shared pause intent survives the real loopback transport");
        await client.SendAsync(new CoOpEnvelope { Type = CoOpMessageType.RestartRequest, PlayerId = 2 }, timeout.Token);
        var restart = await server.ReceiveAsync(timeout.Token);
        Check.Equal(CoOpMessageType.RestartRequest, restart!.Type, "client restart request survives transport");
        Check.Equal(2, restart.PlayerId, "restart request preserves requesting player");
        var disconnect = server.ReceiveAsync(timeout.Token);
        await client.DisposeAsync();
        Check.True(await disconnect is null, "server observes graceful client disconnect");
    }

    private static void CoOpReconnectTransport()
    {
        CoOpReconnectTransportAsync().GetAwaiter().GetResult();
    }

    private static void CoOpHeartbeat()
    {
        var heartbeat = new CoOpHeartbeatMonitor();
        Check.True(!heartbeat.Advance(CoOpHeartbeatMonitor.TimeoutSeconds - 1),
            "ordinary silence remains inside the reconnect tolerance");
        heartbeat.MarkInboundActivity();
        Check.Nearly(0, heartbeat.SilenceSeconds, "any valid inbound envelope refreshes liveness");
        for (var second = 0; second < (int)CoOpHeartbeatMonitor.TimeoutSeconds - 1; second++)
            Check.True(!heartbeat.Advance(1), "heartbeat remains live before its full timeout");
        Check.True(heartbeat.Advance(1), "sustained inbound silence reaches the reconnect threshold");
        heartbeat.Reset();
        Check.True(!heartbeat.Advance(float.PositiveInfinity), "nonfinite frame time cannot force a timeout");
        Check.True(!heartbeat.Advance(CoOpHeartbeatMonitor.TimeoutSeconds * 2),
            "one resumed-frame sample is clamped instead of disconnecting a live peer");
        Check.Equal("WAITING FOR P2", UIManager.CoOpLinkStatusLabel(false, false, 0), "co-op link label reports absent peer");
        Check.Equal("P1 + P2 | RESYNC", UIManager.CoOpLinkStatusLabel(true, true, 0), "co-op link label prioritizes repair state");
        Check.Equal("P1 + P2 | LIVE", UIManager.CoOpLinkStatusLabel(true, false, 0.8f), "fresh traffic reports a live link");
        Check.Equal("LINK DELAY | 3s", UIManager.CoOpLinkStatusLabel(true, false, 2.1f), "delayed traffic reports age without claiming RTT");
        Check.Equal("LINK STALLED | 8s", UIManager.CoOpLinkStatusLabel(true, false, 7.2f), "stalled traffic warns before reconnect timeout");
        Check.Equal("WAITING P2", UIManager.CoOpSidebarLinkStatusLabel(false, false, 0), "compact sidebar reports absent peer");
        Check.Equal("RESYNC", UIManager.CoOpSidebarLinkStatusLabel(true, true, 0), "compact sidebar prioritizes repair state");
        Check.Equal("P1+P2 LIVE", UIManager.CoOpSidebarLinkStatusLabel(true, false, 0.8f), "compact sidebar reports a live link");
        Check.Equal("DELAY 3s", UIManager.CoOpSidebarLinkStatusLabel(true, false, 2.1f), "compact sidebar reports link delay");
        Check.Equal("STALLED 8s", UIManager.CoOpSidebarLinkStatusLabel(true, false, 7.2f), "compact sidebar reports a stalled link");
    }

    private static void CoOpFramingBounds()
    {
        CoOpFramingBoundsAsync().GetAwaiter().GetResult();
    }

    private static async Task CoOpFramingBoundsAsync()
    {
        Check.True(LanCoOpConnection.MaximumQueuedSends > 0 && LanCoOpConnection.MaximumQueuedSends <= 64,
            "connection-level outbound queue retains a small explicit bound");
        Check.Equal(10, LanCoOpHost.HandshakeTimeoutSeconds,
            "friend handshake has a bounded but practical recovery window");
        var largePayload = System.Text.Encoding.UTF8.GetBytes(new string('A',
            LanCoOpConnection.MaximumMessageBytes + 1024));
        var compressedFrame = CoOpFrameCodec.EncodeFrame(largePayload);
        Check.True(System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(compressedFrame) < 0,
            "large repetitive snapshots use compressed frame signaling");
        Check.True(CoOpFrameCodec.DecodeFrame(compressedFrame).SequenceEqual(largePayload),
            "compressed frame payload round trips exactly");
        Check.Throws<InvalidDataException>(() => CoOpFrameCodec.DecodePayload(-4, [1, 2, 3, 4]),
            "malformed compressed frames are rejected before JSON parsing");
        Check.Throws<InvalidDataException>(() => CoOpFrameCodec.EncodeFrame(
                new byte[LanCoOpConnection.MaximumDecodedMessageBytes + 1]),
            "decoded snapshot ceiling prevents compression bombs from being authored");
        Check.True(!CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope { Type = (CoOpMessageType)999 }),
            "undefined message kinds are rejected before dispatch");
        Check.True(!CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope
        {
            Type = CoOpMessageType.Cursor,
            PlayerId = 2,
            X = float.NaN,
            Y = 200
        }), "nonfinite presence coordinates are rejected before dispatch");
        Check.True(!CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope
        {
            Type = CoOpMessageType.Cursor,
            PlayerId = 2,
            X = 200,
            Y = 200,
            TowerDefinitionId = new string('X', 129)
        }), "oversized placement presence identifiers are rejected before dispatch");
        Check.True(!CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope
        {
            Type = CoOpMessageType.Cursor,
            PlayerId = 2,
            X = 200,
            Y = 200,
            HasPlacementPreview = true,
            PlacementX = 240,
            PlacementY = 240
        }), "snapped placement coordinates require a tower or tactical placement identity");
        Check.True(CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope
        {
            Type = CoOpMessageType.Cursor,
            PlayerId = 2,
            X = 200,
            Y = 200,
            TacticalPlacement = TacticalPlacementKind.PulsePlate,
            HasPlacementPreview = true,
            PlacementX = 240,
            PlacementY = 240
        }), "pulse-plate presence accepts a finite snapped tactical preview");
        Check.True(!CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope
        {
            Type = CoOpMessageType.Cursor,
            PlayerId = 2,
            X = 200,
            Y = 200,
            TowerDefinitionId = "needle_turret",
            TacticalPlacement = TacticalPlacementKind.PulsePlate
        }), "presence cannot claim tower and tactical placement simultaneously");
        Check.True(!CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope
        {
            Type = CoOpMessageType.ResyncRequest,
            PlayerId = 2,
            Message = new string('X', CoOpEnvelopeValidator.MaximumMessageLength + 1)
        }), "oversized semantic fields are rejected inside bounded frames");
        Check.True(!CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope
        {
            Type = CoOpMessageType.CommandRequest,
            PlayerId = 2,
            Command = new GameCommand
            {
                ClientRequestId = 1,
                PlayerId = 2,
                Type = GameCommandType.StartWave
            }
        }), "player 2 cannot bypass the both-ready coordinator with a raw start command");
        Check.True(!CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope
        {
            Type = CoOpMessageType.WaveReady,
            PlayerId = 2,
            Ready = false
        }), "player 2 readiness intent must be explicit");
        Check.True(CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope
        {
            Type = CoOpMessageType.WaveReady,
            PlayerId = 1,
            ReadyMask = 0b01,
            Ready = false
        }), "host may broadcast a partial ready mask");
        Check.True(!CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope
        {
            Type = CoOpMessageType.WaveReady,
            PlayerId = 1,
            ReadyMask = 0b01,
            Ready = true
        }), "host ready flag cannot contradict the authoritative mask");
        Check.True(!CoOpEnvelopeValidator.IsStructurallyValid(new CoOpEnvelope
        {
            Type = CoOpMessageType.CommandRequest,
            PlayerId = 2,
            Command = new GameCommand { PlayerId = 1, ClientRequestId = 1, Type = GameCommandType.StartWave }
        }), "command envelopes cannot spoof the command's player identity");
        Check.True(CoOpEnvelopeValidator.IsExpectedInbound(new CoOpEnvelope
        {
            Type = CoOpMessageType.TickSync,
            PlayerId = 2
        }, true), "host accepts checksum replies only from player two");
        Check.True(!CoOpEnvelopeValidator.IsExpectedInbound(new CoOpEnvelope
        {
            Type = CoOpMessageType.TickSync,
            PlayerId = 1
        }, true), "host rejects echoed host checksum traffic");
        Check.True(CoOpEnvelopeValidator.IsExpectedInbound(new CoOpEnvelope
        {
            Type = CoOpMessageType.AuthoritativeCommand,
            PlayerId = 2
        }, false), "client accepts player-two commands after host sequencing");
        Check.True(!CoOpEnvelopeValidator.IsExpectedInbound(new CoOpEnvelope
        {
            Type = CoOpMessageType.StateSnapshot,
            PlayerId = 1
        }, true), "host never consumes its own authoritative snapshot");

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var host = new LanCoOpHost(0, "BOUNDS");
        host.Start();
        var acceptTask = host.AcceptPlayerAsync(timeout.Token);
        using var rawClient = new System.Net.Sockets.TcpClient();
        await rawClient.ConnectAsync("localhost", host.Port, timeout.Token);
        var oversizedHeader = new byte[sizeof(int)];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(oversizedHeader,
            LanCoOpConnection.MaximumMessageBytes + 1);
        await rawClient.GetStream().WriteAsync(oversizedHeader, timeout.Token);
        var rejected = false;
        try { await acceptTask; }
        catch (InvalidDataException exception)
        {
            rejected = exception.Message.Contains("protocol limit", StringComparison.OrdinalIgnoreCase);
        }
        Check.True(rejected, "oversized frame is rejected before allocating its declared payload");

        var validAccept = host.AcceptPlayerAsync(timeout.Token);
        await using var validClient = await LanCoOpClient.ConnectAsync("localhost", host.Port, "BOUNDS", timeout.Token);
        await using var validServer = await validAccept;
        await validClient.SendAsync(new CoOpEnvelope { Type = (CoOpMessageType)999 }, timeout.Token);
        rejected = false;
        try { await validServer.ReceiveAsync(timeout.Token); }
        catch (InvalidDataException exception)
        {
            rejected = exception.Message.Contains("structurally invalid", StringComparison.OrdinalIgnoreCase);
        }
        Check.True(rejected, "transport rejects a malformed envelope after consuming its bounded frame");

        await validClient.DisposeAsync();
        Check.True(await validServer.ReceiveAsync(timeout.Token) is null,
            "server observes the peer close before the send-failure regression");
        var closedPeerSend = validServer.SendAsync(new CoOpEnvelope
        {
            Type = CoOpMessageType.Disconnect,
            PlayerId = 1,
            Message = new string('X', CoOpEnvelopeValidator.MaximumMessageLength)
        }, timeout.Token);
        var closedPeerCompletion = await Task.WhenAny(closedPeerSend, Task.Delay(TimeSpan.FromSeconds(1)));
        Check.True(ReferenceEquals(closedPeerCompletion, closedPeerSend),
            "an in-flight send completes or faults promptly after peer-side close");
        try { await closedPeerSend; } catch (Exception exception) when (exception is IOException or OperationCanceledException) { }
    }

    private static async Task CoOpReconnectTransportAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var host = new LanCoOpHost(0, "RETURN");
        host.Start();

        var firstAccept = host.AcceptPlayerAsync(timeout.Token);
        await using (var firstClient = await LanCoOpClient.ConnectAsync("localhost", host.Port, "return", timeout.Token))
        await using (var firstServer = await firstAccept)
        {
            await firstClient.SendAsync(new CoOpEnvelope { Type = CoOpMessageType.Disconnect, PlayerId = 2 }, timeout.Token);
            Check.Equal(CoOpMessageType.Disconnect, (await firstServer.ReceiveAsync(timeout.Token))!.Type, "first connection is active");
        }

        var secondAccept = host.AcceptPlayerAsync(timeout.Token);
        await using var secondClient = await LanCoOpClient.ConnectAsync("localhost", host.Port, "return", timeout.Token);
        await using var secondServer = await secondAccept;
        var authoritative = SessionWithWave();
        for (var index = 0; index < 1500; index++)
        {
            authoritative.Projectiles.Add(new ProjectileInstance(
                new Vector2(100 + index % 400, 120 + index % 300),
                new Vector2(700, 500),
                null,
                240,
                ProjectileKind.ImpactPoint,
                0,
                new DamagePayload { Damage = 12 },
                Color.Cyan,
                5));
        }
        var snapshot = authoritative.CaptureCoOpState(7, 0b01, false);
        await secondServer.SendAsync(new CoOpEnvelope { Type = CoOpMessageType.StateSnapshot, PlayerId = 1, Tick = 7, State = snapshot }, timeout.Token);
        var received = await secondClient.ReceiveAsync(timeout.Token);
        Check.Equal(CoOpMessageType.StateSnapshot, received!.Type, "same listener accepts returning player");
        Check.Equal(7L, received.State!.Tick, "authoritative reconnect state survives transport");
        Check.Equal(1500, received.State.Projectiles.Count, "dense compressed projectile state survives reconnect transport");
        var restored = GameSession.RestoreCoOpState(authoritative.Content, received.State, 2);
        Check.Equal(SessionChecksum.Compute(authoritative, 7), SessionChecksum.Compute(restored, 7),
            "dense authoritative state remains identical after framing, compression, transport, validation, and reconstruction");
    }

    private static void CoOpWaveReady()
    {
        var ready = new CoOpWaveReadyCoordinator();
        Check.True(ready.RegisterReady(2, true, true), "player two can ready");
        Check.True(ready.IsReady(2), "player two ready is visible");
        Check.True(!ready.StartQueued, "one player cannot start co-op wave");
        Check.True(!ready.RegisterReady(2, true, true), "duplicate ready is ignored");
        Check.True(ready.RegisterReady(1, true, true), "player one can ready");
        Check.True(ready.StartQueued, "both players queue the wave");
        Check.True(ready.EarlyBonusQueued, "second ready locks an available early bonus");
        Check.Equal("WAIT P2 | EARLY +20 | 8s",
            UIManager.CoOpWaveButtonLabel(1, 1, 0b01, false, false, 7.1f),
            "ready player retains the visible early timer");
        Check.Equal("JOIN P1 | EARLY +20 | 8s",
            UIManager.CoOpWaveButtonLabel(2, 1, 0b01, false, false, 7.1f),
            "joining player sees the same early timer");
        Check.Equal("P1 READY | P2 WAIT",
            UIManager.CoOpReadyStatusLabel(0b01),
            "sidebar identifies readiness for each player");
        Check.Equal("STARTING | +20 LOCKED",
            UIManager.CoOpWaveButtonLabel(1, 1, 0b11, true, true, 0),
            "queued start communicates the locked reward");
        ready.Reset();
        Check.Equal(0, ready.ReadyMask, "ready state resets for next wave");
        Check.True(!ready.EarlyBonusQueued, "early reward state resets for next wave");
        Check.True(!ready.RegisterReady(1, false, true), "ready is rejected outside preparation");

        Check.True(ready.RegisterReady(1, true, true), "first player can ready during early window");
        Check.True(ready.RegisterReady(2, true, false), "second player can ready after early window");
        Check.True(!ready.EarlyBonusQueued, "first ready alone cannot preserve an expired bonus");
    }

    private static void CoOpInvalidCode()
    {
        CoOpInvalidCodeAsync().GetAwaiter().GetResult();
    }

    private static async Task CoOpInvalidCodeAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var host = new LanCoOpHost(0, "RIGHT1");
        host.Start();
        var acceptTask = host.AcceptPlayerAsync(timeout.Token);
        var clientRejected = false;
        try
        {
            await using var ignored = await LanCoOpClient.ConnectAsync(host.Port, "WRONG2", timeout.Token);
        }
        catch (InvalidDataException)
        {
            clientRejected = true;
        }
        var hostRejected = false;
        try
        {
            await acceptTask;
        }
        catch (InvalidDataException)
        {
            hostRejected = true;
        }
        Check.True(clientRejected, "client rejects invalid join code");
        Check.True(hostRejected, "host rejects invalid join code");
    }

    private static void CoOpIncompatibleBuild()
    {
        CoOpIncompatibleBuildAsync().GetAwaiter().GetResult();
    }

    private static async Task CoOpIncompatibleBuildAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var host = new LanCoOpHost(0, "MATCH1", "HOST-BUILD");
        host.Start();
        var acceptTask = host.AcceptPlayerAsync(timeout.Token);
        var clientRejected = false;
        try
        {
            await using var ignored = await LanCoOpClient.ConnectAsync("localhost", host.Port, "MATCH1", timeout.Token, "CLIENT-BUILD");
        }
        catch (InvalidDataException exception)
        {
            clientRejected = exception.Message.Contains("do not match", StringComparison.OrdinalIgnoreCase);
        }
        try { await acceptTask; } catch (InvalidDataException) { }
        Check.True(clientRejected, "client gets a clear incompatible-build rejection");
    }

    private static void OnlineEndpointParsing()
    {
        var defaultPort = OnlineHostEndpoint.Parse("203.0.113.10", 28741);
        Check.Equal("203.0.113.10", defaultPort.Host, "public IPv4 host parsed");
        Check.Equal(28741, defaultPort.Port, "default online port parsed");
        var named = OnlineHostEndpoint.Parse("friend.example:30123", 28741);
        Check.Equal("friend.example", named.Host, "DNS host parsed");
        Check.Equal(30123, named.Port, "explicit online port parsed");
        var ipv6 = OnlineHostEndpoint.Parse("[2001:db8::1]:28742", 28741);
        Check.Equal("2001:db8::1", ipv6.Host, "IPv6 host parsed");
        Check.Equal(28742, ipv6.Port, "IPv6 port parsed");

        var hostUi = new UIManager(null!);
        Check.Equal(UiAction.OpenCoOpSetup, hostUi.HandleCoOpMenu(WorldInput(Vector2.Zero) with { EnterPressed = true }),
            "online menu defaults keyboard focus to host configuration");
        var backUi = new UIManager(null!);
        backUi.HandleCoOpMenu(WorldInput(Vector2.Zero) with { NavigateDownPressed = true });
        Check.Equal(UiAction.MainMenu, backUi.HandleCoOpMenu(WorldInput(Vector2.Zero) with { EnterPressed = true }),
            "online menu arrows skip an unavailable Join action and reach Back");

        var ui = new UIManager(null!);
        ui.HandleCoOpMenu(WorldInput(Vector2.Zero) with { TextEntered = "friend.example" });
        ui.HandleCoOpMenu(WorldInput(Vector2.Zero) with { TabPressed = true });
        ui.HandleCoOpMenu(WorldInput(Vector2.Zero) with { TextEntered = "AB12CD" });
        Check.Equal("friend.example", ui.JoinHostInput, "keyboard host entry remains in the address field");
        Check.Equal("AB12CD", ui.JoinCodeInput, "Tab switches keyboard entry to the join-code field");
        Check.Equal(UiAction.JoinCoOp, ui.HandleCoOpMenu(WorldInput(Vector2.Zero) with { EnterPressed = true }),
            "Enter joins after both keyboard fields are complete");
        ui.SetCoOpLobbyStatus("HOSTING ONLINE CO-OP", "Share this code with your friend.", "Q7M2XP");
        Check.Equal(UiAction.None, ui.HandleCoOpLobby(WorldInput(Vector2.Zero) with { CopyPressed = true }),
            "copying the host join code keeps the lobby open");
        Check.True(ui.CoOpLobbyCopyStatus is "COPIED" or "CLIPBOARD UNAVAILABLE",
            "host lobby reports the join-code copy result");
        Check.Equal(UiAction.None, ui.HandleCoOpReconnect(WorldInput(Vector2.Zero) with { CopyPressed = true }),
            "copying the host rejoin code keeps the preserved session open");
        Check.True(ui.CoOpLobbyCopyStatus is "COPIED" or "CLIPBOARD UNAVAILABLE",
            "reconnect overlay reports the rejoin-code copy result");
        Check.Equal(UiAction.MainMenu, ui.HandleCoOpReconnect(WorldInput(Vector2.Zero) with { EscapePressed = true }),
            "reconnect Escape remains the explicit leave-session action");
    }

    private static void BuildFingerprintContentCoverage()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"MaximalBastionFingerprint-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(Path.Combine(directory, "Maps"));
            File.WriteAllText(Path.Combine(directory, "Towers.json"), "{\"version\":1}");
            File.WriteAllText(Path.Combine(directory, "Maps", "Arena.json"), "{\"id\":\"arena\"}");
            var baseline = BuildFingerprint.Compute(directory);
            Check.Equal(64, baseline.Length, "build fingerprint uses a full SHA-256 digest");
            Check.Equal(baseline, BuildFingerprint.Compute(directory), "build fingerprint is repeatable");

            File.WriteAllText(Path.Combine(directory, "notes.txt"), "non-authoritative");
            Check.Equal(baseline, BuildFingerprint.Compute(directory), "non-JSON files do not affect gameplay compatibility");
            File.WriteAllText(Path.Combine(directory, "Maps", "Arena.json"), "{\"id\":\"changed\"}");
            Check.True(!baseline.Equals(BuildFingerprint.Compute(directory), StringComparison.Ordinal),
                "nested campaign content changes the compatibility fingerprint");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static void ContentIdentityValidation()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var directory = Path.Combine(Path.GetTempPath(), $"MaximalBastionContent-{Guid.NewGuid():N}");
        try
        {
            CopyDirectory(source, directory);
            File.Copy(Path.Combine(directory, "Maps", "FoundryLoop.json"), Path.Combine(directory, "Maps", "DuplicateMap.json"));
            Check.Throws<InvalidDataException>(() => new ContentLoader(directory).Load(), "duplicate map IDs are rejected");
            File.Delete(Path.Combine(directory, "Maps", "DuplicateMap.json"));

            var foundryMapPath = Path.Combine(directory, "Maps", "FoundryLoop.json");
            var foundryMap = File.ReadAllText(foundryMapPath).Replace("\"foundry_waves\"", "\"prism_waves\"", StringComparison.Ordinal);
            File.WriteAllText(foundryMapPath, foundryMap);
            Check.Throws<InvalidDataException>(() => new ContentLoader(directory).Load(), "maps cannot bind another arena's campaign");

            File.WriteAllText(foundryMapPath, File.ReadAllText(Path.Combine(source, "Maps", "FoundryLoop.json"))
                .Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal));
            Check.Throws<InvalidDataException>(() => new ContentLoader(directory).Load(), "unknown map schemas fail clearly");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    private static void StrategyArtifactRoundTrip()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var plan = new StrategyPlan
        {
            ArtifactId = "foundry-balance-validation",
            MapId = "foundry_loop",
            DifficultyId = DifficultyCatalog.LegacyId,
            ChallengeId = ChallengeCatalog.DefaultId,
            BaseSeed = 31017,
            DefaultStrategy = AutoPlayerStrategy.Adaptive,
            Waves =
            [
                new WavePlan
                {
                    Wave = 1,
                    DecisionSeed = 31018,
                    PolicyId = "checkpoint-search-v1",
                    EconomyProfileId = "mature-first",
                    PlacementProfileId = "node-coverage",
                    TargetingProfileId = "split-signal",
                    TacticalProfileId = "plate-window",
                    Parameters = new SortedDictionary<string, double>(StringComparer.Ordinal)
                    {
                        ["placement.nodeWeight"] = 1.25,
                        ["reserve.credits"] = 40
                    }
                }
            ]
        };
        var directory = Path.Combine(Path.GetTempPath(), "MaximalBastion.Tests", Guid.NewGuid().ToString("N"));
        var planPath = Path.Combine(directory, "strategy.json");
        var checkpointPath = Path.Combine(directory, "checkpoint.json");
        try
        {
            StrategyArtifactStore.SavePlan(planPath, plan);
            var firstPayload = File.ReadAllBytes(planPath);
            var restoredPlan = StrategyArtifactStore.LoadPlan(planPath);
            Check.Equal(plan.ArtifactId, restoredPlan.ArtifactId, "strategy artifact identity");
            Check.Equal(plan.Waves.Single().StableKey, restoredPlan.Waves.Single().StableKey,
                "strategy artifact preserves deterministic wave decisions");
            StrategyArtifactStore.SavePlan(planPath, restoredPlan);
            Check.True(firstPayload.SequenceEqual(File.ReadAllBytes(planPath)),
                "strategy serialization is byte-stable across a round trip");

            var session = new GameSession(content, plan.MapId, plan.DifficultyId, plan.ChallengeId);
            var checkpoint = session.CaptureSaveGame();
            var fingerprint = StrategyArtifactStore.Fingerprint(checkpoint);
            checkpoint.SavedAtUtc = checkpoint.SavedAtUtc.AddYears(1);
            checkpoint.RunId = Guid.NewGuid().ToString("N");
            Check.Equal(fingerprint, StrategyArtifactStore.Fingerprint(checkpoint),
                "checkpoint identity ignores run metadata that does not affect decisions");
            var checkpointArtifact = StrategyCheckpointArtifact.Create(plan.ArtifactId, checkpoint);
            StrategyArtifactStore.SaveCheckpoint(checkpointPath, checkpointArtifact, content);
            var restoredCheckpoint = StrategyArtifactStore.LoadCheckpoint(checkpointPath, content);
            Check.Equal(checkpointArtifact.CheckpointFingerprint, restoredCheckpoint.CheckpointFingerprint,
                "checkpoint artifact verifies its deterministic fingerprint");
            Check.Equal(0, restoredCheckpoint.Checkpoint.Waves.CurrentWaveNumber,
                "checkpoint artifact preserves campaign position");

            Check.Throws<InvalidDataException>(() => StrategyArtifactStore.SaveCheckpoint(checkpointPath,
                checkpointArtifact with { CheckpointFingerprint = new string('0', 64) }, content),
                "checkpoint artifacts reject a mismatched fingerprint");
            Check.Throws<InvalidDataException>(() => (plan with { SchemaVersion = 99 }).Validate(),
                "strategy artifacts reject an unknown schema");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static void SingleWaveCheckpointSimulation()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var checkpoint = new GameSession(content, "foundry_loop", DifficultyCatalog.LegacyId,
            ChallengeCatalog.DefaultId).CaptureSaveGame();
        var plan = new StrategyPlan
        {
            ArtifactId = "single-wave-fixture",
            MapId = checkpoint.MapId,
            DifficultyId = checkpoint.DifficultyId,
            ChallengeId = checkpoint.ChallengeId,
            BaseSeed = 8128,
            DefaultStrategy = AutoPlayerStrategy.Adaptive
        };
        var wavePlan = new WavePlan
        {
            Wave = 1,
            DecisionSeed = 8129,
            PolicyId = "checkpoint-search-v1",
            PlacementProfileId = "node-coverage",
            TargetingProfileId = "split-signal"
        };
        var options = new SimulationOptions
        {
            Strategy = AutoPlayerStrategy.Randomized,
            StepSeconds = 0.1f,
            MaximumSimulatedSeconds = 240
        };
        var replayPlan = plan with { Waves = [wavePlan] };

        var first = HeadlessSimulation.RunWave(content, checkpoint, options, replayPlan, wavePlan);
        var second = HeadlessSimulation.RunWave(content, checkpoint, options, replayPlan, wavePlan);
        Check.True(first.Succeeded && !first.CampaignCompleted, "one-wave simulation clears its requested campaign wave");
        Check.Equal("WaveLimit", first.Simulation.Result, "one-wave simulation stops at its exact boundary");
        Check.Equal(wavePlan.DecisionSeed, first.Simulation.Seed, "one-wave simulation uses the wave decision seed");
        Check.Equal(plan.DefaultStrategy, first.Simulation.Strategy, "strategy artifact supplies the default player policy");
        Check.Equal(1, first.NextCheckpoint!.Waves.CurrentWaveNumber, "successful wave returns the next inter-wave checkpoint");
        Check.Equal(first.NextCheckpointFingerprint!, second.NextCheckpointFingerprint!,
            "fixed checkpoint and wave plan reproduce the same next state");
        Check.Equal(first.Simulation.Overdrives, first.Simulation.ProtocolActivations.Count,
            "single-wave reports retain every Protocol activation");
        Check.True(JsonSerializer.Serialize(first.Simulation.ProtocolActivations) ==
                   JsonSerializer.Serialize(second.Simulation.ProtocolActivations),
            "single-wave reports reproduce their Protocol activation trace");
        Check.Throws<InvalidDataException>(() => HeadlessSimulation.RunWave(content, checkpoint, options,
            wavePlan with { Wave = 2 }), "single-wave simulation rejects a skipped campaign wave");
    }

    private static void DeterministicCheckpointBeamSearch()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var checkpoint = new GameSession(content, "foundry_loop", DifficultyCatalog.LegacyId,
            ChallengeCatalog.DefaultId).CaptureSaveGame();
        var plan = new StrategyPlan
        {
            ArtifactId = "beam-fixture",
            MapId = checkpoint.MapId,
            DifficultyId = checkpoint.DifficultyId,
            ChallengeId = checkpoint.ChallengeId,
            BaseSeed = 100,
            DefaultStrategy = AutoPlayerStrategy.Adaptive
        };
        var frontier = new[] { CheckpointSearchState.Create(content, plan, checkpoint) };
        var candidates = new[] { 103, 101, 102 }.Select(seed => new WavePlan
        {
            Wave = 1,
            DecisionSeed = seed,
            PolicyId = "checkpoint-search-v1",
            EconomyProfileId = seed == 101 ? "mature-first" : "balanced",
            PlacementProfileId = "node-coverage",
            TargetingProfileId = "split-signal",
            TacticalProfileId = "adaptive"
        }).ToArray();
        var options = new SimulationOptions { StepSeconds = 0.1f, MaximumSimulatedSeconds = 240 };
        var first = CheckpointBeamOptimizer.EvaluateWave(content, frontier, candidates, options, 2);
        var second = CheckpointBeamOptimizer.EvaluateWave(content, frontier, candidates.Reverse().ToArray(), options, 2);
        Check.Equal(3, first.Evaluations, "beam search evaluates every deterministic candidate");
        Check.Equal(3, first.SuccessfulEvaluations.Count, "beam search retains every successful evaluation in its trace");
        Check.Equal(2, first.RetainedStates.Count, "beam search applies the configured frontier width");
        Check.True(first.RetainedStates.Select(state => state.CheckpointFingerprint)
                       .SequenceEqual(second.RetainedStates.Select(state => state.CheckpointFingerprint)),
            "beam ranking is independent of candidate enumeration order");
        Check.True(first.RetainedStates.All(state => state.Strategy.Waves.Count == 1 &&
                                                    state.Strategy.Waves[0].Wave == 1),
            "successful beam states retain their wave decision prefix");
        var searchPath = Path.Combine(Path.GetTempPath(), "MaximalBastion.Tests", Guid.NewGuid().ToString("N"),
            "search.json");
        try
        {
            StrategyArtifactStore.SaveSearchResult(searchPath, first, content);
            var restoredSearch = StrategyArtifactStore.LoadSearchResult(searchPath, content);
            Check.Equal(first.Evaluations, restoredSearch.Evaluations,
                "search artifact preserves its complete evaluation trace");
            Check.True(restoredSearch.SuccessfulEvaluations.Count == first.SuccessfulEvaluations.Count &&
                       restoredSearch.OmittedSuccessfulEvaluations == 0 &&
                       restoredSearch.OmittedCampaignCompletions == 0 && restoredSearch.OmittedFailures == 0,
                "generic search-result persistence preserves every trace without campaign compaction");
            Check.True(first.RetainedStates.Select(state => state.CheckpointFingerprint)
                           .SequenceEqual(restoredSearch.RetainedStates.Select(state => state.CheckpointFingerprint)),
                "search artifact preserves its ranked checkpoint frontier");
            var originalProtocolTraces = first.SuccessfulEvaluations
                .OrderBy(success => success.WavePlan.StableKey, StringComparer.Ordinal)
                .Select(success => JsonSerializer.Serialize(success.Simulation.ProtocolActivations))
                .ToArray();
            var restoredProtocolTraces = restoredSearch.SuccessfulEvaluations
                .OrderBy(success => success.WavePlan.StableKey, StringComparer.Ordinal)
                .Select(success => JsonSerializer.Serialize(success.Simulation.ProtocolActivations))
                .ToArray();
            Check.True(originalProtocolTraces.SequenceEqual(restoredProtocolTraces),
                "search artifacts preserve deterministic per-wave Protocol activation traces");

            var legacyPayload = JsonNode.Parse(File.ReadAllText(searchPath))?.AsObject() ??
                                throw new InvalidOperationException("Search fixture JSON was empty.");
            legacyPayload["schemaVersion"] = 1;
            legacyPayload.Remove("omittedSuccessfulEvaluations");
            legacyPayload.Remove("omittedCampaignCompletions");
            legacyPayload.Remove("omittedFailures");
            File.WriteAllText(searchPath, legacyPayload.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            var restoredLegacy = StrategyArtifactStore.LoadSearchResult(searchPath, content);
            Check.True(restoredLegacy.SchemaVersion == 1 &&
                       restoredLegacy.Evaluations == restoredLegacy.SuccessfulEvaluations.Count +
                       restoredLegacy.CampaignCompletions.Count + restoredLegacy.Failures.Count,
                "legacy full search traces load with zero implicit omissions");
        }
        finally
        {
            var searchDirectory = Path.GetDirectoryName(searchPath)!;
            if (Directory.Exists(searchDirectory)) Directory.Delete(searchDirectory, true);
        }

        var defeatCheckpoint = new GameSession(content, "relay_divide", "bastion", "close_quarters")
            .CaptureSaveGame();
        var defeatPlan = new StrategyPlan
        {
            ArtifactId = "beam-defeat-fixture",
            MapId = defeatCheckpoint.MapId,
            DifficultyId = defeatCheckpoint.DifficultyId,
            ChallengeId = defeatCheckpoint.ChallengeId,
            BaseSeed = 404,
            DefaultStrategy = AutoPlayerStrategy.Adaptive
        };
        var defeatSearch = CheckpointBeamOptimizer.EvaluateWave(content,
            [CheckpointSearchState.Create(content, defeatPlan, defeatCheckpoint)],
            [new WavePlan { Wave = 1, DecisionSeed = 405, PolicyId = "hold-build-control" }],
            new SimulationOptions
            {
                HoldBuild = true,
                StepSeconds = 0.1f,
                MaximumSimulatedSeconds = 240
            }, 1);
        Check.Equal(1, defeatSearch.Failures.Count, "beam search retains failed candidate evaluations");
        var failure = defeatSearch.Failures.Single();
        Check.True(failure.FailureMargin is not null, "beam failure retains the normalized failure margin");
        Check.Equal(failure.FailureMargin!.TotalEnemyCount,
            failure.RemainingEnemies.Sum(enemy => enemy.Count) + failure.QueuedEnemies.Sum(enemy => enemy.Count),
            "beam failure retains exact live and queued enemy composition");
        Check.True(failure.FailureMargin.TotalArmorAdjustedDurability > 0,
            "beam failure retains exact unresolved armor-adjusted pressure");
    }

    private static void DeterministicCampaignCandidateFamily()
    {
        var options = new CampaignSearchOptions
        {
            BaseSeed = 7719,
            CandidateCount = 5,
            BundleIds = ["mature-nodes", "apex-precise", "plate-coverage"],
            ParameterOverrides = new SortedDictionary<string, double>(StringComparer.Ordinal)
            {
                ["reserveCredits"] = 215,
                ["saleLimit"] = 3
            }
        };
        var first = CampaignWavePlanGenerator.Generate(21, options, 0, 5);
        var second = CampaignWavePlanGenerator.Generate(21, options, 0, 5);
        var broadened = CampaignWavePlanGenerator.Generate(21, options, 1, 5);
        Check.Equal(5, first.Count, "campaign candidate family honors its configured size");
        Check.True(first.Select(plan => plan.StableKey).SequenceEqual(second.Select(plan => plan.StableKey)),
            "campaign candidate generation is deterministic");
        Check.Equal(5, first.Select(plan => plan.DecisionSeed).Distinct().Count(),
            "campaign candidate family assigns a unique deterministic seed to each plan");
        Check.True(!first.Select(plan => plan.StableKey).Intersect(broadened.Select(plan => plan.StableKey)).Any(),
            "broadened campaign search emits a new candidate tranche");
        Check.True(first.All(plan => plan.Parameters["reserveCredits"] == 215 &&
                                     plan.Parameters["saleLimit"] == 3),
            "campaign parameter overrides apply to every curated bundle");
        Check.True(first.All(plan => plan.EconomyProfileId is "mature" or "apex" or "balanced" &&
                                     plan.PlacementProfileId is "nodes" or "precise" or "coverage"),
            "campaign candidates use the requested profile bundles");
        Check.True(CampaignWavePlanGenerator.DefaultBundles
                .Select(bundle => bundle.Parameters["apexCandidate"]).Distinct().Count() >= 6,
            "campaign candidate bundles explore distinct ranked Apex choices");
        Check.True(CampaignWavePlanGenerator.DefaultBundles.All(bundle =>
                bundle.Parameters["protocolSupportBias"] is >= 0.7 and <= 2.4),
            "campaign candidate bundles bound their Protocol support preference");
        var plateClusterWeights = CampaignWavePlanGenerator.DefaultBundles
            .Select(bundle => bundle.Parameters["plateClusterWeight"])
            .OrderBy(value => value)
            .ToArray();
        var plateLeadWeights = CampaignWavePlanGenerator.DefaultBundles
            .Select(bundle => bundle.Parameters["plateLeadWeight"])
            .OrderBy(value => value)
            .ToArray();
        Check.True(plateClusterWeights.First() == 0 && plateClusterWeights.Last() == 4 &&
                   plateClusterWeights.Distinct().Count() >= 6,
            "campaign candidates span isolated-lead through cluster-heavy Plate placement");
        Check.True(plateLeadWeights.First() < 1 && plateLeadWeights.Last() > 5 &&
                   plateLeadWeights.Distinct().Count() >= 6,
            "campaign candidates span cluster interception through aggressive Plate lead placement");
        Check.True(CampaignWavePlanGenerator.SupportedParameterNames.IsSupersetOf(
                [
                    "signalSupportExitProgress", "signalSupportTier", "cleanupArmoredCount",
                    "cleanupArmoredOffset", "cleanupSupportTier", "finalPlateReserve",
                    "escapeFrostFirstCount", "frostEscapeProgress", "plateEscapeProgress", "plateSaleProgress",
                    "plateSaleMaxLevel", "plateSaleMinimumDirectPurchases", "finalRoleFill",
                    "openingSupportExitProgress", "openingSignalSupportTier"
                ]),
            "campaign search accepts every final-wave tactical parameter consumed by the player");
        var signalExitProgress = CampaignWavePlanGenerator.DefaultBundles
            .Select(bundle => bundle.Parameters["signalSupportExitProgress"])
            .OrderBy(value => value)
            .ToArray();
        Check.True(signalExitProgress.First() == 0.5 && signalExitProgress.Last() == 0.98 &&
                   signalExitProgress.Count(value => value is >= 0.68 and <= 0.82) >= 5,
            "campaign candidates emphasize useful Signal support exits while retaining bounded extremes");
        var signalSupportTiers = CampaignWavePlanGenerator.DefaultBundles
            .Select(bundle => bundle.Parameters["signalSupportTier"])
            .Distinct()
            .OrderBy(value => value)
            .ToArray();
        Check.True(signalSupportTiers.SequenceEqual(Enumerable.Range(0, 7).Select(value => (double)value)),
            "campaign candidates cover every discrete Signal support tier");
        var cleanupArmoredCounts = CampaignWavePlanGenerator.DefaultBundles
            .Select(bundle => bundle.Parameters["cleanupArmoredCount"])
            .Distinct()
            .OrderBy(value => value)
            .ToArray();
        Check.True(cleanupArmoredCounts.SequenceEqual(Enumerable.Range(0, 6).Select(value => (double)value)),
            "campaign candidates cover every bounded armored-cleanup allocation");
        var cleanupArmoredOffsets = CampaignWavePlanGenerator.DefaultBundles
            .Select(bundle => bundle.Parameters["cleanupArmoredOffset"])
            .Distinct()
            .OrderBy(value => value)
            .ToArray();
        var cleanupSupportTiers = CampaignWavePlanGenerator.DefaultBundles
            .Select(bundle => bundle.Parameters["cleanupSupportTier"])
            .Distinct()
            .OrderBy(value => value)
            .ToArray();
        Check.True(cleanupArmoredOffsets.SequenceEqual(Enumerable.Range(0, 5).Select(value => (double)value)) &&
                   cleanupSupportTiers.SequenceEqual(Enumerable.Range(0, 7).Select(value => (double)value)),
            "campaign candidates cover every armored offset and Signal cleanup-support tier");
        var plateSaleMaxLevels = CampaignWavePlanGenerator.DefaultBundles
            .Select(bundle => bundle.Parameters["plateSaleMaxLevel"])
            .Distinct()
            .OrderBy(value => value)
            .ToArray();
        var plateSaleMinimumDirectPurchases = CampaignWavePlanGenerator.DefaultBundles
            .Select(bundle => bundle.Parameters["plateSaleMinimumDirectPurchases"])
            .Distinct()
            .OrderBy(value => value)
            .ToArray();
        Check.True(plateSaleMaxLevels.SequenceEqual(Enumerable.Range(0, 3).Select(value => (double)value)) &&
                   plateSaleMinimumDirectPurchases.SequenceEqual(
                       Enumerable.Range(0, 8).Select(value => (double)value)),
            "campaign candidates cover every Plate sale tier and prior-purchase threshold");
        var finalPlateReserves = CampaignWavePlanGenerator.DefaultBundles
            .Select(bundle => bundle.Parameters["finalPlateReserve"])
            .Distinct()
            .OrderBy(value => value)
            .ToArray();
        Check.True(finalPlateReserves.SequenceEqual(new[] { 0d, 1d }),
            "campaign candidates explore both final-wave Plate reserve policies");

        static string ParameterKey(WavePlan plan) => string.Join('|',
            plan.Parameters.OrderBy(parameter => parameter.Key, StringComparer.Ordinal)
                .Select(parameter => $"{parameter.Key}={parameter.Value:R}"));

        var diversityOptions = new CampaignSearchOptions
        {
            BaseSeed = options.BaseSeed,
            CandidateCount = 128
        };
        var diverse = CampaignWavePlanGenerator.Generate(30, diversityOptions, 0, 128);
        var diverseRepeat = CampaignWavePlanGenerator.Generate(30, diversityOptions, 0, 128);
        Check.True(diverse.Select(candidate => candidate.StableKey)
                .SequenceEqual(diverseRepeat.Select(candidate => candidate.StableKey)),
            "large campaign candidate families are reproducible");
        Check.Equal(128, diverse.Select(candidate => candidate.StableKey).Distinct(StringComparer.Ordinal).Count(),
            "campaign mutation never emits duplicate stable candidates");
        Check.True(diverse.Select(ParameterKey).Distinct(StringComparer.Ordinal).Count() >= 120,
            "candidate diversity comes from policy combinations rather than decision seeds alone");
        Check.True(diverse.Select(candidate => candidate.Parameters["apexCandidate"]).Distinct().OrderBy(value => value)
                .SequenceEqual(Enumerable.Range(0, 16).Select(value => (double)value)),
            "campaign mutation covers Apex ranks zero through fifteen");
        Check.True(diverse.Any(candidate => candidate.Parameters["apexCandidate"] == 12),
            "campaign mutation includes the human-reference Apex rank");
        Check.True(diverse.Select(candidate => candidate.Parameters["signalSupportTier"]).Distinct().OrderBy(value => value)
                       .SequenceEqual(Enumerable.Range(0, 7).Select(value => (double)value)) &&
                   diverse.Select(candidate => candidate.Parameters["cleanupSupportTier"]).Distinct().OrderBy(value => value)
                       .SequenceEqual(Enumerable.Range(0, 7).Select(value => (double)value)) &&
                   diverse.Select(candidate => candidate.Parameters["cleanupArmoredCount"]).Distinct().OrderBy(value => value)
                       .SequenceEqual(Enumerable.Range(0, 6).Select(value => (double)value)) &&
                   diverse.Select(candidate => candidate.Parameters["cleanupArmoredOffset"]).Distinct().OrderBy(value => value)
                       .SequenceEqual(Enumerable.Range(0, 5).Select(value => (double)value)),
            "campaign mutation covers every support, cleanup allocation, and armored offset");
        var mutatedExitProgress = diverse.Select(candidate => candidate.Parameters["signalSupportExitProgress"])
            .Distinct().OrderBy(value => value).ToArray();
        Check.True(mutatedExitProgress.SequenceEqual(new[]
            { 0.5, 0.58, 0.62, 0.68, 0.72, 0.75, 0.78, 0.82, 0.9, 0.98 }),
            "campaign mutation covers the practical Signal exit-progress domain");
        Check.True(diverse.Select(candidate => candidate.Parameters["finalPlateReserve"]).Distinct().Count() == 2 &&
                   diverse.Select(candidate => candidate.Parameters["plateClusterWeight"]).Distinct().Count() == 9 &&
                   diverse.Select(candidate => candidate.Parameters["plateLeadWeight"]).Distinct().Count() == 10,
            "campaign mutation independently covers reserve and Plate geometry domains");
        Check.True(diverse.Select(candidate => candidate.Parameters["activePlateLimit"]).Distinct().Count() == 8 &&
                   diverse.Select(candidate => candidate.Parameters["directPlateLimit"]).Distinct().Count() == 10 &&
                   diverse.Select(candidate => candidate.Parameters["protocolMinimumEnemies"]).Distinct().Count() == 9 &&
                   diverse.Select(candidate => candidate.Parameters["apexLimit"]).Distinct().Count() == 2 &&
                   diverse.Select(candidate => candidate.Parameters["saleLimit"]).Distinct().Count() == 4,
            "campaign mutation spans practical tactical and investment limits");
        Check.True(diverse.Select(candidate => candidate.Parameters["escapeFrostFirstCount"]).Distinct()
                       .OrderBy(value => value)
                       .SequenceEqual(Enumerable.Range(0, 8).Select(value => (double)value)) &&
                   diverse.Select(candidate => candidate.Parameters["frostEscapeProgress"]).Distinct().Count() == 8,
            "campaign mutation spans every Frost escape allocation and threshold");
        Check.True(diverse.Select(candidate => candidate.Parameters["plateEscapeProgress"]).Distinct().Count() == 7 &&
                   diverse.Select(candidate => candidate.Parameters["plateSaleProgress"]).Distinct().Count() == 8 &&
                   diverse.Select(candidate => candidate.Parameters["plateSaleMaxLevel"]).Distinct().OrderBy(value => value)
                       .SequenceEqual(Enumerable.Range(0, 3).Select(value => (double)value)) &&
                   diverse.Select(candidate => candidate.Parameters["plateSaleMinimumDirectPurchases"]).Distinct()
                       .OrderBy(value => value)
                       .SequenceEqual(Enumerable.Range(0, 8).Select(value => (double)value)),
            "campaign mutation spans Plate interception, sale tiers, and prior-purchase thresholds");
        Check.True(diverse.Select(candidate => candidate.Parameters["finalRoleFill"]).Distinct().Count() == 2 &&
                   diverse.Select(candidate => candidate.Parameters["openingSupportExitProgress"]).Distinct().Count() == 5 &&
                   diverse.Select(candidate => candidate.Parameters["openingSignalSupportTier"]).Distinct()
                       .OrderBy(value => value)
                       .SequenceEqual(Enumerable.Range(0, 7).Select(value => (double)value)),
            "campaign mutation spans final role fill and opening Signal support policies");
        var apexTwelve = diverse.Where(candidate => candidate.Parameters["apexCandidate"] == 12).ToArray();
        Check.True(apexTwelve.Select(candidate => candidate.Parameters["signalSupportTier"]).Distinct().Count() >= 4 &&
                   apexTwelve.Select(candidate => candidate.Parameters["plateClusterWeight"]).Distinct().Count() >= 4 &&
                   apexTwelve.Select(candidate => candidate.Parameters["finalPlateReserve"]).Distinct().Count() == 2 &&
                   apexTwelve.Select(candidate => candidate.Parameters["escapeFrostFirstCount"]).Distinct().Count() >= 4 &&
                   apexTwelve.Select(candidate => candidate.Parameters["finalRoleFill"]).Distinct().Count() == 2 &&
                   apexTwelve.Select(candidate => candidate.Parameters["cleanupArmoredOffset"]).Distinct().Count() >= 2 &&
                   apexTwelve.Select(candidate => candidate.Parameters["cleanupSupportTier"]).Distinct().Count() >= 2 &&
                   apexTwelve.Select(candidate => candidate.Parameters["plateSaleMaxLevel"]).Distinct().Count() >= 2 &&
                   apexTwelve.Select(candidate => candidate.Parameters["plateSaleMinimumDirectPurchases"]).Distinct()
                       .Count() >= 2,
            "Apex rank does not lock support, cleanup, Plate, reserve, escape, and role-fill mutations together");
        var profileKeys = CampaignWavePlanGenerator.DefaultBundles.Select(bundle =>
                $"{bundle.EconomyProfileId}|{bundle.PlacementProfileId}|{bundle.TargetingProfileId}|{bundle.TacticalProfileId}")
            .ToHashSet(StringComparer.Ordinal);
        Check.True(diverse.All(candidate => profileKeys.Contains(
                $"{candidate.EconomyProfileId}|{candidate.PlacementProfileId}|{candidate.TargetingProfileId}|{candidate.TacticalProfileId}")),
            "campaign mutation preserves curated strategic profile bundles");

        var overrideOptions = new CampaignSearchOptions
        {
            BaseSeed = options.BaseSeed,
            ParameterOverrides = new SortedDictionary<string, double>(StringComparer.Ordinal)
            {
                ["apexCandidate"] = 12,
                ["signalSupportTier"] = 6,
                ["cleanupArmoredCount"] = 5,
                ["cleanupArmoredOffset"] = 4,
                ["cleanupSupportTier"] = 5,
                ["signalSupportExitProgress"] = 0.81,
                ["finalPlateReserve"] = 0,
                ["plateClusterWeight"] = 3.25,
                ["plateLeadWeight"] = 4.75,
                ["plateProgressOffset"] = 0.07,
                ["activePlateLimit"] = 10,
                ["directPlateLimit"] = 10,
                ["protocolMinimumEnemies"] = 2,
                ["protocolSupportBias"] = 2.1,
                ["apexWave"] = 25,
                ["apexLimit"] = 2,
                ["saleLimit"] = 3,
                ["escapeFrostFirstCount"] = 7,
                ["frostEscapeProgress"] = 0.91,
                ["plateEscapeProgress"] = 0.93,
                ["plateSaleProgress"] = 0.77,
                ["plateSaleMaxLevel"] = 2,
                ["plateSaleMinimumDirectPurchases"] = 7,
                ["finalRoleFill"] = 0,
                ["openingSupportExitProgress"] = 0.37,
                ["openingSignalSupportTier"] = 6
            }
        };
        var overridden = CampaignWavePlanGenerator.Generate(30, overrideOptions, 3, 32);
        Check.True(overridden.All(candidate => overrideOptions.ParameterOverrides.All(parameter =>
                candidate.Parameters[parameter.Key] == parameter.Value)),
            "explicit parameter overrides dominate every deterministic mutation");

        var apexTimings = diverse.Select(candidate => candidate.Parameters["apexWave"])
            .Distinct()
            .OrderBy(value => value)
            .ToArray();
        Check.True(apexTimings.SequenceEqual(new[] { 21d, 25d, 30d }),
            "campaign mutation explores unlock, delayed, and final-wave Apex timing");

        var preferred = new WavePlan
        {
            Wave = 21,
            DecisionSeed = 42,
            PolicyId = "persisted-choice",
            EconomyProfileId = "reserve",
            PlacementProfileId = "explore",
            TargetingProfileId = "first",
            TacticalProfileId = "conserve"
        };
        var withPreferred = CampaignWavePlanGenerator.Generate(21, options, 0, 3, preferred);
        Check.True(withPreferred.Any(plan => plan.StableKey == preferred.StableKey),
            "a persisted wave decision remains in the candidate family during replay");
        Check.Throws<InvalidDataException>(() => new CampaignSearchOptions
        {
            ParameterOverrides = new Dictionary<string, double> { ["unknownPolicyKnob"] = 1 }
        }.Validate(), "campaign search rejects policy parameters that the player cannot consume");
    }

    private static void CampaignFailureRanking()
    {
        static CheckpointWaveFailure Failure(float progress, int decisionSeed) => new()
        {
            ParentCheckpointFingerprint = $"parent-{decisionSeed}",
            WavePlan = new WavePlan
            {
                Wave = 27,
                DecisionSeed = decisionSeed,
                PolicyId = "failure-ranking-fixture"
            },
            Result = "Defeat",
            LivesRemaining = 0,
            CreditsUnspent = 0,
            FailureMargin = new SimulationFailureMargin(
                27,
                1,
                0,
                100,
                0,
                100,
                0,
                0,
                0,
                progress,
                10,
                1000),
            RemainingEnemies =
            [
                new SimulationRemainingEnemy(
                    "ranking_enemy",
                    "Ranking Enemy",
                    "Standard",
                    "None",
                    1,
                    100,
                    100,
                    0,
                    100,
                    progress)
            ],
            QueuedEnemies = Array.Empty<SimulationRemainingEnemy>()
        };

        var nearerExit = Failure(0.9f, 1);
        var fartherFromExit = Failure(0.35f, 999);
        var first = CampaignStrategyOptimizer.SelectBestFailure([nearerExit, fartherFromExit]);
        var reversed = CampaignStrategyOptimizer.SelectBestFailure([fartherFromExit, nearerExit]);
        Check.Equal(fartherFromExit.WavePlan.StableKey, first!.WavePlan.StableKey,
            "equal unresolved pressure favors the threat farther from the exit");
        Check.Equal(first.WavePlan.StableKey, reversed!.WavePlan.StableKey,
            "failure ranking is independent of candidate enumeration order");
    }

    private static void CampaignPartialBeamBroadening()
    {
        var (result, evaluatorCalls, partialManifestPersisted) = RunCampaignBroadeningFixture(beamWidth: 4);

        Check.Equal(2, evaluatorCalls, "a partial first-round beam continues into the configured broadening round");
        Check.True(partialManifestPersisted,
            "partial beam broadening persists its exact attempt, cursor, dedupe set, and prior frontier before continuing");
        Check.Equal(2, result.WaveAttempts.Count, "partial beam broadening records both deterministic attempts");
        Check.True(result.WaveAttempts[0] is
                   { Evaluations: 2, SuccessfulEvaluations: 2, RetainedStates: 2, Failures: 0 } &&
                   result.WaveAttempts[1] is
                   { Evaluations: 4, SuccessfulEvaluations: 2, RetainedStates: 4, Failures: 2 },
            "partial beam broadening preserves tranche-local outcomes and cumulative retained counts");
        Check.True(result.TotalEvaluations == 6 && result.Manifest.TotalEvaluations == 6 &&
                   result.Manifest.EvaluatedConfigurationFingerprints.Count == 6,
            "partial beam broadening preserves exact aggregate evaluation accounting");
        Check.True(result.BestFailure is { Result: "SyntheticBroadeningFailure" } &&
                   result.Manifest.BestFailure is { Result: "SyntheticBroadeningFailure" },
            "partial beam broadening retains the best failure from every evaluated tranche");
        Check.True(result.ResumeFrontier.Count == 4 &&
                   result.ResumeFrontier.Select(state => state.CheckpointFingerprint)
                       .Distinct(StringComparer.Ordinal).Count() == 4,
            "successes from both broadening rounds combine into one full distinct beam");
        Check.True(result.ResumeFrontier.Count(state => state.Checkpoint.Economy.Credits is >= 10_100 and < 10_200) == 2 &&
                   result.ResumeFrontier.Count(state => state.Checkpoint.Economy.Credits is >= 10_200 and < 10_300) == 2,
            "the retained beam contains states contributed by each broadening round");
    }

    private static void CampaignFullBeamStopsBroadening()
    {
        var (result, evaluatorCalls, _) = RunCampaignBroadeningFixture(beamWidth: 2);

        Check.Equal(1, evaluatorCalls, "a full first-round beam skips later configured broadening rounds");
        Check.True(result.WaveAttempts.Count == 1 && result.TotalEvaluations == 2 &&
                   result.WaveAttempts[0] is
                   { Evaluations: 2, SuccessfulEvaluations: 2, RetainedStates: 2, Failures: 0 },
            "full-beam early exit preserves exact attempt and evaluation accounting");
        Check.Equal(2, result.ResumeFrontier.Count, "the full first-round beam advances unchanged");
    }

    private static (CampaignSearchRunResult Result, int EvaluatorCalls, bool PartialManifestPersisted)
        RunCampaignBroadeningFixture(int beamWidth)
    {
        var session = SessionWithWaves(2);
        var checkpoint = session.CaptureSaveGame();
        var directory = Path.Combine(Path.GetTempPath(), "MaximalBastion.Tests", Guid.NewGuid().ToString("N"));
        var plan = new StrategyPlan
        {
            ArtifactId = $"campaign-broadening-{beamWidth}",
            MapId = checkpoint.MapId,
            DifficultyId = checkpoint.DifficultyId,
            ChallengeId = checkpoint.ChallengeId,
            BaseSeed = 6100 + beamWidth,
            DefaultStrategy = AutoPlayerStrategy.Adaptive
        };
        var evaluatorCalls = 0;
        var partialManifestPersisted = false;

        CheckpointSearchResult EvaluateBroadening(
            GameContent content,
            IReadOnlyList<CheckpointSearchState> parents,
            IReadOnlyList<WavePlan> candidates,
            SimulationOptions options,
            int requestedBeamWidth)
        {
            evaluatorCalls++;
            if (evaluatorCalls == 2)
            {
                var persisted = CampaignSearchArtifactStore.LoadManifest(Path.Combine(directory, "campaign-search.json"));
                partialManifestPersisted = persisted.LastCompletedWave == 0 &&
                                           persisted.NextBroadeningRound == 1 &&
                                           persisted.TotalEvaluations == 2 &&
                                           persisted.WaveAttempts.Count == 1 &&
                                           persisted.WaveAttempts[0] is
                                           { Evaluations: 2, SuccessfulEvaluations: 2, RetainedStates: 2 } &&
                                           persisted.EvaluatedConfigurationFingerprints.Count == 2 &&
                                           persisted.FrontierArtifacts.Count == 1 &&
                                           persisted.FrontierArtifacts[0].CheckpointPath.StartsWith(
                                               "wave-00/resume/", StringComparison.Ordinal);
            }
            var orderedCandidates = candidates.OrderBy(candidate => candidate.StableKey, StringComparer.Ordinal).ToArray();
            var targetWave = orderedCandidates[0].Wave;
            var successes = new List<CheckpointWaveSuccess>();
            var failures = new List<CheckpointWaveFailure>();
            foreach (var parent in parents.OrderBy(state => state.CheckpointFingerprint, StringComparer.Ordinal))
            {
                for (var index = 0; index < orderedCandidates.Length; index++)
                {
                    var candidate = orderedCandidates[index];
                    if (index >= 2)
                    {
                        failures.Add(new CheckpointWaveFailure
                        {
                            ParentCheckpointFingerprint = parent.CheckpointFingerprint,
                            WavePlan = candidate,
                            Result = "SyntheticBroadeningFailure",
                            LivesRemaining = parent.Checkpoint.Economy.Lives,
                            CreditsUnspent = parent.Checkpoint.Economy.Credits,
                            RemainingEnemies = Array.Empty<SimulationRemainingEnemy>(),
                            QueuedEnemies = Array.Empty<SimulationRemainingEnemy>()
                        });
                        continue;
                    }

                    var nextCheckpoint = JsonSerializer.Deserialize<SaveGameData>(
                        JsonSerializer.Serialize(parent.Checkpoint)) ??
                                         throw new InvalidOperationException("Broadening fixture checkpoint clone failed.");
                    nextCheckpoint.Waves.CurrentWaveNumber = targetWave;
                    nextCheckpoint.Economy.Credits = 10_000 + evaluatorCalls * 100 + index;
                    var state = CheckpointSearchState.Create(
                        content,
                        parent.Strategy.Append(candidate),
                        nextCheckpoint);
                    successes.Add(new CheckpointWaveSuccess
                    {
                        ParentCheckpointFingerprint = parent.CheckpointFingerprint,
                        WavePlan = candidate,
                        Simulation = new SimulationRunResult
                        {
                            MapId = parent.Checkpoint.MapId,
                            DifficultyId = parent.Checkpoint.DifficultyId,
                            ChallengeId = parent.Checkpoint.ChallengeId,
                            Strategy = options.Strategy,
                            Seed = candidate.DecisionSeed,
                            Result = "WaveLimit",
                            WaveReached = targetWave,
                            LivesRemaining = nextCheckpoint.Economy.Lives,
                            Kills = 0,
                            EscapedEnemies = 0,
                            CreditsEarned = 0,
                            CreditsSpent = 0,
                            CreditsUnspent = nextCheckpoint.Economy.Credits,
                            SaleCreditsRecovered = 0,
                            SimulatedSeconds = 0,
                            Towers = new Dictionary<string, TowerRunMetrics>(),
                            EnemyKills = new Dictionary<string, int>(),
                            EnemyLeaks = new Dictionary<string, int>(),
                            Waves = Array.Empty<WaveRunMetrics>()
                        },
                        State = state
                    });
                }
            }

            return new CheckpointSearchResult
            {
                TargetWave = targetWave,
                BeamWidth = requestedBeamWidth,
                Evaluations = parents.Count * orderedCandidates.Length,
                SuccessfulEvaluations = successes,
                RetainedStates = CheckpointBeamOptimizer.RankStates(
                    successes.Select(success => success.State),
                    requestedBeamWidth),
                CampaignCompletions = Array.Empty<CheckpointCampaignCompletion>(),
                Failures = failures
            };
        }

        try
        {
            var result = CampaignStrategyOptimizer.Search(
                session.Content,
                [CheckpointSearchState.Create(session.Content, plan, checkpoint)],
                new SimulationOptions { StepSeconds = 0.1f, MaximumSimulatedSeconds = 120 },
                new CampaignSearchOptions
                {
                    BaseSeed = plan.BaseSeed,
                    BeamWidth = beamWidth,
                    CandidateCount = 2,
                    MaximumWave = 1,
                    BroadeningRounds = 1,
                    BacktrackDepth = 0,
                    MaximumRecoveryAttempts = 0,
                    ArtifactDirectory = directory
                },
                null,
                EvaluateBroadening);
            if (evaluatorCalls == 2)
            {
                var firstTrace = StrategyArtifactStore.LoadSearchResult(
                    Path.Combine(directory, result.WaveAttempts[0].TracePath!), session.Content);
                var secondTrace = StrategyArtifactStore.LoadSearchResult(
                    Path.Combine(directory, result.WaveAttempts[1].TracePath!), session.Content);
                Check.True(firstTrace is
                           { Evaluations: 2, SuccessfulEvaluations.Count: 2, RetainedStates.Count: 2, Failures.Count: 0 } &&
                           secondTrace is
                           { Evaluations: 4, SuccessfulEvaluations.Count: 2, RetainedStates.Count: 2, Failures.Count: 2 },
                    "broadening traces retain exact tranche-local outcomes while the manifest count is cumulative");
            }
            return (result, evaluatorCalls, partialManifestPersisted);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static void MultiWaveCampaignSearchArtifacts()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var directory = Path.Combine(Path.GetTempPath(), "MaximalBastion.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            static StrategyPlan Plan(SaveGameData checkpoint) => new()
            {
                ArtifactId = "campaign-search-fixture",
                MapId = checkpoint.MapId,
                DifficultyId = checkpoint.DifficultyId,
                ChallengeId = checkpoint.ChallengeId,
                BaseSeed = 90210,
                DefaultStrategy = AutoPlayerStrategy.Adaptive
            };

            var checkpoint = new GameSession(content, "foundry_loop", DifficultyCatalog.LegacyId,
                ChallengeCatalog.DefaultId).CaptureSaveGame();
            var plan = Plan(checkpoint);
            var segmentOneDirectory = Path.Combine(directory, "segment-one");
            var segmentOne = CampaignStrategyOptimizer.Search(content,
                [CheckpointSearchState.Create(content, plan, checkpoint)],
                new SimulationOptions { StepSeconds = 0.1f, MaximumSimulatedSeconds = 240 },
                new CampaignSearchOptions
                {
                    BaseSeed = plan.BaseSeed,
                    BeamWidth = 2,
                    CandidateCount = 2,
                    MaximumWave = 1,
                    BroadeningRounds = 0,
                    ArtifactDirectory = segmentOneDirectory
                });
            Check.Equal(CampaignSearchStatus.WaveLimitReached, segmentOne.Status,
                "campaign search reaches its first requested boundary");
            Check.Equal(1, segmentOne.LastCompletedWave, "campaign search advances exactly one layer");
            Check.Equal(1, segmentOne.WaveAttempts.Count, "campaign search records its per-wave trace");
            Check.True(File.Exists(Path.Combine(segmentOneDirectory, "campaign-search.json")) &&
                       segmentOne.WaveAttempts[0].TracePath is { } tracePath &&
                       File.Exists(Path.Combine(segmentOneDirectory, tracePath)),
                "campaign search persists its manifest and wave trace");

            var loadedManifest = CampaignSearchArtifactStore.LoadManifest(
                Path.Combine(segmentOneDirectory, "campaign-search.json"));
            var resumedFrontier = CampaignSearchArtifactStore.LoadFrontier(content,
                Path.Combine(segmentOneDirectory, "campaign-search.json"));
            Check.Equal(segmentOne.ResumeFrontier.Count, resumedFrontier.Count,
                "campaign manifest restores every retained beam state");
            Check.True(resumedFrontier.All(state => state.Checkpoint.Waves.CurrentWaveNumber == 1),
                "restored campaign frontier remains at its completed wave");
            Check.Equal(segmentOne.TotalEvaluations, loadedManifest.TotalEvaluations,
                "campaign manifest retains the exact evaluation count");

            var segmentTwo = CampaignStrategyOptimizer.Search(content, resumedFrontier,
                new SimulationOptions { StepSeconds = 0.1f, MaximumSimulatedSeconds = 240 },
                new CampaignSearchOptions
                {
                    BaseSeed = plan.BaseSeed,
                    BeamWidth = 2,
                    CandidateCount = 2,
                    MaximumWave = 2,
                    BroadeningRounds = 0,
                    ArtifactDirectory = Path.Combine(directory, "segment-two")
                }, resumedFrontier[0].Strategy);
            Check.Equal(CampaignSearchStatus.WaveLimitReached, segmentTwo.Status,
                "resumed campaign search reaches the next requested boundary");
            Check.Equal(2, segmentTwo.LastCompletedWave, "resumed campaign advances from its artifact checkpoint");

            var uninterruptedCheckpoint = new GameSession(content, "foundry_loop", DifficultyCatalog.LegacyId,
                ChallengeCatalog.DefaultId).CaptureSaveGame();
            var uninterruptedPlan = Plan(uninterruptedCheckpoint);
            var uninterrupted = CampaignStrategyOptimizer.Search(content,
                [CheckpointSearchState.Create(content, uninterruptedPlan, uninterruptedCheckpoint)],
                new SimulationOptions { StepSeconds = 0.1f, MaximumSimulatedSeconds = 240 },
                new CampaignSearchOptions
                {
                    BaseSeed = uninterruptedPlan.BaseSeed,
                    BeamWidth = 2,
                    CandidateCount = 2,
                    MaximumWave = 2,
                    BroadeningRounds = 0,
                    ArtifactDirectory = Path.Combine(directory, "uninterrupted")
                });
            Check.Equal(CampaignSearchStatus.WaveLimitReached, uninterrupted.Status,
                "uninterrupted campaign search reaches the comparison boundary");
            Check.True(segmentTwo.FinalStrategy!.Waves.Select(wave => wave.StableKey)
                           .SequenceEqual(uninterrupted.FinalStrategy!.Waves.Select(wave => wave.StableKey)),
                "resumed and uninterrupted campaign searches retain the same deterministic strategy");
            Check.True(segmentTwo.ResumeFrontier.Select(state => state.CheckpointFingerprint)
                           .SequenceEqual(uninterrupted.ResumeFrontier.Select(state => state.CheckpointFingerprint)),
                "resumed and uninterrupted campaign searches retain the same checkpoint beam");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static void CompactCampaignSearchTrace()
    {
        var session = SessionWithWaves(2);
        var checkpoint = session.CaptureSaveGame();
        var plan = new StrategyPlan
        {
            ArtifactId = "compact-campaign-trace-fixture",
            MapId = checkpoint.MapId,
            DifficultyId = checkpoint.DifficultyId,
            ChallengeId = checkpoint.ChallengeId,
            BaseSeed = 6127,
            DefaultStrategy = AutoPlayerStrategy.Adaptive
        };
        var directory = Path.Combine(Path.GetTempPath(), "MaximalBastion.Tests", Guid.NewGuid().ToString("N"));
        CheckpointSearchResult? fullTrace = null;

        CheckpointSearchResult EvaluateCompactTrace(
            GameContent content,
            IReadOnlyList<CheckpointSearchState> parents,
            IReadOnlyList<WavePlan> candidates,
            SimulationOptions options,
            int beamWidth)
        {
            var parent = parents.Single();
            var orderedCandidates = candidates.OrderBy(candidate => candidate.StableKey, StringComparer.Ordinal).ToArray();
            var templateRun = HeadlessSimulation.RunWave(
                content,
                parent.Checkpoint,
                options,
                parent.Strategy,
                orderedCandidates[0]);
            var templateCheckpoint = templateRun.NextCheckpoint ??
                                     throw new InvalidOperationException("Compact trace fixture wave did not advance.");
            var successes = new List<CheckpointWaveSuccess>();
            var failures = new List<CheckpointWaveFailure>();
            for (var index = 0; index < orderedCandidates.Length; index++)
            {
                var candidate = orderedCandidates[index];
                if (index < 4)
                {
                    var nextCheckpoint = JsonSerializer.Deserialize<SaveGameData>(
                        JsonSerializer.Serialize(templateCheckpoint)) ??
                                         throw new InvalidOperationException("Compact trace checkpoint clone failed.");
                    nextCheckpoint.Economy.Credits += index * 11;
                    var state = CheckpointSearchState.Create(
                        content,
                        parent.Strategy.Append(candidate),
                        nextCheckpoint);
                    successes.Add(new CheckpointWaveSuccess
                    {
                        ParentCheckpointFingerprint = parent.CheckpointFingerprint,
                        WavePlan = candidate,
                        Simulation = templateRun.Simulation,
                        State = state
                    });
                    continue;
                }

                var failureOrdinal = index - 4;
                var currentHealth = 100 + failureOrdinal;
                var armorAdjustedDurability = currentHealth + 5;
                var remaining = new SimulationRemainingEnemy(
                    $"compact_enemy_{failureOrdinal}",
                    "Compact Trace Enemy",
                    "Elite",
                    "Jammer",
                    1,
                    currentHealth,
                    200,
                    5,
                    armorAdjustedDurability,
                    0.42f);
                IReadOnlyList<SimulationPulsePlateDeployment> plates = failureOrdinal == 0
                    ? [new SimulationPulsePlateDeployment(
                        1, 7, 8.5f, 8.5f, true, 60, 0.81f, 400, 200, 0.74f,
                        3, 2, 2, 4, 1, 321)]
                    : Array.Empty<SimulationPulsePlateDeployment>();
                IReadOnlyList<SimulationProtocolActivation> protocols = failureOrdinal == 0
                    ? [new SimulationProtocolActivation(
                        1, 7.25f, 7.25f, 12, "tower", true, true, TargetMode.Armored,
                        3, 2, 0.72f, 1, 0, 1, armorAdjustedDurability,
                        armorAdjustedDurability, [remaining])]
                    : Array.Empty<SimulationProtocolActivation>();
                failures.Add(new CheckpointWaveFailure
                {
                    ParentCheckpointFingerprint = parent.CheckpointFingerprint,
                    WavePlan = candidate,
                    Result = "SyntheticCompactFailure",
                    LivesRemaining = 0,
                    CreditsUnspent = failureOrdinal,
                    FailureMargin = new SimulationFailureMargin(
                        1, 1, 0, currentHealth, 5, armorAdjustedDurability,
                        0, 0, 0, 0.42f, 10, 1_000),
                    RemainingEnemies = [remaining],
                    QueuedEnemies = Array.Empty<SimulationRemainingEnemy>(),
                    PulsePlateDeployments = plates,
                    ProtocolActivations = protocols
                });
            }

            fullTrace = new CheckpointSearchResult
            {
                TargetWave = 1,
                BeamWidth = beamWidth,
                Evaluations = orderedCandidates.Length,
                SuccessfulEvaluations = successes,
                RetainedStates = CheckpointBeamOptimizer.RankStates(
                    successes.Select(success => success.State), beamWidth),
                CampaignCompletions = Array.Empty<CheckpointCampaignCompletion>(),
                Failures = failures
            };
            return fullTrace;
        }

        try
        {
            var result = CampaignStrategyOptimizer.Search(
                session.Content,
                [CheckpointSearchState.Create(session.Content, plan, checkpoint)],
                new SimulationOptions { StepSeconds = 0.1f, MaximumSimulatedSeconds = 120 },
                new CampaignSearchOptions
                {
                    BaseSeed = plan.BaseSeed,
                    BeamWidth = 2,
                    CandidateCount = 32,
                    MaximumWave = 1,
                    BroadeningRounds = 0,
                    ArtifactDirectory = directory
                },
                null,
                EvaluateCompactTrace);
            var tracePath = result.WaveAttempts.Single().TracePath ??
                            throw new InvalidOperationException("Compact campaign trace path was not recorded.");
            var compact = StrategyArtifactStore.LoadSearchResult(Path.Combine(directory, tracePath), session.Content);
            Check.True(compact.Evaluations == 32 && compact.SuccessfulEvaluations.Count == 2 &&
                       compact.OmittedSuccessfulEvaluations == 2 && compact.Failures.Count == 8 &&
                       compact.OmittedFailures == 20 && compact.CampaignCompletions.Count == 0 &&
                       compact.OmittedCampaignCompletions == 0,
                "campaign persistence retains its beam successes and bounded best-failure set");
            Check.True(compact.SuccessfulEvaluations.Count == compact.RetainedStates.Count &&
                       compact.RetainedStates.All(state => compact.SuccessfulEvaluations.Any(success =>
                           success.State.CheckpointFingerprint == state.CheckpointFingerprint &&
                           success.WavePlan.StableKey == state.Strategy.Waves[^1].StableKey)),
                "every retained beam state keeps its matching full success trace");
            Check.Equal(compact.Evaluations,
                compact.SuccessfulEvaluations.Count + compact.OmittedSuccessfulEvaluations +
                compact.CampaignCompletions.Count + compact.OmittedCampaignCompletions +
                compact.Failures.Count + compact.OmittedFailures,
                "compact campaign trace counters reconcile to the exact evaluation total");
            foreach (var success in compact.SuccessfulEvaluations)
            {
                var original = fullTrace!.SuccessfulEvaluations.Single(candidate =>
                    candidate.State.CheckpointFingerprint == success.State.CheckpointFingerprint &&
                    candidate.WavePlan.StableKey == success.WavePlan.StableKey);
                Check.Equal(JsonSerializer.Serialize(original), JsonSerializer.Serialize(success),
                    "beam-retained success keeps its full simulation and checkpoint data");
            }

            var bestFailure = CampaignStrategyOptimizer.SelectBestFailure(compact.Failures) ??
                              throw new InvalidOperationException("Compact trace omitted every failure.");
            var sourceBestFailure = CampaignStrategyOptimizer.SelectBestFailure(fullTrace!.Failures) ??
                                    throw new InvalidOperationException("Full trace omitted every failure.");
            Check.Equal(JsonSerializer.Serialize(sourceBestFailure), JsonSerializer.Serialize(bestFailure),
                "compact campaign trace keeps the source best failure without reducing its telemetry");
            Check.True(bestFailure.RemainingEnemies.Single().EnemyId == "compact_enemy_0" &&
                       bestFailure.FailureMargin is { UnresolvedArmorAdjustedDurability: 105 },
                "compact campaign trace retains the exact best-failure composition and margin");
            var plate = bestFailure.PulsePlateDeployments.Single();
            Check.True(plate.PlateId == 7 && plate.TriggerCount == 2 && plate.HitCount == 4 &&
                       plate.KillCount == 1 && plate.Damage == 321,
                "compact campaign trace retains best-failure Plate deployment impact");
            var protocol = bestFailure.ProtocolActivations.Single();
            Check.True(protocol.TowerId == 12 && protocol.IsApex && protocol.IsAutonomous &&
                       protocol.TargetMode == TargetMode.Armored && protocol.LiveComposition.Single().EnemyId ==
                       "compact_enemy_0",
                "compact campaign trace retains best-failure Protocol pressure telemetry");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static void CampaignSearchRetryFrontier()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var checkpoint = new GameSession(content, "relay_divide", "bastion", "close_quarters").CaptureSaveGame();
        var plan = new StrategyPlan
        {
            ArtifactId = "campaign-search-defeat-fixture",
            MapId = checkpoint.MapId,
            DifficultyId = checkpoint.DifficultyId,
            ChallengeId = checkpoint.ChallengeId,
            BaseSeed = 4404,
            DefaultStrategy = AutoPlayerStrategy.Adaptive
        };
        var directory = Path.Combine(Path.GetTempPath(), "MaximalBastion.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            var result = CampaignStrategyOptimizer.Search(content,
                [CheckpointSearchState.Create(content, plan, checkpoint)],
                new SimulationOptions
                {
                    HoldBuild = true,
                    StepSeconds = 0.1f,
                    MaximumSimulatedSeconds = 240
                },
                new CampaignSearchOptions
                {
                    BaseSeed = plan.BaseSeed,
                    BeamWidth = 1,
                    CandidateCount = 2,
                    MaximumWave = 1,
                    BroadeningRounds = 1,
                    ArtifactDirectory = directory
                });
            Check.Equal(CampaignSearchStatus.FrontierExhausted, result.Status,
                "campaign search identifies a deterministically exhausted wave");
            Check.Equal(0, result.LastCompletedWave, "exhausted campaign search retains its prior checkpoint wave");
            Check.Equal(2, result.WaveAttempts.Count, "dead frontier triggers one deterministic broadening round");
            Check.Equal(6, result.TotalEvaluations, "broadening evaluates the configured two- then four-plan tranches");
            Check.Equal(1, result.ResumeFrontier.Count, "dead frontier remains available for backtracking or widening");
            Check.Equal(0, result.ResumeFrontier[0].Checkpoint.Waves.CurrentWaveNumber,
                "retry frontier is the state before the blocking wave");
            var failure = result.BestFailure ??
                throw new InvalidOperationException("Exhausted campaign search did not retain its best failure.");
            Check.True(failure.FailureMargin is { TotalArmorAdjustedDurability: > 0 },
                "exhausted campaign search retains exact armor-adjusted failure pressure");
            Check.Equal(failure.FailureMargin!.TotalEnemyCount,
                failure.RemainingEnemies.Sum(enemy => enemy.Count) + failure.QueuedEnemies.Sum(enemy => enemy.Count),
                "campaign best failure retains its exact live and queued composition");
            Check.Equal(2, result.Manifest.NextBroadeningRound,
                "exhausted manifest identifies the next unseen deterministic candidate round");
            var restored = CampaignSearchArtifactStore.LoadFrontier(content, Path.Combine(directory, "campaign-search.json"));
            Check.Equal(result.ResumeFrontier[0].CheckpointFingerprint, restored.Single().CheckpointFingerprint,
                "exhausted manifest restores the retained retry frontier");

            var preferred = plan.Append(new WavePlan
            {
                Wave = 1,
                DecisionSeed = 9001,
                PolicyId = "persisted-retry"
            });
            var deduplicated = CampaignStrategyOptimizer.Search(content,
                [CheckpointSearchState.Create(content, plan, checkpoint)],
                new SimulationOptions
                {
                    HoldBuild = true,
                    StepSeconds = 0.1f,
                    MaximumSimulatedSeconds = 240
                },
                new CampaignSearchOptions
                {
                    BaseSeed = plan.BaseSeed,
                    BeamWidth = 1,
                    CandidateCount = 2,
                    MaximumWave = 1,
                    BroadeningRounds = 1,
                    BacktrackDepth = 0,
                    MaximumRecoveryAttempts = 0,
                    ArtifactDirectory = Path.Combine(directory, "deduplicated")
                },
                preferred);
            Check.Equal(3, deduplicated.WaveAttempts[1].Evaluations,
                "campaign broadening skips the preferred plan already evaluated in an earlier round");
            Check.Equal(5, deduplicated.TotalEvaluations,
                "campaign evaluation identities prevent repeated parent-plan simulations");
            Check.Equal(5, deduplicated.Manifest.EvaluatedConfigurationFingerprints.Count,
                "campaign manifest persists every unique evaluated configuration for resume");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static void CampaignSearchBacktrackRecovery()
    {
        var session = SessionWithWaves(3);
        var checkpoint = session.CaptureSaveGame();
        var plan = new StrategyPlan
        {
            ArtifactId = "campaign-recovery-fixture",
            MapId = checkpoint.MapId,
            DifficultyId = checkpoint.DifficultyId,
            ChallengeId = checkpoint.ChallengeId,
            BaseSeed = 7727,
            DefaultStrategy = AutoPlayerStrategy.Adaptive
        };
        var directory = Path.Combine(Path.GetTempPath(), "MaximalBastion.Tests", Guid.NewGuid().ToString("N"));
        string? greedyWaveOneKey = null;

        CheckpointSearchResult RecoverableDeadEnd(
            GameContent content,
            IReadOnlyList<CheckpointSearchState> parents,
            IReadOnlyList<WavePlan> candidates,
            SimulationOptions options,
            int beamWidth)
        {
            var orderedCandidates = candidates.OrderBy(candidate => candidate.StableKey, StringComparer.Ordinal).ToArray();
            var targetWave = orderedCandidates[0].Wave;
            var successes = new List<CheckpointWaveSuccess>();
            var failures = new List<CheckpointWaveFailure>();
            foreach (var parent in parents.OrderBy(state => state.CheckpointFingerprint, StringComparer.Ordinal))
            {
                var followsGreedyPrefix = targetWave == 2 &&
                                          parent.Strategy.FindWave(1)?.StableKey == greedyWaveOneKey;
                if (followsGreedyPrefix)
                {
                    failures.AddRange(orderedCandidates.Select(candidate => new CheckpointWaveFailure
                    {
                        ParentCheckpointFingerprint = parent.CheckpointFingerprint,
                        WavePlan = candidate,
                        Result = "SyntheticDeadEnd",
                        LivesRemaining = parent.Checkpoint.Economy.Lives,
                        CreditsUnspent = parent.Checkpoint.Economy.Credits,
                        RemainingEnemies = Array.Empty<SimulationRemainingEnemy>(),
                        QueuedEnemies = Array.Empty<SimulationRemainingEnemy>()
                    }));
                    continue;
                }

                var templateRun = HeadlessSimulation.RunWave(
                    content,
                    parent.Checkpoint,
                    options,
                    parent.Strategy,
                    orderedCandidates[0]);
                var templateCheckpoint = templateRun.NextCheckpoint ??
                                         throw new InvalidOperationException("Recovery fixture wave did not advance.");
                if (targetWave == 1) greedyWaveOneKey ??= orderedCandidates[0].StableKey;
                foreach (var candidate in orderedCandidates)
                {
                    var nextCheckpoint = JsonSerializer.Deserialize<SaveGameData>(
                        JsonSerializer.Serialize(templateCheckpoint)) ??
                                         throw new InvalidOperationException("Recovery fixture checkpoint clone failed.");
                    if (targetWave == 1)
                        nextCheckpoint.Economy.Credits = candidate.StableKey == greedyWaveOneKey ? 10_000 : 1;
                    var state = CheckpointSearchState.Create(
                        content,
                        parent.Strategy.Append(candidate),
                        nextCheckpoint);
                    successes.Add(new CheckpointWaveSuccess
                    {
                        ParentCheckpointFingerprint = parent.CheckpointFingerprint,
                        WavePlan = candidate,
                        Simulation = templateRun.Simulation,
                        State = state
                    });
                }
            }

            return new CheckpointSearchResult
            {
                TargetWave = targetWave,
                BeamWidth = beamWidth,
                Evaluations = parents.Count * orderedCandidates.Length,
                SuccessfulEvaluations = successes,
                RetainedStates = CheckpointBeamOptimizer.RankStates(
                    successes.Select(success => success.State),
                    beamWidth),
                CampaignCompletions = Array.Empty<CheckpointCampaignCompletion>(),
                Failures = failures
            };
        }

        try
        {
            var result = CampaignStrategyOptimizer.Search(
                session.Content,
                [CheckpointSearchState.Create(session.Content, plan, checkpoint)],
                new SimulationOptions { StepSeconds = 0.1f, MaximumSimulatedSeconds = 120 },
                new CampaignSearchOptions
                {
                    BaseSeed = plan.BaseSeed,
                    BeamWidth = 1,
                    CandidateCount = 2,
                    MaximumWave = 2,
                    BroadeningRounds = 0,
                    BacktrackDepth = 1,
                    MaximumRecoveryAttempts = 1,
                    ArtifactDirectory = directory
                },
                null,
                RecoverableDeadEnd);

            Check.Equal(CampaignSearchStatus.WaveLimitReached, result.Status,
                "campaign recovery escapes a greedy checkpoint dead end");
            Check.Equal(3, result.WaveAttempts.Count,
                "campaign recovery records the initial layer, dead end, and recovered retry");
            Check.True(result.WaveAttempts[1].SuccessfulEvaluations == 0 &&
                       result.WaveAttempts[2].SuccessfulEvaluations > 0,
                "the recovered alternate succeeds only after the greedy frontier fails");
            Check.Equal(1, result.Manifest.RecoveryAttempts.Count,
                "campaign manifest records the bounded recovery attempt");
            var recovery = result.Manifest.RecoveryAttempts.Single();
            Check.True(recovery.BlockingWave == 2 && recovery.RecoveredWave == 1 && recovery.Depth == 1,
                "campaign recovery identifies the exact blocking and restored layers");
            var recoveredWaveOne = result.FinalStrategy!.FindWave(1) ??
                                   throw new InvalidOperationException("Recovered strategy omitted wave 1.");
            Check.True(recoveredWaveOne.StableKey != greedyWaveOneKey,
                "the recovered strategy replaces the greedy first-wave decision");
            Check.Equal(6, result.TotalEvaluations,
                "campaign recovery evaluates each parent-plan configuration once");
            Check.Equal(result.TotalEvaluations, result.Manifest.EvaluatedConfigurationFingerprints.Count,
                "campaign manifest retains one identity for every unique evaluation");
            Check.True(recovery.FrontierArtifacts.All(artifact =>
                    File.Exists(Path.Combine(directory, artifact.CheckpointPath)) &&
                    File.Exists(Path.Combine(directory, artifact.StrategyPath))),
                "campaign recovery persists its alternate checkpoint frontier");

            var manifestPath = Path.Combine(directory, "campaign-search.json");
            var restoredManifest = CampaignSearchArtifactStore.LoadManifest(manifestPath);
            var restoredFrontier = CampaignSearchArtifactStore.LoadFrontier(session.Content, manifestPath);
            Check.Equal(1, restoredManifest.RecoveryAttempts.Count,
                "campaign recovery history survives manifest round trip");
            var restoredWaveOne = restoredFrontier.Single().Strategy.FindWave(1) ??
                                  throw new InvalidOperationException("Restored strategy omitted wave 1.");
            Check.True(restoredWaveOne.StableKey != greedyWaveOneKey,
                "campaign resume restores the recovered strategy branch");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static void CampaignSearchCompletion()
    {
        var session = SessionWithWaves(1);
        var checkpoint = session.CaptureSaveGame();
        var plan = new StrategyPlan
        {
            ArtifactId = "campaign-completion-fixture",
            MapId = checkpoint.MapId,
            DifficultyId = checkpoint.DifficultyId,
            ChallengeId = checkpoint.ChallengeId,
            BaseSeed = 5150,
            DefaultStrategy = AutoPlayerStrategy.Adaptive
        };
        var directory = Path.Combine(Path.GetTempPath(), "MaximalBastion.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            var result = CampaignStrategyOptimizer.Search(session.Content,
                [CheckpointSearchState.Create(session.Content, plan, checkpoint)],
                new SimulationOptions { StepSeconds = 0.1f, MaximumSimulatedSeconds = 120 },
                new CampaignSearchOptions
                {
                    BaseSeed = plan.BaseSeed,
                    BeamWidth = 2,
                    CandidateCount = 2,
                    MaximumWave = 1,
                    BroadeningRounds = 2,
                    ArtifactDirectory = directory
                });
            Check.Equal(CampaignSearchStatus.CampaignCompleted, result.Status,
                "campaign optimizer captures final-wave completion without an inter-wave checkpoint");
            Check.Equal(1, result.WaveAttempts.Count,
                "campaign completion returns before later configured broadening rounds");
            Check.Equal(1, result.LastCompletedWave, "completed campaign records its final wave");
            Check.True(result.CampaignCompletions.Count > 0 && result.ResumeFrontier.Count == 0,
                "campaign completion is retained separately from resumable checkpoint states");
            Check.Equal(1, result.FinalStrategy!.Waves.Count,
                "campaign completion persists its winning wave decision");
            Check.True(result.Manifest.FinalStrategyPath is { } strategyPath &&
                       File.Exists(Path.Combine(directory, strategyPath)),
                "campaign completion persists its final StrategyPlan artifact");
            var tracePath = result.WaveAttempts.Single().TracePath ??
                            throw new InvalidOperationException("Campaign completion trace was not recorded.");
            var compactTrace = StrategyArtifactStore.LoadSearchResult(Path.Combine(directory, tracePath), session.Content);
            Check.True(compactTrace.CampaignCompletions.Count == 1 &&
                       compactTrace.OmittedCampaignCompletions == result.WaveAttempts.Single().CampaignCompletions - 1,
                "campaign completion traces retain the winning run and count omitted alternatives");
            var retainedCompletion = compactTrace.CampaignCompletions.Single();
            var sourceCompletion = result.CampaignCompletions.Single(completion =>
                completion.ParentCheckpointFingerprint == retainedCompletion.ParentCheckpointFingerprint &&
                completion.WavePlan.StableKey == retainedCompletion.WavePlan.StableKey);
            Check.Equal(JsonSerializer.Serialize(sourceCompletion), JsonSerializer.Serialize(retainedCompletion),
                "compact campaign completion keeps the full winning simulation trace");
            Check.Equal(compactTrace.Evaluations,
                compactTrace.SuccessfulEvaluations.Count + compactTrace.OmittedSuccessfulEvaluations +
                compactTrace.CampaignCompletions.Count + compactTrace.OmittedCampaignCompletions +
                compactTrace.Failures.Count + compactTrace.OmittedFailures,
                "compact completion trace counters reconcile to the exact evaluation total");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static void HeadlessSimulationDeterministic()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        var options = new MaximalBastion.Simulation.SimulationOptions
        {
            Strategy = MaximalBastion.Simulation.AutoPlayerStrategy.Adaptive,
            Seed = 424242,
            MaximumWave = 2,
            MaximumSimulatedSeconds = 240
        };
        var first = MaximalBastion.Simulation.HeadlessSimulation.Run(content, options);
        var second = MaximalBastion.Simulation.HeadlessSimulation.Run(content, options);
        Check.Equal(first.Result, second.Result, "deterministic result");
        Check.Equal(first.WaveReached, second.WaveReached, "deterministic wave");
        Check.Equal(first.LivesRemaining, second.LivesRemaining, "deterministic lives");
        Check.Equal(first.CreditsSpent, second.CreditsSpent, "deterministic spend");
        Check.Equal(first.Towers.Values.Sum(x => x.Purchases), second.Towers.Values.Sum(x => x.Purchases), "deterministic purchases");
        Check.Nearly(first.Towers.Values.Sum(x => x.SupportDamageEquivalent), second.Towers.Values.Sum(x => x.SupportDamageEquivalent), "deterministic support attribution");
        Check.Nearly(first.Towers.Values.Sum(x => x.ExposeDamageEquivalent), second.Towers.Values.Sum(x => x.ExposeDamageEquivalent), "deterministic expose attribution");
        Check.Nearly(first.Towers.Values.Sum(x => x.ArmorBreakDamageEquivalent), second.Towers.Values.Sum(x => x.ArmorBreakDamageEquivalent), "deterministic armor-break attribution");
        Check.Nearly(first.Towers.Values.Sum(x => x.StatusEnemySeconds.Values.Sum()), second.Towers.Values.Sum(x => x.StatusEnemySeconds.Values.Sum()), "deterministic status uptime");
        Check.True(first.WaveReached >= 2, "headless bot reaches requested wave limit");
        Check.Equal("WaveLimit", first.Result, "bounded simulation identifies its configured target");
        Check.True(first.Won, "reaching a configured simulation wave cap counts as a successful run");
        Check.True(!first.CampaignCleared && first.EndlessDepth == 0,
            "short diagnostic runs do not masquerade as campaign or endless clears");
        Check.True(first.Overdrives > 0 && first.ProtocolsEnabled, "default simulation exercises Protocol activations");
        Check.Equal(first.Overdrives, first.ProtocolActivations.Count,
            "Protocol trace accounts for every aggregate activation");
        Check.True(first.ProtocolActivations.Any(activation => !activation.IsApex && !activation.IsAutonomous),
            "headless player manual Protocols are distinguished from automation");
        foreach (var activation in first.ProtocolActivations)
        {
            Check.Equal(activation.LiveEnemyCount,
                activation.LiveComposition.Sum(enemy => enemy.Count),
                "Protocol activation retains its complete live composition");
            Check.Equal(activation.EliteEnemyCount,
                activation.LiveComposition.Where(enemy => enemy.Rank == "Elite").Sum(enemy => enemy.Count),
                "Protocol activation retains Elite pressure");
            Check.Equal(activation.BossEnemyCount,
                activation.LiveComposition.Where(enemy => enemy.Rank == "Boss").Sum(enemy => enemy.Count),
                "Protocol activation retains boss pressure");
            Check.Equal(activation.SignalEnemyCount,
                activation.LiveComposition.Where(enemy => enemy.SignalRole != "None").Sum(enemy => enemy.Count),
                "Protocol activation retains Signal pressure");
            Check.Nearly(activation.LiveArmorAdjustedDurability,
                activation.LiveComposition.Sum(enemy => enemy.ArmorAdjustedDurability),
                "Protocol activation retains armor-adjusted live pressure");
            Check.Nearly(activation.RankedArmorAdjustedDurability,
                activation.LiveComposition.Where(enemy => enemy.Rank != "Standard")
                    .Sum(enemy => enemy.ArmorAdjustedDurability),
                "Protocol activation retains armor-adjusted ranked pressure");
            Check.True(activation.Wave > 0 && activation.ElapsedSeconds >= activation.WaveElapsedSeconds &&
                       activation.LeadProgress is >= 0 and <= 1 && activation.QueuedEnemyCount >= 0 &&
                       !string.IsNullOrWhiteSpace(activation.TowerType),
                "Protocol activation timing, targeting, and pressure fields are bounded");
        }
        Check.True(JsonSerializer.Serialize(first.ProtocolActivations) ==
                   JsonSerializer.Serialize(second.ProtocolActivations),
            "Protocol activation traces are deterministic for a fixed seed");

        var layoutSession = Session();
        Check.True(layoutSession.TryPlaceTower("tower", new Vector2(50, 90)),
            "place final-layout telemetry fixture");
        var layoutSave = layoutSession.CaptureSaveGame();
        var savedTower = layoutSave.Towers.Single();
        savedTower.TargetMode = TargetMode.Armored;
        savedTower.InvestedCredits = 410;
        savedTower.LifetimeDamage = 1200;
        savedTower.LifetimeKills = 17;
        savedTower.LifetimeSupportDamageEquivalent = 80;
        savedTower.LifetimeExposeDamageEquivalent = 60;
        savedTower.LifetimeArmorBreakDamageEquivalent = 40;
        savedTower.LifetimeControlSeconds = 12;
        savedTower.LifetimeExposeSeconds = 8;
        savedTower.LifetimeArmorBreakSeconds = 4;
        var layoutResult = HeadlessSimulation.Run(layoutSession.Content, layoutSave, new SimulationOptions
        {
            MaximumWave = 0,
            MaximumSimulatedSeconds = 1
        });
        var placement = layoutResult.FinalTowers.Single();
        Check.Equal(TargetMode.Armored, placement.TargetMode, "final tower targeting telemetry");
        Check.Equal(410, placement.InvestedCredits, "final tower investment telemetry");
        Check.Nearly(1200, placement.LifetimeDamage, "final tower lifetime damage telemetry");
        Check.Equal(17, placement.LifetimeKills, "final tower lifetime kill telemetry");
        Check.Nearly(80, placement.LifetimeSupportDamageEquivalent, "final tower lifetime support telemetry");
        Check.Nearly(60, placement.LifetimeExposeDamageEquivalent, "final tower lifetime expose telemetry");
        Check.Nearly(40, placement.LifetimeArmorBreakDamageEquivalent,
            "final tower lifetime armor-break telemetry");
        Check.Nearly(12, placement.LifetimeControlSeconds, "final tower lifetime control telemetry");
        Check.Nearly(8, placement.LifetimeExposeSeconds, "final tower lifetime expose-duration telemetry");
        Check.Nearly(4, placement.LifetimeArmorBreakSeconds,
            "final tower lifetime armor-break-duration telemetry");
        Check.Nearly(1380, placement.LifetimeContributionDamage,
            "final tower combines per-instance damage and assist contribution");

        var noProtocols = MaximalBastion.Simulation.HeadlessSimulation.Run(content, new MaximalBastion.Simulation.SimulationOptions
        {
            Strategy = options.Strategy,
            Seed = options.Seed,
            MaximumWave = options.MaximumWave,
            MaximumSimulatedSeconds = options.MaximumSimulatedSeconds,
            UseProtocols = false
        });
        Check.Equal(0, noProtocols.Overdrives, "Protocol-disabled control group records no activations");
        Check.Equal(0, noProtocols.ProtocolActivations.Count,
            "Protocol-disabled control group records an empty activation trace");
        Check.True(!noProtocols.ProtocolsEnabled, "simulation report identifies Protocol-disabled control group");

        var apexSession = SessionWithWave();
        var apexDefinition = apexSession.Content.Towers["tower"];
        apexDefinition.Apex = new TowerApexDefinition
        {
            UpgradeCost = 100,
            DamageMultiplier = 1.2f,
            AttackSpeedMultiplier = 1.2f,
            RangeMultiplier = 1.1f
        };
        apexDefinition.Protocol = new TowerProtocolDefinition
        {
            DisplayName = "Apex telemetry",
            DurationSeconds = 0.2f,
            CooldownSeconds = 0.8f,
            AttackSpeedBonus = 0.25f,
            AutoTriggerCount = 1
        };
        Check.True(apexSession.TryPlaceTower("tower", new Vector2(50, 90)),
            "place Apex Protocol telemetry tower");
        var apexTower = apexSession.Towers.Single();
        Check.True(apexTower.TryUpgrade() && apexTower.TrySpecialize("alpha") && apexTower.TryApexUpgrade(),
            "construct Apex Protocol telemetry tower");
        var apexCheckpoint = apexSession.CaptureSaveGame();
        var apexOptions = new SimulationOptions
        {
            Strategy = AutoPlayerStrategy.Adaptive,
            Seed = 7070,
            MaximumWave = 1,
            MaximumSimulatedSeconds = 120,
            StepSeconds = 0.1f,
            HoldFootprint = true
        };
        var apexFirst = HeadlessSimulation.Run(apexSession.Content, apexCheckpoint, apexOptions);
        var apexRepeat = HeadlessSimulation.Run(apexSession.Content, apexCheckpoint, apexOptions);
        Check.True(apexFirst.ProtocolActivations.Count > 0 &&
                   apexFirst.ProtocolActivations.All(activation => activation.IsApex && activation.IsAutonomous),
            "Apex Protocol events are identified as autonomous activations");
        Check.True(apexFirst.ProtocolActivations.All(activation =>
                activation.TowerId == apexTower.Id && activation.TowerType == apexDefinition.Id &&
                activation.TargetMode == apexTower.TargetMode && activation.LiveEnemyCount > 0),
            "Apex Protocol trace retains tower identity, targeting, and activation pressure");
        Check.True(JsonSerializer.Serialize(apexFirst.ProtocolActivations) ==
                   JsonSerializer.Serialize(apexRepeat.ProtocolActivations),
            "autonomous Apex Protocol traces are deterministic");

        var unattendedDefeat = MaximalBastion.Simulation.HeadlessSimulation.Run(content,
            new MaximalBastion.Simulation.SimulationOptions
            {
                Strategy = options.Strategy,
                Seed = options.Seed,
                MapId = "relay_divide",
                DifficultyId = "bastion",
                ChallengeId = "close_quarters",
                MaximumWave = 1,
                MaximumSimulatedSeconds = 240,
                HoldBuild = true
            });
        Check.Equal("Defeat", unattendedDefeat.Result, "unattended Bastion defense produces a defeat sample");
        Check.True(unattendedDefeat.RemainingEnemyCount + unattendedDefeat.QueuedEnemiesRemaining > 0,
            "simulation defeat telemetry captures the complete unresolved wave");
        Check.True(unattendedDefeat.RemainingEnemies.All(enemy => enemy.CurrentHealth > 0 &&
                                                                enemy.MaxHealth >= enemy.CurrentHealth),
            "simulation defeat telemetry records the health of every surviving group");

        var exactDefeatOptions = new MaximalBastion.Simulation.SimulationOptions
        {
            Strategy = AutoPlayerStrategy.Adaptive,
            Seed = 9191,
            DifficultyId = "bastion",
            ChallengeId = "close_quarters",
            StepSeconds = 0.1f,
            MaximumWave = 3,
            MaximumSimulatedSeconds = 10,
            HoldFootprint = true
        };
        var exactDefeat = HeadlessSimulation.Run(DefeatTelemetryContent(content), exactDefeatOptions);
        var exactRepeat = HeadlessSimulation.Run(DefeatTelemetryContent(content), exactDefeatOptions);
        Check.Equal("Defeat", exactDefeat.Result, "controlled telemetry fixture reaches defeat");
        Check.Equal(0, exactDefeat.EmergencyDeployments,
            "headless player does not take a tactical action after the update that sets defeat");
        Check.Equal(3, exactDefeat.QueuedEnemiesRemaining,
            "queued-enemy count is derived from the complete queued composition");
        Check.Equal(3, exactDefeat.QueuedEnemies.Sum(enemy => enemy.Count),
            "queued composition accounts for every pending spawn");
        Check.Equal(2, exactDefeat.QueuedEnemies.Single(enemy => enemy.SignalRole == "None").Count,
            "queued composition retains ordinary pending enemies");
        Check.Equal(1, exactDefeat.QueuedEnemies.Single(enemy => enemy.SignalRole == "Restorer").Count,
            "queued composition retains the deterministic pending Signal carrier");
        Check.True(exactDefeat.QueuedEnemies.All(enemy => enemy.EnemyId == "armored" &&
                                                        enemy.DisplayName == "armored" &&
                                                        enemy.Rank == "Standard"),
            "queued composition retains enemy identity, display name, and rank");
        Check.Nearly(672, exactDefeat.QueuedHealth, "queued composition retains scaled health");
        Check.Nearly(60, exactDefeat.QueuedShield, "queued composition retains shields");
        Check.Nearly(866.4f, exactDefeat.QueuedArmorAdjustedDurability,
            "queued composition retains armor-adjusted durability");
        var failure = exactDefeat.FailureMargin ??
            throw new InvalidOperationException("Defeat did not produce a normalized failure margin.");
        Check.Equal(1, failure.LiveEnemyCount, "failure margin live count");
        Check.Equal(3, failure.QueuedEnemyCount, "failure margin queued count");
        Check.Nearly(444, failure.LiveArmorAdjustedDurability, "failure margin live durability");
        Check.Nearly(866.4f, failure.QueuedArmorAdjustedDurability, "failure margin queued durability");
        Check.True(failure.FurthestProgress is > 0.97f and < 0.995f,
            "failure margin retains furthest unresolved path progress");
        Check.Nearly(0.8f, failure.RemainingEnemyFraction, "failure margin normalizes unresolved count");
        Check.Nearly(1310.4f / 1754.4f, failure.RemainingArmorAdjustedDurabilityFraction,
            "failure margin normalizes unresolved armor-adjusted durability");
        Check.True(exactDefeat.QueuedEnemies.SequenceEqual(exactRepeat.QueuedEnemies) &&
                   exactDefeat.RemainingEnemies.SequenceEqual(exactRepeat.RemainingEnemies) &&
                   exactDefeat.FailureMargin == exactRepeat.FailureMargin,
            "failure telemetry is deterministic for a fixed seed and checkpoint state");

        var fatalEscape = HeadlessSimulation.Run(FatalEscapeTelemetryContent(content), exactDefeatOptions);
        var fatalRepeat = HeadlessSimulation.Run(FatalEscapeTelemetryContent(content), exactDefeatOptions);
        Check.Equal("Defeat", fatalEscape.Result, "fatal-escape fixture reaches defeat");
        Check.Equal(0, fatalEscape.RemainingEnemyCount, "fatal-escape fixture leaves no live pressure");
        Check.Equal(0, fatalEscape.QueuedEnemiesRemaining, "fatal-escape fixture leaves no queued pressure");
        Check.Equal(3, fatalEscape.EscapedEnemies, "every enemy escaping in the fatal update is resolved");
        Check.True(fatalEscape.EmergencyDeployments == 0 && fatalEscape.CreditsSpent == 0 &&
                   fatalEscape.FinalTowers.Count == 0 && fatalEscape.Overdrives == 0,
            "fatal escape does not permit a post-defeat player action");
        var emptyFailure = fatalEscape.FailureMargin ??
            throw new InvalidOperationException("Fatal escape did not produce a failure margin.");
        var escapedEnemy = fatalEscape.FatalEscapedEnemy ??
            throw new InvalidOperationException("Fatal escape did not retain its escaped enemy.");
        Check.True(emptyFailure.LiveEnemyCount == 0 && emptyFailure.QueuedEnemyCount == 0 &&
                   emptyFailure.TotalEnemyCount == 0 && emptyFailure.FurthestProgress == 0,
            "fatal-frame escapes stay separate from live and queued failure pressure");
        Check.Equal(3, fatalEscape.FatalEscapedEnemies.Count,
            "fatal telemetry retains every same-update escaped enemy");
        Check.True(fatalEscape.FatalEscapedEnemies.Select(enemy => enemy.EnemyId)
                       .SequenceEqual(["fatal_a", "fatal_b", "fatal_c"]),
            "fatal-frame enemy identities retain deterministic escape order");
        Check.Equal(3, emptyFailure.FatalFrameEscapedEnemyCount,
            "failure margin retains the fatal-frame escape count");
        Check.Equal(3, emptyFailure.WaveEnemyCount, "completed fatal wave retains its pressure denominator");
        Check.Equal("fatal_a", escapedEnemy.EnemyId, "fatal escape enemy identity");
        Check.Equal("Elite fatal_a", escapedEnemy.DisplayName, "fatal escape display identity");
        Check.Equal("Elite", escapedEnemy.Rank, "fatal escape rank");
        Check.Equal("Disruptor", escapedEnemy.SignalRole, "fatal escape Signal role");
        Check.Nearly(414.4f, escapedEnemy.CurrentHealth, "fatal escape remaining health");
        Check.Nearly(414.4f, escapedEnemy.MaxHealth, "fatal escape maximum health");
        Check.Nearly(20, escapedEnemy.Shield, "fatal escape remaining shield");
        Check.Nearly(560.52f, escapedEnemy.ArmorAdjustedDurability,
            "fatal escape armor-adjusted durability");
        Check.Nearly(1, escapedEnemy.Progress, "fatal escape path progress");
        Check.Nearly(escapedEnemy.ArmorAdjustedDurability * 3, emptyFailure.WaveArmorAdjustedDurability,
            "fatal escape failure margin retains the completed wave baseline");
        Check.True(emptyFailure.RemainingEnemyFraction == 0 &&
                   emptyFailure.RemainingArmorAdjustedDurabilityFraction == 0,
            "legacy remaining margins continue to describe only live and queued pressure");
        Check.Equal(3, emptyFailure.UnresolvedEnemyCount, "unresolved count includes fatal-frame escapes");
        Check.Nearly(escapedEnemy.ArmorAdjustedDurability * 3,
            emptyFailure.UnresolvedArmorAdjustedDurability,
            "unresolved durability includes every fatal-frame escape");
        Check.Nearly(1, emptyFailure.UnresolvedEnemyFraction,
            "unresolved count fraction includes fatal-frame escapes");
        Check.Nearly(1, emptyFailure.UnresolvedArmorAdjustedDurabilityFraction,
            "unresolved durability fraction includes fatal-frame escapes");
        Check.True(fatalEscape.UnresolvedEnemyCount == 3 &&
                   fatalEscape.UnresolvedArmorAdjustedDurability > 0,
            "run-level unresolved pressure includes fatal-frame escapes");
        Check.True(fatalEscape.FatalEscapedEnemies.SequenceEqual(fatalRepeat.FatalEscapedEnemies) &&
                   fatalEscape.FatalEscapedEnemy == fatalRepeat.FatalEscapedEnemy &&
                   fatalEscape.FailureMargin == fatalRepeat.FailureMargin,
            "fatal escape telemetry is deterministic for a fixed seed and checkpoint state");
    }

    private static void SimulationFootprintHold()
    {
        var session = SessionWithWave();
        Check.True(session.TryPlaceTower("tower", new Vector2(50, 200)), "place footprint test tower");
        var player = new AutoPlayer(session, AutoPlayerStrategy.Adaptive, 42, new SimulationOptions
        {
            HoldFootprint = true
        });

        player.PrepareForWave(session);

        Check.Equal(1, session.Towers.Count, "footprint hold does not add towers");
        Check.Equal(2, session.Towers[0].LevelIndex, "footprint hold still spends on permanent upgrades");
    }

    private static void ExperiencedSaleLimits()
    {
        static SimulationOptions Options(int saleLimit, bool useApexUpgrades = true) => new()
        {
            Strategy = AutoPlayerStrategy.Experienced,
            Seed = 6161,
            UseProtocols = false,
            UseApexUpgrades = useApexUpgrades,
            WavePlan = new WavePlan
            {
                Wave = GameConstants.CampaignWaveCount,
                DecisionSeed = 6161,
                Parameters = new SortedDictionary<string, double>(StringComparer.Ordinal)
                {
                    ["activePlateLimit"] = 1,
                    ["apexCandidate"] = 0,
                    ["apexLimit"] = 1,
                    ["apexWave"] = GameConstants.CampaignWaveCount,
                    ["directPlateLimit"] = 2,
                    ["plateSaleProgress"] = 0.5,
                    ["saleLimit"] = saleLimit
                }
            }
        };

        (GameSession Session, AutoPlayer Player, int ApexTowerId, int FrostTowerId, List<string> Trace) Prepare(
            int saleLimit)
        {
            var session = SaleBehaviorCheckpointSession();
            var apexTowerId = session.Towers.Single(tower => tower.Definition.Id == "apex_candidate").Id;
            var frostTowerId = session.Towers.Single(tower => tower.Definition.Id == "frost_spire").Id;
            var trace = new List<string>();
            session.TowerSold += (tower, value) => trace.Add(
                $"sell:{tower.Id}:{tower.Definition.Id}:{value}:{session.Economy.Credits}");
            session.TowerUpgraded += (tower, cost) => trace.Add(
                $"upgrade:{tower.Id}:{tower.Definition.Id}:{cost}:{tower.IsApex}:{session.Economy.Credits}");
            var options = Options(saleLimit);
            var player = new AutoPlayer(session, options.Strategy, options.Seed, options);
            player.PrepareForWave(session);
            return (session, player, apexTowerId, frostTowerId, trace);
        }

        static string Snapshot(GameSession session, IReadOnlyList<string> trace) => JsonSerializer.Serialize(new
        {
            Trace = trace,
            session.Economy.Credits,
            session.Economy.SaleCreditsRecovered,
            session.EmergencyDirectPurchasesThisWave,
            Towers = session.Towers.OrderBy(tower => tower.Id).Select(tower => new
            {
                tower.Id,
                TowerType = tower.Definition.Id,
                tower.LevelIndex,
                tower.IsApex,
                tower.InvestedCredits
            }),
            Plates = session.EmergencyDefenses.OrderBy(plate => plate.Id).Select(plate => new
            {
                plate.Id,
                plate.ChargesRemaining,
                plate.Position.X,
                plate.Position.Y
            })
        });

        var disabled = Prepare(0);
        var disabledRepeat = Prepare(0);
        Check.True(disabled.Session.Towers.Any(tower => tower.Id == disabled.FrostTowerId) &&
                   !disabled.Session.Towers.Single(tower => tower.Id == disabled.ApexTowerId).IsApex,
            "saleLimit zero preserves the checkpoint Frost and prevents Apex promotion");
        Check.True(disabled.Trace.Count == 0 && disabled.Session.Economy.SaleCreditsRecovered == 0 &&
                   disabled.Session.Economy.Credits == 40,
            "saleLimit zero performs no sale or upgrade transaction");
        Check.Equal(Snapshot(disabled.Session, disabled.Trace), Snapshot(disabledRepeat.Session, disabledRepeat.Trace),
            "saleLimit zero preparation is deterministic");

        var atomic = Prepare(1);
        var atomicRepeat = Prepare(1);
        Check.True(!atomic.Session.Towers.Any(tower => tower.Id == atomic.FrostTowerId) &&
                   atomic.Session.Towers.Single(tower => tower.Id == atomic.ApexTowerId).IsApex,
            "saleLimit one exchanges the checkpoint Frost for the planned Apex");
        Check.True(atomic.Trace.SequenceEqual([
                $"sell:{atomic.FrostTowerId}:frost_spire:60:100",
                $"upgrade:{atomic.ApexTowerId}:apex_candidate:100:True:0"
            ]),
            "saleLimit one records one atomic sale followed immediately by Apex promotion");
        Check.True(atomic.Session.Economy.SaleCreditsRecovered == 60 && atomic.Session.Economy.Credits == 0,
            "atomic Apex funding spends the recovered sale credits exactly");
        Check.Equal(Snapshot(atomic.Session, atomic.Trace), Snapshot(atomicRepeat.Session, atomicRepeat.Trace),
            "saleLimit one preparation is deterministic");

        (GameSession Session, int ReplacementId, List<string> Trace) AdvanceToPlatePressure(bool blockCapacity)
        {
            var prepared = Prepare(2);
            prepared.Session.Economy.AddCredits(100);
            Check.True(prepared.Session.TryPlaceTower("frost_spire", new Vector2(850, 620), selectPlaced: false),
                "place deterministic post-Apex replacement");
            var replacementId = prepared.Session.Towers.Max(tower => tower.Id);
            prepared.Session.Economy.AddCredits(75);
            if (blockCapacity)
            {
                prepared.Session.EmergencyDefenses.Add(new PulsePlateInstance(
                    99,
                    new Vector2(820, 30),
                    prepared.Session.Content.Tactics.EmergencyDefense));
            }

            Check.True(prepared.Session.StartNextWave(), "start final-wave sale-capacity fixture");
            for (var update = 0; update < 30; update++) prepared.Session.Update(0.1f);
            var lead = prepared.Session.Enemies.Single(enemy => !enemy.IsDead && !enemy.HasEscaped);
            var nextPlateCost = prepared.Session.CurrentEmergencyDirectPurchaseCost;
            var requiredCredits = nextPlateCost + 75;
            var replacement = prepared.Session.Towers.Single(tower => tower.Id == replacementId);
            Check.True(lead.PathProgress >= 0.5f && prepared.Session.Economy.Credits >= nextPlateCost &&
                       prepared.Session.Economy.Credits < requiredCredits &&
                       prepared.Session.Economy.Credits + replacement.SellValue >= requiredCredits,
                "replacement sale is otherwise eligible to fund the Plate reserve");
            var reactionOptions = Options(2, useApexUpgrades: false);
            var reactionPlayer = new AutoPlayer(prepared.Session, reactionOptions.Strategy,
                reactionOptions.Seed, reactionOptions);
            reactionPlayer.ReactDuringWave(prepared.Session);
            return (prepared.Session, replacementId, prepared.Trace);
        }

        var blocked = AdvanceToPlatePressure(blockCapacity: true);
        var blockedRepeat = AdvanceToPlatePressure(blockCapacity: true);
        Check.True(blocked.Session.EmergencyDefenses.Count == 1 &&
                   blocked.Session.Towers.Any(tower => tower.Id == blocked.ReplacementId),
            "an active Plate at the configured capacity preserves the replacement tower");
        Check.True(blocked.Trace.Count(entry => entry.StartsWith("sell:", StringComparison.Ordinal)) == 1 &&
                   blocked.Session.Economy.SaleCreditsRecovered == 60 &&
                   blocked.Session.EmergencyDirectPurchasesThisWave == 0,
            "blocked Plate deployment does not consume the remaining sale allowance");
        Check.Equal(Snapshot(blocked.Session, blocked.Trace), Snapshot(blockedRepeat.Session, blockedRepeat.Trace),
            "capacity-blocked sale decisions are deterministic");

        var open = AdvanceToPlatePressure(blockCapacity: false);
        var openRepeat = AdvanceToPlatePressure(blockCapacity: false);
        Check.True(open.Session.EmergencyDefenses.Count == 1 &&
                   !open.Session.Towers.Any(tower => tower.Id == open.ReplacementId),
            "an open Plate slot permits the eligible replacement sale and deployment");
        Check.True(open.Trace.Count(entry => entry.StartsWith("sell:", StringComparison.Ordinal)) == 2 &&
                   open.Session.Economy.SaleCreditsRecovered == 120 &&
                   open.Session.EmergencyDirectPurchasesThisWave == 1,
            "the open-capacity control proves the replacement can fund a direct Plate");
        Check.Equal(Snapshot(open.Session, open.Trace), Snapshot(openRepeat.Session, openRepeat.Trace),
            "open-capacity sale decisions are deterministic");
    }

    private static void PulsePlateDeploymentTelemetry()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var authored = new ContentLoader(root).Load();
        var content = DefeatTelemetryContent(authored);
        var target = Enemy("plate_target", 1_000, 10, 0, 0, 0);
        content.Enemies.Clear();
        content.Enemies.Add(target.Id, target);
        content.Waves.Waves =
        [
            new WaveDefinition
            {
                Number = 3,
                Archetype = "Plate Telemetry",
                Groups =
                [
                    new WaveGroupDefinition { EnemyId = target.Id, Count = 1, SpawnInterval = 0 }
                ]
            }
        ];
        content.Difficulties["bastion"].StartingLives = 2;

        var checkpoint = new GameSession(content, content.Map.Id, "bastion", "close_quarters").CaptureSaveGame();
        checkpoint.Economy.Lives = 1;
        checkpoint.EmergencyInventory = 0;
        var options = new SimulationOptions
        {
            Strategy = AutoPlayerStrategy.Adaptive,
            Seed = 8080,
            DifficultyId = "bastion",
            ChallengeId = "close_quarters",
            StepSeconds = 0.1f,
            MaximumWave = 3,
            MaximumSimulatedSeconds = 2.2f,
            HoldFootprint = true
        };
        var first = HeadlessSimulation.Run(content, checkpoint, options);
        var repeat = HeadlessSimulation.Run(content, checkpoint, options);
        var deployment = first.PulsePlateDeployments.Single();

        Check.Equal(3, deployment.Wave, "Plate deployment records its active wave");
        Check.Equal(1, deployment.PlateId, "Plate deployment records its deterministic identity");
        Check.True(deployment.ElapsedSeconds is >= 0.9f and <= 1.2f &&
                   deployment.WaveElapsedSeconds == deployment.ElapsedSeconds,
            "Plate deployment records run and wave elapsed time");
        Check.True(deployment.DirectPurchase, "Plate deployment distinguishes a direct purchase");
        Check.Equal(content.Tactics.EmergencyDefense.PurchaseCost, deployment.Cost,
            "Plate deployment records the paid direct-purchase cost");
        Check.True(deployment.PathProgress is > 0 and < 1 &&
                   float.IsFinite(deployment.X) && float.IsFinite(deployment.Y),
            "Plate deployment records its projected path position and coordinates");
        Check.True(deployment.LeadProgress > 0 && deployment.LeadProgress < deployment.PathProgress,
            "Plate deployment records lead-enemy progress at the decision point");
        Check.True(deployment.LiveEnemyCount == 1 && deployment.QueuedEnemyCount == 0,
            "Plate deployment records live and queued pressure at the decision point");
        Check.True(deployment.TriggerCount == 0 && deployment.HitCount == 0 &&
                   deployment.KillCount == 0 && deployment.Damage == 0,
            "zero-impact Plate purchases remain explicit in deployment telemetry");
        Check.True(first.PulsePlateDeployments.SequenceEqual(repeat.PulsePlateDeployments),
            "Plate deployment telemetry is deterministic for a fixed checkpoint and seed");
    }

    private static void PlacementRules()
    {
        var authoredContent = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var foundryCorner = new GameSession(authoredContent, "foundry_loop", DifficultyCatalog.DefaultId,
            ChallengeCatalog.DefaultId);
        foundryCorner.BeginPlacement("needle_turret");
        var justPastUpperCorner = new Vector2(321, 451);
        foundryCorner.HandleWorldInput(WorldInput(justPastUpperCorner));
        Check.True(foundryCorner.HasPlacementPreview && foundryCorner.PlacementFailure == PlacementFailure.None,
            "Foundry corner cursor resolves to a legal assisted placement");
        Check.True(foundryCorner.PlacementPreviewPosition.X < 320 && foundryCorner.PlacementPreviewPosition.Y < 450,
            $"Foundry corner assist keeps the preview in the truly nearest upper build zone (resolved {foundryCorner.PlacementPreviewPosition})");
        Check.True(Vector2.Distance(justPastUpperCorner, foundryCorner.PlacementPreviewPosition) < 4,
            "Foundry corner assist chooses the nearest legal point rather than a later-authored zone");

        foundryCorner.Economy.AddCredits(authoredContent.Tactics.Generator.PurchaseCost);
        var nearDeck = new Vector2(81, 200);
        var beyondDeckAssist = new Vector2(83, 200);
        Check.True(foundryCorner.TryResolveTowerPlacement("needle_turret", nearDeck, out var towerDrop) &&
                   foundryCorner.TryResolveChargeForgePlacement(nearDeck, out var forgeDrop) &&
                   towerDrop == forgeDrop && Vector2.Distance(nearDeck, towerDrop) <= 12,
            "tower and Forge placement can correct a near miss at a deck edge");
        Check.True(!foundryCorner.TryResolveTowerPlacement("needle_turret", beyondDeckAssist, out _) &&
                   !foundryCorner.TryResolveChargeForgePlacement(beyondDeckAssist, out _),
            "tower and Forge placement stop assisting more than twelve logical pixels outside a deck");

        var session = Session();
        Check.Equal(PlacementFailure.BlocksPath, session.ValidatePlacement("tower", new Vector2(50, 78)), "path rejection");
        Check.Equal(PlacementFailure.OutsideBuildableRegion, session.ValidatePlacement("tower", new Vector2(700, 500)), "buildable rejection");
        Check.Equal(PlacementFailure.None, session.ValidatePlacement("tower", new Vector2(50, 200)), "valid placement");
        Check.True(session.TryPlaceTower("tower", new Vector2(50, 200)), "place tower");
        Check.Equal(1, session.Towers.Count, "tower count");
        Check.Equal(PlacementFailure.OverlapsTower, session.ValidatePlacement("tower", new Vector2(75, 200)), "overlap rejection");
        session.BeginPlacement("tower");
        var nearGap = new Vector2(81, 200);
        session.HandleWorldInput(WorldInput(nearGap));
        Check.True(session.HasPlacementPreview && session.PlacementFailure == PlacementFailure.None,
            "tower cursor overlapping a defense resolves to a nearby legal preview");
        Check.True(Vector2.Distance(session.Towers[0].Position, session.PlacementPreviewPosition) >=
                   GameConstants.TowerMinimumGap,
            "assisted tower preview respects the authored minimum gap");
        var snappedPosition = session.PlacementPreviewPosition;
        var placementCommands = new List<GameCommand>();
        session.HandleWorldInput(WorldInput(nearGap) with { LeftPressed = true }, placementCommands.Add, 2);
        Check.Equal(1, placementCommands.Count, "assisted tower click emits one network command");
        Check.Nearly(snappedPosition.X, placementCommands[0].X,
            "network tower command uses the visible snapped x position");
        Check.Nearly(snappedPosition.Y, placementCommands[0].Y,
            "network tower command uses the visible snapped y position");
        session.BeginPlacement("tower");
        session.HandleWorldInput(WorldInput(new Vector2(500, 500)));
        Check.True(!session.HasPlacementPreview,
            "cursor far from authored build zones has no legal drop position");
        Check.True(session.PlacementFailure != PlacementFailure.None,
            "cursor far from authored build zones retains an actionable placement failure");
        session.CancelPlacement();
        session.HandleWorldInput(WorldInput(new Vector2(50, 200)) with { LeftPressed = true });
        Check.True(ReferenceEquals(session.Towers[0], session.SelectedTower), "battlefield click selects tower");
        session.HandleWorldInput(WorldInput(new Vector2(-20, 200)) with { LeftPressed = true, IsMouseOverLogicalCanvas = false });
        Check.True(ReferenceEquals(session.Towers[0], session.SelectedTower), "letterbox click does not clear field selection");
        session.HandleInspectionInput(WorldInput(new Vector2(50, GameConstants.LogicalHeight + 20)) with
            { LeftPressed = true, IsMouseOverLogicalCanvas = false });
        Check.True(ReferenceEquals(session.Towers[0], session.SelectedTower), "inspection ignores clicks below the logical canvas");
    }

    private static void WaveFinalGroup()
    {
        var session = SessionWithWave();
        Check.True(session.StartNextWave(), "start test wave");
        session.StepFixed();
        Check.Equal(1, session.Enemies.Count, "final group spawned");
        session.StepFixed();
        Check.Equal(1, session.Enemies.Count, "final group remains active");
    }

    private static void EndlessWaveContinuation()
    {
        var session = SessionWithWave();
        Check.True(session.StartNextWave(), "start campaign finale");
        ResolveSingleEnemyWave(session);
        Check.True(session.IsVictory, "authored campaign still ends in victory");
        Check.True(!session.CanStartWave, "endless waves require an explicit continue choice");

        var frozenTime = session.Statistics.SimulatedSeconds;
        Check.True(session.BeginEndlessMode(), "victory can continue into endless mode");
        Check.True(!session.IsVictory && session.IsEndlessMode, "continue resumes the live session");
        Check.True(session.CanStartWave, "first endless wave is available during cooldown");
        Check.Equal(2, session.Waves.NextWave!.Number, "endless numbering follows the authored campaign");
        Check.True(session.Waves.NextWave.HealthMultiplier > 1f, "endless health pressure rises immediately");
        session.Update(0.1f);
        Check.True(session.Statistics.SimulatedSeconds > frozenTime, "battlefield simulation cools down after continuing");

        var save = session.CaptureSaveGame();
        Check.True(save.Waves.EndlessModeEnabled, "checkpoint records endless mode");
        var restored = GameSession.RestoreSaveGame(session.Content, save);
        Check.True(restored.IsEndlessMode && restored.CanStartWave, "checkpoint restores endless intermission");
        Check.Equal(2, restored.Waves.NextWave!.Number, "restored checkpoint regenerates the same next wave");

        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        var authoredManager = new WaveManager(content.Waves.Waves);
        authoredManager.RestoreSaveData(new WaveSaveData
        {
            CurrentWaveNumber = GameConstants.ApexUnlockWave - 1
        });
        Check.True(authoredManager.CanStartNextWave, "the final campaign act follows wave 20 directly");
        Check.Equal(21, authoredManager.NextWave!.Number, "the final campaign act begins with authored wave 21");
        Check.Equal(30, authoredManager.GetAuthoredWave(30)!.Number, "the campaign finale remains authored");
        authoredManager.RestoreSaveData(new WaveSaveData
        {
            CurrentWaveNumber = GameConstants.CampaignWaveCount,
            IsFinalWaveCleared = true
        });
        Check.True(authoredManager.EnableEndlessMode(), "completed campaign can enter generated Endless");
        Check.Equal(GameConstants.GeneratedEndlessStartWave, authoredManager.NextWave!.Number,
            "generated Endless begins after all authored waves");

        var anchor = content.Waves.Waves[^1];
        var wave31 = EndlessWaveGenerator.Create(31, 30, anchor);
        var wave35 = EndlessWaveGenerator.Create(35, 30, anchor);
        Check.True(wave35.HealthMultiplier > wave31.HealthMultiplier, "endless health scaling is monotonic");
        Check.True(wave35.Groups.Any(group => group.Rank == "Boss"), "boss returns every fifth endless wave");
        Check.True(wave31.Groups.All(group => group.Rank != "Boss"), "ordinary endless waves do not spam bosses");
        Check.True(Enumerable.Range(126, 5).Select(number => EndlessWaveGenerator.Create(number, 30, anchor))
            .Max(wave => wave.Groups.Sum(group => group.Count)) < 250, "endless roster growth remains performance bounded across every theme");
        var extreme = EndlessWaveGenerator.Create(int.MaxValue, 30, anchor);
        Check.True(float.IsFinite(extreme.HealthMultiplier) && float.IsFinite(extreme.SpeedMultiplier) &&
            extreme.Groups.Sum(group => group.Count) < 250,
            "extreme endless generation remains finite and density bounded");
        var terminalManager = new WaveManager(content.Waves.Waves);
        terminalManager.RestoreSaveData(new WaveSaveData
        {
            CurrentWaveNumber = int.MaxValue,
            IsFinalWaveCleared = true,
            EndlessModeEnabled = true
        });
        Check.True(!terminalManager.CanStartNextWave && terminalManager.NextWave is null,
            "maximum representable wave stops cleanly instead of overflowing negative");
        Check.Equal(JsonSerializer.Serialize(wave35), JsonSerializer.Serialize(EndlessWaveGenerator.Create(35, 30, anchor)),
            "endless generation is deterministic");

        var mapEndlessSignatures = new HashSet<string>(StringComparer.Ordinal);
        foreach (var map in content.Maps.Values)
        {
            var mapWaves = content.WaveSets[map.WaveSet].Waves;
            var mapAnchor = mapWaves[^1];
            var generated = EndlessWaveGenerator.Create(mapWaves.Count + 1, mapWaves.Count, mapAnchor);
            Check.True(generated.HealthMultiplier > mapAnchor.HealthMultiplier, $"{map.Id} endless health rises from its own finale");
            Check.True(generated.Groups.Select(group => group.EnemyId).Distinct(StringComparer.OrdinalIgnoreCase)
                .All(enemyId => mapAnchor.Groups.Any(group => group.EnemyId.Equals(enemyId, StringComparison.OrdinalIgnoreCase))),
                $"{map.Id} endless roster inherits authored arena contacts");
            mapEndlessSignatures.Add(string.Join('|', generated.Groups.Select(group =>
                $"{group.EnemyId}:{group.Rank}:{group.Count}:{group.SpawnInterval:0.000}")));
        }
        Check.Equal(content.Maps.Count, mapEndlessSignatures.Count,
            "each authored arena retains a distinct first endless formation");

        var mirroredHost = SessionWithWave();
        var mirroredClient = SessionWithWave();
        Check.True(mirroredHost.StartNextWave() && mirroredClient.StartNextWave(), "start mirrored finales");
        ResolveSingleEnemyWave(mirroredHost);
        ResolveSingleEnemyWave(mirroredClient);
        var command = new GameCommand { Sequence = 1, ClientRequestId = 1, PlayerId = 2, Type = GameCommandType.ContinueEndless };
        var hostRunner = new DeterministicSessionRunner(mirroredHost);
        var clientRunner = new DeterministicSessionRunner(mirroredClient);
        Check.True(hostRunner.Schedule(0, command) && clientRunner.Schedule(0, command), "schedule mirrored co-op continuation");
        hostRunner.RunTicks(1);
        clientRunner.RunTicks(1);
        Check.True(mirroredHost.IsEndlessMode && !mirroredHost.IsVictory, "co-op continuation command resumes the match");
        Check.Equal(SessionChecksum.Compute(mirroredHost, hostRunner.Tick), SessionChecksum.Compute(mirroredClient, clientRunner.Tick),
            "co-op endless continuation remains synchronized");
    }

    private static void EarlyWaveCallReward()
    {
        var session = SessionWithWaves(3);
        Check.True(session.StartNextWave(), "start first wave");
        Check.Equal(0, session.Economy.EarlyStartCreditsEarned, "first wave has no early reward");
        Check.True(session.AnnouncementTitle is null && session.AnnouncementSubtitle is null && session.AnnouncementRemaining == 0,
            "the first wave starts without a battlefield announcement");
        ResolveSingleEnemyWave(session);
        Check.True(session.IntermissionRemaining > 0, "intermission begins");
        Check.True(session.StartNextWave(), "call second wave early");
        Check.Equal(GameConstants.EarlyStartBonus, session.Economy.EarlyStartCreditsEarned, "early call reward");
        Check.True(session.AnnouncementTitle is null && session.AnnouncementSubtitle is null && session.AnnouncementRemaining == 0,
            "an early wave clears the completion announcement without adding a wave-start banner");
        ResolveSingleEnemyWave(session);
        for (var index = 0; index < 101; index++) session.Update(0.1f);
        Check.True(session.StartNextWave(), "start third wave after waiting");
        Check.Equal(GameConstants.EarlyStartBonus, session.Economy.EarlyStartCreditsEarned, "waiting forfeits extra reward");
        Check.True(session.AnnouncementTitle is null && session.AnnouncementSubtitle is null && session.AnnouncementRemaining == 0,
            "a normally started wave has no battlefield announcement");

        var lockedBonus = SessionWithWaves(2);
        Check.True(lockedBonus.StartNextWave(), "start co-op bonus setup wave");
        ResolveSingleEnemyWave(lockedBonus);
        var lockedReady = new CoOpWaveReadyCoordinator();
        Check.True(lockedReady.RegisterReady(1, true, true), "first co-op player readies during timer");
        Check.True(lockedReady.RegisterReady(2, true, true), "second co-op player readies during timer");
        for (var index = 0; index < 101; index++) lockedBonus.Update(0.1f);
        Check.True(lockedBonus.StartNextWave(lockedReady.EarlyBonusQueued), "delayed network command starts locked early wave");
        Check.Equal(GameConstants.EarlyStartBonus, lockedBonus.Economy.EarlyStartCreditsEarned,
            "network input delay cannot erase a bonus locked by both ready players");

        var expiredBonus = SessionWithWaves(2);
        Check.True(expiredBonus.StartNextWave(), "start expired bonus setup wave");
        ResolveSingleEnemyWave(expiredBonus);
        var expiredReady = new CoOpWaveReadyCoordinator();
        Check.True(expiredReady.RegisterReady(1, true, true), "first player readies before expiration");
        for (var index = 0; index < 101; index++) expiredBonus.Update(0.1f);
        Check.True(expiredReady.RegisterReady(2, true, false), "second player readies after expiration");
        Check.True(expiredBonus.StartNextWave(expiredReady.EarlyBonusQueued), "late co-op readiness still starts wave");
        Check.Equal(0, expiredBonus.Economy.EarlyStartCreditsEarned,
            "one early ready cannot preserve the bonus after the second player waits too long");

        var automatic = SessionWithWaves(3);
        Check.True(!automatic.TryAutoStartNextWave(true, 0), "auto-start preserves manual opening setup");
        Check.True(automatic.StartNextWave(), "start instant auto-start setup wave");
        ResolveSingleEnemyWave(automatic);
        Check.Equal("AUTO STARTING", UIManager.SoloWaveButtonLabel(automatic, true, 0),
            "HUD exposes an instant automatic call");
        Check.True(automatic.TryAutoStartNextWave(true, 0), "zero-second auto-start launches immediately");
        Check.Equal(GameConstants.EarlyStartBonus, automatic.Economy.EarlyStartCreditsEarned,
            "instant automatic calls earn the normal early reward");

        var shortAutomatic = SessionWithWaves(2);
        Check.True(shortAutomatic.StartNextWave(), "start short auto-start setup wave");
        ResolveSingleEnemyWave(shortAutomatic);
        Check.True(UIManager.SoloWaveButtonLabel(shortAutomatic, true, 3).StartsWith("AUTO 3s", StringComparison.Ordinal),
            "HUD exposes the configured automatic countdown");
        for (var index = 0; index < 20; index++) shortAutomatic.Update(0.1f);
        Check.True(!shortAutomatic.TryAutoStartNextWave(true, 3), "short cadence waits for its configured break");
        for (var index = 0; index < 11; index++) shortAutomatic.Update(0.1f);
        Check.True(shortAutomatic.TryAutoStartNextWave(true, 3), "short cadence launches after three seconds");
        Check.Equal(GameConstants.EarlyStartBonus, shortAutomatic.Economy.EarlyStartCreditsEarned,
            "short automatic calls retain the early reward");

        var fullBreakAutomatic = SessionWithWaves(2);
        Check.True(fullBreakAutomatic.StartNextWave(), "start full-break auto-start setup wave");
        ResolveSingleEnemyWave(fullBreakAutomatic);
        for (var index = 0; index < 101; index++) fullBreakAutomatic.Update(0.1f);
        Check.True(fullBreakAutomatic.TryAutoStartNextWave(true, 10), "full-break cadence launches after intermission");
        Check.Equal(GameConstants.EarlyStartBonus, fullBreakAutomatic.Economy.EarlyStartCreditsEarned,
            "a configured full-break cadence earns the advance-commitment reward");

        var automaticCoOp = SessionWithWaves(2);
        Check.True(automaticCoOp.StartNextWave(), "start co-op auto-start guard setup wave");
        ResolveSingleEnemyWave(automaticCoOp);
        for (var index = 0; index < 101; index++) automaticCoOp.Update(0.1f);
        automaticCoOp.ConfigureCoOp(1);
        Check.True(!automaticCoOp.TryAutoStartNextWave(true),
            "a local setting cannot bypass shared co-op wave readiness");

        var pausedCountdown = SessionWithWaves(2);
        pausedCountdown.ConfigureCoOp(1);
        Check.True(pausedCountdown.StartNextWave(), "start shared-pause countdown setup wave");
        ResolveSingleEnemyWave(pausedCountdown);
        pausedCountdown.SetSpeed(2);
        var countdownBeforePause = pausedCountdown.IntermissionRemaining;
        var simulatedBeforePause = pausedCountdown.Statistics.SimulatedSeconds;
        var pausedReady = new CoOpWaveReadyCoordinator();
        Check.True(pausedReady.RegisterReady(1, true, true), "first player readies before shared pause");
        Check.True(pausedCountdown.SetCoOpPaused(true, 1), "pause during early-call countdown");
        var pausedState = pausedCountdown.CaptureCoOpState(0, pausedReady.ReadyMask, false);
        var mirroredCountdown = GameSession.RestoreCoOpState(pausedCountdown.Content, pausedState, 2);
        var pausedHostRunner = new DeterministicSessionRunner(pausedCountdown);
        var pausedPeerRunner = new DeterministicSessionRunner(mirroredCountdown);
        var pausedChecksum = SessionChecksum.Compute(pausedCountdown, 0);
        pausedHostRunner.RunTicks(720);
        pausedPeerRunner.RunTicks(720);
        Check.Nearly(countdownBeforePause, pausedCountdown.IntermissionRemaining,
            "shared pause preserves the early-call deadline beyond a full intermission");
        Check.Nearly(simulatedBeforePause, pausedCountdown.Statistics.SimulatedSeconds,
            "shared pause freezes scored simulation time");
        Check.Equal(pausedChecksum, SessionChecksum.Compute(pausedCountdown, 0),
            "paused deterministic ticks do not mutate authoritative countdown state");
        Check.Equal(SessionChecksum.Compute(pausedCountdown, pausedHostRunner.Tick),
            SessionChecksum.Compute(mirroredCountdown, pausedPeerRunner.Tick),
            "a reconnected peer preserves the same paused countdown and checksum");
        var resume = new GameCommand { Sequence = 1, PlayerId = 2, Type = GameCommandType.SetPaused, Paused = false };
        Check.True(pausedHostRunner.Schedule(pausedHostRunner.Tick, resume) &&
                   pausedPeerRunner.Schedule(pausedPeerRunner.Tick, resume), "schedule mirrored countdown resume");
        pausedHostRunner.RunTicks(30);
        pausedPeerRunner.RunTicks(30);
        Check.Nearly(countdownBeforePause - 1, pausedCountdown.IntermissionRemaining,
            "resumed countdown advances one second in half a second at double speed without catch-up");
        Check.True(pausedReady.RegisterReady(2, pausedCountdown.CanStartWave, pausedCountdown.IntermissionRemaining > 0),
            "second player can ready after the preserved countdown resumes");
        Check.True(pausedReady.EarlyBonusQueued, "pause preserves the second player's early-call eligibility");
        Check.True(pausedCountdown.StartNextWave(pausedReady.EarlyBonusQueued) &&
                   mirroredCountdown.StartNextWave(pausedReady.EarlyBonusQueued), "mirrored ready calls start the next wave");
        Check.Equal(GameConstants.EarlyStartBonus, pausedCountdown.Economy.EarlyStartCreditsEarned,
            "the preserved early-call window awards the bonus once");
        Check.Equal(SessionChecksum.Compute(pausedCountdown, pausedHostRunner.Tick),
            SessionChecksum.Compute(mirroredCountdown, pausedPeerRunner.Tick), "resume and early reward remain synchronized");

        var queuedDuringPause = SessionWithWaves(2);
        queuedDuringPause.ConfigureCoOp(1);
        Check.True(queuedDuringPause.StartNextWave(), "start queued-ready pause setup wave");
        ResolveSingleEnemyWave(queuedDuringPause);
        Check.True(queuedDuringPause.SetCoOpPaused(true), "pause before a committed wave command arrives");
        Check.True(GameCommandProcessor.Apply(queuedDuringPause, new GameCommand
        {
            PlayerId = 1, Type = GameCommandType.StartWave, EarlyStartEligible = true
        }).Accepted, "a wave call committed before pause may enter the shared state");
        var queuedSimulationTime = queuedDuringPause.Statistics.SimulatedSeconds;
        queuedDuringPause.Update(1);
        Check.True(queuedDuringPause.CurrentWave == 2 && queuedDuringPause.Enemies.Count == 0,
            "a committed wave stays unspawned while shared pause is active");
        Check.Nearly(queuedSimulationTime, queuedDuringPause.Statistics.SimulatedSeconds,
            "committed wave entry does not resume paused simulation");
        Check.Equal(GameConstants.EarlyStartBonus, queuedDuringPause.Economy.EarlyStartCreditsEarned,
            "the committed wave retains its locked early bonus");
        Check.True(queuedDuringPause.SetCoOpPaused(false), "resume the committed wave");
        queuedDuringPause.StepFixed();
        Check.Equal(1, queuedDuringPause.Enemies.Count, "the committed wave starts spawning only after resume");
    }

    private static void ResolveSingleEnemyWave(GameSession session)
    {
        session.StepFixed();
        Check.Equal(1, session.Enemies.Count, "single enemy spawned");
        session.DamageResolver.Apply(session.Enemies[0], new DamagePayload { Damage = 10_000 });
        session.StepFixed();
    }

    private static void MixedWaveComposition()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        var tier = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["t1_crawler"] = 1,
            ["t2_runner"] = 2,
            ["t3_brute"] = 3,
            ["t4_aegis"] = 4,
            ["t5_regenerator"] = 5
        };
        foreach (var wave in content.Waves.Waves.Take(GameConstants.ApexUnlockWave - 1).Skip(2))
        {
            var order = wave.Groups.Select(x => tier[x.EnemyId]).ToArray();
            Check.True(order.Zip(order.Skip(1)).Any(pair => pair.First > pair.Second), $"wave {wave.Number} returns to a lower tier");
            Check.True(!string.IsNullOrWhiteSpace(wave.Archetype), $"wave {wave.Number} archetype");
            Check.True(!string.IsNullOrWhiteSpace(wave.Briefing), $"wave {wave.Number} briefing");
        }
        Check.True(content.Waves.Waves.Skip(GameConstants.ApexUnlockWave - 1).All(wave =>
                !string.IsNullOrWhiteSpace(wave.Archetype) && !string.IsNullOrWhiteSpace(wave.Briefing)),
            "final campaign waves retain authored identities and briefings");
        Check.True(content.Waves.Waves.Select(x => x.Archetype).Distinct(StringComparer.OrdinalIgnoreCase).Count() >= 15, "authored wave identities");
        var intel = MaximalBastion.Waves.WaveIntel.Analyze(content.Waves.Waves[13], content.Enemies);
        Check.True(intel.Threats.Contains("REGEN"), "regenerator warning");
        Check.True(intel.Threats.Contains("ARMOR"), "armor warning");
        var bossIntel = MaximalBastion.Waves.WaveIntel.Analyze(content.Waves.Waves[19], content.Enemies);
        Check.True(bossIntel.Threats.Contains("BOSS"), "boss warning");
        Check.Equal("BOSS", bossIntel.Threats[0], "boss warning has priority");
    }

    private static void FinalCampaignActPressureCurve()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        var bastion = content.Difficulties["bastion"];
        foreach (var map in content.Maps.Values)
        {
            var waves = content.WaveSets[map.WaveSet].Waves;
            var pressure = waves.Select(wave => WavePressureAnalysis.Analyze(
                wave, content.Enemies, bastion.EnemyHealthMultiplier, bastion.EnemySpeedMultiplier)).ToArray();
            Check.True(pressure.All(metric => metric.EnemyCount > 0 && metric.TotalDurability > 0 &&
                                              metric.ArmorAdjustedDemand >= metric.TotalDurability &&
                                              metric.PeakPacedDemand > 0 && metric.TotalCredits > 0),
                $"{map.Id} campaign pressure is measurable across the complete wave arc");

            for (var index = GameConstants.ApexUnlockWave - 1; index < pressure.Length; index++)
            {
                Check.True(pressure[index].ArmorAdjustedDemand <= pressure[index - 1].ArmorAdjustedDemand * 1.30f,
                    $"{map.Id} wave {waves[index].Number} avoids an abrupt total-demand cliff");
                Check.True(pressure[index].PeakPacedDemand <= pressure[index - 1].PeakPacedDemand * 1.85f,
                    $"{map.Id} wave {waves[index].Number} avoids an unbounded concentrated-demand cliff");
            }

            Check.True(pressure[GameConstants.CampaignWaveCount - 1].ArmorAdjustedDemand >=
                       pressure[GameConstants.ApexUnlockWave - 2].ArmorAdjustedDemand * 2.60f,
                $"{map.Id} final capstone substantially exceeds the wave-20 boss");
        }

        var surgeMap = content.Maps["relay_divide"];
        var surgeWaves = content.WaveSets[surgeMap.WaveSet].Waves;
        var surgePressure = surgeWaves.Select(wave => WavePressureAnalysis.Analyze(
            wave, content.Enemies, bastion.EnemyHealthMultiplier, bastion.EnemySpeedMultiplier)).ToArray();
        var wave27 = surgePressure[26];
        var wave28 = surgePressure[27];
        var wave29 = surgePressure[28];
        var wave30 = surgePressure[29];
        Check.True(wave28.ArmorAdjustedDemand >= wave27.ArmorAdjustedDemand * 1.04f &&
                   wave28.ArmorAdjustedDemand <= wave27.ArmorAdjustedDemand * 1.07f,
            "Surge wave 28 sustains a modest total-demand increase through its concentrated burst");
        Check.True(wave28.PeakPacedDemand >= wave27.PeakPacedDemand * 1.05f &&
                   wave28.PeakPacedDemand <= wave27.PeakPacedDemand * 1.18f,
            "Surge wave 28 remains a controlled concentration test");
        Check.True(wave29.ArmorAdjustedDemand >= wave28.ArmorAdjustedDemand * 1.04f &&
                   wave29.ArmorAdjustedDemand <= wave28.ArmorAdjustedDemand * 1.07f,
            "Surge wave 29 continues the total-demand rise without recreating the previous cliff");
        Check.True(wave30.ArmorAdjustedDemand >= wave29.ArmorAdjustedDemand * 1.04f &&
                   wave30.ArmorAdjustedDemand <= wave29.ArmorAdjustedDemand * 1.07f,
            "Surge wave 30 is a distinct but bounded capstone");
        Check.True(wave30.PeakPacedDemand <= wave29.PeakPacedDemand * 1.18f,
            "Surge wave 30 keeps its boss pressure within the late-defense throughput envelope");

        var cumulativeCredits = surgeMap.StartingCredits;
        var previousDemandPerCredit = 0f;
        for (var index = 0; index < surgePressure.Length; index++)
        {
            cumulativeCredits += surgePressure[index].TotalCredits;
            var demandPerCredit = surgePressure[index].ArmorAdjustedDemand / Math.Max(1, cumulativeCredits);
            if (index >= GameConstants.QuarterIncomeStartWave - 1 && previousDemandPerCredit > 0)
                Check.True(demandPerCredit <= previousDemandPerCredit * 1.15f,
                    $"Surge wave {surgeWaves[index].Number} pressure respects the quarter-income defense budget");
            previousDemandPerCredit = demandPerCredit;
        }
    }

    private static void ArcRelayChain()
    {
        var path = new PathRuntime(new[] { Point(0, 0), Point(1000, 0) });
        var towerDefinition = new TowerDefinition
        {
            Id = "arc_relay",
            DisplayName = "Arc Relay",
            PurchaseCost = 1,
            Behavior = "chain",
            Levels = new List<TowerLevelDefinition>
            {
                new() { Range = 200, Damage = 20, AttacksPerSecond = 1, ChainCount = 2, ChainDamage = 10, ChainRange = 90 }
            }
        };
        var enemyDefinition = Enemy("chain_target", 100, 10, 1, 0, 0);
        var session = new GameSession(new GameContent
        {
            Towers = new Dictionary<string, TowerDefinition> { [towerDefinition.Id] = towerDefinition },
            Enemies = new Dictionary<string, EnemyDefinition> { [enemyDefinition.Id] = enemyDefinition },
            Map = new MapDefinition { Id = "chain", Path = new List<PointData> { Point(0, 0), Point(1000, 0) }, Background = new BackgroundData() },
            Waves = new WaveSetDefinition { Waves = new List<WaveDefinition>() }
        });
        var tower = new TowerInstance(1, towerDefinition, new Vector2(100, 0));
        session.Towers.Add(tower);
        var first = new EnemyInstance(1, enemyDefinition, path, 1, 1);
        var second = new EnemyInstance(2, enemyDefinition, path, 1, 1);
        var third = new EnemyInstance(3, enemyDefinition, path, 1, 1);
        var outOfRange = new EnemyInstance(4, enemyDefinition, path, 1, 1);
        second.UpdateMovement(5, path); // x = 50
        third.UpdateMovement(10, path); // x = 100
        outOfRange.UpdateMovement(30, path); // x = 300, outside the second hop
        third.StatusEffects.Apply(new StatusApplication { Type = StatusType.Slow, Duration = 2, Magnitude = 0.3f, SourceId = 99 });
        session.Enemies.AddRange(new[] { first, second, third, outOfRange });

        // The public runtime uses path positions, so use a compact path and select the first target
        // as the origin for the chain. The important regression is that each hop is unique and capped.
        var behavior = TowerBehaviorRegistry.Create("chain");
        behavior.Attack(new TowerInstanceContext { Tower = tower, Target = first, Session = session });

        Check.Nearly(80, first.Health, "chain primary damage");
        Check.Nearly(90, second.Health, "chain first hop");
        Check.Nearly(90f, third.Health, "chain damage is independent of slow status");
        Check.Nearly(100, outOfRange.Health, "chain range limit");
        Check.Nearly(40f, 400 - first.Health - second.Health - third.Health - outOfRange.Health, "chain damage is bounded");
        Check.Equal(3, session.Effects.Effects.Count(x => x.Kind == EffectKind.Beam), "primary plus two chain beams");
    }

    private static void TowerAttackAppearanceLifecycle()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        foreach (var definition in content.Towers.Values.Where(tower => tower.Behavior != "aura"))
        for (var stage = 1; stage <= 4; stage++)
        {
            var session = Session();
            var tower = new TowerInstance(9, definition, new Vector2(100, 100));
            if (stage >= 2) Check.True(tower.TryChooseDoctrine(definition.Tier2Doctrines[0].Id), "prepare tier two appearance");
            if (stage >= 3) Check.True(tower.TrySpecialize(definition.Specializations[0].Id), "prepare tier three appearance");
            if (stage == 4) Check.True(tower.TryApexUpgrade(), "prepare Apex appearance");
            session.Towers.Add(tower);
            var enemy = Enemy("appearance_target", 1_000_000, 10, 1, 0, 0);
            for (var index = 0; index < 3; index++)
            {
                var target = new EnemyInstance(index + 1, enemy, session.Map.Path, 1, 1);
                target.UpdateMovement(10 + index, session.Map.Path);
                session.Enemies.Add(target);
            }
            var expected = new AttackAppearance(definition.Id, Math.Min(stage, 3), stage == 4);
            TowerBehaviorRegistry.Create(definition.Behavior).Attack(new TowerInstanceContext
            {
                Tower = tower, Target = session.Enemies[0], Session = session
            });
            var projectiles = session.Projectiles.Projectiles.ToArray();
            var beams = session.Effects.Effects.Where(effect => effect.Kind == EffectKind.Beam).ToArray();
            Check.True(projectiles.Length + beams.Length > 0, $"{definition.Id} stage {stage} emits an attack");
            foreach (var projectile in projectiles)
                Check.Equal(expected, projectile.Appearance, "projectile captures the firing tier");
            foreach (var beam in beams)
                Check.Equal(expected, beam.Appearance, "every chain segment captures the firing tier");
            if (beams.Length > 0)
            {
                Check.Equal(tower.Id, beams[0].SourceTowerId, "primary beam tracks the tower muzzle");
                Check.True(beams.Skip(1).All(beam => beam.SourceTowerId == 0), "chain segments retain their enemy origins");
            }
            Check.Equal(expected, default(AttackAppearance).Resolve(session, tower.Id),
                "restored shots recover appearance from their source tower");
            if (stage == 1) tower.TryChooseDoctrine(definition.Tier2Doctrines[0].Id);
            else if (stage == 2) tower.TrySpecialize(definition.Specializations[0].Id);
            else if (stage == 3) tower.TryApexUpgrade();
            session.Towers.Remove(tower);
            foreach (var projectile in projectiles)
                Check.Equal(expected, projectile.Appearance.Resolve(session, tower.Id),
                    "an in-flight shot keeps its firing tier after upgrade and sale");
            session.Projectiles.Update(10, session);
            Check.Equal(0, session.Projectiles.Projectiles.Count, "projectiles finish after source removal");
            var impacts = session.Effects.Effects.Where(effect => effect.Kind is EffectKind.Impact or EffectKind.Splash).ToArray();
            if (projectiles.Length > 0)
                Check.True(impacts.Length > 0, "travelling attacks transfer their appearance to impacts");
            foreach (var impact in impacts)
                Check.Equal(expected, impact.Appearance, "impact retains original shot tier");
        }

        var first = Session();
        var second = Session();
        var payload = new DamagePayload { Damage = 10, SourceTowerId = 4 };
        var plain = new ProjectileInstance(new Vector2(100, 100), new Vector2(100, 30), null,
            100, ProjectileKind.ImpactPoint, 20, payload, Color.Violet, 5);
        var styled = new ProjectileInstance(new Vector2(100, 100), new Vector2(100, 30), null,
            100, ProjectileKind.ImpactPoint, 20, payload, Color.Violet, 5)
        {
            Appearance = new AttackAppearance("siege_mortar", 3, true)
        };
        first.Projectiles.Add(plain);
        second.Projectiles.Add(styled);
        Check.Equal(JsonSerializer.Serialize(plain.CaptureCoOpState()), JsonSerializer.Serialize(styled.CaptureCoOpState()),
            "local attack appearance does not change synchronized projectile state");
        Check.Equal(SessionChecksum.Compute(first, 17), SessionChecksum.Compute(second, 17),
            "local attack appearance does not change simulation checksums");
        first.Projectiles.Update(1, first);
        second.Projectiles.Update(1, second);
        Check.Equal(SessionChecksum.Compute(first, 18), SessionChecksum.Compute(second, 18),
            "tiered impact rendering leaves simulation outcomes identical");
    }

    private static void FrostAreaControl()
    {
        var session = Session();
        var level = new TowerLevelDefinition
        {
            Range = 200,
            Damage = 8,
            AttacksPerSecond = 1,
            ProjectileSpeed = 1000,
            SplashRadius = 35,
            SlowPercent = 0.4f,
            SlowDuration = 2
        };
        var definition = new TowerDefinition
        {
            Id = "frost",
            DisplayName = "Frost",
            Behavior = "slow_projectile",
            PurchaseCost = 1,
            Levels = new List<TowerLevelDefinition> { level }
        };
        var tower = new TowerInstance(9, definition, new Vector2(100, 100));
        var first = new EnemyInstance(10, session.Content.Enemies["enemy"], session.Map.Path, 1, 1);
        var nearby = new EnemyInstance(11, session.Content.Enemies["enemy"], session.Map.Path, 1, 1);
        var distant = new EnemyInstance(12, session.Content.Enemies["enemy"], session.Map.Path, 1, 1);
        first.UpdateMovement(10, session.Map.Path);
        nearby.UpdateMovement(12, session.Map.Path);
        distant.UpdateMovement(20, session.Map.Path);
        session.Enemies.AddRange(new[] { first, nearby, distant });

        TowerBehaviorRegistry.Create("slow_projectile").Attack(new TowerInstanceContext { Tower = tower, Target = first, Session = session });
        session.Projectiles.Update(1, session);

        Check.Nearly(92, first.Health, "frost damages primary");
        Check.Nearly(92, nearby.Health, "frost damages nearby enemy");
        Check.Nearly(100, distant.Health, "frost area is bounded");
        Check.Nearly(0.4f, nearby.StatusEffects.SlowFactor, "frost applies area slow");
        var impact = session.Effects.Effects.Single(effect => effect.Kind == EffectKind.Splash);
        Check.Nearly(level.SplashRadius, impact.Radius, "splash effect communicates the actual impact radius");

        var directSession = Session();
        var directTarget = new EnemyInstance(13, directSession.Content.Enemies["enemy"], directSession.Map.Path, 1, 1);
        directTarget.UpdateMovement(10, directSession.Map.Path);
        directSession.Enemies.Add(directTarget);
        directSession.Projectiles.Add(new ProjectileInstance(directTarget.Position, directTarget.Position, directTarget,
            100, ProjectileKind.Homing, 0, new DamagePayload { Damage = 1 }, Color.Cyan, 4));
        directSession.Projectiles.Update(0.1f, directSession);
        Check.Equal(1, directSession.Effects.Effects.Count(effect => effect.Kind == EffectKind.Impact),
            "direct projectile hit emits a compact geometric impact cue");
    }

    private static void MortarPredictiveAim()
    {
        var session = Session();
        var definition = new TowerDefinition
        {
            Id = "mortar",
            DisplayName = "Mortar",
            Behavior = "splash_projectile",
            PurchaseCost = 1,
            Levels = new List<TowerLevelDefinition>
            {
                new() { Range = 300, Damage = 40, AttacksPerSecond = 1, ProjectileSpeed = 100, SplashRadius = 45, SplashTargetLimit = 3 }
            }
        };
        var tower = new TowerInstance(8, definition, new Vector2(100, 150));
        var target = new EnemyInstance(7, session.Content.Enemies["enemy"], session.Map.Path, 1, 1);
        target.UpdateMovement(10, session.Map.Path);
        TowerBehaviorRegistry.Create("splash_projectile").Attack(new TowerInstanceContext { Tower = tower, Target = target, Session = session });
        var shell = session.Projectiles.Projectiles.Single();
        Check.True(shell.AimPoint.X > target.Position.X + 5, "mortar leads moving target");
        Check.Nearly(0, shell.Payload.Status?.Magnitude ?? 0, "mortar no longer hides a slow effect");
        Check.Equal(3, shell.CaptureCoOpState().SplashTargetLimit, "mortar cap survives active-projectile snapshots");

        var slowedSession = Session();
        var slowedTarget = new EnemyInstance(8, slowedSession.Content.Enemies["enemy"], slowedSession.Map.Path, 1, 1);
        slowedTarget.UpdateMovement(10, slowedSession.Map.Path);
        slowedTarget.ApplyStatus(new StatusApplication
        {
            Type = StatusType.Slow,
            Duration = 10,
            Magnitude = 0.5f,
            SourceId = 1
        });
        TowerBehaviorRegistry.Create("splash_projectile").Attack(new TowerInstanceContext
        {
            Tower = tower,
            Target = slowedTarget,
            Session = slowedSession
        });
        var slowedShell = slowedSession.Projectiles.Projectiles.Single();
        Check.True(slowedShell.AimPoint.X < shell.AimPoint.X,
            "mortar prediction uses the target's slowed current speed at launch");

        var capSession = Session();
        var capDefinition = new TowerDefinition
        {
            Id = "capped_mortar",
            DisplayName = "Capped Mortar",
            Behavior = "splash_projectile",
            PurchaseCost = 1,
            Levels = new List<TowerLevelDefinition>
            {
                new() { Range = 300, Damage = 40, AttacksPerSecond = 1, ProjectileSpeed = 10_000, SplashRadius = 45, SplashTargetLimit = 3 }
            }
        };
        var capTower = new TowerInstance(12, capDefinition, new Vector2(100, 150));
        var crowded = Enumerable.Range(0, 5)
            .Select(index => new EnemyInstance(20 + index, capSession.Content.Enemies["enemy"], capSession.Map.Path, 1, 1))
            .ToArray();
        capSession.Enemies.AddRange(crowded);
        TowerBehaviorRegistry.Create("splash_projectile").Attack(new TowerInstanceContext
        {
            Tower = capTower,
            Target = crowded[0],
            Session = capSession
        });
        capSession.Projectiles.Update(1, capSession);
        Check.Equal(3, crowded.Count(enemy => enemy.Health < enemy.MaxHealth), "mortar damages only its nearest capped targets");
        Check.True(crowded.Take(3).All(enemy => enemy.Health < enemy.MaxHealth) && crowded.Skip(3).All(enemy => enemy.Health == enemy.MaxHealth),
            "equal-distance mortar cap resolves deterministically by enemy id");

        var breakerSession = Session();
        var breakerDefinition = new TowerDefinition
        {
            Id = "capped_breaker",
            DisplayName = "Capped Breaker",
            Behavior = "armor_projectile",
            PurchaseCost = 1,
            Levels = new List<TowerLevelDefinition>
            {
                new()
                {
                    Range = 300,
                    Damage = 40,
                    AttacksPerSecond = 1,
                    ProjectileSpeed = 10_000,
                    SplashRadius = 45,
                    SplashTargetLimit = 3,
                    PriorityDamageMultiplier = 1.5f
                }
            }
        };
        var breakerTower = new TowerInstance(18, breakerDefinition, new Vector2(100, 150));
        var breakerCrowd = Enumerable.Range(0, 5)
            .Select(index => new EnemyInstance(40 + index, breakerSession.Content.Enemies["enemy"], breakerSession.Map.Path, 1, 1))
            .ToArray();
        breakerSession.Enemies.AddRange(breakerCrowd);
        TowerBehaviorRegistry.Create("armor_projectile").Attack(new TowerInstanceContext
        {
            Tower = breakerTower,
            Target = breakerCrowd[0],
            Session = breakerSession
        });
        var breakerShell = breakerSession.Projectiles.Projectiles.Single();
        Check.Equal(3, breakerShell.CaptureCoOpState().SplashTargetLimit, "armor projectile forwards its target cap");
        Check.Nearly(1.5f, breakerShell.CaptureCoOpState().PriorityDamageMultiplier,
            "priority damage survives active-projectile snapshots");
        breakerSession.Projectiles.Update(1, breakerSession);
        Check.Equal(3, breakerCrowd.Count(enemy => enemy.Health < enemy.MaxHealth),
            "Shatter-style armor projectiles obey their crowd cap");
    }

    private static void NeedleRapidRicochet()
    {
        var session = Session();
        var level = new TowerLevelDefinition
        {
            Range = 200,
            Damage = 10,
            AttacksPerSecond = 3.1f,
            ProjectileSpeed = 10_000,
            RicochetRange = 72,
            RicochetDamageMultiplier = 0.6f
        };
        var definition = new TowerDefinition
        {
            Id = "rapid_needle",
            DisplayName = "Rapid Needle",
            Behavior = "single_projectile",
            PurchaseCost = 1,
            Levels = new List<TowerLevelDefinition> { level }
        };
        var tower = new TowerInstance(9, definition, new Vector2(100, 100));
        var crowd = Enumerable.Range(0, 3)
            .Select(index => new EnemyInstance(30 + index, session.Content.Enemies["enemy"], session.Map.Path, 1, 1))
            .ToArray();
        crowd[0].UpdateMovement(3, session.Map.Path);
        crowd[1].UpdateMovement(4, session.Map.Path);
        crowd[2].UpdateMovement(10, session.Map.Path);
        session.Enemies.AddRange(crowd);

        TowerBehaviorRegistry.Create("single_projectile").Attack(new TowerInstanceContext
        {
            Tower = tower,
            Target = crowd[0],
            Session = session
        });
        var originalShot = session.Projectiles.Projectiles.Single();
        session.Projectiles.Update(1, session);

        Check.Equal(2, crowd.Count(enemy => enemy.Health < enemy.MaxHealth),
            "Rapid-style single projectiles hit only the primary and one nearby enemy");
        Check.True(crowd.Take(2).All(enemy => enemy.Health < enemy.MaxHealth) && crowd[2].Health == crowd[2].MaxHealth,
            "Rapid ricochet resolves the nearest eligible enemy deterministically");
        Check.Nearly(10, crowd[0].MaxHealth - crowd[0].Health, "Rapid primary retains full damage");
        Check.Nearly(6, crowd[1].MaxHealth - crowd[1].Health, "Rapid ricochet applies its authored damage ratio");
        Check.True(session.Effects.Effects.Any(effect => effect.Kind == EffectKind.Ricochet &&
                effect.Start == crowd[0].Position && effect.End == crowd[1].Position),
            "Rapid ricochet travels from the primary hit to the secondary enemy");
        var bounce = session.Effects.Effects.Single(effect => effect.Kind == EffectKind.Ricochet);
        Check.True(bounce.Appearance == originalShot.Appearance && bounce.Color == originalShot.Color &&
                bounce.Radius == originalShot.Radius,
            "Ricochets retain the original projectile's captured appearance and dimensions");
        Check.Nearly(Vector2.Distance(crowd[0].Position, crowd[1].Position) / originalShot.Speed,
            bounce.TravelDuration, "Ricochet visual travel uses the original projectile speed");
        Check.True(ReferenceEquals(bounce.TargetEnemy, crowd[1]),
            "Ricochet presentation retains the selected secondary target");
        crowd[1].UpdateMovement(.4f, session.Map.Path);
        var presentation = PresentationFrame.Create(session, DeterministicSessionRunner.FixedStepSeconds * .5f);
        var trackingChecksum = SessionChecksum.Compute(session, 0);
        Check.True(presentation.RicochetDestination(bounce) == presentation.EnemyPosition(crowd[1]) &&
                Vector2.Distance(presentation.RicochetDestination(bounce), bounce.End) > 3,
            "Ricochet follows the moving target's interpolated center rather than its original hit position");
        Check.True(SessionChecksum.Compute(session, 0) == trackingChecksum,
            "Ricochet target tracking leaves synchronized gameplay unchanged");
        var lastCenter = PresentationFrame.Create(session, 0).RicochetDestination(bounce);
        crowd[1].ApplyHealthDamage(crowd[1].MaxHealth * 2);
        session.Enemies.Remove(crowd[1]);
        Check.True(presentation.RicochetDestination(bounce) == lastCenter,
            "A removed target keeps its last center without retargeting or forward extrapolation");
        Check.True(presentation.RicochetDestination(new EffectInstance { End = bounce.End }) == bounce.End,
            "Unbound ricochet previews retain their explicit endpoint");
        var afterHit = SessionChecksum.Compute(session, 0);
        session.Effects.Update(bounce.Duration + .01f);
        Check.True(session.Effects.Effects.Count == 0 && SessionChecksum.Compute(session, 0) == afterHit,
            "Ricochet flight and landing expire without further gameplay or damage changes");
        var projectileState = new ProjectileInstance(tower.Position, crowd[0].Position, crowd[0], 500,
            ProjectileKind.Homing, 0, new DamagePayload { Damage = 10 }, Color.Blue, 3,
            ricochetRange: 72, ricochetDamageMultiplier: 0.6f).CaptureCoOpState();
        Check.Nearly(72, projectileState.RicochetRange, "Rapid ricochet reach survives active-projectile snapshots");
        Check.Nearly(0.6f, projectileState.RicochetDamageMultiplier, "Rapid ricochet damage survives active-projectile snapshots");
        var rapid = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load()
            .Towers["needle_turret"].Specializations.Single(specialization => specialization.Id == "rapid_array");
        Check.Nearly(72, rapid.Level.RicochetRange, "Ricochet Array content provides useful follow-up reach");
        Check.Nearly(0.6f, rapid.Level.RicochetDamageMultiplier, "Ricochet Array keeps its follow-up below full primary damage");
        Check.Nearly(0, rapid.Level.SplashRadius, "Ricochet Array no longer presents a misleading area splash");
    }

    private static void BreakerBreachPunchThrough()
    {
        var session = Session();
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var definition = content.Towers["breaker_cannon"];
        var tower = new TowerInstance(19, definition, new Vector2(100, 150));
        Check.True(tower.TryChooseDoctrine("breaker_bored") && tower.TrySpecialize("breach_round"),
            "create completed Piercing Round path");
        var crowd = Enumerable.Range(0, 3)
            .Select(index => new EnemyInstance(60 + index, session.Content.Enemies["armored"], session.Map.Path, 1, 1))
            .ToArray();
        crowd[0].UpdateMovement(10, session.Map.Path);
        crowd[1].UpdateMovement(10.8f, session.Map.Path);
        crowd[2].UpdateMovement(13.2f, session.Map.Path);
        session.Enemies.AddRange(crowd);

        TowerBehaviorRegistry.Create("armor_projectile").Attack(new TowerInstanceContext
        {
            Tower = tower,
            Target = crowd[0],
            Session = session
        });
        var shell = session.Projectiles.Projectiles.Single();
        Check.Equal(ProjectileKind.Homing, shell.Kind, "Piercing Round tracks its priority target instead of firing at stale ground");
        Check.Equal(2, shell.CaptureCoOpState().SplashTargetLimit, "Piercing Round forwards its strict two-target cap");
        session.Projectiles.Update(1, session);
        Check.Equal(2, crowd.Count(enemy => enemy.Health < enemy.MaxHealth),
            "Piercing Round punches through only one nearby escort");
        Check.True(crowd.Take(2).All(enemy => enemy.Health < enemy.MaxHealth) && crowd[2].Health == crowd[2].MaxHealth,
            "Breach punch-through resolves the nearest packed targets without becoming Shatter crowd splash");
    }

    private static void TowerInformation()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var content = new ContentLoader(root).Load();
        Check.Equal("General", TowerInfo.ShortRole(content.Towers["needle_turret"]), "short general role");
        Check.Equal("Long range", TowerInfo.ShortRole(content.Towers["watchtower"]), "short long-range role");
        Check.Equal("Anti-armor", TowerInfo.ShortRole(content.Towers["breaker_cannon"]), "short armor role");
        Check.Equal("Chain", TowerInfo.ShortRole(content.Towers["arc_relay"]), "short chain role");
        Check.Equal("Fastest", content.Towers["frost_spire"].DefaultTargetMode,
            "Frost Spire defaults to intercepting the fastest enemy");
        Check.Equal(TargetMode.Fastest,
            new TowerInstance(1, content.Towers["frost_spire"], Vector2.Zero).TargetMode,
            "new Frost Spires apply the authored fastest targeting mode");
        Check.Equal("Armored", content.Towers["breaker_cannon"].DefaultTargetMode,
            "Breaker Cannon defaults to the highest-armor target");
        Check.Equal(TargetMode.Armored,
            new TowerInstance(2, content.Towers["breaker_cannon"], Vector2.Zero).TargetMode,
            "new Breaker Cannons apply the authored armored targeting mode");
        Check.Equal("Strongest", content.Towers["ember_coil"].DefaultTargetMode,
            "Ember Coil defaults to maintaining burns on durable targets");
        Check.True(content.Towers.Values.All(x => TowerInfo.ShortRole(x).Length <= 10), "catalog roles fit compact cards");
        Check.True(content.Towers.Values.All(x => x.Visual.Marks == 1), "every tower begins with one level mark");
        Check.True(content.Towers.Values.All(x => x.Visual.Ring), "every tower has a consistent outer ring");
        foreach (var tower in content.Towers.Values)
        {
            var text = UIManager.TowerIntelPrimaryUpgradeTextColor(tower);
            Check.True(ColorPalette.ContrastRatio(text, ColorPalette.Surface(tower.Visual.PrimaryColor, .24f)) >= 4.5f,
                $"{tower.Id} upgrade text remains readable on a hovered HUD control");
        }
        foreach (var enemy in content.Enemies.Values)
            Check.True(ColorPalette.ContrastRatio(UIManager.SandboxEnemyButtonTextColor(enemy),
                    ColorPalette.Surface(enemy.Visual.PrimaryColor, .24f)) >= 4.5f,
                $"{enemy.Id} selector retains readable text on hover");
        var upgradeChoices = content.Towers.Values
            .SelectMany(tower => tower.Tier2Doctrines.Select(choice => (tower.Id, choice.DisplayName, choice.ShortLabel, choice.Summary))
                .Concat(tower.Specializations.Select(choice => (tower.Id, choice.DisplayName, choice.ShortLabel, choice.Summary))))
            .ToArray();
        var vagueUpgradeWords = new[] { "lighter", "harder", "utility", "throughput", "steadier", "cadence" };
        Check.True(upgradeChoices.All(choice => choice.DisplayName.Length <= 15 && choice.Summary.Length <= 48),
            "upgrade names and summaries stay compact enough for Tower Intel");
        Check.True(upgradeChoices.All(choice => vagueUpgradeWords.All(word =>
                !choice.Summary.Contains(word, StringComparison.OrdinalIgnoreCase))),
            "upgrade summaries avoid vague comparative jargon");
        Check.True(content.Towers.Values.All(tower => tower.Tier2Doctrines.Select(choice => choice.ShortLabel)
                .Concat(tower.Specializations.Select(choice => choice.ShortLabel))
                .Distinct(StringComparer.OrdinalIgnoreCase).Count() == tower.Tier2Doctrines.Count + tower.Specializations.Count),
            "each tower uses distinct readable doctrine and final-role labels");
        foreach (var definition in content.Towers.Values)
        foreach (var doctrine in definition.Tier2Doctrines)
        foreach (var specialization in definition.Specializations)
        {
            var tower = new TowerInstance(1, definition, Vector2.Zero);
            Check.True(tower.TryChooseDoctrine(doctrine.Id), $"{definition.Id} accepts {doctrine.Id}");
            Check.Equal($"LEVEL 2  {doctrine.DisplayName.ToUpperInvariant()}", TowerInfo.ProgressionLabel(tower),
                "Tier 2 shows the full upgrade name");
            Check.True(tower.TrySpecialize(specialization.Id), $"{definition.Id} accepts {specialization.Id}");
            var path = $"{doctrine.DisplayName}  >  {specialization.DisplayName}".ToUpperInvariant();
            Check.Equal(path, TowerInfo.ProgressionLabel(tower), "Tower Intel shows both full upgrade names in order");
            Check.True(tower.TryApexUpgrade(), $"{definition.Id} accepts Apex");
            Check.Equal(path, TowerInfo.ProgressionLabel(tower), "Apex retains both upgrade names");
        }
        var breachLevel = content.Towers["breaker_cannon"].Specializations.Single(x => x.Id == "breach_round").Level;
        Check.True(TowerInfo.Special(content.Towers["breaker_cannon"], breachLevel).Contains("2 targets max", StringComparison.Ordinal),
            "compact Breach intel exposes its strict punch-through limit");
        Check.True(content.Towers.Values.All(definition =>
                !TowerInfo.Special(definition, definition.Levels[0]).Contains("Strength:", StringComparison.OrdinalIgnoreCase) &&
                !TowerInfo.Special(definition, definition.Levels[0]).Contains("Limit:", StringComparison.OrdinalIgnoreCase) &&
                !TowerInfo.Special(definition, definition.Levels[0]).Contains("Reliable", StringComparison.OrdinalIgnoreCase)),
            "live Tower Intel descriptions stay mechanical instead of offering strategic advice");
        Check.True(TowerInfo.Special(content.Towers["needle_turret"], content.Towers["needle_turret"].Levels[0])
                .Contains("Projectile speed 500", StringComparison.Ordinal),
            "Needle Intel identifies its concrete projectile behavior");
        Check.True(TowerInfo.Special(content.Towers["ember_coil"], content.Towers["ember_coil"].Levels[0])
                .Contains("for 2.5s", StringComparison.Ordinal),
            "Ember Intel includes burn duration rather than a qualitative recommendation");
        Check.True(TowerInfo.Special(content.Towers["arc_relay"], content.Towers["arc_relay"].Levels[0])
                .Contains("2 arcs at 16", StringComparison.Ordinal),
            "Arc Intel exposes arc count and secondary damage");
        Check.True(TowerInfo.Special(content.Towers["siege_mortar"], content.Towers["siege_mortar"].Levels[0])
                .Contains("Predictive impact", StringComparison.Ordinal),
            "Mortar Intel explains predictive targeting and impact behavior");
        var pelletLevel = content.Towers["shard_fan"].Levels[0];
        Check.Nearly(pelletLevel.Damage * pelletLevel.AttacksPerSecond * pelletLevel.PelletCount,
            TowerInfo.RawDps(pelletLevel), "pellet DPS includes every projectile");
        Check.True(!TowerInfo.LiveCombatSummary(8, 2, 125).Contains("DPS", StringComparison.Ordinal),
            "live combat summary shows the direct combat inputs");
        Check.True(TowerInfo.UpgradeSummary(content.Towers["needle_turret"], 0).Contains("DAMAGE", StringComparison.Ordinal),
            "upgrade summary exposes damage delta");

        foreach (var definition in content.Towers.Values)
        {
            var baseStats = TowerInfo.ComparisonStats(definition, definition.Levels[0]);
            Check.True(baseStats.Count <= 12, $"{definition.Id} complete live stat set fits the compact Intel grid");
        }
        var needleBaseStats = TowerInfo.ComparisonStats(content.Towers["needle_turret"], content.Towers["needle_turret"].Levels[0]);
        Check.True(needleBaseStats.Any(stat => stat.Label == "RICOCHET" && stat.Value == "0%") &&
            needleBaseStats.Any(stat => stat.Label == "PIERCE" && stat.Value == "0"),
            "base Needle Intel reserves explicit zero-value rows for both future final roles");
        var calibratedFeed = content.Towers["needle_turret"].Tier2Doctrines.Single(doctrine => doctrine.Id == "needle_calibrator");
        var calibratedPreview = TowerInfo.ComparisonStats(content.Towers["needle_turret"],
            content.Towers["needle_turret"].Levels[0],
            content.Towers["needle_turret"].Levels[1].WithDoctrine(calibratedFeed));
        var calibratedRate = calibratedPreview.Single(stat => stat.Label == "RATE");
        Check.Equal(TowerStatDirection.Unchanged, calibratedRate.Direction,
            "Heavy Needles rate stays neutral when both values display as 2/s");
        Check.Equal("RATE 2/s", TowerInfo.ComparisonStatText(calibratedRate),
            "unchanged upgrade stats do not imply a hidden delta");
        var calibratedDamage = calibratedPreview.Single(stat => stat.Label == "DAMAGE");
        Check.Equal("DAMAGE 8 -> 11", TowerInfo.ComparisonStatText(calibratedDamage),
            "changed upgrade stats show their old and new values");
        Check.Equal("8 -> 11", TowerInfo.ComparisonStatValueText(calibratedDamage),
            "compact upgrade grids retain the complete old-to-new value pair");
        Check.Equal(TowerStatDirection.Increase, calibratedDamage.Direction,
            "old-to-new upgrade gains retain increase coloring");
        var prism = content.Towers["prism_beam"];
        var frequency = prism.Tier2Doctrines.Single(doctrine => doctrine.Id == "prism_frequency");
        var coreLance = prism.Specializations.Single(specialization => specialization.Id == "core_lance");
        var coreLancePreview = TowerInfo.ComparisonStats(prism,
            prism.Levels[1].WithDoctrine(frequency), coreLance.Level.WithDoctrine(frequency));
        Check.Equal("BLOCK -> PASS",
            TowerInfo.ComparisonStatValueText(coreLancePreview.Single(stat => stat.Label == "SHIELDS")),
            "boolean upgrade comparisons stay complete in the dense Intel grid");
        var mortar = content.Towers["siege_mortar"];
        var quickLoader = mortar.Tier2Doctrines.Single(doctrine => doctrine.Id == "mortar_loader");
        var loaderPreview = TowerInfo.ComparisonStats(mortar, mortar.Levels[0], mortar.Levels[1].WithDoctrine(quickLoader));
        Check.Equal(TowerStatDirection.Increase, loaderPreview.Single(stat => stat.Label == "RATE").Direction,
            "upgrade comparison marks gains for green rendering");
        Check.Equal(TowerStatDirection.Decrease, loaderPreview.Single(stat => stat.Label == "RANGE").Direction,
            "upgrade comparison marks explicit branch tradeoffs for red rendering");
        Check.Equal(TowerStatDirection.Decrease, loaderPreview.Single(stat => stat.Label == "AREA").Direction,
            "upgrade comparison exposes reduced splash area instead of hiding it in prose");
        var forgeLevels = content.Tactics.Generator.Levels;
        var weakerForge = TacticalInfo.ForgeStats(forgeLevels[1], preview: forgeLevels[0]);
        Check.True(weakerForge.All(stat => stat.Direction == TowerStatDirection.Decrease),
            "longer Forge production time, fewer storage slots, and weaker plates are all red comparisons");
        Check.Equal($"{forgeLevels[1].ProductionSeconds:0.#}s -> {forgeLevels[0].ProductionSeconds:0.#}s",
            TowerInfo.ComparisonStatValueText(weakerForge[0]), "Forge interval comparison keeps the original and prospective times");
        Check.True(content.Towers.Values.All(definition => definition.Levels.Zip(definition.Levels.Skip(1))
                .All(pair => pair.Second.Damage >= pair.First.Damage &&
                    pair.Second.AttacksPerSecond >= pair.First.AttacksPerSecond &&
                    pair.Second.Range >= pair.First.Range)),
            "ordinary authored level tracks never reduce core combat stats; decreases belong to named branch tradeoffs");

        var needleUpgrade = TowerInfo.UpgradeSummary(content.Towers["needle_turret"], 0);
        Check.True(needleUpgrade.Contains("SPEED 500>530", StringComparison.Ordinal),
            "Needle upgrade preview includes projectile speed");
        var shardDoctrine = PreviewDoctrine(content, "shard_fan", "shard_scatter");
        Check.True(shardDoctrine.Contains("SHOTS", StringComparison.Ordinal) && shardDoctrine.Contains("SPREAD", StringComparison.Ordinal),
            "Shard upgrade preview includes projectile count and spread");
        var watchDoctrine = PreviewDoctrine(content, "watchtower", "watch_spotter");
        Check.True(watchDoctrine.Contains("RANGE", StringComparison.Ordinal) && watchDoctrine.Contains("SPEED", StringComparison.Ordinal),
            "Watchtower upgrade preview includes coverage and projectile speed");
        var frostDoctrine = PreviewDoctrine(content, "frost_spire", "frost_deep_chill");
        Check.True(frostDoctrine.Contains("SLOW", StringComparison.Ordinal) && frostDoctrine.Count(character => character == 's') >= 2,
            "Frost upgrade preview includes slow intensity and both durations");
        var frostTradeoff = PreviewDoctrine(content, "frost_spire", "frost_ice_needle");
        Check.True(frostTradeoff.Contains("SLOW 35% 2s>", StringComparison.Ordinal) && frostTradeoff.Contains("1.7s", StringComparison.Ordinal),
            "Frost damage doctrine clearly exposes its reduced slow strength and duration");
        var emberDoctrine = PreviewDoctrine(content, "ember_coil", "ember_kindling");
        Check.True(emberDoctrine.Contains("BURN", StringComparison.Ordinal) && emberDoctrine.Contains("SPLASH", StringComparison.Ordinal),
            "Ember upgrade preview includes burn profile and splash area");
        var breakerDoctrine = PreviewDoctrine(content, "breaker_cannon", "breaker_bored");
        Check.True(breakerDoctrine.Contains("PIERCE", StringComparison.Ordinal) && breakerDoctrine.Contains("RANGE", StringComparison.Ordinal),
            "Breaker doctrine preview includes its penetration and reach");
        var breaker = content.Towers["breaker_cannon"];
        var bored = breaker.Tier2Doctrines.Single(doctrine => doctrine.Id == "breaker_bored");
        var breachPreview = TowerInfo.SpecializationSummary(breaker, breaker.Levels[1].WithDoctrine(bored),
            breaker.Specializations.Single(specialization => specialization.Id == "breach_round"), bored);
        Check.True(breachPreview.Contains("BREAK", StringComparison.Ordinal) &&
            breachPreview.Contains("HEAVY", StringComparison.Ordinal) && breachPreview.Contains("CAP", StringComparison.Ordinal) &&
            breachPreview.Contains("HOMING", StringComparison.Ordinal),
            "Breaker specialization preview includes armor break, heavy multiplier, target cap, and homing impact");
        var arcDoctrine = PreviewDoctrine(content, "arc_relay", "arc_fork");
        Check.True(arcDoctrine.Contains("ARCS", StringComparison.Ordinal) && arcDoctrine.Contains("ARC RANGE", StringComparison.Ordinal),
            "Arc upgrade preview includes chain count, damage, and reach");
        var mortarDoctrine = PreviewDoctrine(content, "siege_mortar", "mortar_survey");
        Check.True(mortarDoctrine.Contains("SPLASH", StringComparison.Ordinal) && mortarDoctrine.Contains("CAP", StringComparison.Ordinal),
            "Mortar upgrade preview includes splash radius and target cap");
        var prismDoctrine = PreviewDoctrine(content, "prism_beam", "prism_aperture");
        Check.True(prismDoctrine.Contains("EXPOSE", StringComparison.Ordinal) && prismDoctrine.Contains("PIERCE", StringComparison.Ordinal),
            "Prism upgrade preview includes expose strength, duration, and pierce");

        string PreviewDoctrine(GameContent loadedContent, string towerId, string doctrineId)
        {
            var towerDefinition = loadedContent.Towers[towerId];
            return TowerInfo.DoctrineSummary(towerDefinition,
                towerDefinition.Tier2Doctrines.Single(doctrine => doctrine.Id == doctrineId));
        }

        var needle = content.Towers["needle_turret"];
        var beacon = content.Towers["signal_beacon"];
        var recipient = new TowerInstance(1, needle, new Vector2(100, 100));
        var source = new TowerInstance(2, beacon, new Vector2(140, 100));
        var strongerSource = new TowerInstance(3, beacon, new Vector2(100, 140));
        var amplifier = beacon.Tier2Doctrines.Single(x => x.Id == "beacon_amplifier");
        Check.True(strongerSource.TryChooseDoctrine(amplifier.Id), "stronger beacon reaches level two through a doctrine");
        var buffs = new BuffSystem();
        buffs.Update(new[] { recipient, source, strongerSource });
        var signalBuff = buffs.Get(recipient);
        Check.True(signalBuff.IsActive, "beacon aura reports an active tower buff");
        Check.Nearly(strongerSource.Level.AuraAttackSpeedBonus, signalBuff.AttackSpeedBonus, "overlapping beacons use strongest rate instead of stacking");
        Check.Nearly(strongerSource.Level.AuraRangeBonus, signalBuff.RangeBonus, "overlapping beacons use strongest range instead of stacking");
        var signalSummary = TowerInfo.SignalBeaconStatChange(recipient.Level, signalBuff);
        Check.True(signalSummary.Contains("SIGNAL BEACON", StringComparison.Ordinal), "beacon summary identifies its source");
        Check.True(signalSummary.Contains("RATE 2>2.56/s", StringComparison.Ordinal), "beacon summary exposes exact strongest rate change");
        Check.True(signalSummary.Contains("RANGE 125>147", StringComparison.Ordinal), "beacon summary exposes exact strongest range change");

        var effectiveUpgrade = TowerInfo.UpgradeSummary(needle, 0, signalBuff, default);
        Check.True(effectiveUpgrade.Contains("RATE 2.56>2.82", StringComparison.Ordinal), "upgrade comparison includes beacon rate");
        Check.True(effectiveUpgrade.Contains("RANGE 147>159", StringComparison.Ordinal), "upgrade comparison includes beacon range");
        var cycler = needle.Tier2Doctrines.Single(x => x.Id == "needle_cycler");
        var doctrineSummary = TowerInfo.DoctrineSummary(needle, cycler, signalBuff);
        Check.True(doctrineSummary.Contains("RATE 2.56>3.15", StringComparison.Ordinal),
            "tier-two doctrine preview includes beacon-adjusted rate");
        Check.True(doctrineSummary.Contains("RANGE 147>159", StringComparison.Ordinal),
            "tier-two doctrine preview includes beacon-adjusted range");
        var doctrineLevel = needle.Levels[1].WithDoctrine(cycler);
        var specializationSummary = TowerInfo.SpecializationSummary(needle, doctrineLevel,
            needle.Specializations.Single(x => x.Id == "rapid_array"), cycler, signalBuff);
        Check.True(specializationSummary.Contains("RICOCHET 0%>60%", StringComparison.Ordinal) &&
            specializationSummary.Contains("REACH 0>72", StringComparison.Ordinal),
            "tier-three branch preview explains Ricochet Array's bounded ricochet");
        Check.True(specializationSummary.Contains("RATE 3.15>4.44", StringComparison.Ordinal),
            "tier-three branch preview includes beacon-adjusted rate");
        var beaconUpgrade = TowerInfo.UpgradeSummary(beacon, 0);
        Check.True(beaconUpgrade.Contains("FIELD 145>165", StringComparison.Ordinal), "beacon upgrade compares aura radius");
        Check.True(beaconUpgrade.Contains("AURA RATE +15%>+25%", StringComparison.Ordinal), "beacon upgrade compares aura rate");
        Check.Nearly(0, beacon.Protocol.AttackSpeedBonus, "beacon protocol does not advertise a no-op self attack-rate bonus");
        Check.True(!TowerInfo.ProtocolBonuses(beacon.Protocol).StartsWith("RATE", StringComparison.Ordinal),
            "beacon protocol summary leads with its actual aura effects");
        Check.True(TowerInfo.ProtocolBonuses(beacon.Protocol).Contains("AURA · TOWER RANGE +20%", StringComparison.Ordinal),
            "beacon protocol explains that its range surge affects coverage and recipients");
        Check.Equal("AURA 145   RATE +15%   RANGE +10%", TowerInfo.ActiveAuraSummary(source),
            "beacon live summary reports its exact resting aura");
        source.ActivateOverdrive();
        Check.Equal("AURA 174   RATE +37%   RANGE +30%", TowerInfo.ActiveAuraSummary(source),
            "beacon live summary includes every active Network Surge effect");
        Check.True(TowerInfo.ProtocolTimingCompact(needle.Protocol).Contains("ACTIVE 6s  |  CD 18s", StringComparison.Ordinal),
            "Protocol Intel exposes exact active duration and cooldown");
        foreach (var definition in content.Towers.Values)
        {
            var bonusRows = TowerInfo.ProtocolBonusRows(definition.Protocol);
            Check.True(bonusRows.Count is >= 1 and <= 2,
                $"{definition.Id} compact protocol bonuses use at most two readable rows");
            Check.Equal(TowerInfo.ProtocolBonuses(definition.Protocol, int.MaxValue),
                string.Join("  ", bonusRows),
                $"{definition.Id} compact protocol rows preserve every authored effect");
        }
        Check.Equal("AUTO TRIGGER: 2+ TARGETS IN TOWER RANGE, OR ANY ENGAGED ELITE · BOSS",
            TowerInfo.ProtocolAutoTriggerSummary(content.Towers["watchtower"].Protocol),
            "each tower exposes its authored Auto threshold");
        Check.Equal("AUTO TRIGGER: 2+ SUPPORTED TOWERS ENGAGED, OR 6+ TARGETS ON ONE RECIPIENT, OR ANY ENGAGED ELITE · BOSS",
            TowerInfo.ProtocolAutoTriggerSummary(content.Towers["signal_beacon"].Protocol),
            "Signal Beacon Auto describes recipient engagement instead of enemies near the non-attacking Beacon");
        Check.True(TowerInfo.ProtocolAutoTriggerSummary(content.Towers["breaker_cannon"].Protocol)
                .Contains("ARMORED OR SHIELDED TARGETS", StringComparison.Ordinal),
            "Breaker Auto waits for targets its anti-armor Protocol is designed to counter");
        Check.True(TowerInfo.ProtocolAutoTriggerSummary(content.Towers["siege_mortar"].Protocol)
                .Contains("ONE IMPACT GROUP", StringComparison.Ordinal),
            "Mortar Auto requires enemies grouped tightly enough to share an impact");
        var breakerProtocol = TowerInfo.ProtocolBonuses(content.Towers["breaker_cannon"].Protocol, int.MaxValue);
        Check.True(breakerProtocol.Contains("PULSE 20", StringComparison.Ordinal) &&
            breakerProtocol.Contains("BREAK 4 · 5s", StringComparison.Ordinal) &&
            breakerProtocol.Contains("AREA 185", StringComparison.Ordinal),
            "Protocol Intel preserves instant damage and status payload");
        var breakerLiveProtocol = TowerInfo.ProtocolLiveSummary(content.Towers["breaker_cannon"].Protocol);
        Check.True(breakerLiveProtocol.Contains("PULSE 20 · AREA 185", StringComparison.Ordinal) &&
            breakerLiveProtocol.Contains("BREAK 4 · 5s", StringComparison.Ordinal),
            "live Protocol Intel prioritizes the immediate area payload and status");
        var shardProtocol = TowerInfo.ProtocolBonuses(content.Towers["shard_fan"].Protocol, int.MaxValue);
        Check.True(shardProtocol.Contains("FREE VOLLEY", StringComparison.Ordinal) &&
                   !shardProtocol.Contains("PULSE", StringComparison.Ordinal),
            "Shard Fan Protocol Intel describes its build-scaled opening volley");
        Check.True(TowerInfo.ProtocolEffectSummary(content.Towers["needle_turret"].Protocol, false)
                .StartsWith("WHEN ACTIVE", StringComparison.Ordinal),
            "ready Protocol Intel identifies its boost as conditional rather than currently applied");
        Check.True(TowerInfo.ProtocolEffectSummary(content.Towers["needle_turret"].Protocol, true)
                .StartsWith("ACTIVE EFFECT", StringComparison.Ordinal),
            "running Protocol Intel explicitly identifies its applied boost");
    }

    private static void TowerStatReference()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        foreach (var definition in content.Towers.Values)
        {
            foreach (var level in definition.Levels
                         .Concat(definition.Specializations.Select(choice => choice.Level))
                         .Concat(definition.Tier2Doctrines.Select(doctrine => definition.Levels[1].WithDoctrine(doctrine))))
            {
                var stats = TowerInfo.ComparisonStats(definition, level);
                Check.True(stats.Count > 0, $"{definition.Id} exposes live and upgrade statistics");
                Check.True(stats.All(stat =>
                        stat.Label.All(character => character is >= ' ' and <= '~') &&
                        stat.Value.All(character => character is >= ' ' and <= '~') &&
                        (stat.PreviousValue is null || stat.PreviousValue.All(character => character is >= ' ' and <= '~'))),
                    $"{definition.Id} combat stats use compiled browser glyphs");
            }
        }
    }

    private static void EmergencyPulsePlates()
    {
        var session = Session();
        var position = new Vector2(200, 30);
        Check.Equal("1 PLATE STORED | FIELD 0/16", UIManager.PulsePlateButtonLabel(session),
            "the starting Plate shows its stock without a Forge capacity");
        Check.Equal(PlacementFailure.None, session.ValidateTacticalPlacement(TacticalPlacementKind.PulsePlate, position), "road placement");
        Check.Equal(PlacementFailure.None, session.ValidateTacticalPlacement(TacticalPlacementKind.PulsePlate, new Vector2(250, 61)), "visible road edge placement");
        Check.Equal(PlacementFailure.MustBeOnPath, session.ValidateTacticalPlacement(TacticalPlacementKind.PulsePlate, new Vector2(200, 100)), "off-road rejection");
        Check.Equal(PlacementFailure.TooCloseToPathEndpoint, session.ValidateTacticalPlacement(TacticalPlacementKind.PulsePlate, new Vector2(20, 30)), "endpoint rejection");

        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var authoredSession = new GameSession(content, "foundry_loop");
        var pathEndpoint = authoredSession.Map.Definition.Path[^1].ToVector2();
        var sidebarCursor = new Vector2(GameConstants.SidebarX + 5, pathEndpoint.Y);
        Check.True(!authoredSession.TryResolvePulsePlatePlacement(sidebarCursor, out _),
            "sidebar plate control cannot snap onto a nearby authored path endpoint");
        Check.Equal(PlacementFailure.MustBeOnPath,
            authoredSession.ValidateTacticalPlacement(TacticalPlacementKind.PulsePlate, sidebarCursor),
            "sidebar coordinates are never valid tactical deployment coordinates");

        session.BeginEmergencyPlacement();
        session.HandleWorldInput(WorldInput(new Vector2(200, 100)));
        Check.Equal(PlacementFailure.MustBeOnPath, session.PlacementFailure, "invalid preview reports immediately");
        session.HandleWorldInput(WorldInput(new Vector2(250, 61)));
        Check.Equal(PlacementFailure.None, session.PlacementFailure, "valid preview clears prior failure immediately");
        session.HandleWorldInput(WorldInput(new Vector2(20, 61)));
        Check.Equal(PlacementFailure.None, session.PlacementFailure, "endpoint cursor snaps to legal clearance");
        Check.Nearly(48, session.PlacementPreviewPosition.X, "endpoint preview uses first legal path position");
        var deploymentCommands = new List<GameCommand>();
        session.HandleWorldInput(WorldInput(new Vector2(20, 61)) with { LeftPressed = true }, deploymentCommands.Add);
        Check.Equal(1, deploymentCommands.Count, "assisted plate click emits one command");
        Check.Nearly(48, deploymentCommands[0].X, "network command uses the visible snapped position");

        Check.True(session.TryDeployEmergencyDefense(position), "deploy stored plate");
        Check.Equal(0, session.EmergencyInventory, "stored plate consumed");
        Check.Equal(300, session.Economy.Credits, "stored plate costs no credits");
        var placementSession = Session();
        placementSession.EmergencyDefenses.Add(new PulsePlateInstance(999, position, placementSession.Content.Tactics.EmergencyDefense));
        Check.Equal(PlacementFailure.None, placementSession.ValidateTacticalPlacement(TacticalPlacementKind.PulsePlate, new Vector2(229, 30)), "near-adjacent plate placement");
        placementSession.BeginEmergencyPlacement();
        placementSession.HandleWorldInput(WorldInput(new Vector2(205, 61)));
        Check.Equal(PlacementFailure.None, placementSession.PlacementFailure, "occupied cursor snaps beside existing plate");
        Check.True(Vector2.Distance(placementSession.PlacementPreviewPosition, position) >= placementSession.Content.Tactics.EmergencyDefense.MinimumSpacing,
            "assisted placement respects plate spacing");
        placementSession.CancelPlacement();

        session.SpawnEnemy("enemy", 1, 1);
        session.Enemies[0].UpdateMovement(20, session.Map.Path);
        var system = new TacticalDefenseSystem();
        system.Update(0.4f, session);
        Check.Nearly(62, session.Enemies[0].Health, "first pulse damage");
        Check.Nearly(172, session.Enemies[0].DistanceAlongPath, "first pulse applies bounded knockback");
        Check.Nearly(0.30f, session.Enemies[0].StatusEffects.SlowFactor, "first pulse slows enemy");
        var plateBurst = session.Effects.Effects.Single(effect => effect.Kind == EffectKind.Splash);
        Check.Nearly(session.Content.Tactics.EmergencyDefense.BlastRadius, plateBurst.Radius,
            "plate burst communicates its exact affected radius");
        Check.Equal(1, session.EmergencyDefenses[0].ChargesRemaining, "one pulse remains");
        system.Update(0.01f, session);
        session.Enemies[0].StatusEffects.Update(2f);
        session.Enemies[0].UpdateMovement(4.8f, session.Map.Path);
        system.Update(0.2f, session);
        Check.Nearly(24, session.Enemies[0].Health, "durable enemy can trigger second pulse after re-crossing");
        Check.Equal(0, session.EmergencyDefenses.Count, "spent plate removed");

        Check.True(!session.TryDeployEmergencyDefense(new Vector2(300, 30)), "direct plate buying is unavailable between waves");

        var directSession = SessionWithWaves(2);
        var ui = new UIManager(null!);
        var plateHotkey = WorldInput(new Vector2(1100, 112)) with { EmergencyPressed = true };
        Check.True(directSession.TryDeployEmergencyDefense(new Vector2(200, 30)), "deploy stored plate before wave");
        Check.Equal("0 PLATES STORED | FIELD 1/16", UIManager.PulsePlateButtonLabel(directSession),
            "empty stock between waves shows the deployed Plate");
        directSession.BeginPlacement("tower");
        ui.HandleGameplayInput(plateHotkey, directSession);
        Check.True(directSession.PlacementTowerId == "tower" && directSession.TacticalPlacement == TacticalPlacementKind.None,
            "Q preserves tower placement when there are no Plates between waves");
        Check.True(directSession.StartNextWave(), "start wave for direct buying");
        Check.Equal("BUY 1 PLATE FOR 60 | FIELD 1/16", UIManager.PulsePlateButtonLabel(directSession),
            "the first direct purchase shows its quantity, current price and field count");
        ui.HandleGameplayInput(plateHotkey, directSession);
        Check.Equal(TacticalPlacementKind.PulsePlate, directSession.TacticalPlacement, "Q opens an affordable purchase");
        Check.True(directSession.TryDeployEmergencyDefense(new Vector2(300, 30)), "first direct plate purchase");
        Check.Equal(240, directSession.Economy.Credits, "first direct plate keeps accessible base cost");
        Check.Equal("BUY 1 PLATE FOR 75 | FIELD 2/16", UIManager.PulsePlateButtonLabel(directSession),
            "the next direct purchase displays the increased price");
        Check.True(directSession.TryDeployEmergencyDefense(new Vector2(330, 30)), "second direct plate purchase");
        Check.Equal(165, directSession.Economy.Credits, "second direct plate pays escalating cost");
        Check.Equal(90, directSession.CurrentEmergencyDirectPurchaseCost, "next direct plate price is visible and deterministic");
        Check.True(directSession.Economy.TrySpend(76), "leave one credit less than the next Plate price");
        Check.Equal("BUY 1 PLATE FOR 90 | FIELD 3/16", UIManager.PulsePlateButtonLabel(directSession),
            "an unaffordable Plate still shows its current price");
        directSession.BeginPlacement("tower");
        ui.HandleGameplayInput(plateHotkey, directSession);
        Check.True(directSession.PlacementTowerId == "tower" && directSession.TacticalPlacement == TacticalPlacementKind.None,
            "Q preserves tower placement when the next Plate is unaffordable");
        ResolveSingleEnemyWave(directSession);
        Check.True(directSession.StartNextWave(), "start next wave for direct-price reset");
        Check.Equal(60, directSession.CurrentEmergencyDirectPurchaseCost, "every wave starts at the same direct plate price");

        var chainSession = Session();
        var plateDefinition = chainSession.Content.Tactics.EmergencyDefense;
        chainSession.EmergencyDefenses.Add(new PulsePlateInstance(1, new Vector2(200, 30), plateDefinition));
        chainSession.EmergencyDefenses.Add(new PulsePlateInstance(2, new Vector2(172, 30), plateDefinition));
        chainSession.SpawnEnemy("enemy", 1, 1);
        chainSession.Enemies[0].UpdateMovement(20, chainSession.Map.Path);
        system.Update(0.4f, chainSession);
        Check.Nearly(172, chainSession.Enemies[0].DistanceAlongPath, "adjacent plate cannot chain a second knockback in the same moment");
        Check.Nearly(24, chainSession.Enemies[0].Health, "anti-chain plate still applies its damage and control");
        Check.True(chainSession.Enemies[0].KnockbackGraceRemaining > 0, "enemy receives a temporary knockback grace period");

        var bossSession = Session();
        Check.True(bossSession.TryDeployEmergencyDefense(new Vector2(200, 30)), "deploy boss test plate");
        bossSession.SpawnEnemy("enemy", 1, 1, "Boss");
        bossSession.Enemies[0].UpdateMovement(200f / bossSession.Enemies[0].CurrentSpeed, bossSession.Map.Path);
        system.Update(0.4f, bossSession);
        Check.Nearly(193, bossSession.Enemies[0].DistanceAlongPath, "boss receives only one quarter of standard plate knockback");

        var capSession = SessionWithWave();
        capSession.Content.Tactics.EmergencyDefense.MaximumActive = 3;
        capSession.Economy.AddCredits(1000);
        Check.True(capSession.StartNextWave(), "start wave for field-cap test");
        Check.True(capSession.TryDeployEmergencyDefense(new Vector2(100, 30)), "field plate one");
        Check.True(capSession.TryDeployEmergencyDefense(new Vector2(130, 30)), "field plate two");
        Check.True(capSession.TryDeployEmergencyDefense(new Vector2(160, 30)), "field plate three");
        Check.Equal(PlacementFailure.DefenseCapacityReached,
            capSession.ValidateTacticalPlacement(TacticalPlacementKind.PulsePlate, new Vector2(190, 30)), "active plate field cap");
        Check.Equal("0 PLATES STORED | FIELD 3/3", UIManager.PulsePlateButtonLabel(capSession),
            "a full field shows stock and the authored field limit even during a wave");
        Check.True(capSession.TryPlaceGenerator(new Vector2(50, 200)), "build a Forge with the field full");
        new TacticalDefenseSystem().Update(34.1f, capSession);
        Check.Equal("1/3 PLATES STORED | FIELD 3/3", UIManager.PulsePlateButtonLabel(capSession),
            "a full field still reports generated stock and Forge capacity");
        ui.HandleGameplayInput(plateHotkey, capSession);
        Check.True(capSession.SelectedGenerator is not null && capSession.TacticalPlacement == TacticalPlacementKind.None,
            "Q leaves the Forge selected when stock is available but the field is full");
    }

    private static void ChargeForgeProduction()
    {
        var session = SessionWithWave();
        session.BeginEmergencyPlacement();
        session.BeginGeneratorPlacement();
        Check.True(!session.CanUseForgeControl && session.TacticalPlacement == TacticalPlacementKind.PulsePlate,
            "an unaffordable Forge leaves the current placement selected");
        session.Economy.AddCredits(100);
        session.BeginGeneratorPlacement();
        Check.Equal(TacticalPlacementKind.ChargeForge, session.TacticalPlacement, "an affordable Forge can be selected for placement");
        var position = new Vector2(50, 200);
        Check.Equal(PlacementFailure.None, session.ValidateTacticalPlacement(TacticalPlacementKind.ChargeForge, position), "forge placement");
        Check.True(session.TryPlaceGenerator(position), "place forge");
        session.BeginEmergencyPlacement();
        session.BeginGeneratorPlacement();
        Check.True(session.SelectedGenerator == session.Generator && session.TacticalPlacement == TacticalPlacementKind.None,
            "opening an existing Forge clears pending Plate placement even with fewer credits than its purchase price");
        Check.Equal(80, session.Economy.Credits, "forge purchase cost");
        Check.Equal(1, session.EmergencyInventory, "initial inventory retained");
        Check.Equal("1/3 PLATES STORED | FIELD 0/16", UIManager.PulsePlateButtonLabel(session),
            "plate button distinguishes forge storage from active field capacity");

        var system = new TacticalDefenseSystem();
        var initialTimer = session.Generator!.ProductionRemaining;
        system.Update(20f, session);
        Check.Nearly(initialTimer, session.Generator.ProductionRemaining, "forge pauses between waves");
        Check.Equal(1, session.EmergencyInventory, "downtime cannot generate plates");
        Check.True(session.StartNextWave(), "start wave for forge production");
        system.Update(34.1f, session);
        Check.Equal(2, session.EmergencyInventory, "forge produces to capacity");
        Check.Equal("2/3 PLATES STORED | FIELD 0/16", UIManager.PulsePlateButtonLabel(session),
            "available Forge stock takes priority over the direct purchase during a wave");
        session.Economy.AddCredits(210);
        Check.True(session.TryUpgradeGenerator(), "upgrade forge");
        Check.Equal(4, session.Generator!.Level.Capacity, "upgraded storage");
        Check.Equal("2/4 PLATES STORED | FIELD 0/16", UIManager.PulsePlateButtonLabel(session),
            "Forge upgrades immediately update the displayed storage capacity");
        Check.Nearly(0.15f, session.Generator.Level.DefenseDamageBonus, "upgraded pulse damage");
    }

    private static void CheckpointRoundTrip()
    {
        var session = SessionWithWaves(2);
        Check.True(session.TryPlaceTower("tower", new Vector2(50, 200)), "checkpoint tower placement");
        var tower = session.Towers[0];
        Check.True(session.TryUpgradeTower(tower.Id), "checkpoint tower upgrade");
        Check.True(session.TrySetTargetMode(tower.Id, TargetMode.Armored), "checkpoint target mode");
        Check.True(session.TryToggleAutoProtocol(tower.Id), "checkpoint automatic protocol armed");
        Check.True(session.StartNextWave(), "start wave before checkpoint");
        ResolveSingleEnemyWave(session);
        var telemetryTarget = new EnemyInstance(99, session.Content.Enemies["enemy"], session.Map.Path, 1, 1);
        session.DamageResolver.Apply(telemetryTarget, new DamagePayload { Damage = 120, SourceTowerId = tower.Id });
        Check.True(session.CanSaveCheckpoint, "checkpoint is available between waves");

        var restored = GameSession.RestoreSaveGame(session.Content, session.CaptureSaveGame());
        Check.Equal(1, restored.CurrentWave, "saved wave restored");
        Check.Equal(session.Economy.Credits, restored.Economy.Credits, "saved credits restored");
        Check.Equal(session.Economy.TotalKills, restored.Economy.TotalKills, "saved kills restored");
        Check.Equal(1, restored.Towers.Count, "saved tower restored");
        Check.Equal(1, restored.Towers[0].LevelIndex, "saved tower level restored");
        Check.Equal(TargetMode.Armored, restored.Towers[0].TargetMode, "saved targeting restored");
        Check.Equal(restored.Towers[0].Id, restored.AutoOverdriveTowerId, "saved automatic protocol restored");
        Check.Nearly(tower.LifetimeDamage, restored.Towers[0].LifetimeDamage, "saved per-tower damage restored");
        Check.Equal(tower.LifetimeKills, restored.Towers[0].LifetimeKills, "saved per-tower kills restored");
        Check.Equal(1, restored.Statistics.Towers.Single().Purchases, "saved statistics restored");
        Check.True(restored.CanSaveCheckpoint, "restored state remains checkpoint-safe");

        var legacyForgeSession = SessionWithWaves(2);
        legacyForgeSession.Economy.AddCredits(2000);
        Check.True(legacyForgeSession.TryPlaceGenerator(new Vector2(50, 200)), "place legacy checkpoint forge");
        Check.True(legacyForgeSession.TryUpgradeGenerator(), "upgrade legacy checkpoint forge to level two");
        Check.True(legacyForgeSession.TryUpgradeGenerator(), "upgrade legacy checkpoint forge to level three");
        var currentForgeInterval = legacyForgeSession.Generator!.Level.ProductionSeconds;
        var legacyForgeSave = legacyForgeSession.CaptureSaveGame();
        legacyForgeSave.Generator!.ProductionRemaining = currentForgeInterval + 4;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreSaveGame(legacyForgeSession.Content, legacyForgeSave),
            "current checkpoints reject an out-of-range Forge timer");

        var strictNetworkForge = legacyForgeSession.CaptureCoOpState(0, 0, false);
        strictNetworkForge.Generator!.ProductionRemaining = currentForgeInterval + 4;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(
                legacyForgeSession.Content, strictNetworkForge, 2),
            "network snapshots still reject an out-of-range Forge timer");

        var authoredContent = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var edgeSession = new GameSession(authoredContent, "foundry_loop");
        var edgeSave = edgeSession.CaptureSaveGame();
        var edgeTower = authoredContent.Towers["frost_spire"];
        edgeSave.Towers.Add(new TowerSaveData
        {
            Id = 1,
            DefinitionId = edgeTower.Id,
            X = 70,
            Y = 174,
            InvestedCredits = edgeTower.PurchaseCost,
            TargetMode = TargetMode.First
        });
        edgeSave.NextTowerId = 2;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreSaveGame(authoredContent, edgeSave),
            "current checkpoints retain exclusive build-region edges");

        var overCapacitySave = edgeSession.CaptureSaveGame();
        var plateDefinition = authoredContent.Tactics.EmergencyDefense;
        for (var index = 0; index <= plateDefinition.MaximumActive; index++)
        {
            var distance = plateDefinition.EndpointClearance + 12f +
                           index * (edgeSession.Map.Path.TotalLength - 2 * (plateDefinition.EndpointClearance + 12f)) /
                           plateDefinition.MaximumActive;
            var position = edgeSession.Map.Path.GetPosition(distance);
            overCapacitySave.PulsePlates.Add(new PulsePlateSaveData
            {
                Id = index + 1,
                X = position.X,
                Y = position.Y,
                ChargesRemaining = plateDefinition.Charges
            });
        }
        overCapacitySave.NextEmergencyDefenseId = plateDefinition.MaximumActive + 2;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreSaveGame(authoredContent, overCapacitySave),
            "current checkpoints enforce the active Pulse Plate cap");

        var invalidLayout = session.CaptureSaveGame();
        invalidLayout.Towers[0].X = 500;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreSaveGame(session.Content, invalidLayout),
            "checkpoint reconstruction rejects defense positions outside the saved map");

        var invalidSpeed = session.CaptureSaveGame();
        invalidSpeed.Speed = 1.2f;
        Check.Throws<InvalidDataException>(() => GameSession.RestoreSaveGame(session.Content, invalidSpeed),
            "checkpoint reconstruction rejects simulation speed that would be silently normalized");
    }

    private static void IndependentSaveSlots()
    {
        var testRoot = Path.Combine(Path.GetTempPath(), "MaximalBastion.Tests", Guid.NewGuid().ToString("N"));
        var legacyRoot = Path.Combine(Path.GetTempPath(), "MaximalBastion.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            var solo = SessionWithWaves(2);
            Check.True(solo.StartNextWave(), "start solo slot wave");
            ResolveSingleEnemyWave(solo);

            var coOp = SessionWithWaves(2);
            coOp.ConfigureCoOp(1);
            Check.True(coOp.TryPlaceTower("tower", new Vector2(50, 200), 2), "place player-two tower before co-op save");
            Check.True(coOp.StartNextWave(), "start co-op slot wave");
            ResolveSingleEnemyWave(coOp);
            Check.True(coOp.CanSaveCheckpoint, "co-op host can save at a safe intermission");

            var repository = new SaveSlotRepository(testRoot);
            Check.True(!repository.Exists, "empty dynamic save repository reports no checkpoint");
            var emptySlots = repository.GetSlots();
            Check.Equal(2, emptySlots.Count, "an empty repository exposes one autosave and one manual slot");
            Check.True(!emptySlots.Single(slot => slot.Slot == SaveSlotRepository.AutosaveSlot).IsOccupied,
                "autosave begins empty");
            repository.Save(solo, 2);
            repository.Save(coOp, 4);
            Check.True(repository.Exists, "metadata-only existence check detects dynamic saves");
            var slots = repository.GetSlots();
            Check.Equal(4, slots.Count, "autosave, occupied manual saves, and the next manual slot are enumerated");
            Check.True(slots.Single(slot => slot.Slot == 2).IsOccupied, "solo slot is occupied");
            Check.True(!slots.Single(slot => slot.Slot == 2).IsCoOp, "solo metadata remains solo");
            Check.True(slots.Single(slot => slot.Slot == 4).IsCoOp, "co-op metadata is identified");
            Check.Equal(1, repository.FindFirstEmptySlot()!.Value, "new runs claim an empty slot instead of overwriting");

            foreach (var slot in new[] { 1, 3, 5, 6, 7, 8 })
                repository.Save(slot % 2 == 0 ? coOp : solo, slot);
            slots = repository.GetSlots();
            Check.Equal(10, slots.Count, "manual save list expands beyond the old five-slot limit beside autosave");
            Check.Equal(9, repository.FindFirstEmptySlot()!.Value, "full initial pages allocate a new slot instead of overwriting");
            Check.True(slots.Where(slot => slot.Slot is >= 1 and <= 8).All(slot => slot.IsOccupied),
                "all existing manual saves remain occupied after expansion");

            repository.Save(solo, SaveSlotRepository.AutosaveSlot);
            Check.True(repository.GetSlots().Single(slot => slot.Slot == SaveSlotRepository.AutosaveSlot).IsOccupied,
                "the dedicated autosave is independently discoverable");
            solo.Economy.AddCredits(7);
            repository.Save(solo, SaveSlotRepository.AutosaveSlot);
            Check.Equal(solo.Economy.Credits, repository.LoadData(SaveSlotRepository.AutosaveSlot).Economy.Credits,
                "autosave overwrites its single dedicated checkpoint");
            Check.True(repository.GetSlots().Single(slot => slot.Slot == 2).IsOccupied,
                "autosave updates do not overwrite manual slots");

            var duplicateSlot = repository.Duplicate(SaveSlotRepository.AutosaveSlot);
            Check.Equal(9, duplicateSlot, "autosave duplication claims the first empty numbered slot");
            Check.Equal(repository.LoadData(SaveSlotRepository.AutosaveSlot).Economy.Credits,
                repository.LoadData(duplicateSlot).Economy.Credits,
                "autosave duplication preserves the full checkpoint state");
            Check.True(repository.GetSlots().Single(slot => slot.Slot == SaveSlotRepository.AutosaveSlot).IsOccupied,
                "duplicating autosave leaves the rolling source intact");
            Check.True(repository.GetSlots().Single(slot => slot.Slot == duplicateSlot).IsOccupied,
                "autosave duplicate is exposed as a protected manual slot");
            var coOpDuplicateSlot = repository.Duplicate(4);
            Check.Equal(10, coOpDuplicateSlot, "manual duplication continues into the next empty numbered slot");
            Check.True(repository.GetSlots().Single(slot => slot.Slot == coOpDuplicateSlot).IsCoOp,
                "duplicating a co-op save preserves its hosted-match identity");
            Check.Equal(2, repository.Load(coOp.Content, coOpDuplicateSlot).Towers.Single().OwnerPlayerId,
                "co-op duplication preserves complete shared-defense state");
            slots = repository.GetSlots();

            var slotUi = new UIManager(null!);
            slotUi.ConfigureSaveSlots(slots, false);
            Check.Equal(UiAction.HostSavedGame,
                slotUi.HandleSaveSlots(WorldInput(new Vector2(595, 543)) with { LeftPressed = true }),
                "every readable checkpoint can reopen as an online host");
            Check.Equal(UiAction.DuplicateSaveSlot,
                slotUi.HandleSaveSlots(WorldInput(new Vector2(755, 543)) with { LeftPressed = true }),
                "load browser offers duplication for the selected autosave");
            slotUi.HandleSaveSlots(WorldInput(Vector2.Zero) with { NavigateDownPressed = true });
            Check.Equal(1, slotUi.SelectedSaveSlot, "save browser Down moves from autosave to the first manual slot");
            slotUi.HandleSaveSlots(WorldInput(Vector2.Zero) with { NavigateDownPressed = true });
            Check.Equal(2, slotUi.SelectedSaveSlot, "save browser Down selects the next slot");
            slotUi.HandleSaveSlots(WorldInput(Vector2.Zero) with { NavigateRightPressed = true });
            Check.Equal(5, slotUi.SelectedSaveSlot, "save browser Right advances to the next page after autosave");
            slotUi.HandleSaveSlots(WorldInput(Vector2.Zero) with { NavigateUpPressed = true });
            Check.Equal(4, slotUi.SelectedSaveSlot, "save browser Up crosses back to the previous page");
            slotUi.ConfigureSaveSlots(slots, false);
            Check.Equal(UiAction.ConfirmSaveSlot,
                slotUi.HandleSaveSlots(WorldInput(Vector2.Zero) with { EnterPressed = true }),
                "save browser Enter confirms the selected usable slot");
            Check.Equal(UiAction.None,
                slotUi.HandleSaveSlots(WorldInput(new Vector2(870, 600)) with { LeftPressed = true }),
                "next-page control changes pages without loading");
            Check.Equal(5, slotUi.SelectedSaveSlot, "second save page selects its first entry after autosave");
            Check.Equal(UiAction.None,
                slotUi.HandleSaveSlots(WorldInput(new Vector2(845, 543)) with { LeftPressed = true }),
                "first delete click arms confirmation");
            Check.Equal(UiAction.None, slotUi.HandleSaveSlots(WorldInput(Vector2.Zero) with { EnterPressed = true }),
                "Enter activates Cancel during delete confirmation");
            Check.Equal(UiAction.None,
                slotUi.HandleSaveSlots(WorldInput(new Vector2(845, 543)) with { LeftPressed = true }),
                "a canceled deletion needs a new confirmation");
            Check.Equal(UiAction.DeleteSaveSlot,
                slotUi.HandleSaveSlots(WorldInput(new Vector2(845, 543)) with { LeftPressed = true }),
                "second delete click confirms the selected save");

            Check.True(repository.Delete(6), "occupied dynamic slot can be deleted");
            Check.True(!File.Exists(repository.GetSlotPath(6)), "deleted save file is removed");
            Check.Equal(6, repository.FindFirstEmptySlot()!.Value, "deleted gap is reused before allocating a higher slot");
            Check.True(!repository.Delete(6), "deleting an already empty slot is harmless");

            var restoredSolo = repository.Load(solo.Content, 2);
            var restoredCoOp = repository.Load(coOp.Content, 4);
            Check.True(!restoredSolo.IsCoOp, "solo slot restores as solo");
            Check.True(restoredCoOp.IsCoOp, "co-op slot restores as a hosted co-op session");
            Check.Equal(2, restoredCoOp.Towers.Single().OwnerPlayerId, "co-op tower ownership survives slot restore");
            var coOpCredits = restoredCoOp.Economy.Credits;
            var coOpWave = restoredCoOp.CurrentWave;
            restoredCoOp.ConfigureSolo();
            Check.True(!restoredCoOp.IsCoOp && !restoredCoOp.IsCoOpPaused && restoredCoOp.LocalPlayerId == 1,
                "a co-op checkpoint can continue locally without shared-network state");
            Check.Equal(coOpCredits, restoredCoOp.Economy.Credits, "solo continuation preserves shared credits");
            Check.Equal(coOpWave, restoredCoOp.CurrentWave, "solo continuation preserves co-op wave progress");

            Directory.CreateDirectory(legacyRoot);
            var legacyRepository = new SaveSlotRepository(legacyRoot);
            var legacyData = solo.CaptureSaveGame();
            legacyData.SchemaVersion = SaveGameData.CurrentSchemaVersion - 1;
            legacyData.RunId = "";
            legacyData.DifficultyId = "";
            legacyData.ChallengeId = "";
            var legacyPath = Path.Combine(legacyRoot, "savegame.json");
            File.WriteAllText(legacyPath, JsonSerializer.Serialize(legacyData));
            var cleanSlots = legacyRepository.GetSlots();
            Check.True(cleanSlots.All(slot => !slot.IsOccupied),
                "legacy checkpoint files are ignored instead of resurrecting a deleted slot");
            Check.True(!legacyRepository.Exists, "ignored legacy checkpoints do not enable the load menu");
            Check.True(!File.Exists(legacyRepository.GetSlotPath(1)), "legacy checkpoint is never copied into a manual slot");

            Directory.CreateDirectory(legacyRepository.SavesDirectory);
            File.WriteAllText(legacyRepository.GetSlotPath(1), JsonSerializer.Serialize(legacyData));
            Check.True(legacyRepository.GetSlots().Single(slot => slot.Slot == 1).Error is not null,
                "outdated slot schemas are marked unreadable instead of migrated");
        }
        finally
        {
            if (Directory.Exists(testRoot)) Directory.Delete(testRoot, true);
            if (Directory.Exists(legacyRoot)) Directory.Delete(legacyRoot, true);
        }
    }

    private static void DoubleClickCheckpointLoading()
    {
        var ui = new UIManager(null!);
        SaveSlotInfo[] slots = [
            new(SaveSlotRepository.AutosaveSlot, true),
            new(1, true),
            new(2, true, IsCoOp: true),
            new(3, false),
            new(4, true, Error: "Unreadable checkpoint"),
            new(8, true)
        ];
        UiAction ClickRow(int row, int x = 600) =>
            ui.HandleSaveSlots(WorldInput(new Vector2(x, 160 + row * 76)) with { LeftPressed = true });

        ui.ConfigureSaveSlots(slots, writeMode: false);
        foreach (var row in new[] { 0, 1, 2 })
        {
            Check.Equal(UiAction.None, ClickRow(row), "one click selects a readable save without loading");
            Check.Equal(slots[row].Slot, ui.SelectedSaveSlot, "the clicked save is selected");
            ui.AdvanceVisualTime(0.15f);
            Check.Equal(UiAction.ConfirmSaveSlot, ClickRow(row, 602), "a nearby second click performs the default Load action");
        }
        foreach (var row in new[] { 3, 4 })
        {
            Check.Equal(UiAction.None, ClickRow(row), "an empty or unreadable row can be selected");
            Check.Equal(UiAction.None, ClickRow(row), "an empty or unreadable row cannot be double-clicked to load");
        }

        Check.Equal(UiAction.None, ClickRow(1), "a single click starts selection");
        ui.AdvanceVisualTime(0.75f);
        Check.Equal(UiAction.None, ClickRow(1), "slow clicks on one save do not load it");
        Check.Equal(UiAction.None, ClickRow(1, 750), "separate locations on one save do not form a double-click");
        Check.Equal(UiAction.None, ClickRow(2, 750), "rapid clicks on different rows do not load either save");
        ui.ConfigureSaveSlots(slots, writeMode: false, activeSlot: 2);
        Check.Equal(UiAction.None, ClickRow(2, 750), "reopening Load clears any pending double-click");
        ui.HandleSaveSlots(WorldInput(Vector2.Zero) with { NavigateUpPressed = true });
        Check.Equal(UiAction.None, ClickRow(2, 750), "keyboard navigation ends a pending double-click");
        ClickRow(0);
        ui.HandleSaveSlots(WorldInput(Vector2.Zero) with { NavigateRightPressed = true });
        Check.Equal(UiAction.None, ClickRow(0), "the same row position on a new page needs a fresh double-click");
        Check.Equal(UiAction.ConfirmSaveSlot, ClickRow(0), "a readable slot on a later page can be double-clicked");
        Check.Equal(8, ui.SelectedSaveSlot, "loading uses the slot's identity on the current page");

        ui.ConfigureSaveSlots(slots, writeMode: true);
        Check.Equal(UiAction.None, ClickRow(1), "a click in Save mode selects an existing slot");
        Check.Equal(UiAction.None, ClickRow(1), "double-clicking in Save mode cannot overwrite the slot");
        Check.Equal(UiAction.ConfirmSaveSlot, ui.HandleSaveSlots(WorldInput(Vector2.Zero) with { EnterPressed = true }),
            "explicit Save confirmation remains available");
    }

    private static void SaveSlotRecoveryBackup()
    {
        var testRoot = Path.Combine(Path.GetTempPath(), "MaximalBastion.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            var repository = new SaveSlotRepository(testRoot);
            var session = Session();
            var originalCredits = session.Economy.Credits;
            repository.Save(session, 1);
            session.Economy.AddCredits(25);
            repository.Save(session, 1);
            Check.True(File.Exists(repository.GetSlotBackupPath(1)), "overwriting a slot retains one recovery generation");

            File.WriteAllText(repository.GetSlotPath(1), "{ not valid json");
            var recovered = repository.LoadData(1);
            Check.Equal(originalCredits, recovered.Economy.Credits, "corrupt primary transparently loads its recovery generation");
            Check.True(repository.GetSlots().Single(slot => slot.Slot == 1).Error is null,
                "backup recovery keeps slot metadata usable");

            var recoveryGeneration = File.ReadAllText(repository.GetSlotBackupPath(1));
            session.Economy.AddCredits(25);
            repository.Save(session, 1);
            Check.Equal(recoveryGeneration, File.ReadAllText(repository.GetSlotBackupPath(1)),
                "saving after primary corruption preserves the known-good recovery generation");
            File.WriteAllText(repository.GetSlotPath(1), "{ corrupt again");
            Check.Equal(originalCredits, repository.LoadData(1).Economy.Credits,
                "preserved recovery remains usable after another interrupted primary");

            File.WriteAllText(repository.GetSlotPath(1), "{\"schemaVersion\":1}");
            Check.Equal(originalCredits, repository.LoadData(1).Economy.Credits,
                "parseable but structurally empty primary falls back to recovery");
            var semanticRecoveryGeneration = File.ReadAllText(repository.GetSlotBackupPath(1));
            repository.Save(session, 1);
            Check.Equal(semanticRecoveryGeneration, File.ReadAllText(repository.GetSlotBackupPath(1)),
                "semantic corruption cannot replace a known-good save recovery generation");

            var nestedCorruption = session.CaptureSaveGame();
            nestedCorruption.Statistics.Towers.Add(new RunTowerStatisticsSaveData
            {
                TowerId = "tower",
                DisplayName = "Tower",
                Specializations = null!
            });
            File.WriteAllText(repository.GetSlotPath(1), JsonSerializer.Serialize(nestedCorruption));
            Check.Equal(originalCredits, repository.LoadData(1).Economy.Credits,
                "parseable nested telemetry corruption falls back to recovery");
            var nestedRecoveryGeneration = File.ReadAllText(repository.GetSlotBackupPath(1));
            repository.Save(session, 1);
            Check.Equal(nestedRecoveryGeneration, File.ReadAllText(repository.GetSlotBackupPath(1)),
                "nested corruption cannot rotate over a valid checkpoint backup");

            var overflowedPlateIdentity = session.CaptureSaveGame();
            overflowedPlateIdentity.NextEmergencyDefenseId = GameConstants.ExhaustedPulsePlateNextId + 1;
            File.WriteAllText(repository.GetSlotPath(1), JsonSerializer.Serialize(overflowedPlateIdentity));
            Check.Equal(originalCredits, repository.LoadData(1).Economy.Credits,
                "Pulse Plate source-identity overflow is rejected and falls back to recovery");

            var incompatiblePrimary = session.CaptureSaveGame();
            incompatiblePrimary.MapId = "missing_from_current_content";
            File.WriteAllText(repository.GetSlotPath(1), JsonSerializer.Serialize(incompatiblePrimary));
            var contentRecovered = repository.Load(session.Content, 1);
            Check.Equal(originalCredits, contentRecovered.Economy.Credits,
                "content-incompatible primary falls back after full session reconstruction fails");
            Check.Equal(session.Map.Definition.Id, contentRecovered.Map.Definition.Id,
                "recovery generation restores its valid map identity");

            using (var oversized = File.Create(repository.GetSlotPath(1)))
                oversized.SetLength(SaveSlotRepository.MaximumSaveFileBytes + 1);
            Check.Equal(originalCredits, repository.LoadData(1).Economy.Credits,
                "oversized primary is rejected before allocation and falls back to recovery");

            File.Delete(repository.GetSlotPath(1));
            Check.True(repository.GetSlots().Single(slot => slot.Slot == 1).IsOccupied,
                "backup-only interrupted slot remains discoverable");
            Check.True(repository.Delete(1), "deleting a recovered slot removes its remaining generation");
            Check.True(!File.Exists(repository.GetSlotBackupPath(1)), "slot recovery copy is deleted with the slot");
        }
        finally
        {
            if (Directory.Exists(testRoot)) Directory.Delete(testRoot, true);
        }
    }

    private static void PersistentRunHistory()
    {
        var testRoot = Path.Combine(Path.GetTempPath(), "MaximalBastion.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            var repository = new RunHistoryRepository(testRoot);
            var first = new RunHistoryEntry
            {
                RunId = "run-a",
                CompletedAtUtc = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc),
                Victory = true,
                MapId = "foundry_loop",
                MapName = "Foundry Loop",
                DifficultyId = "normal",
                DifficultyName = "Normal",
                CurrentWave = 20,
                TotalWaves = 20,
                Lives = 8,
                StartingLives = 20,
                Kills = 1090,
                CreditsRemaining = 3000,
                CreditsEarned = 24000,
                CreditsSpent = 21000,
                SaleCreditsRecovered = 600,
                EarlyCallCredits = 180,
                ProtocolActivations = 24,
                PlateDeployments = 8,
                PlateDirectPurchases = 3,
                PlateTriggers = 14,
                PlateHits = 38,
                PlateKills = 5,
                PlateDamage = 640,
                ForgedCharges = 6,
                ForgePurchases = 1,
                ForgeUpgrades = 2,
                DefenseSeconds = 1234,
                TopTowerName = "Needle Turret",
                Towers =
                [
                    new RunHistoryTowerEntry
                    {
                        TowerId = "needle_turret",
                        DisplayName = "Needle Turret",
                        Purchases = 4,
                        Upgrades = 6,
                        CreditsSpent = 1200,
                        Hits = 900,
                        Kills = 300,
                        ProtocolActivations = 8,
                        Damage = 18000,
                        SupportDamageEquivalent = 200
                    }
                ],
                Enemies =
                [
                    new RunHistoryEnemyEntry { EnemyId = "t4_aegis", DisplayName = "Aegis", Kills = 20, Escapes = 1, LivesLost = 3 }
                ],
                FinalLayout = new RunHistoryLayoutSnapshot
                {
                    StoredPlates = 2,
                    AutoProtocolTowerId = 7,
                    Towers =
                    [
                        new TowerSaveData
                        {
                            Id = 7,
                            OwnerPlayerId = 2,
                            DefinitionId = "needle_turret",
                            X = 200,
                            Y = 240,
                            LevelIndex = 2,
                            DoctrineId = "needle_calibrator",
                            SpecializationId = "needle_rail",
                            TargetMode = TargetMode.Strongest,
                            InvestedCredits = 310,
                            LifetimeDamage = 18_000,
                            LifetimeKills = 300
                        }
                    ]
                }
            };
            repository.Upsert(first);
            repository.Upsert(first with
            {
                CompletedAtUtc = first.CompletedAtUtc.AddHours(1),
                Victory = false,
                IsEndless = true,
                CurrentWave = 31,
                Lives = 0,
                Kills = 2500,
                DefeatFieldRecorded = true,
                QueuedEnemiesRemaining = 3,
                RemainingEnemies =
                [
                    new RunHistoryRemainingEnemyEntry
                    {
                        EnemyId = "t4_aegis",
                        DisplayName = "Aegis",
                        Count = 4,
                        TotalHealth = 1040,
                        TotalMaxHealth = 2080,
                        TotalShield = 120,
                        FurthestProgress = 0.92f
                    }
                ]
            });
            var updated = repository.GetEntries().Single();
            Check.Equal(31, updated.CurrentWave, "endless continuation updates the original run record");
            Check.True(!updated.Victory && updated.IsEndless, "run conclusion changes from campaign clear to endless defeat");
            Check.Equal(24, updated.ProtocolActivations, "run history retains protocol usage");
            Check.True(updated.AutoProtocolUsed == true, "an armed receiver proves Auto use in an archived layout");
            Check.Equal(8, updated.PlateDeployments, "run history retains tactical deployments");
            Check.Nearly(640, updated.PlateDamage, "run history retains tactical damage");
            Check.Equal(6, updated.ForgedCharges, "run history retains forged charge output");
            Check.Equal(600, updated.SaleCreditsRecovered, "run history retains sale recovery");
            Check.Equal(3, updated.PlateDirectPurchases, "run history retains direct plate purchases");
            Check.Equal(14, updated.PlateTriggers, "run history retains plate triggers");
            Check.Equal(1, updated.Towers.Count, "run history retains per-tower statistics");
            Check.Equal(1, updated.Enemies.Count, "run history retains per-threat statistics");
            Check.True(updated.DefeatFieldRecorded && updated.QueuedEnemiesRemaining == 3,
                "run history identifies a complete defeat-field snapshot");
            Check.Equal(4, updated.RemainingEnemies.Single().Count,
                "run history retains every grouped enemy still on the field at defeat");
            Check.Nearly(0.5f, updated.RemainingEnemies.Single().TotalHealth /
                updated.RemainingEnemies.Single().TotalMaxHealth,
                "run history retains remaining health for pressure analysis");
            Check.Equal(1, updated.FinalLayout!.Towers.Count, "run history retains the final placed defense layout");
            Check.Equal(TargetMode.Strongest, updated.FinalLayout.Towers[0].TargetMode,
                "run history layout retains tower targeting and progression state");
            Check.True(File.Exists(repository.BackupPath), "run history retains a recovery generation");

            var legacyRepository = new RunHistoryRepository(Path.Combine(testRoot, "legacy"));
            Directory.CreateDirectory(legacyRepository.HistoryDirectory);
            File.WriteAllText(legacyRepository.HistoryPath,
                """
                [{
                  "runId": "legacy-run",
                  "completedAtUtc": "2026-01-01T10:00:00Z",
                  "victory": true,
                  "mapId": "foundry_loop",
                  "mapName": "Foundry Loop",
                  "difficultyId": "hard",
                  "difficultyName": "Hard",
                  "currentWave": 20,
                  "totalWaves": 20,
                  "lives": 4,
                  "startingLives": 20,
                  "kills": 1090,
                  "leaks": 0,
                  "creditsEarned": 22000,
                  "creditsSpent": 21000,
                  "defenseSeconds": 1200,
                  "topTowerName": "Siege Mortar",
                  "topTowerContribution": 120000
                }]
                """);
            var legacy = legacyRepository.GetEntries().Single();
            Check.Equal("standard", legacy.ChallengeId, "legacy history defaults to the standard directive");
            Check.Equal(0, legacy.EarlyCallCredits, "legacy history defaults missing early-call telemetry");
            Check.Equal(0, legacy.ProtocolActivations, "legacy history defaults missing protocol telemetry");
            Check.True(legacy.AutoProtocolUsed is null, "missing Auto history remains unknown");
            Check.Equal(0, legacy.PlateDeployments, "legacy history defaults missing plate telemetry");
            Check.Nearly(0, legacy.PlateDamage, "legacy history defaults missing plate damage");
            Check.Equal(0, legacy.ForgedCharges, "legacy history defaults missing forge telemetry");

            repository.Upsert(first with { RunId = "run-b", CompletedAtUtc = first.CompletedAtUtc.AddHours(2) });
            Check.Equal("run-b", repository.GetEntries()[0].RunId, "run history is newest first");
            var historyUi = new UIManager(null!);
            historyUi.ConfigureRunHistory(repository.GetEntries());
            Check.Equal("BEST ENDLESS 31",
                UIManager.BestRunLabel(repository.GetEntries(), "foundry_loop", "normal", "standard"),
                "title record chooses the deepest matching endless result");
            Check.Equal("", UIManager.BestRunLabel(repository.GetEntries(), "foundry_loop", "hard", "standard"),
                "title record does not mix difficulty profiles");
            historyUi.HandleRunHistory(WorldInput(Vector2.Zero) with { NavigateDownPressed = true });
            Check.Equal("run-a", historyUi.SelectedRunHistoryId!, "run history Down selects the next record");
            historyUi.HandleRunHistory(WorldInput(Vector2.Zero) with { NavigateUpPressed = true });
            Check.Equal("run-b", historyUi.SelectedRunHistoryId!, "run history Up returns to the previous record");
            historyUi.HandleRunHistory(WorldInput(new Vector2(400, 150)) with { LeftPressed = true });
            Check.True(!historyUi.IsRunHistoryDetailOpen, "clicking a run selects it without leaving the history list");
            historyUi.HandleRunHistory(WorldInput(new Vector2(480, 543)) with { LeftPressed = true });
            Check.True(historyUi.IsRunHistoryDetailOpen, "the View Run action opens the selected record's complete detail view");
            Check.Equal(UiAction.ViewRunHistoryField,
                historyUi.HandleRunHistory(WorldInput(new Vector2(480, 671)) with { LeftPressed = true }),
                "run details expose the archived final layout when one was captured");
            historyUi.HandleRunHistory(WorldInput(Vector2.Zero) with { EscapePressed = true });
            Check.True(!historyUi.IsRunHistoryDetailOpen, "Escape returns from run details to the history list");
            historyUi.HandleRunHistory(WorldInput(new Vector2(840, 543)) with { LeftPressed = true });
            Check.Equal(UiAction.None,
                historyUi.HandleRunHistory(WorldInput(new Vector2(640, 604)) with { LeftPressed = true }),
                "Cancel dismisses deletion without closing History");
            historyUi.HandleRunHistory(WorldInput(Vector2.Zero) with { EnterPressed = true });
            Check.True(historyUi.IsRunHistoryDetailOpen, "after cancellation Enter opens the selected record");
            Check.True(repository.Delete("run-a"), "individual history entries can be deleted");
            Check.Equal(1, repository.GetEntries().Count, "deleting history leaves unrelated records intact");

            var recoveryRepository = new RunHistoryRepository(Path.Combine(testRoot, "recovery"));
            recoveryRepository.Upsert(first);
            recoveryRepository.Upsert(first with { RunId = "run-b", CompletedAtUtc = first.CompletedAtUtc.AddHours(1) });
            File.WriteAllText(recoveryRepository.HistoryPath, "{ invalid history");
            recoveryRepository.Upsert(first with { RunId = "run-c", CompletedAtUtc = first.CompletedAtUtc.AddHours(2) });
            File.Delete(recoveryRepository.HistoryPath);
            Check.Equal("run-a", recoveryRepository.GetEntries().Single().RunId,
                "history update after primary corruption preserves its known-good recovery generation");

            var semanticRepository = new RunHistoryRepository(Path.Combine(testRoot, "semantic-recovery"));
            semanticRepository.Upsert(first);
            semanticRepository.Upsert(first with { RunId = "run-b", CompletedAtUtc = first.CompletedAtUtc.AddHours(1) });
            File.WriteAllText(semanticRepository.HistoryPath, "[{\"runId\":\"\"}]");
            semanticRepository.Upsert(first with { RunId = "run-c", CompletedAtUtc = first.CompletedAtUtc.AddHours(2) });
            File.Delete(semanticRepository.HistoryPath);
            Check.Equal("run-a", semanticRepository.GetEntries().Single().RunId,
                "semantic history corruption cannot replace a known-good recovery generation");

            var oversizedRepository = new RunHistoryRepository(Path.Combine(testRoot, "oversized-recovery"));
            oversizedRepository.Upsert(first);
            oversizedRepository.Upsert(first with { RunId = "run-b", CompletedAtUtc = first.CompletedAtUtc.AddHours(1) });
            using (var oversized = File.Create(oversizedRepository.HistoryPath))
                oversized.SetLength(RunHistoryRepository.MaximumHistoryFileBytes + 1);
            Check.Equal("run-a", oversizedRepository.GetEntries().Single().RunId,
                "oversized history primary is rejected before allocation and falls back to recovery");
            Check.Throws<ArgumentException>(() => oversizedRepository.Upsert(first with { RunId = "run-c", TopTowerName = new string('X', 129) }),
                "invalid caller-supplied history is rejected before writing");

            var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
            var session = new GameSession(content, "foundry_loop", "normal", "standard");
            var towerPosition = new Vector2(175, 193);
            Check.True(session.TryPlaceTower("ember_coil", towerPosition, 2),
                "history inspection source places a tower");
            Check.True(RunHistoryEntry.FromSession(session).AutoProtocolUsed == false,
                "a new run records that Auto has never been armed");
            Check.True(session.TryToggleAutoProtocol(session.Towers[0].Id), "arm the shared Auto receiver");
            var armedSave = session.CaptureSaveGame();
            armedSave.Statistics.AutoProtocolUsed = null;
            Check.True(GameSession.RestoreSaveGame(session.Content, armedSave).Statistics.AutoProtocolUsed == true,
                "an armed receiver in a legacy checkpoint proves past Auto use");
            Check.True(session.TryToggleAutoProtocol(session.Towers[0].Id), "disarm the shared Auto receiver");
            var archivedRun = RunHistoryEntry.FromSession(session);
            repository.Upsert(archivedRun);
            Check.True(repository.GetEntries().Single(run => run.RunId == session.RunId).AutoProtocolUsed == true &&
                       archivedRun.FinalLayout!.AutoProtocolTowerId == 0,
                "History retains past Auto use when the final layout has no armed receiver");
            Check.Equal(1, archivedRun.FinalLayout!.Towers.Count,
                "terminal capture creates a structured layout rather than a resolution-bound screenshot");
            var inspection = archivedRun.CreateInspectionSession(session.Content);
            Check.Equal(1, inspection.Towers.Count, "archived layout reconstructs its placed tower");
            Check.Equal(0, inspection.Enemies.Count, "archived layout intentionally omits terminal enemies");
            Check.Equal(0, inspection.Projectiles.Projectiles.Count, "archived layout intentionally omits terminal projectiles");
            inspection.HandleInspectionInput(WorldInput(towerPosition) with { LeftPressed = true });
            Check.Equal(inspection.Towers[0].Id, inspection.SelectedTower!.Id,
                "archived towers remain clickable for progression and lifetime-stat inspection");
            Check.Equal(2, inspection.SelectedTower.OwnerPlayerId,
                "archived tower inspection retains the original co-op builder identity");
            var runId = session.RunId;
            var restoredSave = GameSession.RestoreSaveGame(session.Content, session.CaptureSaveGame());
            Check.Equal(runId, restoredSave.RunId, "checkpoint restore preserves run identity");
            var restoredNetwork = GameSession.RestoreCoOpState(session.Content, session.CaptureCoOpState(4, 0, false), 2);
            Check.Equal(runId, restoredNetwork.RunId, "co-op resync preserves run identity");
            Check.True(restoredSave.Statistics.AutoProtocolUsed == true && restoredNetwork.Statistics.AutoProtocolUsed == true,
                "checkpoint and co-op restore preserve past Auto use after disarming");
            var snapshot = session.CaptureCoOpState(4, 0, false);
            snapshot.Statistics.AutoProtocolUsed = false;
            var neverArmed = GameSession.RestoreCoOpState(session.Content, snapshot, 2);
            Check.True(SessionChecksum.Compute(neverArmed, 4) != SessionChecksum.Compute(restoredNetwork, 4),
                "co-op checksums distinguish runs that armed and later disarmed Auto");
            snapshot.AutoOverdriveTowerId = session.Towers[0].Id;
            Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(session.Content, snapshot, 2),
                "co-op rejects an armed receiver paired with an explicit never-used flag");
            var legacySave = session.CaptureSaveGame();
            legacySave.Statistics.AutoProtocolUsed = null;
            var legacySession = GameSession.RestoreSaveGame(session.Content, legacySave);
            Check.True(legacySession.Statistics.AutoProtocolUsed is null && legacySession.TryToggleAutoProtocol(session.Towers[0].Id) &&
                       legacySession.Statistics.AutoProtocolUsed == true,
                "a legacy checkpoint with no receiver stays unknown until the player arms Auto");
        }
        finally
        {
            if (Directory.Exists(testRoot)) Directory.Delete(testRoot, true);
        }
    }

    private static void CareerMedalsAndRecords()
    {
        var mapIds = new[] { "foundry_loop", "crosswind_basin", "prism_circuit", "relay_divide" };
        var challengeIds = new[] { "standard", "close_quarters", "core_six", "no_reserves" };
        var difficultyIds = new[] { "easy", "normal", "hard", "bastion" };
        var towerIds = new[]
        {
            "needle_turret", "frost_spire", "shard_fan", "watchtower", "ember_coil",
            "breaker_cannon", "signal_beacon", "arc_relay", "siege_mortar", "prism_beam"
        };
        var runs = Enumerable.Range(0, 64).Select(index => new RunHistoryEntry
        {
            RunId = $"career-{index}",
            CompletedAtUtc = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc).AddDays(index),
            Victory = true,
            IsEndless = true,
            IsCoOp = true,
            MapId = mapIds[index % mapIds.Length],
            MapName = mapIds[index % mapIds.Length],
            DifficultyId = difficultyIds[index / 16],
            DifficultyName = difficultyIds[index / 16],
            ChallengeId = challengeIds[index / 4 % challengeIds.Length],
            ChallengeName = challengeIds[index / 4 % challengeIds.Length],
            CurrentWave = index == 0 ? 250 : 200,
            TotalWaves = GameConstants.CampaignWaveCount,
            Lives = index == 2 ? 3 : 18,
            StartingLives = 18,
            Leaks = 0,
            CreditsRemaining = index == 0 ? 10_000 : 6_000,
            EarlyCallCredits = 240,
            ProtocolActivations = index == 3 ? 0 : 20,
            PlateKills = index == 3 ? 0 : 50,
            ForgedCharges = index == 3 ? 0 : 10,
            DefenseSeconds = 900 + index * 10,
            Towers = towerIds.Take(index == 1 ? 4 : 10).Select(towerId => new RunHistoryTowerEntry
            {
                TowerId = towerId,
                DisplayName = towerId,
                Purchases = 1,
                Upgrades = index == 1 ? 0 : 2
            }).ToList(),
            FinalLayout = new RunHistoryLayoutSnapshot
            {
                Towers = towerIds.Select((towerId, towerIndex) => new TowerSaveData
                {
                    Id = towerIndex + 1,
                    DefinitionId = towerId,
                    DoctrineId = index % 2 == 0 ? "alpha" : "beta",
                    SpecializationId = index / 2 % 2 == 0 ? "alpha" : "beta",
                    IsApex = true
                }).ToList()
            }
        }).ToArray();

        var progress = CareerProgression.Analyze(runs);
        Check.Equal(64, progress.CampaignsSecured, "career record counts secured campaigns");
        Check.Equal(4, progress.MapsSecured, "career record counts unique secured arenas");
        Check.Equal(28, CareerProgression.AllMedals.Count, "career catalog exposes ordinary and exceptional run medals");
        Check.Equal(56, progress.Achievements.Count, "career catalog exposes a complete long-term goal ladder");
        Check.Equal(28, progress.MedalTypesUnlocked, "representative clears discover every run-medal type");
        Check.Equal(56, progress.AchievementsUnlocked, "representative career completes every achievement category");
        Check.True(progress.Achievements.All(achievement => achievement.IsUnlocked),
            "representative clears unlock every authored career achievement");
        Check.True(progress.Achievements.GroupBy(achievement => achievement.Category)
                .All(category => category.Count() == 8),
            "achievement pages form complete eight-goal categories");
        Check.True(progress.Achievements.All(achievement =>
                !achievement.Description.StartsWith("Earn the ", StringComparison.OrdinalIgnoreCase)),
            "career achievements do not duplicate a single run medal");
        var deepRunMedals = CareerProgression.MedalsFor(runs[0]).Select(medal => medal.Id).ToHashSet();
        Check.True(deepRunMedals.Contains("deep_endless") && deepRunMedals.Contains("apex_line") &&
                   deepRunMedals.Contains("century_hold") && deepRunMedals.Contains("allied_hold"),
            "a deep optimized co-op run earns its distinct endurance and alliance medals");
        Check.True(CareerProgression.MedalsFor(runs[1]).Any(medal => medal.Id == "bare_metal"),
            "a clear without permanent upgrades earns Bare Metal");
        Check.True(CareerProgression.MedalsFor(runs[60]).Any(medal => medal.Id == "entrenched_bastion"),
            "a Bastion Entrenched clear earns its exceptional directive medal");
        Check.Equal("career-0", progress.DeepestRun!.RunId, "career record identifies the deepest run");
        Check.Equal("career-0", progress.FastestClear!.RunId, "career record identifies the fastest clear");
        Check.Equal("career-0", progress.HighestReserveClear!.RunId, "career record identifies the highest reserve clear");
    }

    private static void TowerSpecializations()
    {
        var session = Session();
        Check.True(session.TryPlaceTower("tower", new Vector2(50, 200), 2), "player two places branch tower");
        var tower = session.Towers[0];
        Check.True(session.TryUpgradeTower(tower.Id, 2), "upgrade into branch point");
        Check.True(tower.RequiresSpecialization, "branch choice required at level two");
        Check.True(!session.TryUpgradeTower(tower.Id, 2), "linear final upgrade blocked");
        Check.True(session.TrySpecializeTower(tower.Id, "alpha", 1), "other player selects specialization");
        Check.Equal("alpha", tower.SpecializationId!, "specialization identity");
        Check.Equal(2, tower.LevelIndex, "specialization reaches final level");
        Check.Nearly(30, tower.Level.Damage, "specialization level stats active");
        Check.True(!session.TrySpecializeTower(tower.Id, "beta", 2), "branch choice is permanent");
        Check.Equal(1, session.Statistics.Towers.Single().Specializations["alpha"], "branch telemetry");
    }

    private static void TowerTierTwoDoctrines()
    {
        var session = Session();
        var definition = session.Content.Towers["tower"];
        definition.Tier2Doctrines = new List<TowerDoctrineDefinition>
        {
            new() { Id = "tempo", DisplayName = "Tempo Feed", ShortLabel = "TEMPO", Summary = "Faster", UpgradeCost = 50, DamageMultiplier = 0.9f, AttackSpeedMultiplier = 1.2f },
            new() { Id = "focus", DisplayName = "Focus Feed", ShortLabel = "FOCUS", Summary = "Harder", UpgradeCost = 50, DamageMultiplier = 1.2f, AttackSpeedMultiplier = 0.9f, RangeMultiplier = 1.1f }
        };
        Check.True(session.TryPlaceTower("tower", new Vector2(50, 200), 2), "place doctrine tower");
        var tower = session.Towers[0];
        Check.True(tower.RequiresDoctrine, "tier two requires an explicit doctrine");
        Check.True(!session.TryUpgradeTower(tower.Id, 1), "linear tier two upgrade is blocked");
        var localUi = new UIManager(null!);
        localUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { UpgradePressed = true }, session);
        Check.Equal("tempo", tower.DoctrineId!, "U chooses the first tier-two doctrine");
        Check.Equal(1, tower.LevelIndex, "doctrine reaches tier two");
        Check.Nearly(10.8f, tower.Level.Damage, "doctrine damage tradeoff active");
        Check.Nearly(1.32f, tower.Level.AttacksPerSecond, "doctrine cadence tradeoff active");
        Check.True(tower.RequiresSpecialization, "final role follows doctrine");
        localUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { UpgradePressed = true }, session);
        Check.Equal("alpha", tower.SpecializationId!, "U chooses the first final role");
        Check.Nearly(27, tower.Level.Damage, "doctrine persists into final role damage");
        Check.Nearly(1.44f, tower.Level.AttacksPerSecond, "doctrine persists into final role cadence");
        Check.Equal(1, session.Statistics.Towers.Single().Specializations["doctrine:tempo"], "doctrine telemetry");
        var restored = GameSession.RestoreSaveGame(session.Content, session.CaptureSaveGame());
        Check.Equal("tempo", restored.Towers[0].DoctrineId!, "checkpoint preserves doctrine");
        Check.Nearly(tower.Level.Damage, restored.Towers[0].Level.Damage, "checkpoint restores doctrine stats");
        var commandSession = Session();
        commandSession.Content.Towers["tower"].Tier2Doctrines = definition.Tier2Doctrines;
        Check.True(commandSession.TryPlaceTower("tower", new Vector2(50, 200)), "place network doctrine tower");
        var commandUi = new UIManager(null!);
        GameCommand? command = null;
        commandUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { AlternateUpgradePressed = true }, commandSession,
            value => command = value, 2);
        Check.True(command is { Type: GameCommandType.ChooseDoctrine, DoctrineId: "focus", PlayerId: 2 },
            "I routes the second doctrine through the co-op command stream");
        Check.True(GameCommandProcessor.Apply(commandSession, command!).Accepted, "co-op doctrine command accepted");
        Check.Equal("focus", commandSession.Towers[0].DoctrineId!, "co-op doctrine command applied");
        command = null;
        commandUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { AlternateUpgradePressed = true }, commandSession,
            value => command = value, 2);
        Check.True(command is { Type: GameCommandType.SpecializeTower, SpecializationId: "beta", PlayerId: 2 },
            "I routes the second final role through the co-op command stream");
        Check.True(GameCommandProcessor.Apply(commandSession, command!).Accepted, "co-op final-role command accepted");
        Check.Equal("beta", commandSession.Towers[0].SpecializationId!, "co-op final-role command applied");

        var branchMetrics = new TowerRunMetrics { TowerId = definition.Id };
        var branchTower = new TowerInstance(9, definition, Vector2.Zero);
        Check.True(branchTower.TryChooseDoctrine("tempo"), "telemetry tower chooses doctrine");
        branchMetrics.RecordBranchUpgrade(branchTower);
        Check.True(branchTower.TrySpecialize("alpha"), "telemetry tower chooses final role");
        branchMetrics.RecordBranchUpgrade(branchTower);
        Check.Equal(1, branchMetrics.Doctrines["tempo"], "simulation telemetry records doctrine choice");
        Check.Equal(1, branchMetrics.Specializations["alpha"], "simulation telemetry records final choice");
        Check.Equal(1, branchMetrics.BuildPaths["tempo>alpha"], "simulation telemetry records completed cross-tree path");
    }

    private static void EndlessApexUpgrades()
    {
        var seed = SessionWithWaves(GameConstants.CampaignWaveCount);
        seed.Content.Towers["tower"].Apex = new TowerApexDefinition
        {
            UpgradeCost = 800,
            DamageMultiplier = 1.25f,
            AttackSpeedMultiplier = 1.20f,
            RangeMultiplier = 1.08f,
            ProjectileSpeedMultiplier = 1.10f,
            UtilityMultiplier = 1.12f
        };
        seed.Content.Towers["tower"].Protocol = new TowerProtocolDefinition
        {
            DisplayName = "Apex Cycle",
            Summary = "Test Apex protocol",
            DurationSeconds = 4,
            CooldownSeconds = 10,
            AttackSpeedBonus = 0.5f,
            AutoTriggerCount = 1
        };
        seed.Content.Towers["tower"].Specializations.Single(choice => choice.Id == "alpha").Level.Range = 240;
        seed.Content.Challenges["no_reserves"] = new ChallengeDefinition
        {
            Id = "no_reserves",
            DisplayName = "Entrenched",
            TacticalSystemsEnabled = false,
            ProtocolsEnabled = false,
            SellingEnabled = false
        };
        seed.Content.Challenges["standard"] = new ChallengeDefinition
        {
            Id = "standard",
            DisplayName = "Standard",
            TacticalSystemsEnabled = true,
            ProtocolsEnabled = true,
            SellingEnabled = true
        };
        var fundamentals = new GameSession(seed.Content, challengeId: "no_reserves");
        var save = fundamentals.CaptureSaveGame();
        save.Economy.Credits = 10_000;
        save.Waves.CurrentWaveNumber = GameConstants.ApexUnlockWave - 1;
        var session = GameSession.RestoreSaveGame(seed.Content, save);

        Check.True(session.ApexUpgradesUnlocked, "Apex unlocks before the final campaign act");
        var activeWave = GameSession.RestoreSaveGame(seed.Content, save);
        Check.True(activeWave.StartNextWave(), "start the first final-act wave");
        Check.Equal(GameConstants.ApexUnlockWave, activeWave.CurrentWave, "wave 21 is active");
        Check.True(activeWave.ApexUpgradesUnlocked, "Apex remains available during final-act combat");
        Check.True(!session.ProtocolsEnabled && !session.TacticalSystemsEnabled,
            "Entrenched restrictions remain active alongside permanent Apex progression");
        Check.True(session.TryPlaceTower("tower", new Vector2(50, 200)), "place Apex test tower");
        var tower = session.Towers.Single();
        var apexUi = new UIManager(null!);
        GameCommand? apexCommand = null;
        apexUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { ApexPressed = true }, session,
            command => apexCommand = command, 2);
        Check.True(apexCommand is null, "Apex hotkey does not buy an ordinary tower upgrade");
        Check.True(session.TryUpgradeTower(tower.Id), "reach the tier two branch point");
        Check.True(session.TrySpecializeTower(tower.Id, "alpha"), "complete the tower's final role");
        var damageBefore = tower.Level.Damage;
        var rateBefore = tower.Level.AttacksPerSecond;
        var rangeBefore = tower.Level.Range;
        var investedBefore = tower.InvestedCredits;
        Check.True(session.CanApexUpgrade(tower), "maximum-level tower exposes its Apex promotion");
        apexCommand = null;
        apexUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { UpgradePressed = true }, session,
            command => apexCommand = command, 2);
        Check.True(apexCommand is null, "U remains reserved for ordinary and branch upgrades at Apex eligibility");
        apexUi.HandleGameplayInput(WorldInput(Vector2.Zero) with { ApexPressed = true }, session,
            command => apexCommand = command, 2);
        Check.True(apexCommand is { Type: GameCommandType.UpgradeTower } && apexCommand.EntityId == tower.Id,
            "Apex hotkey emits the shared co-op upgrade command for the selected tower");
        Check.True(GameCommandProcessor.Apply(session, apexCommand!).Accepted,
            "either co-op player can buy the shared Apex promotion through its hotkey");
        Check.True(tower.IsApex, "Apex identity is stored on the tower");
        Check.Nearly(damageBefore * 1.25f, tower.Level.Damage, "Apex damage multiplier");
        Check.Nearly(rateBefore * 1.20f, tower.Level.AttacksPerSecond, "Apex fire-rate multiplier");
        Check.Nearly(rangeBefore * 1.08f, tower.Level.Range, "Apex range multiplier");
        Check.Equal(investedBefore + 800, tower.InvestedCredits, "Apex cost contributes to investment and sale value");
        Check.Equal(1, session.Statistics.Towers.Single().Specializations["alpha"],
            "Apex telemetry does not duplicate the completed specialization");
        Check.True(!session.TryUpgradeTower(tower.Id), "Apex promotion is a one-time final upgrade");
        Check.True(!TowerInfo.ProgressionLabel(tower).StartsWith("APEX", StringComparison.Ordinal),
            "Apex status does not displace the authored progression path");

        session.SpawnEnemy("enemy", 1, 1);
        session.Update(0.1f);
        Check.True(tower.IsOverdriven, "Apex self-activates its Protocol under the authored trigger condition");
        Check.Nearly(0, session.OverdriveCooldownRemaining,
            "Apex self-activation does not consume the shared Protocol cooldown");
        Check.True(tower.ApexProtocolCooldownRemaining > tower.OverdriveRemaining,
            "Apex maintains an individual cooldown beyond its active window");
        Check.Equal(1, session.Statistics.ProtocolActivations,
            "Apex self-activation participates in Protocol telemetry");
        Check.True(session.Statistics.AutoProtocolUsed == false,
            "Apex self-activation does not count as arming the shared Auto receiver");
        session.Enemies.Clear();
        session.Projectiles.Clear();

        var restored = GameSession.RestoreSaveGame(seed.Content, session.CaptureSaveGame());
        Check.True(restored.Towers.Single().IsApex, "checkpoint preserves Apex progression");
        Check.Nearly(tower.Level.Damage, restored.Towers.Single().Level.Damage, "checkpoint restores Apex stats");
        Check.Nearly(tower.ApexProtocolCooldownRemaining,
            restored.Towers.Single().ApexProtocolCooldownRemaining,
            "checkpoint preserves the individual Apex Protocol cooldown");
        Check.True(restored.Towers.Single().IsOverdriven,
            "Entrenched checkpoints preserve autonomous Apex Protocol activity");
        var peer = GameSession.RestoreCoOpState(seed.Content, session.CaptureCoOpState(41, 0, false), 2);
        Check.True(peer.Towers.Single().IsApex, "co-op resynchronization preserves Apex progression");
        Check.Nearly(tower.ApexProtocolCooldownRemaining, peer.Towers.Single().ApexProtocolCooldownRemaining,
            "co-op resynchronization preserves the individual Apex Protocol cooldown");
        Check.Equal(SessionChecksum.Compute(session, 41), SessionChecksum.Compute(peer, 41),
            "Apex progression participates in deterministic co-op state");

        var standardSave = new GameSession(seed.Content).CaptureSaveGame();
        standardSave.Economy.Credits = 10_000;
        standardSave.Waves.CurrentWaveNumber = GameConstants.ApexUnlockWave - 1;
        var standard = GameSession.RestoreSaveGame(seed.Content, standardSave);
        Check.True(standard.TryPlaceTower("tower", new Vector2(50, 200)),
            "place standard Apex automation fixture");
        var standardApex = standard.Towers.Single();
        Check.True(standard.TryUpgradeTower(standardApex.Id) &&
                   standard.TrySpecializeTower(standardApex.Id, "alpha"),
            "complete standard Apex automation fixture");
        Check.True(standard.TryToggleAutoProtocol(standardApex.Id),
            "ordinary tier-three tower can occupy the shared automatic slot");
        Check.True(standard.TryUpgradeTower(standardApex.Id), "promote armed tower to Apex");
        Check.Equal(0, standard.AutoOverdriveTowerId,
            "Apex promotion releases the redundant shared automatic slot");
        Check.True(standard.TryPlaceTower("tower", new Vector2(100, 200)),
            "place ordinary shared-auto fixture");
        var sharedAuto = standard.Towers.Single(candidate => candidate.Id != standardApex.Id);
        Check.True(standard.TryToggleAutoProtocol(sharedAuto.Id), "arm a separate ordinary tower");
        Check.True(!standard.TryToggleAutoProtocol(standardApex.Id),
            "Apex towers cannot waste the shared automatic slot");
        Check.Equal(sharedAuto.Id, standard.AutoOverdriveTowerId,
            "rejected Apex arming leaves the ordinary shared-auto selection intact");
        Check.True(standard.TryOverdriveTower(sharedAuto.Id), "start the shared Protocol cooldown");
        standard.SpawnEnemy("enemy", 1, 1);
        standard.Update(0.1f);
        Check.True(standardApex.IsOverdriven,
            "Apex self-activation remains available while the shared Protocol is active and cooling down");
        Check.Equal(sharedAuto.Id, standard.AutoOverdriveTowerId,
            "Apex self-activation does not replace the manually armed tower");
        Check.Equal(2, standard.Statistics.ProtocolActivations,
            "shared and independent Apex activations are both recorded");
        standard.Enemies.Clear();
        standard.Projectiles.Clear();
        for (var index = 0; index < 41; index++) standard.Update(0.1f);
        Check.True(!standardApex.IsOverdriven && standardApex.ApexProtocolCooldownRemaining > 0,
            "Apex active duration ends before its individual cooldown");
        Check.True(!standard.TryOverdriveTower(standardApex.Id),
            "manual activation cannot bypass an Apex tower's individual cooldown");
        for (var index = 0; index < 60; index++) standard.Update(0.1f);
        Check.True(standard.TryOverdriveTower(standardApex.Id),
            "an Apex tower can still be activated manually after both cooldowns are ready");
    }

    private static void TowerOverdrive()
    {
        var session = Session();
        Check.True(session.TryPlaceTower("tower", new Vector2(50, 200), 2), "place overdrive tower");
        var tower = session.Towers[0];
        Check.True(session.TryOverdriveTower(tower.Id, 1), "other player activates overdrive");
        Check.Nearly(1.75f, session.GetEffectiveAttacksPerSecond(tower), "overdrive rate bonus");
        Check.Equal(1, session.Statistics.Towers.Single().Overdrives, "overdrive telemetry");
        Check.Equal(1, session.Statistics.ProtocolActivations, "run-wide protocol telemetry");
        Check.True(!session.TryOverdriveTower(tower.Id, 2), "overdrive cooldown enforced");
        for (var index = 0; index < 51; index++) session.Update(0.1f);
        Check.True(!tower.IsOverdriven, "overdrive duration expires");
        Check.True(session.OverdriveCooldownRemaining > 0, "cooldown outlasts effect");
        for (var index = 0; index < 130; index++) session.Update(0.1f);
        Check.True(session.TryOverdriveTower(tower.Id, 2), "overdrive recharges");
        Check.Equal(2, session.Statistics.ProtocolActivations, "run-wide protocol count accumulates");

        var automatic = Session();
        automatic.Content.Towers["tower"].Levels[0].Range = 220;
        automatic.Content.Towers["tower"].Protocol = new TowerProtocolDefinition
        {
            DisplayName = "Test Pulse",
            Summary = "Test protocol",
            DurationSeconds = 4,
            CooldownSeconds = 10,
            AttackSpeedBonus = 0.5f,
            DamageBonus = 0.25f,
            AutoTriggerCount = 1,
            BurstRadius = 250,
            BurstDamage = 10
        };
        Check.True(automatic.TryPlaceTower("tower", new Vector2(50, 200)), "place automatic protocol tower");
        var automaticTower = automatic.Towers[0];
        Check.True(automatic.TryToggleAutoProtocol(automaticTower.Id, 2), "arm automatic protocol from player two");
        automatic.SpawnEnemy("enemy", 1, 1);
        automatic.Update(0.1f);
        Check.True(automaticTower.IsOverdriven, "automatic protocol activates under configured pressure");
        Check.Nearly(1.5f, automatic.GetEffectiveAttacksPerSecond(automaticTower), "protocol-specific rate bonus");
        Check.Nearly(12.5f, automatic.GetEffectiveDamage(automaticTower, 10), "protocol-specific damage bonus");
        Check.True(automatic.Enemies[0].Health < automatic.Enemies[0].MaxHealth, "protocol activation pulse applies damage");
        var protocolBurst = automatic.Effects.Effects.Single(effect => effect.Kind == EffectKind.Splash);
        Check.Nearly(250, protocolBurst.Radius, "area protocol communicates its exact affected radius");

        var supportAutomatic = Session();
        supportAutomatic.Economy.AddCredits(1_000);
        supportAutomatic.Content.Towers["tower"].Levels[0].Range = 220;
        supportAutomatic.Content.Towers["beacon"] = AutoProtocolBeaconDefinition();
        Check.True(supportAutomatic.TryPlaceTower("tower", new Vector2(30, 90)), "place first engaged Beacon recipient");
        Check.True(supportAutomatic.TryPlaceTower("tower", new Vector2(100, 90)), "place second engaged Beacon recipient");
        Check.True(supportAutomatic.TryPlaceTower("beacon", new Vector2(60, 180)), "place automatic Signal Beacon");
        var automaticBeacon = supportAutomatic.Towers.Single(tower => tower.IsSupport);
        Check.True(supportAutomatic.TryToggleAutoProtocol(automaticBeacon.Id), "arm recipient-aware Beacon protocol");
        supportAutomatic.SpawnEnemy("enemy", 1, 1);
        supportAutomatic.Update(0.1f);
        Check.True(automaticBeacon.IsOverdriven,
            "Beacon Auto activates when two supported towers engage even a single shared threat");

        var loneSupportAutomatic = Session();
        loneSupportAutomatic.Economy.AddCredits(1_000);
        loneSupportAutomatic.Content.Towers["tower"].Levels[0].Range = 220;
        loneSupportAutomatic.Content.Towers["beacon"] = AutoProtocolBeaconDefinition();
        Check.True(loneSupportAutomatic.TryPlaceTower("tower", new Vector2(30, 90)), "place lone Beacon recipient");
        Check.True(loneSupportAutomatic.TryPlaceTower("beacon", new Vector2(60, 180)), "place lone-recipient Beacon");
        var loneBeacon = loneSupportAutomatic.Towers.Single(tower => tower.IsSupport);
        Check.True(loneSupportAutomatic.TryToggleAutoProtocol(loneBeacon.Id), "arm lone-recipient Beacon protocol");
        for (var index = 0; index < 5; index++) loneSupportAutomatic.SpawnEnemy("enemy", 1, 1);
        loneSupportAutomatic.Update(0.1f);
        Check.True(!loneBeacon.IsOverdriven,
            "Beacon Auto conserves the shared cooldown for one lightly pressured recipient");
        loneSupportAutomatic.SpawnEnemy("enemy", 1, 1);
        loneSupportAutomatic.Update(0.1f);
        Check.True(loneBeacon.IsOverdriven,
            "Beacon Auto still activates when one supported tower faces six threats by itself");
    }

    private static TowerDefinition AutoProtocolBeaconDefinition() => new()
    {
        Id = "beacon",
        DisplayName = "Test Beacon",
        Role = "Support aura",
        Behavior = "aura",
        PurchaseCost = 100,
        Protocol = new TowerProtocolDefinition
        {
            DisplayName = "Network Test",
            Summary = "Tests recipient-aware automatic activation",
            DurationSeconds = 4,
            CooldownSeconds = 10,
            AuraAttackSpeedBonus = 0.2f,
            AutoTriggerMode = ProtocolAutoTriggerModes.EngagedRecipients,
            AutoTriggerCount = 2,
            AutoTriggerTargetCount = 6
        },
        Levels = new List<TowerLevelDefinition>
        {
            new() { AuraRange = 145, AuraAttackSpeedBonus = 0.15f, AuraRangeBonus = 0.1f }
        }
    };

    private static void AuthoredTowerProtocols()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var authored = new ContentLoader(root).Load();
        var fixture = Session();
        var content = new GameContent
        {
            Towers = authored.Towers,
            Enemies = fixture.Content.Enemies,
            Map = fixture.Content.Map,
            Waves = fixture.Content.Waves,
            Tactics = authored.Tactics
        };
        var verified = 0;

        foreach (var definition in authored.Towers.Values)
        {
            var session = new GameSession(content);
            session.ConfigureCoOp(1);
            session.Economy.AddCredits(2_000);
            Check.True(session.TryPlaceTower(definition.Id, new Vector2(50, 90), 2, false),
                $"place {definition.Id} for Protocol verification");
            var tower = session.Towers.Single();
            TowerInstance? recipient = null;
            if (tower.IsSupport)
            {
                Check.True(session.TryPlaceTower("needle_turret", new Vector2(110, 90), 1, false),
                    "place Signal Beacon Protocol recipient");
                recipient = session.Towers.Single(candidate => candidate.Id != tower.Id);
                session.Update(0);
            }

            session.SpawnEnemy("enemy", 1, 1);
            var enemy = session.Enemies.Single();
            enemy.UpdateMovement(5, session.Map.Path);
            var baseRate = recipient is null
                ? session.GetEffectiveAttacksPerSecond(tower)
                : session.GetEffectiveAttacksPerSecond(recipient);
            var baseRange = recipient is null
                ? session.GetEffectiveRange(tower)
                : session.GetEffectiveRange(recipient);
            var baseDamage = session.GetEffectiveDamage(tower, MathF.Max(1, tower.Level.Damage));
            var basePierce = session.GetEffectiveArmorPierce(tower, tower.Level.ArmorPierce);
            var baseHealth = enemy.Health;

            Check.True(session.SetCoOpPaused(true, 1), $"pause {definition.Id} Protocol fixture");
            Check.True(session.TryOverdriveTower(tower.Id, 1), $"activate {definition.Protocol.DisplayName}");
            session.Update(0);
            Check.Nearly(definition.Protocol.DurationSeconds, tower.OverdriveRemaining,
                $"{definition.Id} authored Protocol duration");
            Check.Nearly(definition.Protocol.CooldownSeconds, session.OverdriveCooldownRemaining,
                $"{definition.Id} authored shared cooldown");

            var boostedRate = recipient is null
                ? session.GetEffectiveAttacksPerSecond(tower)
                : session.GetEffectiveAttacksPerSecond(recipient);
            var boostedRange = recipient is null
                ? session.GetEffectiveRange(tower)
                : session.GetEffectiveRange(recipient);
            var boostedDamage = session.GetEffectiveDamage(tower, MathF.Max(1, tower.Level.Damage));
            var boostedPierce = session.GetEffectiveArmorPierce(tower, tower.Level.ArmorPierce);
            var protocol = definition.Protocol;
            var changedGameplay = boostedRate > baseRate || boostedRange > baseRange || boostedDamage > baseDamage ||
                boostedPierce > basePierce || enemy.Health < baseHealth || enemy.StatusEffects.Active.Count > 0;
            Check.True(changedGameplay, $"{definition.Id} Protocol has a real gameplay effect");

            if (protocol.BurstDamage > 0)
                Check.True(enemy.Health < baseHealth, $"{definition.Id} burst damages a nearby enemy");
            if (!string.IsNullOrWhiteSpace(protocol.BurstStatus))
            {
                Check.True(Enum.TryParse<StatusType>(protocol.BurstStatus, true, out var expectedStatus),
                    $"{definition.Id} authored Protocol status is recognized");
                Check.True(enemy.StatusEffects.Active.Any(status => status.Type == expectedStatus && status.SourceId == tower.Id),
                    $"{definition.Id} burst applies its authored status");
            }

            var snapshot = session.CaptureCoOpState(31, 0, false);
            var peer = GameSession.RestoreCoOpState(content, snapshot, 2);
            Check.Equal(SessionChecksum.Compute(session, 31), SessionChecksum.Compute(peer, 31),
                $"{definition.Id} active Protocol effect survives co-op reconstruction");
            verified++;
        }

        Check.Equal(10, verified, "every authored tower Protocol is mechanically verified");
    }

    private static void ShardFanActivationVolley()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ContentData");
        var authored = new ContentLoader(root).Load();
        var fixture = Session();
        var content = new GameContent
        {
            Towers = authored.Towers,
            Enemies = fixture.Content.Enemies,
            Map = fixture.Content.Map,
            Waves = fixture.Content.Waves,
            Tactics = authored.Tactics
        };
        var session = new GameSession(content);
        var definition = authored.Towers["shard_fan"];
        var tower = new TowerInstance(1, definition, new Vector2(50, 90));
        Check.True(tower.TryChooseDoctrine("shard_temper") && tower.TrySpecialize("lance_fan") && tower.TryApexUpgrade(),
            "create an Apex Piercing Shards Protocol fixture");
        session.Towers.Add(tower);
        session.SpawnEnemy("enemy", 1, 1);
        session.Enemies.Single().UpdateMovement(5, session.Map.Path);
        tower.CooldownRemaining = 0.37f;

        Check.True(session.TryOverdriveTower(tower.Id), "activate Razorstorm");
        Check.Equal(tower.Level.PelletCount, session.Projectiles.Projectiles.Count,
            "Razorstorm fires the current build's complete fan");
        Check.Nearly(0.37f, tower.CooldownRemaining, "Razorstorm volley does not delay the next scheduled attack");
        var expectedDamage = session.GetEffectiveDamage(tower, tower.Level.Damage);
        var expectedPierce = session.GetEffectiveArmorPierce(tower, tower.Level.ArmorPierce);
        foreach (var projectile in session.Projectiles.Projectiles)
        {
            Check.Nearly(expectedDamage, projectile.Payload.Damage,
                "Razorstorm volley uses current build and active Protocol damage");
            Check.Nearly(expectedPierce, projectile.Payload.ArmorPierce,
                "Razorstorm volley uses current build armor pierce");
        }
    }

    private static GameContent DefeatTelemetryContent(GameContent authored)
    {
        var map = new MapDefinition
        {
            Id = "telemetry_test",
            DisplayName = "Telemetry Test",
            Path = [Point(0, 200), Point(300, 200)],
            PathWidth = 56,
            BuildableRegions = [new RectangleData { X = 40, Y = 300, Width = 220, Height = 120 }],
            StartingCredits = 300,
            Background = new BackgroundData()
        };
        var fast = Enemy("fast", 100, 300, 0, 0, 0);
        var armored = Enemy("armored", 100, 10, 0, 5, 20);
        return new GameContent
        {
            Towers = authored.Towers,
            Enemies = new Dictionary<string, EnemyDefinition>
            {
                [fast.Id] = fast,
                [armored.Id] = armored
            },
            Map = map,
            Waves = new WaveSetDefinition
            {
                Waves =
                [
                    new WaveDefinition
                    {
                        Number = 3,
                        Archetype = "Telemetry",
                        HealthMultiplier = 2,
                        SpeedMultiplier = 1,
                        Groups =
                        [
                            new WaveGroupDefinition { EnemyId = fast.Id, Rank = "Elite", Count = 2, SpawnInterval = 0 },
                            new WaveGroupDefinition { EnemyId = armored.Id, Count = 3, SpawnInterval = 1, DelayBefore = 5 }
                        ]
                    }
                ]
            },
            Difficulties = new Dictionary<string, DifficultyDefinition>(StringComparer.OrdinalIgnoreCase)
            {
                ["bastion"] = new DifficultyDefinition
                {
                    Id = "bastion",
                    DisplayName = "Bastion",
                    EnemyHealthMultiplier = 1.12f,
                    EnemySpeedMultiplier = 1.02f,
                    StartingCreditsMultiplier = 1,
                    StartingLives = 1
                }
            },
            Challenges = new Dictionary<string, ChallengeDefinition>(StringComparer.OrdinalIgnoreCase)
            {
                ["close_quarters"] = new ChallengeDefinition
                {
                    Id = "close_quarters",
                    DisplayName = "Signal Gauntlet",
                    StartingCreditsMultiplier = 1,
                    TacticalSystemsEnabled = true,
                    ProtocolsEnabled = true,
                    SellingEnabled = true,
                    CounterPressureEnabled = true
                }
            },
            Tactics = authored.Tactics
        };
    }

    private static GameContent FatalEscapeTelemetryContent(GameContent authored)
    {
        var content = DefeatTelemetryContent(authored);
        var fatalA = Enemy("fatal_a", 100, 280, 0, 5, 20);
        var fatalB = Enemy("fatal_b", 100, 310, 0, 5, 20);
        var fatalC = Enemy("fatal_c", 100, 350, 0, 5, 20);
        content.Enemies.Clear();
        content.Enemies.Add(fatalA.Id, fatalA);
        content.Enemies.Add(fatalB.Id, fatalB);
        content.Enemies.Add(fatalC.Id, fatalC);
        content.Waves.Waves =
        [
            new WaveDefinition
            {
                Number = 3,
                Archetype = "Fatal Escape",
                HealthMultiplier = 2,
                SpeedMultiplier = 1,
                Groups =
                [
                    new WaveGroupDefinition
                    {
                        EnemyId = fatalA.Id,
                        Rank = "Elite",
                        Count = 1,
                        SpawnInterval = 0
                    },
                    new WaveGroupDefinition
                    {
                        EnemyId = fatalB.Id,
                        Rank = "Elite",
                        Count = 1,
                        SpawnInterval = 0
                    },
                    new WaveGroupDefinition
                    {
                        EnemyId = fatalC.Id,
                        Rank = "Elite",
                        Count = 1,
                        SpawnInterval = 0
                    }
                ]
            }
        ];
        return content;
    }

    private static GameSession SaleBehaviorCheckpointSession()
    {
        static List<TowerLevelDefinition> Levels() =>
        [
            new TowerLevelDefinition { Range = 10, Damage = 1, AttacksPerSecond = 1, UpgradeCost = 10 },
            new TowerLevelDefinition { Range = 10, Damage = 1, AttacksPerSecond = 1, UpgradeCost = 10 },
            new TowerLevelDefinition { Range = 10, Damage = 1, AttacksPerSecond = 1 }
        ];

        var apexCandidate = new TowerDefinition
        {
            Id = "apex_candidate",
            DisplayName = "Apex Candidate",
            PurchaseCost = 100,
            Levels = Levels(),
            Specializations =
            [
                new TowerSpecializationDefinition
                {
                    Id = "alpha",
                    DisplayName = "Alpha",
                    ShortLabel = "ALPHA",
                    Summary = "Apex fixture",
                    UpgradeCost = 10,
                    Level = new TowerLevelDefinition { Range = 10, Damage = 1, AttacksPerSecond = 1 }
                }
            ],
            Apex = new TowerApexDefinition
            {
                UpgradeCost = 100,
                DamageMultiplier = 1.2f,
                AttackSpeedMultiplier = 1.2f,
                RangeMultiplier = 1.1f
            }
        };
        var frost = new TowerDefinition
        {
            Id = "frost_spire",
            DisplayName = "Checkpoint Frost",
            PurchaseCost = 100,
            Levels = Levels()
        };
        var filler = new TowerDefinition
        {
            Id = "filler",
            DisplayName = "Established Defense",
            PurchaseCost = 100,
            Levels = Levels()
        };
        var enemy = Enemy("sale_target", 1_000_000, 180, 0, 0, 0);
        var content = new GameContent
        {
            Towers = new Dictionary<string, TowerDefinition>(StringComparer.OrdinalIgnoreCase)
            {
                [apexCandidate.Id] = apexCandidate,
                [frost.Id] = frost,
                [filler.Id] = filler
            },
            Enemies = new Dictionary<string, EnemyDefinition>(StringComparer.OrdinalIgnoreCase)
            {
                [enemy.Id] = enemy
            },
            Map = new MapDefinition
            {
                Id = "sale_behavior",
                DisplayName = "Sale Behavior",
                Path = [Point(0, 30), Point(900, 30)],
                PathWidth = 56,
                BuildableRegions = [new RectangleData { X = 20, Y = 110, Width = 900, Height = 570 }],
                StartingCredits = 10_000,
                StartingLives = 20,
                Background = new BackgroundData()
            },
            Waves = new WaveSetDefinition
            {
                Waves = Enumerable.Range(1, GameConstants.CampaignWaveCount).Select(number => new WaveDefinition
                {
                    Number = number,
                    Archetype = "Sale fixture",
                    Groups = [new WaveGroupDefinition { EnemyId = enemy.Id, Count = 1, SpawnInterval = 0 }]
                }).ToList()
            }
        };
        var setup = new GameSession(content);
        var positions = Enumerable.Range(0, 24)
            .Select(index => new Vector2(60 + index % 8 * 105, 150 + index / 8 * 180))
            .ToArray();
        Check.True(setup.TryPlaceTower(apexCandidate.Id, positions[0], selectPlaced: false),
            "place sale fixture Apex candidate");
        var apexTower = setup.Towers.Single();
        Check.True(apexTower.TryUpgrade() && apexTower.TrySpecialize("alpha"),
            "prepare sale fixture Apex candidate");
        Check.True(setup.TryPlaceTower(frost.Id, positions[1], selectPlaced: false),
            "place sale fixture Frost");
        foreach (var position in positions.Skip(2))
        {
            Check.True(setup.TryPlaceTower(filler.Id, position, selectPlaced: false),
                "place established sale fixture tower");
            var established = setup.Towers[^1];
            Check.True(established.TryUpgrade() && established.TryUpgrade(),
                "prepare established sale fixture tower");
        }

        var checkpoint = setup.CaptureSaveGame();
        checkpoint.Waves.CurrentWaveNumber = GameConstants.CampaignWaveCount - 1;
        checkpoint.Economy.Credits = 40;
        checkpoint.Economy.Lives = 20;
        checkpoint.EmergencyInventory = 0;
        checkpoint.EmergencyDirectPurchasesThisWave = 0;
        return GameSession.RestoreSaveGame(content, checkpoint);
    }

    private static GameSession Session()
    {
        var map = new MapDefinition
        {
            Id = "test",
            Path = new List<PointData> { Point(0, 30), Point(500, 30) },
            BuildableRegions = new List<RectangleData> { new() { X = 20, Y = 75, Width = 100, Height = 30 }, new() { X = 20, Y = 150, Width = 100, Height = 100 } },
            StartingCredits = 300,
            StartingLives = 20,
            Background = new BackgroundData()
        };
        var tower = new TowerDefinition
        {
            Id = "tower",
            DisplayName = "Test Tower",
            PurchaseCost = 90,
            Levels = new List<TowerLevelDefinition> { new() { Range = 100, Damage = 10, AttacksPerSecond = 1, UpgradeCost = 50 }, new() { Range = 110, Damage = 12, AttacksPerSecond = 1.1f, UpgradeCost = 80 }, new() { Range = 120, Damage = 15, AttacksPerSecond = 1.2f } },
            Specializations = new List<TowerSpecializationDefinition>
            {
                new() { Id = "alpha", DisplayName = "Alpha", ShortLabel = "ALPHA", Summary = "Damage", UpgradeCost = 80, Level = new TowerLevelDefinition { Range = 125, Damage = 30, AttacksPerSecond = 1.2f } },
                new() { Id = "beta", DisplayName = "Beta", ShortLabel = "BETA", Summary = "Speed", UpgradeCost = 75, Level = new TowerLevelDefinition { Range = 120, Damage = 18, AttacksPerSecond = 2f } }
            }
        };
        return new GameSession(new GameContent
        {
            Towers = new Dictionary<string, TowerDefinition> { [tower.Id] = tower },
            Enemies = new Dictionary<string, EnemyDefinition> { ["enemy"] = Enemy("enemy", 100, 10, 1, 0, 0), ["armored"] = Enemy("armored", 100, 10, 1, 4, 0), ["shielded"] = Enemy("shielded", 100, 10, 1, 0, 20) },
            Map = map,
            Waves = new WaveSetDefinition { Waves = new List<WaveDefinition>() }
        });
    }

    private static GameSession SessionWithWave()
    {
        return SessionWithWaves(1);
    }

    private static GameSession SessionWithWaves(int count)
    {
        var session = Session();
        return new GameSession(new GameContent
        {
            Towers = session.Content.Towers,
            Enemies = session.Content.Enemies,
            Map = session.Content.Map,
            Waves = new WaveSetDefinition
            {
                Waves = Enumerable.Range(1, count).Select(number => new WaveDefinition
                {
                    Number = number,
                    Groups = new List<WaveGroupDefinition> { new() { EnemyId = "enemy", Count = 1, SpawnInterval = 1f } }
                }).ToList()
            }
        });
    }

    private static EnemyDefinition Enemy(string id, float health, float speed, int reward, float armor, float shield) => new()
    {
        Id = id,
        DisplayName = id,
        MaxHealth = health,
        Speed = speed,
        Reward = reward,
        Armor = armor,
        Shield = shield,
        Visual = new EnemyVisualData { Radius = 10 }
    };

    private static PointData Point(float x, float y) => new() { X = x, Y = y };

    private static InputSnapshot WorldInput(Vector2 position) => new(
        MousePosition: position,
        LeftPressed: false,
        LeftReleased: false,
        RightPressed: false,
        PingPressed: false,
        EscapePressed: false,
        PausePressed: false,
        DebugKeyPressed: false,
        IsMouseOverLogicalCanvas: true,
        TowerHotkey: 0,
        UpgradePressed: false,
        SellPressed: false,
        TargetPressed: false,
        StartWavePressed: false,
        SpeedPressed: false,
        EmergencyPressed: false,
        GeneratorPressed: false,
        OverdrivePressed: false,
        TextEntered: "",
        BackspacePressed: false,
        EnterPressed: false);

}

internal static class Check
{
    public static void True(bool value, string name)
    {
        if (!value) throw new InvalidOperationException($"Expected true: {name}");
    }

    public static void Equal<T>(T expected, T actual, string name) where T : notnull
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new InvalidOperationException($"Expected {expected}, got {actual}: {name}");
    }

    public static void Nearly(float expected, float actual, string name)
    {
        if (MathF.Abs(expected - actual) > 0.02f) throw new InvalidOperationException($"Expected {expected:0.###}, got {actual:0.###}: {name}");
    }

    public static void Throws<TException>(Action action, string name) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        throw new InvalidOperationException($"Expected {typeof(TException).Name}: {name}");
    }
}
