using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using MaximalBastion.Combat;
using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Enemies;
using MaximalBastion.Effects;
using MaximalBastion.Maps;
using MaximalBastion.Multiplayer;
using MaximalBastion.Persistence;
using MaximalBastion.Rendering;
using MaximalBastion.Simulation;
using MaximalBastion.Towers;
using MaximalBastion.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.Diagnostics;

/// <summary>
/// Renders deterministic review scenes with the shipped MonoGame UI while its
/// helper window remains hidden and ineligible for input focus.
/// </summary>
public sealed partial class VisualVerificationGame : Game
{
    private const int DefaultCoOpPort = 28741;
    private readonly GraphicsDeviceManager _graphics;
    private readonly string _outputDirectory;
    private readonly string? _enemyLaneVariant;
    private SpriteBatch _batch = null!;
    private PrimitiveRenderer _primitives = null!;
    private GameRenderer _renderer = null!;
    private bool _complete;

    public VisualVerificationGame(string outputDirectory, string? enemyLaneVariant = null)
    {
        _outputDirectory = outputDirectory;
        _enemyLaneVariant = enemyLaneVariant;
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 640,
            PreferredBackBufferHeight = 360,
            SynchronizeWithVerticalRetrace = false,
            PreferMultiSampling = false,
            HardwareModeSwitch = false,
            IsFullScreen = false
        };
        Content.RootDirectory = "Content";
        IsMouseVisible = false;
        IsFixedTimeStep = false;
        Window.AllowUserResizing = false;
        Window.Title = "Maximal Bastion Visual Verification (Hidden)";
        HideAndDisableActivation();
    }

    protected override void Initialize()
    {
        HideAndDisableActivation();
        base.Initialize();
        HideAndDisableActivation();
    }

    protected override void LoadContent()
    {
        HideAndDisableActivation();
        if (IsVerifierForeground())
            throw new InvalidOperationException("The hidden visual verifier unexpectedly became the foreground window.");

        Directory.CreateDirectory(_outputDirectory);
        _batch = new SpriteBatch(GraphicsDevice);
        _primitives = new PrimitiveRenderer(GraphicsDevice);
        _renderer = new GameRenderer { ReducedEffects = false };

        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var typography = UiTypography.Load(Content);
        var font = typography.Interface;
        var ui = new UIManager(font, typography.Display);
        ConfigureUi(ui, content);

        var assertions = new List<string>();
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_ENEMY_HITS_ONLY") == "1")
        {
            var hitScenes = new List<VisualVerificationScene>();
            VerifyEnemyHitPresentation(content, font, assertions, hitScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "enemy-hit-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = hitScenes },
                    new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Enemy hit verification passed: {hitScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_SPLASH_DEPTH_ONLY") == "1")
        {
            var splashScenes = new List<VisualVerificationScene>();
            AssertSplashBodyOcclusion(content, font, assertions, splashScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "splash-depth-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = splashScenes },
                    new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Splash depth verification passed: {splashScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_REPAIR_PULSE_ONLY") == "1")
        {
            var repairScenes = new List<VisualVerificationScene>();
            AssertRegeneratorRepair(content, font, typography.Display, assertions, repairScenes);
            if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_REPAIR_PULSE_ANIMATION") == "1")
                CaptureRegeneratorRepairMotion(content, font, typography.Display);
            File.WriteAllText(Path.Combine(_outputDirectory, "regenerator-repair-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = repairScenes },
                    new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Regenerator repair verification passed: {repairScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_BOSS_EXHAUST_ONLY") == "1")
        {
            var exhaustScenes = new List<VisualVerificationScene>();
            AssertBossExhaust(content, font, typography.Display, assertions, exhaustScenes);
            if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_BOSS_EXHAUST_ANIMATION") == "1")
                CaptureBossExhaustMotion(content, font, typography.Display);
            File.WriteAllText(Path.Combine(_outputDirectory, "boss-exhaust-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = exhaustScenes },
                    new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Boss exhaust verification passed: {exhaustScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_MENU_BOUNDARY_ONLY") == "1")
        {
            var menuScenes = new List<VisualVerificationScene>();
            VerifyMenuFeedBoundaries(content, font, typography.Display, assertions, menuScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "menu-boundary-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = menuScenes },
                    new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Menu boundary verification passed: {menuScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_WAVE_BANNER_ONLY") == "1")
        {
            var bannerScenes = new List<VisualVerificationScene>();
            AssertWaveStartPresentation(content, font, typography.Display, assertions, bannerScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "wave-start-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = bannerScenes },
                    new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Wave start verification passed: {bannerScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_SUPPORT_PULSES_ONLY") == "1")
        {
            var supportScenes = new List<VisualVerificationScene>();
            AssertSupportPulsePresentation(content, font, typography.Display, assertions, supportScenes);
            if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_SUPPORT_PULSES_ANIMATION") == "1")
                CaptureSupportPulseMotion(content, font, typography.Display);
            File.WriteAllText(Path.Combine(_outputDirectory, "support-pulse-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = supportScenes },
                    new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Support verification passed: {supportScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_RICOCHET_ONLY") == "1")
        {
            var ricochetScenes = new List<VisualVerificationScene>();
            AssertRicochetPresentation(content, font, typography.Display, assertions, ricochetScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "ricochet-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = ricochetScenes },
                    new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Ricochet verification passed: {ricochetScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_CORNER_MOTION_ONLY") == "1" ||
            Environment.GetEnvironmentVariable("MAXIMAL_BASTION_RUNNER_CORNER") == "1")
        {
            CaptureCornerMotionReview(content, font);
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_UX_ONLY") == "1")
        {
            var reviewScenes = new List<VisualVerificationScene>();
            AssertUnifiedHud(content, font, typography.Display, assertions, reviewScenes);
            AssertEnemyRestPortraits(content, font, typography.Display, assertions, reviewScenes);
            AssertEnemyBreachIntel(content, font, typography.Display, assertions, reviewScenes);
            AssertEnemySelection(content, font, typography.Display, assertions, reviewScenes);
            AssertEnemyMeterPresentation(content, font, typography.Display, assertions, reviewScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "ux-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = reviewScenes }, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"UX verification passed: {reviewScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_ARMOR_ONLY") == "1")
        {
            var armorScenes = new List<VisualVerificationScene>();
            AssertEnemyArmorPresentation(content, font, typography.Display, assertions, armorScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "armor-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = armorScenes }, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Armor verification passed: {armorScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_STUN_ONLY") == "1")
        {
            var stunScenes = new List<VisualVerificationScene>();
            AssertEnemyStunPresentation(content, font, typography.Display, assertions, stunScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "stun-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = stunScenes }, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Stun verification passed: {stunScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_FOG_ONLY") == "1")
        {
            var fogScenes = new List<VisualVerificationScene>();
            AssertEnemyFogAnimation(content, font, typography.Display, assertions, fogScenes);
            AssertEnemyFogTransitions(content, font, assertions, fogScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "fog-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = fogScenes }, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Fog verification passed: {fogScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_ITERATION05_REVIEW") == "1")
        {
            CaptureIteration05Review(content, font, typography.Display);
            _complete = true;
            return;
        }
        if (_enemyLaneVariant is not null)
        {
            if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_GROUND_CONTACTS") == "1")
                CaptureGroundedLocomotion(content, font, typography.Display);
            else if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_CROWDED_PILOT") == "1")
                CaptureCrowdedEnemyPilot(content, font, typography.Display, _enemyLaneVariant);
            else if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_STATE_EVIDENCE") == "1")
                CaptureEnemyStateEvidence(content, font, typography.Display, _enemyLaneVariant);
            else if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_EVIDENCE_ONLY") == "1")
                CaptureEnemyLaneEvidence(content, font, typography.Display, _enemyLaneVariant);
            else
                CaptureEnemyLanePilot(content, font, typography.Display, _enemyLaneVariant);
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_ENEMY_FAMILIES_ONLY") == "1")
        {
            var familyScenes = new List<VisualVerificationScene>();
            AssertEnemyFamilies(content, font, typography.Display, assertions, familyScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "family-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = familyScenes }));
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_CONSTRUCTION_ONLY") == "1")
        {
            CaptureEnemyConstructionReview(content, font);
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_CORNERS_ONLY") == "1")
        {
            var cornerScenes = new List<VisualVerificationScene>();
            AssertMapCornerDecoration(content, font, typography.Display, assertions, cornerScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "corner-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = cornerScenes }));
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_STATUS_ONLY") == "1" ||
            Environment.GetEnvironmentVariable("MAXIMAL_BASTION_HUD_ONLY") == "1")
        {
            var statusScenes = new List<VisualVerificationScene>();
            if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_STATUS_ONLY") == "1")
                AssertStatusPresentation(content, font, typography.Display, assertions, statusScenes);
            else AssertTracksideStatusPresentation(content, font, typography.Display, assertions, statusScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "focused-report.json"),
                System.Text.Json.JsonSerializer.Serialize(new { assertions, scenes = statusScenes }));
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_SIGNAL_ONLY") == "1")
        {
            var signalScenes = new List<VisualVerificationScene>();
            AssertSignalModules(content, font, typography.Display, assertions, signalScenes);
            AssertSignalBodyOcclusion(content, font, typography.Display, assertions, signalScenes);
            AssertTowerSignalPolish(content, font, typography.Display, assertions, signalScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "signal-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = signalScenes },
                    new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Signal verification passed: {signalScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_IMPACT_ONLY") == "1")
        {
            var impactScenes = new List<VisualVerificationScene>();
            AssertAttackImpactCoverage(content, font, typography.Display, assertions, impactScenes);
            AssertAttackBodyOcclusion(content, font, typography.Display, assertions, impactScenes);
            CaptureBurstBattlefield(content, font, typography.Display, assertions, impactScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "impact-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = impactScenes },
                    new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Impact verification passed: {impactScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_BURST_ONLY") == "1")
        {
            var burstScenes = new List<VisualVerificationScene>();
            AssertTransientBursts(content, font, typography.Display, assertions, burstScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "burst-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = burstScenes },
                    new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Burst verification passed: {burstScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_PROTOCOL_ONLY") == "1")
        {
            var protocolScenes = new List<VisualVerificationScene>();
            AssertProtocolLighting(content, font, typography.Display, assertions, protocolScenes);
            File.WriteAllText(Path.Combine(_outputDirectory, "protocol-report.json"),
                JsonSerializer.Serialize(new { assertions, scenes = protocolScenes }, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Protocol verification passed: {protocolScenes.Count} scenes, {assertions.Count} assertions.");
            _complete = true;
            return;
        }
        var displayFactor = GameConstants.FontDrawScale * UiTypography.DisplayRasterScale;
        Require(typography.Display.MeasureString("BASTION").X * displayFactor * 2.65f < 400 &&
                typography.Display.MeasureString("MAXIMAL").X * displayFactor * .8f + 54 < 200,
            "The display wordmark fits its central title lane.", assertions);
        Require(content.Towers.Values.All(tower =>
                typography.Display.MeasureString(tower.DisplayName).X * displayFactor * .86f <= 144),
            "Every authored tower title fits at full size beside the Sandbox toggle or co-op owner.", assertions);
        Require(typography.Interface.Characters.Contains('•') && typography.Display.Characters.Contains('•') &&
                typography.Interface.Characters.Contains('·') && typography.Display.Characters.Contains('·') &&
                typography.Interface.Characters.Contains('°') && typography.Display.Characters.Contains('°'),
            "Both bundled typefaces preserve the interface's bullet, middle-dot, and degree glyphs.", assertions);
        AssertEveryAuthoredTowerStatSheetFits(font, content, assertions);
        AssertEveryAuthoredTowerIntelLabelFits(font, content, assertions);
        var hudScenes = new List<VisualVerificationScene>();
        AssertUnifiedHud(content, font, typography.Display, assertions, hudScenes);
        var mainMenuAtRest = RenderPixels(ui, GameState.MainMenu, null);
        Require(ui.MainMenuBattleHealthBarCounts.Count == 2 && ui.MainMenuBattleHealthBarCounts[0] > 0 && ui.MainMenuBattleHealthBarCounts[1] > 0,
            "Both independent main-menu simulations show entry-visible enemy health bars.", assertions);
        var scenes = new List<VisualVerificationScene>
        {
            Capture("00-main-menu-battles.png", ui, GameState.MainMenu, null)
        };
        scenes.AddRange(hudScenes);
        AssertEffectiveSlowDisplay(content, font, typography.Display, assertions, scenes);
        AssertEnemyBreachIntel(content, font, typography.Display, assertions, scenes);
        AssertPathMarkingsCrossCorners(assertions, scenes);
        AssertSubpixelPathCaps(assertions, scenes);
        AssertMapCornerDecoration(content, font, typography.Display, assertions, scenes);
        AssertMortarShellPresentation(content, font, typography.Display, assertions, scenes);
        AssertProjectileIdentity(content, font, assertions, scenes);
        AssertRicochetPresentation(content, font, typography.Display, assertions, scenes);
        AssertPrismBeamPresentation(content, font, typography.Display, assertions, scenes);
        scenes.Add(CaptureTowerMountGallery(content, font));
        AssertTowerProgression(content, font, typography.Display, assertions, scenes);
        scenes.Add(CaptureTowerRotationGallery(content, font));
        AssertTowerProtocolPresentation(content, font, assertions, scenes);
        AssertStatusPresentation(content, font, typography.Display, assertions, scenes);
        AssertTracksideStatusPresentation(content, font, typography.Display, assertions, scenes);
        AssertEnemyFogAnimation(content, font, typography.Display, assertions, scenes);
        AssertEnemyFogTransitions(content, font, assertions, scenes);
        AssertEnemyStunPresentation(content, font, typography.Display, assertions, scenes);
        AssertEnemyArmorPresentation(content, font, typography.Display, assertions, scenes);
        AssertEnemyRestPortraits(content, font, typography.Display, assertions, scenes);
        AssertRegeneratorRepair(content, font, typography.Display, assertions, scenes);
        AssertSignalModules(content, font, typography.Display, assertions, scenes);
        AssertSupportPulsePresentation(content, font, typography.Display, assertions, scenes);
        AssertWaveStartPresentation(content, font, typography.Display, assertions, scenes);
        AssertSignalBodyOcclusion(content, font, typography.Display, assertions, scenes);
        AssertTowerSignalPolish(content, font, typography.Display, assertions, scenes);
        AssertEnemyRanks(content, font, typography.Display, assertions, scenes);
        CaptureLegMotion(content, font, scenes);
        AssertEnemyFamilies(content, font, typography.Display, assertions, scenes);
        AssertEnemyReadability(content, font, typography.Display, assertions, scenes);
        VerifyEnemyHitPresentation(content, font, assertions, scenes);
        CaptureEnemyReadabilityCombat(content, font, typography.Display, assertions, scenes);
        AssertBattlefieldInteractionPresentation(content, font, typography.Display, assertions, scenes);
        AssertShardEmitterPresentation(content, font, typography.Display, assertions, scenes);
        AssertNodeContextPresentation(content, font, typography.Display, assertions, scenes);
        AssertBeaconSupportPresentation(content, font, typography.Display, assertions, scenes);
        AssertRadialMachineryMotion(content, font, assertions, scenes);
        AssertProtocolLighting(content, font, typography.Display, assertions, scenes);
        AssertTransientBursts(content, font, typography.Display, assertions, scenes);
        AssertAttackImpactCoverage(content, font, typography.Display, assertions, scenes);
        AssertAttackBodyOcclusion(content, font, typography.Display, assertions, scenes);
        scenes.Add(CaptureHealthBarGallery(font));
        AssertCombatFeedClipping(content, assertions, scenes);
        var smoothMenu = new UIManager(font, typography.Display);
        ConfigureUi(smoothMenu, content);
        var beforeFraction = RenderPixels(smoothMenu, GameState.MainMenu, null);
        smoothMenu.AdvanceMainMenuBattle(1f / 120f);
        var afterFraction = RenderPixels(smoothMenu, GameState.MainMenu, null);
        Require(CountChangedPixels(beforeFraction, afterFraction, UIManager.MainMenuLeftDefenseBounds) > 20 &&
                CountChangedPixels(beforeFraction, afterFraction, UIManager.MainMenuRightDefenseBounds) > 20,
            "Both menu lanes advance visually during a fraction of a fixed simulation tick.", assertions);
        var solo = new GameSession(content, "foundry_loop");
        solo.StartNextWave();
        for (var tick = 0; tick < 60; tick++) solo.StepFixed();
        var runner = solo.Enemies.First();
        var lane = new Rectangle((int)runner.Position.X - 12, (int)runner.Position.Y - 12, 24, 24);
        var beforeMotion = RenderPixels(smoothMenu, GameState.Playing, solo);
        var beforeState = SessionChecksum.Compute(solo, 60);
        solo.Update(1d / 120);
        var afterMotion = RenderPixels(smoothMenu, GameState.Playing, solo);
        Require(CountChangedPixels(beforeMotion, afterMotion, lane) > 20 && SessionChecksum.Compute(solo, 60) == beforeState,
            "A 120 Hz solo frame advances the visible enemy between ticks without advancing gameplay.", assertions);
        ui.AdvanceVisualTime(0.45f);
        ui.AdvanceMainMenuBattle(0.45f);
        var mainMenuInMotion = RenderPixels(ui, GameState.MainMenu, null);
        Require(CountChangedPixels(mainMenuAtRest, mainMenuInMotion, UIManager.MainMenuLeftDefenseBounds) >= 300 &&
                CountChangedPixels(mainMenuAtRest, mainMenuInMotion, UIManager.MainMenuRightDefenseBounds) >= 300,
            "Both main-menu defense lanes contain visible animated combat.", assertions);
        Require(CountChangedPixels(mainMenuAtRest, mainMenuInMotion, new Rectangle(470, 365, 340, 339)) == 0,
            "Terminal atmosphere and combat motion remain outside the action labels.", assertions);
        Require(CountChangedPixels(mainMenuAtRest, mainMenuInMotion, new Rectangle(420, 45, 440, 230)) > 30,
            "The title crest and relay trace carry subtle ambient animation.", assertions);
        Require(CountChangedPixels(mainMenuAtRest, mainMenuInMotion, new Rectangle(470, 325, 340, 335)) == 0,
            "Ambient motion stays outside the main action list.", assertions);
        var expectedMenuActions = new List<UiAction> { UiAction.OpenSoloSetup };
        if (PlatformCapabilities.OnlineCoOp) expectedMenuActions.Add(UiAction.CoOp);
        expectedMenuActions.AddRange([UiAction.LoadGame, UiAction.RunHistory, UiAction.Settings]);
        if (PlatformCapabilities.ExitCommand) expectedMenuActions.Add(UiAction.Exit);
        Require(ui.MainMenuActions().Select(item => item.Action).SequenceEqual(expectedMenuActions),
            "Home presents run actions, history, settings, and the supported exit control.", assertions);
        var mainActionBounds = ui.MainMenuActions().Select(item => ui.MainMenuActionBounds(item.Action)).ToArray();
        Require(mainActionBounds.All(bounds => bounds.Center.X == GameConstants.LogicalWidth / 2) &&
                mainActionBounds.Zip(mainActionBounds.Skip(1)).All(pair => pair.First.Bottom < pair.Second.Top),
            "Main-menu controls form a centered, separated action column.", assertions);
        Require(mainActionBounds.Zip(mainActionBounds.Skip(1))
                .Select(pair => pair.Second.Top - pair.First.Bottom).Distinct().Count() == 1,
            "Every adjacent main-menu action uses the same gap.", assertions);
        var playBounds = ui.MainMenuActionBounds(UiAction.OpenSoloSetup);
        Require(mainActionBounds.Skip(1).All(bounds => bounds.Height < playBounds.Height),
            "Play has greater height than the secondary main-menu actions.", assertions);
        Require(CountColorPixels(mainMenuAtRest, playBounds, ColorPalette.Cyan) == 0 &&
                CountColorPixels(mainMenuAtRest, new Rectangle(playBounds.Left, playBounds.Y + 4, 5, playBounds.Height - 8),
                    ColorPalette.Gold) > 420,
            "Idle Play has a solid gold contact and no cyan selection treatment.", assertions);
        var playCorners = new[]
        {
            new Rectangle(playBounds.Left, playBounds.Top, 10, 2),
            new Rectangle(playBounds.Right - 10, playBounds.Top, 10, 2),
            new Rectangle(playBounds.Left, playBounds.Bottom - 2, 10, 2),
            new Rectangle(playBounds.Right - 10, playBounds.Bottom - 2, 10, 2)
        };
        Require(playCorners.All(corner =>
                Enumerable.Range(corner.Top * GameConstants.RenderScale, corner.Height * GameConstants.RenderScale)
                    .All(y => Enumerable.Range(corner.Left * GameConstants.RenderScale, corner.Width * GameConstants.RenderScale)
                        .All(x =>
                        {
                            var pixel = mainMenuAtRest[y * GameConstants.RenderWidth + x];
                            return Math.Max(pixel.R, Math.Max(pixel.G, pixel.B)) < 160;
                        }))),
            "Idle Play uses subdued corners without bright selection brackets.", assertions);
        var play = playBounds.Center;
        Require(ui.HandleMainMenu(Pointer(play.X, play.Y, leftPressed: true)) == UiAction.OpenSoloSetup,
            "Play opens unified run setup.", assertions);
        Require(ui.HandleMainMenu(Pointer(418, 250, leftPressed: true)) == UiAction.None,
            "Home artwork has no competing map-selection target.", assertions);
        var districtIds = new[] { "foundry_loop", "crosswind_basin", "prism_circuit", "relay_divide" };
        ui.PrepareGameSetup(false);
        for (var index = 0; index < districtIds.Length; index++)
        {
            var card = UIManager.SetupCardRectangle(0, index, districtIds.Length);
            Require(ui.HandleGameSetup(Pointer(card.Center.X, card.Center.Y, leftPressed: true)) == UiAction.None &&
                    ui.SelectedMapId == districtIds[index],
                $"Setup selects {districtIds[index]} without starting a run.", assertions);
            scenes.Add(Capture($"00b-setup-map-{index}.png", ui, GameState.GameSetup, null));
        }
        VerifySetupSummaries(content, font, typography.Display, assertions, scenes);
        ui.HandleGameSetup(Pointer(0, 0));
        var setupAtRest = RenderPixels(ui, GameState.GameSetup, null);
        foreach (var (row, count, label) in new[]
                 {
                     (1, content.Difficulties.Count, "difficulty"),
                     (2, content.Challenges.Count, "mode")
                 })
        {
            var selectedIndex = row == 1 ? 1 : 0;
            Require(Enumerable.Range(0, count).All(index => MatchesOptionFrame(setupAtRest,
                    UIManager.SetupCardRectangle(row, index, count), selected: index == selectedIndex, hovered: false)),
                $"The selected {label} has a bold cyan frame and corners, and idle options have quiet edges.", assertions);
            var hoveredIndex = (selectedIndex + 1) % count;
            var hoveredCard = UIManager.SetupCardRectangle(row, hoveredIndex, count);
            ui.HandleGameSetup(Pointer(hoveredCard.Center.X, hoveredCard.Center.Y));
            var hoverView = RenderPixels(ui, GameState.GameSetup, null);
            Require(MatchesOptionFrame(hoverView, hoveredCard, selected: false, hovered: true) &&
                    MatchesOptionFrame(hoverView, UIManager.SetupCardRectangle(row, selectedIndex, count), selected: true, hovered: false),
                $"Hovering another {label} adds corners while the selected option keeps its stronger edge.", assertions);
        }
        var firstMap = UIManager.SetupCardRectangle(0, 0, districtIds.Length).Center;
        ui.HandleGameSetup(Pointer(firstMap.X, firstMap.Y, leftPressed: true));
        foreach (var action in ui.MainMenuActions().Where(item => item.Action != UiAction.LoadGame))
        {
            var at = ui.MainMenuActionBounds(action.Action).Center;
            Require(ui.HandleMainMenu(Pointer(at.X, at.Y, leftPressed: true)) == action.Action,
                $"Main-menu {action.Label} activates its visible action.", assertions);
        }
        ui.HandleMainMenu(Pointer(0, 0));
        ui.ConfigureSettings(new UserSettings { ReducedEffects = true });
        var terminalStill = RenderPixels(ui, GameState.MainMenu, null);
        ui.AdvanceVisualTime(.25f);
        var terminalStillLater = RenderPixels(ui, GameState.MainMenu, null);
        Require(CountChangedPixels(terminalStill, terminalStillLater, new Rectangle(0, 0, 1280, 720)) == 0,
            "Reduced Effects freezes terminal ambient motion while the combat simulation is held fixed.", assertions);
        scenes.Add(Capture("00c-terminal-reduced-effects.png", ui, GameState.MainMenu, null));
        ui.ConfigureSettings(new UserSettings());
        Require(ui.HandleMainMenu(Pointer(ui.MainMenuActionBounds(UiAction.LoadGame).Center.X, ui.MainMenuActionBounds(UiAction.LoadGame).Center.Y, leftPressed: true)) == UiAction.None,
            "Load Saves remains unavailable when there are no saves.", assertions);
        ui.SetSaveState(true);
        Require(ui.HandleMainMenu(Pointer(ui.MainMenuActionBounds(UiAction.LoadGame).Center.X, ui.MainMenuActionBounds(UiAction.LoadGame).Center.Y, leftPressed: true)) == UiAction.LoadGame,
            "Load Saves remains available when saved games exist.", assertions);
        ui.HandleMainMenu(Pointer(play.X, play.Y));
        scenes.Add(Capture("00d-terminal-primary-hover.png", ui, GameState.MainMenu, null));
        ui.SetSaveState(false);
        ui.HandleMainMenu(Pointer(0, 0));
        Require(ui.MainMenuBattleTowerCounts.Count == 2 &&
                ui.MainMenuBattleTowerCounts.All(count => count is >= 3 and <= 5),
            "Each main-menu lane independently occupies three to five tower positions.", assertions);
        Require(ui.MainMenuBattleTowerLevels.Count == ui.MainMenuBattleTowerCounts.Sum() &&
                ui.MainMenuBattleTowerLevels.All(level => level is >= 1 and <= 3),
            "Main-menu battle towers independently use valid randomized levels.", assertions);
        Require(ui.MainMenuBattleTowerKinds.Distinct(StringComparer.OrdinalIgnoreCase).Count() >= 3,
            "Main-menu battles draw a varied random tower roster.", assertions);
        Require(ui.MainMenuBattleTowerKinds.All(towerId =>
                !towerId.Equals("signal_beacon", StringComparison.OrdinalIgnoreCase)),
            "Main-menu battles exclude the non-attacking Signal Beacon.", assertions);
        Require(ui.MainMenuBattleEnemyCounts.Count == 2 &&
                ui.MainMenuBattleEnemyCounts.All(count => count is >= 3 and <= 5),
            "Each main-menu lane fields a randomized group of three to five enemies.", assertions);
        var menuFrame = RenderPixels(ui, GameState.MainMenu, null);
        for (var index = 0; index < 96; index++)
        {
            ui.AdvanceMainMenuBattle(0.25f);
            if (index % 12 != 11) continue;
            var animatedMenu = RenderPixels(ui, GameState.MainMenu, null);
            Require(CountChangedPixels(menuFrame, animatedMenu, new Rectangle(20, 668, 280, 52)) == 0 &&
                    CountChangedPixels(menuFrame, animatedMenu, new Rectangle(980, 668, 280, 52)) == 0,
                "Main-menu combat stays inside both feeds throughout enemy arrivals and escapes.", assertions);
        }
        scenes.Add(Capture("00g-main-menu-feed-boundaries.png", ui, GameState.MainMenu, null));
        Require(ui.MainMenuBattleKills > 0,
            "Main-menu battles resolve real enemy deaths through normal combat logic.", assertions);
        Require(ui.MainMenuBattleEscapes > 0,
            "Main-menu battles allow surviving enemies to reach the end of their paths.", assertions);
        Require(ui.HandleMainMenu(Pointer(
                    ui.MainMenuReleaseNotesBounds.Center.X,
                    ui.MainMenuReleaseNotesBounds.Center.Y,
                    leftPressed: true)) == UiAction.ReleaseNotes,
            "The title-screen version opens the current release notes.", assertions);
        scenes.Add(Capture("00a-release-notes.png", ui, GameState.ReleaseNotes, null));
        Require(ui.HandleReleaseNotes(Pointer(0, 0) with { EscapePressed = true }) == UiAction.MainMenu,
            "Release notes return to the title screen with Escape.", assertions);
        Require(ui.HandleMainMenu(Pointer(ui.MainMenuActionBounds(UiAction.CoOp).Center.X, ui.MainMenuActionBounds(UiAction.CoOp).Center.Y, leftPressed: true)) == UiAction.CoOp,
            "Online Co-op opens the connection screen without visiting setup.", assertions);

        scenes.Add(Capture("01-online-coop-connect.png", ui, GameState.CoOpMenu, null));
        var joinUi = new UIManager(font, typography.Display);
        ConfigureUi(joinUi, content);
        Require(CountColorPixels(RenderPixels(joinUi, GameState.CoOpMenu, null), new Rectangle(496, 224, 2, 28), ColorPalette.Paper) >= 40,
            "Keyboard focus outlines Host outside its pointer hover surface.", assertions);
        const string address = "a-long-federated-host-address.intranet.example.org:28741";
        joinUi.HandleCoOpMenu(Pointer(0, 0) with { TextEntered = address });
        Require(joinUi.JoinHostInput == address && joinUi.VisibleHostAddress().EndsWith(".org:28741", StringComparison.Ordinal)
            && joinUi.VisibleHostAddress().Length < address.Length, "Host input scrolls with the caret without losing the address.", assertions);
        scenes.Add(Capture("01a-online-address.png", joinUi, GameState.CoOpMenu, null));
        joinUi.HandleCoOpMenu(Pointer(0, 0) with { TabPressed = true, TextEntered = "AB12CD" });
        scenes.Add(Capture("01b-online-join.png", joinUi, GameState.CoOpMenu, null));

        Require(ui.HandleCoOpMenu(Pointer(640, 239, leftPressed: true)) == UiAction.OpenCoOpSetup,
            "Only the Host command opens online defense setup.", assertions);
        ui.PrepareGameSetup(true);
        Require(ui.HandleGameSetup(Pointer(0, 0) with { EscapePressed = true }) == UiAction.CoOp,
            "Host setup returns to the connection screen.", assertions);
        Require(ui.HandleGameSetup(Pointer(560, 609, leftPressed: true)) == UiAction.HostCoOp,
            "Host setup confirmation starts hosting.", assertions);
        scenes.Add(Capture("02-online-host-setup.png", ui, GameState.GameSetup, null));
        ui.BeginLoadingTransition("LOADING DEFENSE SYSTEMS", "RENDERING DEFENSE GRID");
        scenes.Add(Capture("02a-defense-loading.png", ui, GameState.LoadingTransition, null));

        var defaultEndpoint = OnlineHostEndpoint.Parse("203.0.113.10", DefaultCoOpPort);
        var customEndpoint = OnlineHostEndpoint.Parse("friend.example:30123", DefaultCoOpPort);
        Require(defaultEndpoint.Port == DefaultCoOpPort,
            "A bare IP or DNS address automatically receives TCP port 28741.", assertions);
        Require(customEndpoint.Port == 30123,
            "An explicitly supplied custom port is preserved.", assertions);

        var session = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, ChallengeCatalog.DefaultId);
        session.ConfigureCoOp(1);
        ui.SetCoOpConnectionState(true);
        Require(!UIManager.CoOpTacticalTitleBounds.Intersects(UIManager.CoOpLinkStatusBounds) &&
                !UIManager.CoOpTacticalTitleBounds.Intersects(UIManager.CoOpReadyStatusBounds) &&
                !UIManager.CoOpLinkStatusBounds.Intersects(UIManager.CoOpReadyStatusBounds),
            "Co-op player status has dedicated space outside the Tactical Systems title.", assertions);
        Require(UIManager.CoOpLinkStatusBounds.Left > UIManager.CoOpTacticalTitleBounds.Right &&
                UIManager.CoOpReadyStatusBounds.Left > UIManager.CoOpTacticalTitleBounds.Right &&
                UIManager.CoOpLinkStatusBounds.X == UIManager.CoOpReadyStatusBounds.X &&
                UIManager.CoOpLinkStatusBounds.Width == UIManager.CoOpReadyStatusBounds.Width &&
                UIManager.CoOpLinkStatusBounds.Bottom <= UIManager.CoOpReadyStatusBounds.Top,
            "Co-op connection and ready states form a dedicated two-row column to the title's right.", assertions);
        var compactReadyStatus = UIManager.CoOpReadyStatusLabel(0b01);
        Require(font.MeasureString(compactReadyStatus).X * .56f * GameConstants.FontDrawScale <=
                UIManager.CoOpReadyStatusBounds.Width - 8,
            "The co-op readiness status fits its sidebar row without ellipsis.", assertions);
        Require(!UIManager.HudThreatBounds.Intersects(UIManager.HudRunSetupBounds),
            "The active threat summary cannot enter the Run Setup region.", assertions);
        var baseline = RenderPixels(ui, GameState.Playing, session);
        var remotePosition = new Vector2(78, 200);
        var remotePreviewPosition = new Vector2(69, 200);
        ui.SetRemoteCoOpCursor(remotePosition, 2);
        var remoteCursorOnly = RenderPixels(ui, GameState.Playing, session);
        ui.SetRemoteCoOpCursor(remotePreviewPosition, 2, placementTowerId: "needle_turret",
            hasPlacementPreview: true, placementPreviewPosition: remotePreviewPosition);
        var remoteDirectPlacement = RenderPixels(ui, GameState.Playing, session);
        ui.SetRemoteCoOpCursor(remotePosition, 2, placementTowerId: "needle_turret",
            hasPlacementPreview: true, placementPreviewPosition: remotePreviewPosition);
        scenes.Add(Capture("03-remote-tower-placement.png", ui, GameState.Playing, session));
        var withGhost = RenderPixels(ui, GameState.Playing, session);
        var changedGhostPixels = CountChangedPixels(baseline, withGhost,
            new Rectangle((int)remotePreviewPosition.X - 40, (int)remotePreviewPosition.Y - 40, 80, 80));
        Require(changedGhostPixels >= 150,
            $"Remote filled placement ghost has a clear visible footprint ({changedGhostPixels} pixels).", assertions);
        var remoteTurretBarrel = new Rectangle(63, 184, 12, 12);
        Require(CountChangedPixels(remoteCursorOnly, withGhost, remoteTurretBarrel) > 20 &&
                CountChangedPixels(remoteDirectPlacement, withGhost, remoteTurretBarrel) == 0,
            "The remote tower stays centered on its legal footprint as the pointer moves outside the build zone.", assertions);
        ui.AdvanceVisualTime(0.25f);
        ui.AdvanceVisualTime(0.25f);
        ui.AdvanceVisualTime(0.25f);
        var breathedGhost = RenderPixels(ui, GameState.Playing, session);
        Require(CountChangedPixels(withGhost, breathedGhost,
                    new Rectangle((int)remotePreviewPosition.X - 32, (int)remotePreviewPosition.Y - 32, 64, 64)) >= 8,
            "Remote placement silhouette has a subtle breathing pulse without a placed-owner ring.", assertions);
        foreach (var (kind, spot, cursor) in new[]
        {
            (TacticalPlacementKind.PulsePlate, new Vector2(260, 250), new Vector2(260, 270)),
            (TacticalPlacementKind.ChargeForge, remotePreviewPosition, remotePosition)
        })
        {
            ui.SetRemoteCoOpCursor(spot, 2, tacticalPlacement: kind, hasPlacementPreview: true, placementPreviewPosition: spot);
            var direct = RenderPixels(ui, GameState.Playing, session);
            ui.SetRemoteCoOpCursor(spot, 2, tacticalPlacement: kind);
            var remoteRadius = kind == TacticalPlacementKind.PulsePlate
                ? content.Tactics.EmergencyDefense.Visual.Radius : content.Tactics.Generator.Visual.Radius;
            VerifyPlacementRim(direct, RenderPixels(ui, GameState.Playing, session), spot, remoteRadius,
                $"The remote {kind}", assertions);
            ui.SetRemoteCoOpCursor(cursor, 2, tacticalPlacement: kind, hasPlacementPreview: true, placementPreviewPosition: spot);
            var assisted = RenderPixels(ui, GameState.Playing, session);
            var hardware = new Rectangle((int)spot.X - 9, (int)spot.Y - 9, 8, 8);
            Require(CountChangedPixels(baseline, assisted, hardware) >= 25 &&
                    CountChangedPixels(direct, assisted, hardware) == 0,
                $"Remote {kind} hardware stays on its synchronized destination as the partner moves the pointer.", assertions);
            if (kind == TacticalPlacementKind.PulsePlate)
                scenes.Add(Capture("03a-remote-pulse-plate-placement.png", ui, GameState.Playing, session));
        }
        ui.SetRemoteCoOpCursor(null, 0);

        var placementSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, ChallengeCatalog.DefaultId);
        var placementBaselinePixels = RenderPixels(ui, GameState.Playing, placementSession);
        placementSession.BeginPlacement("needle_turret");
        ui.HandleGameplayInput(Pointer(1042, 247), placementSession);
        placementSession.HandleWorldInput(Pointer(1042, 247));
        var offMapPlacementPixels = RenderPixels(ui, GameState.Playing, placementSession);
        Require(ui.PlacementTooltipBounds is null &&
                CountChangedPixels(placementBaselinePixels, offMapPlacementPixels, UIManager.HudRunSetupBounds) == 0 &&
                UIManager.PlacementStatus(placementSession) == ("Choose a build pad", ColorPalette.Muted),
            "Tower pickup leaves the sidebar clear and gives neutral guidance in Intel.", assertions);
        scenes.Add(Capture("03a-off-map-placement.png", ui, GameState.Playing, placementSession));
        ui.HandleGameplayInput(Pointer(45, 200), placementSession);
        placementSession.HandleWorldInput(Pointer(45, 200));
        Require(placementSession.PlacementFailure == PlacementFailure.None &&
                UIManager.PlacementStatus(placementSession).Text == $"BUILD · {content.Towers["needle_turret"].PurchaseCost} CREDITS",
            "A buildable tower position shows the build action and its price.", assertions);
        var validPlacementPixels = RenderPixels(ui, GameState.Playing, placementSession);
        var validTip = ui.PlacementTooltipBounds ?? Rectangle.Empty;
        Require(validTip.Left > 45 && validTip.Left < 100 && validTip.Top > 200 &&
                CountColorPixels(validPlacementPixels, validTip, ColorPalette.Green) > 20,
            "The placement tooltip follows the cursor from the sidebar to the chosen map position.", assertions);
        scenes.Add(Capture("03a-valid-placement-ghost.png", ui, GameState.Playing, placementSession));
        Require(CountChangedPixels(placementBaselinePixels, validPlacementPixels,
                    new Rectangle(130, 75, 48, 250)) >= 35,
            "Tower placement retains its full continuous attack/aura boundary.", assertions);
        Require(CountColorPixels(validPlacementPixels, new Rectangle(37, 192, 16, 16), ColorPalette.PlacementValid) < 10,
            "Tower placement no longer overlays a green check icon at its center.", assertions);

        var localNodePlacementSession = new GameSession(content, "relay_divide", DifficultyCatalog.DefaultId,
            ChallengeCatalog.DefaultId);
        var nodeTerrainPixels = RenderPixels(ui, GameState.Playing, localNodePlacementSession);
        scenes.Add(Capture("03a0-power-node-devices.png", ui, GameState.Playing, localNodePlacementSession));
        var amplifierNodePosition = localNodePlacementSession.Map.Definition.PowerNodes
            .Single(node => node.Id == "inner_amplifier").Position.ToVector2();
        var amplifierCoreCenter = ColorPixelCenter(nodeTerrainPixels,
            new Rectangle((int)amplifierNodePosition.X - 6, (int)amplifierNodePosition.Y - 6, 12, 12),
            ColorPalette.Paper);
        Require(amplifierCoreCenter is { } coreCenter &&
                Vector2.Distance(coreCenter, amplifierNodePosition) <= 0.05f,
            "Power-node hardware shares the authored node center.", assertions);
        localNodePlacementSession.BeginPlacement("needle_turret");
        ui.HandleGameplayInput(Pointer(285, 330), localNodePlacementSession);
        localNodePlacementSession.HandleWorldInput(Pointer(285, 330));
        Require(localNodePlacementSession.HasPlacementPreview &&
                localNodePlacementSession.Map.GetPowerNodes(localNodePlacementSession.PlacementPreviewPosition).Count == 1,
            "Local node-placement scene resolves the Amplifier Node.", assertions);
        var localNodePlacementPixels = RenderPixels(ui, GameState.Playing, localNodePlacementSession);
        scenes.Add(Capture("03a1-local-node-placement-marker.png", ui, GameState.Playing, localNodePlacementSession));
        var amplifierColor = localNodePlacementSession.Map.GetPowerNodes(localNodePlacementSession.PlacementPreviewPosition)[0].NodeColor;
        var expectedNodeMarkerCenter = localNodePlacementSession.PlacementPreviewPosition + new Vector2(0, 20);
        Require(CountColorPixels(localNodePlacementPixels,
                    new Rectangle((int)expectedNodeMarkerCenter.X - 5, (int)expectedNodeMarkerCenter.Y - 4, 10, 8),
                    amplifierColor) >= 20,
            "Local tower placement marks covered nodes with a node-colored receiving coupler on its foundation.", assertions);
        var renderedNodeMarkerCenter = ColorPixelCenter(localNodePlacementPixels,
            new Rectangle((int)expectedNodeMarkerCenter.X - 4, (int)expectedNodeMarkerCenter.Y - 2, 8, 4),
            amplifierColor);
        Require(renderedNodeMarkerCenter is { } center &&
                Vector2.Distance(center, expectedNodeMarkerCenter) <= 0.05f,
            "The receiving coupler is aligned with the snapped foundation rather than the raw cursor.", assertions);

        var breachNodePlacementSession = new GameSession(content, "relay_divide", DifficultyCatalog.DefaultId,
            ChallengeCatalog.DefaultId);
        breachNodePlacementSession.BeginPlacement("needle_turret");
        var nodeEdge = Pointer(330, 610);
        ui.HandleGameplayInput(nodeEdge, breachNodePlacementSession);
        breachNodePlacementSession.HandleWorldInput(nodeEdge);
        var directNodePixels = RenderPixels(ui, GameState.Playing, breachNodePlacementSession);
        var directNodeTip = ui.PlacementTooltipBounds;
        var aboveNode = Pointer(330, 602);
        ui.HandleGameplayInput(aboveNode, breachNodePlacementSession);
        breachNodePlacementSession.HandleWorldInput(aboveNode);
        Require(breachNodePlacementSession.HasPlacementPreview &&
                breachNodePlacementSession.PlacementPreviewPosition == nodeEdge.MousePosition &&
                breachNodePlacementSession.Map.GetPowerNodes(aboveNode.MousePosition).Count == 0,
            "The cursor above the node snaps to its legal edge.", assertions);
        var breachNode = breachNodePlacementSession.Map.GetPowerNodes(
            breachNodePlacementSession.PlacementPreviewPosition).Single();
        var breachNodePlacementPixels = RenderPixels(ui, GameState.Playing, breachNodePlacementSession);
        scenes.Add(Capture("03a1b-gold-node-placement-tooltip.png", ui, GameState.Playing,
            breachNodePlacementSession));
        var nodeTip = ui.PlacementTooltipBounds ?? Rectangle.Empty;
        Require(nodeTip == directNodeTip &&
                CountChangedPixels(directNodePixels, breachNodePlacementPixels, new Rectangle(312, 585, 36, 47)) == 0,
            "Moving within reach of the same legal position keeps the complete tower and its tooltip fixed there.", assertions);
        var bonusTextColor = ColorPalette.ReadableAccent(breachNode.NodeColor, ColorPalette.Navy);
        var bonusRow = new Rectangle(nodeTip.Left, nodeTip.Bottom - 18, nodeTip.Width, 16);
        Require(nodeTip.Height > validTip.Height &&
                CountColorPixels(breachNodePlacementPixels, bonusRow, bonusTextColor) >= 8 &&
                CountChangedPixels(breachNodePlacementPixels, validPlacementPixels, new Rectangle(980, 692, 280, 24)) == 0,
            "The node bonus appears under its cursor action and the bottom of placement Intel stays clear.", assertions);

        var remoteNodePlacementSession = new GameSession(content, "relay_divide", DifficultyCatalog.DefaultId,
            ChallengeCatalog.DefaultId);
        remoteNodePlacementSession.ConfigureCoOp(1);
        ui.SetRemoteCoOpCursor(new Vector2(277, 330), 2, placementTowerId: "needle_turret",
            hasPlacementPreview: true, placementPreviewPosition: new Vector2(285, 330));
        var remoteNodePlacementPixels = RenderPixels(ui, GameState.Playing, remoteNodePlacementSession);
        scenes.Add(Capture("03a2-remote-node-placement-marker.png", ui, GameState.Playing, remoteNodePlacementSession));
        Require(CountColorPixels(remoteNodePlacementPixels,
                    new Rectangle((int)expectedNodeMarkerCenter.X - 5, (int)expectedNodeMarkerCenter.Y - 4, 10, 8),
                    amplifierColor) >= 20,
            "Remote co-op placement shows the same node-colored foundation coupler at its synchronized snapped position.", assertions);
        ui.SetRemoteCoOpCursor(null, 0);

        ui.HandleGameplayInput(Pointer(78, 200), placementSession);
        placementSession.HandleWorldInput(Pointer(78, 200));
        Require(placementSession.PlacementFailure == PlacementFailure.None && placementSession.HasPlacementPreview &&
                Vector2.Distance(placementSession.PlacementPosition, placementSession.PlacementPreviewPosition) is > 0 and <= 12,
            "A cursor just beyond the build zone resolves a nearby legal foundation.", assertions);
        scenes.Add(Capture("03b-assisted-placement-snap.png", ui, GameState.Playing, placementSession));

        var cornerSnapSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId,
            ChallengeCatalog.DefaultId);
        cornerSnapSession.BeginPlacement("needle_turret");
        ui.HandleGameplayInput(Pointer(321, 451), cornerSnapSession);
        cornerSnapSession.HandleWorldInput(Pointer(321, 451));
        Require(cornerSnapSession.HasPlacementPreview && cornerSnapSession.PlacementFailure == PlacementFailure.None &&
                cornerSnapSession.PlacementPreviewPosition.X < 320 && cornerSnapSession.PlacementPreviewPosition.Y < 450 &&
                Vector2.Distance(cornerSnapSession.PlacementPosition, cornerSnapSession.PlacementPreviewPosition) < 4,
            "A Foundry corner cursor snaps to the truly nearest upper zone instead of a later-authored lower zone.", assertions);
        scenes.Add(Capture("03b-nearest-zone-corner-snap.png", ui, GameState.Playing, cornerSnapSession));

        ui.HandleGameplayInput(Pointer(100, 100), placementSession);
        placementSession.HandleWorldInput(Pointer(100, 100));
        Require(placementSession.PlacementFailure != PlacementFailure.None && !placementSession.HasPlacementPreview,
            "An invalid cursor has no buildable foundation.", assertions);
        var invalidPlacementPixels = RenderPixels(ui, GameState.Playing, placementSession);
        Require(ui.PlacementTooltipBounds is { } blockedTip &&
                CountColorPixels(invalidPlacementPixels, blockedTip, ColorPalette.Coral) > 20 &&
                UIManager.PlacementStatus(placementSession).Text == "OUTSIDE BUILD ZONE" &&
                CountChangedPixels(placementBaselinePixels, invalidPlacementPixels, new Rectangle(92, 92, 16, 16)) >= 80,
            "The tower stays on the cursor at a blocked position and the tooltip identifies the reason.", assertions);
        scenes.Add(Capture("03c-blocked-placement-ghost.png", ui, GameState.Playing, placementSession));
        ui.HandleGameplayInput(Pointer(956, 717), placementSession);
        placementSession.HandleWorldInput(Pointer(956, 717));
        var edgePlacement = RenderPixels(ui, GameState.Playing, placementSession);
        Require(ui.PlacementTooltipBounds is { } edgeTip && edgeTip.Right < 956 && edgeTip.Bottom < 717 &&
                CountColorPixels(edgePlacement, edgeTip, ColorPalette.Coral) > 20,
            "The placement tooltip flips inside the lower-right corner of the battlefield.", assertions);

        var preparePlacementSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, ChallengeCatalog.DefaultId);
        _ = RenderPixels(ui, GameState.Playing, preparePlacementSession);
        _ = ui.HandleGameplayInput(Pointer(1042, 247), preparePlacementSession);
        var preparePlacementPixels = RenderPixels(ui, GameState.Playing, preparePlacementSession);
        scenes.Add(Capture("03d-prepare-placement-guidance.png", ui, GameState.Playing, preparePlacementSession));
        var comparisonSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, ChallengeCatalog.DefaultId);
        Require(comparisonSession.TryPlaceTower("needle_turret", new Vector2(45, 200)),
            "Upgrade comparison scene places a selected Needle Turret.", assertions);
        _ = ui.HandleGameplayInput(Pointer(0, 0), comparisonSession);
        scenes.Add(Capture("04a-current-stat-grid.png", ui, GameState.Playing, comparisonSession));
        var nodeIntelSession = new GameSession(content, "relay_divide", DifficultyCatalog.DefaultId,
            ChallengeCatalog.DefaultId);
        Require(nodeIntelSession.TryPlaceTower("needle_turret", new Vector2(285, 330)),
            "Power-node Intel scene places a selected tower on the Amplifier Node.", assertions);
        scenes.Add(Capture("04a1-power-node-current-stat-grid.png", ui, GameState.Playing, nodeIntelSession));
        var initialTargetMode = comparisonSession.SelectedTower!.TargetMode;
        var targetButtonCenter = ui.TargetButtonBounds.Center;
        _ = ui.HandleGameplayInput(Pointer(targetButtonCenter.X, targetButtonCenter.Y, true), comparisonSession);
        Require(ui.IsTargetPickerOpen && comparisonSession.SelectedTower.TargetMode == initialTargetMode,
            "Opening the target picker does not cycle or temporarily alter targeting.", assertions);
        scenes.Add(Capture("04a2-target-picker-drop-up.png", ui, GameState.Playing, comparisonSession));
        Require(ui.TargetModeButtonBounds.Count == comparisonSession.AvailableTargetModes.Count &&
                !ui.TargetModeButtonBounds.ContainsKey(TargetMode.Support) &&
                ui.TargetPickerBounds.Left >= GameConstants.MapWidth &&
                ui.TargetPickerBounds.Right <= GameConstants.LogicalWidth &&
                ui.TargetPickerBounds.Bottom <= ui.TargetButtonBounds.Top &&
                !ui.TargetPickerBounds.Intersects(ui.UpgradeButtonBounds) &&
                !ui.TargetPickerBounds.Intersects(ui.SellButtonBounds),
            "The standard target picker omits Support and drops upward without covering management buttons.", assertions);
        _ = ui.HandleGameplayInput(Pointer(0, 0) with { TowerHotkey = 7 }, comparisonSession);
        Require(!ui.IsTargetPickerOpen && comparisonSession.SelectedTower.TargetMode == TargetMode.Armored,
            "A target-picker number hotkey applies the matching mode and closes the picker.", assertions);

        var gauntletTargetSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId,
            ChallengeCatalog.SignalGauntletId);
        Require(gauntletTargetSession.TryPlaceTower("needle_turret", new Vector2(45, 200)),
            "Signal Gauntlet target-picker scene places a selected tower.", assertions);
        _ = RenderPixels(ui, GameState.Playing, gauntletTargetSession);
        targetButtonCenter = ui.TargetButtonBounds.Center;
        _ = ui.HandleGameplayInput(Pointer(targetButtonCenter.X, targetButtonCenter.Y, true), gauntletTargetSession);
        _ = RenderPixels(ui, GameState.Playing, gauntletTargetSession);
        Require(ui.TargetModeButtonBounds.ContainsKey(TargetMode.Support) &&
                ui.TargetModeButtonBounds.Count == gauntletTargetSession.AvailableTargetModes.Count,
            "Signal Gauntlet adds Support to the target picker.", assertions);
        var supportTargetCenter = ui.TargetModeButtonBounds[TargetMode.Support].Center;
        _ = ui.HandleGameplayInput(Pointer(supportTargetCenter.X, supportTargetCenter.Y, true),
            gauntletTargetSession);
        Require(!ui.IsTargetPickerOpen && gauntletTargetSession.SelectedTower!.TargetMode == TargetMode.Support,
            "Signal Gauntlet applies Support as an explicit target choice.", assertions);

        var coOpTargetSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, ChallengeCatalog.DefaultId);
        coOpTargetSession.ConfigureCoOp(2);
        Require(coOpTargetSession.TryPlaceTower("needle_turret", new Vector2(45, 200), 1),
            "Co-op target-picker scene places a shared tower.", assertions);
        _ = RenderPixels(ui, GameState.Playing, coOpTargetSession);
        targetButtonCenter = ui.TargetButtonBounds.Center;
        var targetCommands = new List<GameCommand>();
        _ = ui.HandleGameplayInput(Pointer(targetButtonCenter.X, targetButtonCenter.Y, true), coOpTargetSession,
            targetCommands.Add, 2);
        _ = RenderPixels(ui, GameState.Playing, coOpTargetSession);
        _ = ui.HandleGameplayInput(Pointer(0, 0) with { TowerHotkey = 6 }, coOpTargetSession,
            targetCommands.Add, 2);
        Require(targetCommands.Count == 1 && targetCommands[0].Type == GameCommandType.SetTargetMode &&
                targetCommands[0].TargetMode == TargetMode.Fastest &&
                coOpTargetSession.SelectedTower!.TargetMode != TargetMode.Fastest,
            "Co-op target picking emits one exact authoritative command without speculative target cycling.", assertions);

        ui.HandleGameplayInput(Pointer(1170, 700), comparisonSession);
        scenes.Add(Capture("04b-upgrade-old-to-new.png", ui, GameState.Playing, comparisonSession));
        var calibratedFeed = content.Towers["needle_turret"].Tier2Doctrines
            .Single(doctrine => doctrine.Id == "needle_calibrator");
        var calibratedStats = TowerInfo.ComparisonStats(content.Towers["needle_turret"],
            content.Towers["needle_turret"].Levels[0],
            content.Towers["needle_turret"].Levels[1].WithDoctrine(calibratedFeed));
        Require(calibratedStats.Single(stat => stat.Label == "RATE").Direction == TowerStatDirection.Unchanged,
            "Heavy Needles does not color an unchanged displayed rate as an increase.", assertions);
        Require(TowerInfo.ComparisonStatText(calibratedStats.Single(stat => stat.Label == "DAMAGE")) == "DAMAGE 8 -> 11",
            "Changed preview stats show old and new values.", assertions);
        Require(TowerInfo.ComparisonStatValueText(calibratedStats.Single(stat => stat.Label == "DAMAGE")) == "8 -> 11",
            "Two-line preview cells preserve the complete old-to-new value pair.", assertions);

        AssertPersistentProtocolControls(content, font, typography.Display, assertions, scenes);
        var autoHeaderSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, ChallengeCatalog.DefaultId);
        autoHeaderSession.ConfigureCoOp(2);
        Require(autoHeaderSession.TryPlaceTower("needle_turret", new Vector2(190, 175), 2),
            "Auto header scene places a player-two tower.", assertions);
        var autoTower = autoHeaderSession.SelectedTower!;
        Require(autoHeaderSession.TryPlaceTower("frost_spire", new Vector2(230, 175), 2),
            "Auto foreground scene places a later neighboring tower whose art overlaps the marker area.", assertions);
        var laterTower = autoHeaderSession.SelectedTower!;
        autoHeaderSession.HandleInspectionInput(Pointer(190, 175, leftPressed: true));
        var withoutAutoMarker = RenderPixels(ui, GameState.Playing, autoHeaderSession);
        Require(autoHeaderSession.TryToggleAutoProtocol(autoTower.Id, 2),
            "Auto header scene arms the earlier tower beneath its later neighbor.", assertions);
        var withAutoMarker = RenderPixels(ui, GameState.Playing, autoHeaderSession);
        var controllerAt = BattlefieldInteractionArt.AutoControllerPosition(autoTower.Position,
            autoTower.Definition.Visual.Radius, autoTower.Definition.Id);
        var controllerBounds = new Rectangle((int)controllerAt.X - 13, (int)controllerAt.Y - 12, 26, 26);
        var changedAutoMarkerPixels = CountChangedPixels(withoutAutoMarker, withAutoMarker, controllerBounds);
        Require(changedAutoMarkerPixels >= 90,
            $"Arming Auto illuminates a legible controller attached to the foundation ({changedAutoMarkerPixels} changed pixels).", assertions);
        Require(CountChangedPixels(withoutAutoMarker, withAutoMarker, new Rectangle(163, 147, 54, 7)) == 0,
            "The Auto controller leaves the rotating weapon's upper silhouette unchanged.", assertions);
        Require(autoHeaderSession.TryToggleAutoProtocol(laterTower.Id, 2) &&
                autoHeaderSession.AutoOverdriveTowerId == laterTower.Id &&
                autoHeaderSession.TryToggleAutoProtocol(autoTower.Id, 2) &&
                autoHeaderSession.AutoOverdriveTowerId == autoTower.Id,
            "Moving Auto transfers the active controller to the requested tower.", assertions);
        Require(autoHeaderSession.TryToggleAutoProtocol(autoTower.Id, 2) &&
                CountChangedPixels(withoutAutoMarker, RenderPixels(ui, GameState.Playing, autoHeaderSession), controllerBounds) == 0,
            "Clearing Auto removes its controller immediately without changing the foundation underneath.", assertions);
        Require(autoHeaderSession.TryToggleAutoProtocol(autoTower.Id, 2),
            "The controller can be armed again after being cleared.", assertions);
        ui.HandleGameplayInput(Pointer(0, 0), autoHeaderSession, _ => { }, 2);
        scenes.Add(Capture("05-auto-coop-owner.png", ui, GameState.Playing, autoHeaderSession));
        ui.SetRemoteCoOpCursor(new Vector2(330, 220), 1);
        var withoutRemoteSelection = RenderPixels(ui, GameState.Playing, autoHeaderSession);
        ui.SetRemoteCoOpCursor(new Vector2(330, 220), 1, selectedTowerId: autoTower.Id);
        var withRemoteSelection = RenderPixels(ui, GameState.Playing, autoHeaderSession);
        Require(CountChangedPixels(withoutRemoteSelection, withRemoteSelection, new Rectangle(165, 130, 50, 35)) >= 160,
            "Remote inspection has a legible player terminal attached to its illuminated foundation.", assertions);
        scenes.Add(Capture("05a-remote-selected-player-terminal.png", ui, GameState.Playing, autoHeaderSession));
        ui.SetRemoteCoOpCursor(new Vector2(330, 220), 2, selectedTowerId: autoTower.Id);
        var playerTwoSelection = RenderPixels(ui, GameState.Playing, autoHeaderSession);
        Require(CountColorPixels(playerTwoSelection, new Rectangle(165, 130, 50, 35), ColorPalette.Coral) >= 60 &&
                CountColorPixels(playerTwoSelection, new Rectangle(165, 130, 50, 35), ColorPalette.Paper) >= 30,
            "P2 retains a distinct full-color terminal lamp and readable neutral player lettering.", assertions);
        scenes.Add(Capture("05a2-remote-selected-player-two-terminal.png", ui, GameState.Playing, autoHeaderSession));
        ui.SetRemoteCoOpCursor(null, 0);

        var crowdedMarkerSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId,
            ChallengeCatalog.DefaultId);
        crowdedMarkerSession.ConfigureCoOp(2);
        crowdedMarkerSession.Economy.AddCredits(5_000);
        var crowdedTowerIds = new[]
        {
            "needle_turret", "frost_spire", "shard_fan",
            "watchtower", "ember_coil", "breaker_cannon",
            "signal_beacon", "arc_relay", "prism_beam"
        };
        var crowdedIndex = 0;
        foreach (var y in new[] { 330f, 370f, 410f })
        foreach (var x in new[] { 190f, 230f, 270f })
        {
            Require(crowdedMarkerSession.TryPlaceTower(crowdedTowerIds[crowdedIndex++], new Vector2(x, y),
                    crowdedIndex % 2 + 1, selectPlaced: false),
                "Crowded co-op marker scene places a legal tower cluster.", assertions);
        }
        var crowdedAutoTower = crowdedMarkerSession.Towers[4];
        var crowdedRemoteTower = crowdedMarkerSession.Towers[5];
        Require(crowdedMarkerSession.TryToggleAutoProtocol(crowdedAutoTower.Id, 2),
            "Crowded co-op marker scene arms its center Auto tower.", assertions);
        ui.SetRemoteCoOpCursor(new Vector2(500, 600), 1);
        var crowdedWithoutSelection = RenderPixels(ui, GameState.Playing, crowdedMarkerSession);
        ui.SetRemoteCoOpCursor(new Vector2(500, 600), 1, selectedTowerId: crowdedRemoteTower.Id);
        var crowdedWithSelection = RenderPixels(ui, GameState.Playing, crowdedMarkerSession);
        var crowdedTagRegion = UIManager.RemoteSelectionTag(crowdedMarkerSession, crowdedRemoteTower);
        Require(CountChangedPixels(crowdedWithoutSelection, crowdedWithSelection, crowdedTagRegion) >= 160 &&
                crowdedMarkerSession.Towers.Where(t => t != crowdedRemoteTower).All(t =>
                    CountChangedPixels(crowdedWithoutSelection, crowdedWithSelection,
                        new Rectangle((int)t.Position.X - 16, (int)t.Position.Y - 16, 32, 32)) == 0),
            "The P1 tag stays readable without obscuring neighboring towers or their controls.", assertions);
        scenes.Add(Capture("05b-crowded-auto-and-remote-selection.png", ui, GameState.Playing, crowdedMarkerSession));
        ui.SetRemoteCoOpCursor(null, 0);

        var gauntletSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, "close_quarters");
        Require(gauntletSession.TryPlaceTower("needle_turret", new Vector2(45, 200)),
            "Signal Gauntlet visual scene places a tower beside the opening route.", assertions);
        gauntletSession.SpawnEnemy("t5_regenerator", 1, 1, "Elite", EnemySignalRole.Disruptor);
        var gauntletThreat = gauntletSession.Enemies.Single();
        gauntletThreat.SetSandboxPathDistance(130f, gauntletSession.Map.Path);
        var gauntletBeforeDisruption = RenderPixels(ui, GameState.Playing, gauntletSession);
        gauntletThreat.ArmSignalAbility(0);
        gauntletSession.TryActivateEnemySignal(gauntletThreat);
        Require(gauntletSession.Towers[0].IsDisrupted,
            "An elite Regenerator creates a visible precision tower disruption.", assertions);
        Require(gauntletSession.Effects.Effects.Any(effect => effect.Kind == EffectKind.Beam) &&
                gauntletSession.Effects.Effects.All(effect => effect.Kind != EffectKind.Splash && effect.BeamStyle == BeamStyle.Standard),
            "The Disruptor uses its standard attack beam without Prism highlights or radial pulse art.", assertions);
        var gauntletPixels = RenderPixels(ui, GameState.Playing, gauntletSession);
        Require(CountChangedPixels(gauntletBeforeDisruption, gauntletPixels, new Rectangle(15, 165, 60, 70)) >= 12,
            "The disrupted defense visibly changes at its physical hardware.", assertions);
        scenes.Add(Capture("05c-signal-gauntlet-disruption.png", ui, GameState.Playing, gauntletSession));

        var jammerVisualSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, "close_quarters");
        foreach (var x in new[] { 190f, 230f, 270f, 310f })
            Require(jammerVisualSession.TryPlaceTower("needle_turret", new Vector2(x, 335)),
                "Signal Gauntlet visual scene places a tower inside the Jammer field.", assertions);
        jammerVisualSession.SpawnEnemy("t1_crawler", 1, 1, signalRole: EnemySignalRole.Jammer);
        var jammerVisual = jammerVisualSession.Enemies.Single();
        jammerVisual.UpdateMovement(5.7f, jammerVisualSession.Map.Path);
        jammerVisual.ArmSignalAbility(0);
        jammerVisualSession.TryActivateEnemySignal(jammerVisual);
        Require(jammerVisualSession.Effects.Effects.Any(effect => effect.Kind == EffectKind.Splash) &&
                jammerVisualSession.Effects.Effects.Count(effect => effect.Kind == EffectKind.Beam &&
                    effect.Signal.Role == EnemySignalRole.Jammer) == jammerVisualSession.Towers.Count(tower => tower.IsSuppressed),
            "A successful Jammer pulse links each affected tower to its source.", assertions);
        jammerVisualSession.TrySelectTower(jammerVisualSession.Towers.First(tower => tower.IsSuppressed).Id);
        scenes.Add(Capture("05c1-signal-gauntlet-jammer-pulse.png", ui, GameState.Playing, jammerVisualSession));

        var supportSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, "close_quarters");
        supportSession.SpawnEnemy("t1_crawler", 1, 1, signalRole: EnemySignalRole.Accelerator);
        supportSession.SpawnEnemy("t1_crawler", 1, 1);
        supportSession.SpawnEnemy("t4_aegis", 1, 1);
        supportSession.Enemies[0].SetSandboxPathDistance(430f, supportSession.Map.Path);
        supportSession.Enemies[1].SetSandboxPathDistance(430f, supportSession.Map.Path);
        supportSession.Enemies[2].SetSandboxPathDistance(335f, supportSession.Map.Path);
        supportSession.RefreshEnemySignalFormation();
        Require(supportSession.Enemies.Skip(1).All(enemy => enemy.FormationSpeedMultiplier > 1f),
            "An Accelerator visibly supports each nearby formation member.", assertions);
        var supportPixels = RenderPixels(ui, GameState.Playing, supportSession);
        var supportPosition = supportSession.Enemies[0].Position.ToPoint();
        var supportRegion = new Rectangle(supportPosition.X - 15, supportPosition.Y - 15, 30, 30);
        var carrier = supportSession.Enemies[0];
        supportSession.Enemies.Remove(carrier);
        var ordinaryPixels = RenderPixels(ui, GameState.Playing, supportSession);
        supportSession.Enemies.Add(carrier);
        var reorderedSupportPixels = RenderPixels(ui, GameState.Playing, supportSession);
        supportSession.Enemies.Remove(carrier);
        supportSession.Enemies.Insert(0, carrier);
        Require(CountChangedPixels(ordinaryPixels, supportPixels, supportRegion) >= 12,
            "A signal carrier's inset reactor remains visible above an overlapping ordinary threat.", assertions);
        Require(CountChangedPixels(reorderedSupportPixels, supportPixels, supportRegion) == 0,
            "Signal-carrier reactors draw above ordinary threats independently of collection order.", assertions);
        var shieldedThreat = supportSession.Enemies[2];
        Require(_renderer.LastEnemyHealthBarCount == 3 && _renderer.LastEnemyShieldBarCount == 1,
            "Every visible threat retains a health meter, with a capacity bar for its active shield.", assertions);
        supportSession.HandleInspectionInput(Pointer(shieldedThreat.Position.X, shieldedThreat.Position.Y));
        var focusedSupportPixels = RenderPixels(ui, GameState.Playing, supportSession);
        var shieldBodyRadius = EnemyModelArt.BodyRadius(shieldedThreat);
        var shieldFrame = EnemyHudPresentation.MeterFrames(shieldedThreat,
            PresentationFrame.Create(supportSession, 0).EnemyPosition(shieldedThreat), shieldBodyRadius).Shield;
        Require(CountColorPixels(focusedSupportPixels, shieldFrame, ColorPalette.Shield) >= 4,
            "An inspected shielded threat renders a quantitative cyan bar above its separate health bar.", assertions);
        supportSession.HandleInspectionInput(Pointer(0, 0));
        scenes.Add(Capture("05d-signal-support-network.png", ui, GameState.Playing, supportSession));

        var crosswindSession = new GameSession(content, "crosswind_basin", DifficultyCatalog.DefaultId,
            ChallengeCatalog.DefaultId);
        Require(crosswindSession.TryPlaceTower("shard_fan", new Vector2(730, 350)) &&
                crosswindSession.TryPlaceTower("frost_spire", new Vector2(490, 330)) &&
                crosswindSession.TryPlaceTower("needle_turret", new Vector2(250, 320)),
            "Crosswind visual scene places the opening roster in its crossfire islands.", assertions);
        Require(Vector2.Distance(crosswindSession.SelectedTower!.Position, new Vector2(130, 320)) <=
                    crosswindSession.SelectedTower.Level.Range &&
                Vector2.Distance(crosswindSession.SelectedTower.Position, new Vector2(370, 320)) <=
                    crosswindSession.SelectedTower.Level.Range,
            "The selected opening Needle visibly covers both adjacent Crosswind lanes.", assertions);
        scenes.Add(Capture("05e-crosswind-crossfire-geometry.png", ui, GameState.Playing, crosswindSession));

        var crosswindWinningSample = CaptureSimulationLayout(content, ui,
            "05f-crosswind-easy-standard-win.png", "crosswind_basin", "easy", "standard",
            AutoPlayerStrategy.Control, 1337, true, assertions);
        var crosswindLosingSample = CaptureSimulationLayout(content, ui,
            "05g-crosswind-hard-standard-loss.png", "crosswind_basin", "hard", "standard",
            AutoPlayerStrategy.Experienced, 56770, false, assertions);
        scenes.Add(crosswindWinningSample.Scene);
        scenes.Add(crosswindLosingSample.Scene);

        var surgeSurvivalSample = CaptureSimulationLayout(content, ui,
            "05h-surge-easy-standard-wave26.png", "relay_divide", "easy", "standard",
            AutoPlayerStrategy.Experienced, 668436, true, assertions, targetWave: 26);
        var surgeLosingSample = CaptureSimulationLayout(content, ui,
            "05i-surge-hard-entrenched-loss.png", "relay_divide", "hard", "no_reserves",
            AutoPlayerStrategy.Experienced, 1337, false, assertions);
        scenes.Add(surgeSurvivalSample.Scene);
        scenes.Add(surgeLosingSample.Scene);
        Require(surgeSurvivalSample.OpeningNodeTowers >= 6 && surgeLosingSample.OpeningNodeTowers >= 5,
            "Representative Surge bots prioritize authored Surge Nodes during their opening builds.", assertions);
        Require(surgeSurvivalSample.OccupiedNodes >= 8,
            "The representative late-wave Surge bot expands through nearly the full node network.", assertions);

        Require(surgeSurvivalSample.OpeningNodeTowers >= 8 && surgeSurvivalSample.OccupiedNodes >= 8,
            "The Experienced model densely packs useful Surge Nodes before expanding off-node.", assertions);

        var signalLineColor = content.Towers["signal_beacon"].Visual.AccentColor;
        var breakerLineColor = content.Towers["breaker_cannon"].Visual.AccentColor;
        Require(signalLineColor != breakerLineColor &&
                ColorPalette.ContrastRatio(signalLineColor, ColorPalette.PanelAlt) >= 3f,
            "Signal Beacon uses a readable green support-boundary color, distinct from Breaker Cannon.", assertions);
        Require(ColorPalette.ContrastRatio(
            ColorPalette.BalancedAccentText(ColorPalette.Gold, ColorPalette.PanelAlt),
            ColorPalette.PanelAlt) >= 2.55f,
            "Small gold accent text balances readability with palette brightness.", assertions);
        Require(autoHeaderSession.StartNextWave(), "Live co-op header scene starts an active wave.", assertions);
        scenes.Add(Capture("07-active-coop-header.png", ui, GameState.Playing, autoHeaderSession));
        Require(autoHeaderSession.SetCoOpPaused(true, 1),
            "Shared-pause visual scene enters authoritative pause.", assertions);
        var coOpPauseBounds = new[]
        {
            UIManager.CoOpPauseResumeBounds, UIManager.CoOpPauseRestartBounds, UIManager.CoOpPauseMenuBounds
        };
        Require(coOpPauseBounds.All(bounds => bounds.Left >= GameConstants.SidebarX &&
                    bounds.Right <= GameConstants.LogicalWidth) &&
                coOpPauseBounds.Select(bounds => (bounds.Left, bounds.Width)).Distinct().Count() == 1 &&
                coOpPauseBounds.Zip(coOpPauseBounds.Skip(1)).All(pair => pair.Second.Top > pair.First.Bottom) &&
                coOpPauseBounds.Zip(coOpPauseBounds.Skip(1))
                    .Select(pair => pair.Second.Top - pair.First.Bottom).Distinct().Count() == 1,
            "Co-op pause controls form one evenly spaced column within the sidebar.", assertions);
        var coOpPausePixels = RenderPixels(ui, GameState.Playing, autoHeaderSession);
        Require(CountColorPixels(coOpPausePixels, new Rectangle(986, 396, 268, 24), ColorPalette.Muted) > 20 &&
                CountColorPixels(coOpPausePixels, new Rectangle(986, 432, 268, 24), ColorPalette.Muted) == 0,
            "Active co-op pause shows one game-time row below its controls.", assertions);
        scenes.Add(Capture("09-compact-coop-pause.png", ui, GameState.Playing, autoHeaderSession));
        var pauseCommands = new List<GameCommand>();
        var coOpResume = UIManager.CoOpPauseResumeBounds.Center;
        Require(ui.HandleGameplayInput(Pointer(coOpResume.X, coOpResume.Y, leftPressed: true),
                    autoHeaderSession, pauseCommands.Add, 2) == UiAction.None &&
                pauseCommands is [{ Type: GameCommandType.SetPaused, Paused: false, PlayerId: 2 }],
            "Co-op Resume submits the shared unpause command from its visible control.", assertions);
        var coOpRestart = UIManager.CoOpPauseRestartBounds.Center;
        Require(ui.HandleGameplayInput(Pointer(coOpRestart.X, coOpRestart.Y, leftPressed: true),
                    autoHeaderSession, pauseCommands.Add, 2) == UiAction.None &&
                ui.HandleGameplayInput(Pointer(coOpRestart.X, coOpRestart.Y, leftPressed: true),
                    autoHeaderSession, pauseCommands.Add, 2) == UiAction.Restart,
            "Co-op Restart requires and accepts explicit confirmation.", assertions);
        var coOpMenu = UIManager.CoOpPauseMenuBounds.Center;
        Require(ui.HandleGameplayInput(Pointer(coOpMenu.X, coOpMenu.Y, leftPressed: true),
                    autoHeaderSession, pauseCommands.Add, 2) == UiAction.MainMenu,
            "Co-op Main Menu activates its visible control.", assertions);

        var pauseSpecsSession = new GameSession(content, "crosswind_basin", DifficultyCatalog.DefaultId, "no_reserves");
        var pauseSpecsPixels = RenderPixels(ui, GameState.Paused, pauseSpecsSession);
        Require(CountColorPixels(pauseSpecsPixels, UIManager.PauseGameTimeBounds, ColorPalette.Muted) >= 50,
            "Solo pause game time uses the surrounding muted blue-gray text color.", assertions);
        Require(CountColorPixels(pauseSpecsPixels, UIManager.PauseResumeBounds, ColorPalette.Cyan) == 0 &&
                CountColorPixels(pauseSpecsPixels, UIManager.PauseResumeBounds, ColorPalette.Gold) > 400,
            "Idle Resume shares Play's gold contact and has no cyan selection treatment.", assertions);
        scenes.Add(Capture("09a-solo-pause-game-time.png", ui, GameState.Paused, pauseSpecsSession));
        var pauseControls = new[]
        {
            (UIManager.PauseResumeBounds, UiAction.Resume),
            (UIManager.PauseSettingsBounds, UiAction.Settings),
            (UIManager.PauseSaveBounds, UiAction.SaveGame),
            (UIManager.PauseLoadBounds, UiAction.LoadGame),
            (UIManager.PauseMainMenuBounds, UiAction.MainMenu)
        };
        ui.SetSaveState(true);
        foreach (var (bounds, action) in pauseControls)
        {
            ui.PreparePauseScreen();
            Require(ui.HandlePausedInput(Pointer(bounds.Center.X, bounds.Center.Y, leftPressed: true),
                    pauseSpecsSession) == action,
                $"Solo pause {action} activates its visible control.", assertions);
        }
        ui.SetSaveState(false);
        Require(ui.HandlePausedInput(Pointer(UIManager.PauseLoadBounds.Center.X,
                    UIManager.PauseLoadBounds.Center.Y, leftPressed: true), pauseSpecsSession) == UiAction.None,
            "Solo pause Load remains unavailable when there are no saves.", assertions);
        var pauseBounds = pauseControls.Select(control => control.Item1).Append(UIManager.PauseRestartBounds)
            .OrderBy(bounds => bounds.Top).ToArray();
        Require(pauseBounds.All(bounds => UIManager.PausePanelBounds.Contains(bounds)) &&
                pauseBounds.All(bounds => bounds.Center.X == GameConstants.LogicalWidth / 2) &&
                pauseBounds.Select(bounds => bounds.Width).Distinct().Count() == 1 &&
                pauseBounds.Zip(pauseBounds.Skip(1)).All(pair => pair.Second.Top > pair.First.Bottom) &&
                pauseBounds.Zip(pauseBounds.Skip(1))
                    .Select(pair => pair.Second.Top - pair.First.Bottom).Distinct().Count() == 1,
            "Solo pause controls form one centered, evenly spaced column within the command panel.", assertions);

        var activePauseSession = new GameSession(content, "crosswind_basin", DifficultyCatalog.DefaultId, "no_reserves");
        Require(activePauseSession.StartNextWave(), "Pause availability scene starts an active wave.", assertions);
        ui.PreparePauseScreen();
        var activePausePixels = RenderPixels(ui, GameState.Paused, activePauseSession);
        Require(CountColorPixels(activePausePixels, UIManager.PauseRestartConfirmationBounds, ColorPalette.Muted) == 0 &&
                ui.HandlePausedInput(Pointer(UIManager.PauseSaveBounds.Center.X,
                    UIManager.PauseSaveBounds.Center.Y, leftPressed: true), activePauseSession) == UiAction.None,
            "Active-wave pause conveys unavailable saving through its disabled Save control without a footer notice.", assertions);
        scenes.Add(Capture("09b-solo-pause-active-wave.png", ui, GameState.Paused, activePauseSession));
        var sandboxPauseSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, "sandbox_lab");
        var sandboxPausePixels = RenderPixels(ui, GameState.Paused, sandboxPauseSession);
        Require(CountColorPixels(sandboxPausePixels, UIManager.PauseRestartConfirmationBounds, ColorPalette.Muted) == 0,
            "Sandbox pause keeps its saving restriction in the disabled control without a footer notice.", assertions);
        scenes.Add(Capture("09c-sandbox-pause.png", ui, GameState.Paused, sandboxPauseSession));

        var beaconSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, ChallengeCatalog.DefaultId);
        beaconSession.Economy.AddCredits(1_000);
        _ = RenderPixels(ui, GameState.Playing, beaconSession);
        _ = ui.HandleGameplayInput(Pointer(1042, 379, leftPressed: true), beaconSession);
        scenes.Add(Capture("10a-signal-beacon-placement-intel.png", ui, GameState.Playing, beaconSession));
        beaconSession.CancelPlacement();
        Require(beaconSession.TryPlaceTower("signal_beacon", new Vector2(45, 200)),
            "Signal Beacon contrast scene places the support tower.", assertions);
        _ = RenderPixels(ui, GameState.Playing, beaconSession);
        _ = ui.HandleGameplayInput(Pointer(1170, 664), beaconSession);
        scenes.Add(Capture("10-signal-beacon-old-to-new.png", ui, GameState.Playing, beaconSession));
        _ = ui.HandleGameplayInput(Pointer(0, 0), beaconSession);
        Require(beaconSession.TryChooseTowerDoctrine(beaconSession.SelectedTower!.Id, "beacon_amplifier"),
            "Signal Beacon contrast scene reaches its final choices.", assertions);
        var beaconFill = content.Towers["signal_beacon"].Visual.PrimaryColor;
        var beaconText = UIManager.TowerIntelPrimaryUpgradeTextColor(content.Towers["signal_beacon"]);
        Require(beaconText == ColorPalette.Paper &&
                ColorPalette.ContrastRatio(beaconText, ColorPalette.Surface(beaconFill, .24f)) >= 4.5f,
            "Signal Beacon's illuminated control retains readable text while hovered.", assertions);
        var beaconUpgradePixels = RenderPixels(ui, GameState.Playing, beaconSession);
        Require(ui.TargetButtonBounds.IsEmpty,
            "Beacon branch choices have no targeting control.", assertions);
        Require(CountColorPixels(beaconUpgradePixels, new Rectangle(1074, 650, 192, 28), ColorPalette.Paper) >= 20,
            "Signal Beacon's upper Tower Intel upgrade label renders in ice white.", assertions);
        scenes.Add(Capture("10b-signal-beacon-upgrade-contrast.png", ui, GameState.Playing, beaconSession));

        var prismSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, ChallengeCatalog.DefaultId);
        prismSession.Economy.AddCredits(2_000);
        Require(prismSession.TryPlaceTower("prism_beam", new Vector2(45, 200)) &&
                prismSession.TryChooseTowerDoctrine(prismSession.SelectedTower!.Id, "prism_frequency"),
            "Dense Intel scene advances Prism Beam to its final-role previews.", assertions);
        _ = RenderPixels(ui, GameState.Playing, prismSession);
        _ = ui.HandleGameplayInput(Pointer(1170, 664), prismSession);
        Require(UIManager.TowerIntelPrimaryUpgradeTextColor(content.Towers["prism_beam"]) == ColorPalette.Paper,
            "Prism Beam keeps white upgrade text above the authored contrast threshold.", assertions);
        var prismUpgradePixels = RenderPixels(ui, GameState.Playing, prismSession);
        Require(CountColorPixels(prismUpgradePixels, new Rectangle(1074, 650, 192, 28), ColorPalette.Paper) >= 20,
            "Prism Beam's upper Tower Intel upgrade label renders in white.", assertions);
        scenes.Add(Capture("10c-prism-shield-old-to-new.png", ui, GameState.Playing, prismSession));

        var sandboxBreakerSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, "sandbox_lab");
        Require(sandboxBreakerSession.TryPlaceTower("breaker_cannon", new Vector2(45, 200)) &&
                sandboxBreakerSession.TryChooseTowerDoctrine(sandboxBreakerSession.SelectedTower!.Id, "breaker_repeater") &&
                sandboxBreakerSession.TrySpecializeTower(sandboxBreakerSession.SelectedTower!.Id, "breach_round"),
            "Finalized Sandbox Intel scene advances Breaker Cannon through Piercing Round.", assertions);
        _ = ui.HandleGameplayInput(Pointer(0, 0), sandboxBreakerSession);
        _ = RenderPixels(ui, GameState.Playing, sandboxBreakerSession);
        _ = ui.HandleGameplayInput(Pointer(1247, 112, leftPressed: true), sandboxBreakerSession);
        var sandboxBreakerPixels = RenderPixels(ui, GameState.Playing, sandboxBreakerSession);
        Require(CountColorPixels(sandboxBreakerPixels, new Rectangle(455, 14, 160, 28), ColorPalette.Paper) >= 20,
            "Sandbox SEND TEST remains a deliberate white-text exception.", assertions);
        Require(CountColorPixels(sandboxBreakerPixels, new Rectangle(1018, 102, 200, 20), ColorPalette.Paper) >= 20,
            "Sandbox Crawler selector keeps its requested white label.", assertions);
        var toggle = UIManager.TowerHeaderAction;
        Require(CountColorPixels(sandboxBreakerPixels, new Rectangle(toggle.X + 4, toggle.Y + 2, toggle.Width - 8, toggle.Height - 4), ColorPalette.Paper) >= 20,
            "Sandbox DISABLE renders light text on its dark control.", assertions);
        Require(CountColorPixels(sandboxBreakerPixels, new Rectangle(toggle.Right + 1, toggle.Top, 9, toggle.Height), ColorPalette.PanelAlt) >= 8 * toggle.Height,
            "Sandbox DISABLE leaves a clear inset before the Tower Intel outline.", assertions);
        Require(CountColorPixels(sandboxBreakerPixels, new Rectangle(1180, 170, 84, 20), ColorPalette.Paper) >= 20,
            "Sandbox Protocol retains white text on its violet button.", assertions);
        scenes.Add(Capture("10d-sandbox-final-breaker-intel.png", ui, GameState.Playing, sandboxBreakerSession));
        var toggleClick = Pointer(toggle.Center.X, toggle.Center.Y, leftPressed: true);
        _ = ui.HandleGameplayInput(toggleClick, sandboxBreakerSession);
        Require(sandboxBreakerSession.SelectedTower!.IsSandboxDisabled,
            "The title-row control disables the selected Sandbox tower.", assertions);
        _ = ui.HandleGameplayInput(Pointer(toggle.Center.X, toggle.Center.Y), sandboxBreakerSession);
        var disabledPixels = RenderPixels(ui, GameState.Playing, sandboxBreakerSession);
        Require(CountChangedPixels(sandboxBreakerPixels, disabledPixels, new Rectangle(1036, 510, 220, 14)) == 0,
            "Switching to Enable keeps the entire upgrade path visible.", assertions);
        _ = ui.HandleGameplayInput(toggleClick, sandboxBreakerSession);
        Require(!sandboxBreakerSession.SelectedTower.IsSandboxDisabled,
            "The same title-row control enables the tower again.", assertions);
        AssertSandboxProtocolSelection(content, font, typography.Display, assertions, scenes);

        var finalBreakerSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, ChallengeCatalog.DefaultId);
        finalBreakerSession.Economy.AddCredits(2_000);
        Require(finalBreakerSession.TryPlaceTower("breaker_cannon", new Vector2(45, 200)) &&
                finalBreakerSession.TryChooseTowerDoctrine(finalBreakerSession.SelectedTower!.Id, "breaker_repeater") &&
                finalBreakerSession.TrySpecializeTower(finalBreakerSession.SelectedTower!.Id, "breach_round") &&
                finalBreakerSession.TryToggleAutoProtocol(finalBreakerSession.SelectedTower!.Id),
            "Finalized standard Intel scene advances and arms Breaker Cannon without duplicating protocol text.", assertions);
        _ = ui.HandleGameplayInput(Pointer(0, 0), finalBreakerSession);
        var lockedApexPixels = RenderPixels(ui, GameState.Playing, finalBreakerSession);
        var lockedApexButton = ui.UpgradeButtonBounds;
        Require(!finalBreakerSession.ApexUpgradesUnlocked && !finalBreakerSession.CanApexUpgrade(finalBreakerSession.SelectedTower!) &&
                ui.TooltipBounds is null,
            "A completed tower keeps its Apex promotion locked before the final act without an idle tooltip.", assertions);
        scenes.Add(Capture("10e-standard-final-breaker-intel.png", ui, GameState.Playing, finalBreakerSession));
        var firstApexPointer = new Point(lockedApexButton.Left + 2, lockedApexButton.Center.Y);
        _ = ui.HandleGameplayInput(Pointer(firstApexPointer.X, firstApexPointer.Y), finalBreakerSession);
        ui.AdvanceVisualTime(.59f);
        Require(ui.TooltipBounds is null, "The locked Apex tooltip waits for a 0.6-second hover.", assertions);
        ui.AdvanceVisualTime(.06f);
        var fadingApexPixels = RenderPixels(ui, GameState.Playing, finalBreakerSession);
        ui.AdvanceVisualTime(.06f);
        var lockedApexHoverPixels = RenderPixels(ui, GameState.Playing, finalBreakerSession);
        var firstApexTooltip = ui.TooltipBounds;
        Require(firstApexTooltip is { } apexTooltip &&
                new Rectangle(0, 0, GameConstants.LogicalWidth, GameConstants.LogicalHeight).Contains(apexTooltip) &&
                apexTooltip.Bottom == firstApexPointer.Y - 10 && apexTooltip.Left == firstApexPointer.X + 12 &&
                ui.TooltipText == "Unlocked after wave 20." &&
                CountChangedPixels(lockedApexPixels, lockedApexHoverPixels, apexTooltip) > 20 &&
                CountChangedPixels(fadingApexPixels, lockedApexHoverPixels, apexTooltip) > 20 &&
                CountColorPixels(lockedApexHoverPixels, apexTooltip, ColorPalette.Paper) > 20,
            "Apex fades in at the menu tooltip's cursor offset.", assertions);
        var secondApexPointer = new Point(lockedApexButton.Right - 2, firstApexPointer.Y + 4);
        _ = ui.HandleGameplayInput(Pointer(secondApexPointer.X, secondApexPointer.Y), finalBreakerSession);
        _ = RenderPixels(ui, GameState.Playing, finalBreakerSession);
        Require(firstApexTooltip is { } firstBounds && ui.TooltipBounds is { } movedApexTooltip &&
                movedApexTooltip.Right == secondApexPointer.X - 12 && movedApexTooltip.Bottom == secondApexPointer.Y - 10 &&
                movedApexTooltip.Y - firstBounds.Y == secondApexPointer.Y - firstApexPointer.Y,
            "The Apex tooltip tracks the pointer and flips with the menu tooltip's spacing.", assertions);
        scenes.Add(Capture("10e1-apex-locked-hover.png", ui, GameState.Playing, finalBreakerSession));
        var lockedApexChecksum = SessionChecksum.Compute(finalBreakerSession, 0);
        _ = ui.HandleGameplayInput(Pointer(lockedApexButton.Center.X, lockedApexButton.Center.Y, true), finalBreakerSession);
        Require(SessionChecksum.Compute(finalBreakerSession, 0) == lockedApexChecksum,
            "Clicking locked Apex preserves the tower and economy.", assertions);
        var exitApexPointer = new Point(lockedApexButton.Left - 5, lockedApexButton.Top - 15);
        _ = ui.HandleGameplayInput(Pointer(exitApexPointer.X, exitApexPointer.Y), finalBreakerSession);
        var startApexExit = RenderPixels(ui, GameState.Playing, finalBreakerSession);
        ui.AdvanceVisualTime(.05f);
        var midApexExit = RenderPixels(ui, GameState.Playing, finalBreakerSession);
        Require(ui.TooltipBounds is { } exitBounds && exitBounds.Left == exitApexPointer.X + 12 &&
                CountChangedPixels(startApexExit, midApexExit, exitBounds) > 20,
            "Leaving locked Apex moves its fading text with the cursor.", assertions);
        ui.AdvanceVisualTime(.06f);
        _ = RenderPixels(ui, GameState.Playing, finalBreakerSession);
        Require(ui.TooltipBounds is null,
            "The Apex tooltip disappears at the end of the menu exit fade.", assertions);

        var apexSeed = new GameSession(content, "foundry_loop", "bastion", "no_reserves");
        var apexSave = apexSeed.CaptureSaveGame();
        apexSave.Economy.Credits = 8_000;
        apexSave.Waves.CurrentWaveNumber = GameConstants.ApexUnlockWave - 1;
        var apexSession = GameSession.RestoreSaveGame(content, apexSave);
        Require(apexSession.TryPlaceTower("needle_turret", new Vector2(45, 200)) &&
                apexSession.TryChooseTowerDoctrine(apexSession.SelectedTower!.Id, "needle_cycler") &&
                apexSession.TrySpecializeTower(apexSession.SelectedTower!.Id, "rapid_array") &&
                apexSession.CanApexUpgrade(apexSession.SelectedTower),
            "Final-act Entrenched scene exposes Apex on a completed tower.", assertions);
        _ = RenderPixels(ui, GameState.Playing, apexSession);
        Require(ui.ProtocolButtonBounds.IsEmpty && ui.AutoProtocolButtonBounds.IsEmpty,
            "Entrenched offers no manual Protocol controls.", assertions);
        _ = ui.HandleGameplayInput(Pointer(1120, 693), apexSession);
        scenes.Add(Capture("10f-apex-upgrade-preview.png", ui, GameState.Playing, apexSession));
        Require(ui.TooltipBounds is null,
            "An available Apex preview does not show the unlock tooltip.", assertions);
        _ = ui.HandleGameplayInput(Pointer(0, 0) with { ApexPressed = true }, apexSession);
        Require(apexSession.SelectedTower!.IsApex,
            "The X hotkey purchases an eligible Apex promotion.", assertions);
        _ = ui.HandleGameplayInput(Pointer(0, 0), apexSession);
        var promotedApexPixels = RenderPixels(ui, GameState.Playing, apexSession);
        Require(MatchesTowerCardRows(promotedApexPixels),
            "The autonomous Apex status preserves the standard tower grid in Entrenched.", assertions);
        Require(!ui.UpgradeButtonBounds.IsEmpty &&
                CountColorPixels(promotedApexPixels, new Rectangle(1204, 484, 58, 22), ColorPalette.Violet) == 0 &&
                ui.ProtocolButtonBounds.IsEmpty && ui.AutoProtocolButtonBounds.IsEmpty,
            "Purchased Apex has one completed upgrade control and an autonomous status in Entrenched.", assertions);
        foreach (var pixels in new[] { lockedApexPixels, promotedApexPixels })
        {
            var button = ui.UpgradeButtonBounds;
            var ink = Enumerable.Range(button.Left + 5, button.Width - 10).Where(x =>
                CountColorPixels(pixels, new Rectangle(x, button.Center.Y - 8, 1, 16), ColorPalette.Muted) > 0).ToArray();
            Require(ink.Length > 16 && Math.Abs((ink[0] - button.Left) - (button.Right - 1 - ink[^1])) <= 2 &&
                    ink.Zip(ink.Skip(1)).Any(pair => pair.First > button.Center.X && pair.Second - pair.First >= 5),
                "The Apex label and its lock or check are centered together with a clear gap.", assertions);
        }
        scenes.Add(Capture("10g-apex-current-intel.png", ui, GameState.Playing, apexSession));
        _ = ui.HandleGameplayInput(Pointer(1120, 693), apexSession);
        var purchasedApexHoverPixels = RenderPixels(ui, GameState.Playing, apexSession);
        Require(ui.TooltipBounds is null &&
                CountChangedPixels(promotedApexPixels, purchasedApexHoverPixels, ui.UpgradeButtonBounds) == 0,
            "Purchased Apex keeps its completed button state on hover without an unlock tooltip.", assertions);
        _ = ui.HandleGameplayInput(Pointer(0, 0), apexSession);
        var apexTower = apexSession.SelectedTower!;
        var protocolText = new Rectangle(985, 169, 192, 22);
        apexTower.ActivateOverdrive();
        var apexActivePixels = RenderPixels(ui, GameState.Playing, apexSession);
        apexTower.TickVisual(apexTower.Protocol.DurationSeconds + .1f);
        var apexCooldownPixels = RenderPixels(ui, GameState.Playing, apexSession);
        Require(apexTower.ApexProtocolCooldownRemaining > 0 &&
                CountChangedPixels(promotedApexPixels, apexActivePixels, protocolText) > 80 &&
                CountChangedPixels(apexActivePixels, apexCooldownPixels, protocolText) > 80 &&
                CountChangedPixels(promotedApexPixels, apexCooldownPixels, protocolText) > 80,
            "The selected Entrenched Apex displays distinct ready, active and cooldown states in the Protocol slot.", assertions);
        scenes.Add(Capture("10g1-entrenched-apex-cooldown.png", ui, GameState.Playing, apexSession));

        var finalActSeed = new GameSession(content, "relay_divide", "hard", "no_reserves");
        var finalActSave = finalActSeed.CaptureSaveGame();
        finalActSave.Waves.CurrentWaveNumber = GameConstants.ApexUnlockWave - 1;
        var finalActSession = GameSession.RestoreSaveGame(content, finalActSave);
        Require(finalActSession.StartNextWave(true) &&
                finalActSession.AnnouncementTitle is null && finalActSession.AnnouncementRemaining == 0,
            "Authored wave 21 starts with no battlefield announcement.", assertions);
        scenes.Add(Capture("10h-final-act-wave-start.png", ui, GameState.Playing, finalActSession));

        var maximumForgeSession = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, ChallengeCatalog.DefaultId);
        maximumForgeSession.Economy.AddCredits(10_000);
        _ = RenderPixels(ui, GameState.Playing, maximumForgeSession);
        ui.HandleGameplayInput(Pointer(1120, 112), maximumForgeSession);
        var plateHover = RenderPixels(ui, GameState.Playing, maximumForgeSession);
        IReadOnlyList<TowerStatDisplay> plateStats = TacticalInfo.PlateStats(content.Tactics.EmergencyDefense);
        Require(plateStats.Count == 8 && ui.UpgradeButtonBounds.IsEmpty,
            "The Pulse Plate shows eight characteristics without an upgrade button.", assertions);
        for (var index = 0; index < plateStats.Count; index++)
        {
            var statCell = new Rectangle(980 + index % 3 * 94, 546 + index / 3 * 24, 88, 24);
            Require(CountColorPixels(plateHover, statCell, ColorPalette.Muted) > 5 &&
                    CountColorPixels(plateHover, statCell, ColorPalette.Paper) > 5,
                $"The Pulse Plate renders the {plateStats[index].Label} label and value in its own cell.", assertions);
        }
        Require(CountColorPixels(plateHover, new Rectangle(980, 626, 280, 15), ColorPalette.Muted) > 10 &&
                CountColorPixels(plateHover, new Rectangle(980, 646, 280, 15), ColorPalette.Muted) > 10 &&
                CountColorPixels(plateHover, new Rectangle(980, 641, 280, 5), ColorPalette.Muted) == 0,
            "The purchase and Forge rules have separate lines beneath Plate stats.", assertions);
        scenes.Add(Capture("10h1-plate-hover.png", ui, GameState.Playing, maximumForgeSession));
        ui.HandleGameplayInput(Pointer(1120, 112, true), maximumForgeSession);
        ui.HandleGameplayInput(Pointer(360, 250), maximumForgeSession);
        maximumForgeSession.HandleWorldInput(Pointer(360, 250));
        var platePlacing = RenderPixels(ui, GameState.Playing, maximumForgeSession);
        Require(maximumForgeSession.TacticalPlacement == TacticalPlacementKind.PulsePlate,
            "Clicking the stocked Plate button opens placement Intel.", assertions);
        var tacticalIntel = new Rectangle(972, 474, 296, 246);
        Require(CountChangedPixels(plateHover, platePlacing, tacticalIntel) == 0 &&
                CountColorPixels(platePlacing, new Rectangle(973, 99, 280, 1), ColorPalette.Gold) > 100,
            "Plate placement keeps the compact Intel card and highlights the Plate control after the cursor leaves.", assertions);
        scenes.Add(Capture("10h1a-plate-placement.png", ui, GameState.Playing, maximumForgeSession));
        var balanceBeforeCancel = maximumForgeSession.Economy.Credits;
        var cancelPlate = Pointer(360, 250) with { EscapePressed = true };
        Require(ui.HandleGameplayInput(cancelPlate, maximumForgeSession) == UiAction.None,
            "Escape during placement stays in the running game.", assertions);
        maximumForgeSession.HandleWorldInput(cancelPlate);
        Require(maximumForgeSession.TacticalPlacement == TacticalPlacementKind.None &&
                maximumForgeSession.EmergencyDefenses.Count == 0 && maximumForgeSession.EmergencyInventory == 1 &&
                maximumForgeSession.Economy.Credits == balanceBeforeCancel,
            "Escape releases a stored Plate without deploying it or spending credits.", assertions);
        ui.HandleGameplayInput(Pointer(1120, 146), maximumForgeSession);
        var forgeHover = RenderPixels(ui, GameState.Playing, maximumForgeSession);
        var forgeStatGrid = new Rectangle(980, 546, 282, 32);
        Require(ui.UpgradeButtonBounds.IsEmpty &&
                CountColorPixels(forgeHover, forgeStatGrid, ColorPalette.GreenText) == 0 &&
                CountColorPixels(forgeHover, forgeStatGrid, ColorPalette.Violet) == 0,
            "The unbuilt Forge shows level-one stats without upgrade controls or comparison values.", assertions);
        scenes.Add(Capture("10h2-unbuilt-forge-hover.png", ui, GameState.Playing, maximumForgeSession));
        var forgeSidebar = Pointer(1120, 146, true);
        ui.HandleGameplayInput(forgeSidebar, maximumForgeSession);
        maximumForgeSession.HandleWorldInput(forgeSidebar);
        var forgeSidebarStatus = UIManager.PlacementStatus(maximumForgeSession);
        Require(forgeSidebarStatus == ("Choose a build pad", ColorPalette.Muted),
            "Forge pickup shows neutral build guidance.", assertions);
        scenes.Add(Capture("10h2d-forge-sidebar-placement.png", ui, GameState.Playing, maximumForgeSession));
        var outsideForgeZone = Pointer(100, 100);
        ui.HandleGameplayInput(outsideForgeZone, maximumForgeSession);
        maximumForgeSession.HandleWorldInput(outsideForgeZone);
        Require(ui.PlacementTooltipBounds is null && UIManager.PlacementStatus(maximumForgeSession) == ("OUTSIDE BUILD ZONE", ColorPalette.Coral),
            "The Forge reports blocked terrain only on the map.", assertions);
        ui.HandleGameplayInput(Pointer(45, 200), maximumForgeSession);
        maximumForgeSession.HandleWorldInput(Pointer(45, 200));
        var forgePlacing = RenderPixels(ui, GameState.Playing, maximumForgeSession);
        var forgeFunds = maximumForgeSession.Economy.Credits;
        maximumForgeSession.Economy.TrySpend(forgeFunds);
        maximumForgeSession.HandleWorldInput(Pointer(45, 200));
        VerifyPlacementRim(forgePlacing, RenderPixels(ui, GameState.Playing, maximumForgeSession),
            new Vector2(45, 200), content.Tactics.Generator.Visual.Radius, "The held Forge", assertions);
        maximumForgeSession.Economy.AddCredits(forgeFunds);
        maximumForgeSession.HandleWorldInput(Pointer(45, 200));
        Require(maximumForgeSession.TacticalPlacement == TacticalPlacementKind.ChargeForge &&
                CountChangedPixels(forgeHover, forgePlacing, tacticalIntel) == 0 &&
                CountColorPixels(forgePlacing, new Rectangle(973, 133, 280, 1), ColorPalette.Green) > 100,
            "Forge placement keeps the compact preview card and highlights the Forge control after the cursor leaves.", assertions);
        var forgeCursor = new Vector2(78, 200);
        var forgeSpot = VerifyTacticalSnap(ui, maximumForgeSession, forgeCursor, assertions);
        scenes.Add(Capture("10h2a-forge-placement.png", ui, GameState.Playing, maximumForgeSession));
        maximumForgeSession.HandleWorldInput(Pointer(forgeCursor.X, forgeCursor.Y, true));
        ui.HandleGameplayInput(Pointer(0, 0), maximumForgeSession);
        var levelOneForge = RenderPixels(ui, GameState.Playing, maximumForgeSession);
        Require(maximumForgeSession.Generator is { LevelIndex: 0 } placedForge && placedForge.Position == forgeSpot &&
                maximumForgeSession.EmergencyInventory == 1 &&
                CountChangedPixels(forgeHover, levelOneForge, new Rectangle(1074, 558, 88, 18)) == 0 &&
                CountChangedPixels(forgeHover, levelOneForge, new Rectangle(1168, 546, 88, 32)) == 0,
            "The built Forge shows the same slot count as its preview while holding one Plate.", assertions);
        scenes.Add(Capture("10h2b-built-forge-storage.png", ui, GameState.Playing, maximumForgeSession));
        var forgeUpgrade = ui.UpgradeButtonBounds.Center;
        ui.HandleGameplayInput(Pointer(forgeUpgrade.X, forgeUpgrade.Y), maximumForgeSession);
        var forgeUpgradePreview = RenderPixels(ui, GameState.Playing, maximumForgeSession);
        for (var column = 0; column < 3; column++)
        {
            var statCell = new Rectangle(forgeStatGrid.X + column * 94, forgeStatGrid.Y, 88, forgeStatGrid.Height);
            Require(CountColorPixels(levelOneForge, statCell, ColorPalette.Paper) > 5 &&
                    CountColorPixels(levelOneForge, statCell, ColorPalette.GreenText) == 0 &&
                    CountColorPixels(forgeUpgradePreview, statCell, ColorPalette.GreenText) > 10,
                $"Forge stat column {column + 1} switches from its current value to a green improvement on upgrade hover.", assertions);
        }
        scenes.Add(Capture("10h2c-forge-upgrade-preview.png", ui, GameState.Playing, maximumForgeSession));
        ui.HandleGameplayInput(Pointer(0, 0), maximumForgeSession);
        Require(CountChangedPixels(levelOneForge, RenderPixels(ui, GameState.Playing, maximumForgeSession), forgeStatGrid) == 0 &&
                maximumForgeSession.Generator?.LevelIndex == 0,
            "Leaving the Forge upgrade button restores the original stats and leaves the Forge at level one.", assertions);
        ui.HandleGameplayInput(Pointer(forgeUpgrade.X, forgeUpgrade.Y, leftPressed: true), maximumForgeSession);
        ui.HandleGameplayInput(Pointer(0, 0), maximumForgeSession);
        var levelTwoForge = RenderPixels(ui, GameState.Playing, maximumForgeSession);
        Require(maximumForgeSession.Generator?.LevelIndex == 1 &&
                CountChangedPixels(levelOneForge, levelTwoForge, forgeStatGrid) > 30 &&
                CountColorPixels(levelTwoForge, forgeStatGrid, ColorPalette.GreenText) == 0,
            "Buying the Forge upgrade shows the purchased values in the same three cells.", assertions);
        ui.HandleGameplayInput(Pointer(forgeUpgrade.X, forgeUpgrade.Y, leftPressed: true), maximumForgeSession);
        Require(maximumForgeSession.Generator is { CanUpgrade: false },
            "The Forge reaches maximum level through its upgrade button.", assertions);
        ui.HandleGameplayInput(Pointer(0, 0), maximumForgeSession);
        var maximumForgePixels = RenderPixels(ui, GameState.Playing, maximumForgeSession);
        ui.HandleGameplayInput(Pointer(forgeUpgrade.X, forgeUpgrade.Y), maximumForgeSession);
        Require(CountChangedPixels(maximumForgePixels, RenderPixels(ui, GameState.Playing, maximumForgeSession), forgeStatGrid) == 0 &&
                CountColorPixels(maximumForgePixels, ui.UpgradeButtonBounds, ColorPalette.Muted) > 10,
            "The maximum Forge shows its final stats when the disabled MAX control is hovered.", assertions);
        ui.HandleGameplayInput(Pointer(0, 0), maximumForgeSession);
        scenes.Add(Capture("10i-forge-maximum.png", ui, GameState.Playing, maximumForgeSession));
        var forgeRecord = RunHistoryEntry.FromSession(maximumForgeSession);
        var archivedForge = forgeRecord.CreateInspectionSession(content);
        archivedForge.HandleInspectionInput(Pointer(forgeSpot.X, forgeSpot.Y, leftPressed: true));
        ui.ConfigureRunHistory([forgeRecord]);
        var archivedForgePixels = RenderPixels(ui, GameState.RunHistoryField, archivedForge);
        var productionNote = new Rectangle(980, 589, 280, 17);
        Require(archivedForge.SelectedGenerator is not null && ui.UpgradeButtonBounds.IsEmpty &&
                CountChangedPixels(maximumForgePixels, archivedForgePixels, forgeStatGrid) == 0 &&
                CountColorPixels(maximumForgePixels, productionNote, ColorPalette.Muted) > 10 &&
                CountColorPixels(archivedForgePixels, productionNote, ColorPalette.Muted) == 0,
            "The archived Forge keeps its production rate, storage and damage bonus in a compact card. The wave timing note appears in play.", assertions);
        scenes.Add(Capture("10i1-archived-forge-maximum.png", ui, GameState.RunHistoryField, archivedForge));

        var platePath = maximumForgeSession.Map.Path;
        Require(maximumForgeSession.TryDeployEmergencyDefense(platePath.GetPosition(120)),
            "Deploying the starting Plate empties the Forge stock between waves.", assertions);
        var emptyPlatePixels = RenderPixels(ui, GameState.Playing, maximumForgeSession);
        ui.HandleGameplayInput(Pointer(1120, 112, true), maximumForgeSession);
        Require(CountColorPixels(emptyPlatePixels, new Rectangle(985, 101, 255, 22), ColorPalette.Muted) > 20 &&
                maximumForgeSession.SelectedGenerator is not null && maximumForgeSession.TacticalPlacement == TacticalPlacementKind.None,
            "The empty intermission Plate button is gray and clicking it preserves the selected Forge.", assertions);
        scenes.Add(Capture("10i2-plates-empty.png", ui, GameState.Playing, maximumForgeSession));
        Require(maximumForgeSession.StartNextWave() && maximumForgeSession.TryDeployEmergencyDefense(platePath.GetPosition(220)) &&
                UIManager.PulsePlateButtonLabel(maximumForgeSession) == "BUY 1 PLATE FOR 75 | FIELD 2/16",
            "The Plate button shows the next single-Plate price and both deployed Plates.", assertions);
        ui.HandleGameplayInput(Pointer(1120, 112), maximumForgeSession);
        var paidPlateIntel = RenderPixels(ui, GameState.Playing, maximumForgeSession);
        Require(ui.UpgradeButtonBounds.IsEmpty &&
                CountColorPixels(paidPlateIntel, new Rectangle(980, 626, 280, 15), ColorPalette.Gold) > 10,
            "The active-wave Plate card quotes the next price and increment above the Forge rule.", assertions);
        scenes.Add(Capture("10i3-plates-next-price.png", ui, GameState.Playing, maximumForgeSession));

        var settings = new UserSettings { AutoStartWaves = true, AutoStartDelaySeconds = 10, ShowHotkeyBadges = true };
        ui.ConfigureSettings(settings);
        settings.CaptureWindowedClientSize(1475, 830);
        settings.WindowWidth = 1280;
        settings.WindowHeight = 720;
        ui.HandleSettingsInput(Pointer(UIManager.SettingsCategoryBounds(2).Center.X, UIManager.SettingsCategoryBounds(2).Center.Y, leftPressed: true));
        scenes.Add(Capture("11-settings-auto-start.png", ui, GameState.Settings, null));
        scenes.Add(CaptureAtRenderScale("11a-settings-4k.png", ui, GameState.Settings, null,
            GameConstants.MaximumRenderScale));
        Require(ui.HandleSettingsInput(Pointer(640, 269, leftPressed: true)) == UiAction.ApplySettings &&
                !settings.AutoStartWaves,
            "The Settings screen exposes a persistent mouse-only Auto-start control.", assertions);
        Require(ui.HandleSettingsInput(Pointer(640, 339, leftPressed: true)) == UiAction.ApplySettings &&
                !settings.ShowHotkeyBadges,
            "The Settings screen can hide visual hotkey badges without changing input bindings.", assertions);
        scenes.Add(Capture("11b-settings-hotkey-badges-off.png", ui, GameState.Settings, null));

        ui.ConfigureSaveSlots(
        [
            new SaveSlotInfo(SaveSlotRepository.AutosaveSlot, true, true, "crosswind_basin", "hard", "close_quarters", 22, true, 18, 14_292, DateTime.UtcNow),
            new SaveSlotInfo(1, false)
        ], false, SaveSlotRepository.AutosaveSlot);
        scenes.Add(Capture("12-save-solo-or-host.png", ui, GameState.SaveSlots, null));
        var saveStatusRegion = new Rectangle(100, 652, 1080, 28);
        ui.SetSaveState(true, "Saved wave 22 to slot 1.");
        Require(CountColorPixels(RenderPixels(ui, GameState.SaveSlots, null), saveStatusRegion, ColorPalette.Muted) > 20,
            "Manual save confirmation remains visible in the save browser.", assertions);
        scenes.Add(Capture("12a-save-manual-feedback.png", ui, GameState.SaveSlots, null));
        ui.SetSaveState(true);
        Require(CountColorPixels(RenderPixels(ui, GameState.SaveSlots, null), saveStatusRegion, ColorPalette.Muted) == 0,
            "Opening Saves clears the previous confirmation.", assertions);
        ui.SetSaveState(true, "Save failed: device storage is unavailable.", isError: true);
        Require(CountColorPixels(RenderPixels(ui, GameState.SaveSlots, null), saveStatusRegion, ColorPalette.Coral) > 20,
            "Save storage errors remain visible in the save browser.", assertions);
        scenes.Add(Capture("12b-save-error-feedback.png", ui, GameState.SaveSlots, null));
        ui.SetSaveState(true, "");
        Require(CountColorPixels(RenderPixels(ui, GameState.SaveSlots, null), saveStatusRegion, ColorPalette.Coral) == 0,
            "A successful automatic checkpoint clears stale feedback without adding a success notice.", assertions);
        Require(ui.HandleSaveSlots(Pointer(595, 543, leftPressed: true)) == UiAction.HostSavedGame,
            "A saved co-op defense exposes an explicit online-host continuation.", assertions);
        Require(ui.HandleSaveSlots(Pointer(415, 543, leftPressed: true)) == UiAction.ConfirmSaveSlot,
            "The same saved co-op defense exposes an explicit solo continuation.", assertions);

        var history = new RunHistoryEntry
        {
            RunId = "visual-history",
            CompletedAtUtc = DateTime.UtcNow,
            IsCoOp = true,
            IsEndless = true,
            MapId = "foundry_loop",
            MapName = "Cinderworks",
            DifficultyId = "normal",
            DifficultyName = "Medium",
            ChallengeId = "standard",
            ChallengeName = "Standard",
            CurrentWave = 65,
            TotalWaves = GameConstants.CampaignWaveCount,
            Lives = 0,
            StartingLives = 24,
            Kills = 7_420,
            Leaks = 9,
            CreditsRemaining = 11_280,
            CreditsEarned = 188_400,
            CreditsSpent = 177_120,
            SaleCreditsRecovered = 9_840,
            EarlyCallCredits = 220,
            ProtocolActivations = 146,
            AutoProtocolUsed = true,
            PlateDeployments = 118,
            PlateDirectPurchases = 71,
            PlateTriggers = 226,
            PlateHits = 1_804,
            PlateKills = 93,
            PlateDamage = 74_180,
            ForgedCharges = 47,
            ForgePurchases = 1,
            ForgeUpgrades = 2,
            DefenseSeconds = 4_287,
            TopTowerName = "Siege Mortar",
            TopTowerContribution = 302_400,
            DefeatFieldRecorded = true,
            QueuedEnemiesRemaining = 4,
            RemainingEnemies =
            [
                new RunHistoryRemainingEnemyEntry
                {
                    EnemyId = "t4_aegis",
                    DisplayName = "Aegis",
                    Rank = "Standard",
                    SignalRole = "None",
                    Count = 6,
                    TotalHealth = 9_600,
                    TotalMaxHealth = 19_200,
                    TotalShield = 540,
                    FurthestProgress = 0.94f
                },
                new RunHistoryRemainingEnemyEntry
                {
                    EnemyId = "t5_regenerator",
                    DisplayName = "Elite Regenerator",
                    Rank = "Elite",
                    SignalRole = "Disruptor",
                    Count = 3,
                    TotalHealth = 8_400,
                    TotalMaxHealth = 12_000,
                    FurthestProgress = 0.82f
                }
            ],
            Towers =
            [
                new RunHistoryTowerEntry { TowerId = "siege_mortar", DisplayName = "Siege Mortar", Purchases = 5, Upgrades = 10, CreditsSpent = 8_500, Hits = 3_208, Kills = 1_442, ProtocolActivations = 18, Damage = 285_000, SupportDamageEquivalent = 17_400, Overkill = 21_300 },
                new RunHistoryTowerEntry { TowerId = "prism_beam", DisplayName = "Prism Beam", Purchases = 6, Upgrades = 12, CreditsSpent = 11_200, Hits = 4_010, Kills = 822, ProtocolActivations = 24, Damage = 198_400, ExposeDamageEquivalent = 54_300, ExposeSeconds = 880 },
                new RunHistoryTowerEntry { TowerId = "breaker_cannon", DisplayName = "Breaker Cannon", Purchases = 8, Upgrades = 14, Sales = 1, CreditsSpent = 12_600, CreditsRecovered = 1_200, Hits = 5_400, Kills = 990, ProtocolActivations = 30, Damage = 216_700, ArmorBreakDamageEquivalent = 34_100, ArmorBreakSeconds = 640, ArmorAbsorbed = 22_000 },
                new RunHistoryTowerEntry { TowerId = "frost_spire", DisplayName = "Frost Spire", Purchases = 7, Upgrades = 13, CreditsSpent = 9_800, Hits = 6_800, Kills = 420, ProtocolActivations = 20, Damage = 112_000, ControlSeconds = 1_340 },
                new RunHistoryTowerEntry { TowerId = "arc_relay", DisplayName = "Arc Relay", Purchases = 14, Upgrades = 26, Sales = 1, CreditsSpent = 11_535, Hits = 156_845, Kills = 2_187, ProtocolActivations = 83, Damage = 5_261_791, ControlSeconds = 7_365.7f },
                new RunHistoryTowerEntry { TowerId = "ember_coil", DisplayName = "Ember Coil", Purchases = 7, Upgrades = 12, Sales = 1, CreditsSpent = 3_460, Hits = 395_281, Kills = 805, ProtocolActivations = 3, Damage = 3_408_446 },
                new RunHistoryTowerEntry { TowerId = "watchtower", DisplayName = "Watchtower", Purchases = 35, Upgrades = 64, Sales = 5, CreditsSpent = 16_685, Hits = 26_955, Kills = 137, Damage = 3_329_775 },
                new RunHistoryTowerEntry { TowerId = "shard_fan", DisplayName = "Shard Fan", Purchases = 1, Upgrades = 2, CreditsSpent = 375, Hits = 17_473, Kills = 103, Damage = 259_702 },
                new RunHistoryTowerEntry { TowerId = "needle_turret", DisplayName = "Needle Turret", Purchases = 5, Upgrades = 10, Sales = 5, CreditsSpent = 1_115, Hits = 12_205, Kills = 503, ProtocolActivations = 5, Damage = 208_163 },
                new RunHistoryTowerEntry { TowerId = "signal_beacon", DisplayName = "Signal Beacon", Purchases = 9, Upgrades = 16, Sales = 2, CreditsSpent = 6_110, ProtocolActivations = 144, SupportDamageEquivalent = 10_846_800 }
            ],
            Enemies =
            [
                new RunHistoryEnemyEntry { EnemyId = "bastion_core:boss", DisplayName = "Bastion Core", Kills = 8, Escapes = 1, LivesLost = 12 },
                new RunHistoryEnemyEntry { EnemyId = "t4_aegis", DisplayName = "Aegis", Kills = 890, Escapes = 2, LivesLost = 6 }
            ],
            FinalLayout = RunHistoryLayoutSnapshot.FromSession(comparisonSession)
        };
        ui.ConfigureRunHistory([history]);
        Require(ui.HandleRunHistory(Pointer(400, 150, leftPressed: true)) == UiAction.None && !ui.IsRunHistoryDetailOpen,
            "Selecting a history record keeps the list open until an action is chosen.", assertions);
        scenes.Add(Capture("13a-run-history-selection.png", ui, GameState.RunHistory, null));
        Require(ui.HandleRunHistory(Pointer(1080, 80, leftPressed: true)) == UiAction.None && ui.IsRunHistoryCareerOpen,
            "Run History opens the persistent medals, achievements, and records overview.", assertions);
        Require(ColorPalette.ContrastRatio(ColorPalette.AmberText, ColorPalette.PanelAlt) >= 3f,
            "Archive amber ink keeps gold-family labels readable on light panels.", assertions);
        scenes.Add(Capture("13b-career-medals-and-records.png", ui, GameState.RunHistory, null));
        ui.HandleRunHistory(Pointer(UIManager.CareerCategoryBounds(1).Center.X, 120, leftPressed: true));
        ui.HandleRunHistory(Pointer(1180, 606, leftPressed: true));
        scenes.Add(Capture("13b1-medals.png", ui, GameState.RunHistory, null));
        ui.HandleRunHistory(Pointer(UIManager.CareerCategoryBounds(2).Center.X, 120, leftPressed: true));
        scenes.Add(Capture("13b2-records.png", ui, GameState.RunHistory, null));
        ui.HandleRunHistory(Pointer(UIManager.CareerCategoryBounds(0).Center.X, 120, leftPressed: true));
        ui.HandleRunHistory(Pointer(1180, 606, leftPressed: true));
        Require(ui.CareerMedalPage == 1 && ui.CareerAchievementPage == 1,
            "Career medal and achievement catalogs expose independent later pages.", assertions);
        scenes.Add(Capture("13c-career-catalog-pages.png", ui, GameState.RunHistory, null));
        for (var page = 0; page < 5; page++)
            _ = ui.HandleRunHistory(Pointer(1180, 606, leftPressed: true));
        Require(ui.CareerAchievementPage == 6,
            "Career progression exposes its final Honors and completion goals.", assertions);
        scenes.Add(Capture("13d-career-completion-goals.png", ui, GameState.RunHistory, null));
        Require(ui.HandleRunHistory(Pointer(640, 670, leftPressed: true)) == UiAction.None && !ui.IsRunHistoryCareerOpen,
            "The career overview returns to Run History without changing its selected run.", assertions);
        Require(ui.HandleRunHistory(Pointer(480, 543, leftPressed: true)) == UiAction.None && ui.IsRunHistoryDetailOpen,
            "The explicit View Run action opens the complete statistics view.", assertions);
        var runDetailPixels = RenderPixels(ui, GameState.RunHistory, null);
        Require(CountColorPixels(runDetailPixels, new Rectangle(50, 233, 738, 310), ColorPalette.Muted) < 10,
            "Tower Contribution body contains no unheaded gray diagnostic lines.", assertions);
        Require(CountColorPixels(runDetailPixels, new Rectangle(818, 285, 422, 245), ColorPalette.GreenText) >= 20 &&
                CountColorPixels(runDetailPixels, new Rectangle(818, 285, 422, 245), ColorPalette.Green) < 10,
            "Run Analysis success values use the darker readable green text color.", assertions);
        scenes.Add(Capture("13-run-history-details.png", ui, GameState.RunHistory, null));
        var towerDetails = new Rectangle(50, 556, 738, 62);
        ui.HandleRunHistory(Pointer(370, 276, leftPressed: true));
        Require(CountChangedPixels(runDetailPixels, RenderPixels(ui, GameState.RunHistory, null), towerDetails) > 200,
            "Selecting a different tower reveals that unit's purchases, upgrades, sales, Protocols and control time.", assertions);
        ui.HandleRunHistory(Pointer(0, 0) with { NavigateUpPressed = true });
        Require(CountChangedPixels(runDetailPixels, RenderPixels(ui, GameState.RunHistory, null), towerDetails) == 0,
            "Arrow navigation returns to the previous tower's details.", assertions);
        Require(ui.HandleRunHistory(Pointer(480, 671, leftPressed: true)) == UiAction.ViewRunHistoryField,
            "Run details expose their archived defense layout.", assertions);
        var archivedLayout = history.CreateInspectionSession(content);
        archivedLayout.HandleInspectionInput(Pointer(45, 200, leftPressed: true));
        Require(archivedLayout.SelectedTower is not null && archivedLayout.Enemies.Count == 0 && archivedLayout.Projectiles.Projectiles.Count == 0,
            "The archived field is path-empty while its towers remain clickable for exact inspection.", assertions);
        scenes.Add(Capture("14-archived-final-layout.png", ui, GameState.RunHistoryField, archivedLayout));
        var archivedLayoutPixels = RenderPixels(ui, GameState.RunHistoryField, archivedLayout);
        Require(ui.TargetButtonBounds.IsEmpty && ui.UpgradeButtonBounds.IsEmpty && ui.SellButtonBounds.IsEmpty,
            "The archived tower displays its recorded state without action buttons.", assertions);
        var defeatFieldPixels = RenderPixels(ui, GameState.DefeatField, archivedLayout);
        Require(MatchesTowerCardRows(defeatFieldPixels) && ui.TargetButtonBounds.IsEmpty &&
                ui.UpgradeButtonBounds.IsEmpty && ui.SellButtonBounds.IsEmpty,
            "Defeat Field retains the standard tower grid and read-only tower inspection.", assertions);
        _ = RenderPixels(ui, GameState.RunHistoryField, archivedLayout);
        Require(CountColorPixels(archivedLayoutPixels, new Rectangle(980, 202, 280, 2), ColorPalette.Divider) > 200 &&
                MatchesTowerCardRows(archivedLayoutPixels),
            "Final Layout keeps the same divider and five tower rows as live gameplay.", assertions);
        var archivedCounts = UIManager.InspectionTacticalLabels(118, 1, 3, 146, true);
        var emptyCounts = UIManager.InspectionTacticalLabels(0, 0, null, 0, false);
        var soldForge = UIManager.InspectionTacticalLabels(0, 1, null, 0, null);
        Require(archivedCounts == ("PLATES PLACED  118", "FORGE L3 PLACED", "PROTOCOL ACTIVATIONS  146", "AUTO USED") &&
                emptyCounts == ("PLATES PLACED  0", "NO FORGE PLACED", "PROTOCOL ACTIVATIONS  0", "AUTO UNUSED") &&
                soldForge.Forge == "FORGE PLACED" && soldForge.Auto == "AUTO -",
            "Final Layout distinguishes surviving and sold Forges, zero activity, and unrecorded Auto usage.", assertions);
        var needle = content.Towers["needle_turret"];
        var swarm = content.Towers["shard_fan"];
        Require(UIManager.TowerCardSubtitle(needle, true, true, true, 12) == "12 PLACED" &&
                UIManager.TowerCardSubtitle(swarm, true, true, true, 0) == "0 PLACED" &&
                UIManager.TowerCardSubtitle(swarm, true, false, false, 0) == "Swarm",
            "Archive tower cards show only placed counts including zero, while the live shop retains its price and role.", assertions);
        var summaryUi = new UIManager(font, typography.Display);
        var noActivity = history with { PlateDeployments = 0, ForgePurchases = 0, ForgeUpgrades = 0, ProtocolActivations = 0, AutoProtocolUsed = false };
        summaryUi.ConfigureRunHistory([noActivity]);
        var noActivityPixels = RenderPixels(summaryUi, GameState.RunHistoryField, noActivity.CreateInspectionSession(content));
        summaryUi.ConfigureRunHistory([history]);
        var activityPixels = RenderPixels(summaryUi, GameState.RunHistoryField, history.CreateInspectionSession(content));
        Require(CountChangedPixels(noActivityPixels, activityPixels, new Rectangle(976, 101, 288, 22)) > 20 &&
                CountChangedPixels(noActivityPixels, activityPixels, new Rectangle(976, 135, 288, 22)) > 20 &&
                CountChangedPixels(noActivityPixels, activityPixels, new Rectangle(976, 169, 210, 22)) > 20 &&
                CountChangedPixels(noActivityPixels, activityPixels, new Rectangle(1200, 169, 64, 22)) > 20,
            "All four archived status slots reflect the selected run's recorded activity.", assertions);
        foreach (var point in new[] { new Point(1120, 112), new Point(1120, 146), new Point(1081, 180), new Point(1232, 180) })
            Require(ui.HandleRunHistoryFieldInput(Pointer(point.X, point.Y, true)) == UiAction.None,
                $"The Final Layout status at {point.X}, {point.Y} ignores clicks.", assertions);
        Require(ui.HandleRunHistoryFieldInput(Pointer(700, 28, leftPressed: true)) == UiAction.CloseRunHistoryField,
            "The archived field has an explicit return to run history.", assertions);
        VerifyEntrenchedRosterAfterHistory(ui, content, font, typography.Display, assertions, scenes);
        VerifyArchiveTowerHover(content, font, typography.Display, assertions, scenes);

        var endlessSave = comparisonSession.CaptureSaveGame();
        endlessSave.Waves.CurrentWaveNumber = 65;
        endlessSave.Waves.IsFinalWaveCleared = true;
        endlessSave.Waves.EndlessModeEnabled = true;
        endlessSave.Economy.Lives = 0;
        var endlessResult = GameSession.RestoreSaveGame(content, endlessSave);
        ui.PrepareResultScreen(endlessResult.CurrentWave);
        scenes.Add(Capture("15-endless-exact-wave.png", ui, GameState.Defeat, endlessResult));
        Require(ui.HandleResultInput(Pointer(551, 603, leftPressed: true), false) == UiAction.RetryWave,
            "Defeat results expose the matching pre-wave autosave as a direct Retry Wave action.", assertions);
        var retryStatusRegion = new Rectangle(320, 550, 640, 24);
        var soloRetryPixels = RenderPixels(ui, GameState.Defeat, endlessResult);
        Require(CountColorPixels(soloRetryPixels, retryStatusRegion, ColorPalette.GreenText) == 0 &&
                CountColorPixels(soloRetryPixels, retryStatusRegion, ColorPalette.Muted) == 0,
            "Solo retry uses its enabled control without repeating the wave or checkpoint status below the results.", assertions);
        ui.PrepareResultScreen();
        var noRetryPixels = RenderPixels(ui, GameState.Defeat, endlessResult);
        Require(CountColorPixels(noRetryPixels, retryStatusRegion, ColorPalette.Muted) == 0 &&
                ui.HandleResultInput(Pointer(551, 603, leftPressed: true), false) == UiAction.None,
            "Missing retry checkpoints disable the control without an autosave footer notice.", assertions);
        scenes.Add(Capture("15a-defeat-no-retry.png", ui, GameState.Defeat, endlessResult));
        ui.PrepareResultScreen(endlessResult.CurrentWave, retryContinuesSolo: true);
        var coOpRetryPixels = RenderPixels(ui, GameState.Defeat, endlessResult);
        Require(ui.RetryActionLabel == "RETRY SOLO" &&
                CountChangedPixels(soloRetryPixels, coOpRetryPixels, new Rectangle(503, 591, 96, 24)) > 40 &&
                CountColorPixels(coOpRetryPixels, retryStatusRegion, ColorPalette.GreenText) == 0,
            "Co-op retry states its solo continuation directly on the action.", assertions);
        scenes.Add(Capture("15b-defeat-coop-retry.png", ui, GameState.Defeat, endlessResult));
        ui.PrepareResultScreen(endlessResult.CurrentWave);

        var combat = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        var fieldUi = new UIManager(font, typography.Display);
        ConfigureUi(fieldUi, content);
        var candidates = new List<Vector2>();
        foreach (var region in combat.Map.BuildableRegions)
        for (var y = region.Top + 24; y < region.Bottom - 16; y += 44)
        for (var x = region.Left + 24; x < region.Right - 16; x += 44)
            candidates.Add(new Vector2(x, y));
        foreach (var tower in content.Towers.Values)
        {
            var placed = candidates.OrderByDescending(point => combat.Towers.Count == 0 ? 0 :
                    combat.Towers.Min(existing => Vector2.DistanceSquared(existing.Position, point)))
                .Any(point => combat.TryPlaceTower(tower.Id, point));
            Require(placed, $"Hardware showcase places {tower.DisplayName} on a legal deck.", assertions);
        }
        combat.CancelPlacement();
        var profiles = content.Enemies.Values.ToArray();
        for (var index = 0; index < 25; index++)
        {
            combat.SpawnEnemy(profiles[index % profiles.Length].Id, 5, 1, index == 18 ? "Boss" : index % 7 == 0 ? "Elite" : "Standard");
            combat.Enemies[^1].SetSandboxPathDistance(80 + index * (combat.Map.Path.TotalLength - 160) / 25, combat.Map.Path);
        }
        for (var frame = 0; frame < 28; frame++) combat.Update(1f / 60);
        var checksum = SessionChecksum.Compute(combat, 28);
        scenes.Add(Capture("16-night-grid-combat.png", fieldUi, GameState.Playing, combat));
        var fullEffects = RenderPixels(fieldUi, GameState.Playing, combat);
        _renderer.ReducedEffects = true;
        scenes.Add(Capture("16a-night-grid-reduced-effects.png", fieldUi, GameState.Playing, combat));
        var reducedEffects = RenderPixels(fieldUi, GameState.Playing, combat);
        _renderer.ReducedEffects = false;
        Require(SessionChecksum.Compute(combat, 28) == checksum,
            "Full and reduced rendering leave the combat checksum unchanged.", assertions);
        Require(CountChangedPixels(fullEffects, reducedEffects, new Rectangle(0, 56, 960, 664)) > 100,
            "Reduced effects suppress decorative combat lighting while retaining the same field.", assertions);
        scenes.Add(Capture("17-victory-summary.png", fieldUi, GameState.Victory, combat));

        foreach (var map in content.Maps.Values)
        {
            var district = new GameSession(content, map.Id, "normal", "sandbox_lab");
            var districtUi = new UIManager(font, typography.Display);
            ConfigureUi(districtUi, content);
            for (var frame = 0; frame < 300; frame++) district.Update(1f / 60);
            scenes.Add(Capture($"18-{map.Id}-overview.png", districtUi, GameState.Playing, district));
            _renderer.ReducedEffects = true;
            var still = RenderPixels(districtUi, GameState.Playing, district);
            _renderer.ReducedEffects = false;
            var moving = RenderPixels(districtUi, GameState.Playing, district);
            for (var frame = 0; frame < 60; frame++) district.Update(1f / 60);
            var animated = RenderPixels(districtUi, GameState.Playing, district);
            _renderer.ReducedEffects = true;
            var stillLater = RenderPixels(districtUi, GameState.Playing, district);
            _renderer.ReducedEffects = false;
            var fieldBounds = new Rectangle(0, 190, 960, 530);
            Require(CountChangedPixels(still, stillLater, fieldBounds) == 0,
                $"{map.DisplayName}: reduced effects freeze environmental motion.", assertions);
            Require(CountChangedPixels(moving, animated, fieldBounds) > 50,
                $"{map.DisplayName}: signature ambient motion is visible without combat.", assertions);
            var towerIndex = 0;
            foreach (var region in district.Map.BuildableRegions)
            {
                var towerId = content.Towers.Keys.ElementAt(towerIndex++ % content.Towers.Count);
                district.TryPlaceTower(towerId, region.Center.ToVector2());
            }
            district.CancelPlacement();
            for (var enemyIndex = 0; enemyIndex < 18; enemyIndex++)
            {
                district.SpawnEnemy(profiles[enemyIndex % profiles.Length].Id, 4, 1,
                    enemyIndex == 12 ? "Boss" : "Standard");
                district.Enemies[^1].SetSandboxPathDistance(100 + enemyIndex * (district.Map.Path.TotalLength - 200) / 18,
                    district.Map.Path);
            }
            for (var frame = 0; frame < 8; frame++) district.Update(1f / 60);
            var districtChecksum = SessionChecksum.Compute(district, 68);
            scenes.Add(Capture($"19-{map.Id}-combat.png", districtUi, GameState.Playing, district));
            Require(SessionChecksum.Compute(district, 68) == districtChecksum,
                $"{map.DisplayName}: scenery rendering leaves gameplay state intact.", assertions);
        }

        var reviewUi = new UIManager(font, typography.Display);
        ConfigureUi(reviewUi, content);
        for (var category = 0; category < 3; category++)
        {
            var tab = UIManager.SettingsCategoryBounds(category).Center;
            reviewUi.HandleSettingsInput(Pointer(tab.X, tab.Y, leftPressed: true));
            scenes.Add(Capture($"20-settings-{category}.png", reviewUi, GameState.Settings, null));
        }
        reviewUi.HandleSettingsInput(Pointer(0, 0));
        var surfaceBefore = RenderPixels(reviewUi, GameState.Settings, null);
        reviewUi.AdvanceVisualTime(1.2f);
        var surfaceAfter = RenderPixels(reviewUi, GameState.Settings, null);
        Require(CountChangedPixels(surfaceBefore, surfaceAfter, new Rectangle(24, 24, 1232, 672)) > 20,
            "Secondary menus carry subtle infrastructure motion.", assertions);
        Require(CountChangedPixels(surfaceBefore, surfaceAfter, new Rectangle(350, 164, 580, 410)) == 0,
            "Atmospheric animation leaves settings controls and labels still.", assertions);
        reviewUi.ConfigureSettings(new UserSettings { ReducedEffects = true });
        surfaceBefore = RenderPixels(reviewUi, GameState.Settings, null);
        reviewUi.AdvanceVisualTime(1.2f);
        surfaceAfter = RenderPixels(reviewUi, GameState.Settings, null);
        Require(CountChangedPixels(surfaceBefore, surfaceAfter, new Rectangle(0, 0, 1280, 720)) == 0,
            "Reduced Effects freezes secondary-menu atmosphere.", assertions);
        reviewUi.ConfigureSettings(new UserSettings());
        var reviewSession = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        reviewSession.TryPlaceTower("needle_turret", new Vector2(245, 380));
        reviewSession.CancelPlacement();
        reviewSession.HandleWorldInput(Pointer(245, 380, leftPressed: true));
        reviewUi.HandleGameplayInput(Pointer(0, 0), reviewSession);
        scenes.Add(Capture("22-tower-overview.png", reviewUi, GameState.Playing, reviewSession));
        var currentStatsPixels = RenderPixels(reviewUi, GameState.Playing, reviewSession);
        Require(CountColorPixels(currentStatsPixels, new Rectangle(980, 572, 282, 50), ColorPalette.Paper) > 30,
            "Current tower intel shows the complete stat grid by default.", assertions);
        Require(CountColorPixels(currentStatsPixels, new Rectangle(980, 628, 280, 16), ColorPalette.Muted) > 30,
            "Tower lifetime contribution appears beneath the current stats by default.", assertions);
        Require(reviewUi.HandleGameplayInput(Pointer(0, 0) with { EscapePressed = true }, reviewSession) == UiAction.Pause,
            "Escape pauses while inspecting tower intel.", assertions);

        reviewUi.HandleGameplayInput(Pointer(0, 0) with { EmergencyPressed = true }, reviewSession);
        Require(reviewSession.TacticalPlacement == TacticalPlacementKind.PulsePlate,
            "Q prepares a Pulse Plate in Sandbox.", assertions);
        reviewSession.CancelPlacement();
        var plateControl = UIManager.SandboxPlateBounds.Center;
        reviewUi.HandleGameplayInput(Pointer(plateControl.X, plateControl.Y, leftPressed: true), reviewSession);
        Require(reviewSession.TacticalPlacement == TacticalPlacementKind.PulsePlate,
            "The Sandbox plate control prepares the same placement as Q.", assertions);
        var platePoint = reviewSession.Map.Path.GetPosition(120);
        reviewSession.HandleWorldInput(Pointer(platePoint.X, platePoint.Y, leftPressed: true));
        Require(reviewSession.EmergencyDefenses.Count == 1,
            "A Sandbox plate can be placed from the visible control before a test wave.", assertions);
        reviewUi.HandleGameplayInput(Pointer(plateControl.X, plateControl.Y), reviewSession);
        scenes.Add(Capture("22c-sandbox-pulse-plates.png", reviewUi, GameState.Playing, reviewSession));
        Require(UIManager.SandboxPlateBounds.Top - 201 == 228 - UIManager.SandboxPlateBounds.Bottom,
            "Sandbox Plates has equal clearance below the divider and above the tower cards.", assertions);
        reviewUi.ConfigureSettings(new UserSettings { ShowHotkeyBadges = true });
        scenes.Add(Capture("22c-sandbox-hotkeys-on.png", reviewUi, GameState.Playing, reviewSession));
        reviewUi.ConfigureSettings(new UserSettings());
        reviewSession.CancelPlacement();
        var denseIntelSession = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        denseIntelSession.TryPlaceTower("prism_beam", new Vector2(245, 380));
        denseIntelSession.CancelPlacement();
        denseIntelSession.HandleWorldInput(Pointer(245, 380, leftPressed: true));
        reviewUi.HandleGameplayInput(Pointer(0, 0), denseIntelSession);
        scenes.Add(Capture("22a-dense-current-stats.png", reviewUi, GameState.Playing, denseIntelSession));
        denseIntelSession.BeginPlacement("prism_beam");
        denseIntelSession.HandleWorldInput(Pointer(660, 185));
        reviewUi.HandleGameplayInput(Pointer(660, 185), denseIntelSession);
        scenes.Add(Capture("22b-dense-placement-stats.png", reviewUi, GameState.Playing, denseIntelSession));
        endlessResult.Update(1f / 60);
        reviewUi.PrepareResultScreen(endlessResult.CurrentWave);
        scenes.Add(Capture("23-results-overview.png", reviewUi, GameState.Defeat, endlessResult));
        reviewUi.HandleResultInput(Pointer(UIManager.ResultDetailsBounds.Center.X, UIManager.ResultDetailsBounds.Center.Y, leftPressed: true), false);
        Require(reviewUi.ResultDetailsVisible, "Result statistics remain available on demand.", assertions);
        scenes.Add(Capture("23-results-details.png", reviewUi, GameState.Defeat, endlessResult));
        reviewUi.HandleResultInput(Pointer(0, 0) with { EscapePressed = true }, false);
        Require(!reviewUi.ResultDetailsVisible, "Escape returns from result statistics to the result overview.", assertions);

        var contributionSave = comparisonSession.CaptureSaveGame();
        contributionSave.Waves.CurrentWaveNumber = GameConstants.CampaignWaveCount;
        contributionSave.Waves.IsFinalWaveCleared = true;
        contributionSave.Waves.EndlessModeEnabled = false;
        contributionSave.Statistics = new RunStatisticsSaveData
        {
            SimulatedSeconds = 2_870,
            Towers =
            [
                new RunTowerStatisticsSaveData
                {
                    TowerId = "prism_beam", DisplayName = "Prism Beam", CreditsSpent = 5_871,
                    Damage = 638_885, ExposeDamageEquivalent = 230_023
                },
                new RunTowerStatisticsSaveData
                {
                    TowerId = "breaker_cannon", DisplayName = "Breaker Cannon", CreditsSpent = 6_440,
                    Damage = 568_732, ArmorBreakDamageEquivalent = 129_960
                },
                new RunTowerStatisticsSaveData
                {
                    TowerId = "signal_beacon", DisplayName = "Signal Beacon", CreditsSpent = 4_980,
                    SupportDamageEquivalent = 677_782
                },
                new RunTowerStatisticsSaveData
                {
                    TowerId = "siege_mortar", DisplayName = "Siege Mortar", CreditsSpent = 5_720,
                    Damage = 487_453, Kills = 500
                }
            ]
        };
        var contributionUi = new UIManager(font, typography.Display);
        ConfigureUi(contributionUi, content);
        contributionSave.Economy.Lives = 0;
        var contributionDefeat = GameSession.RestoreSaveGame(content, contributionSave);
        contributionDefeat.Update(1f / 60);
        contributionUi.PrepareResultScreen(contributionDefeat.CurrentWave);
        contributionUi.HandleResultInput(Pointer(UIManager.ResultDetailsBounds.Center.X,
            UIManager.ResultDetailsBounds.Center.Y, leftPressed: true), false);
        scenes.Add(Capture("23b-results-contributions-defeat.png", contributionUi, GameState.Defeat, contributionDefeat));
        contributionSave.Economy.Lives = 8;
        var contributionVictory = GameSession.RestoreSaveGame(content, contributionSave);
        contributionVictory.Update(1f / 60);
        contributionUi.PrepareResultScreen(contributionVictory.CurrentWave);
        contributionUi.HandleResultInput(Pointer(UIManager.ResultDetailsBounds.Center.X,
            UIManager.ResultDetailsBounds.Center.Y, leftPressed: true), true);
        scenes.Add(Capture("23c-results-contributions-victory.png", contributionUi, GameState.Victory, contributionVictory));
        Require(contributionVictory.BeginEndlessMode() && contributionVictory.HasVisibleAnnouncement &&
                contributionVictory.AnnouncementTitle == "ENDLESS" &&
                contributionVictory.AnnouncementSubtitle == $"Endless begins at wave {contributionVictory.Waves.NextWave!.Number}.",
            "Continuing a campaign victory announces the first generated wave.", assertions);
        scenes.Add(Capture("23d-endless-entry.png", contributionUi, GameState.Playing, contributionVictory));

        reviewUi.PreparePauseScreen();
        var pauseRestart = UIManager.PauseRestartBounds.Center;
        Require(reviewUi.HandlePausedInput(Pointer(pauseRestart.X, pauseRestart.Y, leftPressed: true), reviewSession)
                == UiAction.None,
            "Solo pause Restart requires an explicit second activation.", assertions);
        scenes.Add(Capture("24-restart-confirmation.png", reviewUi, GameState.Paused, reviewSession));
        var restartConfirmationPixels = RenderPixels(reviewUi, GameState.Paused, reviewSession);
        Require(UIManager.PauseRestartConfirmationBounds.Top >= UIManager.PauseMainMenuBounds.Bottom + 12 &&
                UIManager.PausePanelBounds.Contains(UIManager.PauseRestartConfirmationBounds) &&
                CountColorPixels(restartConfirmationPixels, UIManager.PauseRestartConfirmationBounds,
                    ColorPalette.Coral) > 20,
            "Solo restart confirmation remains visible below Main Menu and inside the pause panel.", assertions);
        Require(reviewUi.HandlePausedInput(Pointer(pauseRestart.X, pauseRestart.Y, leftPressed: true), reviewSession)
                == UiAction.Restart,
            "Solo pause confirms an armed restart.", assertions);
        reviewUi.SetCoOpLobbyStatus("WAITING FOR PLAYER", "Share your address and join code.", "AB12CD");
        scenes.Add(Capture("25-coop-lobby.png", reviewUi, GameState.CoOpLobby, null));
        reviewUi.SetCoOpLobbyStatus("HOST COULD NOT START", "The host address is unavailable.");
        scenes.Add(Capture("25a-coop-host-error.png", reviewUi, GameState.CoOpLobby, null));
        reviewUi.SetCoOpLobbyStatus("HOSTING SAVED CO-OP", "Share your address and join code.", "AB12CD");
        scenes.Add(Capture("25b-coop-saved-lobby.png", reviewUi, GameState.CoOpLobby, null));
        reviewUi.SetCoOpLobbyStatus("RECONNECTING", "Trying 203.0.113.10:28741.", "AB12CD");
        scenes.Add(Capture("25-coop-reconnect.png", reviewUi, GameState.CoOpReconnect, reviewSession));
        reviewUi.SetCoOpLobbyStatus("CONNECTION TO HOST LOST", "Reconnecting automatically...", "AB12CD");
        scenes.Add(Capture("25c-coop-long-reconnect.png", reviewUi, GameState.CoOpReconnect, reviewSession));
        reviewUi.SetCoOpLobbyStatus("STATE SYNCHRONIZED", "Waiting for the host to resume both players...");
        scenes.Add(Capture("25d-coop-reconnect-without-code.png", reviewUi, GameState.CoOpReconnect, reviewSession));
        reviewUi.SetCoOpLobbyStatus("HOST COULD NOT START",
            "The address 203.0.113.10:28741 is unavailable because another application is already using this endpoint. Choose another port and try again.");
        Require(reviewUi.ConnectionLines(440).Length > 1 && string.Join(" ", reviewUi.ConnectionLines(440)) == reviewUi.CoOpLobbyDetail,
            "Host errors wrap at word boundaries and retain the recovery action.", assertions);
        scenes.Add(Capture("25e-coop-long-host-error.png", reviewUi, GameState.CoOpLobby, null));
        reviewUi.SetCoOpLobbyStatus("RECONNECTING TO HOST",
            "The remote host 203.0.113.10:28741 is temporarily unavailable. Reconnecting with the current address and join code.", "AB12CD");
        Require(reviewUi.ConnectionLines(492).Length > 1 && string.Join(" ", reviewUi.ConnectionLines(492)) == reviewUi.CoOpLobbyDetail,
            "Reconnect details keep the host and join instructions on readable lines.", assertions);
        scenes.Add(Capture("25f-coop-long-reconnect-detail.png", reviewUi, GameState.CoOpReconnect, reviewSession));
        reviewUi.ConfigureSaveSlots([new SaveSlotInfo(1, true, false, "foundry_loop", "normal", "standard", 12,
            false, 12, 300, new DateTime(2026, 9, 25, 12, 0, 0, DateTimeKind.Utc))], true, 1);
        scenes.Add(Capture("26-save-overwrite.png", reviewUi, GameState.SaveSlots, null));
        Require(reviewUi.HandleSaveSlots(Pointer(840, 540, leftPressed: true)) == UiAction.None,
            "Deleting a save requires an explicit second activation.", assertions);
        scenes.Add(Capture("26-save-delete-confirmation.png", reviewUi, GameState.SaveSlots, null));
        reviewUi.HandleSaveSlots(Pointer(0, 0) with { EscapePressed = true });
        var singlePageSaves = RenderPixels(reviewUi, GameState.SaveSlots, null);
        reviewUi.ConfigureSaveSlots(Enumerable.Range(1, 9).Select(slot => new SaveSlotInfo(slot, false)).ToArray(), true);
        var multiPageSaves = RenderPixels(reviewUi, GameState.SaveSlots, null);
        Require(CountChangedPixels(singlePageSaves, multiPageSaves, new Rectangle(330, 582, 160, 44)) > 100 &&
                CountChangedPixels(singlePageSaves, multiPageSaves, new Rectangle(790, 582, 160, 44)) > 100 &&
                CountChangedPixels(singlePageSaves, multiPageSaves, new Rectangle(590, 501, 100, 18)) > 20,
            "Both paging arrows and the page count appear when the save list spans multiple pages.", assertions);
        scenes.Add(Capture("26-save-multiple-pages.png", reviewUi, GameState.SaveSlots, null));
        reviewUi.ConfigureSaveSlots([], false);
        scenes.Add(Capture("26-save-empty.png", reviewUi, GameState.SaveSlots, null));
        reviewUi.ConfigureRunHistory([history]);
        var populatedHistory = RenderPixels(reviewUi, GameState.RunHistory, null);
        reviewUi.ConfigureRunHistory([]);
        var emptyHistory = RenderPixels(reviewUi, GameState.RunHistory, null);
        Require(CountChangedPixels(populatedHistory, emptyHistory, new Rectangle(330, 520, 300, 46)) > 100 &&
                CountChangedPixels(populatedHistory, emptyHistory, new Rectangle(640, 520, 310, 46)) > 100 &&
                reviewUi.HandleRunHistory(Pointer(480, 543, leftPressed: true)) == UiAction.None &&
                !reviewUi.IsRunHistoryDetailOpen &&
                reviewUi.HandleRunHistory(Pointer(790, 543, leftPressed: true)) == UiAction.None &&
                reviewUi.HandleRunHistory(Pointer(790, 543, leftPressed: true)) == UiAction.None,
            "History exposes record actions only while at least one run is available.", assertions);
        scenes.Add(Capture("27-history-empty.png", reviewUi, GameState.RunHistory, null));

        HideAndDisableActivation();
        VerifyMenuHeadingMeasurements(assertions);
        Require(!IsVerifierForeground(), "The visual verifier never owns foreground input focus.", assertions);
        var manifest = new
        {
            generatedAtUtc = DateTime.UtcNow,
            renderWidth = GameConstants.RenderWidth,
            renderHeight = GameConstants.RenderHeight,
            foregroundInputCaptured = false,
            changedGhostPixels,
            changedAutoMarkerPixels,
            assertions,
            scenes
        };
        File.WriteAllText(Path.Combine(_outputDirectory, "verification-report.json"),
            JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"UI verification passed: {scenes.Count} scenes, {assertions.Count} assertions.");
        Console.WriteLine(_outputDirectory);
        _complete = true;
        Exit();
    }

    protected override void Update(GameTime gameTime)
    {
        if (_complete) Exit();
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        // Review scenes are rendered explicitly in LoadContent, so the hidden
        // helper never needs to present a normal backbuffer frame.
        base.Draw(gameTime);
    }

    private static bool MatchesOptionFrame(IReadOnlyList<Color> pixels, Rectangle card, bool selected, bool hovered)
    {
        var thickness = selected ? 2 : 1;
        var color = selected || hovered ? ColorPalette.Cyan : ColorPalette.CardOutline;
        var edges = new[]
        {
            new Rectangle(card.Center.X - 2, card.Top, 4, thickness),
            new Rectangle(card.Center.X - 2, card.Bottom - thickness, 4, thickness),
            new Rectangle(card.Left, card.Center.Y - 2, thickness, 4),
            new Rectangle(card.Right - thickness, card.Center.Y - 2, thickness, 4)
        };
        var corners = new[]
        {
            new Rectangle(card.Left + 2, card.Top - 1, 4, 1), new Rectangle(card.Right - 6, card.Top - 1, 4, 1),
            new Rectangle(card.Left + 2, card.Bottom, 4, 1), new Rectangle(card.Right - 6, card.Bottom, 4, 1)
        };
        return edges.All(edge => CountColorPixels(pixels, edge, color) ==
                edge.Width * edge.Height * GameConstants.RenderScale * GameConstants.RenderScale) &&
            corners.All(corner => (CountColorPixels(pixels, corner, ColorPalette.Cyan) > 0) == (selected || hovered)) &&
            CountColorPixels(pixels, new Rectangle(card.Center.X - 2, card.Bottom - 3, 4, 1), ColorPalette.Cyan) == 0;
    }

    private static bool MatchesTowerCardRows(IReadOnlyList<Color> pixels)
    {
        for (var row = 0; row < 5; row++)
        {
            var top = 228 + row * 44;
            // Sample the clear strip between the text and the keycap on each right-hand card.
            var card = new Rectangle(1244, top, 1, 39);
            var gap = new Rectangle(card.X, card.Bottom, 1, 5);
            if (CountColorPixels(pixels, card, ColorPalette.PanelAlt) != card.Height * GameConstants.RenderScale * GameConstants.RenderScale ||
                CountColorPixels(pixels, gap, ColorPalette.PanelAlt) != 0) return false;
            var scan = (top + 37) * GameConstants.RenderScale * GameConstants.RenderWidth;
            foreach (var left in new[] { 972, 1124 })
            {
                var right = left + 144;
                if (pixels[scan + (left - 1) * GameConstants.RenderScale] == pixels[scan + left * GameConstants.RenderScale] ||
                    pixels[scan + (right - 1) * GameConstants.RenderScale] == pixels[scan + right * GameConstants.RenderScale]) return false;
            }
        }
        return true;
    }

    private void VerifyEntrenchedRosterAfterHistory(UIManager ui, GameContent content, SpriteFont font, SpriteFont display,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var back = Pointer(0, 0) with { EscapePressed = true };
        Require(ui.HandleRunHistory(back) == UiAction.None && ui.HandleRunHistory(back) == UiAction.CloseRunHistory,
            "Final Layout returns through its run report and History to the menu.", assertions);
        var newGame = ui.MainMenuActionBounds(UiAction.OpenSoloSetup).Center;
        Require(ui.HandleMainMenu(Pointer(newGame.X, newGame.Y, true)) == UiAction.OpenSoloSetup,
            "A solo game can be started after leaving History.", assertions);
        ui.PrepareGameSetup(false);
        var cinderworks = UIManager.SetupCardRectangle(0, 0, content.Maps.Count).Center;
        var medium = UIManager.SetupCardRectangle(1, 1, content.Difficulties.Count).Center;
        var entrenched = UIManager.SetupCardRectangle(2, 2, content.Challenges.Count).Center;
        ui.HandleGameSetup(Pointer(cinderworks.X, cinderworks.Y, true));
        ui.HandleGameSetup(Pointer(medium.X, medium.Y, true));
        ui.HandleGameSetup(Pointer(entrenched.X, entrenched.Y, true));
        Require(ui.HandleGameSetup(Pointer(560, 609, true)) == UiAction.Play &&
                ui.SelectedMapId == "foundry_loop" && ui.SelectedDifficultyId == "normal" && ui.SelectedChallengeId == "no_reserves",
            "Solo setup launches Cinderworks, Medium, Entrenched.", assertions);
        var started = new GameSession(content, ui.SelectedMapId, ui.SelectedDifficultyId, ui.SelectedChallengeId);
        Require(MatchesTowerCardRows(RenderPixels(ui, GameState.Playing, started)),
            "The first live Entrenched frame after Final Layout preserves every tower card's position and size.", assertions);

        var freshUi = new UIManager(font, display);
        var standard = new GameSession(content, "foundry_loop", "normal", "standard");
        Require(MatchesTowerCardRows(RenderPixels(freshUi, GameState.Playing, standard)) &&
                MatchesTowerCardRows(RenderPixels(freshUi, GameState.Playing, started)),
            "Direct Standard and Entrenched starts share the same tower card positions, widths and heights.", assertions);

        ui.HandleGameplayInput(Pointer(1042, 269, true), started);
        Require(started.PlacementTowerId is null, "The gap below the first Entrenched tower card ignores clicks.", assertions);
        ui.HandleGameplayInput(Pointer(1042, 335, true), started);
        Require(started.PlacementTowerId == "ember_coil", "Clicking the third live row selects Ember Coil.", assertions);
        started.HandleWorldInput(Pointer(175, 193, true));
        ui.HandleGameplayInput(Pointer(175, 193), started);
        Require(started.SelectedTower?.Definition.Id == "ember_coil" && started.Towers.Count == 1,
            "The new Entrenched field supports placing and inspecting the selected Ember Coil.", assertions);
        var commands = new List<GameCommand>();
        foreach (var point in new[] { new Point(1120, 112), new Point(1120, 146), new Point(1081, 180), new Point(1232, 180) })
            ui.HandleGameplayInput(Pointer(point.X, point.Y, true), started, commands.Add);
        Require(commands.Count == 0 && started.SelectedTower?.Definition.Id == "ember_coil" &&
                started.TacticalPlacement == TacticalPlacementKind.None && started.PlacementTowerId is null,
            "Clicking the disabled Entrenched slots keeps the current tower selected and sends no commands.", assertions);
        ui.HandleGameplayInput(Pointer(175, 193), started);
        scenes.Add(Capture("14a-cinderworks-entrenched-after-history.png", ui, GameState.Playing, started));
    }

    private void VerifyArchiveTowerHover(GameContent content, SpriteFont font, SpriteFont display,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var source = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId, ChallengeCatalog.DefaultId);
        source.Economy.AddCredits(2_000);
        var frostPositions = new[] { new Point(190, 175), new Point(495, 200), new Point(650, 465) };
        var needle = new Point(230, 175);
        Require(frostPositions.All(point => source.TryPlaceTower("frost_spire", point.ToVector2())) &&
                source.TryPlaceTower("needle_turret", needle.ToVector2()) &&
                source.TryPlaceTower("ember_coil", new Vector2(245, 380)),
            "The archive hover scene contains three Frost Spires, a neighboring Needle Turret and an Ember Coil.", assertions);
        var record = RunHistoryEntry.FromSession(source);
        var inspection = record.CreateInspectionSession(content);
        var ui = new UIManager(font, display);
        ui.ConfigureRunHistory([record]);
        inspection.HandleInspectionInput(Pointer(245, 380, true));
        var selected = inspection.SelectedTower;
        var gap = Pointer(1120, 247);
        var frostCard = Pointer(1190, 247);
        var field = new Rectangle(0, GameConstants.TopBarHeight, GameConstants.MapWidth, GameConstants.LogicalHeight - GameConstants.TopBarHeight);
        var before = Inspect(gap);
        var highlighted = Inspect(frostCard);
        foreach (var position in frostPositions)
            Require(CountChangedPixels(before, highlighted, new Rectangle(position.X - 28, position.Y - 35, 56, 63)) > 40,
                $"Hovering Frost Spire marks the archived tower at {position.X}, {position.Y}.", assertions);
        Require(CountChangedPixels(before, highlighted, new Rectangle(needle.X - 8, needle.Y - 35, 38, 65)) == 0 &&
                CountChangedPixels(before, highlighted, new Rectangle(972, 474, 296, 195)) == 0 &&
                selected?.Definition.Id == "ember_coil" && inspection.SelectedTower == selected,
            "Archive highlighting preserves the neighboring tower art, the selected tower and its Intel.", assertions);
        scenes.Add(Capture("14b-archive-roster-hover.png", ui, GameState.RunHistoryField, inspection));
        var needleHighlight = Inspect(Pointer(1042, 247));
        Require(CountChangedPixels(before, needleHighlight, new Rectangle(needle.X - 27, needle.Y - 30, 54, 58)) > 40 &&
                CountChangedPixels(before, needleHighlight, new Rectangle(465, 165, 60, 63)) == 0,
            "Moving to the Needle Turret card switches the highlighted type.", assertions);
        Require(CountChangedPixels(before, Inspect(Pointer(1042, 291)), field) == 0 &&
                CountChangedPixels(before, Inspect(gap), field) == 0 &&
                CountChangedPixels(before, Inspect(frostCard with { IsMouseOverLogicalCanvas = false }), field) == 0,
            "A zero-placement card, the gap between cards, and an off-canvas pointer leave the archived map clear.", assertions);
        ui.HandleGameplayInput(gap, source);
        var live = RenderPixels(ui, GameState.Playing, source);
        ui.HandleGameplayInput(frostCard, source);
        Require(CountChangedPixels(live, RenderPixels(ui, GameState.Playing, source), field) == 0,
            "Hovering a purchase card in live gameplay leaves tower artwork unchanged.", assertions);

        Color[] Inspect(InputSnapshot input)
        {
            ui.HandleRunHistoryFieldInput(input);
            inspection.HandleInspectionInput(input);
            return RenderPixels(ui, GameState.RunHistoryField, inspection);
        }
    }

    private void VerifySetupSummaries(GameContent content, SpriteFont font, SpriteFont display,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var ui = new UIManager(font, display);
        ui.ConfigureMaps(content.Maps.Values);
        ui.ConfigureDifficulties(content.Difficulties.Values);
        ui.ConfigureChallenges(content.Challenges.Values);
        ui.PrepareGameSetup(false);
        var map = UIManager.SetupCardRectangle(0, 1, content.Maps.Count).Center;
        ui.HandleGameSetup(Pointer(map.X, map.Y, leftPressed: true));
        var summary = new Rectangle(170, 545, 940, 31);
        var selected = ui.SetupSummary;
        var initial = RenderPixels(ui, GameState.GameSetup, null);
        Require(ui.SelectedMapId == "crosswind_basin" && selected.Name is null &&
                selected.Description.Contains("12 lives") && selected.Description.Contains("Full arsenal.") &&
                CountColorPixels(initial, summary, ColorPalette.Paper) > 30 &&
                CountColorPixels(initial, summary, ColorPalette.Cyan) == 0,
            "The setup rules stay visible above Start with the pointer over the map.", assertions);
        foreach (var row in new[] { 1, 2 })
        {
            var y = UIManager.SetupCardRectangle(row - 1, 0, 1).Bottom;
            var card = UIManager.SetupCardRectangle(row, row == 1 ? 1 : 0,
                row == 1 ? content.Difficulties.Count : content.Challenges.Count);
            var ink = Enumerable.Range(y, card.Top - y).Where(line =>
                CountColorPixels(initial, new Rectangle(560, line, 160, 1), ColorPalette.Paper) > 0).ToArray();
            Require(ink.Length > 8 && Math.Abs((ink[0] - y) - (card.Top - 1 - ink[^1])) <= 1,
                $"Setup section heading {row} is centered in the gap between rows.", assertions);
            Require(CountColorPixels(initial, new Rectangle(card.Left + 12, card.Center.Y - 10, 20, 20), ColorPalette.Cyan) > 20,
                $"Selected setup row {row} shows a check inside the option.", assertions);
        }
        scenes.Add(Capture("00e-setup-rainline.png", ui, GameState.GameSetup, null));
        CheckRow(1, [
            ("easy", "20 lives"), ("normal", "12 lives"), ("hard", "6 lives"), ("bastion", "1 life")
        ]);
        CheckRow(2, [
            ("standard", "Full arsenal."),
            ("core_six", "Six core tower types only."),
            ("no_reserves", "No Plates, Forge, manual Protocols, or selling."),
            ("close_quarters", "Enemies boost their allies and disrupt your towers."),
            ("sandbox_lab", "Unlimited resources. Spawn enemies and test defenses.")
        ]);

        ui.HandleGameSetup(Pointer(0, 0) with { IsMouseOverLogicalCanvas = false });
        Require(ui.SetupSummary == selected && ui.SelectedDifficultyId == "normal" && ui.SelectedChallengeId == "standard",
            "Leaving setup options restores the selected rules without committing a preview.", assertions);
        var core = UIManager.SetupCardRectangle(2, 1, content.Challenges.Count).Center;
        ui.HandleGameSetup(Pointer(core.X, core.Y, leftPressed: true));
        ui.HandleGameSetup(Pointer(0, 0));
        Require(ui.SetupSummary.Description.Contains("Six core tower types only.") && ui.SetupSummary.Description.Contains("12 lives"),
            "Choosing a mode updates the persistent rules.", assertions);
        ui.PrepareGameSetup(true);
        var coOpModes = content.Challenges.Values.Count(mode => !mode.IsSandbox);
        var gauntlet = UIManager.SetupCardRectangle(2, coOpModes - 1, coOpModes).Center;
        ui.HandleGameSetup(Pointer(gauntlet.X, gauntlet.Y));
        Require(ui.SetupSummary.Description.Contains("Enemies boost their allies and disrupt your towers."),
            "The host setup previews the last supported mode.", assertions);
        scenes.Add(Capture("00e-setup-host-summary.png", ui, GameState.GameSetup, null));

        void CheckRow(int row, (string Id, string Description)[] options)
        {
            for (var i = 0; i < options.Length; i++)
            {
                var card = UIManager.SetupCardRectangle(row, i, options.Length);
                var check = new Rectangle(card.X + 12, card.Center.Y - 10, 20, 20);
                var committed = row == 1 ? i == 1 : i == 0;
                Require((CountColorPixels(initial, check, ColorPalette.Cyan) > 0) == committed,
                    $"Only a committed choice gets a check at {options[i].Id}.", assertions);
                ui.HandleGameSetup(Pointer(card.Center.X, card.Center.Y));
                var (name, description) = ui.SetupSummary;
                var preview = RenderPixels(ui, GameState.GameSetup, null);
                var nameWidth = display.MeasureString(name ?? "").X * UiTypography.DisplayRasterScale * .70f;
                var detailWidth = font.MeasureString($"  ·  {description}").X * .65f;
                Require((nameWidth + detailWidth) * GameConstants.FontDrawScale < summary.Width,
                    $"The {options[i].Id} preview fits the summary band at full size.", assertions);
                Require(!string.IsNullOrEmpty(name) && description.Contains(options[i].Description) &&
                        ui.TooltipBounds is null && CountColorPixels(preview, summary, ColorPalette.Cyan) > 20 &&
                        CountColorPixels(preview, summary, ColorPalette.Paper) > 30,
                    $"Hovering {options[i].Id} emphasizes the name in cyan and keeps the rule in white.", assertions);
                scenes.Add(Capture($"00e-setup-summary-{options[i].Id}.png", ui, GameState.GameSetup, null));
            }
        }
    }

    private static void ConfigureUi(UIManager ui, GameContent content)
    {
        ui.ConfigureReleaseNotes(content.ReleaseNotes);
        ui.ConfigureMaps(content.Maps.Values);
        ui.ConfigureDifficulties(content.Difficulties.Values);
        ui.ConfigureChallenges(content.Challenges.Values);
        ui.ConfigureTowerNames(content.Towers.Values);
        ui.ConfigureMainMenuBattle(content, randomSeed: 27182);
        ui.SetSaveState(false);
    }

    private static void AssertEveryAuthoredTowerStatSheetFits(SpriteFont font, GameContent content,
        ICollection<string> assertions)
    {
        var overflows = new List<string>();
        var sheetsChecked = 0;
        foreach (var definition in content.Towers.Values)
        {
            var sheets = AuthoredTowerStatSheets(definition).ToArray();
            foreach (var (sheetName, stats) in sheets)
            {
                sheetsChecked++;
                var columns = UIManager.TowerStatGridColumns(stats.Count);
                var cellWidth = 282f / columns - 6f;
                foreach (var stat in stats)
                {
                    CheckText(TowerInfo.ComparisonStatLabelText(stat), "label");
                    CheckText(TowerInfo.ComparisonStatValueText(stat), "value");
                }

                var rows = (stats.Count + columns - 1) / columns;
                var valueOffset = stats.Count > 6 ? 10 : 12;
                var lastValueTop = 548 + Math.Max(0, rows - 1) * UIManager.TowerStatGridRowHeight(stats.Count) + valueOffset;
                var valueHeight = font.LineSpacing * UIManager.TowerStatGridValueScale(stats.Count) * GameConstants.FontDrawScale;
                if (lastValueTop + valueHeight > 622)
                    overflows.Add($"{definition.Id}/{sheetName}: vertical stat grid ends at {lastValueTop + valueHeight:0.#}");

                void CheckText(string text, string kind)
                {
                    // DrawFittedText bottoms out at this scale. Anything wider
                    // would be ellipsized, which is forbidden for stat labels
                    // and especially for complete old-to-new comparisons.
                    var minimumWidth = font.MeasureString(text).X * UIManager.TowerStatGridMinimumScale * GameConstants.FontDrawScale;
                    if (minimumWidth > cellWidth + 0.01f)
                        overflows.Add($"{definition.Id}/{sheetName} {kind} '{text}' needs {minimumWidth:0.#}/{cellWidth:0.#} px");
                }
            }
        }

        Require(overflows.Count == 0,
            $"All {sheetsChecked} authored current/upgrade stat sheets fit without clipping or ellipsis" +
            (overflows.Count == 0 ? "." : $": {string.Join("; ", overflows.Take(8))}"), assertions);
    }

    private static IEnumerable<(string Name, IReadOnlyList<TowerStatDisplay> Stats)> AuthoredTowerStatSheets(
        TowerDefinition definition)
    {
        var baseLevel = definition.Levels[0];
        yield return ("base-current", TowerInfo.ComparisonStats(definition, baseLevel));

        if (definition.Tier2Doctrines.Count > 0)
        {
            var authoredTierTwo = definition.Levels[Math.Min(1, definition.Levels.Count - 1)];
            foreach (var doctrine in definition.Tier2Doctrines)
            {
                var tierTwo = authoredTierTwo.WithDoctrine(doctrine);
                yield return ($"{doctrine.Id}-preview", TowerInfo.ComparisonStats(definition, baseLevel, tierTwo));
                yield return ($"{doctrine.Id}-current", TowerInfo.ComparisonStats(definition, tierTwo));
                foreach (var specialization in definition.Specializations)
                {
                    var final = specialization.Level.WithDoctrine(doctrine);
                    yield return ($"{doctrine.Id}-{specialization.Id}-preview", TowerInfo.ComparisonStats(definition, tierTwo, final));
                    yield return ($"{doctrine.Id}-{specialization.Id}-current", TowerInfo.ComparisonStats(definition, final));
                    yield return ($"{doctrine.Id}-{specialization.Id}-fully-boosted",
                        TowerInfo.ComparisonStats(definition, final, null,
                            new TowerBuff(0.35f, 0.22f), new MapPowerBuff(0.18f, 0.22f, 0.18f, 2f), definition.Protocol));
                }
            }
            yield break;
        }

        for (var index = 0; index < definition.Levels.Count; index++)
        {
            var current = definition.Levels[index];
            yield return ($"level-{index + 1}-current", TowerInfo.ComparisonStats(definition, current));
            if (index + 1 < definition.Levels.Count)
                yield return ($"level-{index + 2}-preview", TowerInfo.ComparisonStats(definition, current, definition.Levels[index + 1]));
        }
    }

    private static void AssertEveryAuthoredTowerIntelLabelFits(SpriteFont font, GameContent content,
        ICollection<string> assertions)
    {
        var overflows = new List<string>();
        var labelsChecked = 0;
        foreach (var owner in new[] { "PLACED P1", "PLACED P2" })
            Check("co-op", owner, UIManager.TowerHeaderAction.Width, .60f);
        foreach (var definition in content.Towers.Values)
        {
            Check(definition.Id, definition.DisplayName, 80, UIManager.TowerStatGridMinimumScale);
            Check(definition.Id, TowerInfo.PriceAndRole(definition), 92, .36f);
            Check(definition.Id, definition.DisplayName, 228, UIManager.TowerStatGridMinimumScale);
            Check(definition.Id, definition.DisplayName, 150, UIManager.TowerStatGridMinimumScale);
            Check(definition.Id, TowerInfo.PriceAndRole(definition),
                228, UIManager.TowerStatGridMinimumScale);
            Check(definition.Id, TowerInfo.ProtocolTimingCompact(definition.Protocol), 280,
                UIManager.TowerStatGridMinimumScale);
            Check(definition.Id, $"AUTO  {TowerInfo.ProtocolAutoTriggerCompact(definition.Protocol)}", 268,
                UIManager.TowerStatGridMinimumScale);
            foreach (var bonusRow in TowerInfo.ProtocolBonusRows(definition.Protocol))
                Check(definition.Id, bonusRow, 268, UIManager.TowerStatGridMinimumScale);
            Check(definition.Id, $"PROTOCOL AUTO  {definition.Protocol.DisplayName.ToUpperInvariant()}  |  READY",
                280, UIManager.TowerStatGridMinimumScale);
            Check(definition.Id, TowerInfo.ProtocolEffectSummary(definition.Protocol, false), 268,
                UIManager.TowerStatGridMinimumScale);

            foreach (var node in content.Maps.Values.SelectMany(map => map.PowerNodes))
            {
                Check(definition.Id, TowerInfo.ActiveBoostSources(default, new[] { node }),
                    280, UIManager.TowerStatGridMinimumScale);
                Check(definition.Id,
                    TowerInfo.ActiveBoostSources(new TowerBuff(0.15f, 0.10f), new[] { node }),
                    280, UIManager.TowerStatGridMinimumScale);
            }

            foreach (var doctrine in definition.Tier2Doctrines)
            {
                Check(definition.Id, $"PREVIEW {doctrine.DisplayName.ToUpperInvariant()}", 280,
                    UIManager.TowerStatGridMinimumScale);
                Check(definition.Id, $"{doctrine.DisplayName.ToUpperInvariant()} {doctrine.UpgradeCost}", 180, 0.38f);
                var doctrineTower = new TowerInstance(1, definition, Vector2.Zero, 2);
                if (doctrineTower.TryChooseDoctrine(doctrine.Id))
                    Check(definition.Id, TowerInfo.ProgressionLabel(doctrineTower),
                        UIManager.TowerProgressionWidth, UIManager.TowerProgressionScale);

                foreach (var specialization in definition.Specializations)
                {
                    Check(definition.Id, $"PREVIEW {specialization.DisplayName.ToUpperInvariant()}", 280,
                        UIManager.TowerStatGridMinimumScale);
                    Check(definition.Id, $"{specialization.DisplayName.ToUpperInvariant()} {specialization.UpgradeCost}", 180, 0.38f);
                    var finalTower = new TowerInstance(1, definition, Vector2.Zero, 2);
                    if (finalTower.TryChooseDoctrine(doctrine.Id) && finalTower.TrySpecialize(specialization.Id))
                        Check(definition.Id, TowerInfo.ProgressionLabel(finalTower),
                            UIManager.TowerProgressionWidth, UIManager.TowerProgressionScale);
                }
            }

        }


        var plate = content.Tactics.EmergencyDefense;
        Check(plate.Id, plate.DisplayName, 236, UIManager.TowerStatGridMinimumScale);
        Check(plate.Id, TacticalInfo.PlatePurchaseExplanation, 280, .58f);
        Check(plate.Id, TacticalInfo.PlateForgeExplanation, 280, .58f);
        var forge = content.Tactics.Generator;
        Check(forge.Id, forge.DisplayName, 236, UIManager.TowerStatGridMinimumScale);
        Check(forge.Id, TacticalInfo.ForgeProductionExplanation, 280, .52f);
        CheckStatCells(forge.Id, TacticalInfo.ForgeStats(forge.Levels[0]));
        for (var index = 0; index < forge.Levels.Count; index++)
        {
            var level = forge.Levels[index];
            CheckStatCells(plate.Id, TacticalInfo.PlateStats(plate, level.DefenseDamageBonus));
            CheckStatCells(forge.Id, TacticalInfo.ForgeStats(level));
            if (index + 1 < forge.Levels.Count)
                CheckStatCells(forge.Id, TacticalInfo.ForgeStats(level, preview: forge.Levels[index + 1]));
        }

        foreach (var node in content.Maps.Values.SelectMany(map => map.PowerNodes))
        {
            Check(node.Id, node.DisplayName, 236, UIManager.TowerStatGridMinimumScale);
            var bonus = node.AttackSpeedBonus > 0 ? $"RATE +{node.AttackSpeedBonus:P0}" :
                node.RangeBonus > 0 ? $"RANGE +{node.RangeBonus:P0}" :
                node.DamageBonus > 0 ? $"DAMAGE +{node.DamageBonus:P0}" :
                $"PIERCE +{node.ArmorPierceBonus:0}";
            Check(node.Id, bonus, 280, 0.68f);
            Check(node.Id, $"RADIUS {node.Radius:0}", 280, 0.56f);
        }

        Require(overflows.Count == 0,
            $"All {labelsChecked} authored Tower Intel headers, protocol rows, and upgrade controls fit without ellipsis" +
            (overflows.Count == 0 ? "." : $": {string.Join("; ", overflows.Take(8))}"), assertions);
        return;

        void CheckStatCells(string owner, IReadOnlyList<TowerStatDisplay> stats)
        {
            var width = 282f / UIManager.TowerStatGridColumns(stats.Count) - 6f;
            foreach (var stat in stats)
            {
                Check(owner, TowerInfo.ComparisonStatLabelText(stat), width, UIManager.TowerStatGridMinimumScale);
                Check(owner, TowerInfo.ComparisonStatValueText(stat), width, UIManager.TowerStatGridMinimumScale);
            }
        }

        void Check(string owner, string value, float maximumWidth, float minimumScale)
        {
            labelsChecked++;
            var width = font.MeasureString(value).X * minimumScale * GameConstants.FontDrawScale;
            if (width > maximumWidth + 0.01f)
                overflows.Add($"{owner} '{value}' needs {width:0.#}/{maximumWidth:0.#} px");
        }
    }

    private void AssertCombatFeedClipping(GameContent content, ICollection<string> assertions,
        ICollection<VisualVerificationScene> scenes)
    {
        var session = new GameSession(content, "foundry_loop", DifficultyCatalog.DefaultId);
        session.SpawnEnemy("t5_regenerator", 1, 1);
        session.Enemies[0].SetSandboxPathDistance(350, session.Map.Path);
        var center = session.Enemies[0].Position.ToPoint();
        var bounds = new Rectangle(center.X - 42, center.Y - 50, 84, 55);
        foreach (var scale in new[] { 2, 3 })
        {
            HideAndDisableActivation();
            using var target = new RenderTarget2D(GraphicsDevice, 720, 480,
                false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            GraphicsDevice.SetRenderTarget(target);
            GraphicsDevice.Clear(ColorPalette.Canvas);
            var transform = Matrix.CreateTranslation(-bounds.X + 24, -bounds.Y + 24, 0) * Matrix.CreateScale(scale);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                null, null, null, transform);
            _primitives.DrawClipped(_batch, bounds, transform,
                () => _renderer.DrawCombatShowcase(_batch, _primitives, session));
            var marker = new Rectangle(bounds.Right + 8, bounds.Bottom + 8, 6, 6);
            _primitives.FillRect(_batch, marker, ColorPalette.Paper);
            _batch.End();
            GraphicsDevice.SetRenderTarget(null);
            var pixels = new Color[target.Width * target.Height];
            target.GetData(pixels);
            var clip = new Rectangle(24 * scale, 24 * scale, bounds.Width * scale, bounds.Height * scale);
            var markerPixels = new Rectangle((24 + bounds.Width + 8) * scale,
                (24 + bounds.Height + 8) * scale, 6 * scale, 6 * scale);
            var escapedPixels = 0;
            var visiblePixels = 0;
            for (var y = 0; y < target.Height; y++)
            for (var x = 0; x < target.Width; x++)
            {
                if (pixels[y * target.Width + x] == ColorPalette.Canvas) continue;
                if (clip.Contains(x, y)) visiblePixels++;
                else if (!markerPixels.Contains(x, y)) escapedPixels++;
            }
            Require(escapedPixels == 0 && visiblePixels > 200,
                $"A Regenerator crossing the feed edge and its regeneration ring are clipped at {scale}x with a translated viewport.", assertions);
            Require(pixels[markerPixels.Center.Y * target.Width + markerPixels.Center.X] == ColorPalette.Paper,
                $"Feed clipping restores subsequent UI drawing outside the feed at {scale}x.", assertions);
            var fileName = $"00h-menu-feed-clipping-{scale}x.png";
            var path = Path.Combine(_outputDirectory, fileName);
            using (var stream = File.Create(path)) target.SaveAsPng(stream, target.Width, target.Height);
            scenes.Add(new VisualVerificationScene(fileName, target.Width, target.Height,
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), visiblePixels));
        }
    }

    private VisualVerificationScene CaptureTowerMountGallery(GameContent content, SpriteFont font)
    {
        var towers = content.Towers.Values.ToArray();
        var decks = new[] { ColorPalette.Cinderworks.Deck, ColorPalette.Rainline.Deck,
            ColorPalette.Nullspace.Deck, ColorPalette.Helix.Deck };
        var angles = new[] { -MathHelper.PiOver2, 0, MathHelper.Pi * .75f };
        var headings = new[] { "UP / 2.4x", "RIGHT / 2.4x", "DIAGONAL / 2.4x" };
        using var target = new RenderTarget2D(GraphicsDevice, 1600, 1200,
            false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        GraphicsDevice.SetRenderTarget(target);
        GraphicsDevice.Clear(ColorPalette.Canvas);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
        Label("TOWER MOUNTS", new Vector2(24, 16), 1.05f);
        Label("Fixed base and light direction across aim, scale, opacity, and effects", new Vector2(370, 21), .7f);
        for (var index = 0; index < towers.Length; index++)
        {
            var x = 24 + index % 2 * 788;
            var y = 68 + index / 2 * 224;
            _primitives.FillRect(_batch, new Rectangle(x, y, 764, 212), decks[index % decks.Length]);
            Label(towers[index].DisplayName, new Vector2(x + 16, y + 10), .8f);
            for (var heading = 0; heading < headings.Length; heading++)
                Label(headings[heading], new Vector2(x + 37 + heading * 174, y + 46), .48f);
            _primitives.Line(_batch, new Vector2(x + 550, y + 44), new Vector2(x + 550, y + 198), ColorPalette.Metal);
            Label("FIELD / 1x", new Vector2(x + 570, y + 49), .44f);
            Label("UI / 10px", new Vector2(x + 668, y + 49), .44f);
            Label("GHOST / 50%", new Vector2(x + 568, y + 131), .4f);
            Label("REDUCED", new Vector2(x + 669, y + 131), .44f);
        }
        _batch.End();
        for (var index = 0; index < towers.Length; index++)
        {
            var tower = towers[index];
            var x = 24 + index % 2 * 788;
            var y = 68 + index / 2 * 224;
            for (var heading = 0; heading < angles.Length; heading++)
                Sample(new Vector2(x + 92 + heading * 174, y + 134), tower.Visual.Radius, 2.4f,
                    angles[heading], 1, true);
            Sample(new Vector2(x + 601, y + 98), tower.Visual.Radius, 1, -.4f, 1, true);
            Sample(new Vector2(x + 705, y + 98), 10, 1, -.4f, 1, true);
            Sample(new Vector2(x + 601, y + 172), tower.Visual.Radius, 1, -.4f, .5f, true);
            Sample(new Vector2(x + 705, y + 172), tower.Visual.Radius, 1, -.4f, 1, false);

            void Sample(Vector2 at, float radius, float scale, float angle, float opacity, bool lights)
            {
                var transform = Matrix.CreateScale(scale) * Matrix.CreateTranslation(at.X, at.Y, 0);
                _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    null, null, null, transform);
                NightGridArt.Tower(_batch, _primitives, Vector2.Zero, radius, tower.Id,
                    angle: angle, time: lights ? .23f : 0, opacity: opacity, lights: lights);
                _batch.End();
            }
        }
        GraphicsDevice.SetRenderTarget(null);
        const string fileName = "32-tower-mounts.png";
        var path = Path.Combine(_outputDirectory, fileName);
        using (var stream = File.Create(path)) target.SaveAsPng(stream, target.Width, target.Height);
        var pixels = new Color[target.Width * target.Height];
        target.GetData(pixels);
        return new VisualVerificationScene(fileName, target.Width, target.Height,
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), pixels.Count(pixel => pixel != ColorPalette.Canvas));

        void Label(string text, Vector2 at, float scale) => _batch.DrawString(font, text, at, ColorPalette.Paper,
            0, Vector2.Zero, scale * GameConstants.FontDrawScale, SpriteEffects.None, 0);
    }

    private void AssertTowerProtocolPresentation(GameContent content, SpriteFont font,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var towers = content.Towers.Values.ToArray();
        const float firstPhase = .23f;
        const float secondPhase = .91f;
        foreach (var tower in towers)
        {
            var first = SignaturePixels(firstPhase, false);
            var second = SignaturePixels(secondPhase, false);
            var quiet = SignaturePixels(firstPhase, true);
            Require(first.Count(pixel => pixel != ColorPalette.Canvas) > 120 &&
                    quiet.Count(pixel => pixel != ColorPalette.Canvas) > 120,
                $"{tower.Id}: the active protocol remains visibly marked with full and Reduced Effects.", assertions);
            Require(first.Zip(second, (a, b) => a != b).Count(changed => changed) > 40,
                $"{tower.Id}: the active protocol signature animates between presentation phases.", assertions);
            Require(quiet.SequenceEqual(SignaturePixels(secondPhase, true)),
                $"{tower.Id}: Reduced Effects keeps the active protocol signature stable over time.", assertions);

            Color[] SignaturePixels(float time, bool reduced)
            {
                using var target = new RenderTarget2D(GraphicsDevice, 480, 480,
                    false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
                GraphicsDevice.SetRenderTarget(target);
                GraphicsDevice.Clear(ColorPalette.Canvas);
                _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    null, null, null, Matrix.CreateScale(4));
                TowerProtocolArt.Draw(_batch, _primitives, new Vector2(60), tower.Visual.Radius,
                    tower.Id, time, reduced);
                _batch.End();
                GraphicsDevice.SetRenderTarget(null);
                var pixels = new Color[target.Width * target.Height];
                target.GetData(pixels);
                return pixels;
            }
        }

        var decks = new[] { ColorPalette.Cinderworks.Deck, ColorPalette.Rainline.Deck,
            ColorPalette.Nullspace.Deck, ColorPalette.Helix.Deck };
        var angles = new[] { -MathHelper.PiOver2, 0, MathHelper.Pi * .75f };
        var headings = new[] { "IDLE / T3", "ACTIVE / A", "ACTIVE / B", "APEX / ACTIVE", "REDUCED / ACTIVE" };
        using var gallery = new RenderTarget2D(GraphicsDevice, 1800, 1830,
            false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        GraphicsDevice.SetRenderTarget(gallery);
        GraphicsDevice.Clear(ColorPalette.Canvas);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
        Label("TOWER PROTOCOLS", new Vector2(24, 16), 1.05f);
        Label("1.7x detail above / field scale below", new Vector2(450, 23), .7f);
        for (var index = 0; index < towers.Length; index++)
        {
            var x = 24 + index % 2 * 888;
            var y = 76 + index / 2 * 350;
            _primitives.FillRect(_batch, new Rectangle(x, y, 864, 338), decks[index % decks.Length]);
            Label(towers[index].DisplayName, new Vector2(x + 16, y + 10), .8f);
            for (var column = 0; column < headings.Length; column++)
            {
                var textScale = column >= 3 ? .4f : .5f;
                var at = new Vector2(x + Column(column), y + 46);
                at.X -= font.MeasureString(headings[column]).X * textScale * GameConstants.FontDrawScale * .5f;
                Label(headings[column], at, textScale);
            }
            _primitives.Line(_batch, new Vector2(x + 657, y + 46), new Vector2(x + 657, y + 322), ColorPalette.Metal);
        }
        _batch.End();
        for (var index = 0; index < towers.Length; index++)
        {
            var tower = towers[index];
            var x = 24 + index % 2 * 888;
            var y = 76 + index / 2 * 350;
            var angle = angles[index % angles.Length];
            for (var column = 0; column < headings.Length; column++)
            {
                Sample(new Vector2(x + Column(column), y + 150), 1.7f, column);
                Sample(new Vector2(x + Column(column), y + 282), 1, column);
            }

            void Sample(Vector2 at, float scale, int column)
            {
                var reduced = column == 4;
                var time = column == 2 ? secondPhase : firstPhase;
                var transform = Matrix.CreateScale(scale) * Matrix.CreateTranslation(at.X, at.Y, 0);
                _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    null, null, null, transform);
                if (column > 0)
                    TowerProtocolArt.DrawEnvelope(_batch, _primitives, Vector2.Zero, tower.Visual.Radius,
                        tower.Id, 3, column >= 3, time, reduced);
                NightGridArt.Tower(_batch, _primitives, Vector2.Zero, tower.Visual.Radius, tower.Id,
                    level: 3, angle: angle, time: reduced ? 0 : time, lights: !reduced, apex: column >= 3);
                if (column > 0)
                    TowerProtocolArt.Draw(_batch, _primitives, Vector2.Zero, tower.Visual.Radius,
                        tower.Id, 3, column >= 3, angle, time, reduced, envelope: false);
                _batch.End();
            }
        }
        GraphicsDevice.SetRenderTarget(null);
        const string fileName = "34-tower-protocols.png";
        var path = Path.Combine(_outputDirectory, fileName);
        using (var stream = File.Create(path)) gallery.SaveAsPng(stream, gallery.Width, gallery.Height);
        var galleryPixels = new Color[gallery.Width * gallery.Height];
        gallery.GetData(galleryPixels);
        scenes.Add(new VisualVerificationScene(fileName, gallery.Width, gallery.Height,
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))),
            galleryPixels.Count(pixel => pixel != ColorPalette.Canvas)));

        static float Column(int column) => column == 4 ? 758 : 82 + column * 160;
        void Label(string text, Vector2 at, float scale) => _batch.DrawString(font, text, at, ColorPalette.Paper,
            0, Vector2.Zero, scale * GameConstants.FontDrawScale, SpriteEffects.None, 0);
    }

    private VisualVerificationScene CaptureHealthBarGallery(SpriteFont font)
    {
        using var target = new RenderTarget2D(GraphicsDevice, 1680, 920,
            false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        GraphicsDevice.SetRenderTarget(target);
        GraphicsDevice.Clear(ColorPalette.Panel);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            null, null, null, Matrix.CreateScale(4));
        Label("HEALTH BARS / 4x DETAIL", new Vector2(8, 8));
        var ratios = new[] { 1f, .5f, .1f, 0f };
        var widths = new[] { 32, 48, 55, 70 };
        var captions = new[] { "FULL", "HALF", "LOW", "EMPTY" };
        for (var column = 0; column < ratios.Length; column++)
            Label(captions[column], new Vector2(110 + column * 80, 34));
        for (var row = 0; row < widths.Length; row++)
        {
            var y = 65 + row * 42;
            Label($"{widths[row]} PX", new Vector2(8, y - 2));
            for (var column = 0; column < ratios.Length; column++)
                _primitives.HealthBar(_batch, new Vector2(125 + column * 80, y), widths[row], ratios[column],
                    ColorPalette.Health(ratios[column]), ColorPalette.HealthTrack, ColorPalette.Ink);
        }
        _batch.End();
        GraphicsDevice.SetRenderTarget(null);
        const string fileName = "32-health-bar-states.png";
        var path = Path.Combine(_outputDirectory, fileName);
        using (var stream = File.Create(path)) target.SaveAsPng(stream, target.Width, target.Height);
        var pixels = new Color[target.Width * target.Height];
        target.GetData(pixels);
        return new VisualVerificationScene(fileName, target.Width, target.Height,
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), pixels.Count(pixel => pixel != ColorPalette.Panel));

        void Label(string text, Vector2 at) => _batch.DrawString(font, text, at, ColorPalette.Paper,
            0, Vector2.Zero, .32f * GameConstants.FontDrawScale, SpriteEffects.None, 0);
    }

    private void AssertProjectileIdentity(GameContent content, SpriteFont font,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var ids = new[] { "needle_turret", "watchtower", "shard_fan", "frost_spire", "ember_coil", "breaker_cannon", "siege_mortar" };
        var silhouettes = ids.Select(id => PixelsAt(id, 0, true)).ToArray();
        for (var index = 0; index < ids.Length; index++)
        {
            var illuminated = PixelsAt(ids[index], 0, false);
            var haloPixels = illuminated.Where((pixel, pixelIndex) => silhouettes[index][pixelIndex] == ColorPalette.Canvas &&
                pixel.R + pixel.G + pixel.B > ColorPalette.Canvas.R + ColorPalette.Canvas.G + ColorPalette.Canvas.B + 24).Count();
            Require(haloPixels > 140,
                $"{ids[index]}: full effects add a visible luminous halo beyond the core ({haloPixels} pixels).", assertions);
            Require(silhouettes[index].SequenceEqual(PixelsAt(ids[index], .37f, true)),
                $"{ids[index]}: Reduced Effects retains a stable projectile silhouette.", assertions);
            for (var other = 0; other < index; other++)
                Require(silhouettes[index].Zip(silhouettes[other], (a, b) =>
                        (a.R + a.G + a.B > 160) != (b.R + b.G + b.B > 160)).Count(changed => changed) > 40,
                    $"{ids[index]} and {ids[other]} retain different core silhouettes without relying on hue.", assertions);
        }

        using var gallery = new RenderTarget2D(GraphicsDevice, 1600, 1000,
            false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        GraphicsDevice.SetRenderTarget(gallery);
        GraphicsDevice.Clear(ColorPalette.Canvas);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            null, null, null, Matrix.CreateScale(2));
        for (var index = 0; index < ids.Length; index++)
        {
            var id = ids[index];
            var x = 36 + index % 2 * 400;
            var y = 24 + index / 2 * 122;
            var definition = content.Towers[id];
            _primitives.FillRect(_batch, new Rectangle(x - 12, y, 360, 106), ColorPalette.Panel);
            _batch.DrawString(font, definition.DisplayName, new Vector2(x, y + 6), ColorPalette.Paper,
                0, Vector2.Zero, .65f * GameConstants.FontDrawScale, SpriteEffects.None, 0);
            NightGridArt.Tower(_batch, _primitives, new Vector2(x + 35, y + 66), 27, id, angle: -.3f, time: .23f);
            foreach (var step in new[] { 0, 1, 2 })
            {
                ProjectileArt.Draw(_batch, _primitives, id, new Vector2(x + 125 + step * 82, y + 67),
                    Vector2.Normalize(new Vector2(1, -.3f)), RadiusFor(id),
                    definition.Visual.PrimaryColor, step * .17f, step == 2);
                _batch.DrawString(font, step == 2 ? "REDUCED" : step == 0 ? "FULL" : "IN FLIGHT",
                    new Vector2(x + 110 + step * 82, y + 91), ColorPalette.Muted,
                    0, Vector2.Zero, .27f * GameConstants.FontDrawScale, SpriteEffects.None, 0);
            }
        }
        _batch.End();
        GraphicsDevice.SetRenderTarget(null);
        var fileName = "30-projectile-roster.png";
        var path = Path.Combine(_outputDirectory, fileName);
        using (var stream = File.Create(path)) gallery.SaveAsPng(stream, gallery.Width, gallery.Height);
        var galleryPixels = new Color[gallery.Width * gallery.Height];
        gallery.GetData(galleryPixels);
        scenes.Add(new VisualVerificationScene(fileName, gallery.Width, gallery.Height,
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), galleryPixels.Count(pixel => pixel != ColorPalette.Canvas)));

        Color[] PixelsAt(string id, float time, bool quiet)
        {
            using var target = new RenderTarget2D(GraphicsDevice, 160, 160,
                false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            GraphicsDevice.SetRenderTarget(target);
            GraphicsDevice.Clear(ColorPalette.Canvas);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                null, null, null, Matrix.CreateScale(4));
            ProjectileArt.Draw(_batch, _primitives, id, new Vector2(20), Vector2.UnitX, RadiusFor(id),
                ColorPalette.Cyan, time, quiet);
            _batch.End();
            GraphicsDevice.SetRenderTarget(null);
            var pixels = new Color[target.Width * target.Height];
            target.GetData(pixels);
            return pixels;
        }

        static float RadiusFor(string id) => id switch { "siege_mortar" => 7, "shard_fan" => 3, _ => 5 };
    }

    private void AssertPrismBeamPresentation(GameContent content, SpriteFont font, SpriteFont display,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var accent = content.Towers["prism_beam"].Visual.PrimaryColor;
        var start = new Vector2(40, 60);
        var end = new Vector2(280, 60);
        var first = PixelsAt(.8f, false, start, end);
        var quiet = PixelsAt(.8f, true, start, end);
        foreach (var (pixels, mode) in new[] { (first, "Full"), (quiet, "Reduced") })
        {
            var uniform = true;
            for (var y = 100; y < 140; y++)
            for (var x = 140; x < 500; x++)
                uniform &= pixels[y * 640 + x] == pixels[y * 640 + 320];
            Require(uniform && pixels[120 * 640 + 320] != ColorPalette.Canvas,
                $"{mode} Prism effects retain a luminous, uniform beam between the endpoint glows.", assertions);
        }
        Require(first.Zip(quiet, (a, b) => a != b).Count(changed => changed) > 200,
            "Full Prism effects add visible bloom around the aiming core.", assertions);
        var faded = PixelsAt(0, false, start, end);
        Require(faded.All(pixel => pixel == ColorPalette.Canvas),
            "Expired Prism effects leave no luminous residue.", assertions);
        foreach (var length in new[] { 0f, .1f })
        {
            var pixels = PixelsAt(.8f, false, new Vector2(160, 60), new Vector2(160 + length, 60));
            Require(pixels.Where((pixel, index) => pixel != ColorPalette.Canvas &&
                    (Math.Abs(index % 640 - 320) > 40 || Math.Abs(index / 640 - 120) > 40)).Count() == 0 &&
                    pixels.Any(pixel => pixel != ColorPalette.Canvas),
                $"A {length:0.#}-pixel Prism beam produces only a compact local flash.", assertions);
        }

        using (var gallery = new RenderTarget2D(GraphicsDevice, 1600, 1000,
                   false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents))
        {
            GraphicsDevice.SetRenderTarget(gallery);
            GraphicsDevice.Clear(ColorPalette.Canvas);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                null, null, null, Matrix.CreateScale(2));
            Label("SIEGE MORTAR / CHARTREUSE", new Vector2(32, 16), .65f);
            _primitives.FillRect(_batch, new Rectangle(24, 51, 752, 92), ColorPalette.Panel);
            for (var index = 0; index < 3; index++)
                MortarShellArt.Draw(_batch, _primitives, new Vector2(190 + index * 210, 97),
                    Vector2.Normalize(new Vector2(1, -.16f)), 7, ColorPalette.MortarShot, index * .18f, false);
            Label("PRISM BEAM / VIOLET", new Vector2(32, 165), .65f);
            for (var index = 0; index < 4; index++)
            {
                var y = 209 + index * 68;
                var age = index == 3 ? .3f : index * .25f;
                _primitives.FillRect(_batch, new Rectangle(24, y, 752, 56), ColorPalette.Panel);
                Label(index == 3 ? "REDUCED" : $"{age * 150:0} ms", new Vector2(36, y + 18), .4f);
                PrismBeamArt.Draw(_batch, _primitives, new Vector2(160, y + 28), new Vector2(735, y + 28),
                    accent, 2, 1 - age, index == 3);
            }
            _batch.End();
            GraphicsDevice.SetRenderTarget(null);
            const string fileName = "31-mortar-prism-signatures.png";
            var path = Path.Combine(_outputDirectory, fileName);
            using (var stream = File.Create(path)) gallery.SaveAsPng(stream, gallery.Width, gallery.Height);
            var pixels = new Color[gallery.Width * gallery.Height];
            gallery.GetData(pixels);
            scenes.Add(new VisualVerificationScene(fileName, gallery.Width, gallery.Height,
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), pixels.Count(pixel => pixel != ColorPalette.Canvas)));
        }

        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        Require(session.TryPlaceTower("prism_beam", new Vector2(245, 380)),
            "The Prism showcase uses a legal emitter position.", assertions);
        session.CancelPlacement();
        var emitter = session.Towers.Single();
        emitter.TickVisual(.3f);
        emitter.OnFired();
        session.SpawnEnemy("t3_brute", 1, 1);
        var target = session.Enemies.Single();
        target.SetSandboxPathDistance(538, session.Map.Path);
        TowerBehaviorRegistry.Create("beam").Attack(new TowerInstanceContext
            { Session = session, Tower = session.Towers.Single(), Target = target });
        var beam = session.Effects.Effects.Single(effect => effect.Kind == EffectKind.Beam);
        Require(beam.BeamStyle == BeamStyle.Prism && beam.SourceTowerId == emitter.Id,
            "Prism attacks identify their optical effect and firing tower.", assertions);
        beam.Remaining = .11f;
        var checksum = SessionChecksum.Compute(session, 0);
        var beamUi = new UIManager(font, display);
        ConfigureUi(beamUi, content);
        scenes.Add(Capture("31-prism-beam-battlefield.png", beamUi, GameState.Playing, session));
        Require(SessionChecksum.Compute(session, 0) == checksum && beam.Remaining == .11f,
            "Prism rendering leaves synchronized state and effect lifetime unchanged.", assertions);
        target.SetSandboxPathDistance(350, session.Map.Path);
        beam.Remaining = .07f;
        var presentation = PresentationFrame.Create(session, 0);
        var shotDirection = Vector2.Normalize(presentation.EnemyPosition(target) - emitter.Position);
        var shotAngle = MathF.Atan2(shotDirection.Y, shotDirection.X);
        Require(beam.TargetEnemy == target &&
                Vector2.Distance(presentation.EffectTargetPosition(beam), presentation.EnemyPosition(target)) < .001f &&
                MathF.Abs(MathHelper.WrapAngle(GameRenderer.TowerAim(session, emitter, presentation) - shotAngle)) < .0001f,
            "A visible Prism beam and its barrel follow the struck enemy's displayed position after movement.", assertions);
        var expectedMuzzle = emitter.Position + shotDirection * emitter.Definition.Visual.Radius *
            presentation.TowerScale(emitter) * TowerTierVisuals.PrismBarrelLength(emitter.LevelIndex + 1, emitter.IsApex);
        Require(Vector2.Distance(GameRenderer.PrismBeamOrigin(session, beam, presentation), expectedMuzzle) < .001f &&
                beam.Start == emitter.Position,
            "The visible Prism ray begins at the scaled barrel tip without changing its stored shot.", assertions);
        scenes.Add(Capture("31a-prism-retargeting.png", beamUi, GameState.Playing, session));
        beam.Remaining = 0;
        var nextFrame = PresentationFrame.Create(session, .01f);
        var nextDirection = nextFrame.EnemyPosition(target) - emitter.Position;
        var nextAngle = MathF.Atan2(nextDirection.Y, nextDirection.X);
        Require(GameRenderer.ActivePrismBeam(session, emitter.Id, nextFrame) is null &&
                MathF.Abs(MathHelper.WrapAngle(GameRenderer.TowerAim(session, emitter, nextFrame) - nextAngle)) < .0001f,
            "Prism resumes tracking the displayed target center when the beam expires.", assertions);
        scenes.Add(Capture("31b-prism-retargeted-after-beam.png", beamUi, GameState.Playing, session));
        beam.Remaining = .07f;
        target.ApplyHealthDamage(target.MaxHealth);
        Require(target.IsDead && MathF.Abs(MathHelper.WrapAngle(GameRenderer.TowerAim(session, emitter, presentation) - shotAngle)) < .0001f,
            "A killed target does not detach its fading Prism beam from the barrel.", assertions);
        scenes.Add(Capture("31c-prism-after-target-death.png", beamUi, GameState.Playing, session));
        session.Effects.AddBeam(beam.End, beam.End + new Vector2(30, 40), accent, .12f, BeamStyle.Prism);
        var chained = session.Effects.Effects.Last();
        Require(chained.Start == beam.End && GameRenderer.PrismBeamOrigin(session, chained, presentation) == chained.Start &&
                GameRenderer.ActivePrismBeam(session, emitter.Id, presentation) == beam,
            "Prism chain links keep their enemy origins and do not redirect the emitter.", assertions);
        session.Effects.AddBeam(emitter.Position, emitter.Position + Vector2.UnitX * 100, accent, .15f,
            BeamStyle.Prism, emitter.Id);
        Require(GameRenderer.ActivePrismBeam(session, emitter.Id, presentation) == session.Effects.Effects.Last() &&
                MathF.Abs(GameRenderer.TowerAim(session, emitter, presentation)) < .0001f,
            "A fresh Prism shot takes visual priority over an older fading shot.", assertions);

        void Label(string text, Vector2 position, float scale) => _batch.DrawString(font, text, position,
            ColorPalette.Paper, 0, Vector2.Zero, scale * GameConstants.FontDrawScale, SpriteEffects.None, 0);

        Color[] PixelsAt(float progress, bool quiet, Vector2 from, Vector2 to)
        {
            using var target = new RenderTarget2D(GraphicsDevice, 640, 240,
                false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            GraphicsDevice.SetRenderTarget(target);
            GraphicsDevice.Clear(ColorPalette.Canvas);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                null, null, null, Matrix.CreateScale(2));
            PrismBeamArt.Draw(_batch, _primitives, from, to, accent, 2, progress, quiet);
            _batch.End();
            GraphicsDevice.SetRenderTarget(null);
            var pixels = new Color[target.Width * target.Height];
            target.GetData(pixels);
            return pixels;
        }
    }

    private void AssertPersistentProtocolControls(GameContent content, SpriteFont font, SpriteFont display,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "standard");
        session.ConfigureCoOp(2);
        Require(session.TryPlaceTower("needle_turret", new Vector2(190, 175), 2),
            "Protocol controls have a placed tower to arm.", assertions);
        var tower = session.SelectedTower!;
        var hud = new UIManager(font, display);
        ConfigureUi(hud, content);
        RenderPixels(hud, GameState.Playing, session);
        var manualBounds = hud.ProtocolButtonBounds;
        var autoBounds = hud.AutoProtocolButtonBounds;
        session.HandleInspectionInput(Pointer(0, 0) with { RightPressed = true });
        var ready = RenderPixels(hud, GameState.Playing, session);
        Require(manualBounds.Width > 0 && autoBounds.Width > 0 && hud.ProtocolButtonBounds == manualBounds &&
                hud.AutoProtocolButtonBounds == autoBounds,
            "Protocol controls keep their layout when tower selection is cleared.", assertions);
        scenes.Add(Capture("05b-protocol-unselected-ready.png", hud, GameState.Playing, session));
        var commands = new List<GameCommand>();
        hud.HandleGameplayInput(Pointer(0, 0) with { OverdrivePressed = true, AutoProtocolPressed = true },
            session, commands.Add, 2);
        Require(commands.Count == 0 && session.SelectedTower is null,
            "Unselected, unarmed Protocol controls cannot activate or arm a tower.", assertions);
        Require(session.TryToggleAutoProtocol(tower.Id, 2), "The protocol tower can be armed.", assertions);
        session.BeginPlacement("frost_spire");
        var checksum = SessionChecksum.Compute(session, 0);
        hud.HandleGameplayInput(Pointer(0, 0) with { AutoProtocolPressed = true }, session, commands.Add, 2);
        Require(session.SelectedTower == tower && session.PlacementTowerId is null && commands.Count == 0 &&
                session.AutoOverdriveTowerId == tower.Id && SessionChecksum.Compute(session, 0) == checksum,
            "A selects the armed tower and cancels placement without changing shared automation.", assertions);
        session.HandleInspectionInput(Pointer(0, 0) with { RightPressed = true });
        RenderPixels(hud, GameState.Playing, session);
        scenes.Add(Capture("05c-protocol-unselected-armed.png", hud, GameState.Playing, session));
        hud.HandleGameplayInput(Pointer(autoBounds.Center.X, autoBounds.Center.Y, true), session, commands.Add, 2);
        Require(session.SelectedTower == tower && commands.Count == 0 && session.AutoOverdriveTowerId == tower.Id,
            "Clicking ARMED selects its tower without disarming it.", assertions);
        hud.HandleGameplayInput(Pointer(0, 0) with { AutoProtocolPressed = true }, session, commands.Add, 2);
        Require(commands.Count == 1 && commands[0].Type == GameCommandType.ToggleAutoProtocol &&
                commands[0].EntityId == tower.Id && session.AutoOverdriveTowerId == tower.Id,
            "Disarming the selected tower follows the co-op command path.", assertions);
        Require(session.TryOverdriveTower(tower.Id, 2) && session.OverdriveCooldownRemaining > 0,
            "Manual activation starts the shared Protocol cooldown.", assertions);
        var selectedActive = RenderPixels(hud, GameState.Playing, session);
        session.HandleInspectionInput(Pointer(0, 0) with { RightPressed = true });
        var unselectedActive = RenderPixels(hud, GameState.Playing, session);
        Require(CountChangedPixels(selectedActive, unselectedActive, manualBounds) == 0,
            "An active Protocol retains its name, duration and progress strip when selection is cleared.", assertions);
        scenes.Add(Capture("05d1-protocol-unselected-active.png", hud, GameState.Playing, session));
        for (var step = 0; step < (int)MathF.Ceiling(tower.Protocol.DurationSeconds * 10) + 1; step++)
            session.Update(.1f);
        Require(!tower.IsOverdriven && session.OverdriveCooldownRemaining > 0,
            "Active duration expires before the shared cooldown finishes.", assertions);
        var cooling = RenderPixels(hud, GameState.Playing, session);
        Require(CountChangedPixels(unselectedActive, cooling, manualBounds) > 80,
            "The unselected Protocol display transitions from active duration to cooldown.", assertions);
        Require(CountChangedPixels(ready, cooling, manualBounds) > 80,
            "The manual Protocol button displays cooldown without a tower selection.", assertions);
        scenes.Add(Capture("05d-protocol-unselected-cooldown.png", hud, GameState.Playing, session));
    }

    private void AssertMortarShellPresentation(GameContent content, SpriteFont font, SpriteFont display,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var region = new Rectangle(600, 330, 80, 60);
        var first = PixelsAt(0, false, Vector2.UnitX);
        var later = PixelsAt(.19f, false, Vector2.UnitX);
        var reduced = PixelsAt(0, true, Vector2.UnitX);
        var reducedLater = PixelsAt(.19f, true, Vector2.UnitX);
        var turned = PixelsAt(0, true, -Vector2.UnitY);
        Require(CountChangedPixels(first, later, region) > 30,
            "Mortar charges pulse and animate their energy wake during flight.", assertions);
        Require(CountChangedPixels(reduced, reducedLater, region) == 0,
            "Reduced Effects freezes shell cosmetics while retaining the authored silhouette.", assertions);
        Require(CountChangedPixels(reduced, turned, region) > 80,
            "The mortar charge has a directional silhouette that follows its heading.", assertions);
        foreach (var (name, time, quiet) in new[] { ("flight", 0f, false), ("shimmer", .19f, false), ("reduced", 0f, true) })
        {
            var fileName = $"29-mortar-shell-{name}.png";
            var path = Path.Combine(_outputDirectory, fileName);
            using var target = RenderShell(time, quiet, Vector2.Normalize(new Vector2(1, -.35f)), true);
            var pixels = new Color[target.Width * target.Height];
            target.GetData(pixels);
            using (var stream = File.Create(path)) target.SaveAsPng(stream, target.Width, target.Height);
            scenes.Add(new VisualVerificationScene(fileName, target.Width, target.Height,
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), pixels.Count(pixel => pixel != ColorPalette.Canvas)));
        }

        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        Require(session.TryPlaceTower("siege_mortar", new Vector2(245, 380)),
            "The mortar flight showcase uses a legal artillery emplacement.", assertions);
        session.CancelPlacement();
        var sourceId = session.Towers.Single().Id;
        for (var index = 0; index < 3; index++)
            session.Projectiles.Add(new ProjectileInstance(new Vector2(355 + index * 130, 352 - index * 42),
                new Vector2(820, 215), null, 230, ProjectileKind.ImpactPoint, 40,
                new DamagePayload { Damage = 40, SourceTowerId = sourceId }, ColorPalette.MortarShot, 7));
        var shellUi = new UIManager(font, display);
        ConfigureUi(shellUi, content);
        var checksum = SessionChecksum.Compute(session, 0);
        scenes.Add(Capture("29-mortar-shell-battlefield.png", shellUi, GameState.Playing, session));
        Require(SessionChecksum.Compute(session, 0) == checksum,
            "Shell rendering leaves projectile motion, damage, and synchronized state unchanged.", assertions);

        Color[] PixelsAt(float time, bool quiet, Vector2 direction)
        {
            using var target = RenderShell(time, quiet, direction, false);
            var pixels = new Color[target.Width * target.Height];
            target.GetData(pixels);
            return pixels;
        }

        RenderTarget2D RenderShell(float time, bool quiet, Vector2 direction, bool closeUp)
        {
            HideAndDisableActivation();
            var width = closeUp ? 512 : GameConstants.RenderWidth;
            var height = closeUp ? 512 : GameConstants.RenderHeight;
            var target = new RenderTarget2D(GraphicsDevice, width, height,
                false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            GraphicsDevice.SetRenderTarget(target);
            GraphicsDevice.Clear(ColorPalette.Canvas);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                null, null, null, Matrix.CreateScale(closeUp ? 8 : GameConstants.RenderScale));
            MortarShellArt.Draw(_batch, _primitives, closeUp ? new Vector2(32) : new Vector2(640, 360),
                direction, 7, ColorPalette.MortarShot, time, quiet);
            _batch.End();
            GraphicsDevice.SetRenderTarget(null);
            return target;
        }
    }

    private void AssertPathMarkingsCrossCorners(ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var cornerRegion = new Rectangle(276, 280, 48, 48);
        var incomingLeg = new Rectangle(282, 297, 16, 6);
        var outgoingLeg = new Rectangle(297, 302, 6, 16);
        foreach (var style in new[] { "foundry", "trail", "prism", "surge" })
        {
            var map = new MapDefinition
            {
                PathWidth = 48,
                PathVisual = new PathVisualData { Style = style },
                Path = [new PointData { X = 200, Y = 300 }, new PointData { X = 300, Y = 300 },
                    new PointData { X = 300, Y = 400 }]
            };
            var speed = style == "foundry" ? 15f : 28f;
            var reference = PixelsAt(42 / speed);
            var before = PixelsAt(84 / speed);
            var crossing = PixelsAt(94 / speed);
            var after = PixelsAt(104 / speed);
            var beforeCoverage = CountChangedPixels(reference, before, cornerRegion);
            var crossingCoverage = CountChangedPixels(reference, crossing, cornerRegion);
            var afterCoverage = CountChangedPixels(reference, after, cornerRegion);
            Require(CountChangedPixels(reference, crossing, incomingLeg) > 12 &&
                    CountChangedPixels(reference, crossing, outgoingLeg) > 12,
                $"{style}: a moving center packet occupies both legs while crossing a right-angle corner.", assertions);
            Require(CountChangedPixels(reference, before, incomingLeg) > 24 &&
                    CountChangedPixels(reference, before, outgoingLeg) == 0 &&
                    CountChangedPixels(reference, after, incomingLeg) == 0 &&
                    CountChangedPixels(reference, after, outgoingLeg) > 24,
                $"{style}: center packets advance continuously from the incoming to the outgoing corner leg.", assertions);
            var straightCoverage = (beforeCoverage + afterCoverage) / 2f;
            Require(straightCoverage > 50 && crossingCoverage >= straightCoverage * .75f &&
                    crossingCoverage <= straightCoverage * 1.35f,
                $"{style}: center-packet coverage remains stable at the turn ({beforeCoverage}/{crossingCoverage}/{afterCoverage} pixels before/during/after).", assertions);
            Require(CountChangedPixels(before, after, cornerRegion) > 50,
                $"{style}: center packets visibly move over time.", assertions);
            if (style is "foundry" or "trail")
            {
                var straightBrightness = (CoreBrightness(before, new Point(290, 300)) +
                                          CoreBrightness(after, new Point(300, 310))) / 2;
                var cornerBrightness = CoreBrightness(crossing, new Point(300, 300));
                Require(MathF.Abs(cornerBrightness - straightBrightness) <= MathF.Max(5, straightBrightness * .12f),
                    $"{style}: the packet's corner join retains its straight-section brightness ({cornerBrightness:0.#}/{straightBrightness:0.#}).", assertions);
                scenes.Add(CapturePathCorner($"28-{style}-corner-before.png", map, 84 / speed));
                scenes.Add(CapturePathCorner($"28-{style}-corner-crossing.png", map, 94 / speed));
                scenes.Add(CapturePathCorner($"28-{style}-corner-after.png", map, 104 / speed));
            }

            Color[] PixelsAt(float time)
            {
                using var target = RenderIsolatedPath(map, time);
                var pixels = new Color[target.Width * target.Height];
                target.GetData(pixels);
                return pixels;
            }
        }

        static float CoreBrightness(IReadOnlyList<Color> pixels, Point logicalCenter)
        {
            var scale = GameConstants.RenderScale;
            var left = logicalCenter.X * scale - scale / 2;
            var top = logicalCenter.Y * scale - scale / 2;
            var brightness = 0f;
            for (var y = top; y < top + scale; y++)
            for (var x = left; x < left + scale; x++)
            {
                var color = pixels[y * GameConstants.RenderWidth + x];
                brightness += color.R * .2126f + color.G * .7152f + color.B * .0722f;
            }
            return brightness / (scale * scale);
        }
    }

    private void AssertSubpixelPathCaps(ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var corner = new Vector2(300, 300);
        var directions = new[] { Vector2.UnitX, Vector2.UnitY, -Vector2.UnitX, -Vector2.UnitY };
        foreach (var style in new[] { "foundry", "trail", "prism", "surge" })
        {
            var speed = style == "foundry" ? 15f : 28f;
            var radius = style == "foundry" ? 2f : 1f;
            for (var direction = 0; direction < directions.Length; direction++)
            foreach (var turn in new[] { -1, 1 })
            {
                var incoming = directions[direction];
                var outgoing = directions[(direction + turn + directions.Length) % directions.Length];
                var start = corner - incoming * 100;
                var end = corner + outgoing * 100;
                var map = new MapDefinition
                {
                    PathWidth = 48,
                    PathVisual = new PathVisualData { Style = style },
                    Path = [new PointData { X = start.X, Y = start.Y }, new PointData { X = corner.X, Y = corner.Y },
                        new PointData { X = end.X, Y = end.Y }]
                };
                var reference = PixelsAt(42 / speed);
                var entry = PixelsAt(88.25f / speed);
                var exiting = PixelsAt(99.75f / speed);
                var departed = PixelsAt(100.25f / speed);
                var entryInk = PatchColor(entry, corner - incoming * 6);
                var exitInk = PatchColor(exiting, corner + outgoing * 6);
                var departedInk = PatchColor(departed, corner + outgoing * 6);
                var entryCap = PatchCoverage(reference, entry,
                    corner + incoming * (.35f * radius) + outgoing * (.55f * radius), entryInk);
                var exitCap = PatchCoverage(reference, exiting,
                    corner + incoming * (.35f * radius) - outgoing * (.55f * radius), exitInk);
                var departedCap = PatchCoverage(reference, departed,
                    corner + incoming * (.25f * radius) - outgoing * (.35f * radius), departedInk);
                var minimumContrast = style is "foundry" or "trail" ? 12 : 0;
                Require(entryCap.Expected >= minimumContrast && exitCap.Expected >= minimumContrast &&
                        departedCap.Expected >= minimumContrast &&
                        entryCap.Observed >= entryCap.Expected * .45f && exitCap.Observed >= exitCap.Expected * .45f &&
                        departedCap.Observed >= departedCap.Expected * .45f,
                    $"{style}: moving center-packet ends retain full-width caps for direction {direction}, turn {turn} " +
                    $"(observed/expected local contrast: entry {entryCap.Observed:0.#}/{entryCap.Expected:0.#}, " +
                    $"exit {exitCap.Observed:0.#}/{exitCap.Expected:0.#}, departed {departedCap.Observed:0.#}/{departedCap.Expected:0.#}).", assertions);

                if (direction == 0 && turn == 1 && style is ("foundry" or "trail"))
                {
                    scenes.Add(CapturePathCorner($"29-{style}-corner-head-entry.png", map, 88.25f / speed));
                    scenes.Add(CapturePathCorner($"29-{style}-corner-tail-approaching.png", map, 99.75f / speed));
                    scenes.Add(CapturePathCorner($"29-{style}-corner-tail-at-turn.png", map, 100 / speed));
                    scenes.Add(CapturePathCorner($"29-{style}-corner-tail-departed.png", map, 100.25f / speed));
                }

                Color[] PixelsAt(float time)
                {
                    using var target = RenderIsolatedPath(map, time, closeUp: true);
                    var pixels = new Color[target.Width * target.Height];
                    target.GetData(pixels);
                    return pixels;
                }
            }
        }

        static Vector3 PatchColor(IReadOnlyList<Color> pixels, Vector2 logicalPoint)
        {
            var left = (int)((logicalPoint.X - 268) * 8) - 1;
            var top = (int)((logicalPoint.Y - 268) * 8) - 1;
            var color = Vector3.Zero;
            for (var y = top; y < top + 2; y++)
            for (var x = left; x < left + 2; x++)
            {
                var pixel = pixels[y * 512 + x];
                color += new Vector3(pixel.R, pixel.G, pixel.B);
            }
            return color / 4;
        }

        static (float Observed, float Expected) PatchCoverage(IReadOnlyList<Color> baseline,
            IReadOnlyList<Color> marked, Vector2 logicalPoint, Vector3 ink)
        {
            var left = (int)((logicalPoint.X - 268) * 8) - 1;
            var top = (int)((logicalPoint.Y - 268) * 8) - 1;
            var observed = 0f;
            var expected = 0f;
            for (var y = top; y < top + 2; y++)
            for (var x = left; x < left + 2; x++)
            {
                var before = baseline[y * 512 + x];
                var after = marked[y * 512 + x];
                observed += Math.Max(Math.Abs(after.R - before.R),
                    Math.Max(Math.Abs(after.G - before.G), Math.Abs(after.B - before.B)));
                expected += MathF.Max(MathF.Abs(ink.X - before.R),
                    MathF.Max(MathF.Abs(ink.Y - before.G), MathF.Abs(ink.Z - before.B)));
            }
            return (observed / 4, expected / 4);
        }
    }

    private RenderTarget2D RenderIsolatedPath(MapDefinition map, float time, bool closeUp = false)
    {
        HideAndDisableActivation();
        var width = closeUp ? 512 : GameConstants.RenderWidth;
        var height = closeUp ? 512 : GameConstants.RenderHeight;
        var target = new RenderTarget2D(GraphicsDevice, width, height,
            false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        GraphicsDevice.SetRenderTarget(target);
        GraphicsDevice.Clear(ColorPalette.Canvas);
        var transform = closeUp
            ? Matrix.CreateTranslation(-268, -268, 0) * Matrix.CreateScale(8)
            : Matrix.CreateScale(GameConstants.RenderScale);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            null, null, null, transform);
        MapEnvironmentRenderer.Path(_batch, _primitives, map, time);
        _batch.End();
        GraphicsDevice.SetRenderTarget(null);
        return target;
    }

    private VisualVerificationScene CapturePathCorner(string fileName, MapDefinition map, float time)
    {
        var path = Path.Combine(_outputDirectory, fileName);
        using var target = RenderIsolatedPath(map, time, closeUp: true);
        var pixels = new Color[target.Width * target.Height];
        target.GetData(pixels);
        using (var stream = File.Create(path)) target.SaveAsPng(stream, target.Width, target.Height);
        var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        return new VisualVerificationScene(fileName, target.Width, target.Height, hash,
            pixels.Count(pixel => pixel != ColorPalette.Paper));
    }

    private VisualVerificationScene Capture(string fileName, UIManager ui, GameState state, GameSession? session)
    {
        var path = Path.Combine(_outputDirectory, fileName);
        Color[] pixels;
        using (var target = RenderScene(ui, state, session))
        {
            pixels = new Color[GameConstants.RenderWidth * GameConstants.RenderHeight];
            target.GetData(pixels);
            using var stream = File.Create(path);
            target.SaveAsPng(stream, GameConstants.RenderWidth, GameConstants.RenderHeight);
        }
        var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        var nonPaperPixels = pixels.Count(pixel => pixel != ColorPalette.Paper);
        if (nonPaperPixels < 2_000)
            throw new InvalidOperationException($"Visual scene '{fileName}' rendered unexpectedly blank.");
        MeasureMenuHeading(fileName, ui, state, session, pixels, GameConstants.RenderWidth, GameConstants.RenderHeight,
            GameConstants.RenderScale);
        return new VisualVerificationScene(fileName, GameConstants.RenderWidth, GameConstants.RenderHeight, hash, nonPaperPixels);
    }

    private VisualVerificationScene CaptureAtRenderScale(string fileName, UIManager ui, GameState state,
        GameSession? session, int renderScale)
    {
        HideAndDisableActivation();
        renderScale = Math.Clamp(renderScale, GameConstants.RenderScale, GameConstants.MaximumRenderScale);
        var width = GameConstants.LogicalWidth * renderScale;
        var height = GameConstants.LogicalHeight * renderScale;
        var path = Path.Combine(_outputDirectory, fileName);
        using var primitives = new PrimitiveRenderer(GraphicsDevice, renderScale);
        using var target = new RenderTarget2D(GraphicsDevice, width, height,
            false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        GraphicsDevice.SetRenderTarget(target);
        GraphicsDevice.Clear(ColorPalette.Paper);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            null, null, null, Matrix.CreateScale(renderScale));
        if (session is not null) _renderer.Draw(_batch, primitives, session,
            foregroundTowerId: state == GameState.Playing ? ui.RemoteCoOpSelectedTowerId : 0,
            pinnedEnemy: state == GameState.Playing ? ui.SelectedEnemyIntelTarget(session) : null);
        ui.Draw(_batch, primitives, state, session, Matrix.CreateScale(renderScale));
        _batch.End();
        GraphicsDevice.SetRenderTarget(null);

        var pixels = new Color[width * height];
        target.GetData(pixels);
        using (var stream = File.Create(path)) target.SaveAsPng(stream, width, height);
        var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        var nonPaperPixels = pixels.Count(pixel => pixel != ColorPalette.Paper);
        if (nonPaperPixels < 4_500)
            throw new InvalidOperationException($"Visual scene '{fileName}' rendered unexpectedly blank.");
        MeasureMenuHeading(fileName, ui, state, session, pixels, width, height, renderScale);
        return new VisualVerificationScene(fileName, width, height, hash, nonPaperPixels);
    }

    private SimulationLayoutScene CaptureSimulationLayout(GameContent content, UIManager ui, string fileName,
        string mapId, string difficultyId, string challengeId, AutoPlayerStrategy strategy, int seed,
        bool expectTargetReached, List<string> assertions, int targetWave = GameConstants.CampaignWaveCount)
    {
        var execution = HeadlessSimulation.RunForDiagnostics(content, new SimulationOptions
        {
            MapId = mapId,
            DifficultyId = difficultyId,
            ChallengeId = challengeId,
            Strategy = strategy,
            Seed = seed,
            MaximumWave = targetWave
        });
        Require(execution.Result.Won == expectTargetReached,
            $"The deterministic {mapId} {strategy} sample " +
            $"{(expectTargetReached ? "reaches" : "does not reach")} wave {targetWave}.", assertions);
        var poweredTowers = execution.Session.Towers.Count(tower =>
            execution.Session.Map.GetPowerBuff(tower.Position).IsPowered);
        var orderedTowers = execution.Session.Towers.OrderBy(tower => tower.Id).ToArray();
        var openingNodeTowers = orderedTowers.Take(10).Count(tower =>
            execution.Session.Map.GetPowerBuff(tower.Position).IsPowered);
        var occupiedNodes = execution.Session.Map.Definition.PowerNodes.Count(node =>
            orderedTowers.Any(tower => Vector2.DistanceSquared(tower.Position, node.Position.ToVector2()) <= node.Radius * node.Radius));
        var history = RunHistoryEntry.FromSession(execution.Session);
        ui.ConfigureRunHistory([history]);
        var inspection = history.CreateInspectionSession(content);
        var scene = Capture(fileName, ui, GameState.RunHistoryField, inspection);
        assertions.Add($"{fileName}: {execution.Result.Result} wave {execution.Result.WaveReached}, " +
                       $"{inspection.Towers.Count} final towers, {poweredTowers} on Surge Nodes, " +
                       $"{openingNodeTowers}/10 opening towers node-powered, {occupiedNodes} distinct nodes occupied.");
        return new SimulationLayoutScene(scene, poweredTowers, openingNodeTowers, occupiedNodes);
    }

    private Color[] RenderPixels(UIManager ui, GameState state, GameSession? session)
    {
        using var target = RenderScene(ui, state, session);
        var pixels = new Color[GameConstants.RenderWidth * GameConstants.RenderHeight];
        target.GetData(pixels);
        return pixels;
    }

    private RenderTarget2D RenderScene(UIManager ui, GameState state, GameSession? session)
    {
        HideAndDisableActivation();
        // Offscreen captures run during LoadContent. Present drains DesktopGL's deferred resource disposal.
        GraphicsDevice.Present();
        var target = new RenderTarget2D(GraphicsDevice, GameConstants.RenderWidth, GameConstants.RenderHeight,
            false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        GraphicsDevice.SetRenderTarget(target);
        GraphicsDevice.Clear(ColorPalette.Paper);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            null, null, null, Matrix.CreateScale(GameConstants.RenderScale));
        if (session is not null) _renderer.Draw(_batch, _primitives, session,
            presentationLeadSeconds: state == GameState.Playing ? session.PresentationLeadSeconds : 0,
            foregroundTowerId: state == GameState.Playing ? ui.RemoteCoOpSelectedTowerId : 0,
            pinnedEnemy: state == GameState.Playing ? ui.SelectedEnemyIntelTarget(session) : null);
        ui.Draw(_batch, _primitives, state, session, Matrix.CreateScale(GameConstants.RenderScale));
        _batch.End();
        GraphicsDevice.SetRenderTarget(null);
        return target;
    }

    private static int CountChangedPixels(IReadOnlyList<Color> baseline, IReadOnlyList<Color> changed, Rectangle logicalRegion)
    {
        var count = 0;
        var left = Math.Max(0, logicalRegion.Left * GameConstants.RenderScale);
        var top = Math.Max(0, logicalRegion.Top * GameConstants.RenderScale);
        var right = Math.Min(GameConstants.RenderWidth, logicalRegion.Right * GameConstants.RenderScale);
        var bottom = Math.Min(GameConstants.RenderHeight, logicalRegion.Bottom * GameConstants.RenderScale);
        for (var y = top; y < bottom; y++)
        for (var x = left; x < right; x++)
        {
            var index = y * GameConstants.RenderWidth + x;
            if (baseline[index] != changed[index]) count++;
        }
        return count;
    }

    private static int CountColorPixels(IReadOnlyList<Color> pixels, Rectangle logicalRegion, Color color)
    {
        var count = 0;
        var left = Math.Max(0, logicalRegion.Left * GameConstants.RenderScale);
        var top = Math.Max(0, logicalRegion.Top * GameConstants.RenderScale);
        var right = Math.Min(GameConstants.RenderWidth, logicalRegion.Right * GameConstants.RenderScale);
        var bottom = Math.Min(GameConstants.RenderHeight, logicalRegion.Bottom * GameConstants.RenderScale);
        for (var y = top; y < bottom; y++)
        for (var x = left; x < right; x++)
        {
            var pixel = pixels[y * GameConstants.RenderWidth + x];
            if (pixel.R == color.R && pixel.G == color.G && pixel.B == color.B) count++;
        }
        return count;
    }

    private static Vector2? ColorPixelCenter(IReadOnlyList<Color> pixels, Rectangle logicalRegion, Color color)
    {
        var left = Math.Max(0, logicalRegion.Left * GameConstants.RenderScale);
        var top = Math.Max(0, logicalRegion.Top * GameConstants.RenderScale);
        var right = Math.Min(GameConstants.RenderWidth, logicalRegion.Right * GameConstants.RenderScale);
        var bottom = Math.Min(GameConstants.RenderHeight, logicalRegion.Bottom * GameConstants.RenderScale);
        var count = 0;
        var sum = Vector2.Zero;
        for (var y = top; y < bottom; y++)
        for (var x = left; x < right; x++)
        {
            var pixel = pixels[y * GameConstants.RenderWidth + x];
            if (pixel.R != color.R || pixel.G != color.G || pixel.B != color.B) continue;
            sum += new Vector2(x + 0.5f, y + 0.5f) / GameConstants.RenderScale;
            count++;
        }
        return count == 0 ? null : sum / count;
    }

    private static InputSnapshot Pointer(float x, float y, bool leftPressed = false) =>
        default(InputSnapshot) with
        {
            MousePosition = new Vector2(x, y),
            LeftPressed = leftPressed,
            IsMouseOverLogicalCanvas = true,
            TextEntered = ""
        };

    private static void Require(bool condition, string description, ICollection<string> assertions)
    {
        if (!condition) throw new InvalidOperationException(description);
        assertions.Add(description);
    }

    private void HideAndDisableActivation()
    {
        var nativeWindow = WindowInputFocus.TryGetWindowsHandle(Window.Handle);
        if (nativeWindow == IntPtr.Zero) return;
        var style = GetWindowLongPtr(nativeWindow, GwlExStyle);
        SetWindowLongPtr(nativeWindow, GwlExStyle,
            new IntPtr(style.ToInt64() | WsExNoActivate | WsExToolWindow));
        SetWindowPos(nativeWindow, IntPtr.Zero, 0, 0, 0, 0,
            SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpHideWindow);
    }

    private bool IsVerifierForeground()
    {
        var nativeWindow = WindowInputFocus.TryGetWindowsHandle(Window.Handle);
        return nativeWindow != IntPtr.Zero && GetForegroundWindow() == nativeWindow;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _primitives?.Dispose();
            _batch?.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed record VisualVerificationScene(string File, int Width, int Height, string Sha256, int NonPaperPixels);
    private sealed record SimulationLayoutScene(
        VisualVerificationScene Scene,
        int PoweredTowers,
        int OpeningNodeTowers,
        int OccupiedNodes);

    private const int GwlExStyle = -20;
    private const long WsExNoActivate = 0x08000000L;
    private const long WsExToolWindow = 0x00000080L;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpHideWindow = 0x0080;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
}
