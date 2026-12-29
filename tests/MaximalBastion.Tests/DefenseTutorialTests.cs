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
        Send(activate, TutorialStep.Defend);
        Check.True(needle.IsOverdriven && session.Statistics.ProtocolActivations == 1, "Rapid Cycle activates once");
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
}
