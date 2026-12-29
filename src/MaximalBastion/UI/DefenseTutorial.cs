using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.UI;

internal enum TutorialStep
{
    ChooseNeedle, PlaceNeedle, Doctrine, Specialization, ChooseFan, PlaceFan,
    ChoosePlate, PlacePlate, StartWave, Approach, SelectNeedle, Protocol, Defend, Complete
}

/// <summary>One practice wave. Only actions accepted by the live session advance the lesson.</summary>
internal sealed class DefenseTutorial(GameContent content)
{
    internal const string NeedleId = "needle_turret";
    internal const string FanId = "shard_fan";
    internal GameSession Session { get; } = new(content, "foundry_loop", "easy", "standard");

    internal TutorialStep Step
    {
        get
        {
            if (Session.CurrentWave > 0)
            {
                if (!Session.Waves.IsActive) return TutorialStep.Complete;
                if (Session.Statistics.ProtocolActivations > 0) return TutorialStep.Defend;
                if (Session.Enemies.Count < 2) return TutorialStep.Approach;
                return Session.SelectedTower == Session.Towers[0] ? TutorialStep.Protocol : TutorialStep.SelectNeedle;
            }

            if (Session.Towers.Count == 0)
                return Session.PlacementTowerId == NeedleId ? TutorialStep.PlaceNeedle : TutorialStep.ChooseNeedle;
            if (Session.Towers[0].RequiresDoctrine) return TutorialStep.Doctrine;
            if (Session.Towers[0].RequiresSpecialization) return TutorialStep.Specialization;
            if (Session.Towers.Count == 1)
                return Session.PlacementTowerId == FanId ? TutorialStep.PlaceFan : TutorialStep.ChooseFan;
            if (Session.Statistics.EmergencyDeployments == 0)
                return Session.TacticalPlacement == TacticalPlacementKind.PulsePlate
                    ? TutorialStep.PlacePlate : TutorialStep.ChoosePlate;
            return TutorialStep.StartWave;
        }
    }

    internal Vector2? FieldTarget => Step switch
    {
        TutorialStep.PlaceNeedle => new Vector2(195, 175),
        TutorialStep.PlaceFan => new Vector2(45, 195),
        TutorialStep.PlacePlate => new Vector2(65, 104),
        TutorialStep.SelectNeedle => Session.Towers[0].Position,
        _ => null
    };

    internal bool PointsAtTarget(Vector2 point, float radius = 30) =>
        FieldTarget is { } target && Vector2.DistanceSquared(point, target) <= radius * radius;

    internal bool HoldingWave => Step is TutorialStep.SelectNeedle or TutorialStep.Protocol or TutorialStep.Complete;

    internal void Update(double elapsedSeconds)
    {
        // Hold the first encounter until the player has tried the tower's Protocol.
        // Practice never schedules a campaign checkpoint or an automatic next wave.
        if (!HoldingWave) Session.Update(elapsedSeconds);
    }

    internal readonly record struct Lesson(int Number, string Title, string Action, string Detail);
    internal const int Total = 8;
    internal Lesson Current => Step switch
    {
        TutorialStep.ChooseNeedle => new(1, "Protect the exit",
            $"Select the Needle Turret ({Session.Content.Towers[NeedleId].PurchaseCost} credits).",
            "Each Crawler that gets through costs a life."),
        TutorialStep.PlaceNeedle => new(1, "Cover the bend",
            "Place the Needle Turret in the gold ring.",
            "It can fire on both sides of the bend."),
        TutorialStep.Doctrine => new(2, "Upgrade your turret",
            "Choose Quick Feed or Heavy Needles in Intel.",
            "Quick Feed fires faster. Heavy Needles reach farther."),
        TutorialStep.Specialization => new(3, "Pick a specialty",
            "Choose Ricochet Array or Piercing Rail.",
            "Bounce shots to a second enemy or pierce armor."),
        TutorialStep.ChooseFan => new(4, "Add a second tower",
            $"Select the Shard Fan ({Session.Content.Towers[FanId].PurchaseCost} credits).",
            "It fires a spread of shards at close range."),
        TutorialStep.PlaceFan => new(4, "Overlap their range",
            "Place the Shard Fan in the gold ring.",
            "Both towers will cover the first turn."),
        TutorialStep.ChoosePlate => new(5, "Set a trap",
            "Select your stored Pulse Plate.",
            "You start with one free plate. It fires twice."),
        TutorialStep.PlacePlate => new(5, "Slow the first group",
            "Place the plate on the road in the gold ring.",
            "Each pulse damages and stuns nearby enemies."),
        TutorialStep.StartWave => new(6, "Send the first wave",
            "Select Start Wave to let the Crawlers in.",
            "Your towers fire automatically at enemies in range."),
        TutorialStep.Approach => new(6, "Watch the entrance",
            "Crawlers enter at the top left.",
            "The wave will pause so you can try a Protocol."),
        TutorialStep.SelectNeedle => new(7, "Use a tower ability",
            "Select the Needle Turret in the gold ring.",
            "Each tower has a special ability called a Protocol."),
        TutorialStep.Protocol => new(7, "Activate Rapid Cycle",
            "Use Rapid Cycle to resume the wave.",
            "This Protocol doubles fire rate for six seconds."),
        TutorialStep.Defend => new(8, "Hold the line",
            "Watch the enemy count fall.",
            "Kills earn credits for more towers and upgrades."),
        TutorialStep.Complete => new(8, "Tutorial complete",
            $"{Session.Economy.TotalKills} Crawlers stopped   ·   {Session.Economy.Lives} lives left",
            $"Build on your own and defend all {Session.TotalWaves} campaign waves."),
        _ => throw new InvalidOperationException()
    };

    internal object Guide
    {
        get
        {
            var lesson = Current;
            var action = Step switch
            {
                TutorialStep.PlaceNeedle or TutorialStep.PlaceFan or TutorialStep.PlacePlate =>
                    "Tap the gold ring, then tap Place here.",
                TutorialStep.Doctrine or TutorialStep.Specialization =>
                    "Tap Choose upgrade, then preview and confirm either option.",
                TutorialStep.SelectNeedle => "Wave paused. Tap the Needle Turret in the gold ring.",
                _ => lesson.Action
            };
            return new { Step, lesson.Number, Total, lesson.Title, hint = $"{action} {lesson.Detail}" };
        }
    }

    internal static void DrawMarker(SpriteBatch batch, PrimitiveRenderer p, Vector2 target, bool reducedEffects, float time)
    {
        var accent = ColorPalette.Gold;
        var pulse = reducedEffects ? 0 : 2 * MathF.Sin(time * 4);
        p.Ring(batch, target, 28, ColorPalette.Canvas, 5);
        p.Ring(batch, target, 28, accent, 3);
        var tip = target + new Vector2(0, 34 + pulse);
        for (var side = -1; side <= 1; side += 2)
        {
            var wing = tip + new Vector2(8 * side, 7);
            p.Line(batch, tip, wing, ColorPalette.Canvas, 6);
            p.Line(batch, tip, wing, accent, 3);
        }
    }
}
