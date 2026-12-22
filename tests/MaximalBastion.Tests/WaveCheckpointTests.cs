using System.Text.Json;
using MaximalBastion.Combat;
using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Mobile;
using MaximalBastion.Persistence;
using MaximalBastion.UI;
using Microsoft.Xna.Framework;

namespace MaximalBastion.Tests;

internal static class WaveCheckpointTests
{
    public static void Run()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        foreach (var delay in new[] { 0, 3, 5, 10 })
            AutomaticCadence(content, delay);
        ManualProgression(content);
        RestartDuringCombat(content);
        RestartLoadedOpening(content);
        var path = Path.Combine(Path.GetTempPath(), "MaximalBastion.CheckpointTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try
        {
            MobileRetry(content, path);
        }
        finally
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private static GameSession NewSession(GameContent content) => new(content, "foundry_loop", "normal", "standard");

    private static void DefeatEnemies(GameSession session)
    {
        foreach (var enemy in session.Enemies.ToArray())
            session.DamageResolver.Apply(enemy, new DamagePayload { Damage = 100_000 });
    }

    private static void AutomaticCadence(GameContent content, int delay)
    {
        var session = NewSession(content);
        var settings = new UserSettings { AutoStartWaves = true, AutoStartDelaySeconds = delay };
        var saves = new List<SaveGameData>();
        var flow = new WaveCheckpointFlow(saves.Add);
        var waitingTicks = 0;
        void AfterStep(GameSession game)
        {
            if (game.CurrentWave == 1 && game.CanSaveCheckpoint && saves.Count == 1) waitingTicks++;
            flow.AfterStep(game, settings);
        }
        session.Update(0.1, AfterStep);
        Check.True(session.CurrentWave == 0 && saves.Count == 0, "opening build time remains manual");
        session.Economy.AddCredits(1000);
        Check.True(session.TryPlaceTower("needle_turret", new Vector2(240, 175)), "checkpoint tower");
        Check.True(session.TryPlaceGenerator(new Vector2(190, 175)), "checkpoint Forge");
        Check.True(session.TryDeployEmergencyDefense(session.Map.Path.GetPosition(200)), "checkpoint Pulse Plate");
        session.SetSpeed(2);
        Check.True(session.StartNextWave(), "start opening wave");
        for (var frame = 0; frame < 1200 && session.CurrentWave == 1; frame++)
        {
            session.Update(1d / 30, AfterStep);
            DefeatEnemies(session);
        }
        Check.Equal(2, session.CurrentWave, $"automatic start after {delay}s");
        Check.Equal(delay * 60, waitingTicks, "delay counts fixed steps from the wave clear");
        var checkpoint = saves.Single();
        Check.Equal(1, checkpoint.Waves.CurrentWaveNumber, "save covers the wave just completed");
        Check.Equal(GameConstants.IntermissionSeconds, checkpoint.Waves.IntermissionRemaining, "save precedes countdown");
        Check.Equal(0, checkpoint.Economy.EarlyStartCreditsEarned, "save precedes early-call bonus");
        Check.Equal(GameConstants.EarlyStartBonus, session.Economy.EarlyStartCreditsEarned, "one automatic reward");
        Check.True(checkpoint.Generator is not null && checkpoint.PulsePlates.Count == 1 && checkpoint.Towers.Count == 1,
            "checkpoint has the full defense");

        for (var attempt = 0; attempt < 2; attempt++)
        {
            session.Economy.LoseLives(session.Economy.Lives);
            session.Update(0.1, AfterStep);
            Check.True(session.IsDefeat && flow.ForRetry(session) is not null, "defeat offers the preceding checkpoint");
            session = WaveCheckpointFlow.RestoreRetry(content, flow.ForRetry(session)!);
            flow.Reset(session);
            var restored = session.CaptureSaveGame();
            Check.Equal(checkpoint.RunId, restored.RunId, "retry keeps run identity");
            Check.Equal(checkpoint.Speed, restored.Speed, "retry keeps speed");
            Check.Equal(checkpoint.Economy.Credits, restored.Economy.Credits, "retry restores pre-bonus resources");
            Check.Equal(checkpoint.Economy.Lives, restored.Economy.Lives, "retry restores lives");
            Check.Equal(checkpoint.Towers.Single().X, restored.Towers.Single().X, "retry restores the tower layout");
            Check.Equal(checkpoint.EmergencyInventory, restored.EmergencyInventory, "retry restores Plate inventory");
            Check.Equal(checkpoint.PulsePlates.Single().ChargesRemaining, restored.PulsePlates.Single().ChargesRemaining,
                "retry restores deployed Plate charges");
            Check.Equal(checkpoint.Generator!.ProductionRemaining, restored.Generator!.ProductionRemaining,
                "retry restores the Forge production timer");
            for (var frame = 0; frame < 24; frame++) session.Update(.25, AfterStep);
            Check.True(session.CanSaveCheckpoint && !session.TryAutoStartNextWave(true), "retry waits past the usual delay");
            Check.Equal("START WAVE", UIManager.WaveButtonLabel(session, true, delay), "retry shows a manual start");
            Check.True(session.TryPlaceTower("frost_spire", new Vector2(500, 200)), "adjust defense before retrying");
            Check.True(session.StartNextWave() && session.CurrentWave == 2, "retry starts on command");
            Check.Equal(1, saves.Count, "retry never rewrites the original checkpoint");
        }
        for (var frame = 0; frame < 1200 && session.CurrentWave == 2; frame++)
        {
            session.Update(1d / 30, AfterStep);
            DefeatEnemies(session);
        }
        Check.Equal(3, session.CurrentWave, "automatic progression resumes after a successful retry");
        Check.True(saves.Count == 2 && saves[1].Waves.CurrentWaveNumber == 2 && saves[1].Towers.Count == 2,
            "one fresh checkpoint includes the new defense");
    }

    private static void RestartDuringCombat(GameContent content)
    {
        var session = NewSession(content);
        var saves = new List<SaveGameData>();
        var flow = new WaveCheckpointFlow(saves.Add);
        flow.BeginRun(session);
        var runId = session.RunId;
        var openingCredits = session.Economy.Credits;
        Check.True(flow.RestartWave(content, session) is null && saves.Count == 0, "opening setup stays in memory");
        Check.True(session.TryPlaceTower("needle_turret", new Vector2(240, 175)) && session.StartNextWave(),
            "wave one starts with a placement");
        session.Update(.25);
        Check.True(flow.ForRetry(session) is null && session.Enemies.Count > 0, "live combat is separate from defeat");
        session = flow.RestartWave(content, session)!;
        Check.True(session.RunId == runId && session.CurrentWave == 0 && session.Economy.Credits == openingCredits &&
            session.Towers.Count == 0 && session.Enemies.Count == 0 && session.CanStartWave && saves.Count == 0,
            "restart wave one returns to the original planning budget");
        Check.True(session.TryPlaceTower("frost_spire", new Vector2(500, 200)) && session.StartNextWave(),
            "rebuild for the first wave");
        while (session.Waves.IsActive)
        {
            session.StepFixed();
            DefeatEnemies(session);
        }
        flow.Capture(session);
        var checkpoint = saves.Single();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            Check.True(session.TrySellTower(session.Towers.Single().Id) && session.StartNextWave(),
                "change the layout during planning");
            session.SetSpeed(2);
            session.Update(.25);
            session.Economy.LoseLives(1);
            Check.True(!SaveGameStore.IsRetryCheckpointFor(checkpoint, session), "live restart cannot use the defeat action");
            session = flow.RestartWave(content, session)!;
            flow.Reset(session);
            Check.True(session.RunId == runId && session.CurrentWave == 1 && session.Speed == 2 &&
                       session.Economy.Lives == checkpoint.Economy.Lives && session.Economy.Credits == checkpoint.Economy.Credits &&
                       session.Economy.EarlyStartCreditsEarned == checkpoint.Economy.EarlyStartCreditsEarned &&
                       session.Towers.Single().Definition.Id == "frost_spire" && session.Statistics.SimulatedSeconds == checkpoint.Statistics.SimulatedSeconds &&
                       !session.TryAutoStartNextWave(true) && saves.Count == 1, "repeat restart restores the clear without replaying rewards");
        }
        var unrelated = NewSession(content);
        unrelated.StartNextWave();
        flow.BeginRun(NewSession(content));
        Check.True(flow.RestartWave(content, unrelated) is null, "another run's opening cannot be used");
    }

    private static void RestartLoadedOpening(GameContent content)
    {
        var session = NewSession(content);
        Check.True(session.TryPlaceTower("needle_turret", new Vector2(240, 175)), "place opening tower");
        var flow = new WaveCheckpointFlow(_ => throw new InvalidOperationException("Unexpected autosave"));
        flow.Reset(session);
        Check.True(session.TrySellTower(session.Towers.Single().Id) && session.StartNextWave(),
            "sell the opening tower before starting combat");
        var restored = flow.RestartWave(content, session)!;
        Check.True(restored.CurrentWave == 0 && restored.Towers.Single().Definition.Id == "needle_turret",
            "restarting a loaded opening restores its saved layout");
    }
    private static void ManualProgression(GameContent content)
    {
        var session = NewSession(content);
        var settings = new UserSettings { AutoStartWaves = false };
        var saves = new List<SaveGameData>();
        var flow = new WaveCheckpointFlow(saves.Add);
        void AfterStep(GameSession game) => flow.AfterStep(game, settings);
        Check.True(session.StartNextWave(), "manual wave starts");
        for (var frame = 0; frame < 240; frame++)
        {
            session.Update(.25, AfterStep);
            DefeatEnemies(session);
        }
        Check.True(session.CanSaveCheckpoint && session.CurrentWave == 1 && saves.Count == 1,
            "manual progression saves only once while waiting");
        Check.True(session.TryPlaceTower("needle_turret", new Vector2(240, 175)) && session.TrySellTower(1),
            "recent sales await attribution cleanup");
        flow.Reset();
        var checksum = SessionChecksum.Compute(session, 0);
        flow.Capture(session);
        flow.Capture(session);
        Check.Equal(checksum, SessionChecksum.Compute(session, 0), "checkpoint leaves simulation state untouched");
        Check.Equal(2, saves.Count, "refreshing a checkpoint does not duplicate saves");
        Check.True(session.StartNextWave(), "manual start after intermission");
        for (var frame = 0; frame < 3600 && session.Waves.QueuedEnemies > 0; frame++)
        {
            session.Update(1d / 60, AfterStep);
            DefeatEnemies(session);
        }
        session.Economy.LoseLives(session.Economy.Lives);
        session.Update(.25, AfterStep);
        Check.True(session.IsDefeat && session.CanStartWave && !session.TryAutoStartNextWave(true) &&
                   session.CurrentWave == 2 && flow.ForRetry(session) is not null && saves.Count == 2,
            "losing the last life as a wave ends cannot advance or overwrite retry");
    }

    private static void MobileRetry(GameContent content, string path)
    {
        var mobile = new MobileSessionController(content, path);
        var repository = new SaveSlotRepository(path);
        long id = 0;
        JsonElement Send(string action, object? data = null, bool accepted = true)
        {
            var request = JsonSerializer.Serialize(new { protocol = 1, id = ++id, action, runId = mobile.Session?.RunId, data });
            using var reply = JsonDocument.Parse(mobile.HandleRequest(request));
            Check.Equal(accepted, reply.RootElement.GetProperty("ok").GetBoolean(), $"mobile {action}");
            return reply.RootElement.GetProperty("state").Clone();
        }

        Send("settings", new { autoStartWaves = true, autoStartDelaySeconds = 0 });
        Send("newRun", new { mapId = "foundry_loop", difficultyId = "normal", challengeId = "standard" });
        mobile.Update(1d / 60);
        Check.Equal(0, repository.LoadData(0).Waves.CurrentWaveNumber, "mobile opening recovery save");
        Send("command", new { type = "StartWave" });
        for (var frame = 0; frame < 1200 && mobile.Session!.CurrentWave == 1; frame++)
        {
            mobile.Update(1d / 30);
            DefeatEnemies(mobile.Session);
        }
        Check.Equal(2, mobile.Session!.CurrentWave, "mobile automatic wave");
        Check.Equal(1, repository.LoadData(0).Waves.CurrentWaveNumber, "mobile saves inside a multi-step frame");
        mobile.Session.Economy.LoseLives(mobile.Session.Economy.Lives);
        mobile.Update(.1);
        Check.True(Send("history").GetProperty("canRetryWave").GetBoolean(), "mobile defeat offers Retry Wave");
        Send("retryWave");
        Send("retryWave", accepted: false);
        mobile.Update(.25);
        Check.True(mobile.Session.CanSaveCheckpoint && !mobile.Paused, "retry allows immediate editing");
        Send("save", new { slot = 1 });
        Send("command", new { type = "PlaceTower", towerDefinitionId = "needle_turret", x = 240, y = 175 });
        mobile.SetSuspended(true);
        mobile.SetSuspended(false);
        mobile.SetSuspended(true);
        mobile.SetSuspended(false);
        Check.Equal(1, repository.LoadData(0).Towers.Count, "suspension captures edits");
        Send("load", new { slot = 1 });
        Send("pause", new { paused = false });
        mobile.Update(.25);
        Check.Equal(2, mobile.Session.CurrentWave, "a normal load honors automatic cadence");
        mobile.Session.Economy.LoseLives(mobile.Session.Economy.Lives);
        mobile.Update(.1);
        Send("retryWave");
        Check.True(mobile.Session.CurrentWave == 1 && mobile.Session.Towers.Count == 0,
            "loaded manual save is the source of retry, independent of the rolling slot");
        Check.Equal(1, repository.LoadData(0).Towers.Count, "loading and retrying leave the rolling save intact");
        File.WriteAllText(repository.GetSlotPath(0), "corrupt");
        Check.Equal(0, repository.Load(content, 0).Towers.Count, "unchanged suspension preserves the preceding backup");
        Check.Equal(1, new RunHistoryRepository(path).GetEntries().Count, "repeated attempts share one history entry");

        var blocked = new SaveSlotRepository(Path.Combine(path, "unwritable"));
        Directory.CreateDirectory(blocked.RootDirectory);
        File.WriteAllText(blocked.SavesDirectory, "blocks the save directory");
        mobile = new MobileSessionController(content, blocked.RootDirectory);
        Send("newRun", new { mapId = "foundry_loop", difficultyId = "normal", challengeId = "standard" });
        mobile.Update(.1);
        Check.True(mobile.Notice is not null, "a failed autosave is reported");
        File.Delete(blocked.SavesDirectory);
        mobile.Update(.1);
        Check.True(!File.Exists(blocked.GetSlotPath(0)), "a failed save is not attempted every tick");
        Send("command", new { type = "StartWave" });
        mobile.Session!.Economy.LoseLives(mobile.Session.Economy.Lives);
        mobile.Update(.1);
        Send("retryWave");
        Send("save", new { slot = 1 });
        Check.Equal(mobile.Session.RunId, blocked.LoadData(1).RunId, "an in-memory retry can still be saved manually");
    }
}
