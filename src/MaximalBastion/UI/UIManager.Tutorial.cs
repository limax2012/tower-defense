using MaximalBastion.Core;
using MaximalBastion.Rendering;
using MaximalBastion.Towers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.UI;

public sealed partial class UIManager
{
    internal DefenseTutorial? Tutorial
    {
        get;
        set
        {
            CloseTargetPicker();
            _selectedEnemyIntel = null;
            field = value;
        }
    }
    internal static readonly Rectangle BasicLessonButton = new(405, 336, 470, 94);
    internal static readonly Rectangle AdvancedLessonButton = new(405, 448, 470, 94);
    internal static readonly Rectangle LessonsBack = new(525, 607, 230, 42);
    internal static readonly Rectangle TutorialPanel = new(20, 464, 420, 196);
    internal static readonly Rectangle TutorialExit = new(298, 606, 122, 34);
    internal static readonly Rectangle TutorialPlay = new(40, 606, 132, 34);
    internal static readonly Rectangle TutorialNext = new(180, 606, 110, 34);

    private static bool IsLessonStat(TutorialStep? step, TowerInstance tower, string label) => step switch
    {
        TutorialStep.ReviewDoctrine => tower.DoctrineId == "needle_cycler"
            ? label == "RATE" : label is "DAMAGE" or "RANGE",
        TutorialStep.ReviewSpecialty => tower.SpecializationId == "rapid_array"
            ? label == "RICOCHET" : label is "PIERCE" or "RANGE",
        TutorialStep.ReadPierce or TutorialStep.ReviewBreaker => label == "PIERCE",
        _ => false
    };

    private static void DrawIntelHighlight(SpriteBatch batch, PrimitiveRenderer p, Rectangle bounds)
    {
        p.FillRect(batch, bounds, ColorPalette.Gold * .12f);
        p.DrawRect(batch, bounds, ColorPalette.Gold);
        p.FillRect(batch, new Rectangle(bounds.X, bounds.Y, 3, bounds.Height), ColorPalette.Gold);
    }

    internal UiAction HandleTutorialMenu(InputSnapshot input)
    {
        _hudPointer = input.IsMouseOverLogicalCanvas ? input.MousePosition : new Vector2(-1);
        _hudPressed = input.LeftPressed;
        var point = _hudPointer.ToPoint();
        if (input.EscapePressed || input.RightPressed || input.LeftPressed && LessonsBack.Contains(point))
            return UiAction.MainMenu;
        if (!input.LeftPressed) return UiAction.None;
        if (BasicLessonButton.Contains(point)) return UiAction.BasicDefense;
        if (AdvancedLessonButton.Contains(point)) return UiAction.AdvancedDefense;
        return UiAction.None;
    }

    private void DrawTutorialMenu(SpriteBatch batch, PrimitiveRenderer p)
    {
        DrawFittedCenteredText(batch, "CHOOSE A TUTORIAL", new Vector2(640, 306), ColorPalette.Muted, .75f, 370);
        DrawLesson(BasicLessonButton, "01   Basic Defense", "3 waves   ·   Towers, traps and Auto",
            DefenseTutorial.NeedleId, ColorPalette.Cyan);
        DrawLesson(AdvancedLessonButton, "02   Advanced Defense", "2 waves   ·   Armor, Pierce and targeting",
            DefenseTutorial.BreakerId, ColorPalette.Gold);
        DrawFittedCenteredText(batch, "Play either lesson freely. Your saves stay untouched.",
            new Vector2(640, 571), ColorPalette.Muted, .72f, 462);
        DrawButton(batch, p, LessonsBack, "BACK", true, ColorPalette.Violet);

        void DrawLesson(Rectangle bounds, string title, string summary, string tower, Color accent)
        {
            var hover = bounds.Contains(_hudPointer.ToPoint());
            p.FillRect(batch, bounds, ColorPalette.Surface(accent, hover ? HoverSurfaceTint : SecondarySurfaceTint));
            p.DrawRect(batch, bounds, hover ? accent : ColorPalette.CardOutline);
            if (hover) p.Brackets(batch, bounds, accent, 9);
            NightGridArt.Tower(batch, p, new Vector2(bounds.X + 46, bounds.Center.Y), 28, tower, level: 3, angle: -.85f);
            DrawDisplayValue(batch, title, new Vector2(bounds.X + 95, bounds.Y + 19), accent, .96f, 342);
            DrawFittedText(batch, summary, new Vector2(bounds.X + 95, bounds.Y + 55), ColorPalette.Paper, .74f, 342);
            var arrow = new Vector2(bounds.Right - 15, bounds.Center.Y);
            p.Line(batch, arrow - new Vector2(6, 6), arrow, accent, 2);
            p.Line(batch, arrow + new Vector2(-6, 6), arrow, accent, 2);
        }
    }

    private Rectangle TutorialControl(TutorialStep step) => step switch
    {
        TutorialStep.ChooseNeedle => _towerCards.GetValueOrDefault(DefenseTutorial.NeedleId),
        TutorialStep.ChooseFan => _towerCards.GetValueOrDefault(DefenseTutorial.FanId),
        TutorialStep.ChooseBreaker => _towerCards.GetValueOrDefault(DefenseTutorial.BreakerId),
        TutorialStep.ChoosePlate => _emergencyButton,
        TutorialStep.Doctrine or TutorialStep.Specialization => _specializationAButton,
        TutorialStep.StartWave => _startWaveButton,
        TutorialStep.Protocol => _overdriveButton,
        TutorialStep.AutoProtocol => _autoProtocolButton,
        TutorialStep.TargetRail => _targetPickerOpen ? _targetModeButtons.GetValueOrDefault(TargetMode.Armored) : _targetButton,
        _ => Rectangle.Empty
    };

    internal UiAction HandleTutorialInput(InputSnapshot input, DefenseTutorial tutorial)
    {
        var session = tutorial.Session;
        var step = tutorial.Step;
        var point = input.IsMouseOverLogicalCanvas ? input.MousePosition.ToPoint() : new Point(-1, -1);
        var placing = session.PlacementTowerId is not null || session.TacticalPlacement != TacticalPlacementKind.None;
        if (placing && (input.RightPressed || input.EscapePressed))
        {
            session.CancelPlacement();
            return UiAction.None;
        }
        if (_targetPickerOpen && (input.RightPressed || input.EscapePressed))
        {
            CloseTargetPicker();
            return UiAction.None;
        }
        if (input.PausePressed || input.EscapePressed || input.LeftPressed && _pauseButton.Contains(point))
            return UiAction.Pause;
        if (input.LeftPressed && TutorialExit.Contains(point)) return UiAction.MainMenu;
        if (step == TutorialStep.Complete && input.LeftPressed && TutorialPlay.Contains(point))
            return UiAction.OpenGameSetup;
        if (step == TutorialStep.Complete && !tutorial.Advanced && input.LeftPressed && TutorialNext.Contains(point))
            return UiAction.AdvancedDefense;
        if (tutorial.AwaitingContinue && (input.StartWavePressed || input.LeftPressed && TutorialPlay.Contains(point)))
        {
            tutorial.Resume();
            return UiAction.None;
        }

        // Only forward controls taught at this step. In particular, an upgrade click and
        // its hotkey in the same frame must not purchase both tiers.
        var upgrade = step is TutorialStep.Doctrine or TutorialStep.Specialization;
        var speed = tutorial.Watching;
        var onControl = TutorialControl(step).Contains(point) || upgrade && _specializationBButton.Contains(point)
            || speed && _speedButton.Contains(point);
        var click = input.LeftPressed && onControl;
        var chooseArmored = step == TutorialStep.TargetRail && _targetPickerOpen &&
            input.TowerHotkey > 0 && input.TowerHotkey <= session.AvailableTargetModes.Count &&
            session.AvailableTargetModes[input.TowerHotkey - 1] == TargetMode.Armored;
        var allowed = new InputSnapshot
        {
            MousePosition = onControl ? input.MousePosition : new Vector2(-1),
            IsMouseOverLogicalCanvas = onControl,
            LeftPressed = click,
            TowerHotkey = !click && (chooseArmored || (step, input.TowerHotkey) is
                (TutorialStep.ChooseNeedle, 1) or (TutorialStep.ChooseFan, 3) or (TutorialStep.ChooseBreaker, 6))
                ? input.TowerHotkey : 0,
            TargetPressed = !click && step == TutorialStep.TargetRail && input.TargetPressed,
            UpgradePressed = !click && upgrade && input.UpgradePressed,
            AlternateUpgradePressed = !click && upgrade && !input.UpgradePressed && input.AlternateUpgradePressed,
            EmergencyPressed = !click && step == TutorialStep.ChoosePlate && input.EmergencyPressed,
            StartWavePressed = !click && step == TutorialStep.StartWave && input.StartWavePressed,
            OverdrivePressed = !click && step == TutorialStep.Protocol && input.OverdrivePressed,
            AutoProtocolPressed = !click && step == TutorialStep.AutoProtocol && input.AutoProtocolPressed,
            SpeedPressed = !click && speed && input.SpeedPressed
        };
        HandleGameplayInput(allowed, session);
        if (TutorialPanel.Contains(point) || _pauseButton.Contains(point)) UpdateBattlefieldPointer(input);

        if (tutorial.Step == step && tutorial.FieldTarget is { } target)
        {
            var hit = input.IsMouseOverLogicalCanvas && tutorial.PointsAtTarget(input.MousePosition);
            var fieldInput = new InputSnapshot
            {
                MousePosition = hit ? target : new Vector2(-1),
                IsMouseOverLogicalCanvas = hit,
                LeftPressed = hit && input.LeftPressed
            };
            session.HandleWorldInput(fieldInput);
            if (fieldInput.LeftPressed && step == TutorialStep.InspectBrute)
            {
                SelectEnemyIntel(session, target);
                if (SelectedEnemyIntelTarget(session)?.Position == target) tutorial.InspectArmor();
            }
        }
        return UiAction.None;
    }

    private void DrawTutorial(SpriteBatch batch, PrimitiveRenderer p, DefenseTutorial tutorial)
    {
        var step = tutorial.Step;
        var lesson = tutorial.Current;
        var complete = step == TutorialStep.Complete;
        var accent = complete ? ColorPalette.Green : ColorPalette.Gold;
        var control = TutorialControl(step);
        var choices = step is TutorialStep.Doctrine or TutorialStep.Specialization;
        var focus = choices ? Rectangle.Union(control, _specializationBButton) : control;
        DimControls(new Rectangle(968, 94, 304, 354));
        if (!_targetButton.IsEmpty)
        {
            var buttonsTop = _targetButton.Top - 2;
            DimControls(new Rectangle(968, buttonsTop, 304, 718 - buttonsTop));
        }
        if (step == TutorialStep.TargetRail && _targetPickerOpen)
        {
            DimControls(_targetPickerBounds);
            lesson = lesson with
            {
                Title = "Prioritize Brutes",
                Action = "Choose ARMORED for the Piercing Rail.",
                Detail = "It will aim at armored targets before Runners."
            };
        }
        if (!focus.IsEmpty)
        {
            focus.Inflate(3, 3);
            p.DrawRect(batch, focus, accent, 2);
            var tip = new Vector2(focus.Left - 6, focus.Center.Y);
            if (_targetPickerOpen) tip = new Vector2(focus.Right + 6, focus.Center.Y);
            if (!_settings.ReducedEffects) tip.X -= 2 * MathF.Sin(_visualTimeSeconds * 4);
            var offset = _targetPickerOpen ? 7 : -7;
            p.Line(batch, tip + new Vector2(offset, -7), tip, accent, 3);
            p.Line(batch, tip + new Vector2(offset, 7), tip, accent, 3);
        }
        if (tutorial.FieldTarget is { } target)
            DefenseTutorial.DrawMarker(batch, p, target, _settings.ReducedEffects, _visualTimeSeconds);
        if (tutorial.Advanced && tutorial.Session.CurrentWave == 2 && step == TutorialStep.Defend)
            DrawTutorialTargets(batch, p, tutorial.Session);

        DrawMenuPanel(batch, p, TutorialPanel, accent);
        var label = tutorial.Advanced ? "ADVANCED" : "BASIC";
        DrawDisplayText(batch, $"{label}   {lesson.Number:00} / {tutorial.Total:00}", new Vector2(40, 481), accent, .69f);
        var stride = 180 / tutorial.Total;
        for (var i = 0; i < tutorial.Total; i++)
            p.FillRect(batch, new Rectangle(424 - (tutorial.Total - i) * stride, 487, stride - 4, 5),
                i < lesson.Number ? accent : ColorPalette.CardOutline);
        DrawDisplayValue(batch, lesson.Title, new Vector2(40, 505), ColorPalette.Paper, 1.15f, 380);
        DrawFittedText(batch, lesson.Action, new Vector2(40, 543), accent, .86f, 380);
        DrawFittedText(batch, lesson.Detail, new Vector2(40, 569), ColorPalette.Paper, .78f, 380);
        if (complete)
        {
            DrawButton(batch, p, TutorialPlay, "NEW DEFENSE", true, ColorPalette.Gold, primary: true);
            if (!tutorial.Advanced)
                DrawButton(batch, p, TutorialNext, "ADVANCED", true, ColorPalette.Cyan);
        }
        else if (tutorial.AwaitingContinue)
        {
            var resume = step is TutorialStep.ReviewDoctrine or TutorialStep.ReadPierce or TutorialStep.PlateFired
                or TutorialStep.AutoFired;
            DrawButton(batch, p, TutorialPlay, resume ? "RESUME" : "CONTINUE", true, ColorPalette.Gold, hotkey: "SPC");
            DrawFittedText(batch, tutorial.Session.Waves.IsActive ? "Wave paused" : "Take your time",
                new Vector2(186, 615), ColorPalette.Muted, .66f, 106);
        }
        else
        {
            var hint = step switch
            {
                TutorialStep.PlaceNeedle or TutorialStep.PlaceFan or TutorialStep.PlacePlate or TutorialStep.PlaceBreaker =>
                    "Right-click to cancel",
                _ when tutorial.HoldingWave && tutorial.Session.Waves.IsActive => "Wave paused",
                _ when tutorial.Watching => "Select 1x or 2x to change speed",
                TutorialStep.Doctrine or TutorialStep.Specialization => "Hover to compare upgrades",
                _ => "Practice only   ·   No saves"
            };
            DrawFittedText(batch, hint, new Vector2(40, 615), ColorPalette.Muted, .66f, 224);
        }
        DrawButton(batch, p, TutorialExit, complete ? "MAIN MENU" : "EXIT TUTORIAL", true, ColorPalette.Violet);

        void DimControls(Rectangle area)
        {
            var shade = ColorPalette.Canvas * .56f;
            if (!area.Intersects(focus))
            {
                p.FillRect(batch, area, shade);
                return;
            }
            p.FillRect(batch, new Rectangle(area.X, area.Y, area.Width, focus.Top - area.Top), shade);
            p.FillRect(batch, new Rectangle(area.X, focus.Bottom, area.Width, area.Bottom - focus.Bottom), shade);
            p.FillRect(batch, new Rectangle(area.X, focus.Y, focus.Left - area.Left, focus.Height), shade);
            p.FillRect(batch, new Rectangle(focus.Right, focus.Y, area.Right - focus.Right, focus.Height), shade);
        }
    }

    private void DrawTutorialTargets(SpriteBatch batch, PrimitiveRenderer p, GameSession session)
    {
        foreach (var tower in session.Towers)
        {
            var target = session.TargetSelector.Select(tower.Position, session.GetEffectiveRange(tower),
                tower.TargetMode, session.Enemies);
            var accent = tower.TargetMode == TargetMode.First ? ColorPalette.Cyan : ColorPalette.Gold;
            // Fan the labels out from the Breaker, keeping each pointer over its own tower.
            var offset = 12 * Math.Sign(tower.Position.X - session.Towers[2].Position.X);
            var bounds = new Rectangle((int)tower.Position.X + offset - 29, (int)tower.Position.Y - 74, 58, 39);
            p.FillRect(batch, bounds, ColorPalette.Navy);
            p.DrawRect(batch, bounds, accent);
            var tip = new Vector2(tower.Position.X, bounds.Bottom + 4);
            p.Line(batch, tip, tip + new Vector2(-5, -5), accent, 2);
            p.Line(batch, tip, tip + new Vector2(5, -5), accent, 2);
            DrawFittedCenteredText(batch, TargetButtonLabel(tower),
                new Vector2(bounds.Center.X, bounds.Top + 10), accent, .62f, bounds.Width - 6);
            DrawFittedCenteredText(batch, target?.Definition.DisplayName ?? "Idle",
                new Vector2(bounds.Center.X, bounds.Top + 27), target is null ? ColorPalette.Muted : ColorPalette.Paper,
                .74f, bounds.Width - 6);
        }
    }
}
