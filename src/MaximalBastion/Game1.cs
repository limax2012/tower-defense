using MaximalBastion.Audio;
using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Debugging;
using MaximalBastion.Persistence;
using MaximalBastion.Rendering;
using MaximalBastion.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Media;

namespace MaximalBastion;

public sealed class Game1 : Game
{
    internal static readonly string[] GameplayMusicAssets =
    [
        "Audio/Music/BassyRollIn",
        "Audio/Music/ChillStroll",
        "Audio/Music/FocusedDanceParty",
        "Audio/Music/IcyInvestigation",
        "Audio/Music/KickbackHall",
        "Audio/Music/MildlyUpbeatArpeggios",
        "Audio/Music/NightclubHalo",
        "Audio/Music/QuietInvestigation",
        "Audio/Music/SneakFocusMission",
        "Audio/Music/XylophoneBallad"
    ];
    private const float WindowSizeSaveDelaySeconds = 0.45f;
    private readonly GraphicsDeviceManager _graphics;
    private readonly UserSettings _settings;
    private readonly ViewportTransform _viewportTransform = new();
    private InputRouter _input = null!;
    private SpriteBatch _spriteBatch = null!;
    private RenderTarget2D _sceneTarget = null!;
#if !BLAZORGL
    private int _sceneRenderScale = GameConstants.RenderScale;
#endif
    private PrimitiveRenderer _primitives = null!;
#if BLAZORGL
    private RasterizerState _browserScissorRasterizer = null!;
#endif
    private GameRenderer _gameRenderer = null!;
    private UIManager _ui = null!;
    private DebugOverlay _debug = null!;
    private AudioManager? _audio;
    private bool _uiActionAudioPlayed;
    private GameContent _content = null!;
    private GameSession? _session;
    private bool _focusInterrupted;
    private GameSession? _historyInspectionSession;
    private GameState _state = GameState.MainMenu;
    private string? _loadError;
    private readonly WaveCheckpointFlow _checkpoints;
    private readonly Action<GameSession> _afterStep;
    private int? _activeSaveSlot;
    private GameState _saveSlotReturnState = GameState.MainMenu;
    private GameState _runHistoryReturnState = GameState.MainMenu;
    private bool _saveSlotWriteMode;
    private GameState _settingsReturnState = GameState.MainMenu;
    private string _lastRecordedResultKey = "";
    private bool _windowSizeSavePending;
    private float _windowSizeSaveRemaining;
    private TutorialKind? _pendingTutorial;
    private int? _pendingDefenseSaveSlot;
    private bool _pendingMainMenuTransition;
    private int _loadingTransitionPhase;
#if BLAZORGL
    private int _browserDisplayRevision = -1;
    private int _browserBackBufferWidth;
    private int _browserBackBufferHeight;
#endif

    public Game1()
    {
        _settings = UserSettingsStore.Load();
        _checkpoints = new WaveCheckpointFlow(WriteAutosave);
        _afterStep = session => _checkpoints.AfterStep(session, _settings);
#if BLAZORGL
        // Browsers require a fresh user gesture for each fullscreen session.
        _settings.Fullscreen = false;
#endif
        var desktopMode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
        var outputSize = _settings.ResolveBackBufferSize(desktopMode.Width, desktopMode.Height);
        if (!_settings.Fullscreen)
            outputSize = WindowLayout.FitClientInsideDesktop(outputSize.Width, outputSize.Height, desktopMode.Width, desktopMode.Height);
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = outputSize.Width,
            PreferredBackBufferHeight = outputSize.Height,
            SynchronizeWithVerticalRetrace = _settings.VSync,
            // The fixed 2x scene target already provides edge supersampling.
            // Backbuffer MSAA is unnecessary for the final textured composite.
            PreferMultiSampling = false,
            IsFullScreen = _settings.Fullscreen,
            HardwareModeSwitch = false
        };
#if BLAZORGL
        _graphics.GraphicsProfile = GraphicsProfile.HiDef;
#endif
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.Title = "Maximal Bastion";
        // Presentation can run at the display rate while the simulation steps at 60 Hz.
        IsFixedTimeStep = false;
    }

    protected override void Initialize()
    {
        _viewportTransform.Update(_graphics.PreferredBackBufferWidth, _graphics.PreferredBackBufferHeight);
        _input = new InputRouter(_viewportTransform);
        Deactivated += (_, _) =>
        {
            _focusInterrupted = true;
            _input.LoseWindowFocus();
            PersistPendingWindowSize();
        };
        Window.ClientSizeChanged += (_, _) => CaptureWindowedClientSize(scheduleSave: true);
        base.Initialize();
        CaptureWindowedClientSize(scheduleSave: true);
    }

    private bool HasWindowInputFocus() =>
        PlatformServices.InputFocusReader?.Invoke() ?? WindowInputFocus.IsActive(Window.Handle, IsActive);

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
#if BLAZORGL
        _browserScissorRasterizer = new RasterizerState
        {
            CullMode = CullMode.None,
            ScissorTestEnable = true
        };
#endif
        EnsureSceneRenderResources();
        _gameRenderer = new GameRenderer();
        try
        {
            var contentDirectory = Path.Combine(AppContext.BaseDirectory, "ContentData");
            _content = new ContentLoader(contentDirectory).Load();
            var typography = UiTypography.Load(Content);
            var font = typography.Interface;
            _ui = new UIManager(font, typography.Display);
            _ui.ConfigureReleaseNotes(_content.ReleaseNotes);
            _ui.ConfigureMaps(_content.Maps.Values);
            _ui.ConfigureDifficulties(_content.Difficulties.Values);
            _ui.ConfigureChallenges(_content.Challenges.Values);
            _ui.ConfigureTowerNames(_content.Towers.Values);
            _ui.ConfigureMainMenuBattle(_content);
            var desktopMode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            _ui.ConfigureSettings(_settings);
            _ui.SetSaveState(SaveSlotsExistSafely());
            RefreshRunHistoryCache();
            _debug = new DebugOverlay(font);
            _gameRenderer.ReducedEffects = _settings.ReducedEffects;
            SoundEffect? menuMusic = null;
            try { menuMusic = Content.Load<SoundEffect>("Audio/MainMenuLoop"); }
            catch { }
            var gameplayMusic = new List<Song>(GameplayMusicAssets.Length);
            foreach (var asset in GameplayMusicAssets)
            {
                try { gameplayMusic.Add(Content.Load<Song>(asset)); }
                catch { }
            }
            _audio = AudioManager.TryCreate(menuMusic, gameplayMusic);
            if (_audio is not null)
            {
                _audio.SfxVolume = _settings.SfxVolume;
                _audio.MusicVolume = _settings.MusicVolume;
            }
        }
        catch (Exception exception)
        {
            _loadError = exception.Message;
            // Keep a minimal UI alive so a missing data/font error is visible instead of failing silently.
            var font = Content.Load<SpriteFont>(UiTypography.InterfaceAsset);
            _ui = new UIManager(font);
            _debug = new DebugOverlay(font);
        }
    }

    protected override void Update(GameTime gameTime)
    {
#if BLAZORGL
        SynchronizeBrowserDisplayState();
#endif
        UpdateViewportTransform();
        var focused = HasWindowInputFocus();
        var advanceGame = focused && !_focusInterrupted;
        _focusInterrupted = !focused;
        var input = _input.Update(focused);
        if (input.FullscreenPressed) ToggleFullscreenFromHotkey();
        var elapsedSeconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
        AdvanceWindowSizePersistence(elapsedSeconds);
        _ui.AdvanceVisualTime(elapsedSeconds);
        if (_state is GameState.MainMenu or GameState.Tutorials) _ui.AdvanceMainMenuBattle(elapsedSeconds);
        _audio?.Update(elapsedSeconds, _state == GameState.Playing && advanceGame && _ui.Tutorial?.HoldingWave != true);

        if (_loadError is not null)
        {
            if (input.EscapePressed) Exit();
            base.Update(gameTime);
            return;
        }

        var navigationBefore = _ui.CaptureNavigationSnapshot();
        _uiActionAudioPlayed = false;
        switch (_state)
        {
            case GameState.MainMenu:
                HandleMenuAction(WithUiAudio(_ui.HandleMainMenu(input)));
                break;
            case GameState.Tutorials:
                HandleMenuAction(WithUiAudio(_ui.HandleTutorialMenu(input)));
                break;
            case GameState.ReleaseNotes:
                HandleMenuAction(WithUiAudio(_ui.HandleReleaseNotes(input)));
                break;
            case GameState.GameSetup:
                HandleMenuAction(WithUiAudio(_ui.HandleGameSetup(input)));
                break;
            case GameState.LoadingTransition:
                AdvanceLoadingTransition();
                break;
            case GameState.Settings:
                HandleSettingsAction(WithSettingsUiAudio(_ui.HandleSettingsInput(input), input));
                break;
            case GameState.SaveSlots:
                HandleSaveSlotAction(WithUiAudio(_ui.HandleSaveSlots(input)));
                break;
            case GameState.RunHistory:
                HandleRunHistoryAction(WithUiAudio(_ui.HandleRunHistory(input)));
                break;
            case GameState.RunHistoryField:
                UpdateRunHistoryField(input);
                break;
            case GameState.Playing:
                if (advanceGame) UpdatePlaying(input, gameTime);
                break;
            case GameState.Paused:
                if (_session is not null)
                {
                    HandlePauseAction(WithUiAudio(_ui.HandlePausedInput(input, _session)));
                }
                break;
            case GameState.Victory:
            case GameState.Defeat:
                HandleResultAction(WithUiAudio(_ui.HandleResultInput(input, _state == GameState.Victory)));
                break;
            case GameState.DefeatField:
                UpdateDefeatField(input);
                break;
        }

        if (!_uiActionAudioPlayed)
        {
            switch (_ui.NavigationFeedbackSince(navigationBefore, input))
            {
                case UiNavigationFeedback.Navigate: _audio?.PlayUiNavigate(); break;
                case UiNavigationFeedback.Confirm: _audio?.PlayUiConfirm(); break;
                case UiNavigationFeedback.Back: _audio?.PlayUiBack(); break;
            }
        }

        RecordTerminalRun();

        base.Update(gameTime);
    }

    private void UpdateDefeatField(InputSnapshot input)
    {
        if (_session is null) return;
        if (WithUiAudio(_ui.HandleDefeatFieldInput(input)) == UiAction.ViewResults)
        {
            PrepareTerminalResultScreen();
            _state = GameState.Defeat;
            return;
        }
        _session.HandleInspectionInput(input);
    }

    private void UpdatePlaying(InputSnapshot input, GameTime gameTime)
    {
        if (_session is null) return;
        _debug.Update(input);
        var tutorial = _ui.Tutorial;
        var action = WithUiAudio(tutorial is null
            ? _ui.HandleGameplayInput(input, _session)
            : _ui.HandleTutorialInput(input, tutorial));
        if (action == UiAction.DismissCampaignHint) SaveUserSettings();
        if (action == UiAction.Pause)
        {
            _ui.PreparePauseScreen();
            _state = GameState.Paused;
            return;
        }
        if (tutorial is not null)
        {
            if (action == UiAction.MainMenu) BeginMainMenuTransition();
            else if (action is UiAction.OpenGameSetup or UiAction.AdvancedDefense)
            {
                CloseDefense();
                PlatformServices.RuntimeStageSetter?.Invoke("main menu");
                HandleMenuAction(action);
            }
            else tutorial.Update(gameTime.ElapsedGameTime.TotalSeconds);
            return;
        }

        var fieldInput = input.MousePosition.Y < GameConstants.TopBarHeight
            ? input with { MousePosition = new Vector2(-1), LeftPressed = false }
            : input;
        _session.HandleWorldInput(fieldInput);
        _session.Update(gameTime.ElapsedGameTime.TotalSeconds, _afterStep);
        if (_session.IsVictory)
        {
            PrepareTerminalResultScreen();
            _state = GameState.Victory;
        }
        else if (_session.IsDefeat)
        {
            PrepareTerminalResultScreen();
            _state = GameState.Defeat;
        }
    }

    private void HandleMenuAction(UiAction action)
    {
        if (action == UiAction.OpenGameSetup)
        {
            _ui.PrepareGameSetup();
            _state = GameState.GameSetup;
        }
        else if (action == UiAction.Tutorial) _state = GameState.Tutorials;
        else if (action == UiAction.Play) BeginDefenseLoading(null);
        else if (action == UiAction.BasicDefense) BeginDefenseLoading(TutorialKind.Basic);
        else if (action == UiAction.AdvancedDefense) BeginDefenseLoading(TutorialKind.Advanced);
        else if (action == UiAction.ReleaseNotes) _state = GameState.ReleaseNotes;
        else if (action == UiAction.Settings)
        {
            _settingsReturnState = GameState.MainMenu;
            _state = GameState.Settings;
        }
        else if (action == UiAction.LoadGame) OpenSaveSlots(false, GameState.MainMenu);
        else if (action == UiAction.RunHistory) OpenRunHistory();
        else if (action == UiAction.MainMenu) _state = GameState.MainMenu;
        else if (action == UiAction.Exit) Exit();
    }

    private void BeginDefenseLoading(TutorialKind? tutorial)
    {
        PlatformServices.RuntimeStageSetter?.Invoke("defense loading");
        if (!PlatformCapabilities.StagedRuntimeTransitions)
        {
            InitializeDefenseSession(tutorial);
            _state = GameState.Playing;
            PlatformServices.RuntimeStageSetter?.Invoke("gameplay");
            return;
        }

        _pendingTutorial = tutorial;
        _pendingDefenseSaveSlot = null;
        _pendingMainMenuTransition = false;
        _loadingTransitionPhase = 0;
        BeginLoadingPresentation("LOADING DEFENSE SYSTEMS", "PREPARING SELECTED ARENA");
        _state = GameState.LoadingTransition;
    }

    private void AdvanceLoadingTransition()
    {
        if (_pendingMainMenuTransition)
        {
            AdvanceMainMenuTransition();
            return;
        }
        if (_pendingDefenseSaveSlot is int saveSlot)
        {
            AdvanceSaveSlotLoading(saveSlot);
            return;
        }

        switch (_loadingTransitionPhase)
        {
            case 0:
                SetLoadingPresentationStatus("INITIALIZING WAVE SYSTEMS");
                _loadingTransitionPhase = 1;
                return;
            case 1:
                InitializeDefenseSession(_pendingTutorial);
                SetLoadingPresentationStatus("RENDERING DEFENSE GRID");
                _loadingTransitionPhase = 2;
                return;
            case 2:
                // Keep the transition visible for one complete frame after the
                // session is initialized before exposing interactive play.
                SetLoadingPresentationStatus("FINALIZING TOWER WORKSHOP");
                _loadingTransitionPhase = 3;
                return;
            default:
                _pendingTutorial = null;
                _state = GameState.Playing;
                PlatformServices.LoadingTransitionCompleter?.Invoke();
                PlatformServices.RuntimeStageSetter?.Invoke("gameplay");
                return;
        }
    }

    private void BeginSaveSlotLoading(int slot)
    {
        PlatformServices.RuntimeStageSetter?.Invoke("save loading");
        _pendingTutorial = null;
        _pendingDefenseSaveSlot = slot;
        _pendingMainMenuTransition = false;
        _loadingTransitionPhase = 0;
        BeginLoadingPresentation("LOADING SAVED DEFENSE", "PREPARING SAVE SLOT");
        _state = GameState.LoadingTransition;
    }

    private void AdvanceSaveSlotLoading(int slot)
    {
        switch (_loadingTransitionPhase)
        {
            case 0:
                SetLoadingPresentationStatus("READING SAVE SLOT");
                _loadingTransitionPhase = 1;
                return;
            case 1:
                if (!LoadSaveSlot(slot, deferPlaying: true))
                {
                    _pendingDefenseSaveSlot = null;
                    PlatformServices.LoadingTransitionCompleter?.Invoke();
                    return;
                }
                SetLoadingPresentationStatus("RENDERING SAVED DEFENSE");
                _loadingTransitionPhase = 2;
                return;
            case 2:
                SetLoadingPresentationStatus("FINALIZING TOWER WORKSHOP");
                _loadingTransitionPhase = 3;
                return;
            default:
                _pendingDefenseSaveSlot = null;
                _state = GameState.Playing;
                PlatformServices.LoadingTransitionCompleter?.Invoke();
                PlatformServices.RuntimeStageSetter?.Invoke("gameplay");
                return;
        }
    }

    private void BeginMainMenuTransition()
    {
        if (!PlatformCapabilities.StagedRuntimeTransitions)
        {
            CloseDefense();
            _state = GameState.MainMenu;
            PlatformServices.RuntimeStageSetter?.Invoke("main menu");
            return;
        }

        PlatformServices.RuntimeStageSetter?.Invoke("menu loading");
        _pendingTutorial = null;
        _pendingDefenseSaveSlot = null;
        _pendingMainMenuTransition = true;
        _loadingTransitionPhase = 0;
        BeginLoadingPresentation("RETURNING TO MAIN MENU", "CLOSING ACTIVE DEFENSE");
        _state = GameState.LoadingTransition;
    }

    private void AdvanceMainMenuTransition()
    {
        switch (_loadingTransitionPhase)
        {
            case 0:
                SetLoadingPresentationStatus("PREPARING COMMAND CENTER");
                _loadingTransitionPhase = 1;
                return;
            case 1:
                CloseDefense();
                SetLoadingPresentationStatus("FINALIZING MAIN MENU");
                _loadingTransitionPhase = 2;
                return;
            default:
                _pendingMainMenuTransition = false;
                _state = GameState.MainMenu;
                PlatformServices.LoadingTransitionCompleter?.Invoke();
                PlatformServices.RuntimeStageSetter?.Invoke("main menu");
                return;
        }
    }

    private void BeginLoadingPresentation(string title, string status)
    {
        _ui.BeginLoadingTransition(title, status);
        PlatformServices.LoadingTransitionSetter?.Invoke(title, status);
    }

    private void SetLoadingPresentationStatus(string status)
    {
        _ui.SetLoadingTransitionStatus(status);
        PlatformServices.LoadingTransitionSetter?.Invoke(_ui.LoadingTransitionTitle, status);
    }

    private void InitializeDefenseSession(TutorialKind? tutorial)
    {
        var guide = tutorial is { } kind ? new DefenseTutorial(_content, kind) : null;
        AssignSession(guide?.Session ?? new GameSession(_content, _ui.SelectedMapId,
            _ui.SelectedDifficultyId, _ui.SelectedChallengeId), tutorial: guide);
        _activeSaveSlot = null;
    }

    private UiAction WithUiAudio(UiAction action)
    {
        if (action == UiAction.None || _audio is null) return action;
        _uiActionAudioPlayed = true;
        if (action is UiAction.DeleteSaveSlot or UiAction.DeleteRunHistory)
            _audio.PlayUiDelete();
        else if (action is UiAction.CloseSettings or UiAction.CloseSaveSlots or UiAction.CloseRunHistory or
                 UiAction.CloseRunHistoryField or UiAction.MainMenu or UiAction.Exit)
            _audio.PlayUiBack();
        else
            _audio.PlayUiConfirm();
        return action;
    }

    private UiAction WithSettingsUiAudio(UiAction action, InputSnapshot input)
    {
        if (_ui.SelectedSettingsIndex is 3 or 4 &&
            action is (UiAction.PreviewSettings or UiAction.ApplySettings))
        {
            if (input.LeftPressed)
            {
                _uiActionAudioPlayed = true;
                _audio?.PlayUiConfirm();
            }
            return action;
        }
        return WithUiAudio(action);
    }

    private void CloseDefense()
    {
        AssignSession(null);
        _activeSaveSlot = null;
    }

    private void HandlePauseAction(UiAction action)
    {
        switch (action)
        {
            case UiAction.Resume: _state = GameState.Playing; break;
            case UiAction.SaveGame: OpenSaveSlots(true, GameState.Paused); break;
            case UiAction.LoadGame: OpenSaveSlots(false, GameState.Paused); break;
            case UiAction.Settings:
                _settingsReturnState = GameState.Paused;
                _state = GameState.Settings;
                break;
            case UiAction.RestartWave: RestartWave(); break;
            case UiAction.BasicDefense:
            case UiAction.AdvancedDefense:
                HandleMenuAction(action);
                break;
            case UiAction.Restart when _session?.IsSandbox == true: Restart(); break;
            case UiAction.MainMenu: BeginMainMenuTransition(); break;
        }
    }

    private void HandleResultAction(UiAction action)
    {
        switch (action)
        {
            case UiAction.ContinueEndless:
                if (_session?.BeginEndlessMode() == true)
                {
                    _checkpoints.Capture(_session);
                    _state = GameState.Playing;
                }
                break;
            case UiAction.ViewField:
                if (_session?.IsDefeat == true) _state = GameState.DefeatField;
                break;
            case UiAction.RetryWave: RetryWave(); break;
            case UiAction.Restart: Restart(); break;
            case UiAction.MainMenu: BeginMainMenuTransition(); break;
        }
    }

    private void PrepareTerminalResultScreen()
    {
        _ui.PrepareResultScreen(_session?.IsDefeat == true && TryReadRetryCheckpoint(out _) ? _session.CurrentWave : null);
    }

    private bool TryReadRetryCheckpoint(out SaveGameData checkpoint)
    {
        checkpoint = null!;
        if (_session is null) return false;
        if (_checkpoints.ForRetry(_session) is { } current)
        {
            checkpoint = current;
            return true;
        }
        try
        {
            var candidate = SaveGameStore.LoadData(SaveSlotRepository.AutosaveSlot);
            if (!SaveGameStore.IsRetryCheckpointFor(candidate, _session)) return false;
            checkpoint = candidate;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void RetryWave()
    {
        if (_session is null || !TryReadRetryCheckpoint(out var checkpoint))
        {
            PrepareTerminalResultScreen();
            return;
        }

        try
        {
            var restored = WaveCheckpointFlow.RestoreRetry(_content, checkpoint);
            AssignSession(restored, preserveMusic: true, loadedCheckpoint: true);
            _activeSaveSlot = null;
            _ui.SetSaveState(SaveSlotsExistSafely());
            _state = GameState.Playing;
            PlatformServices.RuntimeStageSetter?.Invoke("gameplay");
        }
        catch (Exception exception)
        {
            _ui.SetSaveState(SaveSlotsExistSafely(), $"Retry failed: {exception.GetBaseException().Message}", isError: true);
            PrepareTerminalResultScreen();
        }
    }

    private void RestartWave()
    {
        if (_session is not { CanRestartWave: true }) return;
        var restored = _checkpoints.RestartWave(_content, _session);
        if (restored is null) return;
        AssignSession(restored, preserveMusic: true, loadedCheckpoint: true);
        _state = GameState.Playing;
    }

    private void Restart()
    {
        var mapId = _session?.Map.Definition.Id ?? _ui.SelectedMapId;
        var difficultyId = _session?.DifficultyId ?? _ui.SelectedDifficultyId;
        var challengeId = _session?.ChallengeId ?? _ui.SelectedChallengeId;
        AssignSession(new GameSession(_content, mapId, difficultyId, challengeId));
        _activeSaveSlot = null;
        _state = GameState.Playing;
    }

    private void OpenSaveSlots(bool writeMode, GameState returnState, string? error = null)
    {
        _saveSlotWriteMode = writeMode;
        _saveSlotReturnState = returnState;
        try
        {
            var slots = SaveGameStore.GetSlots();
            if (writeMode) slots = slots.Where(slot => slot.Slot != SaveSlotRepository.AutosaveSlot).ToArray();
            _ui.ConfigureSaveSlots(slots, writeMode, _activeSaveSlot);
            _ui.SetSaveState(SaveSlotsExistSafely(), error, isError: error is not null);
        }
        catch (Exception exception)
        {
            _ui.ConfigureSaveSlots(Array.Empty<SaveSlotInfo>(), writeMode, _activeSaveSlot);
            _ui.SetSaveState(false, $"Save storage unavailable: {exception.GetBaseException().Message}", isError: true);
        }
        _state = GameState.SaveSlots;
    }

    private void HandleSaveSlotAction(UiAction action)
    {
        if (action == UiAction.RunHistory)
        {
            OpenRunHistory();
            return;
        }
        if (action == UiAction.CloseSaveSlots)
        {
            _state = _saveSlotReturnState;
            return;
        }
        if (action == UiAction.DeleteSaveSlot)
        {
            DeleteSaveSlot(_ui.SelectedSaveSlot);
            return;
        }
        if (action == UiAction.DuplicateSaveSlot)
        {
            DuplicateSaveSlot(_ui.SelectedSaveSlot);
            return;
        }
        if (action != UiAction.ConfirmSaveSlot) return;

        var slot = _ui.SelectedSaveSlot;
        if (_saveSlotWriteMode)
        {
            SaveCheckpoint(slot);
            _state = _saveSlotReturnState;
        }
        else if (PlatformCapabilities.StagedRuntimeTransitions)
            BeginSaveSlotLoading(slot);
        else
            LoadSaveSlot(slot);
    }

    private void OpenRunHistory(string? preferredRunId = null)
    {
        _runHistoryReturnState = _state;
        _historyInspectionSession = null;
        try
        {
            _ui.ConfigureRunHistory(RunHistoryStore.GetEntries(), preferredRunId);
            _ui.SetRunHistoryStatus("Completed campaigns and endless progress are recorded locally.");
        }
        catch (Exception exception)
        {
            _ui.ConfigureRunHistory(Array.Empty<RunHistoryEntry>());
            _ui.SetRunHistoryStatus($"History unavailable: {exception.GetBaseException().Message}");
        }
        _state = GameState.RunHistory;
    }

    private void HandleRunHistoryAction(UiAction action)
    {
        if (action == UiAction.ViewRunHistoryField && _ui.SelectedRunHistoryEntry is { } entry)
        {
            try
            {
                _historyInspectionSession = entry.CreateInspectionSession(_content);
                _state = GameState.RunHistoryField;
            }
            catch (Exception exception)
            {
                _ui.SetRunHistoryStatus($"Layout unavailable: {exception.GetBaseException().Message}");
            }
            return;
        }
        if (action == UiAction.CloseRunHistory)
        {
            if (_runHistoryReturnState == GameState.SaveSlots) OpenSaveSlots(_saveSlotWriteMode, _saveSlotReturnState);
            else _state = _runHistoryReturnState;
            return;
        }
        if (action != UiAction.DeleteRunHistory || _ui.SelectedRunHistoryId is not { } runId) return;
        try
        {
            if (RunHistoryStore.Delete(runId))
            {
                var entries = RunHistoryStore.GetEntries();
                _ui.ConfigureRunHistory(entries);
                _ui.SetRunHistoryStatus("Run record deleted.");
            }
        }
        catch (Exception exception)
        {
            _ui.SetRunHistoryStatus($"History delete failed: {exception.GetBaseException().Message}");
        }
    }

    private void UpdateRunHistoryField(InputSnapshot input)
    {
        if (_historyInspectionSession is null)
        {
            _state = GameState.RunHistory;
            return;
        }
        if (WithUiAudio(_ui.HandleRunHistoryFieldInput(input)) == UiAction.CloseRunHistoryField)
        {
            _historyInspectionSession = null;
            _state = GameState.RunHistory;
            return;
        }
        _historyInspectionSession.HandleInspectionInput(input);
    }

    private void RecordTerminalRun()
    {
        if (_session is null || _ui.Tutorial is not null || (!_session.IsVictory && !_session.IsDefeat)) return;
        var resultKey = $"{_session.RunId}:{_session.IsVictory}:{_session.IsDefeat}:{_session.CurrentWave}:{_session.Economy.TotalKills}:{_session.Economy.Lives}";
        if (resultKey == _lastRecordedResultKey) return;
        // Mark the terminal state before touching disk. If local history storage is
        // unavailable, a result screen must not retry the same failed write every frame.
        _lastRecordedResultKey = resultKey;
        try
        {
            RunHistoryStore.Upsert(RunHistoryEntry.FromSession(_session));
            RefreshRunHistoryCache();
        }
        catch
        {
            // A history write must never interrupt or obscure the result screen.
        }
    }

    private void RefreshRunHistoryCache()
    {
        try
        {
            var entries = RunHistoryStore.GetEntries();
            _ui.ConfigureRunHistory(entries);
        }
        catch
        {
            _ui.ConfigureRunHistory(Array.Empty<RunHistoryEntry>());
        }
    }

    private void DeleteSaveSlot(int slot)
    {
        try
        {
            if (!SaveGameStore.Delete(slot))
            {
                _ui.SetSaveState(SaveSlotsExistSafely(), $"{SaveSlotLabel(slot)} is already empty.");
                return;
            }

            if (_activeSaveSlot == slot) _activeSaveSlot = null;
            var slots = SaveGameStore.GetSlots();
            if (_saveSlotWriteMode) slots = slots.Where(candidate => candidate.Slot != SaveSlotRepository.AutosaveSlot).ToArray();
            var preferred = slots.FirstOrDefault(candidate => candidate.Slot >= slot)?.Slot
                ?? slots.LastOrDefault()?.Slot;
            _ui.ConfigureSaveSlots(slots, _saveSlotWriteMode, preferred);
            _ui.SetSaveState(SaveSlotsExistSafely(), $"Deleted {SaveSlotLabel(slot).ToLowerInvariant()}.");
        }
        catch (Exception exception)
        {
            _ui.SetSaveState(SaveSlotsExistSafely(), $"Delete failed: {exception.GetBaseException().Message}", isError: true);
        }
    }

    private void DuplicateSaveSlot(int sourceSlot)
    {
        try
        {
            var destinationSlot = SaveGameStore.Duplicate(sourceSlot);
            var slots = SaveGameStore.GetSlots();
            _ui.ConfigureSaveSlots(slots, false, destinationSlot);
            _ui.SetSaveState(true,
                $"Duplicated {SaveSlotLabel(sourceSlot).ToLowerInvariant()} to slot {destinationSlot}.");
        }
        catch (Exception exception)
        {
            _ui.SetSaveState(SaveSlotsExistSafely(), $"Duplicate failed: {exception.GetBaseException().Message}", isError: true);
        }
    }

    private void WriteAutosave(SaveGameData checkpoint)
    {
        try
        {
            SaveGameStore.WriteAutosave(checkpoint);
            _ui.SetSaveState(true, "");
        }
        catch (Exception exception)
        {
            _ui.SetSaveState(SaveSlotsExistSafely(), $"Save failed: {exception.GetBaseException().Message}", isError: true);
        }
    }

    private void SaveCheckpoint(int slot)
    {
        if (_session is null || !_session.CanSaveCheckpoint) return;
        try
        {
            SaveGameStore.Save(_session, slot);
            _activeSaveSlot = slot;
            _ui.SetSaveState(true, $"Saved wave {_session.CurrentWave} to slot {slot}.");
        }
        catch (Exception exception)
        {
            _ui.SetSaveState(SaveSlotsExistSafely(), $"Save failed: {exception.GetBaseException().Message}", isError: true);
        }
    }

    private bool LoadSaveSlot(int slot, bool deferPlaying = false)
    {
        try
        {
            var restored = SaveGameStore.Load(_content, slot);
            var preserveMusic = _session is not null;
            AssignSession(restored, preserveMusic, loadedCheckpoint: true);
            _activeSaveSlot = slot > SaveSlotRepository.AutosaveSlot ? slot : null;
            _ui.SetSaveState(true, $"Loaded {SaveSlotLabel(slot).ToLowerInvariant()} after wave {restored.CurrentWave}.");
            if (!deferPlaying)
            {
                _state = GameState.Playing;
                PlatformServices.RuntimeStageSetter?.Invoke("gameplay");
            }
            return true;
        }
        catch (Exception exception)
        {
            OpenSaveSlots(_saveSlotWriteMode, _saveSlotReturnState, $"Load failed: {exception.GetBaseException().Message}");
            return false;
        }
    }

    private static bool SaveSlotsExistSafely()
    {
        try { return SaveGameStore.Exists; }
        catch { return false; }
    }

    private static string SaveSlotLabel(int slot) =>
        slot == SaveSlotRepository.AutosaveSlot ? "AUTOSAVE" : $"SLOT {slot}";

    protected override void Draw(GameTime gameTime)
    {
        EnsureSceneRenderResources();
#if BLAZORGL
        GraphicsDevice.SetRenderTarget(null);
        var (backBufferWidth, backBufferHeight) = BrowserBackBufferSize();
        GraphicsDevice.Clear(ColorPalette.Paper);
        _viewportTransform.Update(backBufferWidth, backBufferHeight);
        var backBufferBounds = new Rectangle(
            0,
            0,
            backBufferWidth,
            backBufferHeight);
        GraphicsDevice.ScissorRectangle = Rectangle.Intersect(
            backBufferBounds,
            _viewportTransform.DestinationRectangle);
        _spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            null,
            _browserScissorRasterizer,
            null,
            _viewportTransform.DrawMatrix);
        DrawLogicalScene(gameTime);
        _spriteBatch.End();
#else
        GraphicsDevice.SetRenderTarget(_sceneTarget);
        GraphicsDevice.Clear(ColorPalette.Paper);
        _spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            null,
            null,
            null,
            Matrix.CreateScale(_sceneRenderScale));
        DrawLogicalScene(gameTime);
        _spriteBatch.End();

        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(ColorPalette.Paper);
        _viewportTransform.Update(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
        // The standard color target and non-MSAA backbuffer preserve authored
        // theme values exactly; the 2x scene target provides edge smoothing.
        _spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp);
        _spriteBatch.Draw(_sceneTarget, _viewportTransform.DestinationRectangle, Color.White);
        _spriteBatch.End();
#endif
        base.Draw(gameTime);
    }

    private void DrawLogicalScene(GameTime gameTime)
    {
        if (_loadError is not null)
        {
            _primitives.FillRect(_spriteBatch, new Rectangle(0, 0, GameConstants.LogicalWidth, GameConstants.LogicalHeight), ColorPalette.Paper);
            _primitives.DrawRect(_spriteBatch, new Rectangle(120, 210, 1040, 220), ColorPalette.Coral, 5);
            _spriteBatch.DrawString(Content.Load<SpriteFont>("Fonts/Interface"), "CONTENT ERROR", new Vector2(460, 280), ColorPalette.Ink, 0, Vector2.Zero, 2 * GameConstants.FontDrawScale, SpriteEffects.None, 0);
            _spriteBatch.DrawString(Content.Load<SpriteFont>("Fonts/Interface"), _loadError, new Vector2(120, 350), ColorPalette.Muted, 0, Vector2.Zero, 0.9f * GameConstants.FontDrawScale, SpriteEffects.None, 0);
            return;
        }

        var presentedSession = _state == GameState.RunHistoryField ? _historyInspectionSession : _session;
        if (presentedSession is not null && _state is not (GameState.MainMenu or GameState.LoadingTransition))
        {
            _gameRenderer.Draw(_spriteBatch, _primitives, presentedSession,
                showTransientCombat: _state is not (GameState.DefeatField or GameState.RunHistoryField),
                presentationLeadSeconds: _state == GameState.Playing ? presentedSession.PresentationLeadSeconds : 0,
                pinnedEnemy: _state == GameState.Playing ? _ui.SelectedEnemyIntelTarget(presentedSession) : null);
            if (_state == GameState.Playing || _state == GameState.Paused)
                _debug.Draw(_spriteBatch, _primitives, presentedSession, gameTime.ElapsedGameTime.TotalSeconds > 0 ? (float)(1 / gameTime.ElapsedGameTime.TotalSeconds) : 0);
        }
#if BLAZORGL
        var uiTransform = _viewportTransform.DrawMatrix;
#else
        var uiTransform = Matrix.CreateScale(_sceneRenderScale);
#endif
        _ui.Draw(_spriteBatch, _primitives, _state, presentedSession, uiTransform);
    }

    private void EnsureSceneRenderResources()
    {
#if BLAZORGL
        if (_primitives is null)
            _primitives = new PrimitiveRenderer(GraphicsDevice, GameConstants.RenderScale);
        return;
#else
        var presentation = GraphicsDevice.PresentationParameters;
        var desiredScale = GameConstants.RenderScaleForOutput(
            presentation.BackBufferWidth,
            presentation.BackBufferHeight);
        if (_sceneTarget is not null && !_sceneTarget.IsDisposed &&
            _sceneRenderScale == desiredScale) return;

        var replacementTarget = new RenderTarget2D(
            GraphicsDevice,
            GameConstants.LogicalWidth * desiredScale,
            GameConstants.LogicalHeight * desiredScale,
            false,
            SurfaceFormat.Color,
            DepthFormat.None,
            0,
            RenderTargetUsage.DiscardContents);
        var replacementPrimitives = new PrimitiveRenderer(GraphicsDevice, desiredScale);
        _sceneTarget?.Dispose();
        _primitives?.Dispose();
        _sceneTarget = replacementTarget;
        _primitives = replacementPrimitives;
        _sceneRenderScale = desiredScale;
#endif
    }

    private void HandleSettingsAction(UiAction action)
    {
        if (action == UiAction.ApplySettings) ApplyUserSettings();
        else if (action == UiAction.PreviewSettings) ApplyPresentationSettings();
        else if (action == UiAction.CloseSettings) _state = _settingsReturnState;
    }

    private void ApplyUserSettings()
    {
        _settings.Normalize();
        if (_ui.SelectedSettingsIndex <= 1)
        {
            try
            {
                ApplyGraphicsSettings();
            }
            catch (Exception exception)
            {
                _settings.Fullscreen = false;
                _settings.WindowWidth = GameConstants.LogicalWidth;
                _settings.WindowHeight = GameConstants.LogicalHeight;
                try { ApplyGraphicsSettings(); } catch { }
                try { UserSettingsStore.Save(_settings); } catch { }
                _ui.SetSettingsStatus($"Display mode was unsupported; restored 1280 x 720 windowed. {exception.GetBaseException().Message}");
                return;
            }
        }
        else ApplyPresentationSettings();
        SaveUserSettings();
    }

    private void SaveUserSettings()
    {
        try
        {
            UserSettingsStore.Save(_settings);
            _windowSizeSavePending = false;
            _ui.SetSettingsStatus("");
        }
        catch (Exception exception)
        {
            // A storage failure must not undo a display mode that the graphics
            // device already accepted. Keep it live for this process and give
            // the player an actionable persistence warning.
            _ui.SetSettingsStatus($"Settings applied for this session but could not be saved: {exception.GetBaseException().Message}");
        }
    }

    private void ToggleFullscreenFromHotkey()
    {
#if BLAZORGL
        var browserDisplay = PlatformServices.BrowserDisplayStateReader?.Invoke();
        if (browserDisplay?.Pending == true) return;
#endif
        var previousFullscreen = _settings.Fullscreen;
        _settings.Fullscreen = !previousFullscreen;
        try
        {
            ApplyGraphicsSettings();
            UserSettingsStore.Save(_settings);
            _windowSizeSavePending = false;
            _ui.SetSettingsStatus("");
        }
        catch (Exception exception)
        {
            _settings.Fullscreen = previousFullscreen;
            try { ApplyGraphicsSettings(); } catch { }
            try { UserSettingsStore.Save(_settings); } catch { }
            _ui.SetSettingsStatus($"F11 display change failed; restored the previous mode. {exception.GetBaseException().Message}");
        }
    }

    private void ApplyGraphicsSettings()
    {
#if BLAZORGL
        // Fullscreen requests require a user gesture. Browser-reported canvas
        // dimensions are applied separately when the transition settles.
        PlatformServices.FullscreenSetter?.Invoke(_settings.Fullscreen);
        UpdateViewportTransform();
        ApplyPresentationSettings();
#else
        // Borderless fullscreen must use the desktop-sized backbuffer. Using a
        // smaller remembered window size here leaves SDL's borderless window at desktop
        // size while shrinking only the render surface, which also separates
        // MouseState coordinates from the logical input transform.
        var desktopMode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
        var previousClientBounds = Window.ClientBounds;
        var previousWindowBounds = new Rectangle(
            Window.Position.X,
            Window.Position.Y,
            previousClientBounds.Width,
            previousClientBounds.Height);
        var outputSize = _settings.ResolveBackBufferSize(desktopMode.Width, desktopMode.Height);
        if (!_settings.Fullscreen)
            outputSize = WindowLayout.FitClientInsideDesktop(outputSize.Width, outputSize.Height, desktopMode.Width, desktopMode.Height);
        _graphics.PreferredBackBufferWidth = outputSize.Width;
        _graphics.PreferredBackBufferHeight = outputSize.Height;
        _graphics.SynchronizeWithVerticalRetrace = _settings.VSync;
        _graphics.HardwareModeSwitch = false;
        _graphics.IsFullScreen = _settings.Fullscreen;
        _graphics.ApplyChanges();
        if (!_settings.Fullscreen)
        {
            var resizedClientBounds = Window.ClientBounds;
            Window.Position = WindowLayout.Recenter(
                previousWindowBounds,
                resizedClientBounds.Width,
                resizedClientBounds.Height,
                desktopMode.Width,
                desktopMode.Height);
            CaptureWindowedClientSize(scheduleSave: false);
        }
        _viewportTransform.Update(
            GraphicsDevice.PresentationParameters.BackBufferWidth,
            GraphicsDevice.PresentationParameters.BackBufferHeight);
        ApplyPresentationSettings();
#endif
    }

#if BLAZORGL
    private void SynchronizeBrowserDisplayState()
    {
        var browserDisplay = PlatformServices.BrowserDisplayStateReader?.Invoke();
        if (browserDisplay is null || browserDisplay.Revision == _browserDisplayRevision) return;
        _browserDisplayRevision = browserDisplay.Revision;
        if (browserDisplay.BackBufferWidth > 0 && browserDisplay.BackBufferHeight > 0)
        {
            _browserBackBufferWidth = browserDisplay.BackBufferWidth;
            _browserBackBufferHeight = browserDisplay.BackBufferHeight;
            if (_graphics.PreferredBackBufferWidth != _browserBackBufferWidth ||
                _graphics.PreferredBackBufferHeight != _browserBackBufferHeight)
            {
                _graphics.PreferredBackBufferWidth = _browserBackBufferWidth;
                _graphics.PreferredBackBufferHeight = _browserBackBufferHeight;
                _graphics.ApplyChanges();
            }
        }
        if (browserDisplay.Pending || _settings.Fullscreen == browserDisplay.Active) return;

        _settings.Fullscreen = browserDisplay.Active;
        try
        {
            UserSettingsStore.Save(_settings);
            _windowSizeSavePending = false;
        }
        catch
        {
            // Browser presentation remains authoritative even if persistence is unavailable.
        }
    }

    private (int Width, int Height) BrowserBackBufferSize()
    {
        return (
            Math.Max(1, _browserBackBufferWidth > 0
                ? _browserBackBufferWidth
                : GraphicsDevice.PresentationParameters.BackBufferWidth),
            Math.Max(1, _browserBackBufferHeight > 0
                ? _browserBackBufferHeight
                : GraphicsDevice.PresentationParameters.BackBufferHeight));
    }
#endif

    private void UpdateViewportTransform()
    {
#if BLAZORGL
        var (width, height) = BrowserBackBufferSize();
        _viewportTransform.Update(width, height);
#else
        _viewportTransform.Update(
            GraphicsDevice.PresentationParameters.BackBufferWidth,
            GraphicsDevice.PresentationParameters.BackBufferHeight);
#endif
    }

    private void CaptureWindowedClientSize(bool scheduleSave)
    {
        if (_settings.Fullscreen || _graphics.IsFullScreen) return;
        var bounds = Window.ClientBounds;
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        _viewportTransform.Update(bounds.Width, bounds.Height);
        if (!_settings.CaptureWindowedClientSize(bounds.Width, bounds.Height)) return;
        if (!scheduleSave) return;
        _windowSizeSavePending = true;
        _windowSizeSaveRemaining = WindowSizeSaveDelaySeconds;
    }

    private void AdvanceWindowSizePersistence(float elapsedSeconds)
    {
        if (!_windowSizeSavePending) return;
        _windowSizeSaveRemaining -= Math.Max(0, elapsedSeconds);
        if (_windowSizeSaveRemaining > 0) return;
        PersistPendingWindowSize();
    }

    private void PersistPendingWindowSize()
    {
        if (!_windowSizeSavePending) return;
        _windowSizeSavePending = false;
        try
        {
            UserSettingsStore.Save(_settings);
            if (_state == GameState.Settings) _ui.SetSettingsStatus("");
        }
        catch (Exception exception)
        {
            if (_state == GameState.Settings)
                _ui.SetSettingsStatus($"Window size changed but could not be saved: {exception.GetBaseException().Message}");
        }
    }

    private void ApplyPresentationSettings()
    {
        _gameRenderer.ReducedEffects = _settings.ReducedEffects;
        if (_audio is not null)
        {
            _audio.SfxVolume = _settings.SfxVolume;
            _audio.MusicVolume = _settings.MusicVolume;
        }
    }

#if !BLAZORGL
    protected override void OnExiting(object sender, ExitingEventArgs args)
    {
        PersistPendingWindowSize();
        base.OnExiting(sender, args);
    }
#endif

    private void AssignSession(GameSession? session, bool preserveMusic = false, bool loadedCheckpoint = false,
        DefenseTutorial? tutorial = null)
    {
        _session = session;
        if (_ui is not null) _ui.Tutorial = tutorial;
        if (tutorial is null && !loadedCheckpoint && session is { CurrentWave: 0 })
            _checkpoints.BeginRun(session);
        else
            _checkpoints.Reset(loadedCheckpoint ? session : null);
        _lastRecordedResultKey = "";
        if (session is not null)
        {
            _audio?.Attach(session, preserveMusic);
        }
        else _audio?.Detach(preserveMusic);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            CloseDefense();
            _audio?.Dispose();
            _sceneTarget?.Dispose();
            _primitives?.Dispose();
#if BLAZORGL
            _browserScissorRasterizer?.Dispose();
#endif
        }
        base.Dispose(disposing);
    }
}
