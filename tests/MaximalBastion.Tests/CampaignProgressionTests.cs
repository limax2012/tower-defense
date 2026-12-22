using MaximalBastion.Analytics;
using MaximalBastion.Data;
using MaximalBastion.Multiplayer;
using MaximalBastion.Persistence;
using Microsoft.Xna.Framework;

namespace MaximalBastion.Tests;

internal static class CampaignProgressionTests
{
    public static void Run()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var directory = Directory.CreateTempSubdirectory("bastion-career-");
        try
        {
            var session = FinishCampaign(content);
            var win = RunHistoryEntry.FromSession(session);
            var history = new RunHistoryRepository(directory.FullName);
            history.Upsert(win);
            Check.True(session.BeginEndlessMode() && !session.BeginEndlessMode(), "one transition into Endless");
            Check.Equal(5000, session.Economy.Credits, "one campaign payout");
            Check.True(session.TrySellTower(session.Towers.Single().Id), "sell a campaign tower in Endless");
            session.Economy.TrySpend(session.Economy.Credits);
            session.Statistics.Advance(300);

            var save = new SaveSlotRepository(directory.FullName);
            save.Save(session);
            var restored = new SaveSlotRepository(directory.FullName).Load(content);
            Check.Equal(5000, restored.CampaignClear!.CreditsRemaining, "save retains post-reward treasury");
            Check.True(restored.IsEndlessMode && restored.CampaignClear.FinalTowers?.Length == 1,
                "save separates the campaign layout from the empty Endless field");
            var snapshot = restored.CaptureCoOpState(180, 0, false);
            snapshot.Waves.CurrentWaveNumber = 75;
            var peer = GameSession.RestoreCoOpState(content, snapshot, 2);
            var checksum = SessionChecksum.Compute(peer, 180);
            snapshot.CampaignClear = snapshot.CampaignClear! with { Leaks = 1 };
            Check.True(checksum != SessionChecksum.Compute(GameSession.RestoreCoOpState(content, snapshot, 2), 180),
                "campaign state participates in reconnect checksums");
            snapshot.CampaignClear = snapshot.CampaignClear with { Leaks = -1 };
            Check.Throws<InvalidDataException>(() => GameSession.RestoreCoOpState(content, snapshot, 2),
                "invalid reconnect campaign data");

            peer.Economy.LoseLives(peer.Economy.Lives);
            peer.StepFixed();
            var loss = RunHistoryEntry.FromSession(peer);
            Check.True(peer.IsDefeat && loss.Leaks == 1 && loss.CreditsRemaining == 0 && loss.DefenseSeconds > 1200,
                "terminal report reflects the Endless breach");
            CheckProgress(loss);
            Check.Throws<ArgumentException>(() => history.Upsert(loss with { CampaignClear = snapshot.CampaignClear }),
                "reject corrupt campaign history without replacing the recorded victory");
            history.Upsert(loss);
            history.Upsert(loss);
            CheckProgress(new RunHistoryRepository(directory.FullName).GetEntries().Single());

            restored.Economy.LoseLives(restored.Economy.Lives);
            restored.StepFixed();
            history.Upsert(RunHistoryEntry.FromSession(restored));
            var retry = history.GetEntries().Single();
            Check.Equal(30, retry.CurrentWave, "inspection reflects the latest attempt");
            CheckProgress(retry);
            ArchiveEndless(history, loss, retry);
            LegacyHistory(win, loss, save, content, history);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static GameSession FinishCampaign(GameContent content)
    {
        var initial = new GameSession(content, "foundry_loop", "normal");
        Check.True(initial.TryPlaceTower("needle_turret", new Vector2(45, 200)), "campaign tower");
        var snapshot = initial.CaptureCoOpState(0, 0, false);
        snapshot.Waves.CurrentWaveNumber = snapshot.Waves.ActiveWaveNumber = initial.TotalWaves;
        snapshot.Waves.GroupIndex = content.WaveSets[initial.Map.Definition.WaveSet].Waves[^1].Groups.Count;
        snapshot.Statistics.SimulatedSeconds = 1199;
        snapshot.Economy.Credits = 5000 - Economy.Economy.EffectiveWaveReward(initial.TotalWaves);
        var session = GameSession.RestoreCoOpState(content, snapshot, 1);
        session.ConfigureSolo();
        session.StepFixed();
        Check.True(session.IsVictory && session.CampaignClear is { CreditsRemaining: 5000, Leaks: 0 },
            "victory captures the final wave reward and breach count");
        return session;
    }

    private static void CheckProgress(RunHistoryEntry result)
    {
        var career = CareerProgression.Analyze([result]);
        Check.Equal(1, career.CampaignsSecured, "one secured campaign per run");
        Check.Equal(75, career.DeepestRun!.CurrentWave, "deepest Endless attempt");
        Check.Nearly(1199 + 1f / 60, career.FastestClear!.DefenseSeconds, "time frozen at victory");
        Check.Equal(5000, career.HighestReserveClear!.CreditsRemaining, "credits frozen at victory");
        Check.Equal(1, career.LeanestClear!.TowerCount!.Value, "tower count frozen at victory");
        var medals = CareerProgression.MedalsFor(result).Select(m => m.Id).ToHashSet();
        foreach (var id in new[] { "flawless", "rapid_response", "war_chest", "specialist", "bare_metal",
                     "no_retreat", "minimal_grid", "pure_defense", "deep_endless", "endless_75" })
        {
            Check.True(medals.Contains(id), $"run retains {id}");
            Check.Equal(1, career.Medals.Single(m => m.Definition.Id == id).EarnedCount, $"one {id} credit");
        }
        Check.True(!medals.Contains("allied_hold"), "connecting after victory does not change solo campaign credit");
    }

    private static void ArchiveEndless(RunHistoryRepository history, RunHistoryEntry loss, RunHistoryEntry retry)
    {
        var later = loss with
        {
            ProtocolActivations = 150,
            PlateKills = 300,
            ForgedCharges = 75,
            FinalLayout = new RunHistoryLayoutSnapshot
            {
                Towers = Enumerable.Range(1, 6).Select(id => new TowerSaveData
                {
                    Id = id, X = 45, Y = 200 + id * 30, DefinitionId = "prism_beam", LevelIndex = 2,
                    DoctrineId = "prism_frequency", SpecializationId = "spectrum_split", IsApex = true
                }).ToList()
            }
        };
        history.Upsert(later);
        history.Upsert(later);
        history.Upsert(retry);
        var career = CareerProgression.Analyze(history.GetEntries());
        var medals = career.Medals.Where(m => m.IsUnlocked).Select(m => m.Definition.Id).ToHashSet();
        Check.True(medals.Contains("apex_line") && medals.Contains("pure_defense"),
            "Endless finishing layout and campaign constraints both survive an earlier retry");
        Check.True(!medals.Overlaps(["mastery", "protocol_chain", "plate_ace", "forge_fed", "tactical_triad"]),
            "Endless purchases and tactics cannot grant campaign honors");
        string Progress(string id) => career.Achievements.Single(a => a.Id == id).Progress;
        Check.Equal("1/10", Progress("apex_arsenal"), "retain one distinct archived Apex design");
        Check.Equal("150/250", Progress("protocol_authority"), "count Protocols once across retries");
        Check.Equal("300/500", Progress("plate_engineer"), "count Plate kills once across retries");
        Check.Equal("75/100", Progress("forge_network"), "count forged charges once across retries");
    }

    private static void LegacyHistory(RunHistoryEntry win, RunHistoryEntry loss, SaveSlotRepository save,
        GameContent content, RunHistoryRepository history)
    {
        var legacy = save.LoadData(1);
        legacy.CampaignClear = legacy.CampaignClear! with { FinalTowers = null };
        Check.Throws<InvalidDataException>(() => GameSession.RestoreSaveGame(content, legacy),
            "reject incomplete campaign evidence on an Endless checkpoint");
        legacy.CampaignClear = null;
        var continued = GameSession.RestoreSaveGame(content, legacy);
        Check.True(continued.IsEndlessMode && continued.CampaignClear is null, "legacy Endless save remains playable");
        var entry = loss with { CampaignClear = null, Leaks = 0, CreditsRemaining = 9000, DefenseSeconds = 600 };
        var career = CareerProgression.Analyze([entry]);
        Check.True(career.CampaignsSecured == 1 && career.FastestClear is null && career.LeanestClear is null &&
            career.HighestReserveClear is null, "legacy Endless result proves completion without campaign records");
        Check.True(!CareerProgression.MedalsFor(entry).Any(m => m.Id is "flawless" or "war_chest" or "rapid_response" or "allied_hold"),
            "legacy Endless statistics cannot supply missing campaign evidence");
        var original = win with { CampaignClear = null };
        Check.True(CareerProgression.MedalsFor(original).Any(m => m.Id == "flawless"),
            "legacy victory supplies its own campaign evidence");
        history.Delete(original.RunId);
        history.Upsert(original);
        history.Upsert(loss with { CampaignClear = null });
        CheckProgress(history.GetEntries().Single());
    }
}
