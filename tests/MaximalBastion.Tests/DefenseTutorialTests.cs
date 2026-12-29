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
                PlayLesson(content, doctrine, specialization);
        PlayAdvanced(content, 1d / 60, false);
        PlayAdvanced(content, .25, true);
    }

    private static void PlayLesson(GameContent content, int doctrine, int specialization)
    {
        var tutorial = new DefenseTutorial(content);
        var session = tutorial.Session;
        var ui = new UIManager(null!) { Tutorial = tutorial };
        var input = new InputSnapshot { IsMouseOverLogicalCanvas = true };
        var escape = input with { EscapePressed = true };
        var start = input with { StartWavePressed = true };
        var activate = input with { OverdrivePressed = true };
        var sell = input with { SellPressed = true };
        var path = $"tutorial choices {doctrine}/{specialization}";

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
            tutorial.Update(1d / 60);
            Check.Equal(expected, tutorial.Step, $"{path} after {before}");
        }

        void AdvanceTo(TutorialStep expected)
        {
            for (var frame = 0; frame < 60 * 20 && tutorial.Step != expected; frame++)
                tutorial.Update(1d / 60);
            Check.Equal(expected, tutorial.Step, $"{path} combat progression");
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
        Send(ClickTarget(), TutorialStep.Doctrine);
        var needle = session.Towers.Single();
        Send(sell, TutorialStep.Doctrine);
        Send(activate, TutorialStep.Doctrine);
        Send(Upgrade(doctrine), TutorialStep.Specialization);
        Send(Upgrade(specialization), TutorialStep.ChooseFan);
        Check.True(needle.DoctrineId == needle.Definition.Tier2Doctrines[doctrine].Id &&
                   needle.SpecializationId == needle.Definition.Specializations[specialization].Id, path);
        Send(input with { TowerHotkey = 3 }, TutorialStep.PlaceFan);
        Send(ClickTarget(), TutorialStep.ChoosePlate);
        var fan = session.Towers.Single(t => t.Definition.Id == "shard_fan");
        Send(input with { EmergencyPressed = true }, TutorialStep.PlacePlate);
        Send(input with { RightPressed = true }, TutorialStep.ChoosePlate);
        Check.Equal(1, session.EmergencyInventory, "canceling keeps the stored plate");
        Send(input with { EmergencyPressed = true }, TutorialStep.PlacePlate);
        Send(ClickTarget(), TutorialStep.StartWave);
        Send(start, TutorialStep.Approach);
        AdvanceTo(TutorialStep.SelectNeedle);
        Check.True(session.Waves.IsActive && session.Enemies.Count >= 2, "live enemies reach the Protocol lesson");
        var held = session.Statistics.SimulatedSeconds;
        Send(Click(fan.Position), TutorialStep.SelectNeedle);
        Send(ClickTarget(), TutorialStep.Protocol);
        Send(sell, TutorialStep.Protocol);
        tutorial.Update(.25);
        Check.Equal(held, session.Statistics.SimulatedSeconds, "combat waits for the player to activate Rapid Cycle");
        Send(activate, TutorialStep.AutoProtocol);
        Check.True(needle.IsOverdriven && session.Statistics.ProtocolActivations == 1, "Rapid Cycle activates once");
        Send(activate, TutorialStep.AutoProtocol);
        Check.Equal(held, session.Statistics.SimulatedSeconds, "the lesson waits for Auto before resuming");
        Send(input with { AutoProtocolPressed = true }, TutorialStep.Defend);
        Check.True(session.AutoOverdriveTowerId == needle.Id && session.OverdriveCooldownRemaining > 0,
            "Auto arms the Needle during the shared cooldown");
        AdvanceTo(TutorialStep.Complete);
        Check.True(needle.LifetimeDamage > 0 && fan.LifetimeDamage > 0, "both towers hit the wave");
        Check.Equal(2, session.Statistics.EmergencyTriggers, "both plate pulses trigger");
        Check.Equal(8, session.Economy.TotalKills, $"{path} stops every Crawler");
        Check.Equal(20, session.Economy.Lives, $"{path} preserves all lives");
        var finished = session.Statistics.SimulatedSeconds;
        Send(start, TutorialStep.Complete);
        Check.True(session.CurrentWave == 1 && !session.Waves.IsActive, "the lesson ends after one wave");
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
        void WaitFor(TutorialStep expected)
        {
            for (var i = 0; i < 1200 && tutorial.Step != expected; i++) tutorial.Update(elapsed);
            Check.Equal(expected, tutorial.Step, "advanced combat progression");
        }

        Check.Equal(TutorialStep.ChooseBreaker, tutorial.Step, "advanced practice starts independently");
        Send(input with { TowerHotkey = 6 }, TutorialStep.PlaceBreaker);
        Send(input with { RightPressed = true }, TutorialStep.ChooseBreaker);
        Send(input with { TowerHotkey = 6 }, TutorialStep.PlaceBreaker);
        Send(Target(), TutorialStep.SelectRail);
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
        Send(input with { StartWavePressed = true }, TutorialStep.Approach);
        if (doubleSpeed) Send(input with { SpeedPressed = true }, TutorialStep.Approach);
        WaitFor(TutorialStep.InspectBrute);
        var held = session.Statistics.SimulatedSeconds;
        Send(Target() with { IsMouseOverLogicalCanvas = false }, TutorialStep.InspectBrute);
        Send(Target(), TutorialStep.SelectBreaker);
        var brute = ui.SelectedEnemyIntelTarget(session);
        Check.True(brute is { EffectiveArmor: 4 } && session.Enemies.Count(e => e.BaseArmor > 0) == 2,
            "a Brute with intact armor is pinned before the Protocol");
        Send(Target(), TutorialStep.BreachOrder);
        Send(input with { AutoProtocolPressed = true }, TutorialStep.BreachOrder);
        Send(input with { OverdrivePressed = true }, TutorialStep.InspectBreak);
        Send(Target(), TutorialStep.CompareArmor);
        Check.True(ui.SelectedEnemyIntelTarget(session) == brute && brute!.EffectiveArmor == 0 &&
                   session.Enemies.All(e => e.EffectiveArmor == 0), "the same Brute and its partner lose armor");
        Check.Equal(held, session.Statistics.SimulatedSeconds, "reading and inspecting armor consumes no effect time");
        Send(input with { StartWavePressed = true }, TutorialStep.Defend);
        WaitFor(TutorialStep.Complete);
        Check.True(session.Economy.TotalKills == 4 && session.Economy.EscapedEnemies == 0 &&
            session.Towers.All(t => t.LifetimeDamage > 0), "all three towers contribute to a clean defense");
        Check.True(new GameSession(content, "foundry_loop").Waves.GetAuthoredWave(1)!.Groups.Single().EnemyId == "t1_crawler",
            "the campaign retains its original first wave");
    }
}
