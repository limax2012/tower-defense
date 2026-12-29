using MaximalBastion.Core;
using MaximalBastion.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.UI;

public sealed partial class UIManager
{
    internal DefenseTutorial? Tutorial { get; set; }
    internal static readonly Rectangle TutorialPanel = new(20, 464, 420, 196);
    internal static readonly Rectangle TutorialExit = new(278, 606, 142, 34);
    internal static readonly Rectangle TutorialPlay = new(40, 606, 222, 34);

    private Rectangle TutorialControl(TutorialStep step) => step switch
    {
        TutorialStep.ChooseNeedle => _towerCards.GetValueOrDefault(DefenseTutorial.NeedleId),
        TutorialStep.ChooseFan => _towerCards.GetValueOrDefault(DefenseTutorial.FanId),
        TutorialStep.ChoosePlate => _emergencyButton,
        TutorialStep.Doctrine or TutorialStep.Specialization => _specializationAButton,
        TutorialStep.StartWave => _startWaveButton,
        TutorialStep.Protocol => _overdriveButton,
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
        if (input.PausePressed || input.EscapePressed || input.LeftPressed && _pauseButton.Contains(point))
            return UiAction.Pause;
        if (input.LeftPressed && TutorialExit.Contains(point)) return UiAction.MainMenu;
        if (step == TutorialStep.Complete && input.LeftPressed && TutorialPlay.Contains(point))
            return UiAction.OpenGameSetup;

        // Only forward controls taught at this step. In particular, an upgrade click and
        // its hotkey in the same frame must not purchase both tiers.
        var upgrade = step is TutorialStep.Doctrine or TutorialStep.Specialization;
        var speed = step is TutorialStep.Approach or TutorialStep.Defend;
        var onControl = TutorialControl(step).Contains(point) || upgrade && _specializationBButton.Contains(point)
            || speed && _speedButton.Contains(point);
        var click = input.LeftPressed && onControl;
        var allowed = new InputSnapshot
        {
            MousePosition = onControl ? input.MousePosition : new Vector2(-1),
            IsMouseOverLogicalCanvas = onControl,
            LeftPressed = click,
            TowerHotkey = !click && (step, input.TowerHotkey) is
                (TutorialStep.ChooseNeedle, 1) or (TutorialStep.ChooseFan, 3) ? input.TowerHotkey : 0,
            UpgradePressed = !click && upgrade && input.UpgradePressed,
            AlternateUpgradePressed = !click && upgrade && !input.UpgradePressed && input.AlternateUpgradePressed,
            EmergencyPressed = !click && step == TutorialStep.ChoosePlate && input.EmergencyPressed,
            StartWavePressed = !click && step == TutorialStep.StartWave && input.StartWavePressed,
            OverdrivePressed = !click && step == TutorialStep.Protocol && input.OverdrivePressed,
            SpeedPressed = !click && speed && input.SpeedPressed
        };
        HandleGameplayInput(allowed, session);
        if (TutorialPanel.Contains(point) || _pauseButton.Contains(point)) UpdateBattlefieldPointer(input);

        if (tutorial.FieldTarget is { } target)
        {
            var hit = input.IsMouseOverLogicalCanvas && tutorial.PointsAtTarget(input.MousePosition);
            session.HandleWorldInput(new InputSnapshot
            {
                MousePosition = hit ? target : new Vector2(-1),
                IsMouseOverLogicalCanvas = hit,
                LeftPressed = hit && input.LeftPressed && tutorial.Step == step
            });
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
        if (!focus.IsEmpty)
        {
            focus.Inflate(3, 3);
            p.DrawRect(batch, focus, accent, 2);
            var tip = new Vector2(focus.Left - 6, focus.Center.Y);
            if (!_settings.ReducedEffects) tip.X -= 2 * MathF.Sin(_visualTimeSeconds * 4);
            p.Line(batch, tip - new Vector2(7, 7), tip, accent, 3);
            p.Line(batch, tip + new Vector2(-7, 7), tip, accent, 3);
        }
        if (tutorial.FieldTarget is { } target)
            DefenseTutorial.DrawMarker(batch, p, target, _settings.ReducedEffects, _visualTimeSeconds);

        DrawMenuPanel(batch, p, TutorialPanel, accent);
        DrawDisplayText(batch, $"TUTORIAL   {lesson.Number:00} / {DefenseTutorial.Total:00}",
            new Vector2(40, 481), accent, .69f);
        for (var i = 0; i < DefenseTutorial.Total; i++)
            p.FillRect(batch, new Rectangle(248 + i * 22, 487, 18, 5),
                i < lesson.Number ? accent : ColorPalette.CardOutline);
        DrawDisplayValue(batch, lesson.Title, new Vector2(40, 505), ColorPalette.Paper, 1.15f, 380);
        DrawFittedText(batch, lesson.Action, new Vector2(40, 543), accent, .86f, 380);
        DrawFittedText(batch, lesson.Detail, new Vector2(40, 569), ColorPalette.Paper, .78f, 380);
        if (complete)
            DrawButton(batch, p, TutorialPlay, "NEW DEFENSE", true, ColorPalette.Gold, primary: true);
        else
        {
            var hint = step switch
            {
                TutorialStep.PlaceNeedle or TutorialStep.PlaceFan or TutorialStep.PlacePlate => "Right-click to cancel",
                TutorialStep.SelectNeedle or TutorialStep.Protocol => "Wave paused",
                TutorialStep.Approach or TutorialStep.Defend => "Select 1x or 2x to change speed",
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
}
