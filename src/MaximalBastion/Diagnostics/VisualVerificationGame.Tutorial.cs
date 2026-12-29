using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Persistence;
using MaximalBastion.Rendering;
using MaximalBastion.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.Diagnostics;

public sealed partial class VisualVerificationGame
{
    private void VerifyTutorial(GameContent content, SpriteFont font, SpriteFont display,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var ui = new UIManager(font, display);
        ConfigureUi(ui, content);
        ui.ConfigureSettings(new UserSettings { AutoStartWaves = true });
        ui.SetSaveState(true);
        var home = ui.MainMenuActionBounds(UiAction.Tutorial).Center;
        ui.HandleMainMenu(Pointer(home.X, home.Y));
        scenes.Add(Capture("tutorial-home.png", ui, GameState.MainMenu, null));
        Require(ui.HandleMainMenu(Pointer(home.X, home.Y, true)) == UiAction.Tutorial,
            "Tutorial is available alongside an existing save.", assertions);
        var tutorial = new DefenseTutorial(content);
        ui.Tutorial = tutorial;
        var session = tutorial.Session;
        var deck = UIManager.TutorialPanel;
        Require(session.Map.Path.DistanceToPath(deck.Center.ToVector2()) >
                    (deck.Size.ToVector2().Length() + session.Map.Definition.PathWidth) / 2 &&
                deck.Contains(UIManager.TutorialExit) && deck.Contains(UIManager.TutorialPlay) &&
                !UIManager.TutorialExit.Intersects(UIManager.TutorialPlay),
            "Lesson actions fit the instruction panel away from the lane.", assertions);

        Show(TutorialStep.ChooseNeedle);
        Require(Click(UIManager.TutorialExit.Center) == UiAction.MainMenu,
            "Practice can be left before spending credits.", assertions);
        Require(Click(new Point(760, 28)) == UiAction.Pause, "Practice can be paused.", assertions);
        ui.PreparePauseScreen();
        scenes.Add(Capture("tutorial-paused.png", ui, GameState.Paused, session));
        UiAction PauseClick(Rectangle button) => ui.HandlePausedInput(Pointer(button.Center.X, button.Center.Y, true), session);
        Require(PauseClick(UIManager.PauseSaveBounds) == UiAction.None &&
                PauseClick(UIManager.PauseLoadBounds) == UiAction.None &&
                PauseClick(UIManager.PauseRestartBounds) == UiAction.None &&
                PauseClick(UIManager.PauseRestartBounds) == UiAction.Tutorial &&
                PauseClick(UIManager.PauseResumeBounds) == UiAction.Resume,
            "Practice pause offers a fresh lesson and cannot save or load.", assertions);

        Click(new Point(1042, 247));
        Show(TutorialStep.PlaceNeedle);
        Click(new Point(195, 175));
        Show(TutorialStep.Doctrine);
        Click(new Point(1160, 664));
        Show(TutorialStep.Specialization);
        Click(new Point(1160, 700));
        Show(TutorialStep.ChooseFan);
        Click(new Point(1042, 290));
        Show(TutorialStep.PlaceFan);
        Click(new Point(45, 195));
        Show(TutorialStep.ChoosePlate);
        Click(new Point(1100, 112));
        Show(TutorialStep.PlacePlate);
        Click(new Point(65, 104));
        Show(TutorialStep.StartWave);
        Click(new Point(530, 28));
        for (var i = 0; i < 120; i++) tutorial.Update(1d / 60);
        Show(TutorialStep.SelectNeedle);
        Click(new Point(195, 175));
        Show(TutorialStep.Protocol);
        Click(new Point(1080, 180));
        for (var i = 0; i < 120; i++) tutorial.Update(1d / 60);
        Show(TutorialStep.Defend);
        for (var i = 0; i < 90; i++) tutorial.Update(.25);
        Show(TutorialStep.Complete);
        Require(session.CurrentWave == 1 && session.Economy.TotalKills == 8 &&
                Click(UIManager.TutorialPlay.Center) == UiAction.OpenGameSetup &&
                Click(UIManager.TutorialExit.Center) == UiAction.MainMenu,
            "A clear offers setup and home without starting another wave.", assertions);

        UiAction Click(Point point) => ui.HandleTutorialInput(Pointer(point.X, point.Y, true), tutorial);
        void Show(TutorialStep expected)
        {
            Require(tutorial.Step == expected, $"Mouse walkthrough reaches {expected} (actual {tutorial.Step}).", assertions);
            ui.HandleTutorialInput(Pointer(500, 360), tutorial);
            scenes.Add(Capture($"tutorial-{expected}.png", ui, GameState.Playing, session));
            if (tutorial.FieldTarget is not { } position) return;
            var pixels = RenderPixels(ui, GameState.Playing, session);
            var marker = new Rectangle((int)position.X - 30, (int)position.Y - 30, 60, 60);
            Require(!deck.Intersects(marker) && CountColorPixels(pixels, marker, ColorPalette.Gold) > 100,
                $"The {expected} field marker is visible away from the instructions.", assertions);
        }
    }
}
