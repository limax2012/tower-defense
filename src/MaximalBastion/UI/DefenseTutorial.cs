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
    SelectBreaker, BreachOrder, InspectBreak, CompareArmor, ReviewDoctrine, WatchUpgrade,
    ReviewSpecialty, WatchPlate, PlateFired, WaitForAuto, AutoFired, WaveClear, ReadArmor, ReadPierce,
    ReviewBreaker, ArmorBreakChoice
}

/// <summary>Guided practice advances on live combat events, accepted actions and player acknowledgments.</summary>
internal sealed class DefenseTutorial(GameContent content, TutorialKind kind = TutorialKind.Basic)
{
    internal const string NeedleId = "needle_turret";
    internal const string FanId = "shard_fan";
    internal const string BreakerId = "breaker_cannon";
    private const string BruteId = "t3_brute";
    internal bool Advanced => kind == TutorialKind.Advanced;
    internal GameSession Session { get; } = kind == TutorialKind.Touch
        ? new(content, "foundry_loop", "easy", "standard") : CreatePractice(content, kind);
    private readonly HashSet<(int Wave, TutorialStep Step)> _reviewed = [];
    private bool _inspectedArmor;
    private bool _inspectedBreak;
    private bool _skipArmorBreak;

    private static GameSession CreatePractice(GameContent content, TutorialKind kind)
    {
        // Each exercise borrows a formation from the authored route with opening health and speed.
        var map = content.Maps["foundry_loop"];
        var waves = content.WaveSets[map.WaveSet].Waves;
        WaveGroupDefinition Group(int wave, string enemyId) =>
            waves.Single(w => w.Number == wave).Groups.First(g => g.EnemyId == enemyId);
        var practice = new GameContent
        {
            Map = map, Towers = content.Towers, Enemies = content.Enemies, Tactics = content.Tactics,
            Difficulties = content.Difficulties, Challenges = content.Challenges,
            Waves = new()
            {
                Waves = kind == TutorialKind.Basic
                    ? [
                        new() { Number = 1, Groups = [Group(3, "t1_crawler")] },
                        new() { Number = 2, Groups = [Group(1, "t1_crawler")] },
                        new() { Number = 3, Groups = [Group(15, "t1_crawler")] }
                    ]
                    : [
                        new() { Number = 1, Groups = [Group(6, BruteId)] },
                        new() { Number = 2, Groups = [Group(7, BruteId), Group(3, "t2_runner")] }
                    ]
            }
        };
        var session = new GameSession(practice, map.Id, "easy", "standard");
        if (kind == TutorialKind.Basic) return session;

        // The basic Needle is supplied. The first clear funds the Breaker after the Rail upgrades.
        session.Economy.AddCredits(content.Towers[NeedleId].PurchaseCost);
        if (!session.TryPlaceTower(NeedleId, new Vector2(185, 175), selectPlaced: false) ||
            !session.TryPlaceTower(NeedleId, new Vector2(305, 175), selectPlaced: false) ||
            !session.TryChooseTowerDoctrine(session.Towers[1].Id, "needle_calibrator") ||
            !session.TrySpecializeTower(session.Towers[1].Id, "rail_pin"))
            throw new InvalidOperationException("The armor lesson needs a basic Needle and a Piercing Rail.");
        return session;
    }

    internal TutorialStep Step
    {
        get
        {
            if (kind == TutorialKind.Touch) return TouchStep;
            if (Session.IsVictory || Session.IsDefeat) return TutorialStep.Complete;
            if (Session.Waves.IsActive) return Advanced ? ArmorCombat() : BasicCombat();
            if (Session.CurrentWave > 0 && !Reviewed(TutorialStep.WaveClear)) return TutorialStep.WaveClear;
            return Advanced ? ArmorPlanning() : BasicPlanning();
        }
    }

    private TutorialStep BasicPlanning()
    {
        if (Session.Towers.Count == 0)
            return Session.PlacementTowerId == NeedleId ? TutorialStep.PlaceNeedle : TutorialStep.ChooseNeedle;
        if (Session.Towers.Count == 1)
            return Session.PlacementTowerId == FanId ? TutorialStep.PlaceFan : TutorialStep.ChooseFan;
        var needle = Session.Towers[0];
        if (Session.CurrentWave == 1)
        {
            if (needle.RequiresSpecialization) return TutorialStep.Specialization;
            if (!Reviewed(TutorialStep.ReviewSpecialty)) return TutorialStep.ReviewSpecialty;
            if (Session.Statistics.EmergencyDeployments == 0)
                return Session.TacticalPlacement == TacticalPlacementKind.PulsePlate
                    ? TutorialStep.PlacePlate : TutorialStep.ChoosePlate;
        }
        if (Session.CurrentWave == 2 && Session.AutoOverdriveTowerId != needle.Id)
            return Session.SelectedTower == needle ? TutorialStep.AutoProtocol : TutorialStep.SelectNeedle;
        return TutorialStep.StartWave;
    }

    private TutorialStep BasicCombat()
    {
        var needle = Session.Towers[0];
        switch (Session.CurrentWave)
        {
            case 1:
                if (needle.LifetimeDamage == 0) return TutorialStep.Approach;
                if (needle.RequiresDoctrine)
                    return Session.SelectedTower == needle ? TutorialStep.Doctrine : TutorialStep.SelectNeedle;
                if (!Reviewed(TutorialStep.ReviewDoctrine)) return TutorialStep.ReviewDoctrine;
                if (Session.Statistics.ProtocolActivations == 0)
                    return Session.GetProtocolTargets(needle).Count >= 3 ? TutorialStep.Protocol : TutorialStep.WatchUpgrade;
                break;
            case 2:
                if (Session.Statistics.EmergencyTriggers == 0) return TutorialStep.WatchPlate;
                if (!Reviewed(TutorialStep.PlateFired)) return TutorialStep.PlateFired;
                break;
            case 3:
                if (Session.Statistics.ProtocolActivations < 2) return TutorialStep.WaitForAuto;
                if (!Reviewed(TutorialStep.AutoFired)) return TutorialStep.AutoFired;
                break;
        }
        return TutorialStep.Defend;
    }

    private TutorialStep ArmorPlanning()
    {
        if (Session.CurrentWave == 0) return TutorialStep.StartWave;
        if (Session.Towers.Count == 2)
            return Session.PlacementTowerId == BreakerId ? TutorialStep.PlaceBreaker : TutorialStep.ChooseBreaker;
        if (!Reviewed(TutorialStep.ReviewBreaker)) return TutorialStep.ReviewBreaker;
        var rail = Session.Towers[1];
        if (rail.TargetMode != TargetMode.Armored)
            return Session.SelectedTower == rail ? TutorialStep.TargetRail : TutorialStep.SelectRail;
        return Reviewed(TutorialStep.ArmorBreakChoice) ? TutorialStep.StartWave : TutorialStep.ArmorBreakChoice;
    }

    private TutorialStep ArmorCombat()
    {
        if (Session.CurrentWave == 1)
        {
            if (Session.Towers[0].LifetimeDamage == 0) return TutorialStep.Approach;
            if (!_inspectedArmor) return TutorialStep.InspectBrute;
            if (!Reviewed(TutorialStep.ReadArmor)) return TutorialStep.ReadArmor;
            if (Session.SelectedTower != Session.Towers[1]) return TutorialStep.SelectRail;
            return Reviewed(TutorialStep.ReadPierce) ? TutorialStep.Defend : TutorialStep.ReadPierce;
        }

        if (_skipArmorBreak || Reviewed(TutorialStep.CompareArmor)) return TutorialStep.Defend;
        if (!_inspectedArmor)
            return Session.Enemies.Any(enemy => enemy.Definition.Id == BruteId && enemy.DistanceAlongPath >= 210)
                ? TutorialStep.InspectBrute : TutorialStep.Approach;
        if (Session.Statistics.ProtocolActivations == 0)
            return Session.SelectedTower == Session.Towers[2] ? TutorialStep.BreachOrder : TutorialStep.SelectBreaker;
        return _inspectedBreak ? TutorialStep.CompareArmor : TutorialStep.InspectBreak;
    }

    internal void InspectArmor()
    {
        if (Step == TutorialStep.InspectBrute) _inspectedArmor = true;
        else if (Step == TutorialStep.InspectBreak) _inspectedBreak = true;
    }

    private bool Reviewed(TutorialStep step) => _reviewed.Contains((Session.CurrentWave, step));

    internal bool AwaitingContinue => Step is TutorialStep.WaveClear or TutorialStep.ReviewDoctrine
        or TutorialStep.ReviewSpecialty or TutorialStep.PlateFired or TutorialStep.AutoFired
        or TutorialStep.ReadArmor or TutorialStep.ReadPierce or TutorialStep.CompareArmor
        or TutorialStep.ReviewBreaker or TutorialStep.ArmorBreakChoice;

    internal void Resume(bool skipArmorBreak = false)
    {
        if (!AwaitingContinue) return;
        var step = Step;
        _reviewed.Add((Session.CurrentWave, step));
        if (step == TutorialStep.ArmorBreakChoice) _skipArmorBreak = skipArmorBreak;
        if (step == TutorialStep.WaveClear) _inspectedArmor = false;
    }

    private TutorialStep TouchStep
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
        TutorialStep.PlaceBreaker => new Vector2(245, 175),
        TutorialStep.SelectRail => Session.Towers[1].Position,
        TutorialStep.SelectBreaker => Session.Towers[2].Position,
        TutorialStep.InspectBrute or TutorialStep.InspectBreak =>
            Session.Enemies.First(enemy => enemy.Definition.Id == BruteId).Position,
        _ => null
    };

    internal bool PointsAtTarget(Vector2 point, float radius = 30) =>
        FieldTarget is { } target && Vector2.DistanceSquared(point, target) <= radius * radius;

    internal bool Watching => Step is TutorialStep.Approach or TutorialStep.Defend or TutorialStep.WatchUpgrade
        or TutorialStep.WatchPlate or TutorialStep.WaitForAuto;

    internal bool HoldingWave => kind == TutorialKind.Touch
        ? Step is TutorialStep.SelectNeedle or TutorialStep.Protocol or TutorialStep.Complete
        : !Watching;

    internal void Update(double elapsedSeconds)
    {
        // Practice never schedules a campaign checkpoint or an automatic next wave.
        if (!HoldingWave) Session.Update(elapsedSeconds);
    }

    internal readonly record struct Lesson(int Number, string Title, string Action, string Detail);
    internal int Total => kind switch { TutorialKind.Basic => 12, TutorialKind.Advanced => 10, _ => 8 };
    internal Lesson Current => Advanced ? ArmorLesson : kind == TutorialKind.Touch ? TouchLesson : BasicLesson;

    private Lesson BasicLesson => Step switch
    {
        TutorialStep.ChooseNeedle => new(1, "Protect the exit",
            $"Select the Needle Turret ({Session.Content.Towers[NeedleId].PurchaseCost} credits).",
            "Each Crawler that gets through costs a life."),
        TutorialStep.PlaceNeedle => new(1, "Cover the bend",
            "Place the Needle Turret in the gold ring.",
            "It can fire on both sides of the bend."),
        TutorialStep.ChooseFan => new(2, "Cover the entrance",
            $"Select the Shard Fan ({Session.Content.Towers[FanId].PurchaseCost} credits).",
            "It fires a spread of shards at close range."),
        TutorialStep.PlaceFan => new(2, "Overlap their range",
            "Place the Shard Fan in the gold ring.",
            "Both towers will cover the first turn."),
        TutorialStep.StartWave when Session.CurrentWave == 0 => new(3, "Your first defense",
            "Start wave 1 and watch the bend.",
            "Towers fire on their own when enemies enter range."),
        TutorialStep.Approach => new(3, "Watch the bend",
            "Follow the first Crawler.",
            "Watch where the Needle starts firing."),
        TutorialStep.SelectNeedle when Session.CurrentWave == 1 => new(4, "Your Needle hit a Crawler",
            "Select the Needle in the gold ring.",
            "You can upgrade a tower during combat."),
        TutorialStep.Doctrine => new(4, "Choose an upgrade",
            "Choose Quick Feed or Heavy Needles in Intel.",
            "Quick Feed fires faster. Heavy Needles reach farther."),
        TutorialStep.ReviewDoctrine when Session.Towers[0].DoctrineId == "needle_cycler" =>
            new(4, "Quick Feed installed",
                "Your Needle fires more often.",
                "Watch how quickly it shoots when you resume."),
        TutorialStep.ReviewDoctrine => new(4, "Heavy Needles installed",
            "Your shots hit harder and reach farther.",
            "The circle shows the turret's new range."),
        TutorialStep.WatchUpgrade => new(4, "Watch your upgrade",
            "Follow the Needle's shots.",
            "The wave will pause when a group is in range."),
        TutorialStep.Protocol => new(5, "Your first Protocol",
            "Activate Rapid Cycle with the button or E.",
            "This tower ability doubles fire rate for six seconds."),
        TutorialStep.Defend when Session.CurrentWave == 1 => new(5, "Rapid Cycle is active",
            "Watch your Needle fire faster.",
            "The bar under Rapid Cycle shows time left."),
        TutorialStep.WaveClear when Session.CurrentWave == 1 => new(5, "First wave clear",
            $"{Session.Economy.TotalKills} Crawlers stopped. You have {Session.Economy.Credits} credits.",
            "Use the credits you earned to improve your Needle."),
        TutorialStep.Specialization => new(6, "Pick a specialty",
            "Choose Ricochet Array or Piercing Rail.",
            "One bounces shots. The other punches through armor."),
        TutorialStep.ReviewSpecialty when Session.Towers[0].SpecializationId == "rapid_array" =>
            new(6, "Ricochet Array installed",
                "Your shots can bounce to a second enemy.",
                "This works best when enemies travel together."),
        TutorialStep.ReviewSpecialty => new(6, "Piercing Rail installed",
            "Your Needle can now pierce armor.",
            "Its shots also reach farther down the road."),
        TutorialStep.ChoosePlate => new(7, "Set a trap",
            "Select your stored Pulse Plate.",
            "You start with one free plate."),
        TutorialStep.PlacePlate => new(7, "Catch the first group",
            "Place the plate on the road in the gold ring.",
            "Enemies trigger it as they cross."),
        TutorialStep.StartWave when Session.CurrentWave == 1 => new(8, "Test the trap",
            "Start wave 2 and watch the plate.",
            "Look near the entrance at the top left."),
        TutorialStep.WatchPlate => new(8, "Watch the entrance",
            "Follow the first Crawler onto the plate.",
            "The wave will pause when the plate fires."),
        TutorialStep.PlateFired => new(8, "First pulse",
            "The pulse hurts nearby enemies and stuns them.",
            "This plate has one pulse left. Watch it fire again."),
        TutorialStep.Defend when Session.CurrentWave == 2 => new(8, "Watch the trap",
            "The plate disappears after its second pulse.",
            "Your towers will handle the rest."),
        TutorialStep.WaveClear => new(8, "Second wave clear",
            "Both pulses fired. The plate is spent.",
            "Next, let your tower choose when to use Rapid Cycle."),
        TutorialStep.SelectNeedle => new(9, "Let the Needle decide",
            "Select the Needle in the gold ring.",
            "One tower at a time can be armed for Auto."),
        TutorialStep.AutoProtocol => new(10, "Arm Rapid Cycle",
            "Click AUTO OFF or press A.",
            "Auto shares a cooldown with manual Protocols."),
        TutorialStep.StartWave => new(11, "Auto is armed",
            "Start wave 3 and watch the Needle.",
            "Once ready, it waits for four Crawlers in range."),
        TutorialStep.WaitForAuto => new(11, "Watch the group",
            "Leave Rapid Cycle to the Needle.",
            "Watch for the glow around the turret."),
        TutorialStep.AutoFired => new(12, "Auto triggered",
            "The Needle sensed the crowd and used Rapid Cycle.",
            "Each tower has its own trigger for Auto."),
        TutorialStep.Defend => new(12, "Hold the bend",
            "Watch Rapid Cycle clear the group.",
            "The tower stays armed after the boost ends."),
        TutorialStep.Complete => new(12, "Basic defense complete",
            $"{Session.Economy.TotalKills} Crawlers stopped   ·   {Session.Economy.Lives} lives left",
            "Try Advanced Defense to learn how to stop Brutes."),
        _ => throw new InvalidOperationException()
    };

    private Lesson ArmorLesson => Step switch
    {
        TutorialStep.StartWave when Session.CurrentWave == 0 => new(1, "Meet a Brute",
            "Start wave 1 to test your two Needles.",
            "The left Needle is basic. The right has Piercing Rail."),
        TutorialStep.Approach when Session.CurrentWave == 1 => new(1, "Watch the Brute",
            "Follow it around the first corner.",
            "The wave will pause after the basic Needle hits."),
        TutorialStep.InspectBrute when Session.CurrentWave == 1 => new(2, "Inspect the enemy",
            "Click the Brute in the gold ring.",
            "Its defenses will stay visible in Intel."),
        TutorialStep.ReadArmor => new(2, "Armored enemies",
            "A Brute's armor resists damage.",
            "Small hits from a basic Needle are less effective."),
        TutorialStep.SelectRail when Session.Waves.IsActive => new(3, "Try a piercing shot",
            "Select the upgraded Needle on the right.",
            "Look for Pierce in its Intel."),
        TutorialStep.ReadPierce => new(3, "Pierce gets through",
            "Piercing Rail ignores this Brute's armor.",
            "The basic Needle still has to fight through it."),
        TutorialStep.Defend when Session.CurrentWave == 1 => new(3, "Watch the Rail",
            "Follow the bright shots from the right.",
            "Watch the Brute's health bar when they land."),
        TutorialStep.WaveClear => new(3, "First Brute stopped",
            "Piercing Rail helped your Needles stop the Brute.",
            "Next, help every tower hit an armored group."),
        TutorialStep.ChooseBreaker => new(4, "Bring in the Breaker",
            $"Select the Breaker Cannon ({Session.Content.Towers[BreakerId].PurchaseCost} credits).",
            "It has Pierce just like the upgraded Needle."),
        TutorialStep.PlaceBreaker => new(4, "Cover the turn",
            "Place the Breaker between the two Needles.",
            "It already prioritizes armored enemies."),
        TutorialStep.ReviewBreaker => new(4, "Pierce from the start",
            "The Breaker comes with Pierce. See it in Intel.",
            "Its regular shots pierce armor without upgrades."),
        TutorialStep.SelectRail => new(5, "Choose the Rail's targets",
            "Select the upgraded Needle on the right.",
            "You can change which enemy it attacks first."),
        TutorialStep.TargetRail => new(5, "Open targeting",
            "Click FIRST or press T.",
            "First means the enemy closest to the exit."),
        TutorialStep.ArmorBreakChoice => new(6, "Armor Break helps all towers",
            "Both Breaker specialties add it to regular shots.",
            "Try it next wave with the Breach Order Protocol?"),
        TutorialStep.StartWave => new(6, "Split the work",
            "Start wave 2 to send in Brutes and Runners.",
            "The basic Needle stays on First to catch Runners."),
        TutorialStep.Approach => new(6, "Watch the formation",
            "Follow the Brutes into the bend.",
            "The wave will pause when both are in reach."),
        TutorialStep.InspectBrute => new(7, "Check the armor",
            "Click the Brute in the gold ring.",
            "Look at Armor in Intel before using the Breaker."),
        TutorialStep.SelectBreaker => new(8, "The armor is still there",
            "Select the Breaker Cannon in the ring.",
            "Piercing shots leave the enemy's armor intact."),
        TutorialStep.BreachOrder => new(8, "Weaken both Brutes",
            "Activate Breach Order with the button or E.",
            "It temporarily breaks armor on nearby enemies."),
        TutorialStep.InspectBreak => new(9, "Inspect the Brute again",
            "Click the same Brute to see Armor Break.",
            "The timer shows how long the effect will last."),
        TutorialStep.CompareArmor => new(9, "The whole defense benefits",
            "Now even the basic Needle hits at full strength.",
            "When Armor Break wears off, the armor returns."),
        TutorialStep.Defend when _skipArmorBreak => new(10, "Watch the split",
            "The Breaker and the Rail prioritize Brutes.",
            "Watch the basic Needle cover the Runners."),
        TutorialStep.Defend => new(10, "Finish the defense",
            "Watch the towers fire together.",
            "The gold cloud marks enemies with Armor Break."),
        TutorialStep.Complete => new(10, "Advanced defense complete",
            $"{Session.Economy.TotalKills} enemies stopped   ·   {Session.Economy.Lives} lives left",
            _skipArmorBreak ? "The Breaker starts with Pierce and targets armor."
                : "Pierce helps one tower. Armor Break helps them all."),
        _ => throw new InvalidOperationException()
    };

    private Lesson TouchLesson => Step switch
    {
        TutorialStep.Doctrine => BasicLesson with { Number = 2 },
        TutorialStep.Specialization => BasicLesson with { Number = 3 },
        TutorialStep.ChooseFan or TutorialStep.PlaceFan => BasicLesson with { Number = 4 },
        TutorialStep.ChoosePlate or TutorialStep.PlacePlate => BasicLesson with { Number = 5 },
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
        TutorialStep.Defend => new(8, "Hold the line",
            "Watch the enemy count fall.",
            "Kills earn credits for more towers and upgrades."),
        TutorialStep.Complete => new(8, "Tutorial complete",
            $"{Session.Economy.TotalKills} Crawlers stopped   ·   {Session.Economy.Lives} lives left",
            $"Build on your own and defend all {Session.TotalWaves} campaign waves."),
        _ => BasicLesson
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
