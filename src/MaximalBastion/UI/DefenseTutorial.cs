using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.UI;

internal enum TutorialKind { Basic, Advanced, Touch }

internal enum TutorialStep
{
    ChooseNeedle, PlaceNeedle, Doctrine, Specialization, ChooseFan, PlaceFan,
    ChoosePlate, PlacePlate, StartWave, Approach, SelectNeedle, Protocol, Defend, Complete,
    AutoProtocol, ChooseBreaker, PlaceBreaker, SelectRail, TargetRail, InspectBrute,
    SelectBreaker, BreachOrder, InspectBreak, CompareArmor
}

/// <summary>One practice wave. Only actions accepted by the live session advance the lesson.</summary>
internal sealed class DefenseTutorial(GameContent content, TutorialKind kind = TutorialKind.Basic)
{
    internal const string NeedleId = "needle_turret";
    internal const string FanId = "shard_fan";
    internal const string BreakerId = "breaker_cannon";
    private const string BruteId = "t3_brute";
    internal bool Advanced => kind == TutorialKind.Advanced;
    internal GameSession Session { get; } = kind == TutorialKind.Advanced
        ? CreateArmorPractice(content) : new(content, "foundry_loop", "easy", "standard");
    private bool _inspectedArmor;
    private bool _inspectedBreak;
    private bool _resumed;

    private static GameSession CreateArmorPractice(GameContent content)
    {
        // Reuse two small formations from Cinderworks without touching its campaign schedule.
        var map = content.Maps["foundry_loop"];
        var formations = content.WaveSets[map.WaveSet].Waves.SelectMany(w => w.Groups);
        WaveGroupDefinition Pair(string enemyId) =>
            formations.First(g => g.EnemyId == enemyId && g.Count == 2 && g.Rank == "Standard");
        var practice = new GameContent
        {
            Map = map, Towers = content.Towers, Enemies = content.Enemies, Tactics = content.Tactics,
            Difficulties = content.Difficulties, Challenges = content.Challenges,
            Waves = new() { Waves = [new() { Number = 1, Groups = [Pair(BruteId), Pair("t2_runner")] }] }
        };
        var session = new GameSession(practice, map.Id, "easy", "standard");
        if (!session.TryPlaceTower(NeedleId, new Vector2(185, 175), selectPlaced: false) ||
            !session.TryPlaceTower(NeedleId, new Vector2(45, 195), selectPlaced: false) ||
            !session.TryChooseTowerDoctrine(session.Towers[1].Id, "needle_calibrator") ||
            !session.TrySpecializeTower(session.Towers[1].Id, "rail_pin"))
            throw new InvalidOperationException("The armor lesson needs a basic Needle and a Piercing Rail.");
        // The field is already defended. Give the player the cost of the new cannon.
        session.Economy.AddCredits(content.Towers[BreakerId].PurchaseCost - session.Economy.Credits);
        return session;
    }

    private TutorialStep ArmorStep
    {
        get
        {
            if (Session.Towers.Count == 2)
                return Session.PlacementTowerId == BreakerId ? TutorialStep.PlaceBreaker : TutorialStep.ChooseBreaker;
            var rail = Session.Towers[1];
            if (rail.TargetMode != TargetMode.Armored)
                return Session.SelectedTower == rail ? TutorialStep.TargetRail : TutorialStep.SelectRail;
            if (Session.CurrentWave == 0) return TutorialStep.StartWave;
            if (!Session.Waves.IsActive) return TutorialStep.Complete;
            if (_resumed) return TutorialStep.Defend;
            if (!_inspectedArmor)
                return Session.Enemies.Any(enemy => enemy.Definition.Id == BruteId && enemy.DistanceAlongPath >= 210)
                    ? TutorialStep.InspectBrute : TutorialStep.Approach;
            if (Session.Statistics.ProtocolActivations == 0)
                return Session.SelectedTower == Session.Towers[2] ? TutorialStep.BreachOrder : TutorialStep.SelectBreaker;
            return _inspectedBreak ? TutorialStep.CompareArmor : TutorialStep.InspectBreak;
        }
    }

    internal void InspectArmor()
    {
        if (Step == TutorialStep.InspectBrute) _inspectedArmor = true;
        else if (Step == TutorialStep.InspectBreak) _inspectedBreak = true;
    }

    internal void Resume()
    {
        if (Step == TutorialStep.CompareArmor) _resumed = true;
    }

    internal TutorialStep Step
    {
        get
        {
            if (Advanced) return ArmorStep;
            if (Session.CurrentWave > 0)
            {
                if (!Session.Waves.IsActive) return TutorialStep.Complete;
                if (Session.Statistics.ProtocolActivations > 0)
                    return kind == TutorialKind.Basic && Session.AutoOverdriveTowerId != Session.Towers[0].Id
                        ? TutorialStep.AutoProtocol : TutorialStep.Defend;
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
        TutorialStep.PlaceBreaker => new Vector2(250, 175),
        TutorialStep.SelectRail => Session.Towers[1].Position,
        TutorialStep.SelectBreaker => Session.Towers[2].Position,
        TutorialStep.InspectBrute or TutorialStep.InspectBreak =>
            Session.Enemies.First(enemy => enemy.Definition.Id == BruteId).Position,
        _ => null
    };

    internal bool PointsAtTarget(Vector2 point, float radius = 30) =>
        FieldTarget is { } target && Vector2.DistanceSquared(point, target) <= radius * radius;

    internal bool HoldingWave => Step is TutorialStep.SelectNeedle or TutorialStep.Protocol or TutorialStep.AutoProtocol
        or TutorialStep.InspectBrute or TutorialStep.SelectBreaker or TutorialStep.BreachOrder
        or TutorialStep.InspectBreak or TutorialStep.CompareArmor or TutorialStep.Complete;

    internal void Update(double elapsedSeconds)
    {
        // Practice never schedules a campaign checkpoint or an automatic next wave.
        if (!HoldingWave) Session.Update(elapsedSeconds);
    }

    internal readonly record struct Lesson(int Number, string Title, string Action, string Detail);
    internal int Total => kind == TutorialKind.Basic ? 9 : 8;
    internal Lesson Current => Advanced ? ArmorLesson : Step switch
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
            "Use Rapid Cycle on your Needle Turret.",
            "This Protocol doubles fire rate for six seconds."),
        TutorialStep.AutoProtocol => new(8, "One Auto slot",
            "Click AUTO OFF or press A to arm Rapid Cycle.",
            "Auto and manual Protocols share a cooldown."),
        TutorialStep.Defend when kind == TutorialKind.Basic => new(Total, "Rapid Cycle is armed",
            "Auto waits for 4 enemies or an Elite or Boss in range.",
            "Each tower has its own trigger. Kills earn credits."),
        TutorialStep.Defend => new(Total, "Hold the line",
            "Watch the enemy count fall.",
            "Kills earn credits for more towers and upgrades."),
        TutorialStep.Complete when kind == TutorialKind.Basic => new(Total, "Basic defense complete",
            $"{Session.Economy.TotalKills} Crawlers stopped   ·   {Session.Economy.Lives} lives left",
            $"In campaign, start the next wave within {GameConstants.IntermissionSeconds:0}s for +{GameConstants.EarlyStartBonus} credits."),
        TutorialStep.Complete => new(Total, "Tutorial complete",
            $"{Session.Economy.TotalKills} Crawlers stopped   ·   {Session.Economy.Lives} lives left",
            $"Build on your own and defend all {Session.TotalWaves} campaign waves."),
        _ => throw new InvalidOperationException()
    };

    private Lesson ArmorLesson => Step switch
    {
        TutorialStep.ChooseBreaker => new(1, "Two Brutes incoming",
            $"Select the Breaker Cannon ({Session.Content.Towers[BreakerId].PurchaseCost} credits).",
            "Its 6 Pierce ignores all 4 points of Brute armor."),
        TutorialStep.PlaceBreaker => new(1, "Cover the turn",
            "Place the Breaker in the gold ring.",
            "It prioritizes armored enemies by default."),
        TutorialStep.SelectRail => new(2, "A second armor counter",
            "Select the upgraded Needle on the left.",
            "Its Piercing Rail ignores 5 armor per shot."),
        TutorialStep.TargetRail => new(2, "Split their targets",
            "Click FIRST or press T, then choose ARMORED.",
            "Leave the other Needle on First to catch Runners."),
        TutorialStep.StartWave => new(3, "Watch the formation",
            "Select Start Wave to send in both groups.",
            "Two fast Runners will try to pass the Brutes."),
        TutorialStep.Approach => new(3, "Watch the formation",
            "Watch the Brutes enter the bend.",
            "The wave will pause for a closer look."),
        TutorialStep.InspectBrute => new(4, "Read enemy defenses",
            "Click the Brute in the ring to pin its Intel.",
            "Check its armor and the lives a breach would cost."),
        TutorialStep.SelectBreaker => new(5, "Armor blocks each hit",
            "Select the Breaker Cannon in the ring.",
            "4 armor cuts a basic Needle hit from 8 to 4."),
        TutorialStep.BreachOrder => new(6, "Help the whole defense",
            "Activate Breach Order on the Breaker.",
            "Pierce helps one shot. Armor Break helps all towers."),
        TutorialStep.InspectBreak => new(7, "Inspect the Brute again",
            "Click the same Brute to see Armor Break.",
            "Active effects and their timers appear in Intel."),
        TutorialStep.CompareArmor => new(7, "Armor dropped to zero",
            "The basic Needle can now deal all 8 damage.",
            "Armor Break lasts five seconds. Time it for a group."),
        TutorialStep.Defend => new(8, "Split the work",
            "The Rail and Breaker focus on armor.",
            "The basic Needle tracks whoever is closest to the exit."),
        TutorialStep.Complete => new(8, "Advanced defense complete",
            $"{Session.Economy.TotalKills} enemies stopped   ·   {Session.Economy.Lives} lives left",
            "Check the next threat before spending your credits."),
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
