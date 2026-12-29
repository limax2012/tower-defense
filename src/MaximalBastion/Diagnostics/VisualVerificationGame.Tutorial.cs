using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Effects;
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
        UiAction MenuClick(Rectangle button) => ui.HandleTutorialMenu(Pointer(button.Center.X, button.Center.Y, true));
        Require(MenuClick(UIManager.LessonsBack) == UiAction.MainMenu &&
                MenuClick(UIManager.AdvancedLessonButton) == UiAction.AdvancedDefense &&
                MenuClick(UIManager.BasicLessonButton) == UiAction.BasicDefense,
            "Both practice sessions can be started independently.", assertions);
        scenes.Add(Capture("tutorial-lessons.png", ui, GameState.Tutorials, null));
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
                PauseClick(UIManager.PauseRestartBounds) == UiAction.BasicDefense &&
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
        Show(TutorialStep.AutoProtocol);
        Click(ui.AutoProtocolButtonBounds.Center);
        Require(session.AutoOverdriveTowerId == session.Towers[0].Id,
            "Arming the Needle uses the live Protocol control.", assertions);
        for (var i = 0; i < 120; i++) tutorial.Update(1d / 60);
        Show(TutorialStep.Defend);
        for (var i = 0; i < 90; i++) tutorial.Update(.25);
        Show(TutorialStep.Complete);
        Require(session.CurrentWave == 1 && session.Economy.TotalKills == 8 &&
                Click(UIManager.TutorialPlay.Center) == UiAction.OpenGameSetup &&
                Click(UIManager.TutorialNext.Center) == UiAction.AdvancedDefense &&
                Click(UIManager.TutorialExit.Center) == UiAction.MainMenu,
            "A clear offers setup, the next lesson and home without starting another wave.", assertions);

        tutorial = new DefenseTutorial(content, TutorialKind.Advanced);
        ui.Tutorial = tutorial;
        session = tutorial.Session;
        Show(TutorialStep.ChooseBreaker);
        ui.PreparePauseScreen();
        Require(PauseClick(UIManager.PauseRestartBounds) == UiAction.None &&
                PauseClick(UIManager.PauseRestartBounds) == UiAction.AdvancedDefense,
            "Restart stays in Advanced Defense.", assertions);
        Click(new Point(1190, 332));
        Show(TutorialStep.PlaceBreaker);
        ClickTarget();
        Show(TutorialStep.SelectRail);
        ClickTarget();
        Show(TutorialStep.TargetRail);
        Click(ui.TargetButtonBounds.Center);
        Require(ui.IsTargetPickerOpen, "The Rail opens its targeting options.", assertions);
        scenes.Add(Capture("advanced-choose-armored.png", ui, GameState.Playing, session));
        Click(ui.TargetModeButtonBounds[TargetMode.Armored].Center);
        Show(TutorialStep.StartWave);
        Click(new Point(530, 28));
        Show(TutorialStep.Approach);
        for (var i = 0; i < 360; i++) tutorial.Update(1d / 60);
        Show(TutorialStep.InspectBrute);
        ClickTarget();
        Show(TutorialStep.SelectBreaker);
        var brute = ui.SelectedEnemyIntelTarget(session);
        Require(brute?.EffectiveArmor == 4, "The Brute's four armor is visible before Breach Order.", assertions);
        ClickTarget();
        Show(TutorialStep.BreachOrder);
        Click(new Point(1080, 180));
        Show(TutorialStep.InspectBreak);
        ClickTarget();
        Show(TutorialStep.CompareArmor);
        Require(ui.SelectedEnemyIntelTarget(session) == brute && brute!.EffectiveArmor == 0,
            "The same Brute's Intel shows the active debuff and its effect on armor.", assertions);
        Click(UIManager.TutorialPlay.Center);
        Show(TutorialStep.Defend);
        for (var i = 0; i < 60; i++) tutorial.Update(.25);
        Show(TutorialStep.Complete);
        Require(session.Economy.TotalKills == 4 && session.Economy.EscapedEnemies == 0 &&
            Click(UIManager.TutorialPlay.Center) == UiAction.OpenGameSetup &&
            Click(UIManager.TutorialExit.Center) == UiAction.MainMenu, "Advanced practice ends safely.", assertions);
        VerifyCampaignHints(content, font, display, assertions, scenes);

        void ClickTarget() => Click(tutorial.FieldTarget!.Value.ToPoint());
        UiAction Click(Point point) => ui.HandleTutorialInput(Pointer(point.X, point.Y, true), tutorial);
        void Show(TutorialStep expected)
        {
            Require(tutorial.Step == expected, $"Mouse walkthrough reaches {expected} (actual {tutorial.Step}).", assertions);
            ui.HandleTutorialInput(Pointer(500, 360), tutorial);
            var prefix = tutorial.Advanced ? "advanced" : "tutorial";
            scenes.Add(Capture($"{prefix}-{expected}.png", ui, GameState.Playing, session));
            if (tutorial.FieldTarget is not { } position) return;
            var pixels = RenderPixels(ui, GameState.Playing, session);
            var marker = new Rectangle((int)position.X - 30, (int)position.Y - 30, 60, 60);
            Require(!deck.Intersects(marker) && CountColorPixels(pixels, marker, ColorPalette.Gold) > 100,
                $"The {expected} field marker is visible away from the instructions.", assertions);
        }
    }

    private void VerifyCampaignHints(GameContent content, SpriteFont font, SpriteFont display,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var ui = new UIManager(font, display);
        ConfigureUi(ui, content);
        var settings = new UserSettings();
        ui.ConfigureSettings(settings);
        var session = new GameSession(content, "foundry_loop", "easy", "standard");
        UiAction Click(Rectangle button) =>
            ui.HandleGameplayInput(Pointer(button.Center.X, button.Center.Y, true), session);
        foreach (var wave in new[] { 3, 6, 10, 14, 20, 21 })
        {
            session.Waves.RestoreSaveData(new WaveSaveData { CurrentWaveNumber = wave - 1 });
            ui.HandleGameplayInput(Pointer(500, 360), session);
            scenes.Add(Capture($"hint-wave-{wave}.png", ui, GameState.Playing, session));
        }
        var prism = new GameSession(content, "prism_circuit", "easy", "standard");
        scenes.Add(Capture("hint-surge-nodes.png", ui, GameState.Playing, prism));
        prism.Waves.RestoreSaveData(new WaveSaveData { CurrentWaveNumber = 13 });
        scenes.Add(Capture("hint-mixed-ranks.png", ui, GameState.Playing, prism));
        session.Waves.RestoreSaveData(new WaveSaveData { CurrentWaveNumber = 4 });
        session.TryPlaceTower(DefenseTutorial.NeedleId, new Vector2(195, 175));
        var beforeHint = SessionChecksum.Compute(session, 0);
        scenes.Add(Capture("hint-tower-selected.png", ui, GameState.Playing, session));
        Click(UIManager.CampaignHintButton);
        scenes.Add(Capture("hint-read-armor.png", ui, GameState.Playing, session));
        Require(Click(UIManager.CampaignHintDismissButton) == UiAction.DismissCampaignHint &&
                settings.DismissedCampaignHints == CampaignHintId.Armor &&
                session.SelectedTower is { RequiresDoctrine: true } &&
                beforeHint == SessionChecksum.Compute(session, 0),
            "Reading and dismissing an armor tip preserves the selected tower and simulation.", assertions);
        scenes.Add(Capture("hint-dismissed.png", ui, GameState.Playing, session));
        Click(UIManager.CampaignHintButton);
        scenes.Add(Capture("hint-selling.png", ui, GameState.Playing, session));
        session.HandleWorldInput(Pointer(500, 360, true));
        session.TryDeployEmergencyDefense(new Vector2(65, 104));
        scenes.Add(Capture("hint-forge.png", ui, GameState.Playing, session));
        Require(Click(UIManager.CampaignHintDismissButton) == UiAction.DismissCampaignHint &&
            settings.DismissedCampaignHints.HasFlag(CampaignHintId.Plates), "A spent Plate introduces the Forge.", assertions);
        session.SpawnEnemy("t1_crawler", 1, 1);
        session.Enemies.Single().ApplyStatus(new StatusApplication { Type = StatusType.Slow, Magnitude = .25f, Duration = 1 });
        scenes.Add(Capture("hint-effects.png", ui, GameState.Playing, session));
        var category = UIManager.SettingsCategoryBounds(2).Center;
        ui.HandleSettingsInput(Pointer(category.X, category.Y, true));
        scenes.Add(Capture("hint-settings.png", ui, GameState.Settings, null));
        var reset = UIManager.ResetCampaignHintsButton.Center;
        Require(ui.HandleSettingsInput(Pointer(reset.X, reset.Y, true)) == UiAction.ApplySettings &&
            settings.DismissedCampaignHints == CampaignHintId.None, "Gameplay settings can reset dismissed hints.", assertions);
    }
}
