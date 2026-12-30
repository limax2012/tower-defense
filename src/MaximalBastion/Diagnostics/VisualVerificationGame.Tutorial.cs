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
    private static readonly Rectangle FirstEffectTimer = new(975, 617, 143, 24);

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
        var sceneNumber = 0;
        var deck = UIManager.TutorialPanel;
        var armor = new Rectangle(975, 552, 54, 21);
        var pierce = new Rectangle(980, 595, 84, 24);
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
        ClickTarget();
        Show(TutorialStep.ChooseFan);
        Click(new Point(1042, 290));
        Show(TutorialStep.PlaceFan);
        ClickTarget();
        StartWave(TutorialStep.Approach);
        PlayUntil(TutorialStep.SelectNeedle);
        ClickTarget();
        Show(TutorialStep.Doctrine);
        Click(new Point(1160, 664));
        Show(TutorialStep.ReviewDoctrine);
        if (session.Towers[0].DoctrineId == "needle_cycler")
            CheckIntel(("Rate", new Rectangle(1074, 547, 84, 24)));
        else
            CheckIntel(("Damage", new Rectangle(980, 547, 84, 24)), ("Range", new Rectangle(1168, 547, 84, 24)));
        ContinueTo(TutorialStep.WatchUpgrade);
        PlayUntil(TutorialStep.Protocol);
        Click(ui.ProtocolButtonBounds.Center);
        Show(TutorialStep.Defend);
        PlayUntil(TutorialStep.WaveClear);
        ContinueTo(TutorialStep.Specialization);
        Click(new Point(1160, 700));
        Show(TutorialStep.ReviewSpecialty);
        CheckIntel(session.Towers[0].SpecializationId == "rapid_array"
            ? ("Ricochet", new Rectangle(1074, 571, 84, 24)) : ("Pierce", pierce));
        ContinueTo(TutorialStep.ChoosePlate);
        Click(new Point(1100, 112));
        Show(TutorialStep.PlacePlate);
        ClickTarget();
        var pulses = 0;
        session.EmergencyDefenseTriggered += (_, _) => pulses++;
        StartWave(TutorialStep.WatchPlate);
        PlayUntil(TutorialStep.PlateFired);
        Require(pulses == 1, "The lesson stops at the first Pulse Plate discharge.", assertions);
        ContinueTo(TutorialStep.Defend);
        PlayUntil(TutorialStep.WaveClear);
        ContinueTo(TutorialStep.SelectNeedle);
        ClickTarget();
        Show(TutorialStep.AutoProtocol);
        Click(ui.AutoProtocolButtonBounds.Center);
        Require(session.AutoOverdriveTowerId == session.Towers[0].Id,
            "Arming the Needle uses the live Protocol control.", assertions);
        var automatic = false;
        session.ProtocolActivated += (tower, origin) =>
            automatic |= tower == session.Towers[0] && origin == ProtocolActivationOrigin.ArmedAutomatic;
        StartWave(TutorialStep.WaitForAuto);
        PlayUntil(TutorialStep.AutoFired);
        Require(automatic && session.Towers[0].IsOverdriven,
            "The armed Needle triggers Rapid Cycle automatically during the wave.", assertions);
        ContinueTo(TutorialStep.Defend);
        PlayUntil(TutorialStep.Complete);
        Require(session.CurrentWave == 3 && session.Economy.TotalKills == 22 && session.Economy.EscapedEnemies == 0 &&
                Click(UIManager.TutorialPlay.Center) == UiAction.OpenGameSetup &&
                Click(UIManager.TutorialNext.Center) == UiAction.AdvancedDefense &&
                Click(UIManager.TutorialExit.Center) == UiAction.MainMenu,
            "A clear offers setup, the next lesson and home without starting another wave.", assertions);

        tutorial = new DefenseTutorial(content, TutorialKind.Advanced);
        ui.Tutorial = tutorial;
        session = tutorial.Session;
        sceneNumber = 0;
        ui.PreparePauseScreen();
        Require(PauseClick(UIManager.PauseRestartBounds) == UiAction.None &&
                PauseClick(UIManager.PauseRestartBounds) == UiAction.AdvancedDefense,
            "Restart stays in Advanced Defense.", assertions);
        StartWave(TutorialStep.Approach);
        PlayUntil(TutorialStep.InspectBrute);
        ClickTarget();
        Show(TutorialStep.ReadArmor);
        CheckIntel(("Armor", armor));
        Require(ui.SelectedEnemyIntelTarget(session)?.EffectiveArmor == 4,
            "The first Brute's Intel shows its armor after the basic Needle hits.", assertions);
        ContinueTo(TutorialStep.SelectRail);
        ClickTarget();
        Show(TutorialStep.ReadPierce);
        CheckIntel(("Pierce", pierce));
        Require(session.SelectedTower == session.Towers[1],
            "The upgraded Needle is selected to inspect its Pierce.", assertions);
        ContinueTo(TutorialStep.Defend);
        PlayUntil(TutorialStep.WaveClear);
        Require(session.Economy.TotalKills == 1 && session.Towers.Count == 2,
            "The two Needles stop a Brute before buying a Breaker.", assertions);
        ContinueTo(TutorialStep.ChooseBreaker);
        Click(new Point(1190, 332));
        Show(TutorialStep.PlaceBreaker);
        ClickTarget();
        Show(TutorialStep.ReviewBreaker);
        CheckIntel(("Pierce", new Rectangle(980, 571, 60, 24)));
        ui.HandleTutorialInput(Pointer(500, 360) with { StartWavePressed = true }, tutorial);
        Show(TutorialStep.SelectRail);
        Require(tutorial.Current.Number == 5,
            "Selecting the Rail after placing the Breaker starts targeting lesson 5.", assertions);
        ClickTarget();
        Show(TutorialStep.TargetRail);
        Click(ui.TargetButtonBounds.Center);
        Require(ui.IsTargetPickerOpen, "The Rail opens its targeting options.", assertions);
        scenes.Add(Capture("advanced-choose-armored.png", ui, GameState.Playing, session));
        Click(ui.TargetModeButtonBounds[TargetMode.Armored].Center);
        StartWave(TutorialStep.Defend);
        // Capture a live volley so the two target priorities can be compared on the field.
        var shots = session.Projectiles.Projectiles;
        bool SplitVolley() => session.Towers.All(tower => shots.Any(shot =>
            shot.Payload.SourceTowerId == tower.Id &&
            shot.Target?.Definition.Id == (tower == session.Towers[0] ? "t2_runner" : "t3_brute")));
        for (var tick = 0; tick < 60 * 30 && tutorial.Step == TutorialStep.Defend && !SplitVolley(); tick++)
            tutorial.Update(1d / 60);
        Require(SplitVolley(), "The basic Needle fires at a Runner while the Breaker and Rail fire at a Brute.", assertions);
        tutorial.Update(3d / 60); // Let the shots clear the barrels.
        scenes.Add(Capture("advanced-split-fire.png", ui, GameState.Playing, session));
        PlayUntil(TutorialStep.Complete);
        Require(session.CurrentWave == 2 && session.Economy.TotalKills == 5 && session.Economy.EscapedEnemies == 0 &&
            session.Statistics.ProtocolActivations == 0 &&
            Click(UIManager.TutorialPlay.Center) == UiAction.OpenGameSetup &&
            Click(UIManager.TutorialExit.Center) == UiAction.MainMenu, "Advanced practice ends safely.", assertions);
        VerifyCampaignHints(content, font, display, assertions, scenes);

        void ClickTarget() => Click(tutorial.FieldTarget!.Value.ToPoint());
        UiAction Click(Point point) => ui.HandleTutorialInput(Pointer(point.X, point.Y, true), tutorial);
        void CheckIntel(params (string Name, Rectangle Bounds)[] fields)
        {
            var pixels = RenderPixels(ui, GameState.Playing, session);
            foreach (var field in fields)
                Require(CountColorPixels(pixels, field.Bounds, ColorPalette.Gold) > 80,
                    $"{tutorial.Current.Title} highlights {field.Name} in Intel.", assertions);
        }

        void StartWave(TutorialStep expected)
        {
            Show(TutorialStep.StartWave);
            Click(new Point(530, 28));
            Show(expected);
        }
        void ContinueTo(TutorialStep expected)
        {
            Click(UIManager.TutorialPlay.Center);
            Show(expected);
        }
        void PlayUntil(TutorialStep expected)
        {
            for (var tick = 0; tick < 60 * 60 && tutorial.Step != expected; tick++)
                tutorial.Update(1d / 60);
            Show(expected);
        }
        void Show(TutorialStep expected)
        {
            Require(tutorial.Step == expected, $"Mouse walkthrough reaches {expected} (actual {tutorial.Step}).", assertions);
            ui.HandleTutorialInput(Pointer(500, 360), tutorial);
            var prefix = tutorial.Advanced ? "advanced" : "tutorial";
            scenes.Add(Capture($"{prefix}-{++sceneNumber:00}-{expected}.png", ui, GameState.Playing, session));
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
        var crawler = session.Enemies.Single();
        crawler.ApplyStatus(new StatusApplication { Type = StatusType.Slow, Magnitude = .25f, Duration = 1 });
        scenes.Add(Capture("hint-effects.png", ui, GameState.Playing, session));
        crawler.SetSandboxPathDistance(350, session.Map.Path);
        var center = PresentationFrame.Create(session, 0).EnemyPosition(crawler);
        ui.HandleGameplayInput(Pointer(center.X, center.Y, true), session);
        Require(ui.SelectedEnemyIntelTarget(session) == crawler &&
                CountColorPixels(RenderPixels(ui, GameState.Playing, session), FirstEffectTimer, ColorPalette.Gold) > 80,
            "The debuff tip highlights the pinned Crawler's Slow timer in Intel.", assertions);
        Click(UIManager.CampaignHintButton);
        RenderPixels(ui, GameState.Playing, session);
        Require(Click(UIManager.CampaignHintDismissButton) == UiAction.DismissCampaignHint &&
                settings.DismissedCampaignHints.HasFlag(CampaignHintId.Conditions) &&
                ui.SelectedEnemyIntelTarget(session) == crawler &&
                CountColorPixels(RenderPixels(ui, GameState.Playing, session), FirstEffectTimer, ColorPalette.Gold) == 0,
            "Dismissing the debuff tip clears the timer highlight without unpinning the Crawler.", assertions);
        HoverNote(FirstEffectTimer.Center, "Slow cuts", "intel-pinned-slow.png");

        session = new GameSession(content, "foundry_loop", "easy", "standard");
        session.Economy.AddCredits(1_000);
        Require(session.TryPlaceTower(DefenseTutorial.BreakerId, new Vector2(245, 175)), "Breaker Intel opens.", assertions);
        var breaker = session.SelectedTower!;
        var breakCell = new Point(1000, 605);
        HoverNote(breakCell, "");
        HoverNote(ui.ProtocolButtonBounds.Center, "Breach Order applies Armor Break", "intel-breaker-protocol.png");
        Require(session.TryChooseTowerDoctrine(breaker.Id, "breaker_repeater"), "Breaker can specialize.", assertions);
        HoverNote(new Point(1160, 700), "This upgrade adds Armor Break", "intel-breaker-preview.png");
        Require(session.TrySpecializeTower(breaker.Id, "shatter_shell"), "Armor Shatter installed.", assertions);
        HoverNote(breakCell, "Armor Break lowers armor", "intel-breaker-stat.png");

        session = new GameSession(content, "foundry_loop", "easy", "no_reserves");
        Require(session.TryPlaceTower(DefenseTutorial.BreakerId, new Vector2(245, 175)),
            "Entrenched allows the Breaker.", assertions);
        HoverNote(new Point(1080, 180), "");
        var category = UIManager.SettingsCategoryBounds(2).Center;
        ui.HandleSettingsInput(Pointer(category.X, category.Y, true));
        scenes.Add(Capture("hint-settings.png", ui, GameState.Settings, null));
        var reset = UIManager.ResetCampaignHintsButton.Center;
        Require(ui.HandleSettingsInput(Pointer(reset.X, reset.Y, true)) == UiAction.ApplySettings &&
            settings.DismissedCampaignHints == CampaignHintId.None, "Gameplay settings can reset dismissed hints.", assertions);

        void HoverNote(Point point, string expected, string? screenshot = null)
        {
            var input = Pointer(point.X, point.Y);
            ui.HandleGameplayInput(input, session);
            RenderPixels(ui, GameState.Playing, session);
            ui.AdvanceVisualTime(.71f);
            ui.HandleGameplayInput(input, session);
            RenderPixels(ui, GameState.Playing, session);
            Require(expected.Length == 0 ? ui.TooltipBounds is null :
                    ui.TooltipText.StartsWith(expected, StringComparison.Ordinal) && ui.TooltipBounds is { } bounds &&
                    new Rectangle(0, 0, GameConstants.SidebarX, GameConstants.LogicalHeight).Contains(bounds),
                $"Intel at {point} explains available effects only. Expected '{expected}', got '{ui.TooltipText}'.", assertions);
            if (screenshot is not null) scenes.Add(Capture(screenshot, ui, GameState.Playing, session));
        }
    }
}
