using MaximalBastion.Combat;
using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.UI;
using Microsoft.Xna.Framework;

namespace MaximalBastion.Tests;

internal static class DefenseTutorialTests
{
    public static void Run()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        for (var doctrine = 0; doctrine < 2; doctrine++)
            for (var specialization = 0; specialization < 2; specialization++)
            {
                PlayLesson(content, doctrine, specialization, false);
                PlayLesson(content, doctrine, specialization, true);
            }
        PlayAdvanced(content, 1d / 60, false);
        PlayAdvanced(content, .25, true);
    }

    private static void CheckWaitsForPlayer(DefenseTutorial tutorial)
    {
        var step = tutorial.Step;
        var held = tutorial.Session.Statistics.SimulatedSeconds;
        for (var i = 0; i < 80; i++) tutorial.Update(.25);
        Check.Equal(step, tutorial.Step, $"{step} waits for the player");
        Check.Equal(held, tutorial.Session.Statistics.SimulatedSeconds, $"{step} preserves combat time");
    }

    private static void PlayLesson(GameContent content, int doctrine, int specialization, bool doubleSpeed)
    {
        var tutorial = new DefenseTutorial(content);
        var session = tutorial.Session;
        var ui = new UIManager(null!) { Tutorial = tutorial };
        var activations = new List<(int Wave, int Tower, ProtocolActivationOrigin Origin)>();
        session.ProtocolActivated += (tower, origin) => activations.Add((session.CurrentWave, tower.Id, origin));
        var elapsed = doubleSpeed ? .25 : 1d / 60;
        var input = new InputSnapshot { IsMouseOverLogicalCanvas = true };
        var escape = input with { EscapePressed = true };
        var start = input with { StartWavePressed = true };
        var activate = input with { OverdrivePressed = true };
        var sell = input with { SellPressed = true };
        var path = $"tutorial choices {doctrine}/{specialization} at {(doubleSpeed ? 2 : 1)}x";

        InputSnapshot Click(Vector2 point) => input with { MousePosition = point, LeftPressed = true };
        InputSnapshot ClickTarget() => Click(tutorial.FieldTarget ??
            throw new InvalidOperationException($"Missing field target at {tutorial.Step}"));
        InputSnapshot Upgrade(int choice) => input with
        {
            UpgradePressed = choice == 0, AlternateUpgradePressed = choice == 1
        };

        void Send(InputSnapshot frame, TutorialStep expected)
        {
            var before = tutorial.Step;
            Check.Equal(UiAction.None, ui.HandleTutorialInput(frame, tutorial), $"{path} input at {before}");
            tutorial.Update(elapsed);
            Check.Equal(expected, tutorial.Step, $"{path} after {before}");
        }

        void AdvanceTo(TutorialStep expected)
        {
            for (var frame = 0; frame < 60 * 20 && tutorial.Step != expected; frame++)
                tutorial.Update(elapsed);
            Check.Equal(expected, tutorial.Step, $"{path} combat progression");
        }

        void ContinueTo(TutorialStep next)
        {
            CheckWaitsForPlayer(tutorial);
            Send(doubleSpeed ? Click(UIManager.TutorialPlay.Center.ToVector2()) : start, next);
        }

        Check.Equal(TutorialStep.ChooseNeedle, tutorial.Step, "practice starts with the Needle");
        Check.Equal(UiAction.Pause, ui.HandleTutorialInput(escape, tutorial), "Escape outside placement pauses");
        Send(start, TutorialStep.ChooseNeedle);
        Send(input with { TowerHotkey = 3 }, TutorialStep.ChooseNeedle);
        Send(input with { TowerHotkey = 1 }, TutorialStep.PlaceNeedle);
        Send(escape, TutorialStep.ChooseNeedle);
        Check.True(session.PlacementTowerId is null, "Escape cancels the tower preview");
        Send(input with { TowerHotkey = 1 }, TutorialStep.PlaceNeedle);
        Send(ClickTarget() with { IsMouseOverLogicalCanvas = false }, TutorialStep.PlaceNeedle);
        Send(Click(new Vector2(490, 200)), TutorialStep.PlaceNeedle);
        Check.True(session.Towers.Count == 0 && session.CurrentWave == 0, "off-target clicks cannot spend or launch");
        Send(ClickTarget(), TutorialStep.ChooseFan);
        var needle = session.Towers.Single();
        Send(Upgrade(doctrine), TutorialStep.ChooseFan);
        Send(input with { TowerHotkey = 3 }, TutorialStep.PlaceFan);
        Send(ClickTarget(), TutorialStep.StartWave);
        var fan = session.Towers.Single(t => t.Definition.Id == "shard_fan");
        Send(start, TutorialStep.Approach);
        if (doubleSpeed) Send(input with { SpeedPressed = true }, TutorialStep.Approach);
        Check.Equal(doubleSpeed ? 2f : 1f, session.Speed, path);
        AdvanceTo(TutorialStep.SelectNeedle);
        Check.True(needle.LifetimeDamage > 0 && needle.RequiresDoctrine, "the basic Needle hits before upgrading");
        var firstHit = session.Statistics.SimulatedSeconds;
        Send(Click(fan.Position), TutorialStep.SelectNeedle);
        Send(ClickTarget(), TutorialStep.Doctrine);
        Send(sell, TutorialStep.Doctrine);
        Send(activate, TutorialStep.Doctrine);
        Send(Upgrade(doctrine), TutorialStep.ReviewDoctrine);
        Send(Upgrade(specialization), TutorialStep.ReviewDoctrine);
        Check.Equal(firstHit, session.Statistics.SimulatedSeconds, "choosing a doctrine holds the wave");
        Check.True(needle.DoctrineId == needle.Definition.Tier2Doctrines[doctrine].Id &&
                   needle.RequiresSpecialization, "the first upgrade can be inspected independently");
        ContinueTo(TutorialStep.WatchUpgrade);
        AdvanceTo(TutorialStep.Protocol);
        Check.True(session.Statistics.SimulatedSeconds > firstHit && session.Waves.IsActive,
            "the upgraded tower fights before the Protocol prompt");
        Send(sell, TutorialStep.Protocol);
        CheckWaitsForPlayer(tutorial);
        Send(activate, TutorialStep.Defend);
        Check.True(needle.IsOverdriven && activations.Single() == (1, needle.Id, ProtocolActivationOrigin.Manual),
            "the player activates Rapid Cycle on wave one");
        AdvanceTo(TutorialStep.WaveClear);
        Check.True(session.Economy.TotalKills == 6 && !session.Waves.IsActive, "six Crawlers finish the first exercise");
        ContinueTo(TutorialStep.Specialization);
        Check.Equal(1, session.CurrentWave, "continuing at the break does not launch another wave");
        Send(Upgrade(specialization), TutorialStep.ReviewSpecialty);
        Check.Equal(needle.Definition.Specializations[specialization].Id, needle.SpecializationId!, path);
        ContinueTo(TutorialStep.ChoosePlate);
        Send(input with { EmergencyPressed = true }, TutorialStep.PlacePlate);
        Send(input with { RightPressed = true }, TutorialStep.ChoosePlate);
        Check.Equal(1, session.EmergencyInventory, "canceling keeps the stored plate");
        Send(input with { EmergencyPressed = true }, TutorialStep.PlacePlate);
        Send(ClickTarget(), TutorialStep.StartWave);
        Send(start, TutorialStep.WatchPlate);
        AdvanceTo(TutorialStep.PlateFired);
        Check.Equal(1, session.Statistics.EmergencyTriggers, "the first pulse gets its own explanation");
        ContinueTo(TutorialStep.Defend);
        AdvanceTo(TutorialStep.WaveClear);
        Check.Equal(2, session.Statistics.EmergencyTriggers, "both plate pulses trigger");
        Check.Equal(14, session.Economy.TotalKills, "the second exercise stops eight more Crawlers");
        ContinueTo(TutorialStep.SelectNeedle);
        Send(ClickTarget(), TutorialStep.AutoProtocol);
        Send(activate, TutorialStep.AutoProtocol);
        Send(input with { AutoProtocolPressed = true }, TutorialStep.StartWave);
        Check.True(session.AutoOverdriveTowerId == needle.Id && activations.Count == 1,
            "arming the Needle does not spend a Protocol");
        Send(start, TutorialStep.WaitForAuto);
        AdvanceTo(TutorialStep.AutoFired);
        Check.True(needle.IsOverdriven && activations.Count == 2 &&
                   activations[1] == (3, needle.Id, ProtocolActivationOrigin.ArmedAutomatic),
            "wave three demonstrates a live automatic activation on the Needle");
        var remaining = session.OverdriveCooldownRemaining;
        CheckWaitsForPlayer(tutorial);
        Check.Equal(remaining, session.OverdriveCooldownRemaining, "reading the Auto explanation preserves cooldown");
        Send(start, TutorialStep.Defend);
        AdvanceTo(TutorialStep.Complete);
        Check.True(needle.LifetimeDamage > 0 && fan.LifetimeDamage > 0, "both towers hit the wave");
        Check.Equal(22, session.Economy.TotalKills, $"{path} stops every Crawler");
        Check.Equal(20, session.Economy.Lives, $"{path} preserves all lives");
        var finished = session.Statistics.SimulatedSeconds;
        Send(start, TutorialStep.Complete);
        Check.True(session.CurrentWave == 3 && !session.Waves.IsActive, "the lesson ends after three waves");
        Check.Equal(finished, session.Statistics.SimulatedSeconds, "the completion screen holds the field");
    }

    private static void PlayAdvanced(GameContent content, double elapsed, bool doubleSpeed)
    {
        var tutorial = new DefenseTutorial(content, TutorialKind.Advanced);
        var session = tutorial.Session;
        var ui = new UIManager(null!) { Tutorial = tutorial };
        var input = new InputSnapshot { IsMouseOverLogicalCanvas = true };
        InputSnapshot Target() => input with { MousePosition = tutorial.FieldTarget!.Value, LeftPressed = true };
        void Send(InputSnapshot frame, TutorialStep expected)
        {
            var before = tutorial.Step;
            Check.Equal(UiAction.None, ui.HandleTutorialInput(frame, tutorial), $"accepted input at {before}");
            tutorial.Update(elapsed);
            Check.Equal(expected, tutorial.Step, $"armor drill after {before}");
        }
        void WaitFor(TutorialStep expected, Action? inspect = null)
        {
            for (var i = 0; i < 1200 && tutorial.Step != expected; i++)
            {
                if (expected == TutorialStep.Complete)
                    Check.Equal(TutorialStep.Defend, tutorial.Step, "the final defense runs uninterrupted");
                tutorial.Update(elapsed);
                inspect?.Invoke();
            }
            Check.Equal(expected, tutorial.Step, "advanced combat progression");
        }

        var start = input with { StartWavePressed = true };
        Check.Equal(TutorialStep.StartWave, tutorial.Step, "advanced practice starts independently");
        Check.True(session.Towers.Count == 2 && session.Towers.All(t => t.Definition.Id == DefenseTutorial.NeedleId &&
            t.DeployAnimationRemaining == 0 && t.VisualScale == 1f), "both Needles are fully deployed before wave one");
        Send(start, TutorialStep.Approach);
        if (doubleSpeed) Send(input with { SpeedPressed = true }, TutorialStep.Approach);
        WaitFor(TutorialStep.InspectBrute);
        Check.True(session.Towers[0].LifetimeDamage > 0 && session.Towers[1].LifetimeDamage == 0 && session.Enemies.Count == 1,
            "one Brute shows the effect of the basic Needle before adding the Breaker");
        var held = session.Statistics.SimulatedSeconds;
        Send(Target() with { IsMouseOverLogicalCanvas = false }, TutorialStep.InspectBrute);
        Send(Target(), TutorialStep.ReadArmor);
        Check.True(ui.SelectedEnemyIntelTarget(session) is { EffectiveArmor: 4 },
            "the first Brute stays pinned during the armor explanation");
        CheckWaitsForPlayer(tutorial);
        Send(start, TutorialStep.SelectRail);
        Send(Target(), TutorialStep.ReadPierce);
        Check.True(session.SelectedTower == session.Towers[1], "the Piercing Rail stays selected for comparison");
        CheckWaitsForPlayer(tutorial);
        Check.Equal(held, session.Statistics.SimulatedSeconds, "armor and Pierce share one combat pause");
        Send(start, TutorialStep.Defend);
        WaitFor(TutorialStep.WaveClear);
        Check.True(session.Economy.TotalKills == 1 && session.Towers.Count == 2,
            "the Needles stop the first Brute before the Breaker lesson");
        CheckWaitsForPlayer(tutorial);
        Send(start, TutorialStep.ChooseBreaker);
        Send(input with { TowerHotkey = 6 }, TutorialStep.PlaceBreaker);
        Send(input with { RightPressed = true }, TutorialStep.ChooseBreaker);
        Send(input with { TowerHotkey = 6 }, TutorialStep.PlaceBreaker);
        Send(Target(), TutorialStep.ReviewBreaker);
        var breaker = session.Towers[2];
        Check.True(session.SelectedTower == breaker && breaker.Level.ArmorPierce > 0 && !breaker.IsOverdriven,
            "the newly placed Breaker shows its innate Pierce before any Protocol");
        CheckWaitsForPlayer(tutorial);
        Send(start, TutorialStep.SelectRail);
        Check.Equal(5, tutorial.Current.Number, "selecting the Rail between waves introduces targeting");
        Send(Target(), TutorialStep.TargetRail);
        Send(input with { TargetPressed = true }, TutorialStep.TargetRail);
        Check.True(ui.IsTargetPickerOpen, "T opens the target picker");
        Send(input with { TowerHotkey = 2 }, TutorialStep.TargetRail);
        Send(input with { EscapePressed = true }, TutorialStep.TargetRail);
        Check.True(!ui.IsTargetPickerOpen, "Escape closes the target picker");
        Send(input with { TargetPressed = true }, TutorialStep.TargetRail);
        Send(input with { TowerHotkey = session.AvailableTargetModes.ToList().IndexOf(TargetMode.Armored) + 1 },
            TutorialStep.StartWave);
        Check.True(session.Towers[0].TargetMode == TargetMode.First && session.Towers[1].TargetMode == TargetMode.Armored
            && session.Towers[2].TargetMode == TargetMode.Armored, "split coverage across the formation");
        CheckWaitsForPlayer(tutorial);
        Check.True(session.CurrentWave == 1 && !session.Waves.IsActive, "targeting leaves wave two ready to start");
        Check.Equal(6, tutorial.Current.Number, "the player starts the mixed wave after targeting");

        var seen = new HashSet<ProjectileInstance>();
        var openingShots = new HashSet<int>();
        var splitShots = new HashSet<int>();
        var hits = new List<DamageReport>();
        session.DamageResolver.DamageApplied += hits.Add;

        // At one tick per frame the new projectiles still show the targets chosen at launch.
        void InspectShots()
        {
            foreach (var shot in session.Projectiles.Projectiles)
            {
                if (!seen.Add(shot) || shot.Target is not { } target) continue;
                var tower = session.Towers.Single(t => t.Id == shot.Payload.SourceTowerId);
                if (openingShots.Add(tower.Id))
                    Check.Equal("t3_brute", target.Definition.Id, $"tower {tower.Id} opens on a Brute");

                var range = session.GetEffectiveRange(tower);
                var inRange = session.Enemies.Where(e => Vector2.Distance(tower.Position, e.Position) <= range).ToArray();
                if (inRange.MaxBy(e => e.PathProgress)?.Definition.Id != "t2_runner" ||
                    !inRange.Any(e => e.Definition.Id == "t3_brute")) continue;
                Check.Equal(tower == session.Towers[0] ? "t2_runner" : "t3_brute", target.Definition.Id,
                    $"tower {tower.Id} after a Runner takes the lead");
                splitShots.Add(tower.Id);
            }
        }

        Send(start, TutorialStep.Defend);
        Check.Equal(tutorial.Total, tutorial.Current.Number, "watching the mixed wave is the final lesson");
        Check.Equal(doubleSpeed ? 2f : 1f, session.Speed, "wave two uses the selected practice speed");
        Send(input with { OverdrivePressed = true }, TutorialStep.Defend);
        WaitFor(TutorialStep.Complete, doubleSpeed ? null : InspectShots);
        if (!doubleSpeed)
            Check.True(session.Towers.All(t => splitShots.Contains(t.Id)),
                "each tower fires with a leading Runner and a Brute in range together");
        var runnerHits = hits.Where(hit => hit.Target?.Definition.Id == "t2_runner").ToArray();
        Check.True(runnerHits.Select(hit => hit.Target).Distinct().Count() == 2 &&
            runnerHits.All(hit => hit.SourceTowerId == session.Towers[0].Id), "only the basic Needle hits both Runners");
        foreach (var tower in new[] { session.Towers[1], breaker })
            Check.Equal(2, hits.Where(hit => hit.SourceTowerId == tower.Id && hit.Target?.Definition.Id == "t3_brute")
                .Select(hit => hit.Target).Distinct().Count(), $"tower {tower.Id} hits both Brutes");
        Check.Equal(0, session.Statistics.ProtocolActivations, "the towers handle the mixed wave with regular shots");
        Check.True(session.CurrentWave == 2 && session.Economy.TotalKills == 5 && session.Economy.EscapedEnemies == 0 &&
            session.Towers.All(t => t.LifetimeDamage > 0), "all three towers contribute to a clean defense");
        Check.True(new GameSession(content, "foundry_loop").Waves.GetAuthoredWave(1)!.Groups.Single().EnemyId == "t1_crawler",
            "the campaign retains its original first wave");
    }
}
