using System.Text.Json;
using MaximalBastion.Combat;
using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Mobile;
using MaximalBastion.Persistence;
using Microsoft.Xna.Framework;

namespace MaximalBastion.Tests;

internal static class MobileControllerTests
{
    public static void Run()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var directory = Path.Combine(Path.GetTempPath(), "MaximalBastion.MobileTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var mobile = new MobileSessionController(content, directory);
            long id = 0;
            var catalog = Send("catalog").GetProperty("result");
            Assert(catalog.GetProperty("towers").GetArrayLength() == content.Towers.Count, "The roster is read from shared content.");
            Assert(catalog.GetProperty("maps").GetArrayLength() == content.Maps.Count, "Every authored map is exposed.");
            var medium = catalog.GetProperty("difficulties").EnumerateArray().Single(difficulty => difficulty.GetProperty("id").GetString() == "normal");
            Assert(medium.GetProperty("description").GetString() == "Enemy health 100% · Enemy speed 100% · 12 lives",
                "The difficulty description separates enemy health, speed and lives.");
            var modeRules = catalog.GetProperty("challenges").EnumerateArray().ToDictionary(
                mode => mode.GetProperty("id").GetString()!,
                mode => mode.GetProperty("rules").EnumerateArray().Select(rule => rule.GetString()!).ToArray());
            foreach (var modeId in new[] { "standard", "core_six", "no_reserves" })
            {
                var multiplier = content.Challenges[modeId].StartingCreditsMultiplier;
                var expected = multiplier == 1f ? Array.Empty<string>() : [$"START CREDITS x{multiplier:0.00}"];
                Assert(modeRules[modeId].SequenceEqual(expected),
                    "The mode summary is supplemented only for a change in starting credits.");
            }
            Assert(modeRules["close_quarters"].Contains("W2 ACCELERATE · W3 REPAIR · W4 SHIELD") &&
                   modeRules["sandbox_lab"].Any(rule => rule.Contains("IMMORTAL")),
                "Signal timing and Sandbox target options appear in mode setup.");
            var enemyRanks = catalog.GetProperty("enemyRanks");
            Assert(enemyRanks.GetProperty("t5_regenerator").EnumerateArray().Any(rank => rank.GetString() == "Boss") &&
                   content.Enemies.Keys.Where(key => key != "t5_regenerator").All(key =>
                       enemyRanks.GetProperty(key).EnumerateArray().All(rank => rank.GetString() != "Boss")),
                "Mobile rank choices expose Boss only for Regenerator.");
            Send("newRun", new { mapId = "foundry_loop", difficultyId = "normal", challengeId = "standard" });
            var baseline = new GameSession(content, "foundry_loop", "normal", "standard");
            Apply(new GameCommand { Type = GameCommandType.PlaceTower,
                TowerDefinitionId = "needle_turret", X = 240, Y = 175 });
            var beforeSelection = Checksum();
            Send("pointer", new { x = 240, y = 175, commit = true, radius = 40 });
            Assert(Checksum() == beforeSelection, "Touch selection must not change simulation state.");
            var selected = State().GetProperty("selected");
            Assert(selected.GetProperty("upgrades").GetArrayLength() == 2, "Both doctrines are available before purchase.");
            var preview = selected.GetProperty("upgrades")[0].GetProperty("stats");
            var damage = preview.EnumerateArray().First(stat => stat.GetProperty("label").GetString() == "DAMAGE");
            Assert(damage.GetProperty("previousValue").GetString() == "8", "Preview uses the current shared stats.");

            Apply(new GameCommand { Type = GameCommandType.ChooseDoctrine, EntityId = 1, DoctrineId = "needle_cycler" });
            Apply(new GameCommand { Type = GameCommandType.SetTargetMode, EntityId = 1, TargetMode = TargetMode.Strongest });
            Apply(new GameCommand { Type = GameCommandType.ToggleAutoProtocol, EntityId = 1 });
            var beforePreview = Checksum();
            Send("beginPlacement", new { kind = "tower", towerId = "frost_spire" });
            Send("pointer", new { x = 500, y = 200 });
            Assert(Checksum() == beforePreview, "Uncommitted placement is presentation only.");
            Send("pointer", new { x = 500, y = 200, commit = true });
            Assert(baseline.TryPlaceTower("frost_spire", new Vector2(500, 200)), "Baseline placement succeeds.");
            Assert(Checksum() == SessionChecksum.Compute(baseline, 0), "Touch placement follows the same C# rules.");

            var replayId = ++id;
            var request = Encode(replayId, "command", new { type = "StartWave" });
            var first = mobile.HandleRequest(request);
            Assert(JsonDocument.Parse(first).RootElement.GetProperty("ok").GetBoolean(), "Wave starts through the bridge.");
            Assert(mobile.HandleRequest(request) == first, "Duplicate requests return their original receipt.");
            Assert(baseline.StartNextWave(), "Baseline wave starts.");
            for (var tick = 0; tick < 600; tick++)
            {
                mobile.Update(1f / 60);
                baseline.Update(1f / 60);
            }
            Assert(Checksum() == SessionChecksum.Compute(baseline, 0), "Mobile and direct simulation produce identical combat checksums.");
            Apply(new GameCommand { Type = GameCommandType.SetSpeed, Speed = 2 });
            for (var tick = 0; tick < 120; tick++) { mobile.Update(1f / 60); baseline.Update(1f / 60); }
            Assert(Checksum() == SessionChecksum.Compute(baseline, 0), "Speed changes remain shared gameplay.");

            Send("pause", new { paused = true });
            var paused = Checksum();
            var rejected = Send("command", new { type = "SellTower", entityId = 1 }, accepted: false);
            Assert(!rejected.GetProperty("ok").GetBoolean() && Checksum() == paused, "Paused UI cannot mutate gameplay.");
            mobile.SetSuspended(true);
            mobile.Update(100);
            Assert(Checksum() == paused, "Device suspension freezes simulation without catch-up.");
            mobile.SetSuspended(false);
            Assert(mobile.Paused, "A device interruption requires an explicit resume.");
            Assert(!JsonDocument.Parse(mobile.HandleRequest("[]")).RootElement.GetProperty("ok").GetBoolean(), "Malformed envelopes are rejected.");
            var stale = JsonSerializer.Serialize(new { protocol = 1, id = ++id, action = "command", runId = "old-run", data = new { type = "StartWave" } });
            Assert(!JsonDocument.Parse(mobile.HandleRequest(stale)).RootElement.GetProperty("ok").GetBoolean(), "Commands from a previous run are rejected.");

            Send("newRun", new { mapId = "foundry_loop", difficultyId = "normal", challengeId = "standard" });
            Send("save", new { slot = 1 });
            Send("duplicateSave", new { slot = 1 });
            Send("load", new { slot = 1 });
            Assert(mobile.Session!.CurrentWave == 0 && mobile.Paused, "Shared checkpoints restore into a paused mobile run.");
            Send("deleteSave", new { slot = 2 });
            Send("career");

            Send("newRun", new { mapId = "foundry_loop", difficultyId = "normal", challengeId = "standard" });
            mobile.Update(1f / 60);
            Send("command", new GameCommand { Type = GameCommandType.PlaceTower,
                TowerDefinitionId = "needle_turret", X = 240, Y = 175 });
            mobile.SetSuspended(true);
            mobile.SetSuspended(false);
            Send("load", new { slot = 0 });
            Assert(mobile.Session!.Towers.Count == 1, "Backgrounding refreshes the current between-wave checkpoint.");

            Send("newRun", new { mapId = "foundry_loop", difficultyId = "normal", challengeId = "standard" });
            mobile.Session!.Economy.AddCredits(1000);
            Send("beginPlacement", new { kind = "forge" });
            var forgePreview = State().GetProperty("placement").GetProperty("stats");
            Assert(forgePreview.GetArrayLength() == 3 && forgePreview[1].GetProperty("label").GetString() == "CAPACITY" &&
                   forgePreview[2].GetProperty("value").GetString() == "+0%",
                "An unbuilt Forge shows its capacity and base Plate damage bonus.");
            Send("pointer", new { x = 190, y = 175, commit = true });
            var forgeIntel = State().GetProperty("generator");
            var forgeStorage = forgeIntel.GetProperty("stats")[1];
            var forgeUpgradeStats = forgeIntel.GetProperty("upgrade").GetProperty("stats");
            Assert(forgeStorage.GetProperty("label").GetString() == "CAPACITY" &&
                   forgeStorage.GetProperty("value").GetString() == "3" &&
                   forgeUpgradeStats[1].GetProperty("previousValue").GetString() == "3" &&
                   forgeUpgradeStats[1].GetProperty("value").GetString() == "4" &&
                   forgeUpgradeStats[0].GetProperty("direction").GetString() == "Increase",
                "Built Forge Intel compares total storage slots and marks faster production as an upgrade.");
            Send("command", new { type = "UpgradeGenerator" });
            Send("beginPlacement", new { kind = "plate" });
            var plateIntel = State().GetProperty("placement");
            Assert(plateIntel.GetProperty("stats").EnumerateArray().Any(row =>
                    row.GetProperty("label").GetString() == "DAMAGE" && row.GetProperty("value").GetString() == "43.7"),
                "The Plate's damage includes the current Forge bonus.");

            Send("newRun", new { mapId = "foundry_loop", difficultyId = "normal", challengeId = "standard" });
            var opening = mobile.Session!;
            var startingCredits = opening.Economy.Credits;
            Send("command", new { type = "PlaceTower", towerDefinitionId = "needle_turret", x = 240, y = 175 });
            Send("command", new { type = "StartWave" });
            Send("restartWave", accepted: false);
            Send("pause", new { paused = true });
            Assert(State().GetProperty("canRestartWave").GetBoolean(), "The opening setup is available before the first frame.");
            Send("retryWave", accepted: false);
            mobile.SetSuspended(true);
            Send("restartWave", accepted: false);
            mobile.SetSuspended(false);
            Send("restartWave");
            Assert(mobile.Session!.RunId == opening.RunId && mobile.Session.Towers.Count == 0 &&
                   mobile.Session.Economy.Credits == startingCredits && mobile.Session.CurrentWave == 0 && !mobile.Paused,
                "Restarting wave one restores the opening budget for a new layout in the same run.");
            Send("pause", new { paused = true });
            Send("restartWave", accepted: false);
            Send("pause", new { paused = false });
            Send("command", new { type = "StartWave" });
            var countdownSession = mobile.Session!;
            for (var tick = 0; tick < 3600 && countdownSession.Waves.IsActive; tick++)
            {
                mobile.Update(1f / 60);
                foreach (var enemy in countdownSession.Enemies.ToArray())
                    countdownSession.DamageResolver.Apply(enemy, new DamagePayload { Damage = 100_000 });
            }
            Assert(countdownSession.CanStartWave && countdownSession.IntermissionRemaining > 0,
                "Mobile pause fixture reaches the first intermission.");
            var checkpointCredits = countdownSession.Economy.Credits;
            Send("command", new { type = "PlaceTower", towerDefinitionId = "needle_turret", x = 240, y = 175 });
            Send("settings", new { autoStartWaves = true, autoStartDelaySeconds = 3 });
            Send("command", new { type = "SetSpeed", speed = 2 });
            for (var tick = 0; tick < 30; tick++) mobile.Update(1f / 60);
            Send("pause", new { paused = true });
            Assert(!State().GetProperty("canRestartWave").GetBoolean(), "Intermission has no active wave to restart.");
            var countdownPausedHash = Checksum();
            var countdownPaused = countdownSession.IntermissionRemaining;
            var countdownSimulationTime = countdownSession.Statistics.SimulatedSeconds;
            var pausedWaveLabel = State().GetProperty("waveButtonLabel").GetString();
            for (var tick = 0; tick < 720; tick++) mobile.Update(1f / 60);
            mobile.Update(100);
            Assert(Checksum() == countdownPausedHash && countdownSession.CurrentWave == 1,
                "Mobile pause freezes the countdown and auto-start without accumulating catch-up time.");
            Check.Nearly(countdownPaused, countdownSession.IntermissionRemaining, "mobile pause preserves the early-call deadline");
            Check.Nearly(countdownSimulationTime, countdownSession.Statistics.SimulatedSeconds, "mobile pause freezes scored time");
            Assert(State().GetProperty("waveButtonLabel").GetString() == pausedWaveLabel,
                "The paused auto-wave label retains the same remaining delay.");
            Send("pause", new { paused = false });
            for (var tick = 0; tick < 30; tick++) mobile.Update(1f / 60);
            Assert(countdownSession.CurrentWave == 1, "Resume waits for the remaining automatic delay.");
            Check.Nearly(countdownPaused - 1, countdownSession.IntermissionRemaining,
                "mobile countdown resumes at double speed without catching up paused time");
            for (var tick = 0; tick < 31; tick++) mobile.Update(1f / 60);
            Assert(countdownSession.CurrentWave == 2 && countdownSession.Waves.IsActive,
                "Auto-start launches once its remaining unpaused delay elapses.");
            Assert(countdownSession.Economy.EarlyStartCreditsEarned == GameConstants.EarlyStartBonus,
                "The resumed automatic wave awards exactly one early-call bonus.");
            Send("pause", new { paused = true });
            var restart = Encode(++id, "restartWave", null);
            var receipt = mobile.HandleRequest(restart);
            var planning = mobile.Session!;
            for (var frame = 0; frame < 20; frame++) mobile.Update(.25);
            Assert(planning.RunId == countdownSession.RunId && planning.Speed == 2 && planning.CurrentWave == 1 &&
                   planning.CanStartWave && !mobile.Paused && planning.Economy.Credits == checkpointCredits &&
                   planning.Economy.EarlyStartCreditsEarned == 0 && planning.Towers.Count == 0,
                "Restart restores the previous clear before placement and bonus, keeps speed and waits past auto-start.");
            Send("command", new { type = "PlaceTower", towerDefinitionId = "frost_spire", x = 500, y = 200 });
            Send("command", new { type = "StartWave" });
            Assert(mobile.HandleRequest(restart) == receipt && mobile.Session == planning && planning.CurrentWave == 2 &&
                   planning.Waves.IsActive && planning.Towers.Single().Definition.Id == "frost_spire",
                "Replaying a restart receipt cannot rewind the next attempt.");
            Assert(Send("history").GetProperty("result").GetArrayLength() == 0, "Restart never records a defeat.");
            VerifyTutorial();
            Send("settings", new { autoStartWaves = false });

            Send("newRun", new { mapId = "foundry_loop", difficultyId = "normal", challengeId = "sandbox_lab" });
            Send("sandbox", new { operation = "spawn", enemyId = "t3_brute", rank = "Boss" }, accepted: false);
            Assert(mobile.Session!.Enemies.Count == 0, "The bridge rejects unsupported Boss spawns without deploying targets.");
            Send("sandbox", new { operation = "spawn", enemyId = "t5_regenerator", rank = "Boss" });
            Assert(mobile.Session!.Enemies.Single().IsBoss, "The bridge deploys the supported Regenerator Boss.");
            var sandboxTactical = State().GetProperty("tactical");
            Assert(sandboxTactical.GetProperty("pulsePlatesEnabled").GetBoolean() &&
                   !sandboxTactical.GetProperty("tacticalSystemsEnabled").GetBoolean(),
                "Sandbox exposes touch placement for Pulse Plates independently of the Forge.");
            Send("beginPlacement", new { kind = "plate" });
            Send("pointer", new { x = 68, y = 104, commit = true });
            Assert(mobile.Session!.EmergencyDefenses.Count == 1 && mobile.Session.EmergencyInventory == 0 &&
                   mobile.Session.EmergencyDirectPurchasesThisWave == 0,
                "Sandbox touch placement deploys a free Plate without campaign inventory.");

            void VerifyTutorial()
            {
                Send("menu");
                var saves = new SaveSlotRepository(directory);
                var autosave = File.ReadAllText(saves.GetSlotPath(SaveSlotRepository.AutosaveSlot));
                var manual = File.ReadAllText(saves.GetSlotPath(1));
                Send("tutorial");
                var practice = mobile.Session!;
                string? Step() => State().GetProperty("tutorial").GetProperty("step").GetString();
                Assert(Step() == "ChooseNeedle" && !State().GetProperty("canSaveCheckpoint").GetBoolean(),
                    "Practice starts with guided controls and no checkpoint.");
                Send("save", new { slot = 1 }, accepted: false);
                Send("command", new { type = "StartWave" }, accepted: false);
                Send("beginPlacement", new { kind = "forge" }, accepted: false);
                Send("beginPlacement", new { kind = "tower", towerId = "needle_turret" });
                Send("cancel");
                Assert(Step() == "ChooseNeedle", "Cancel returns to the matching tutorial choice.");
                Send("beginPlacement", new { kind = "tower", towerId = "needle_turret" });
                Send("pointer", new { x = 205, y = 185 });
                Assert(practice.HasPlacementPreview && practice.PlacementPreviewPosition == mobile.TutorialTarget,
                    "A near touch previews the marked position.");
                Send("pointer", new { x = 500, y = 200 });
                Send("pointer", new { x = 500, y = 200, commit = true });
                Assert(!practice.HasPlacementPreview && practice.Towers.Count == 0,
                    "An unmarked building pad neither places a tower nor retains an earlier preview.");
                Place();
                Send("pointer", new { x = 500, y = 200, commit = true });
                Send("command", new { type = "SellTower", entityId = 1 }, accepted: false);
                Send("command", new { type = "ChooseDoctrine", entityId = 1, doctrineId = "needle_calibrator" });
                Send("command", new { type = "SpecializeTower", entityId = 1, specializationId = "rail_pin" });
                Send("beginPlacement", new { kind = "tower", towerId = "shard_fan" });
                Place();
                Send("beginPlacement", new { kind = "plate" });
                Place();
                Assert(Step() == "StartWave" && practice.EmergencyInventory == 0, "Practice spends the stored Plate.");
                mobile.SetSuspended(true);
                mobile.SetSuspended(false);
                Send("pause", new { paused = false });
                Send("command", new { type = "StartWave" });
                for (var frame = 0; frame < 60; frame++) mobile.Update(.25);
                Assert(Step() == "SelectNeedle", "The lesson holds combat for touch selection.");
                Send("pointer", new { x = 195, y = 175, commit = true });
                Assert(Step() == "Protocol", "Selecting the indicated tower exposes its Protocol.");
                Send("command", new { type = "OverdriveTower", entityId = 2 }, accepted: false);
                Send("command", new { type = "OverdriveTower", entityId = 1 });
                Send("command", new { type = "SetSpeed", speed = 2 });
                for (var frame = 0; frame < 120; frame++) mobile.Update(.25);
                Assert(Step() == "Complete" && practice.CurrentWave == 1 && practice.Economy.TotalKills == 8,
                    "A completed tutorial stays on the first clear with automatic waves enabled.");
                Send("command", new { type = "StartWave" }, accepted: false);
                Send("tutorial");
                Assert(mobile.Session != practice && Step() == "ChooseNeedle", "Replay creates a fresh practice session.");
                Send("menu");
                Assert(File.ReadAllText(saves.GetSlotPath(SaveSlotRepository.AutosaveSlot)) == autosave &&
                       File.ReadAllText(saves.GetSlotPath(1)) == manual && Send("history").GetProperty("result").GetArrayLength() == 0,
                    "Practice, suspension, replay and exit preserve the existing saves and history.");

                void Place()
                {
                    var target = mobile.TutorialTarget!.Value;
                    Send("pointer", new { x = target.X, y = target.Y });
                    var preview = practice.PlacementPreviewPosition;
                    Send("pointer", new { x = preview.X, y = preview.Y, commit = true });
                }
            }

            string Checksum() => SessionChecksum.Compute(mobile.Session!, 0);
            JsonElement State() => JsonDocument.Parse(mobile.GetStateJson()).RootElement.GetProperty("state");
            string Encode(long requestId, string action, object? data) => JsonSerializer.Serialize(new
                { protocol = 1, id = requestId, action, runId = mobile.Session?.RunId ?? "", data });
            JsonElement Send(string action, object? data = null, bool accepted = true)
            {
                var response = JsonDocument.Parse(mobile.HandleRequest(Encode(++id, action, data))).RootElement;
                Assert(response.GetProperty("ok").GetBoolean() == accepted, $"Unexpected bridge response: {response}");
                return response;
            }
            void Apply(GameCommand command)
            {
                Send("command", command);
                Assert(GameCommandProcessor.Apply(baseline, command).Accepted, "Baseline command succeeds.");
                Assert(Checksum() == SessionChecksum.Compute(baseline, 0), "Command uses shared gameplay state.");
            }
        }
        finally { Directory.Delete(directory, true); }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
