using MaximalBastion.Core;
using MaximalBastion.Analytics;
using MaximalBastion.Data;
using MaximalBastion.Enemies;
using MaximalBastion.Effects;
using MaximalBastion.Multiplayer;
using MaximalBastion.Persistence;
using MaximalBastion.Rendering;
using MaximalBastion.Towers;
using MaximalBastion.Tactics;
using MaximalBastion.Waves;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.UI;

public enum UiAction
{
    None,
    OpenSoloSetup,
    OpenCoOpSetup,
    Play,
    ReleaseNotes,
    Settings,
    PreviewSettings,
    ApplySettings,
    CloseSettings,
    CoOp,
    HostCoOp,
    JoinCoOp,
    Pause,
    Resume,
    SaveGame,
    LoadGame,
    ConfirmSaveSlot,
    HostSavedGame,
    DuplicateSaveSlot,
    DeleteSaveSlot,
    CloseSaveSlots,
    RunHistory,
    ViewRunHistoryField,
    CloseRunHistoryField,
    DeleteRunHistory,
    CloseRunHistory,
    Restart,
    RetryWave,
    ContinueEndless,
    ViewField,
    ViewResults,
    MainMenu,
    Exit
}

public sealed partial class UIManager
{
    internal static readonly Rectangle HudThreatBounds = new(335, 6, 101, 44);
    internal static readonly Rectangle HudRunSetupBounds = new(860, 6, 368, 44);
    internal static readonly Rectangle SandboxWavePreviousBounds = new(1120, 59, 36, 28);
    internal static readonly Rectangle SandboxWaveNextBounds = new(1160, 59, 36, 28);
    internal static readonly Rectangle SandboxWaveSignalsBounds = new(1200, 59, 68, 28);
    internal static readonly Rectangle CoOpTacticalTitleBounds = new(980, 56, 140, 42);
    internal static readonly Rectangle CoOpLinkStatusBounds = new(1128, 59, 140, 17);
    internal static readonly Rectangle CoOpReadyStatusBounds = new(1128, 78, 140, 17);
    internal static readonly Rectangle CoOpPauseResumeBounds = new(986, 196, 268, 46);
    internal static readonly Rectangle CoOpPauseRestartBounds = new(986, 254, 268, 42);
    internal static readonly Rectangle CoOpPauseMenuBounds = new(986, 308, 268, 42);
    internal static readonly Rectangle MainMenuLeftDefenseBounds = new(32, 70, 235, 594);
    internal static readonly Rectangle MainMenuRightDefenseBounds = new(1013, 70, 235, 594);

    // Intel icons use a fixed header footprint rather than their battlefield
    // size. An 18px body plus the optional 6px ring leaves clear padding from
    // the card border, title, and first detail row.
    private const int TowerIntelIconRadiusCap = 18;
    internal const int TowerProgressionWidth = 220;
    internal const float TowerProgressionScale = .60f;
    internal static readonly Rectangle TowerHeaderAction = new(1190, 482, 66, 19);
    private static readonly Vector2 TowerIntelIconCenter = new(1000, 503);
    private readonly SpriteFont _font;
    private readonly SpriteFont _displayFont;
    private readonly float _displayRasterScale;
    private readonly Dictionary<string, Rectangle> _towerCards = new(StringComparer.OrdinalIgnoreCase);
    private Rectangle _startWaveButton;
    private Rectangle _speedButton;
    private Rectangle _pauseButton;
    private Rectangle _targetButton;
    private readonly Dictionary<TargetMode, Rectangle> _targetModeButtons = new();
    private Rectangle _targetPickerBounds;
    private bool _targetPickerOpen;
    private int _targetPickerTowerId;
    private Rectangle _upgradeButton;
    private Rectangle _sellButton;
    private Rectangle _specializationAButton;
    private Rectangle _specializationBButton;
    private Rectangle _emergencyButton;
    private Rectangle _generatorButton;
    private Rectangle _overdriveButton;
    private Rectangle _autoProtocolButton;
    private Rectangle _sandboxEnemyPreviousButton;
    private Rectangle _sandboxEnemyNextButton;
    private Rectangle _sandboxGroupButton;
    private Rectangle _sandboxRankButton;
    private Rectangle _sandboxHealthButton;
    private Rectangle _sandboxSignalButton;
    private Rectangle _sandboxSpawnButton;
    private Rectangle _sandboxClearTowersButton;
    private Rectangle _sandboxResetButton;
    private Rectangle _sandboxProtocolButton;
    private Rectangle _sandboxToggleTowerButton;
    private Rectangle _sandboxRemoveTowerButton;
    private Rectangle _sandboxWavePreviousButton;
    private Rectangle _sandboxWaveNextButton;
    private Rectangle _sandboxWaveSignalsButton;
    private string? _hoveredTowerCardId;
    private TowerLevelDefinition? _hoveredUpgradePreview;
    private string? _hoveredUpgradePreviewLabel;
    private PowerNodeData? _hoveredPowerNode;
    private readonly List<(string Id, string Name, string PathStyle, IReadOnlyList<Vector2> Path)> _maps = new();
    private readonly List<DifficultyDefinition> _difficulties = new();
    private readonly List<ChallengeDefinition> _challenges = new();
    private int _selectedMapIndex;
    private int _selectedDifficultyIndex;
    private int _selectedChallengeIndex;
    private int _sandboxEnemyIndex;
    private int _sandboxGroupIndex;
    private int _sandboxRankIndex;
    private int _sandboxHealthIndex;
    private int _sandboxSignalIndex;
    private int _sandboxWaveNumber = 1;
    private TacticalPlacementKind _hoveredTacticalPlacement;
    private string _joinHostInput = "";
    private string _joinCodeInput = "";
    private bool _editingJoinCode;
    private int _coOpMenuSelection;
    private string _coOpLobbyCopyStatus = "CLICK CODE OR CTRL+C TO COPY";
    private int _coOpWaveReadyMask;
    private bool _coOpWaveStartQueued;
    private bool _coOpEarlyBonusQueued;
    private bool _coOpPeerConnected;
    private bool _coOpResyncing;
    private float _coOpLinkSilenceSeconds;
    private Vector2? _remoteCoOpCursor;
    private int _remoteCoOpCursorPlayerId;
    private int _remoteCoOpSelectedTowerId;
    private string _remoteCoOpPlacementTowerId = "";
    private TacticalPlacementKind _remoteCoOpTacticalPlacement;
    private bool _remoteCoOpHasPlacementPreview;
    private Vector2 _remoteCoOpPlacementPreviewPosition;
    private bool _saveAvailable;
    private string _persistenceStatus = "";
    private bool _saveStatusIsError;
    private IReadOnlyList<SaveSlotInfo> _saveSlots = Array.Empty<SaveSlotInfo>();
    private bool _saveSlotWriteMode;
    private int _selectedSaveSlot = 1;
    private int _saveSlotPage;
    private bool _saveSlotDeleteArmed;
    private const float LoadDoubleClickSeconds = 0.5f;
    private const int LoadDoubleClickTolerance = 4;
    private float _loadDoubleClickRemaining;
    private Point _firstLoadClickPosition;
    private bool _restartArmed;
    private int? _retryCheckpointWave;
    private bool _retryContinuesSolo;
    private List<RunHistoryEntry> _runHistory = [];
    private int _selectedRunHistoryIndex;
    private int _runHistoryPage;
    private bool _runHistoryDeleteArmed;
    private bool _runHistoryDetailOpen;
    private RunHistoryTowerEntry[] _historyTowers = [];
    private int _historyTowerIndex;
    private bool _runHistoryCareerOpen;
    private int _careerMedalPage;
    private int _careerAchievementPage;
    private string _runHistoryStatus = "Completed campaigns and endless progress are recorded locally.";
    private bool _readOnlyInspection;
    private bool _archivedLayoutInspection;
    private float _visualTimeSeconds;
    private Vector2 _hudPointer = new(-1, -1);
    private bool _hudPressed;
    private GameSession? _resourceSession;
    private int _previousCredits;
    private int _creditChange;
    private float _creditPulse;
    private int _lastLives;
    private int _livesLost;
    private float _lifeNotice;
    private int _lastInventory;
    private float _plateNotice;
    private MainMenuBattleScene? _mainMenuBattleScene;
    private ReleaseNotesCatalog _releaseNotes = new();

    public int RemoteCoOpSelectedTowerId => _remoteCoOpSelectedTowerId;
    internal bool IsTargetPickerOpen => _targetPickerOpen;
    internal Rectangle TargetPickerBounds => _targetPickerBounds;
    internal Rectangle TargetButtonBounds => _targetButton;
    internal Rectangle UpgradeButtonBounds => _upgradeButton;
    internal Rectangle SellButtonBounds => _sellButton;
    internal Rectangle ProtocolButtonBounds => _overdriveButton;
    internal Rectangle AutoProtocolButtonBounds => _autoProtocolButton;
    internal int CareerMedalPage => _careerMedalPage;
    internal int CareerAchievementPage => _careerAchievementPage;
    internal IReadOnlyDictionary<TargetMode, Rectangle> TargetModeButtonBounds => _targetModeButtons;
    internal Rectangle MainMenuReleaseNotesBounds => _mainMenuReleaseNotesButton;
    private UserSettings _settings = new();
    private string _settingsStatus = "";
    private bool _setupForCoOp;
    private int _settingsSelection;
    private int _activeVolumeSlider = -1;
    private int _resultMenuSelection;
    private readonly Dictionary<string, string> _towerDisplayNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Rectangle _mainMenuReleaseNotesButton = new(530, 668, 220, 25);
    private readonly Rectangle _releaseNotesBackButton = new(500, 520, 280, 46);
    private const int SetupActionTop = 579;
    private readonly Rectangle _setupConfirmButton = new(438, SetupActionTop, 270, 46);
    private readonly Rectangle _setupBackButton = new(722, SetupActionTop, 120, 46);
    private readonly Rectangle[] _saveSlotRows =
    {
        new(330, 130, 620, 66),
        new(330, 206, 620, 66),
        new(330, 282, 620, 66),
        new(330, 358, 620, 66),
        new(330, 434, 620, 66)
    };
    private readonly Rectangle _saveSlotConfirmButton = new(330, 520, PlatformCapabilities.OnlineCoOp ? 140 : 200, 46);
    private readonly Rectangle _saveSlotHostButton = new(480, 520, 140, 46);
    private readonly Rectangle _saveSlotDuplicateButton = PlatformCapabilities.OnlineCoOp
        ? new Rectangle(630, 520, 140, 46)
        : new Rectangle(540, 520, 200, 46);
    private readonly Rectangle _saveSlotDeleteButton = PlatformCapabilities.OnlineCoOp
        ? new Rectangle(780, 520, 170, 46)
        : new Rectangle(750, 520, 200, 46);
    private readonly Rectangle _saveSlotWriteConfirmButton = new(330, 520, 400, 46);
    private readonly Rectangle _saveSlotWriteDeleteButton = new(740, 520, 210, 46);
    private readonly Rectangle _saveSlotPreviousButton = new(330, 582, 160, 44);
    private readonly Rectangle _saveSlotBackButton = new(500, 582, 280, 44);
    private readonly Rectangle _saveSlotNextButton = new(790, 582, 160, 44);
    private readonly Rectangle _saveSlotHistoryButton = new(990, 51, 190, 38);
    private readonly Rectangle _runHistoryViewButton = new(330, 520, 300, 46);
    private readonly Rectangle _runHistoryDeleteButton = new(640, 520, 310, 46);
    private readonly Rectangle _runHistoryCareerButton = new(990, 51, 190, 38);
    private readonly Rectangle _runHistoryLayoutButton = new(340, 650, 280, 42);
    private readonly Rectangle _runHistoryDetailBackButton = new(660, 650, 280, 42);
    private readonly Rectangle _runHistoryCareerBackButton = new(500, 650, 280, 42);
    private readonly Rectangle _careerMedalPreviousButton = new(1040, 590, 44, 32);
    private readonly Rectangle _careerMedalNextButton = new(1160, 590, 44, 32);
    private readonly Rectangle _careerAchievementPreviousButton = new(1040, 590, 44, 32);
    private readonly Rectangle _careerAchievementNextButton = new(1160, 590, 44, 32);
    private readonly Rectangle _hostCoOpButton = new(500, 216, 280, 46);
    private readonly Rectangle _joinHostField = new(500, 326, 280, 42);
    private readonly Rectangle _joinCodeField = new(500, 394, 280, 42);
    private readonly Rectangle _joinCoOpButton = new(500, 456, 280, 46);
    private readonly Rectangle _backButton = new(500, 518, 280, 44);
    private readonly Rectangle _coOpLobbyCodeButton = new(500, 270, 280, 64);
    private readonly Rectangle _coOpReconnectCodeButton = new(500, 370, 280, 46);
    internal static readonly Rectangle PausePanelBounds = new(420, 108, 440, 504);
    internal static readonly Rectangle PauseGameTimeBounds = new(450, 194, 380, 24);
    internal static readonly Rectangle PauseResumeBounds = new(460, 246, 360, 48);
    internal static readonly Rectangle PauseSettingsBounds = new(460, 306, 360, 42);
    internal static readonly Rectangle PauseSaveBounds = new(460, 360, 360, 42);
    internal static readonly Rectangle PauseLoadBounds = new(460, 414, 360, 42);
    internal static readonly Rectangle PauseRestartBounds = new(460, 468, 360, 42);
    internal static readonly Rectangle PauseMainMenuBounds = new(460, 522, 360, 42);
    internal static readonly Rectangle PauseRestartConfirmationBounds = new(460, 577, 360, 30);
    private readonly Rectangle _resultContinueButton = new(296, 580, 206, 46);
    private readonly Rectangle _resultRestartButton = new(518, 580, 206, 46);
    private readonly Rectangle _resultMenuButton = new(740, 580, 206, 46);
    private readonly Rectangle _defeatFieldButton = new(296, 580, 158, 46);
    private readonly Rectangle _defeatRetryButton = new(472, 580, 158, 46);
    private readonly Rectangle _defeatRestartButton = new(648, 580, 158, 46);
    private readonly Rectangle _defeatMenuButton = new(824, 580, 158, 46);
    private readonly Rectangle _fieldResultsButton = new(630, 9, 176, 38);
    private readonly Rectangle _coOpPausedBanner = new(350, 68, 260, 26);
    private readonly Rectangle _windowModeButton = new(350, 242, 580, 54);
    private readonly Rectangle _vsyncButton = new(350, 312, 580, 54);
    private readonly Rectangle _effectsButton = new(350, 382, 580, 54);
    private readonly Rectangle _autoStartButton = new(350, 242, 580, 54);
    private readonly Rectangle _hotkeyBadgesButton = new(350, 312, 580, 54);
    private readonly Rectangle _volumeButton = new(350, 242, 580, 54);
    private readonly Rectangle _musicVolumeButton = new(350, 312, 580, 54);
    private readonly Rectangle _settingsBackButton = new(500, 526, 280, 48);
    private static readonly int[] SandboxGroupSizes = [1, 5, 12];
    private static readonly EnemySignalRole[] SandboxSignals = Enum.GetValues<EnemySignalRole>();

    public string JoinHostInput => _joinHostInput;
    public string JoinCodeInput => _joinCodeInput;
    public string CoOpLobbyTitle { get; private set; } = "PREPARING ONLINE CO-OP";
    public string CoOpLobbyDetail { get; private set; } = "Starting the internet connection...";
    public string CoOpLobbyCode { get; private set; } = "";
    public string CoOpLobbyCopyStatus => _coOpLobbyCopyStatus;
    public string SelectedMapId => _maps.Count == 0 ? "foundry_loop" : _maps[_selectedMapIndex].Id;
    public string SelectedMapName => _maps.Count == 0 ? "Cinderworks" : _maps[_selectedMapIndex].Name;
    public string SelectedDifficultyId => _difficulties.Count == 0 ? DifficultyCatalog.DefaultId : _difficulties[_selectedDifficultyIndex].Id;
    public string SelectedDifficultyName => _difficulties.Count == 0 ? "Medium" : _difficulties[_selectedDifficultyIndex].DisplayName;
    public string SelectedChallengeId => _challenges.Count == 0 ? ChallengeCatalog.DefaultId : _challenges[_selectedChallengeIndex].Id;
    public string SelectedChallengeName => _challenges.Count == 0 ? "Standard" : _challenges[_selectedChallengeIndex].DisplayName;
    public int SelectedSaveSlot => _selectedSaveSlot;
    public string? SelectedRunHistoryId => SelectedRunHistoryEntry?.RunId;
    public RunHistoryEntry? SelectedRunHistoryEntry => _runHistory.Count == 0 ? null : _runHistory[_selectedRunHistoryIndex];
    public bool IsRunHistoryDetailOpen => _runHistoryDetailOpen;
    public bool IsRunHistoryCareerOpen => _runHistoryCareerOpen;
    public int SelectedSettingsIndex => _settingsSelection;
    public int SelectedSandboxWave => _sandboxWaveNumber;

    public void ConfigureSettings(UserSettings settings)
    {
        _settings = settings;
        _activeVolumeSlider = -1;
    }
    public void SetSettingsStatus(string status) => _settingsStatus = status;

    public void AdvanceVisualTime(float elapsedSeconds)
    {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds <= 0) return;
        _visualTimeSeconds = (_visualTimeSeconds + Math.Min(elapsedSeconds, 0.25f)) % 120f;
        AdvanceTooltip(elapsedSeconds);
        _creditPulse = MathF.Max(0, _creditPulse - elapsedSeconds);
        _lifeNotice = MathF.Max(0, _lifeNotice - elapsedSeconds);
        _plateNotice = MathF.Max(0, _plateNotice - elapsedSeconds);
        _loadDoubleClickRemaining = MathF.Max(0, _loadDoubleClickRemaining - elapsedSeconds);
    }

    public void ConfigureMainMenuBattle(GameContent content, int? randomSeed = null) =>
        _mainMenuBattleScene = new MainMenuBattleScene(content, randomSeed);

    public void AdvanceMainMenuBattle(float elapsedSeconds) =>
        _mainMenuBattleScene?.Update(elapsedSeconds);

    internal int MainMenuBattleKills => _mainMenuBattleScene?.EnemiesKilled ?? 0;
    internal int MainMenuBattleEscapes => _mainMenuBattleScene?.EnemiesEscaped ?? 0;
    internal IReadOnlyList<int> MainMenuBattleTowerLevels => _mainMenuBattleScene?.TowerLevels ?? [];
    internal IReadOnlyList<string> MainMenuBattleTowerKinds => _mainMenuBattleScene?.TowerKinds ?? [];
    internal IReadOnlyList<int> MainMenuBattleTowerCounts => _mainMenuBattleScene?.TowerCounts ?? [];
    internal IReadOnlyList<int> MainMenuBattleEnemyCounts => _mainMenuBattleScene?.EnemyCounts ?? [];
    internal IReadOnlyList<int> MainMenuBattleHealthBarCounts => _mainMenuBattleScene?.HealthBarCounts ?? [];

    public void PreparePauseScreen()
    {
        _restartArmed = false;
    }

    public void PrepareResultScreen(int? retryCheckpointWave = null, bool retryContinuesSolo = false)
    {
        _resultMenuSelection = 0;
        _resultDetails = false;
        _restartArmed = false;
        _retryCheckpointWave = retryCheckpointWave;
        _retryContinuesSolo = retryCheckpointWave.HasValue && retryContinuesSolo;
    }

    public const string RestartPreservationLabel = "Manual saves are kept.";

    public static string CoOpWaveButtonLabel(int localPlayerId, int currentWave, int readyMask,
        bool startQueued, bool earlyBonusQueued, float intermissionRemaining)
    {
        if (startQueued) return earlyBonusQueued ? $"STARTING | +{GameConstants.EarlyStartBonus} LOCKED" : "STARTING | NO BONUS";
        var otherPlayer = localPlayerId == 1 ? 2 : 1;
        var localReady = localPlayerId is 1 or 2 && (readyMask & (1 << (localPlayerId - 1))) != 0;
        var otherReady = (readyMask & (1 << (otherPlayer - 1))) != 0;
        var action = localReady ? $"WAIT P{otherPlayer}" : otherReady ? $"JOIN P{otherPlayer}" : "READY";
        var earlyStatus = EarlyCallStatus(currentWave, intermissionRemaining);
        return string.IsNullOrEmpty(earlyStatus)
            ? action == "READY" ? "READY WAVE" : action
            : $"{action} | {earlyStatus}";
    }

    public static string SoloWaveButtonLabel(MaximalBastion.GameSession session, bool autoStartWaves,
        int autoStartDelaySeconds = 0)
    {
        if (!session.CanStartWave) return "IN WAVE";
        if (session.IntermissionRemaining <= 0)
            return autoStartWaves && session.CurrentWave > 0 ? "AUTO STARTING" : "START WAVE";
        if (!autoStartWaves || session.CurrentWave <= 0)
            return $"EARLY +{GameConstants.EarlyStartBonus}  {MathF.Ceiling(session.IntermissionRemaining):0}s";

        var boundedDelay = Math.Clamp(autoStartDelaySeconds, 0, (int)GameConstants.IntermissionSeconds);
        var elapsedIntermission = GameConstants.IntermissionSeconds - session.IntermissionRemaining;
        var automaticRemaining = MathF.Max(0, boundedDelay - elapsedIntermission);
        return automaticRemaining <= 0.001f
            ? "AUTO STARTING"
            : $"AUTO {MathF.Ceiling(automaticRemaining):0}s | +{GameConstants.EarlyStartBonus} NOW";
    }

    public static string CoOpReadyStatusLabel(int readyMask)
    {
        var p1 = (readyMask & 0b01) != 0 ? "READY" : "WAIT";
        var p2 = (readyMask & 0b10) != 0 ? "READY" : "WAIT";
        return $"P1 {p1} | P2 {p2}";
    }

    public static string CoOpLinkStatusLabel(bool connected, bool resyncing, float silenceSeconds)
    {
        if (!connected) return "WAITING FOR P2";
        if (resyncing) return "P1 + P2 | RESYNC";
        var silence = float.IsFinite(silenceSeconds) ? MathF.Max(0, silenceSeconds) : 0;
        if (silence < 1.5f) return "P1 + P2 | LIVE";
        if (silence < 5f) return $"LINK DELAY | {MathF.Ceiling(silence):0}s";
        return $"LINK STALLED | {MathF.Ceiling(silence):0}s";
    }

    public static string CoOpSidebarLinkStatusLabel(bool connected, bool resyncing, float silenceSeconds)
    {
        if (!connected) return "WAITING P2";
        if (resyncing) return "RESYNC";
        var silence = float.IsFinite(silenceSeconds) ? MathF.Max(0, silenceSeconds) : 0;
        if (silence < 1.5f) return "P1+P2 LIVE";
        if (silence < 5f) return $"DELAY {MathF.Ceiling(silence):0}s";
        return $"STALLED {MathF.Ceiling(silence):0}s";
    }

    public static string PulsePlateButtonLabel(MaximalBastion.GameSession session)
    {
        var definition = session.Content.Tactics.EmergencyDefense;
        var field = $"FIELD {session.EmergencyDefenses.Count}/{definition.MaximumActive}";
        if (session.IsSandbox) return $"UNLIMITED PLATES | {field}";
        if (session.EmergencyInventory == 0 && session.Waves.IsActive && session.EmergencyDefenses.Count < definition.MaximumActive)
            return $"BUY 1 PLATE FOR {session.CurrentEmergencyDirectPurchaseCost} | {field}";
        if (session.Generator is { } forge)
            return $"{session.EmergencyInventory}/{forge.Level.Capacity} PLATES STORED | {field}";
        var unit = session.EmergencyInventory == 1 ? "PLATE" : "PLATES";
        return $"{session.EmergencyInventory} {unit} STORED | {field}";
    }

    private static string EarlyCallStatus(int currentWave, float intermissionRemaining) =>
        currentWave <= 0 ? "" : intermissionRemaining > 0
            ? $"EARLY +{GameConstants.EarlyStartBonus} | {MathF.Ceiling(intermissionRemaining):0}s"
            : "BONUS EXPIRED";

    public UIManager(SpriteFont font, SpriteFont? displayFont = null)
    {
        _font = font;
        _displayFont = displayFont ?? font;
        _displayRasterScale = displayFont is null ? 1f : UiTypography.DisplayRasterScale;
    }

    public void ConfigureReleaseNotes(ReleaseNotesCatalog releaseNotes) =>
        _releaseNotes = releaseNotes ?? throw new ArgumentNullException(nameof(releaseNotes));

    public void SetSaveState(bool available, string? status = null, bool isError = false)
    {
        _saveAvailable = available;
        _persistenceStatus = status ?? "";
        _saveStatusIsError = isError;
    }

    public void ConfigureSaveSlots(IReadOnlyList<SaveSlotInfo> slots, bool writeMode, int? activeSlot = null)
    {
        _saveSlots = slots.OrderBy(slot => slot.Slot).ToArray();
        _saveSlotWriteMode = writeMode;
        _saveSlotDeleteArmed = false;
        _loadDoubleClickRemaining = 0;
        int? preferred = activeSlot is { } requested && _saveSlots.Any(slot => slot.Slot == requested)
            ? requested
            : null;
        if (preferred is null)
            preferred = writeMode
                ? _saveSlots.FirstOrDefault(slot => !slot.IsOccupied)?.Slot
                : _saveSlots.FirstOrDefault(slot => slot.IsOccupied && slot.Error is null)?.Slot;
        preferred ??= _saveSlots.FirstOrDefault()?.Slot ?? 1;
        _selectedSaveSlot = preferred.Value;
        var selectedIndex = Math.Max(0, _saveSlots.ToList().FindIndex(slot => slot.Slot == _selectedSaveSlot));
        _saveSlotPage = selectedIndex / _saveSlotRows.Length;
    }

    public void ConfigureRunHistory(IReadOnlyList<RunHistoryEntry> entries, string? preferredRunId = null)
    {
        _runHistory = entries.OrderByDescending(entry => entry.CompletedAtUtc).ToList();
        _runHistoryDeleteArmed = false;
        _runHistoryDetailOpen = false;
        _runHistoryCareerOpen = false;
        _careerMedalPage = 0;
        _careerAchievementPage = 0;
        _selectedRunHistoryIndex = preferredRunId is null ? 0 : Math.Max(0, _runHistory.FindIndex(entry => entry.RunId == preferredRunId));
        _runHistoryPage = _selectedRunHistoryIndex / _saveSlotRows.Length;
    }

    public static string BestRunLabel(IEnumerable<RunHistoryEntry> entries, string mapId, string difficultyId, string challengeId)
    {
        var best = entries
            .Where(entry => entry.MapId.Equals(mapId, StringComparison.OrdinalIgnoreCase) &&
                            entry.DifficultyId.Equals(difficultyId, StringComparison.OrdinalIgnoreCase) &&
                            entry.ChallengeId.Equals(challengeId, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(entry => entry.CurrentWave)
            .ThenByDescending(entry => entry.IsEndless)
            .ThenByDescending(entry => entry.Victory)
            .ThenByDescending(entry => entry.Lives)
            .FirstOrDefault();
        if (best is null) return "";
        if (best.IsEndless) return $"BEST ENDLESS {best.CurrentWave}";
        return best.Victory ? "BEST CAMPAIGN CLEAR" : $"BEST WAVE {best.CurrentWave}";
    }

    public void SetRunHistoryStatus(string status)
    {
        if (!string.IsNullOrWhiteSpace(status)) _runHistoryStatus = status;
    }

    public void ConfigureMaps(IEnumerable<MapDefinition> maps)
    {
        _maps.Clear();
        _maps.AddRange(maps.OrderBy(x => MapSelectionOrder(x.Id))
            .ThenBy(x => x.DisplayName)
            .Select(x => (x.Id, x.DisplayName, x.PathVisual.Style,
                (IReadOnlyList<Vector2>)x.Path.Select(point => point.ToVector2()).ToArray())));
        _selectedMapIndex = Math.Clamp(_selectedMapIndex, 0, Math.Max(0, _maps.Count - 1));
    }

    public void ConfigureDifficulties(IEnumerable<DifficultyDefinition> difficulties)
    {
        _difficulties.Clear();
        _difficulties.AddRange(difficulties.OrderBy(x => DifficultyOrder(x.Id)).ThenBy(x => x.DisplayName));
        var defaultIndex = _difficulties.FindIndex(x => x.Id.Equals(DifficultyCatalog.DefaultId, StringComparison.OrdinalIgnoreCase));
        _selectedDifficultyIndex = defaultIndex >= 0 ? defaultIndex : 0;
    }

    public void ConfigureChallenges(IEnumerable<ChallengeDefinition> challenges)
    {
        _challenges.Clear();
        _challenges.AddRange(challenges.OrderBy(ChallengeOrder)
            .ThenBy(challenge => challenge.DisplayName));
        var defaultIndex = _challenges.FindIndex(challenge => challenge.Id.Equals(ChallengeCatalog.DefaultId, StringComparison.OrdinalIgnoreCase));
        _selectedChallengeIndex = defaultIndex >= 0 ? defaultIndex : 0;
    }

    public void ConfigureTowerNames(IEnumerable<TowerDefinition> towers)
    {
        _towerDisplayNames.Clear();
        foreach (var tower in towers) _towerDisplayNames[tower.Id] = tower.DisplayName;
    }

    public UiAction HandleMainMenu(InputSnapshot input)
    {
        _hudPointer = input.IsMouseOverLogicalCanvas ? input.MousePosition : new Vector2(-1, -1);
        _hudPressed = input.LeftPressed;
        if (!input.LeftPressed) return UiAction.None;
        var point = input.MousePosition.ToPoint();
        if (_mainMenuReleaseNotesButton.Contains(point)) return UiAction.ReleaseNotes;
        foreach (var item in MainMenuActions())
            if (MainMenuActionBounds(item.Action).Contains(point)) return item.Action == UiAction.LoadGame && !_saveAvailable ? UiAction.None : item.Action;
        return UiAction.None;
    }

    public UiAction HandleReleaseNotes(InputSnapshot input)
    {
        _hudPointer = input.IsMouseOverLogicalCanvas ? input.MousePosition : new Vector2(-1, -1);
        _hudPressed = input.LeftPressed;
        if (input.EscapePressed || input.PausePressed || input.RightPressed) return UiAction.MainMenu;
        return input.LeftPressed && _releaseNotesBackButton.Contains(input.MousePosition.ToPoint())
            ? UiAction.MainMenu
            : UiAction.None;
    }

    public void PrepareGameSetup(bool forCoOp)
    {
        _setupForCoOp = forCoOp;
        ResetTooltip();
        if (forCoOp && _challenges.ElementAtOrDefault(_selectedChallengeIndex)?.IsSandbox == true)
        {
            var defaultIndex = _challenges.FindIndex(challenge => challenge.Id.Equals(ChallengeCatalog.DefaultId, StringComparison.OrdinalIgnoreCase));
            _selectedChallengeIndex = defaultIndex >= 0 ? defaultIndex : 0;
        }
    }

    public UiAction HandleGameSetup(InputSnapshot input)
    {
        _hudPointer = input.IsMouseOverLogicalCanvas ? input.MousePosition : new Vector2(-1, -1);
        _hudPressed = input.LeftPressed;
        if (input.EscapePressed)
        {
            ResetTooltip();
            return _setupForCoOp ? UiAction.CoOp : UiAction.MainMenu;
        }
        var point = _hudPointer.ToPoint();
        for (var index = 0; index < _difficulties.Count; index++)
        {
            var option = SetupCardRectangle(1, index, _difficulties.Count);
            if (!option.Contains(point)) continue;
            if (input.LeftPressed) _selectedDifficultyIndex = index;
            return UiAction.None;
        }
        var setupChallenges = SetupChallenges();
        for (var index = 0; index < setupChallenges.Count; index++)
        {
            var option = SetupCardRectangle(2, index, setupChallenges.Count);
            if (!option.Contains(point)) continue;
            var mode = setupChallenges[index];
            if (input.LeftPressed) _selectedChallengeIndex = _challenges.IndexOf(mode);
            return UiAction.None;
        }
        if (!input.LeftPressed) return UiAction.None;
        for (var index = 0; index < _maps.Count; index++)
        {
            if (!SetupCardRectangle(0, index, _maps.Count).Contains(point)) continue;
            _selectedMapIndex = index;
            return UiAction.None;
        }
        if (_setupConfirmButton.Contains(point))
        {
            ResetTooltip();
            return _setupForCoOp ? UiAction.HostCoOp : UiAction.Play;
        }
        if (_setupBackButton.Contains(point))
        {
            ResetTooltip();
            return _setupForCoOp ? UiAction.CoOp : UiAction.MainMenu;
        }
        return UiAction.None;
    }

    private IReadOnlyList<ChallengeDefinition> SetupChallenges() => _setupForCoOp
        ? _challenges.Where(challenge => !challenge.IsSandbox).ToArray()
        : _challenges;

    internal static Rectangle SetupCardRectangle(int row, int index, int count)
    {
        const int left = 48;
        const int totalWidth = 1184;
        var gap = row == 0 ? 16 : 8;
        var safeCount = Math.Max(1, count);
        var width = (totalWidth - gap * (safeCount - 1)) / safeCount;
        var y = row switch { 0 => 114, 1 => 407, _ => 502 };
        return new Rectangle(left + index * (width + gap), y, width, row == 0 ? 238 : 40);
    }

    public UiAction HandleSettingsInput(InputSnapshot input)
    {
        _hudPointer = input.IsMouseOverLogicalCanvas ? input.MousePosition : new Vector2(-1, -1);
        _hudPressed = input.LeftPressed;
        if (input.EscapePressed || input.PausePressed)
        {
            _activeVolumeSlider = -1;
            return UiAction.CloseSettings;
        }

        if (_activeVolumeSlider is 3 or 4)
        {
            _settingsSelection = _activeVolumeSlider;
            if (input.LeftReleased)
            {
                SetVolumeFromSlider(_activeVolumeSlider, input.MousePosition.X);
                _activeVolumeSlider = -1;
                return UiAction.ApplySettings;
            }
            if (input.LeftDown)
            {
                SetVolumeFromSlider(_activeVolumeSlider, input.MousePosition.X);
                return UiAction.PreviewSettings;
            }

            _activeVolumeSlider = -1;
            return UiAction.ApplySettings;
        }

        if (!input.LeftPressed) return UiAction.None;
        var point = input.MousePosition.ToPoint();
        for (var category = 0; category < 3; category++)
            if (SettingsCategoryBounds(category).Contains(point))
            {
                _settingsCategory = category;
                _activeVolumeSlider = -1;
                return UiAction.None;
            }
        for (var index = 0; index < 8; index++)
        {
            if (!SettingVisible(index) || !SettingsOptionRectangle(index).Contains(point)) continue;
            if (index is 3 or 4)
            {
                if (!VolumeSliderHitArea(SettingsOptionRectangle(index)).Contains(point)) return UiAction.None;
                _settingsSelection = index;
                SetVolumeFromSlider(index, input.MousePosition.X);
                if (!input.LeftDown) return UiAction.ApplySettings;
                _activeVolumeSlider = index;
                return UiAction.PreviewSettings;
            }
            _settingsSelection = index;
            if (index == 7) return UiAction.CloseSettings;
            return ApplySelectedSetting(index == 5 && DelayArrow(-1).Contains(point) ? -1 : 1);
        }
        return UiAction.None;
    }

    private UiAction ApplySelectedSetting(int direction)
    {
        switch (_settingsSelection)
        {
            case 0:
                _settings.Fullscreen = !_settings.Fullscreen;
                break;
            case 1:
                if (!PlatformCapabilities.ConfigurableVSync) return UiAction.None;
                _settings.VSync = !_settings.VSync;
                break;
            case 2:
                _settings.ReducedEffects = !_settings.ReducedEffects;
                break;
            case 5:
                _settings.CycleAutoStart(direction);
                break;
            case 6:
                _settings.ShowHotkeyBadges = !_settings.ShowHotkeyBadges;
                break;
            default:
                return UiAction.None;
        }
        return UiAction.ApplySettings;
    }

    private void SetVolumeFromSlider(int index, float pointerX)
    {
        var track = VolumeSliderTrack(SettingsOptionRectangle(index));
        var normalized = MathHelper.Clamp((pointerX - track.X) / Math.Max(1f, track.Width), 0, 1);
        var snapped = MathF.Round(normalized * 20f) / 20f;
        if (index == 3) _settings.SfxVolume = snapped;
        else if (index == 4) _settings.MusicVolume = snapped;
    }

    private static Rectangle VolumeSliderTrack(Rectangle bounds) =>
        new(bounds.X + 210, bounds.Center.Y - 3, bounds.Width - 300, 6);

    private static Rectangle VolumeSliderHitArea(Rectangle bounds)
    {
        var area = VolumeSliderTrack(bounds);
        area.Inflate(10, 15);
        return area;
    }

    private Rectangle SettingsOptionRectangle(int index) => index switch
    {
        0 => _windowModeButton,
        1 => _vsyncButton,
        2 => _effectsButton,
        3 => _volumeButton,
        4 => _musicVolumeButton,
        5 => _autoStartButton,
        6 => _hotkeyBadgesButton,
        7 => _settingsBackButton,
        _ => Rectangle.Empty
    };

    private static int DifficultyOrder(string id) => id.ToLowerInvariant() switch
    {
        "easy" => 0,
        "normal" => 1,
        "hard" => 2,
        "bastion" => 3,
        _ => 4
    };

    private static int ChallengeOrder(ChallengeDefinition challenge) => challenge.Id.ToLowerInvariant() switch
    {
        ChallengeCatalog.DefaultId => 0,
        "core_six" => 1,
        "no_reserves" => 2,
        "close_quarters" => 3,
        "sandbox_lab" => 4,
        _ => 3
    };

    public UiAction HandleSaveSlots(InputSnapshot input)
    {
        _hudPointer = input.IsMouseOverLogicalCanvas ? input.MousePosition : new Vector2(-1, -1);
        _hudPressed = input.LeftPressed;
        if (!input.IsMouseOverLogicalCanvas || input.RightPressed || input.PingPressed || input.EscapePressed ||
            input.EnterPressed || input.NavigateUpPressed || input.NavigateDownPressed ||
            input.NavigateLeftPressed || input.NavigateRightPressed)
            _loadDoubleClickRemaining = 0;
        if (input.EscapePressed || input.EnterPressed && _saveSlotDeleteArmed)
        {
            if (_saveSlotDeleteArmed)
            {
                _saveSlotDeleteArmed = false;
                return UiAction.None;
            }
            return UiAction.CloseSaveSlots;
        }
        if (input.NavigateUpPressed || input.NavigateDownPressed)
        {
            MoveSaveSlotSelection(input.NavigateUpPressed ? -1 : 1);
            return UiAction.None;
        }
        if (input.NavigateLeftPressed || input.NavigateRightPressed)
        {
            MoveSaveSlotPage(input.NavigateLeftPressed ? -1 : 1);
            return UiAction.None;
        }
        if (input.EnterPressed)
        {
            var enterSelection = _saveSlots.FirstOrDefault(slot => slot.Slot == _selectedSaveSlot);
            if (_saveSlotWriteMode || enterSelection is { IsOccupied: true, Error: null }) return UiAction.ConfirmSaveSlot;
        }
        if (!input.LeftPressed || !input.IsMouseOverLogicalCanvas) return UiAction.None;
        var hasFirstClick = _loadDoubleClickRemaining > 0;
        _loadDoubleClickRemaining = 0;
        var point = input.MousePosition.ToPoint();
        if (_saveSlotHistoryButton.Contains(point)) return UiAction.RunHistory;
        var pageCount = Math.Max(1, (_saveSlots.Count + _saveSlotRows.Length - 1) / _saveSlotRows.Length);
        var pageSlots = _saveSlots.Skip(_saveSlotPage * _saveSlotRows.Length).Take(_saveSlotRows.Length).ToArray();
        for (var index = 0; index < _saveSlotRows.Length; index++)
        {
            if (!_saveSlotRows[index].Contains(point) || index >= pageSlots.Length) continue;
            var slot = pageSlots[index];
            var sameSlot = _selectedSaveSlot == slot.Slot;
            _selectedSaveSlot = slot.Slot;
            _saveSlotDeleteArmed = false;
            if (!_saveSlotWriteMode && slot is { IsOccupied: true, Error: null })
            {
                if (hasFirstClick && sameSlot &&
                    Math.Abs(point.X - _firstLoadClickPosition.X) <= LoadDoubleClickTolerance &&
                    Math.Abs(point.Y - _firstLoadClickPosition.Y) <= LoadDoubleClickTolerance)
                    return UiAction.ConfirmSaveSlot;
                _firstLoadClickPosition = point;
                _loadDoubleClickRemaining = LoadDoubleClickSeconds;
            }
            return UiAction.None;
        }

        if (_saveSlotPreviousButton.Contains(point) && _saveSlotPage > 0)
        {
            _saveSlotPage--;
            _selectedSaveSlot = _saveSlots[_saveSlotPage * _saveSlotRows.Length].Slot;
            _saveSlotDeleteArmed = false;
            return UiAction.None;
        }
        if (_saveSlotNextButton.Contains(point) && _saveSlotPage + 1 < pageCount)
        {
            _saveSlotPage++;
            _selectedSaveSlot = _saveSlots[_saveSlotPage * _saveSlotRows.Length].Slot;
            _saveSlotDeleteArmed = false;
            return UiAction.None;
        }

        var selected = _saveSlots.FirstOrDefault(slot => slot.Slot == _selectedSaveSlot);
        var canConfirm = _saveSlotWriteMode || selected is { IsOccupied: true, Error: null };
        var confirmButton = _saveSlotWriteMode ? _saveSlotWriteConfirmButton : _saveSlotConfirmButton;
        var deleteButton = _saveSlotWriteMode ? _saveSlotWriteDeleteButton : _saveSlotDeleteButton;
        if (confirmButton.Contains(point) && canConfirm) return UiAction.ConfirmSaveSlot;
        if (PlatformCapabilities.OnlineCoOp && !_saveSlotWriteMode && _saveSlotHostButton.Contains(point) && selected is { IsOccupied: true, Error: null })
            return UiAction.HostSavedGame;
        if (!_saveSlotWriteMode && _saveSlotDuplicateButton.Contains(point) && selected is { IsOccupied: true, Error: null })
            return UiAction.DuplicateSaveSlot;
        if (deleteButton.Contains(point) && selected is { IsOccupied: true })
        {
            if (_saveSlotDeleteArmed)
            {
                _saveSlotDeleteArmed = false;
                return UiAction.DeleteSaveSlot;
            }
            _saveSlotDeleteArmed = true;
            if (!_saveStatusIsError) _persistenceStatus = "";
            return UiAction.None;
        }
        if (_saveSlotBackButton.Contains(point))
        {
            if (!_saveSlotDeleteArmed) return UiAction.CloseSaveSlots;
            _saveSlotDeleteArmed = false;
        }
        return UiAction.None;
    }

    public UiAction HandleRunHistory(InputSnapshot input)
    {
        _hudPointer = input.IsMouseOverLogicalCanvas ? input.MousePosition : new Vector2(-1, -1);
        _hudPressed = input.LeftPressed;
        if (_runHistoryCareerOpen)
        {
            if (input.EscapePressed || input.LeftPressed && _runHistoryCareerBackButton.Contains(input.MousePosition.ToPoint()))
            {
                _runHistoryCareerOpen = false;
                return UiAction.None;
            }
            if (!input.LeftPressed) return UiAction.None;
            var career = CareerProgression.Analyze(_runHistory);
            var careerPoint = input.MousePosition.ToPoint();
            for (var tab = 0; tab < 3; tab++)
                if (CareerCategoryBounds(tab).Contains(careerPoint)) { _careerCategory = tab; return UiAction.None; }
            var medalPageCount = Math.Max(1, (career.Medals.Count + 6) / 7);
            var achievementPageCount = Math.Max(1, (career.Achievements.Count + 7) / 8);
            if (_careerCategory == 1 && _careerMedalPreviousButton.Contains(careerPoint) && _careerMedalPage > 0) _careerMedalPage--;
            else if (_careerCategory == 1 && _careerMedalNextButton.Contains(careerPoint) && _careerMedalPage + 1 < medalPageCount) _careerMedalPage++;
            else if (_careerCategory == 0 && _careerAchievementPreviousButton.Contains(careerPoint) && _careerAchievementPage > 0) _careerAchievementPage--;
            else if (_careerCategory == 0 && _careerAchievementNextButton.Contains(careerPoint) && _careerAchievementPage + 1 < achievementPageCount) _careerAchievementPage++;
            return UiAction.None;
        }
        if (_runHistoryDetailOpen)
        {
            var detailPoint = input.MousePosition.ToPoint();
            if (input.LeftPressed && _runHistoryLayoutButton.Contains(detailPoint) && SelectedRunHistoryEntry?.FinalLayout is not null)
                return UiAction.ViewRunHistoryField;
            if (input.EscapePressed || input.LeftPressed && _runHistoryDetailBackButton.Contains(detailPoint))
                _runHistoryDetailOpen = false;
            else if (_historyTowers.Length > 0 && (input.NavigateUpPressed || input.NavigateDownPressed))
                _historyTowerIndex = Math.Clamp(_historyTowerIndex + (input.NavigateUpPressed ? -1 : 1), 0, _historyTowers.Length - 1);
            else if (input.LeftPressed)
            {
                for (var index = 0; index < _historyTowers.Length; index++)
                    if (HistoryTowerRow(index).Contains(detailPoint)) _historyTowerIndex = index;
            }
            return UiAction.None;
        }
        if (input.EscapePressed || input.EnterPressed && _runHistoryDeleteArmed)
        {
            if (_runHistoryDeleteArmed)
            {
                _runHistoryDeleteArmed = false;
                return UiAction.None;
            }
            return UiAction.CloseRunHistory;
        }
        if (input.EnterPressed && SelectedRunHistoryEntry is { } selectedRun)
        {
            OpenRunHistoryDetail(selectedRun);
            return UiAction.None;
        }
        if (input.NavigateUpPressed || input.NavigateDownPressed)
        {
            MoveRunHistorySelection(input.NavigateUpPressed ? -1 : 1);
            return UiAction.None;
        }
        if (input.NavigateLeftPressed || input.NavigateRightPressed)
        {
            MoveRunHistoryPage(input.NavigateLeftPressed ? -1 : 1);
            return UiAction.None;
        }
        if (!input.LeftPressed) return UiAction.None;
        var point = input.MousePosition.ToPoint();
        if (_runHistoryCareerButton.Contains(point))
        {
            _runHistoryDeleteArmed = false;
            _careerMedalPage = 0;
            _careerAchievementPage = 0;
            _runHistoryCareerOpen = true;
            _careerCategory = 0;
            return UiAction.None;
        }
        var pageCount = Math.Max(1, (_runHistory.Count + _saveSlotRows.Length - 1) / _saveSlotRows.Length);
        var pageEntries = _runHistory.Skip(_runHistoryPage * _saveSlotRows.Length).Take(_saveSlotRows.Length).ToArray();
        for (var index = 0; index < _saveSlotRows.Length; index++)
        {
            if (!_saveSlotRows[index].Contains(point) || index >= pageEntries.Length) continue;
            _selectedRunHistoryIndex = _runHistoryPage * _saveSlotRows.Length + index;
            _runHistoryDeleteArmed = false;
            return UiAction.None;
        }

        if (_saveSlotPreviousButton.Contains(point) && _runHistoryPage > 0)
        {
            _runHistoryPage--;
            _selectedRunHistoryIndex = _runHistoryPage * _saveSlotRows.Length;
            _runHistoryDeleteArmed = false;
            return UiAction.None;
        }
        if (_saveSlotNextButton.Contains(point) && _runHistoryPage + 1 < pageCount)
        {
            _runHistoryPage++;
            _selectedRunHistoryIndex = _runHistoryPage * _saveSlotRows.Length;
            _runHistoryDeleteArmed = false;
            return UiAction.None;
        }
        if (_runHistoryViewButton.Contains(point) && SelectedRunHistoryEntry is { } viewedRun)
        {
            OpenRunHistoryDetail(viewedRun);
            return UiAction.None;
        }
        if (_runHistoryDeleteButton.Contains(point) && SelectedRunHistoryEntry is not null)
        {
            if (_runHistoryDeleteArmed)
            {
                _runHistoryDeleteArmed = false;
                return UiAction.DeleteRunHistory;
            }
            _runHistoryDeleteArmed = true;
            return UiAction.None;
        }
        if (_saveSlotBackButton.Contains(point))
        {
            if (!_runHistoryDeleteArmed) return UiAction.CloseRunHistory;
            _runHistoryDeleteArmed = false;
        }
        return UiAction.None;
    }

    public UiAction HandleRunHistoryFieldInput(InputSnapshot input)
    {
        UpdateBattlefieldPointer(input);
        if (input.EscapePressed) return UiAction.CloseRunHistoryField;
        return input.LeftPressed && _fieldResultsButton.Contains(input.MousePosition.ToPoint())
            ? UiAction.CloseRunHistoryField
            : UiAction.None;
    }

    public UiAction HandleCoOpMenu(InputSnapshot input)
    {
        _hudPointer = input.IsMouseOverLogicalCanvas ? input.MousePosition : new Vector2(-1, -1);
        _hudPressed = input.LeftPressed;
        if (input.NavigateUpPressed || input.NavigateDownPressed)
        {
            MoveCoOpMenuSelection(input.NavigateUpPressed ? -1 : 1);
            return UiAction.None;
        }
        if (input.TabPressed)
        {
            _editingJoinCode = !_editingJoinCode;
            _coOpMenuSelection = 1;
        }
        if (input.LeftPressed)
        {
            var clicked = input.MousePosition.ToPoint();
            if (_joinHostField.Contains(clicked))
            {
                _editingJoinCode = false;
                _coOpMenuSelection = 1;
            }
            else if (_joinCodeField.Contains(clicked))
            {
                _editingJoinCode = true;
                _coOpMenuSelection = 1;
            }
        }

        if (input.CopyPressed)
            ClipboardService.TrySetText(_editingJoinCode ? _joinCodeInput : _joinHostInput);

        if (!string.IsNullOrEmpty(input.TextEntered))
        {
            _coOpMenuSelection = 1;
            if (_editingJoinCode && _joinCodeInput.Length < 6)
                _joinCodeInput += new string(input.TextEntered.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).Take(6 - _joinCodeInput.Length).ToArray());
            else if (!_editingJoinCode && _joinHostInput.Length < 64)
                _joinHostInput += new string(input.TextEntered.Where(x => char.IsLetterOrDigit(x) || x is '.' or ':' or '-' or '[' or ']').Take(64 - _joinHostInput.Length).ToArray());
        }
        if (input.BackspacePressed)
        {
            if (_editingJoinCode && _joinCodeInput.Length > 0) _joinCodeInput = _joinCodeInput[..^1];
            else if (!_editingJoinCode && _joinHostInput.Length > 0) _joinHostInput = _joinHostInput[..^1];
        }
        if (input.EscapePressed) return UiAction.MainMenu;
        if (input.EnterPressed) return ActivateCoOpMenuSelection();
        if (!input.LeftPressed) return UiAction.None;
        var point = input.MousePosition.ToPoint();
        if (_hostCoOpButton.Contains(point))
        {
            _coOpMenuSelection = 0;
            return UiAction.OpenCoOpSetup;
        }
        if (_joinCoOpButton.Contains(point))
        {
            _coOpMenuSelection = 1;
            return CanJoinOnline ? UiAction.JoinCoOp : UiAction.None;
        }
        if (_backButton.Contains(point))
        {
            _coOpMenuSelection = 2;
            return UiAction.MainMenu;
        }
        return UiAction.None;
    }

    private void MoveCoOpMenuSelection(int direction)
    {
        for (var attempts = 0; attempts < 3; attempts++)
        {
            _coOpMenuSelection = (_coOpMenuSelection + direction + 3) % 3;
            if (_coOpMenuSelection != 1 || CanJoinOnline) return;
        }
    }

    private UiAction ActivateCoOpMenuSelection() => _coOpMenuSelection switch
    {
        0 => UiAction.OpenCoOpSetup,
        1 when CanJoinOnline => UiAction.JoinCoOp,
        2 => UiAction.MainMenu,
        _ => UiAction.None
    };

    private Rectangle CoOpMenuActionRectangle(int selection) => selection switch
    {
        0 => _hostCoOpButton,
        1 => _joinCoOpButton,
        2 => _backButton,
        _ => Rectangle.Empty
    };

    private bool CanJoinOnline => !string.IsNullOrWhiteSpace(_joinHostInput) && _joinCodeInput.Length == 6;

    public UiAction HandleCoOpLobby(InputSnapshot input)
    {
        _hudPointer = input.IsMouseOverLogicalCanvas ? input.MousePosition : new Vector2(-1, -1);
        _hudPressed = input.LeftPressed;
        if (input.EscapePressed) return UiAction.MainMenu;
        if (!string.IsNullOrEmpty(CoOpLobbyCode) &&
            (input.CopyPressed || input.LeftPressed && _coOpLobbyCodeButton.Contains(input.MousePosition.ToPoint())))
        {
            _coOpLobbyCopyStatus = ClipboardService.TrySetText(CoOpLobbyCode)
                ? "COPIED"
                : "CLIPBOARD UNAVAILABLE";
            return UiAction.None;
        }
        return input.LeftPressed && _backButton.Contains(input.MousePosition.ToPoint()) ? UiAction.MainMenu : UiAction.None;
    }

    public UiAction HandleCoOpReconnect(InputSnapshot input)
    {
        _hudPointer = input.IsMouseOverLogicalCanvas ? input.MousePosition : new Vector2(-1, -1);
        _hudPressed = input.LeftPressed;
        if (input.EscapePressed) return UiAction.MainMenu;
        if (!string.IsNullOrEmpty(CoOpLobbyCode) &&
            (input.CopyPressed || input.LeftPressed && _coOpReconnectCodeButton.Contains(input.MousePosition.ToPoint())))
        {
            _coOpLobbyCopyStatus = ClipboardService.TrySetText(CoOpLobbyCode)
                ? "COPIED"
                : "CLIPBOARD UNAVAILABLE";
        }
        return UiAction.None;
    }

    public void SetCoOpLobbyStatus(string title, string detail, string code = "")
    {
        CoOpLobbyTitle = title;
        CoOpLobbyDetail = detail;
        if (!string.Equals(CoOpLobbyCode, code, StringComparison.Ordinal))
            _coOpLobbyCopyStatus = "CLICK CODE OR CTRL+C TO COPY";
        CoOpLobbyCode = code;
    }

    public void SetCoOpWaveReadyState(int readyMask, bool startQueued, bool earlyBonusQueued = false)
    {
        _coOpWaveReadyMask = readyMask & 0b11;
        _coOpWaveStartQueued = startQueued;
        _coOpEarlyBonusQueued = startQueued && earlyBonusQueued;
    }

    public void SetCoOpConnectionState(bool connected, bool resyncing = false)
    {
        _coOpPeerConnected = connected;
        _coOpResyncing = resyncing;
        if (!connected) _coOpLinkSilenceSeconds = 0;
    }

    public void SetCoOpLinkSilence(float silenceSeconds) =>
        _coOpLinkSilenceSeconds = float.IsFinite(silenceSeconds) ? MathF.Max(0, silenceSeconds) : 0;

    public void SetRemoteCoOpCursor(Vector2? position, int playerId, int selectedTowerId = 0,
        string placementTowerId = "", TacticalPlacementKind tacticalPlacement = TacticalPlacementKind.None,
        bool hasPlacementPreview = false,
        Vector2 placementPreviewPosition = default)
    {
        _remoteCoOpCursor = position;
        _remoteCoOpCursorPlayerId = position is null ? 0 : playerId;
        _remoteCoOpSelectedTowerId = position is null ? 0 : Math.Max(0, selectedTowerId);
        _remoteCoOpPlacementTowerId = position is null ? "" : placementTowerId ?? "";
        _remoteCoOpTacticalPlacement = position is null ? TacticalPlacementKind.None : tacticalPlacement;
        _remoteCoOpHasPlacementPreview = position is not null && hasPlacementPreview;
        _remoteCoOpPlacementPreviewPosition = placementPreviewPosition;
    }

    private void UpdateBattlefieldPointer(InputSnapshot input)
    {
        _hudPointer = input.IsMouseOverLogicalCanvas ? input.MousePosition : new Vector2(-1, -1);
        _hudPressed = input.LeftPressed;
        if (!HudThreatBounds.Contains(_hudPointer.ToPoint()) && !_autoProtocolButton.Contains(_hudPointer.ToPoint()))
            SetTooltipHover(_lockedApexButton, ApexUnlockTooltipText);
    }

    public UiAction HandleGameplayInput(InputSnapshot input, MaximalBastion.GameSession session, Action<GameCommand>? commandSink = null, int playerId = 1)
    {
        UpdateBattlefieldPointer(input);
        var point = input.MousePosition.ToPoint();
        var selectedEnemy = SelectedEnemyIntelTarget(session);
        if (session.IsCoOpPaused)
        {
            CloseTargetPicker();
            return HandleCoOpPausedInput(input, session, commandSink, playerId);
        }
        if (selectedEnemy is not null && (input.RightPressed || input.EscapePressed))
        {
            _selectedEnemyIntel = null;
            return UiAction.None;
        }
        if (_targetPickerOpen && (session.SelectedTower is not { IsSupport: false } selectedTargetTower ||
                                  selectedTargetTower.Id != _targetPickerTowerId))
            CloseTargetPicker();
        if (_targetPickerOpen && (input.EscapePressed || input.PausePressed || input.RightPressed))
        {
            CloseTargetPicker();
            return UiAction.None;
        }
        if (_targetPickerOpen && input.TowerHotkey > 0)
        {
            var modes = session.AvailableTargetModes;
            if (input.TowerHotkey <= modes.Count)
            {
                RequestTargetMode(session, modes[input.TowerHotkey - 1], commandSink, playerId);
                CloseTargetPicker();
            }
            return UiAction.None;
        }
        _hoveredTowerCardId = _towerCards.FirstOrDefault(x => x.Value.Contains(point)).Key;
        _hoveredPowerNode = session.Map.Definition.PowerNodes.FirstOrDefault(node =>
            Vector2.DistanceSquared(node.Position.ToVector2(), input.MousePosition) <= node.Radius * node.Radius);
        _hoveredUpgradePreview = null;
        _hoveredUpgradePreviewLabel = null;
        if (session.SelectedTower is { RequiresDoctrine: true } doctrinePreview)
        {
            if (_specializationAButton.Contains(point) && doctrinePreview.Definition.Tier2Doctrines.Count > 0)
            {
                var choice = doctrinePreview.Definition.Tier2Doctrines[0];
                _hoveredUpgradePreview = doctrinePreview.Definition.Levels[1].WithDoctrine(choice);
                _hoveredUpgradePreviewLabel = $"PREVIEW {choice.DisplayName.ToUpperInvariant()}";
            }
            else if (_specializationBButton.Contains(point) && doctrinePreview.Definition.Tier2Doctrines.Count > 1)
            {
                var choice = doctrinePreview.Definition.Tier2Doctrines[1];
                _hoveredUpgradePreview = doctrinePreview.Definition.Levels[1].WithDoctrine(choice);
                _hoveredUpgradePreviewLabel = $"PREVIEW {choice.DisplayName.ToUpperInvariant()}";
            }
        }
        else if (session.SelectedTower is { RequiresSpecialization: true } branchPreview)
        {
            if (_specializationAButton.Contains(point) && branchPreview.Definition.Specializations.Count > 0)
            {
                var choice = branchPreview.Definition.Specializations[0];
                _hoveredUpgradePreview = choice.Level.WithDoctrine(branchPreview.Doctrine);
                _hoveredUpgradePreviewLabel = $"PREVIEW {choice.DisplayName.ToUpperInvariant()}";
            }
            else if (_specializationBButton.Contains(point) && branchPreview.Definition.Specializations.Count > 1)
            {
                var choice = branchPreview.Definition.Specializations[1];
                _hoveredUpgradePreview = choice.Level.WithDoctrine(branchPreview.Doctrine);
                _hoveredUpgradePreviewLabel = $"PREVIEW {choice.DisplayName.ToUpperInvariant()}";
            }
        }
        else if (session.SelectedTower is { CanUpgrade: true } upgradePreview && _upgradeButton.Contains(point))
        {
            _hoveredUpgradePreview = upgradePreview.Definition.Levels[upgradePreview.LevelIndex + 1]
                .WithDoctrine(upgradePreview.Doctrine);
            _hoveredUpgradePreviewLabel = $"PREVIEW LEVEL {upgradePreview.LevelIndex + 2}";
        }
        else if (session.SelectedTower is { } apexPreview && session.CanApexUpgrade(apexPreview) &&
                 _upgradeButton.Contains(point))
        {
            _hoveredUpgradePreview = apexPreview.ApexPreviewLevel;
            _hoveredUpgradePreviewLabel = "PREVIEW APEX  |  SELF-AUTO";
        }
        _hoveredTacticalPlacement = _emergencyButton.Contains(point) ? TacticalPlacementKind.PulsePlate :
            _generatorButton.Contains(point) ? TacticalPlacementKind.ChargeForge : TacticalPlacementKind.None;
        if (_targetPickerOpen)
        {
            _hoveredTowerCardId = null;
            _hoveredPowerNode = null;
            _hoveredTacticalPlacement = TacticalPlacementKind.None;
        }
        if ((input.EscapePressed || input.PausePressed) && session.PlacementTowerId is null && session.TacticalPlacement == TacticalPlacementKind.None)
        {
            if (session.IsCoOp && commandSink is not null)
            {
                RequestPause(session, commandSink, playerId);
                return UiAction.None;
            }
            return UiAction.Pause;
        }

        var towersByCost = session.Content.Towers.Values.OrderBy(x => x.PurchaseCost).ToArray();
        if (input.TowerHotkey > 0 && input.TowerHotkey <= towersByCost.Length)
        {
            CloseTargetPicker();
            session.BeginPlacement(towersByCost[input.TowerHotkey - 1].Id);
        }
        if (input.StartWavePressed)
        {
            if (session.IsSandbox) session.StartSandboxWave(_sandboxWaveNumber);
            else RequestStartWave(session, commandSink, playerId);
        }
        if (input.SpeedPressed) RequestSpeed(session, commandSink, playerId);
        if (input.EmergencyPressed) session.BeginEmergencyPlacement();
        if (!session.IsSandbox && input.GeneratorPressed) session.BeginGeneratorPlacement();
        if (session.IsSandbox)
        {
            if (input.SandboxWavePreviousPressed) ChangeSandboxWave(session, -1);
            if (input.SandboxWaveNextPressed) ChangeSandboxWave(session, 1);
            if (input.SandboxWaveSignalsPressed) session.ToggleSandboxWaveSignals();
            if (input.SandboxSpawnPressed) SpawnSelectedSandboxTargets(session);
            if (input.SandboxResetPressed) session.ResetSandboxExperiment();
            if (input.SandboxClearTowersPressed) session.ClearSandboxTowers();
            if (input.SandboxToggleTowerPressed && session.SelectedTower is { } sandboxTower)
                session.ToggleSandboxTower(sandboxTower.Id);
            if (input.SandboxEnemyPreviousPressed) CycleSandboxEnemy(session, -1);
            if (input.SandboxEnemyNextPressed) CycleSandboxEnemy(session, 1);
            if (input.GeneratorPressed) CycleSandboxGroup();
            if (input.SandboxRankPressed) CycleSandboxRank(session);
            if (input.SandboxHealthPressed) CycleSandboxHealth();
            if (input.SandboxSignalPressed) CycleSandboxSignal();
        }
        if (input.OverdrivePressed)
        {
            if (session.IsSandbox) ToggleSandboxProtocolTest(session);
            else
                RequestOverdrive(session, commandSink, playerId);
        }
        if (input.AutoProtocolPressed) RequestAutoProtocol(session, commandSink, playerId);
        if (input.TargetPressed)
        {
            ToggleTargetPicker(session);
            return UiAction.None;
        }
        if (input.ApexPressed && session.SelectedTower is { } apexTower && session.CanApexUpgrade(apexTower))
            RequestUpgrade(session, commandSink, playerId);
        if (input.UpgradePressed) RequestUpgradeChoice(session, 0, commandSink, playerId);
        if (input.AlternateUpgradePressed) RequestUpgradeChoice(session, 1, commandSink, playerId);
        if (input.SellPressed)
        {
            if (session.IsSandbox && session.SelectedTower is { } sandboxTower)
                session.RemoveSandboxTower(sandboxTower.Id);
            else
                RequestSell(session, commandSink, playerId);
        }
        if (!input.LeftPressed) return UiAction.None;

        if (_targetPickerOpen)
        {
            if (_emergencyButton.Contains(point) && !session.CanBeginPulsePlatePlacement) return UiAction.None;
            var selectedMode = _targetModeButtons.FirstOrDefault(pair => pair.Value.Contains(point));
            if (!selectedMode.Equals(default(KeyValuePair<TargetMode, Rectangle>)))
            {
                RequestTargetMode(session, selectedMode.Key, commandSink, playerId);
                CloseTargetPicker();
                return UiAction.None;
            }
            if (_targetButton.Contains(point))
            {
                CloseTargetPicker();
                return UiAction.None;
            }
            CloseTargetPicker();
        }

        if (_startWaveButton.Contains(point))
        {
            if (session.IsSandbox) session.StartSandboxWave(_sandboxWaveNumber);
            else RequestStartWave(session, commandSink, playerId);
            return UiAction.None;
        }
        if (session.IsSandbox && HandleSandboxControlClick(point, session)) return UiAction.None;
        if (_speedButton.Contains(point))
        {
            RequestSpeed(session, commandSink, playerId);
            return UiAction.None;
        }
        if (_pauseButton.Contains(point))
        {
            if (session.IsCoOp && commandSink is not null)
            {
                RequestPause(session, commandSink, playerId);
                return UiAction.None;
            }
            return UiAction.Pause;
        }
        if (_emergencyButton.Contains(point))
        {
            session.BeginEmergencyPlacement();
            return UiAction.None;
        }
        if (!session.IsSandbox && _generatorButton.Contains(point))
        {
            session.BeginGeneratorPlacement();
            return UiAction.None;
        }
        if (!session.IsSandbox && _overdriveButton.Contains(point))
        {
            RequestOverdrive(session, commandSink, playerId);
            return UiAction.None;
        }
        if (!session.IsSandbox && _autoProtocolButton.Contains(point))
        {
            RequestAutoProtocol(session, commandSink, playerId);
            return UiAction.None;
        }

        foreach (var pair in _towerCards)
        {
            if (!pair.Value.Contains(point)) continue;
            session.BeginPlacement(pair.Key);
            return UiAction.None;
        }

        if (input.IsMouseOverLogicalCanvas && point.X >= 0 && point.X < GameConstants.MapWidth &&
            point.Y >= GameConstants.TopBarHeight && point.Y < GameConstants.LogicalHeight &&
            session.PlacementTowerId is null && session.TacticalPlacement == TacticalPlacementKind.None)
        {
            SelectEnemyIntel(session, input.MousePosition);
            return UiAction.None;
        }

        if (session.SelectedTower is { RequiresDoctrine: true } doctrineTower &&
            _specializationAButton.Contains(point) && doctrineTower.Definition.Tier2Doctrines.Count > 0)
            RequestDoctrine(session, doctrineTower.Definition.Tier2Doctrines[0].Id, commandSink, playerId);
        else if (session.SelectedTower is { RequiresDoctrine: true } alternateDoctrineTower &&
            _specializationBButton.Contains(point) && alternateDoctrineTower.Definition.Tier2Doctrines.Count > 1)
            RequestDoctrine(session, alternateDoctrineTower.Definition.Tier2Doctrines[1].Id, commandSink, playerId);
        else if (session.SelectedTower is { RequiresSpecialization: true } branchingTower &&
            _specializationAButton.Contains(point) && branchingTower.Definition.Specializations.Count > 0)
            RequestSpecialization(session, branchingTower.Definition.Specializations[0].Id, commandSink, playerId);
        else if (session.SelectedTower is { RequiresSpecialization: true } alternateTower &&
            _specializationBButton.Contains(point) && alternateTower.Definition.Specializations.Count > 1)
            RequestSpecialization(session, alternateTower.Definition.Specializations[1].Id, commandSink, playerId);
        else if (session.IsSandbox && session.SelectedTower is not null && _sandboxToggleTowerButton.Contains(point))
            session.ToggleSandboxTower(session.SelectedTower.Id);
        else if (session.IsSandbox && session.SelectedTower is not null && _sandboxRemoveTowerButton.Contains(point))
            session.RemoveSandboxTower(session.SelectedTower.Id);
        else if (_targetButton.Contains(point)) ToggleTargetPicker(session);
        else if (_upgradeButton.Contains(point)) RequestUpgrade(session, commandSink, playerId);
        else if (_sellButton.Contains(point)) RequestSell(session, commandSink, playerId);

        return UiAction.None;
    }

    private UiAction HandleCoOpPausedInput(InputSnapshot input, MaximalBastion.GameSession session,
        Action<GameCommand>? commandSink, int playerId)
    {
        _hudPointer = input.IsMouseOverLogicalCanvas ? input.MousePosition : new Vector2(-1, -1);
        _hudPressed = input.LeftPressed;
        if (input.EscapePressed || input.PausePressed)
        {
            _restartArmed = false;
            if (commandSink is not null) RequestPause(session, commandSink, playerId);
            return UiAction.None;
        }
        if (!input.LeftPressed) return UiAction.None;

        var point = input.MousePosition.ToPoint();
        if (CoOpPauseResumeBounds.Contains(point) || _pauseButton.Contains(point))
        {
            _restartArmed = false;
            if (commandSink is not null) RequestPause(session, commandSink, playerId);
            return UiAction.None;
        }
        if (CoOpPauseRestartBounds.Contains(point))
        {
            if (_restartArmed)
            {
                _restartArmed = false;
                return UiAction.Restart;
            }
            _restartArmed = true;
            return UiAction.None;
        }

        _restartArmed = false;
        return CoOpPauseMenuBounds.Contains(point) ? UiAction.MainMenu : UiAction.None;
    }

    private bool HandleSandboxControlClick(Point point, MaximalBastion.GameSession session)
    {
        if (_sandboxWavePreviousButton.Contains(point))
        {
            ChangeSandboxWave(session, -1);
            return true;
        }
        if (_sandboxWaveNextButton.Contains(point))
        {
            ChangeSandboxWave(session, 1);
            return true;
        }
        if (_sandboxWaveSignalsButton.Contains(point))
        {
            session.ToggleSandboxWaveSignals();
            return true;
        }
        if (_sandboxEnemyPreviousButton.Contains(point))
        {
            CycleSandboxEnemy(session, -1);
            return true;
        }
        if (_sandboxEnemyNextButton.Contains(point))
        {
            CycleSandboxEnemy(session, 1);
            return true;
        }
        if (_sandboxGroupButton.Contains(point))
        {
            CycleSandboxGroup();
            return true;
        }
        if (_sandboxRankButton.Contains(point))
        {
            CycleSandboxRank(session);
            return true;
        }
        if (_sandboxHealthButton.Contains(point))
        {
            CycleSandboxHealth();
            return true;
        }
        if (_sandboxSignalButton.Contains(point))
        {
            CycleSandboxSignal();
            return true;
        }
        if (_sandboxSpawnButton.Contains(point))
        {
            SpawnSelectedSandboxTargets(session);
            return true;
        }
        if (_sandboxClearTowersButton.Contains(point))
        {
            session.ClearSandboxTowers();
            return true;
        }
        if (_sandboxResetButton.Contains(point))
        {
            session.ResetSandboxExperiment();
            return true;
        }
        if (_sandboxProtocolButton.Contains(point))
        {
            ToggleSandboxProtocolTest(session);
            return true;
        }
        return false;
    }

    private void ChangeSandboxWave(MaximalBastion.GameSession session, int direction)
    {
        if (session.AuthoredWaveCount <= 0) return;
        _sandboxWaveNumber = (_sandboxWaveNumber - 1 + direction) % session.AuthoredWaveCount;
        if (_sandboxWaveNumber < 0) _sandboxWaveNumber += session.AuthoredWaveCount;
        _sandboxWaveNumber++;
    }

    private static bool HasSandboxProtocolTestState(MaximalBastion.GameSession session) =>
        session.SelectedTower is { IsSandboxDisabled: false } tower &&
        (tower.IsOverdriven || tower.ApexProtocolCooldownRemaining > 0);

    private static void ToggleSandboxProtocolTest(MaximalBastion.GameSession session)
    {
        if (session.SelectedTower is not { IsSandboxDisabled: false } tower) return;
        if (HasSandboxProtocolTestState(session))
        {
            session.ResetSandboxProtocol(tower.Id);
            return;
        }
        session.TestSandboxProtocol(tower.Id);
    }

    private void CycleSandboxEnemy(MaximalBastion.GameSession session, int direction)
    {
        var enemies = SandboxEnemies(session);
        if (enemies.Count == 0) return;
        _sandboxEnemyIndex = (_sandboxEnemyIndex + direction) % enemies.Count;
        if (_sandboxEnemyIndex < 0) _sandboxEnemyIndex += enemies.Count;
        _sandboxRankIndex = Math.Min(_sandboxRankIndex, EnemyRoster.RanksFor(enemies[_sandboxEnemyIndex].Id).Count - 1);
    }

    private void CycleSandboxGroup() =>
        _sandboxGroupIndex = (_sandboxGroupIndex + 1) % SandboxGroupSizes.Length;

    private void CycleSandboxRank(MaximalBastion.GameSession session)
    {
        var enemies = SandboxEnemies(session);
        if (enemies.Count == 0) return;
        var enemy = enemies[Math.Clamp(_sandboxEnemyIndex, 0, enemies.Count - 1)];
        _sandboxRankIndex = (_sandboxRankIndex + 1) % EnemyRoster.RanksFor(enemy.Id).Count;
    }

    private EnemyRank SelectedSandboxRank(string enemyId)
    {
        var ranks = EnemyRoster.RanksFor(enemyId);
        return ranks[Math.Clamp(_sandboxRankIndex, 0, ranks.Count - 1)];
    }

    private void CycleSandboxHealth() =>
        _sandboxHealthIndex = (_sandboxHealthIndex + 1) % 4;

    private void CycleSandboxSignal() =>
        _sandboxSignalIndex = (_sandboxSignalIndex + 1) % SandboxSignals.Length;

    private void SpawnSelectedSandboxTargets(MaximalBastion.GameSession session)
    {
        var enemies = SandboxEnemies(session);
        if (enemies.Count == 0) return;
        _sandboxEnemyIndex = Math.Clamp(_sandboxEnemyIndex, 0, enemies.Count - 1);
        var healthMultiplier = _sandboxHealthIndex switch
        {
            1 => session.SandboxHealthMultiplierForWave(Math.Min(10, session.TotalWaves)),
            2 => session.SandboxHealthMultiplierForWave(session.TotalWaves),
            _ => 1f
        };
        session.SpawnSandboxTargets(
            enemies[_sandboxEnemyIndex].Id,
            SandboxGroupSizes[_sandboxGroupIndex],
            healthMultiplier,
            SelectedSandboxRank(enemies[_sandboxEnemyIndex].Id).ToString(),
            _sandboxHealthIndex == 3,
            SandboxSignals[_sandboxSignalIndex]);
    }

    private static IReadOnlyList<EnemyDefinition> SandboxEnemies(MaximalBastion.GameSession session) =>
        session.Content.Enemies.Values.OrderBy(enemy => enemy.MaxHealth).ThenBy(enemy => enemy.Id).ToArray();

    private static void RequestStartWave(MaximalBastion.GameSession session, Action<GameCommand>? sink, int playerId)
    {
        if (sink is null) session.StartNextWave();
        else sink(new GameCommand { PlayerId = playerId, Type = GameCommandType.StartWave });
    }

    private static void RequestSpeed(MaximalBastion.GameSession session, Action<GameCommand>? sink, int playerId)
    {
        var speed = session.Speed < 1.5f ? 2f : 1f;
        if (sink is null) session.SetSpeed(speed);
        else sink(new GameCommand { PlayerId = playerId, Type = GameCommandType.SetSpeed, Speed = speed });
    }

    private static void RequestPause(MaximalBastion.GameSession session, Action<GameCommand> sink, int playerId) =>
        sink(new GameCommand { PlayerId = playerId, Type = GameCommandType.SetPaused, Paused = !session.IsCoOpPaused });

    private void ToggleTargetPicker(MaximalBastion.GameSession session)
    {
        if (session.SelectedTower is not { IsSupport: false } tower) return;
        if (_targetPickerOpen && _targetPickerTowerId == tower.Id)
        {
            CloseTargetPicker();
            return;
        }
        _targetPickerOpen = true;
        _targetPickerTowerId = tower.Id;
    }

    private void CloseTargetPicker()
    {
        _targetPickerOpen = false;
        _targetPickerTowerId = 0;
        _targetPickerBounds = Rectangle.Empty;
        _targetModeButtons.Clear();
    }

    private static void RequestTargetMode(MaximalBastion.GameSession session, TargetMode mode,
        Action<GameCommand>? sink, int playerId)
    {
        if (session.SelectedTower is not { IsSupport: false } tower || tower.TargetMode == mode ||
            !session.IsTargetModeAvailable(mode)) return;
        if (sink is null)
        {
            session.TrySetTargetMode(tower.Id, mode, playerId);
            return;
        }
        sink(new GameCommand
        {
            PlayerId = playerId,
            Type = GameCommandType.SetTargetMode,
            EntityId = tower.Id,
            TargetMode = mode
        });
    }

    private static void RequestUpgrade(MaximalBastion.GameSession session, Action<GameCommand>? sink, int playerId)
    {
        if (sink is null)
        {
            session.TryUpgradeSelectedTower();
            return;
        }
        if (session.SelectedTower is { } tower)
            sink(new GameCommand { PlayerId = playerId, Type = GameCommandType.UpgradeTower, EntityId = tower.Id });
        else if (session.SelectedGenerator is not null)
            sink(new GameCommand { PlayerId = playerId, Type = GameCommandType.UpgradeGenerator });
    }

    private static void RequestUpgradeChoice(MaximalBastion.GameSession session, int choiceIndex,
        Action<GameCommand>? sink, int playerId)
    {
        if (session.SelectedTower is { RequiresDoctrine: true } doctrineTower &&
            choiceIndex >= 0 && choiceIndex < doctrineTower.Definition.Tier2Doctrines.Count)
        {
            RequestDoctrine(session, doctrineTower.Definition.Tier2Doctrines[choiceIndex].Id, sink, playerId);
            return;
        }

        if (session.SelectedTower is { RequiresSpecialization: true } specializationTower &&
            choiceIndex >= 0 && choiceIndex < specializationTower.Definition.Specializations.Count)
        {
            RequestSpecialization(session, specializationTower.Definition.Specializations[choiceIndex].Id, sink, playerId);
            return;
        }

        if (choiceIndex == 0 && (session.SelectedTower is null || session.SelectedTower.CanUpgrade))
            RequestUpgrade(session, sink, playerId);
    }

    private static void RequestSpecialization(MaximalBastion.GameSession session, string specializationId, Action<GameCommand>? sink, int playerId)
    {
        if (session.SelectedTower is not { } tower) return;
        if (sink is null)
        {
            session.TrySpecializeTower(tower.Id, specializationId, playerId);
            return;
        }
        sink(new GameCommand
        {
            PlayerId = playerId,
            Type = GameCommandType.SpecializeTower,
            EntityId = tower.Id,
            SpecializationId = specializationId
        });
    }

    private static void RequestDoctrine(MaximalBastion.GameSession session, string doctrineId, Action<GameCommand>? sink, int playerId)
    {
        if (session.SelectedTower is not { } tower) return;
        if (sink is null)
        {
            session.TryChooseTowerDoctrine(tower.Id, doctrineId, playerId);
            return;
        }
        sink(new GameCommand
        {
            PlayerId = playerId,
            Type = GameCommandType.ChooseDoctrine,
            EntityId = tower.Id,
            DoctrineId = doctrineId
        });
    }

    private static void RequestOverdrive(MaximalBastion.GameSession session, Action<GameCommand>? sink, int playerId)
    {
        if (!session.ProtocolsEnabled) return;
        if (session.SelectedTower is not { } tower) return;
        if (sink is null)
        {
            session.TryOverdriveTower(tower.Id, playerId);
            return;
        }
        sink(new GameCommand { PlayerId = playerId, Type = GameCommandType.OverdriveTower, EntityId = tower.Id });
    }

    private static void RequestAutoProtocol(MaximalBastion.GameSession session, Action<GameCommand>? sink, int playerId)
    {
        if (!session.ProtocolsEnabled) return;
        if (session.SelectedTower is not { } tower)
        {
            session.TrySelectTower(session.AutoOverdriveTowerId);
            return;
        }
        if (tower.IsApex) return;
        if (sink is null)
        {
            session.TryToggleAutoProtocol(tower.Id, playerId);
            return;
        }
        sink(new GameCommand { PlayerId = playerId, Type = GameCommandType.ToggleAutoProtocol, EntityId = tower.Id });
    }

    private static void RequestSell(MaximalBastion.GameSession session, Action<GameCommand>? sink, int playerId)
    {
        if (sink is null)
        {
            session.TrySellSelectedTower();
            return;
        }
        if (session.SelectedTower is { } tower)
            sink(new GameCommand { PlayerId = playerId, Type = GameCommandType.SellTower, EntityId = tower.Id });
        else if (session.SelectedGenerator is not null)
            sink(new GameCommand { PlayerId = playerId, Type = GameCommandType.SellGenerator });
    }

    public UiAction HandlePausedInput(InputSnapshot input, MaximalBastion.GameSession session)
    {
        _hudPointer = input.IsMouseOverLogicalCanvas ? input.MousePosition : new Vector2(-1, -1);
        _hudPressed = input.LeftPressed;
        if (input.EscapePressed || input.PausePressed)
        {
            _restartArmed = false;
            return UiAction.Resume;
        }
        if (!input.LeftPressed) return UiAction.None;
        var point = input.MousePosition.ToPoint();
        for (var selection = 0; selection < 6; selection++)
        {
            if (!PauseMenuOptionRectangle(selection).Contains(point)) continue;
            return ActivatePauseMenuOption(selection, session);
        }
        return UiAction.None;
    }

    private UiAction ActivatePauseMenuOption(int selection, MaximalBastion.GameSession session)
    {
        if (selection == 4)
        {
            if (_restartArmed)
            {
                _restartArmed = false;
                return UiAction.Restart;
            }
            _restartArmed = true;
            return UiAction.None;
        }
        _restartArmed = false;
        return selection switch
        {
            0 => UiAction.Resume,
            1 => UiAction.Settings,
            2 when session.CanSaveCheckpoint => UiAction.SaveGame,
            3 when _saveAvailable => UiAction.LoadGame,
            5 => UiAction.MainMenu,
            _ => UiAction.None
        };
    }

    private static Rectangle PauseMenuOptionRectangle(int selection) => selection switch
    {
        0 => PauseResumeBounds,
        1 => PauseSettingsBounds,
        2 => PauseSaveBounds,
        3 => PauseLoadBounds,
        4 => PauseRestartBounds,
        5 => PauseMainMenuBounds,
        _ => Rectangle.Empty
    };

    private void MoveSaveSlotSelection(int delta)
    {
        if (_saveSlots.Count == 0) return;
        var current = _saveSlots.ToList().FindIndex(slot => slot.Slot == _selectedSaveSlot);
        var next = Math.Clamp(current < 0 ? 0 : current + delta, 0, _saveSlots.Count - 1);
        _selectedSaveSlot = _saveSlots[next].Slot;
        _saveSlotPage = next / _saveSlotRows.Length;
        _saveSlotDeleteArmed = false;
    }

    private void MoveSaveSlotPage(int delta)
    {
        if (_saveSlots.Count == 0) return;
        var pageCount = Math.Max(1, (_saveSlots.Count + _saveSlotRows.Length - 1) / _saveSlotRows.Length);
        var nextPage = Math.Clamp(_saveSlotPage + delta, 0, pageCount - 1);
        if (nextPage == _saveSlotPage) return;
        _saveSlotPage = nextPage;
        _selectedSaveSlot = _saveSlots[_saveSlotPage * _saveSlotRows.Length].Slot;
        _saveSlotDeleteArmed = false;
    }

    private void MoveRunHistorySelection(int delta)
    {
        if (_runHistory.Count == 0) return;
        _selectedRunHistoryIndex = Math.Clamp(_selectedRunHistoryIndex + delta, 0, _runHistory.Count - 1);
        _runHistoryPage = _selectedRunHistoryIndex / _saveSlotRows.Length;
        _runHistoryDeleteArmed = false;
    }

    private void MoveRunHistoryPage(int delta)
    {
        if (_runHistory.Count == 0) return;
        var pageCount = Math.Max(1, (_runHistory.Count + _saveSlotRows.Length - 1) / _saveSlotRows.Length);
        var nextPage = Math.Clamp(_runHistoryPage + delta, 0, pageCount - 1);
        if (nextPage == _runHistoryPage) return;
        _runHistoryPage = nextPage;
        _selectedRunHistoryIndex = _runHistoryPage * _saveSlotRows.Length;
        _runHistoryDeleteArmed = false;
    }

    public UiAction HandleResultInput(InputSnapshot input, bool victory)
    {
        _hudPointer = input.IsMouseOverLogicalCanvas ? input.MousePosition : new Vector2(-1, -1);
        _hudPressed = input.LeftPressed;
        if (input.TabPressed || input.NavigateLeftPressed || input.NavigateRightPressed ||
            input.NavigateUpPressed || input.NavigateDownPressed)
        {
            _restartArmed = false;
            var reverse = input.NavigateLeftPressed || input.NavigateUpPressed;
            MoveResultSelection(victory, reverse ? -1 : 1);
            return UiAction.None;
        }
        if (input.EscapePressed)
        {
            if (_resultDetails) { _resultDetails = false; return UiAction.None; }
            if (_restartArmed) { _restartArmed = false; return UiAction.None; }
            return UiAction.MainMenu;
        }
        if (input.EnterPressed) return ActivateResultSelection(victory);
        if (!input.LeftPressed) return UiAction.None;
        var point = input.MousePosition.ToPoint();
        var optionCount = victory ? 4 : 5;
        for (var selection = 0; selection < optionCount; selection++)
        {
            if (!ResultOptionRectangle(selection, victory).Contains(point)) continue;
            if (!ResultOptionEnabled(selection, victory)) return UiAction.None;
            _resultMenuSelection = selection;
            return ActivateResultSelection(victory);
        }
        return UiAction.None;
    }

    private void MoveResultSelection(bool victory, int delta)
    {
        var optionCount = victory ? 4 : 5;
        for (var attempts = 0; attempts < optionCount; attempts++)
        {
            _resultMenuSelection = (_resultMenuSelection + delta + optionCount) % optionCount;
            if (ResultOptionEnabled(_resultMenuSelection, victory)) return;
        }
    }

    private UiAction ActivateResultSelection(bool victory)
    {
        if (_resultMenuSelection == (victory ? 3 : 4))
        {
            _restartArmed = false;
            _resultDetails = !_resultDetails;
            return UiAction.None;
        }
        var restartSelection = victory ? 1 : 2;
        if (_resultMenuSelection == restartSelection)
        {
            if (_restartArmed)
            {
                _restartArmed = false;
                return UiAction.Restart;
            }
            _restartArmed = true;
            return UiAction.None;
        }
        _restartArmed = false;
        if (victory)
            return _resultMenuSelection == 0 ? UiAction.ContinueEndless : UiAction.MainMenu;
        return _resultMenuSelection switch
        {
            0 => UiAction.ViewField,
            1 when _retryCheckpointWave.HasValue => UiAction.RetryWave,
            3 => UiAction.MainMenu,
            _ => UiAction.None
        };
    }

    private bool ResultOptionEnabled(int selection, bool victory) =>
        victory || selection != 1 || _retryCheckpointWave.HasValue;

    private Rectangle ResultOptionRectangle(int selection, bool victory) => victory
        ? selection switch
        {
            0 => _resultContinueButton,
            1 => _resultRestartButton,
            2 => _resultMenuButton,
            3 => ResultDetailsBounds,
            _ => Rectangle.Empty
        }
        : selection switch
    {
        0 => _defeatFieldButton,
        1 => _defeatRetryButton,
        2 => _defeatRestartButton,
        3 => _defeatMenuButton,
        4 => ResultDetailsBounds,
        _ => Rectangle.Empty
    };

    public UiAction HandleDefeatFieldInput(InputSnapshot input)
    {
        UpdateBattlefieldPointer(input);
        if (input.EscapePressed) return UiAction.ViewResults;
        return input.LeftPressed && _fieldResultsButton.Contains(input.MousePosition.ToPoint())
            ? UiAction.ViewResults
            : UiAction.None;
    }

    public void Draw(SpriteBatch batch, PrimitiveRenderer p, GameState state, MaximalBastion.GameSession? session,
        Matrix? transform = null)
    {
        _intelTransform = transform ?? Matrix.Identity;
        LastMenuHeading = null;
        _readOnlyInspection = state is GameState.DefeatField or GameState.RunHistoryField;
        _archivedLayoutInspection = state == GameState.RunHistoryField;
        PlacementTooltipBounds = null;
        if (_readOnlyInspection)
        {
            _hoveredTowerCardId = null;
            _hoveredTacticalPlacement = TacticalPlacementKind.None;
            _hoveredUpgradePreview = null;
            _hoveredUpgradePreviewLabel = null;
            _hoveredPowerNode = session?.Map.Definition.PowerNodes.FirstOrDefault(node =>
                Vector2.DistanceSquared(node.Position.ToVector2(), _hudPointer) <= node.Radius * node.Radius);
            CloseTargetPicker();
        }
        var battlefieldTooltips = (state == GameState.Playing || _readOnlyInspection) && session is { IsCoOpPaused: false };
        if (!battlefieldTooltips) ResetTooltip();
        if (state == GameState.MainMenu)
        {
            DrawMainMenu(batch, p, transform ?? Matrix.Identity);
            return;
        }
        if (state == GameState.ReleaseNotes)
        {
            DrawReleaseNotes(batch, p);
            return;
        }
        if (state == GameState.GameSetup)
        {
            DrawGameSetup(batch, p);
            return;
        }
        if (state == GameState.LoadingTransition)
        {
            DrawLoadingTransition(batch, p);
            return;
        }
        if (state == GameState.Settings)
        {
            DrawSettings(batch, p);
            return;
        }
        if (state == GameState.SaveSlots)
        {
            DrawSaveSlots(batch, p);
            return;
        }
        if (state == GameState.RunHistory)
        {
            DrawRunHistory(batch, p);
            return;
        }
        if (state == GameState.CoOpMenu)
        {
            DrawCoOpMenu(batch, p);
            return;
        }
        if (state == GameState.CoOpLobby)
        {
            DrawCoOpLobby(batch, p);
            return;
        }

        if (session is null) return;
        DrawEnemySelection(batch, p, session);
        if (state == GameState.Playing && !_targetPickerOpen && _hoveredUpgradePreview is { } upgrade &&
            session.SelectedTower is { } selected)
        {
            var current = selected.IsSupport ? selected.EffectiveAuraRange : session.GetEffectiveRange(selected);
            var prospective = selected.IsSupport
                ? upgrade.AuraRange * (1f + (selected.IsOverdriven ? selected.Protocol.AuraRangeBonus : 0))
                : upgrade.Range * current / MathF.Max(1, selected.Level.Range);
            if (MathF.Abs(prospective - current) >= 2)
                p.DashedRing(batch, selected.Position, prospective, ColorPalette.Violet * .82f,
                    2 * (int)MathF.Ceiling(prospective * .20f), 1);
        }
        DrawHud(batch, p, session);
        DrawSidebar(batch, p, session);
        if (state == GameState.Playing && session.IsCoOp) DrawRemoteCoOpCursor(batch, p, session);
        if (state == GameState.Playing && session.PlacementTowerId is null &&
            session.TacticalPlacement == TacticalPlacementKind.None && !session.IsCoOpPaused)
            DrawAnnouncement(batch, p, session);
        if (state == GameState.Playing && session.IsCoOpPaused)
        {
            DrawCoOpPausedBanner(batch, p, session.CoOpPausePlayerId);
        }
        if (state == GameState.Paused) DrawPauseOverlay(batch, p, session);
        else if (state == GameState.CoOpReconnect) DrawCoOpReconnectOverlay(batch, p);
        else if (state == GameState.Victory) DrawResultOverlay(batch, p, session, true);
        else if (state == GameState.Defeat) DrawResultOverlay(batch, p, session, false);
        else if (state == GameState.DefeatField) DrawDefeatFieldControls(batch, p);
        else if (state == GameState.RunHistoryField) DrawRunHistoryFieldControls(batch, p);
        if (state == GameState.Playing && !session.IsCoOpPaused &&
            (session.PlacementTowerId is not null || session.TacticalPlacement != TacticalPlacementKind.None))
        {
            ResetTooltip();
            DrawPlacementTooltip(batch, p, session);
        }
        else if (battlefieldTooltips)
        {
            if (HudThreatBounds.Contains(_hudPointer.ToPoint()))
            {
                var live = session.Enemies.Count(enemy => !enemy.IsDead && !enemy.HasEscaped);
                SetTooltipHover(HudThreatBounds, $"{live} on field · {Math.Max(0, session.EnemiesRemaining - live)} queued");
            }
            else if (_autoProtocolButton.Contains(_hudPointer.ToPoint()) && session.SelectedTower is null &&
                     session.Towers.FirstOrDefault(t => t.Id == session.AutoOverdriveTowerId) is { } armed)
                SetTooltipHover(_autoProtocolButton, $"Auto · {armed.Definition.DisplayName}");
            else SetTooltipHover(_lockedApexButton, ApexUnlockTooltipText);
            DrawHoverTooltip(batch, p);
        }
    }

    private void DrawRemoteCoOpCursor(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session)
    {
        if (_remoteCoOpCursor is not { } position || _remoteCoOpCursorPlayerId is < 1 or > 2) return;
        var color = _remoteCoOpCursorPlayerId == 1 ? ColorPalette.Cyan : ColorPalette.Coral;
        var ghostPosition = _remoteCoOpHasPlacementPreview ? _remoteCoOpPlacementPreviewPosition : position;
        if (!string.IsNullOrWhiteSpace(_remoteCoOpPlacementTowerId) &&
            session.Content.Towers.TryGetValue(_remoteCoOpPlacementTowerId, out var placementDefinition))
        {
            var needlePreview = placementDefinition.Id.Equals("needle_turret", StringComparison.OrdinalIgnoreCase);
            DrawRemotePlacementGhost(batch, p, ghostPosition, placementDefinition.Id, placementDefinition.Visual, 1,
                needlePreview ? ColorPalette.NeedlePlacementGhostPrimaryAlpha : ColorPalette.PlacementGhostPrimaryAlpha);
            if (_remoteCoOpHasPlacementPreview)
                GameRenderer.DrawPowerNodePlacementIndicator(batch, p, _remoteCoOpPlacementPreviewPosition,
                    session.Map.GetPowerNodes(_remoteCoOpPlacementPreviewPosition));
        }
        else if (_remoteCoOpTacticalPlacement == TacticalPlacementKind.PulsePlate)
        {
            var plate = session.Content.Tactics.EmergencyDefense;
            DrawRemotePlacementGhost(batch, p, ghostPosition, plate.Id, plate.Visual, plate.Charges);
        }
        else if (_remoteCoOpTacticalPlacement == TacticalPlacementKind.ChargeForge)
        {
            var forge = session.Content.Tactics.Generator;
            DrawRemotePlacementGhost(batch, p, ghostPosition, forge.Id, forge.Visual, 1);
        }
        if (_remoteCoOpSelectedTowerId > 0 && session.Towers.FirstOrDefault(tower => tower.Id == _remoteCoOpSelectedTowerId) is { } tower)
        {
            var radius = tower.Definition.Visual.Radius;
            var tag = RemoteSelectionTag(session, tower);
            var tagAnchor = Vector2.Clamp(tower.Position, new Vector2(tag.Left, tag.Top), new Vector2(tag.Right, tag.Bottom));
            var direction = Vector2.Normalize(tagAnchor - tower.Position);
            var towerAnchor = tower.Position + direction * (radius + 2);
            p.Line(batch, tagAnchor, towerAnchor, ColorPalette.Ink, 3);
            p.Line(batch, tagAnchor, towerAnchor, color * .8f, 1);
            var shadow = new Rectangle(tag.X - 2, tag.Y - 2, tag.Width + 4, tag.Height + 4);
            p.FillRect(batch, shadow, ColorPalette.WithAlpha(ColorPalette.Ink, 245));
            p.FillRect(batch, tag, ColorPalette.PanelAlt);
            p.DrawRect(batch, tag, Color.Lerp(ColorPalette.Metal, color, .28f), 1);
            p.FillRect(batch, new Rectangle(tag.Left + 2, tag.Top + 3, 2, tag.Height - 6), color);
            p.Line(batch, new Vector2(tag.Left + 6, tag.Top + 2), new Vector2(tag.Right - 3, tag.Top + 2), color * .55f);
            DrawFittedCenteredText(batch, $"P{_remoteCoOpCursorPlayerId}", tag.Center.ToVector2() + Vector2.UnitX,
                ColorPalette.Paper, .54f, tag.Width - 8, preserveInk: true);
        }
        var cursorTail = position + new Vector2(8, 11);
        p.Line(batch, position, cursorTail, ColorPalette.Ink, 6);
        p.Line(batch, position + new Vector2(2, 3), cursorTail, ColorPalette.Metal, 3);
        p.Line(batch, position, position + new Vector2(4, 5.5f), color, 2);
        DrawText(batch, $"P{_remoteCoOpCursorPlayerId}", position + new Vector2(13, -17), color, .48f);
    }

    private void DrawRemotePlacementGhost(SpriteBatch batch, PrimitiveRenderer p, Vector2 modelPosition,
        string hardwareId, TowerVisualData visual, int marks,
        byte primaryAlpha = ColorPalette.PlacementGhostPrimaryAlpha)
    {
        BattlefieldInteractionArt.DrawPlacementFootprint(batch, p, modelPosition, visual.Radius, hardwareId,
            _remoteCoOpHasPlacementPreview, .65f, !_settings.ReducedEffects);
        var breath = _settings.ReducedEffects ? .5f : (MathF.Sin(_visualTimeSeconds * 2.2f) + 1f) * 0.5f;
        var pulse = 0.985f + breath * 0.025f;
        NightGridArt.Tower(batch, p, modelPosition, visual.Radius * pulse, hardwareId, marks,
            opacity: primaryAlpha / 255f, lights: !_settings.ReducedEffects, groundEffects: false);
    }

    private void DrawHud(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session)
    {
        if (_resourceSession != session)
        {
            _resourceSession = session;
            _previousCredits = session.Economy.Credits;
            _creditPulse = _lifeNotice = _plateNotice = 0;
            _lastLives = session.Economy.Lives;
            _lastInventory = session.EmergencyInventory;
        }
        if (session.Economy.Lives < _lastLives)
        {
            _livesLost = (_lifeNotice > 0 ? _livesLost : 0) + _lastLives - session.Economy.Lives;
            _lifeNotice = 1.2f;
        }
        _lastLives = session.Economy.Lives;
        if (session.EmergencyInventory != _lastInventory)
        {
            _plateNotice = session.EmergencyInventory > _lastInventory && session.Generator is not null ? 1.2f : 0;
            _lastInventory = session.EmergencyInventory;
        }
        if (_previousCredits != session.Economy.Credits)
        {
            _creditChange = session.Economy.Credits - _previousCredits;
            _previousCredits = session.Economy.Credits;
            _creditPulse = _settings.ReducedEffects ? 0 : .7f;
        }
        CommandSurfaceArt.Surface(batch, p, new Rectangle(0, 0, GameConstants.LogicalWidth, GameConstants.TopBarHeight), ColorPalette.Cyan, 0, false);
        p.FillRect(batch, new Rectangle(0, GameConstants.TopBarHeight - 2, GameConstants.LogicalWidth, 2), ColorPalette.Cyan);
        DrawHudMetrics(batch, p, session);

        _startWaveButton = new Rectangle(450, 9, 170, 38);
        _speedButton = new Rectangle(630, 9, 76, 38);
        _pauseButton = new Rectangle(716, 9, 90, 38);
        var startWaveLabel = session.IsSandbox
            ? session.SandboxWaveActive ? $"DEPLOYING W{_sandboxWaveNumber}" : $"SEND TEST W{_sandboxWaveNumber}"
            : SoloWaveButtonLabel(session, _settings.AutoStartWaves, _settings.AutoStartDelaySeconds);
        var startWaveEnabled = session.CanStartWave && !session.IsCoOpPaused;
        if (session.IsCoOp && session.CanStartWave)
        {
            var localBit = 1 << (session.LocalPlayerId - 1);
            var localReady = (_coOpWaveReadyMask & localBit) != 0;
            startWaveLabel = CoOpWaveButtonLabel(session.LocalPlayerId, session.CurrentWave,
                _coOpWaveReadyMask, _coOpWaveStartQueued, _coOpEarlyBonusQueued, session.IntermissionRemaining);
            startWaveEnabled = !_coOpWaveStartQueued && !localReady;
        }
        DrawButton(batch, p, _startWaveButton, startWaveLabel, startWaveEnabled, ColorPalette.Green,
            session.IsSandbox ? ColorPalette.Paper : null, "SPC");
        DrawButton(batch, p, _speedButton, session.Speed >= 1.5f ? "2x" : "1x", !session.IsCoOpPaused, ColorPalette.Violet,
            session.IsSandbox ? ContrastAwareButtonTextColor(ColorPalette.Violet) : null, "S");
        var pauseLabel = session.IsCoOpPaused ? "RESUME" : "PAUSE";
        var pauseFill = session.IsCoOpPaused ? ColorPalette.Green : ColorPalette.Coral;
        DrawButton(batch, p, _pauseButton, pauseLabel, !session.IsCoOp || _coOpPeerConnected, pauseFill,
            session.IsSandbox ? ContrastAwareButtonTextColor(pauseFill) : null, "P");

        if (!session.IsSandbox)
        {
            _sandboxWavePreviousButton = Rectangle.Empty;
            _sandboxWaveNextButton = Rectangle.Empty;
            _sandboxWaveSignalsButton = Rectangle.Empty;
        }

        DrawHudRunContext(batch, p, session);
    }

    private void DrawCoOpPausedBanner(SpriteBatch batch, PrimitiveRenderer p, int pausedByPlayerId)
    {
        var rect = _coOpPausedBanner;
        p.FillRect(batch, rect, ColorPalette.Navy);
        p.FillRect(batch, new Rectangle(rect.X, rect.Y, 5, rect.Height), ColorPalette.Green);
        p.DrawRect(batch, rect, ColorPalette.Cyan, 2);
        var owner = pausedByPlayerId is 1 or 2 ? $"P{pausedByPlayerId}" : "PEER";
        DrawFittedCenteredText(batch, $"{owner} PAUSED",
            new Vector2(rect.Center.X, rect.Center.Y), ColorPalette.Paper, 0.44f, rect.Width - 20);
    }

    private void DrawAnnouncement(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session)
    {
        if (!session.HasVisibleAnnouncement || session.AnnouncementTitle is not { } title) return;
        var fade = MathHelper.Clamp(session.AnnouncementRemaining / 0.35f, 0, 1);
        var alpha = (byte)(232 * fade);
        var accent = session.AnnouncementPositive ? ColorPalette.Green : ColorPalette.Gold;
        var rect = new Rectangle(240, 64, 480, 48);
        p.FillRect(batch, rect, ColorPalette.WithPremultipliedAlpha(ColorPalette.Navy, alpha));
        p.FillRect(batch, new Rectangle(rect.X, rect.Y, 5, rect.Height), ColorPalette.WithPremultipliedAlpha(accent, alpha));
        DrawFittedCenteredText(batch, FormatFieldSeparators(title), new Vector2(rect.Center.X, rect.Y + 14),
            ColorPalette.Paper * fade, 0.59f, rect.Width - 32);
        DrawFittedCenteredText(batch, FormatFieldSeparators(session.AnnouncementSubtitle) ?? "", new Vector2(rect.Center.X, rect.Y + 34),
            ColorPalette.Muted * fade, 0.44f, rect.Width - 32);
    }

    private void DrawTacticalBar(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session)
    {
        _emergencyButton = _generatorButton = _overdriveButton = _autoProtocolButton = Rectangle.Empty;
        if (session.IsCoOpPaused) return;
        var platesBounds = new Rectangle(972, 98, 296, 28);
        var forgeBounds = new Rectangle(972, 132, 296, 28);
        var protocolBounds = new Rectangle(972, 166, 218, 28);
        var autoBounds = new Rectangle(1196, 166, 72, 28);
        if (_readOnlyInspection)
        {
            var record = _archivedLayoutInspection ? SelectedRunHistoryEntry : null;
            var stats = session.Statistics;
            var labels = InspectionTacticalLabels(record?.PlateDeployments ?? stats.EmergencyDeployments,
                record?.ForgePurchases ?? stats.GeneratorPurchases, session.Generator?.LevelIndex + 1,
                record?.ProtocolActivations ?? stats.ProtocolActivations,
                record is null ? stats.AutoProtocolUsed : record.AutoProtocolUsed);
            DrawButton(batch, p, platesBounds, labels.Plates, false, ColorPalette.Muted);
            DrawButton(batch, p, forgeBounds, labels.Forge, false, ColorPalette.Muted);
            DrawButton(batch, p, protocolBounds, labels.Protocol, false, ColorPalette.Muted);
            DrawButton(batch, p, autoBounds, labels.Auto, false, ColorPalette.Muted);
            return;
        }
        if (session.TacticalSystemsEnabled)
        {
            _emergencyButton = platesBounds;
            _generatorButton = forgeBounds;
            DrawButton(batch, p, _emergencyButton, PulsePlateButtonLabel(session), session.CanBeginPulsePlatePlacement,
                ColorPalette.Gold, ColorPalette.Ink, "Q", centerHotkeyVertically: true,
                selected: session.TacticalPlacement == TacticalPlacementKind.PulsePlate);

            if (_plateNotice > 0)
                DrawFittedCenteredText(batch, "+1", new Vector2(993, _emergencyButton.Center.Y), ColorPalette.GreenText, .65f, 30);

            var generator = session.Content.Tactics.Generator;
            var generatorLabel = session.Generator is { } active
                ? session.EmergencyInventory >= active.Level.Capacity
                    ? $"FORGE L{active.LevelIndex + 1} | FULL"
                    : session.Waves.IsActive
                        ? $"FORGE L{active.LevelIndex + 1} | +1 IN {active.ProductionRemaining:0}s"
                        : $"FORGE L{active.LevelIndex + 1} | PAUSED {active.ProductionRemaining:0}s"
                : $"FORGE {generator.PurchaseCost}";
            DrawButton(batch, p, _generatorButton, generatorLabel, session.CanUseForgeControl, ColorPalette.Green,
                hotkey: "G", centerHotkeyVertically: true,
                selected: session.TacticalPlacement == TacticalPlacementKind.ChargeForge);
        }
        else
        {
            DrawButton(batch, p, platesBounds, "PLATES DISABLED", false, ColorPalette.Muted);
            DrawButton(batch, p, forgeBounds, "FORGE DISABLED", false, ColorPalette.Muted);
        }

        var selected = session.SelectedTower;
        var activeOverdrives = session.Towers.Where(tower => tower.IsOverdriven).OrderBy(tower => tower.Id).ToArray();
        if (!session.ProtocolsEnabled)
        {
            var apex = selected is { IsApex: true } ? selected : activeOverdrives.FirstOrDefault()
                ?? session.Towers.FirstOrDefault(tower => tower.IsApex);
            var status = apex is null ? "PROTOCOL DISABLED"
                : selected is not { IsApex: true } && activeOverdrives.Length > 1
                ? $"{activeOverdrives.Length} PROTOCOLS ACTIVE"
                : apex.IsOverdriven ? $"{apex.Protocol.DisplayName.ToUpperInvariant()}  {apex.OverdriveRemaining:0.0}s"
                : apex.ApexProtocolCooldownRemaining > 0 ? $"APEX AUTO  {apex.ApexProtocolCooldownRemaining:0.0}s" : "APEX AUTO  READY";
            DrawButton(batch, p, protocolBounds, status, false, ColorPalette.Coral, statusActive: apex?.IsOverdriven == true);
            DrawButton(batch, p, autoBounds, "AUTO DISABLED", false, ColorPalette.Muted);
            return;
        }
        _overdriveButton = protocolBounds;
        _autoProtocolButton = autoBounds;
        var selectedApexCooldown = selected?.ApexProtocolCooldownRemaining ?? 0;
        var overdriveReady = selected is not null &&
            session.OverdriveCooldownRemaining <= 0 && !selected.IsOverdriven && selectedApexCooldown <= 0;
        var overdriveLabel = selected is null
            ? activeOverdrives.Length > 1 ? $"{activeOverdrives.Length} PROTOCOLS ACTIVE"
                : activeOverdrives.Length == 1 ? $"{activeOverdrives[0].Protocol.DisplayName.ToUpperInvariant()} {activeOverdrives[0].OverdriveRemaining:0.0}s"
                : session.OverdriveCooldownRemaining > 0 ? $"COOLDOWN | {session.OverdriveCooldownRemaining:0.0}s"
                : "PROTOCOL | READY"
            : selected is { IsApex: true } && selected.IsOverdriven
                ? $"{selected.Protocol.DisplayName.ToUpperInvariant()} {selected.OverdriveRemaining:0.0}s"
            : selected is { IsApex: true } && selectedApexCooldown > 0
                    ? $"APEX AUTO | {selectedApexCooldown:0.0}s"
                    : overdriveReady && selected is not null && activeOverdrives.Length > 0
                        ? $"{selected.Protocol.DisplayName.ToUpperInvariant()} | {activeOverdrives.Length} AUTO"
                    : activeOverdrives.Length > 1
                        ? $"{activeOverdrives.Length} PROTOCOLS ACTIVE"
                        : activeOverdrives.Length == 1
                            ? $"{activeOverdrives[0].Protocol.DisplayName.ToUpperInvariant()} {activeOverdrives[0].OverdriveRemaining:0.0}s"
                            : session.OverdriveCooldownRemaining > 0
                                ? $"COOLDOWN | {session.OverdriveCooldownRemaining:0.0}s"
                                : selected is null ? "PROTOCOL | SELECT" : selected.Protocol.DisplayName.ToUpperInvariant();
        var showingActive = !overdriveReady && activeOverdrives.Length > 0 &&
            (selected is null || selected.IsOverdriven || selectedApexCooldown <= 0);
        DrawButton(batch, p, _overdriveButton, overdriveLabel, overdriveReady, ColorPalette.Coral,
            hotkey: "E", statusActive: showingActive, centerHotkeyVertically: true);
        var timedActiveTower = selected is { IsOverdriven: true } ? selected :
            activeOverdrives.Length == 1 ? activeOverdrives[0] : null;
        if (showingActive && timedActiveTower is not null)
        {
            var remaining = Math.Clamp(timedActiveTower.OverdriveRemaining /
                MathF.Max(.01f, timedActiveTower.Protocol.DurationSeconds), 0, 1);
            p.FillRect(batch, new Rectangle(_overdriveButton.X + 4, _overdriveButton.Bottom - 3,
                (int)MathF.Round((_overdriveButton.Width - 8) * remaining), 2), ColorPalette.Coral);
        }
        var armedAutoTower = session.Towers.FirstOrDefault(tower => tower.Id == session.AutoOverdriveTowerId);
        var autoActive = selected is not null && armedAutoTower == selected;
        var autoLabel = selected is { IsApex: true } ? "AUTO SELF" :
            autoActive ? "AUTO ON" : armedAutoTower is not null ? selected is null ? "ARMED" : "AUTO MOVE" : "AUTO OFF";
        var autoEnabled = selected is not { IsApex: true } &&
            (selected is not null || armedAutoTower is not null);
        DrawButton(batch, p, _autoProtocolButton, autoLabel, autoEnabled,
            ColorPalette.Auto, hotkey: autoEnabled ? "A" : null, centerHotkeyVertically: true);
    }

    internal static (string Plates, string Forge, string Protocol, string Auto) InspectionTacticalLabels(
        int plates, int forgePurchases, int? forgeLevel, int protocols, bool? autoUsed) =>
        ($"PLATES PLACED  {plates}",
            forgeLevel.HasValue ? $"FORGE L{forgeLevel} PLACED" : forgePurchases > 0 ? "FORGE PLACED" : "NO FORGE PLACED",
            $"PROTOCOL ACTIVATIONS  {protocols}",
            autoUsed switch { true => "AUTO USED", false => "AUTO UNUSED", null => "AUTO -" });

    internal static string TowerCardSubtitle(TowerDefinition tower, bool available, bool readOnly, bool archive, int placedCount)
    {
        if (archive) return $"{placedCount} PLACED";
        if (readOnly)
        {
            var role = TowerInfo.ShortRole(tower);
            return placedCount > 0 ? $"{placedCount} PLACED  {role}" : role;
        }
        return available ? TowerInfo.ShortRole(tower) : "MODE LOCKED";
    }

    private void DrawSidebar(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session)
    {
        _lockedApexButton = Rectangle.Empty;
        CommandSurfaceArt.Surface(batch, p, new Rectangle(GameConstants.SidebarX, GameConstants.TopBarHeight, 320, GameConstants.LogicalHeight - GameConstants.TopBarHeight), ColorPalette.Cyan, 0, false);
        p.Line(batch, new Vector2(GameConstants.SidebarX, GameConstants.TopBarHeight), new Vector2(GameConstants.SidebarX, GameConstants.LogicalHeight), ColorPalette.Divider, 2);
        p.FillRect(batch, new Rectangle(972, 56, 296, 34), ColorPalette.Navy);
        if (session.IsCoOp && !session.IsSandbox)
        {
            DrawSidebarHeading(batch, "Defenses", CoOpTacticalTitleBounds.Left, CoOpTacticalTitleBounds.Center.Y, 1f);
        }
        else
        {
            DrawSidebarHeading(batch, session.IsSandbox ? "Targets" : _archivedLayoutInspection ? "Defense archive" : "Defenses",
                980, session.IsSandbox ? 73 : 77,
                session.IsSandbox ? .9f : _archivedLayoutInspection ? 0.88f : 1.0f);
        }
        if (session.IsSandbox)
            DrawSandboxBar(batch, p, session);
        else if (session.IsCoOp)
        {
            var linkLabel = CoOpSidebarLinkStatusLabel(_coOpPeerConnected, _coOpResyncing, _coOpLinkSilenceSeconds);
            var linkColor = !_coOpPeerConnected ? ColorPalette.Coral : _coOpResyncing ? ColorPalette.Cyan :
                _coOpLinkSilenceSeconds >= 5 ? ColorPalette.Coral : _coOpLinkSilenceSeconds >= 1.5f ? ColorPalette.Gold : ColorPalette.Green;
            p.FillRect(batch, CoOpLinkStatusBounds, ColorPalette.WithAlpha(ColorPalette.Ink, 120));
            p.DrawRect(batch, CoOpLinkStatusBounds, ColorPalette.WithAlpha(linkColor, 190), 1);
            DrawFittedCenteredText(batch, linkLabel, CoOpLinkStatusBounds.Center.ToVector2(), linkColor, .56f,
                CoOpLinkStatusBounds.Width - 6);
            if (session.CanStartWave)
            {
                p.FillRect(batch, CoOpReadyStatusBounds, ColorPalette.WithAlpha(ColorPalette.Ink, 72));
                DrawFittedCenteredText(batch, CoOpReadyStatusLabel(_coOpWaveReadyMask), CoOpReadyStatusBounds.Center.ToVector2(),
                    ColorPalette.Gold, .56f, CoOpReadyStatusBounds.Width - 8);
            }
        }


        if (!session.IsSandbox) DrawTacticalBar(batch, p, session);
        if (session.IsCoOpPaused)
        {
            DrawCoOpPauseSidebar(batch, p, session);
            return;
        }

        DrawSidebarDivider(batch, p, session.IsSandbox ? 200.5f : 203.5f);
        DrawSidebarHeading(batch, "Towers", 980, session.IsSandbox ? 214.5f : 215.5f, .78f);
        if (session.IsSandbox)
            DrawSandboxPlateCard(batch, p, session);

        _towerCards.Clear();
        var towers = session.Content.Towers.Values.OrderBy(x => x.PurchaseCost).ToList();
        for (var index = 0; index < towers.Count; index++)
        {
            var definition = towers[index];
            var column = index % 2;
            var row = index / 2;
            var rect = new Rectangle(972 + column * 152, 228 + row * 44, 144, 39);
            _towerCards[definition.Id] = rect;
            var available = session.IsTowerAvailable(definition.Id);
            var affordable = session.IsSandbox || session.Economy.CanAfford(definition.PurchaseCost);
            var selected = _readOnlyInspection
                ? session.SelectedTower?.Definition.Id == definition.Id
                : session.PlacementTowerId == definition.Id;
            var hovered = rect.Contains(_hudPointer.ToPoint());
            var locateTowers = _archivedLayoutInspection && hovered;
            var placedCount = 0;
            if (_readOnlyInspection)
            {
                foreach (var tower in session.Towers)
                {
                    if (tower.Definition.Id != definition.Id) continue;
                    placedCount++;
                    if (locateTowers)
                        DrawFieldBrackets(batch, p, tower.Position, definition.Visual.Radius + 2,
                            definition.Visual.AccentColor, 8, 2);
                }
            }
            var cardFill = !_readOnlyInspection && !available
                ? ColorPalette.Disabled
                : selected ? ColorPalette.Surface(NightGridArt.TowerAccent(definition.Id), .22f) : ColorPalette.PanelAlt;
            var cardOutline = _readOnlyInspection
                ? selected ? definition.Visual.PrimaryColor : ColorPalette.CardOutline
                : !available ? ColorPalette.Muted : selected ? definition.Visual.PrimaryColor : ColorPalette.CardOutline;
            p.FillRect(batch, rect, cardFill);
            if (selected || hovered)
                p.DrawRect(batch, rect, locateTowers && placedCount > 0 ? definition.Visual.AccentColor : cardOutline, selected ? 2 : 1);
            NightGridArt.Tower(batch, p, new Vector2(rect.X + 18, rect.Center.Y), 12, definition.Id,
                time: _settings.ReducedEffects ? 0 : _visualTimeSeconds);
            var showKey = !_readOnlyInspection && _settings.ShowHotkeyBadges;
            if (showKey) DrawHotkeyBadge(batch, p, rect, index == 9 ? "0" : (index + 1).ToString(), available);
            var x = rect.X + 36;
            DrawCardLine(batch, definition.DisplayName, x, rect.Y + 12, ColorPalette.Paper, .61f, rect.Right - x - (showKey ? 22 : 6));
            if (!_readOnlyInspection && available && !session.IsSandbox)
            {
                var price = definition.PurchaseCost.ToString();
                DrawCardLine(batch, price, x, rect.Y + 28, affordable ? ColorPalette.Gold : ColorPalette.Coral, .64f, 32);
                x += (int)MathF.Ceiling(_font.MeasureString(price).X * .64f * GameConstants.FontDrawScale) + 7;
            }
            var subtitle = TowerCardSubtitle(definition, available, _readOnlyInspection, _archivedLayoutInspection, placedCount);
            DrawCardLine(batch, subtitle, x, rect.Y + 28, _readOnlyInspection && placedCount > 0
                ? ColorPalette.ReadableAccent(definition.Visual.AccentColor, cardFill) : ColorPalette.Muted,
                .53f, rect.Right - x - 5);
        }

        DrawSidebarDivider(batch, p, 449);
        DrawSidebarHeading(batch, "Intel", 980, 461.5f, .78f);
        DrawTowerIntel(batch, p, session);
        if ((session.PlacementTowerId is not null || session.TacticalPlacement != TacticalPlacementKind.None) &&
            !GameSession.IsInteractiveBattlefieldPosition(_hudPointer))
        {
            var (prompt, color) = PlacementStatus(session);
            DrawFittedCenteredText(batch, prompt, new Vector2(1120, 691), color, .65f, 280);
        }
    }

    private void DrawCardLine(SpriteBatch batch, string text, float x, float centerY, Color color, float scale, int width)
    {
        (text, scale) = FitCenteredText(text, scale, width);
        var ink = TextInkExtents(_font, text);
        DrawText(batch, text, new Vector2(x, centerY - (ink.X + ink.Y) * .5f * scale * GameConstants.FontDrawScale),
            color, scale);
    }

    private void DrawSidebarHeading(SpriteBatch batch, string text, int x, float centerY, float scale)
    {
        var ink = TextInkExtents(_displayFont, text);
        var offset = (ink.X + ink.Y) * .5f * scale * _displayRasterScale * GameConstants.FontDrawScale;
        DrawDisplayText(batch, text, new Vector2(x, centerY - offset), ColorPalette.Paper, scale);
    }

    private static void DrawSidebarDivider(SpriteBatch batch, PrimitiveRenderer p, float centerY) =>
        p.Line(batch, new Vector2(980, centerY), new Vector2(1260, centerY), ColorPalette.Divider);

    private static void DrawFieldBrackets(SpriteBatch batch, PrimitiveRenderer p, Vector2 position,
        float reach, Color color, int armLength, int stroke)
    {
        var minimum = Vector2.Max(position - new Vector2(reach), new Vector2(2, GameConstants.TopBarHeight + 2));
        var maximum = Vector2.Min(position + new Vector2(reach), new Vector2(GameConstants.MapWidth - 2, GameConstants.LogicalHeight - 2));
        if (maximum.X - minimum.X < armLength * 2 || maximum.Y - minimum.Y < armLength * 2) return;
        for (var corner = 0; corner < 4; corner++)
        {
            var left = (corner & 1) == 0;
            var top = (corner & 2) == 0;
            var origin = new Vector2(left ? minimum.X : maximum.X, top ? minimum.Y : maximum.Y);
            var horizontal = origin + new Vector2(left ? armLength : -armLength, 0);
            var vertical = origin + new Vector2(0, top ? armLength : -armLength);
            p.Line(batch, origin, horizontal, ColorPalette.Canvas, stroke + 2);
            p.Line(batch, origin, vertical, ColorPalette.Canvas, stroke + 2);
            p.Line(batch, origin, horizontal, color, stroke);
            p.Line(batch, origin, vertical, color, stroke);
        }
    }

    private void DrawSandboxPlateCard(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session)
    {
        var rect = _emergencyButton = SandboxPlateBounds;
        var plateCount = session.EmergencyDefenses.Count;
        var maximumPlates = session.Content.Tactics.EmergencyDefense.MaximumActive;
        var available = session.CanBeginPulsePlatePlacement;
        var selected = session.TacticalPlacement == TacticalPlacementKind.PulsePlate;
        var accent = NightGridArt.TowerAccent("pulse_plate");
        p.FillRect(batch, rect, !available ? ColorPalette.Disabled : selected
            ? ColorPalette.Surface(accent, .22f) : ColorPalette.PanelAlt);
        if (selected || rect.Contains(_hudPointer.ToPoint()))
            p.DrawRect(batch, rect, !available ? ColorPalette.Muted : selected ? accent : ColorPalette.CardOutline,
                selected ? 2 : 1);
        NightGridArt.Tower(batch, p, new Vector2(rect.X + 17, rect.Y + rect.Height * .5f), 7, "pulse_plate",
            level: session.Content.Tactics.EmergencyDefense.Charges, opacity: available ? 1 : .5f,
            lights: available && !_settings.ReducedEffects);
        DrawPlateLabel("Plates", 34, .59f, available ? ColorPalette.Ink : ColorPalette.Muted);
        DrawPlateLabel($"{plateCount}/{maximumPlates}", 84, .55f, ColorPalette.Muted);
        if (_settings.ShowHotkeyBadges)
            DrawHotkeyBadge(batch, p, rect, "Q", available);

        void DrawPlateLabel(string text, float offset, float scale, Color color)
        {
            var ink = TextInkExtents(_font, text);
            var y = rect.Y + rect.Height * .5f - (ink.X + ink.Y) * .5f * scale * GameConstants.FontDrawScale;
            DrawText(batch, text, new Vector2(rect.X + offset, y), color, scale);
        }
    }

    private void DrawCoOpPauseSidebar(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session)
    {
        _towerCards.Clear();
        DrawHeading(batch, "Shared pause", new Rectangle(986, CoOpTacticalTitleBounds.Bottom, 268,
            CoOpPauseResumeBounds.Top - CoOpTacticalTitleBounds.Bottom), 1.02f,
            "Sidebar header", "Resume");

        DrawButton(batch, p, CoOpPauseResumeBounds, "RESUME", true, ColorPalette.Gold, primary: true);
        DrawButton(batch, p, CoOpPauseRestartBounds, _restartArmed ? "CONFIRM RESTART" : "RESTART", true,
            ColorPalette.Coral);
        DrawButton(batch, p, CoOpPauseMenuBounds, "MAIN MENU", true, ColorPalette.Violet);

        DrawFittedCenteredText(batch, PauseGameTimeLabel(session), new Vector2(1120, 408), ColorPalette.Muted, 0.42f, 268);
    }

    private void DrawSandboxBar(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session)
    {
        _emergencyButton = Rectangle.Empty;
        _generatorButton = Rectangle.Empty;
        _overdriveButton = Rectangle.Empty;
        _autoProtocolButton = Rectangle.Empty;

        _sandboxWavePreviousButton = SandboxWavePreviousBounds;
        _sandboxWaveNextButton = SandboxWaveNextBounds;
        _sandboxWaveSignalsButton = SandboxWaveSignalsBounds;
        DrawSandboxButton(batch, p, _sandboxWavePreviousButton, "W-", true, ColorPalette.Cyan, "-");
        DrawSandboxButton(batch, p, _sandboxWaveNextButton, "W+", true, ColorPalette.Cyan, "+");
        DrawSandboxButton(batch, p, _sandboxWaveSignalsButton,
            session.SandboxWaveSignalsEnabled ? "SIG ON" : "SIG OFF", !session.SandboxWaveActive,
            session.SandboxWaveSignalsEnabled ? ColorPalette.Orange : ColorPalette.Cyan, "L");

        var enemies = SandboxEnemies(session);
        _sandboxEnemyIndex = Math.Clamp(_sandboxEnemyIndex, 0, Math.Max(0, enemies.Count - 1));
        var enemy = enemies.Count > 0 ? enemies[_sandboxEnemyIndex] : null;

        _sandboxEnemyPreviousButton = new Rectangle(972, 96, 38, 28);
        var enemyDisplay = new Rectangle(1014, 96, 208, 28);
        _sandboxEnemyNextButton = new Rectangle(1226, 96, 42, 28);
        DrawSandboxButton(batch, p, _sandboxEnemyPreviousButton, "<", enemies.Count > 1, ColorPalette.Cyan, "[");
        var enemyFill = enemy?.Visual.PrimaryColor ?? ColorPalette.Cyan;
        DrawButton(batch, p, enemyDisplay, enemy?.DisplayName.ToUpperInvariant() ?? "NO TARGETS", enemy is not null,
            enemyFill, enemy is null ? ColorPalette.Muted : SandboxEnemyButtonTextColor(enemy));
        DrawSandboxButton(batch, p, _sandboxEnemyNextButton, ">", enemies.Count > 1, ColorPalette.Cyan, "]");

        _sandboxGroupButton = new Rectangle(972, 128, 70, 28);
        _sandboxRankButton = new Rectangle(1046, 128, 70, 28);
        _sandboxHealthButton = new Rectangle(1120, 128, 70, 28);
        _sandboxSignalButton = new Rectangle(1194, 128, 74, 28);
        var groupSize = SandboxGroupSizes[_sandboxGroupIndex];
        var groupLabel = groupSize == 1 ? "1 TARGET" : $"{groupSize} TARGETS";
        var rank = SelectedSandboxRank(enemy?.Id ?? "");
        var rankLabel = rank.ToString().ToUpperInvariant();
        var healthLabel = _sandboxHealthIndex switch
        {
            1 => $"W10 {session.SandboxHealthMultiplierForWave(Math.Min(10, session.TotalWaves)):0.##}x",
            2 => $"W{session.TotalWaves} {session.SandboxHealthMultiplierForWave(session.TotalWaves):0.##}x",
            3 => "IMMORTAL",
            _ => "BASE HP"
        };
        var signalRole = SandboxSignals[_sandboxSignalIndex];
        var signalLabel = signalRole switch
        {
            EnemySignalRole.None => "NO SIGNAL",
            EnemySignalRole.Accelerator => "ACCEL",
            EnemySignalRole.Restorer => "RESTORE",
            EnemySignalRole.Bulwark => "SHIELD",
            EnemySignalRole.Jammer => "SUPPRESSOR",
            _ => "DISRUPT"
        };
        DrawSandboxButton(batch, p, _sandboxGroupButton, groupLabel, true, ColorPalette.Cobalt, "G");
        DrawSandboxButton(batch, p, _sandboxRankButton, rankLabel, true,
            rank == EnemyRank.Boss ? ColorPalette.Coral : ColorPalette.Violet, "K");
        DrawSandboxButton(batch, p, _sandboxHealthButton, healthLabel, true,
            _sandboxHealthIndex == 3 ? ColorPalette.Gold : ColorPalette.Cyan, "H");
        DrawSandboxButton(batch, p, _sandboxSignalButton, signalLabel, true,
            EnemySignalGlyphRenderer.Accent(signalRole), "J");

        _sandboxSpawnButton = new Rectangle(972, 166, 48, 28);
        _sandboxResetButton = new Rectangle(1024, 166, 68, 28);
        _sandboxClearTowersButton = new Rectangle(1096, 166, 76, 28);
        _sandboxProtocolButton = new Rectangle(1176, 166, 92, 28);
        var protocolNeedsReset = HasSandboxProtocolTestState(session);
        var protocolCanStart = session.SelectedTower is { IsSandboxDisabled: false };
        DrawSandboxButton(batch, p, _sandboxSpawnButton, "SPAWN", enemy is not null, ColorPalette.Green, "F");
        DrawSandboxButton(batch, p, _sandboxResetButton, "RESET TEST", true, ColorPalette.Orange, "R");
        DrawSandboxButton(batch, p, _sandboxClearTowersButton, "CLEAR TOWERS", session.Towers.Count > 0, ColorPalette.Coral, "C");
        DrawSandboxButton(batch, p, _sandboxProtocolButton,
            protocolNeedsReset ? "RESET PROTOCOL" : protocolCanStart ? "TEST PROTOCOL" : "SELECT TOWER",
            protocolNeedsReset || protocolCanStart, ColorPalette.Violet, "E");
    }

    private void DrawTowerIntel(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session)
    {
        _targetButton = _upgradeButton = _sellButton = Rectangle.Empty;
        _specializationAButton = _specializationBButton = Rectangle.Empty;
        _sandboxRemoveTowerButton = _sandboxToggleTowerButton = Rectangle.Empty;
        _targetModeButtons.Clear();
        _targetPickerBounds = Rectangle.Empty;
        if (!_targetPickerOpen && SelectedEnemyIntelTarget(session) is { } selectedEnemy)
        {
            DrawEnemyIntel(batch, p, session, selectedEnemy);
            return;
        }
        var tacticalPreview = session.TacticalPlacement != TacticalPlacementKind.None || session.PlacementTowerId is not null
            ? session.TacticalPlacement : _hoveredTacticalPlacement;
        if (tacticalPreview == TacticalPlacementKind.PulsePlate)
        {
            DrawEmergencyIntel(batch, p, session);
            return;
        }
        if (tacticalPreview == TacticalPlacementKind.ChargeForge)
        {
            DrawGeneratorIntel(batch, p, session, session.Generator);
            return;
        }

        var previewId = session.PlacementTowerId ?? _hoveredTowerCardId;
        TowerDefinition? preview = null;
        if (previewId is not null) session.Content.Towers.TryGetValue(previewId, out preview);
        if (preview is not null)
        {
            DrawDefinitionIntel(batch, p, session, preview);
            return;
        }

        if (!_targetPickerOpen && FindEnemyIntelTarget(session, _hudPointer) is { } enemy)
        {
            DrawEnemyIntel(batch, p, session, enemy);
            return;
        }

        var tower = session.SelectedTower ?? session.HoveredTower;
        if (tower is null)
        {
            if (session.SelectedGenerator is not null || session.HoveredGenerator is not null)
            {
                DrawGeneratorIntel(batch, p, session, session.SelectedGenerator ?? session.HoveredGenerator);
                return;
            }
            if (_hoveredPowerNode is not null)
            {
                DrawSurgeZoneIntel(batch, p, _hoveredPowerNode);
                return;
            }
            var intelArea = new Rectangle(972, 474, 296, 238);
            DrawFittedCenteredText(batch, "Hover or select for details",
                intelArea.Center.ToVector2(), ColorPalette.Muted, .62f, intelArea.Width - 16);
            return;
        }

        var hasBranchChoice = tower.RequiresDoctrine || tower.RequiresSpecialization;
        var intelCard = new Rectangle(972, 474, 296, hasBranchChoice && !_readOnlyInspection ? 172 : 196);
        p.FillRect(batch, intelCard, ColorPalette.PanelAlt);

        NightGridArt.Tower(batch, p, TowerIntelIconCenter, IntelIconRadius(tower.Definition.Visual.Radius),
            tower.Definition.Id, tower.LevelIndex + 1, time: _settings.ReducedEffects ? 0 : _visualTimeSeconds,
            lights: !_settings.ReducedEffects, apex: tower.IsApex);
        var sandboxControls = session.IsSandbox && !_readOnlyInspection;
        var titleWidth = sandboxControls || session.IsCoOp ? 144 : TowerProgressionWidth;
        DrawDisplayValue(batch, tower.Definition.DisplayName, new Vector2(1036, 486), ColorPalette.Paper, .86f, titleWidth);
        DrawFittedText(batch, TowerInfo.ProgressionLabel(tower), new Vector2(1036, 508), ColorPalette.Muted,
            TowerProgressionScale, TowerProgressionWidth);
        if (session.IsCoOp)
            DrawTextRight(batch, $"PLACED P{tower.OwnerPlayerId}", new Vector2(TowerHeaderAction.Right, 486),
                ColorPalette.Muted, .60f);
        _sandboxToggleTowerButton = sandboxControls ? TowerHeaderAction : Rectangle.Empty;
        if (sandboxControls)
        {
            var toggleFill = tower.IsSandboxDisabled ? ColorPalette.Green : ColorPalette.Orange;
            DrawSandboxButton(batch, p, _sandboxToggleTowerButton, tower.IsSandboxDisabled ? "ENABLE" : "DISABLE",
                true, toggleFill, "D");
        }
        if (!_targetPickerOpen || _targetPickerTowerId != tower.Id)
        {
            var power = session.Map.GetPowerBuff(tower.Position);
            var powerNodes = session.Map.GetPowerNodes(tower.Position);
            var supportBuff = session.GetSupportBuff(tower);
            var statHeader = tower.IsSandboxDisabled
                ? "TOWER DISABLED"
                : tower.IsDisrupted
                    ? $"DISRUPTED  {tower.DisruptionRemaining:0.0}s"
                    : tower.IsSuppressed
                        ? $"SUPPRESSED  {tower.SuppressionRemaining:0.0}s"
                    : _hoveredUpgradePreviewLabel;
            var showBoostSources = !tower.IsSandboxDisabled && !tower.IsDisrupted && !tower.IsSuppressed;
            DrawTowerStatHeader(batch, statHeader,
                tower.IsSandboxDisabled ? ColorPalette.Coral : tower.IsDisrupted ? ColorPalette.Disruption :
                tower.IsSuppressed ? ColorPalette.Orange : _hoveredUpgradePreview is not null ? ColorPalette.Violet : ColorPalette.Muted,
                showBoostSources ? supportBuff : default, showBoostSources ? powerNodes : Array.Empty<PowerNodeData>());
            var comparisonStats = TowerInfo.ComparisonStats(tower.Definition, tower.Level, _hoveredUpgradePreview,
                supportBuff, power, tower.IsOverdriven ? tower.Protocol : null,
                session.GetSignalDamageMultiplier(tower), session.GetSignalRateMultiplier(tower));
            DrawTowerStatGrid(batch, comparisonStats, 548);
            DrawFittedText(batch, TowerLifetimeSummary(tower), new Vector2(980, 628), ColorPalette.Muted, .5f, 280);
        }

        if (_readOnlyInspection)
        {
            var tier = tower.IsApex ? "APEX" : tower.Specialization is not null ? $"LEVEL {tower.LevelIndex + 1}" : "";
            var target = tower.IsSupport ? "" : $"TARGET {TargetButtonLabel(tower)}";
            var details = tier.Length > 0 && target.Length > 0 ? $"{tier}  ·  {target}" : tier + target;
            DrawFittedText(batch, details, new Vector2(980, 650), ColorPalette.Muted, 0.49f, 280);
            return;
        }
        _targetButton = tower.IsSupport ? Rectangle.Empty : new Rectangle(980, 678, 88, 30);
        _upgradeButton = new Rectangle(1074, 678, 92, 30);
        _sellButton = new Rectangle(1172, 678, 94, 30);
        _sandboxRemoveTowerButton = Rectangle.Empty;
        _specializationAButton = Rectangle.Empty;
        _specializationBButton = Rectangle.Empty;
        var canManage = !_readOnlyInspection;
        if (hasBranchChoice)
        {
            _upgradeButton = Rectangle.Empty;
            // Keep the first branch in the normal upgrade position and place the
            // alternate directly beneath it, with a clear gutter below intel.
            _targetButton = tower.IsSupport ? Rectangle.Empty : new Rectangle(980, 650, 88, 28);
            _sellButton = new Rectangle(980, 686, 88, 28);
            if (session.IsSandbox) _sandboxRemoveTowerButton = _sellButton;
            _specializationAButton = new Rectangle(1074, 650, 192, 28);
            _specializationBButton = new Rectangle(1074, 686, 192, 28);
            // The full authored names fit these wide controls and are much easier
            // to understand than terse internal labels such as CALIB or APERT.
            var firstLabel = tower.RequiresDoctrine ? tower.Definition.Tier2Doctrines[0].DisplayName : tower.Definition.Specializations[0].DisplayName;
            var secondLabel = tower.RequiresDoctrine ? tower.Definition.Tier2Doctrines[1].DisplayName : tower.Definition.Specializations[1].DisplayName;
            var firstCost = tower.RequiresDoctrine ? tower.Definition.Tier2Doctrines[0].UpgradeCost : tower.Definition.Specializations[0].UpgradeCost;
            var secondCost = tower.RequiresDoctrine ? tower.Definition.Tier2Doctrines[1].UpgradeCost : tower.Definition.Specializations[1].UpgradeCost;
            var firstFill = tower.Definition.Visual.PrimaryColor;
            var firstText = TowerIntelPrimaryUpgradeTextColor(tower.Definition);
            if (!tower.IsSupport)
                DrawButton(batch, p, _targetButton, TargetButtonLabel(tower), canManage, ColorPalette.Cyan,
                    session.IsSandbox ? ContrastAwareButtonTextColor(ColorPalette.Cyan) : null, "T");
            DrawButton(batch, p, _specializationAButton, $"{firstLabel.ToUpperInvariant()} {firstCost}", canManage && session.Economy.CanAfford(firstCost),
                firstFill, firstText, "U", primary: true);
            DrawButton(batch, p, _specializationBButton, $"{secondLabel.ToUpperInvariant()} {secondCost}", canManage && session.Economy.CanAfford(secondCost),
                ColorPalette.Violet, session.IsSandbox ? ContrastAwareButtonTextColor(ColorPalette.Violet) : null, "I", primary: true);
            if (session.IsSandbox)
                DrawSandboxButton(batch, p, _sandboxRemoveTowerButton, "REMOVE", canManage, ColorPalette.Coral, "DEL");
            else
                DrawButton(batch, p, _sellButton, session.SellingEnabled ? $"SELL {tower.SellValue}" : "FIXED",
                    canManage && session.SellingEnabled, ColorPalette.Orange, hotkey: session.SellingEnabled ? "DEL" : null);
            DrawTargetPicker(batch, p, session, tower, canManage);
            return;
        }
        if (!tower.IsSupport)
            DrawButton(batch, p, _targetButton, TargetButtonLabel(tower), canManage, ColorPalette.Cyan,
                session.IsSandbox ? ContrastAwareButtonTextColor(ColorPalette.Cyan) : null, "T");
        var apexAvailable = session.CanApexUpgrade(tower);
        var apexLocked = !tower.CanUpgrade && !tower.IsApex && tower.Definition.Apex is not null &&
                         !session.ApexUpgradesUnlocked;
        var upgradeCost = apexAvailable ? tower.ApexUpgradeCost : tower.UpgradeCost;
        var upgradeLabel = tower.CanUpgrade ? $"UP {tower.UpgradeCost}"
            : apexAvailable ? $"APEX {tower.ApexUpgradeCost}"
            : tower.IsApex || apexLocked ? "APEX"
            : "MAX";
        var upgradeHotkey = tower.CanUpgrade ? "U" : apexAvailable ? "X" : null;
        DrawButton(batch, p, _upgradeButton, upgradeLabel,
            canManage && (tower.CanUpgrade || apexAvailable) && session.Economy.CanAfford(upgradeCost), ColorPalette.Violet,
            session.IsSandbox ? ContrastAwareButtonTextColor(ColorPalette.Violet) : null, upgradeHotkey, primary: true,
            symbol: tower.IsApex ? ButtonSymbol.Check : apexLocked ? ButtonSymbol.Lock : ButtonSymbol.None);
        if (session.IsSandbox)
        {
            _sandboxRemoveTowerButton = _sellButton;
            DrawSandboxButton(batch, p, _sandboxRemoveTowerButton, "REMOVE", canManage, ColorPalette.Coral, "DEL");
        }
        else
            DrawButton(batch, p, _sellButton, session.SellingEnabled ? $"SELL {tower.SellValue}" : "FIXED",
                canManage && session.SellingEnabled, ColorPalette.Orange, hotkey: session.SellingEnabled ? "DEL" : null);
        if (!tower.IsSupport) DrawTargetPicker(batch, p, session, tower, canManage);
        if (apexLocked && !_targetPickerOpen) _lockedApexButton = _upgradeButton;
    }

    private string TargetButtonLabel(TowerInstance tower) =>
        _targetPickerOpen && _targetPickerTowerId == tower.Id ? "CLOSE" : tower.TargetMode.ToString().ToUpperInvariant();

    private void DrawTargetPicker(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session,
        TowerInstance tower, bool enabled)
    {
        if (!_targetPickerOpen || _targetPickerTowerId != tower.Id || tower.IsSupport || _targetButton.IsEmpty) return;

        var modes = session.AvailableTargetModes;
        const int columns = 4;
        const int buttonWidth = 68;
        const int buttonHeight = 34;
        const int gap = 3;
        var rows = (modes.Count + columns - 1) / columns;
        var contentWidth = columns * buttonWidth + (columns - 1) * gap;
        var contentHeight = rows * buttonHeight + (rows - 1) * gap;
        var contentX = 980;
        var contentY = 560;
        DrawFittedCenteredText(batch, "TARGET PRIORITY", new Vector2(1120, 540), ColorPalette.Muted, .6f, 280);
        _targetPickerBounds = new Rectangle(contentX - 4, contentY - 4, contentWidth + 8, contentHeight + 8);
        p.FillRect(batch, _targetPickerBounds, ColorPalette.Panel);
        p.DrawRect(batch, _targetPickerBounds, ColorPalette.CardOutline);

        for (var index = 0; index < modes.Count; index++)
        {
            var mode = modes[index];
            var row = index / columns;
            var column = index % columns;
            var itemsInRow = Math.Min(columns, modes.Count - row * columns);
            var rowWidth = itemsInRow * buttonWidth + (itemsInRow - 1) * gap;
            var rowOffset = (contentWidth - rowWidth) / 2;
            var bounds = new Rectangle(contentX + rowOffset + column * (buttonWidth + gap),
                contentY + row * (buttonHeight + gap), buttonWidth, buttonHeight);
            _targetModeButtons[mode] = bounds;
            var fill = mode == tower.TargetMode ? ColorPalette.Gold : ColorPalette.Cyan;
            DrawButton(batch, p, bounds, mode.ToString().ToUpperInvariant(), enabled, fill,
                ContrastAwareButtonTextColor(fill), (index + 1).ToString(), selected: mode == tower.TargetMode);
        }
    }

    private void DrawTowerStatGrid(SpriteBatch batch, IReadOnlyList<TowerStatDisplay> stats, int top)
    {
        // Current and preview stats share fixed cells for each tower type, with
        // initially nonzero stats first and the common order kept in each group.
        // Three columns remain comfortably legible through nine authored stats;
        // only the densest tower sheets use four columns.
        var columns = TowerStatGridColumns(stats.Count);
        var columnWidth = 282 / columns;
        var rowHeight = TowerStatGridRowHeight(stats.Count);
        for (var index = 0; index < stats.Count && index < 12; index++)
        {
            var stat = stats[index];
            var color = stat.Direction switch
            {
                TowerStatDirection.Increase => ColorPalette.GreenText,
                TowerStatDirection.Decrease => ColorPalette.Coral,
                _ => ColorPalette.Ink
            };
            var column = index % columns;
            var row = index / columns;
            var position = new Vector2(980 + column * columnWidth, top + row * rowHeight);
            // Labels and values always receive separate lines. The larger base
            // scales matter when the 1280x720 canvas is displayed in a smaller
            // window; DrawFittedText only reduces individual long entries.
            DrawFittedText(batch, TowerInfo.ComparisonStatLabelText(stat), position, ColorPalette.Muted,
                TowerStatGridLabelScale(stats.Count), columnWidth - 6);
            DrawFittedText(batch, TowerInfo.ComparisonStatValueText(stat),
                position + new Vector2(0, stats.Count > 6 ? 10 : 12), color,
                TowerStatGridValueScale(stats.Count), columnWidth - 6);
        }
    }

    internal const float TowerStatGridMinimumScale = 0.36f;
    public static Color ContrastAwareButtonTextColor(Color fillColor) =>
        ColorPalette.ReadableAccent(ColorPalette.Paper, ColorPalette.Surface(fillColor, .24f));

    public static Color TowerIntelPrimaryUpgradeTextColor(TowerDefinition definition) =>
        ContrastAwareButtonTextColor(definition.Visual.PrimaryColor);
    public static Color SandboxEnemyButtonTextColor(EnemyDefinition definition) =>
        ContrastAwareButtonTextColor(definition.Visual.PrimaryColor);
    internal static int TowerStatGridColumns(int statCount) => statCount > 9 ? 4 : 3;
    internal static int TowerStatGridRowHeight(int statCount) => statCount > 6 ? 24 : 32;
    internal static float TowerStatGridLabelScale(int statCount) => TowerStatGridColumns(statCount) == 4 ? .48f : .52f;
    internal static float TowerStatGridValueScale(int statCount) => TowerStatGridColumns(statCount) == 4 ? .55f : .60f;

    private static string TowerLifetimeSummary(TowerInstance tower)
    {
        var utility = tower.LifetimeSupportDamageEquivalent > 0
            ? $"{tower.LifetimeSupportDamageEquivalent:0} SUPPORT"
            : tower.LifetimeExposeDamageEquivalent > 0
                ? $"+{tower.LifetimeExposeDamageEquivalent:0} EXPOSE"
                : tower.LifetimeArmorBreakDamageEquivalent > 0
                    ? $"+{tower.LifetimeArmorBreakDamageEquivalent:0} BREAK"
            : tower.LifetimeControlSeconds > 0
                ? $"{tower.LifetimeControlSeconds:0}s CONTROL"
                : tower.LifetimeExposeSeconds > 0
                    ? $"{tower.LifetimeExposeSeconds:0}s EXPOSE"
                    : tower.LifetimeArmorBreakSeconds > 0
                        ? $"{tower.LifetimeArmorBreakSeconds:0}s BREAK"
                        : null;
        var summary = $"LIFETIME  {tower.LifetimeDamage:0} DAMAGE  {tower.LifetimeKills} KILLS";
        return utility is null ? summary : $"{summary}  {utility}";
    }

    private void DrawDefinitionIntel(SpriteBatch batch, PrimitiveRenderer p, GameSession session, TowerDefinition definition)
    {
        var comparisonStats = TowerInfo.PlacementStats(session, definition);
        NightGridArt.Tower(batch, p, TowerIntelIconCenter, IntelIconRadius(definition.Visual.Radius), definition.Id);
        DrawDisplayValue(batch, definition.DisplayName, new Vector2(1036, 486), ColorPalette.Paper, .86f, 228);
        DrawFittedText(batch, session.IsSandbox ? TowerInfo.ShortRole(definition) : TowerInfo.PriceAndRole(definition),
            new Vector2(1036, 510), ColorPalette.Muted, .57f, 228);
        if (session.PlacementTowerId == definition.Id && session.ValidPlacementPosition is { } position &&
            !definition.Behavior.Equals("aura", StringComparison.OrdinalIgnoreCase))
            DrawTowerStatHeader(batch, null, ColorPalette.Muted, session.PlacementSupport(position), session.Map.GetPowerNodes(position));
        DrawTowerStatGrid(batch, comparisonStats, 548);
    }

    private static Color PowerNodeIntelTextColor(Color nodeColor) =>
        ColorPalette.ReadableAccent(nodeColor, ColorPalette.PanelAlt);

    private void DrawTowerStatHeader(SpriteBatch batch, string? label, Color labelColor,
        TowerBuff supportBuff, IReadOnlyList<PowerNodeData> powerNodes)
    {
        if (label is null && !supportBuff.IsActive && powerNodes.Count == 0) return;
        var parts = new List<(string Text, Color Color)>();
        if (label is not null) parts.Add((label, labelColor));
        if (supportBuff.IsActive || powerNodes.Count > 0)
        {
            if (label is not null) parts.Add(("  |  ", ColorPalette.Muted));
            if (supportBuff.IsActive) parts.Add(("BEACON", ColorPalette.BeaconHighlight));
            if (powerNodes.Count > 0)
            {
                if (supportBuff.IsActive) parts.Add((" + ", ColorPalette.Muted));
                var nodeLabel = TowerInfo.ActiveBoostSources(default, powerNodes);
                if (supportBuff.IsActive) nodeLabel = nodeLabel.Replace("ON ", "", StringComparison.Ordinal);
                parts.Add((nodeLabel, PowerNodeIntelTextColor(powerNodes[0].NodeColor)));
            }
        }

        const float maximumWidth = 280;
        var measuredWidth = parts.Sum(part => _font.MeasureString(part.Text).X) * GameConstants.FontDrawScale;
        var scale = MathF.Max(TowerStatGridMinimumScale, MathF.Min(.54f, maximumWidth / MathF.Max(1, measuredWidth)));
        var sourceWidth = parts.Skip(1).Sum(part => _font.MeasureString(part.Text).X) * GameConstants.FontDrawScale * scale;
        if (label is not null && parts.Count > 1 && measuredWidth * scale > maximumWidth)
            parts[0] = (Ellipsize(label, scale, MathF.Max(0, maximumWidth - sourceWidth)), labelColor);
        var position = new Vector2(980, 531);
        foreach (var part in parts)
        {
            var availableWidth = 1260 - position.X;
            if (availableWidth <= 0) break;
            var text = Ellipsize(part.Text, scale, availableWidth);
            DrawText(batch, text, position, part.Color, scale);
            position.X += _font.MeasureString(text).X * scale * GameConstants.FontDrawScale;
            if (text != part.Text) break;
        }
    }

    private static int IntelIconRadius(int authoredRadius) => Math.Min(authoredRadius, TowerIntelIconRadiusCap);

    private void DrawEmergencyIntel(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session)
    {
        var definition = session.Content.Tactics.EmergencyDefense;
        var card = new Rectangle(972, 474, 296, session.IsSandbox ? 178 : 198);
        p.FillRect(batch, card, ColorPalette.PanelAlt);
        p.DrawRect(batch, card, definition.Visual.PrimaryColor, 1);
        NightGridArt.Tower(batch, p, TowerIntelIconCenter, definition.Visual.Radius + 2, definition.Id, definition.Charges);
        DrawDisplayValue(batch, definition.DisplayName, new Vector2(1036, 486), ColorPalette.Paper, .86f, 228);
        var availability = session.IsSandbox ? "UNLIMITED" : $"STORED {session.EmergencyInventory}";
        DrawFittedText(batch, $"{availability}   FIELD {session.EmergencyDefenses.Count}/{definition.MaximumActive}",
            new Vector2(1036, 508), ColorPalette.Muted, .60f, 228);
        DrawTowerStatGrid(batch, TacticalInfo.PlateStats(definition, session.Generator?.Level.DefenseDamageBonus ?? 0), 546);
        if (session.IsSandbox)
        {
            DrawText(batch, "Reset Test clears plates.", new Vector2(980, 625), ColorPalette.Green, .52f);
            return;
        }
        var buying = session.Waves.IsActive && session.EmergencyInventory == 0 &&
                     session.EmergencyDefenses.Count < definition.MaximumActive;
        var priceRule = buying
            ? $"Next plate {session.CurrentEmergencyDirectPurchaseCost} · +{definition.DirectPurchaseCostIncrease} each this wave"
            : TacticalInfo.PlatePurchaseExplanation;
        DrawFittedText(batch, priceRule, new Vector2(980, 626),
            buying && session.CanDirectPurchaseEmergencyDefense ? ColorPalette.Gold : ColorPalette.Muted, .58f, 280);
        DrawFittedText(batch, TacticalInfo.PlateForgeExplanation, new Vector2(980, 646), ColorPalette.Muted, .58f, 280);
    }

    private void DrawSurgeZoneIntel(SpriteBatch batch, PrimitiveRenderer p, PowerNodeData zone)
    {
        _targetButton = Rectangle.Empty;
        _upgradeButton = Rectangle.Empty;
        _sellButton = Rectangle.Empty;
        _specializationAButton = Rectangle.Empty;
        _specializationBButton = Rectangle.Empty;
        var showType = !zone.DisplayName.EndsWith(" Node", StringComparison.OrdinalIgnoreCase);
        var bonusTop = showType ? 546 : 530;
        var card = new Rectangle(972, 474, 296, bonusTop + 54 - 474);
        p.FillRect(batch, card, ColorPalette.PanelAlt);
        p.DrawRect(batch, card, zone.NodeColor, 1);
        PowerNodeArt.DrawDevice(batch, p, TowerIntelIconCenter, zone, 1.3f, !_settings.ReducedEffects);
        const int titleX = 1026;
        var (title, titleScale) = FitCenteredText(zone.DisplayName, .82f, card.Right - 4 - titleX);
        var ink = TextInkExtents(_font, title);
        var titleY = TowerIntelIconCenter.Y - (ink.X + ink.Y) * .5f * titleScale * GameConstants.FontDrawScale;
        DrawText(batch, title, new Vector2(titleX, titleY), ColorPalette.Ink, titleScale);
        if (showType)
            DrawText(batch, "SURGE NODE", new Vector2(titleX, 515), PowerNodeIntelTextColor(zone.NodeColor), 0.60f);
        var bonus = zone.AttackSpeedBonus > 0 ? $"RATE +{zone.AttackSpeedBonus:P0}" :
            zone.RangeBonus > 0 ? $"RANGE +{zone.RangeBonus:P0}" :
            zone.DamageBonus > 0 ? $"DAMAGE +{zone.DamageBonus:P0}" :
            $"PIERCE +{zone.ArmorPierceBonus:0}";
        DrawText(batch, bonus, new Vector2(980, bonusTop), ColorPalette.Ink, 0.68f);
        DrawText(batch, $"RADIUS {zone.Radius:0}", new Vector2(980, bonusTop + 24), ColorPalette.Muted, 0.56f);
    }

    private void DrawGeneratorIntel(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session, ChargeForgeInstance? active)
    {
        var definition = session.Content.Tactics.Generator;
        var level = active?.Level ?? definition.Levels[0];
        var cardHeight = _archivedLayoutInspection ? 114 : 142;
        var card = new Rectangle(972, 474, 296, cardHeight);
        p.FillRect(batch, card, ColorPalette.PanelAlt);
        p.DrawRect(batch, card, definition.Visual.PrimaryColor, 1);
        NightGridArt.Tower(batch, p, TowerIntelIconCenter, IntelIconRadius(definition.Visual.Radius), definition.Id,
            (active?.LevelIndex ?? 0) + 1);
        DrawDisplayValue(batch, definition.DisplayName, new Vector2(1036, 486), ColorPalette.Paper, .86f, 228);
        var generatorOwner = active is not null && session.IsCoOp ? $"   PLACED P{active.OwnerPlayerId}" : "";
        DrawFittedText(batch, active is null ? $"{definition.PurchaseCost} CREDITS" : $"LEVEL {active.LevelIndex + 1}{generatorOwner}",
            new Vector2(1036, 508), ColorPalette.Muted, 0.60f, 228);
        if (active is not null && !_readOnlyInspection)
            _upgradeButton = new Rectangle(1074, card.Bottom + 8, 92, 30);
        var preview = active is { CanUpgrade: true } && active == session.SelectedGenerator &&
                      _upgradeButton.Contains(_hudPointer.ToPoint())
            ? definition.Levels[active.LevelIndex + 1] : null;
        DrawTowerStatGrid(batch, TacticalInfo.ForgeStats(level, preview), 546);
        if (!_archivedLayoutInspection)
            DrawText(batch, TacticalInfo.ForgeProductionExplanation, new Vector2(980, 589), ColorPalette.Muted, .52f);

        if (_readOnlyInspection || active is null) return;
        _sellButton = new Rectangle(1172, _upgradeButton.Y, 94, 30);
        DrawButton(batch, p, _upgradeButton, active.CanUpgrade ? $"UP {active.UpgradeCost}" : "MAX",
            active.CanUpgrade && session.Economy.CanAfford(active.UpgradeCost), ColorPalette.Violet,
            hotkey: active.CanUpgrade ? "U" : null);
        DrawButton(batch, p, _sellButton, session.SellingEnabled ? $"SELL {active.SellValue}" : "FIXED",
            session.SellingEnabled, ColorPalette.Orange, hotkey: session.SellingEnabled ? "DEL" : null);
    }

    private void DrawMainMenu(SpriteBatch batch, PrimitiveRenderer p, Matrix transform)
    {
        var time = _settings.ReducedEffects ? 0 : _visualTimeSeconds;
        DefenseTerminalArt.Background(batch, p, time);
        _mainMenuBattleScene?.Draw(batch, p, transform, _settings.ReducedEffects);
        foreach (var feedX in new[] { 20, 980 })
        {
            p.FillRect(batch, new Rectangle(feedX + 1, 25, 278, 35), ColorPalette.Panel);
            p.FillRect(batch, new Rectangle(feedX + 1, 668, 278, 29), ColorPalette.Panel);
            p.Line(batch, new Vector2(feedX + 12, 60), new Vector2(feedX + 268, 60), ColorPalette.Divider);
            p.Line(batch, new Vector2(feedX + 12, 668), new Vector2(feedX + 268, 668), ColorPalette.Divider);
        }
        var console = new Rectangle(325, 24, 630, 680);
        DrawMenuPanel(batch, p, console, ColorPalette.Cyan);
        CommandSurfaceArt.Infrastructure(batch, p, console, ColorPalette.Cyan, time);
        DrawWordmark(batch, p, new Vector2(640, 167.5f), time);
        LastMenuHeading = new MenuHeadingLayout("Maximal Bastion", new Rectangle(430, 26, 420, 254),
            new Rectangle(430, 40, 420, 230), "Console frame", "Wires", 0, IsArtwork: true);
        foreach (var item in MainMenuActions())
            DrawButton(batch, p, MainMenuActionBounds(item.Action), item.Label, item.Action != UiAction.LoadGame || _saveAvailable,
                MainMenuActionAccent(item.Action),
                primary: item.Action == UiAction.OpenSoloSetup);

        DrawButton(batch, p, _mainMenuReleaseNotesButton, $"v{BuildInfo.Version}  |  WHAT'S NEW",
            true, ColorPalette.Cobalt);

    }

    private void DrawReleaseNotes(SpriteBatch batch, PrimitiveRenderer p)
    {
        DrawMenuFrame(batch, p);
        DrawHeading(batch, "What's new", PageHeadingBand());

        var release = _releaseNotes.Latest;
        var panel = new Rectangle(300, 205, 680, 220);
        p.FillRect(batch, panel, ColorPalette.PanelAlt);
        p.DrawRect(batch, panel, ColorPalette.CardOutline, 1);
        p.FillRect(batch, new Rectangle(panel.X, panel.Y, panel.Width, 5), ColorPalette.Cobalt);

        var version = release?.Version ?? BuildInfo.Version;
        DrawText(batch, $"VERSION {version}", new Vector2(panel.X + 28, panel.Y + 30),
            ColorPalette.Cobalt, 0.76f);
        p.Line(batch, new Vector2(panel.X + 28, panel.Y + 72),
            new Vector2(panel.Right - 28, panel.Y + 72), ColorPalette.Divider, 1);

        var changes = release?.Changes ?? [];
        if (changes.Count == 1)
        {
            var lineup = new[] { "needle_turret", "prism_beam", "siege_mortar" };
            for (var i = 0; i < lineup.Length; i++)
            {
                var center = new Vector2(panel.Right - 202 + 73 * i, panel.Y + 144);
                NightGridArt.Tower(batch, p, center, 29, lineup[i], level: 3,
                    angle: -MathHelper.PiOver2 + (i - 1) * .32f);
            }
        }
        for (var index = 0; index < changes.Count; index++)
        {
            var y = panel.Y + (changes.Count == 1 ? 132 : 96 + index * 38);
            p.FillRect(batch, new Rectangle(panel.X + 30, y + 8, 7, 7), ColorPalette.Gold);
            DrawFittedText(batch, changes[index], new Vector2(panel.X + 52, y),
                ColorPalette.Paper, .78f, changes.Count == 1 ? 354 : panel.Width - 82);
        }

        DrawButton(batch, p, _releaseNotesBackButton, "BACK", true, ColorPalette.Violet);
    }

    private void DrawGameSetup(SpriteBatch batch, PrimitiveRenderer p)
    {
        DrawMenuFrame(batch, p);
        DrawHeading(batch, _setupForCoOp ? "Host Game" : "New Game",
            PageHeadingBand(SetupCardRectangle(0, 0, _maps.Count).Top - 1), lowerBoundary: "Map cards");
        var time = _settings.ReducedEffects ? 0 : _visualTimeSeconds;
        for (var index = 0; index < _maps.Count; index++)
        {
            var map = _maps[index];
            var card = SetupCardRectangle(0, index, _maps.Count);
            var selected = index == _selectedMapIndex;
            var hovered = card.Contains(_hudPointer.ToPoint());
            var accent = ColorPalette.Environment(map.PathStyle).Accent;
            DefenseTerminalArt.District(batch, p, card, map.PathStyle, map.Path, time, hovered || selected);
            DrawFittedCenteredText(batch, map.Name.ToUpperInvariant(),
                new Vector2(card.Center.X, card.Bottom - 22), ColorPalette.Paper, .65f, card.Width - 36);
            if (selected)
            {
                p.DrawRect(batch, card, accent, 2);
                var badge = new Rectangle(card.X + 12, card.Y + 12, 22, 22);
                p.FillRect(batch, badge, ColorPalette.Panel);
                p.MapSelectionCheck(batch, badge, accent);
            }
        }
        DrawSetupSectionHeader(batch, "DIFFICULTY", 1, _difficulties.Count);
        for (var index = 0; index < _difficulties.Count; index++)
            DrawSetupChoice(batch, p, SetupCardRectangle(1, index, _difficulties.Count), _difficulties[index].DisplayName,
                ColorPalette.Cyan, index == _selectedDifficultyIndex, useMapBorder: true);

        var setupChallenges = SetupChallenges();
        DrawSetupSectionHeader(batch, "MODE", 2, setupChallenges.Count);
        for (var index = 0; index < setupChallenges.Count; index++)
        {
            var challengeIndex = _challenges.IndexOf(setupChallenges[index]);
            DrawSetupChoice(batch, p, SetupCardRectangle(2, index, setupChallenges.Count), setupChallenges[index].MenuLabel,
                ColorPalette.Cyan, challengeIndex == _selectedChallengeIndex, useMapBorder: true);
        }

        DrawButton(batch, p, _setupConfirmButton, _setupForCoOp ? "HOST" : "START", true, ColorPalette.Gold, primary: true);
        DrawButton(batch, p, _setupBackButton, "BACK", true, ColorPalette.CardOutline);
        DrawSetupSummary(batch);
    }

    private string _loadingTransitionTitle = "LOADING DEFENSE SYSTEMS";
    private string _loadingTransitionStatus = "PREPARING SELECTED ARENA";
    public string LoadingTransitionTitle => _loadingTransitionTitle;

    public void BeginLoadingTransition(string title, string status)
    {
        _loadingTransitionTitle = title;
        _loadingTransitionStatus = status;
    }

    public void SetLoadingTransitionStatus(string status) => _loadingTransitionStatus = status;

    private void DrawLoadingTransition(SpriteBatch batch, PrimitiveRenderer p)
    {
        p.FillRect(batch, new Rectangle(0, 0, GameConstants.LogicalWidth, GameConstants.LogicalHeight),
            ColorPalette.Navy);
        var panel = new Rectangle(300, 252, 680, 218);
        DrawMenuPanel(batch, p, panel, ColorPalette.Cyan);
        DrawHeading(batch, "Loading", new Rectangle(panel.X + 24, panel.Top + 2, panel.Width - 48,
            390 - panel.Top - 2), lowerBoundary: "Activity indicators");

        const int indicatorSize = 14;
        const int indicatorGap = 13;
        var indicatorStartX = 640 - (indicatorSize * 3 + indicatorGap * 2) / 2;
        for (var index = 0; index < 3; index++)
        {
            var wave = (MathF.Sin(_visualTimeSeconds * 5.4f - index * 1.35f) + 1f) * 0.5f;
            var alpha = (byte)MathHelper.Lerp(70, 255, wave);
            p.FillRect(batch,
                new Rectangle(indicatorStartX + index * (indicatorSize + indicatorGap), 390, indicatorSize, indicatorSize),
                ColorPalette.WithAlpha(ColorPalette.Green, alpha));
        }
    }

    private static Rectangle SetupChoiceRowBounds(int row, int count) =>
        Rectangle.Union(SetupCardRectangle(row, 0, count), SetupCardRectangle(row, Math.Max(0, count - 1), count));

    private void DrawSetupSectionHeader(SpriteBatch batch, string label, int row, int count)
    {
        var bounds = SetupChoiceRowBounds(row, count);
        var measured = _displayFont.MeasureString(label);
        var ink = TextInkExtents(_displayFont, label);
        var scale = 12f / MathF.Max(1, ink.Y - ink.X);
        var origin = new Vector2(measured.X * .5f, (ink.X + ink.Y) * .5f);
        var previousBottom = SetupCardRectangle(row - 1, 0, 1).Bottom;
        batch.DrawString(_displayFont, label, new Vector2(bounds.Center.X, (previousBottom + bounds.Top) * .5f),
            ColorPalette.Paper, 0, origin, scale, SpriteEffects.None, 0);
    }

    private void DrawSetupChoice(SpriteBatch batch, PrimitiveRenderer p, Rectangle rect, string label, Color accent,
        bool selected, string? mapStyle = null, bool useMapBorder = false)
    {
        DrawSetupCardFrame(batch, p, rect, accent, selected, useMapBorder);
        if (selected && useMapBorder)
            p.MapSelectionCheck(batch, new Rectangle(rect.X + 12, rect.Center.Y - 10, 20, 20), accent);
        if (mapStyle is not null)
            MapEnvironmentRenderer.Emblem(batch, p, new Vector2(rect.X + 24, rect.Center.Y), mapStyle, 10);
        DrawFittedCenteredText(batch, label.ToUpperInvariant(), new Vector2(rect.Center.X + (mapStyle is null ? 0 : 14), rect.Center.Y),
            selected ? ColorPalette.ReadableAccent(accent, ColorPalette.Panel) : ColorPalette.Navy, 0.60f, rect.Width - (mapStyle is null ? 12 : 68));
    }

    private void DrawSetupCardFrame(SpriteBatch batch, PrimitiveRenderer p, Rectangle rect, Color accent, bool selected, bool useMapBorder)
    {
        var hovered = rect.Contains(_hudPointer.ToPoint());
        p.FillRect(batch, rect, selected ? ColorPalette.Surface(accent, .22f) : ColorPalette.Panel);
        p.DrawRect(batch, rect, selected || hovered ? accent : ColorPalette.CardOutline, useMapBorder && selected ? 2 : 1);
        if (selected && !useMapBorder) p.FillRect(batch, new Rectangle(rect.X + 6, rect.Bottom - 3, rect.Width - 12, 2), accent);
        if (hovered || (useMapBorder && selected)) p.Brackets(batch, rect, accent, useMapBorder ? 10 : 6);
    }

    private void DrawVolumeSlider(SpriteBatch batch, PrimitiveRenderer p, Rectangle bounds, string label, float volume,
        Color accent)
    {
        p.FillRect(batch, bounds, ColorPalette.PanelAlt);
        var active = VolumeSliderHitArea(bounds).Contains(_hudPointer.ToPoint())
            || _activeVolumeSlider is 3 or 4 && SettingsOptionRectangle(_activeVolumeSlider) == bounds;
        p.DrawRect(batch, bounds, active ? accent : ColorPalette.CardOutline, active ? 2 : 1);

        DrawFittedText(batch, label, new Vector2(bounds.X + 20, bounds.Center.Y - 12), ColorPalette.Paper, .78f, 174);
        DrawTextRight(batch, $"{MathF.Round(volume * 100):0}%", new Vector2(bounds.Right - 20, bounds.Center.Y - 11),
            ColorPalette.Paper, .70f);

        var track = VolumeSliderTrack(bounds);
        p.FillRect(batch, track, ColorPalette.CardOutline);
        var clamped = MathHelper.Clamp(volume, 0, 1);
        var filledWidth = (int)MathF.Round(track.Width * clamped);
        if (filledWidth > 0) p.FillRect(batch, new Rectangle(track.X, track.Y, filledWidth, track.Height), accent);
        var knobX = (int)MathF.Round(track.X + track.Width * clamped);
        var knob = new Rectangle(knobX - 5, track.Center.Y - 12, 10, 24);
        p.FillRect(batch, knob, active ? ColorPalette.Paper : accent);
        p.DrawRect(batch, knob, ColorPalette.Ink, 1);
    }

    private void DrawSaveSlots(SpriteBatch batch, PrimitiveRenderer p)
    {
        DrawMenuFrame(batch, p, ColorPalette.Cobalt);
        DrawHeading(batch, _saveSlotWriteMode ? "Save" : "Load", PageHeadingBand());
        DrawButton(batch, p, _saveSlotHistoryButton, "HISTORY", true, ColorPalette.Cyan);

        var pageCount = Math.Max(1, (_saveSlots.Count + _saveSlotRows.Length - 1) / _saveSlotRows.Length);
        var pageSlots = _saveSlots.Skip(_saveSlotPage * _saveSlotRows.Length).Take(_saveSlotRows.Length).ToArray();
        if (pageSlots.Length == 0 && !_saveSlotWriteMode)
        {
            DrawText(batch, "No saved runs", new Vector2(640, 280), ColorPalette.Muted, .8f, true);
            DrawMenuStatus(batch, _persistenceStatus, _saveStatusIsError ? ColorPalette.Coral : ColorPalette.Muted);
            DrawButton(batch, p, _saveSlotBackButton, "BACK", true, ColorPalette.CardOutline);
            return;
        }
        for (var index = 0; index < pageSlots.Length; index++)
        {
            var rect = _saveSlotRows[index];
            var slot = pageSlots[index];
            var selected = slot.Slot == _selectedSaveSlot;
            p.FillRect(batch, rect, selected ? ColorPalette.Panel : ColorPalette.PanelAlt);
            p.DrawRect(batch, rect, selected ? ColorPalette.Cobalt : ColorPalette.CardOutline, selected ? 3 : 1);
            p.FillRect(batch, new Rectangle(rect.X, rect.Y, 8, rect.Height),
                !slot.IsOccupied ? ColorPalette.Disabled : slot.IsCoOp ? ColorPalette.Violet : ColorPalette.Cyan);
            DrawText(batch, SaveSlotLabel(slot.Slot), new Vector2(rect.X + 22, rect.Center.Y - 10), ColorPalette.Paper, .68f);

            if (!slot.IsOccupied)
            {
                DrawText(batch, "EMPTY", new Vector2(rect.X + 150, rect.Center.Y - 10), ColorPalette.Muted, .62f);
                continue;
            }
            if (slot.Error is not null)
            {
                DrawText(batch, "UNREADABLE SAVE", new Vector2(rect.X + 150, rect.Y + 13), ColorPalette.Coral, 0.58f);
                DrawFittedText(batch, slot.Error, new Vector2(rect.X + 150, rect.Y + 36), ColorPalette.Muted, .56f, rect.Width - 170);
                continue;
            }

            var district = _maps.FirstOrDefault(map => map.Id.Equals(slot.MapId, StringComparison.OrdinalIgnoreCase));
            var mapName = district.Name;
            if (district.PathStyle is { } style)
                MapEnvironmentRenderer.Emblem(batch, p, new Vector2(rect.Right - 36, rect.Center.Y), style, 15);
            if (string.IsNullOrWhiteSpace(mapName)) mapName = slot.MapId.Replace('_', ' ');
            var progress = slot.IsEndless && slot.CurrentWave > GameConstants.CampaignWaveCount
                ? $"ENDLESS {slot.CurrentWave}"
                : $"WAVE {slot.CurrentWave}/{GameConstants.CampaignWaveCount}";
            var difficultyName = _difficulties.FirstOrDefault(x => x.Id.Equals(slot.DifficultyId, StringComparison.OrdinalIgnoreCase))?.DisplayName
                ?? (string.IsNullOrWhiteSpace(slot.DifficultyId) ? "Hard" : slot.DifficultyId);
            var challengeName = _challenges.FirstOrDefault(x => x.Id.Equals(slot.ChallengeId, StringComparison.OrdinalIgnoreCase))?.DisplayName
                ?? (string.IsNullOrWhiteSpace(slot.ChallengeId) ? "Standard" : slot.ChallengeId.Replace('_', ' '));
            DrawFittedText(batch, $"{mapName}  ·  {difficultyName}  ·  {challengeName}",
                new Vector2(rect.X + 150, rect.Y + 9), ColorPalette.Paper, .72f, rect.Width - 224);
            var localTime = slot.SavedAtUtc.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(slot.SavedAtUtc, DateTimeKind.Utc).ToLocalTime()
                : slot.SavedAtUtc.ToLocalTime();
            DrawFittedText(batch, $"{progress} · {localTime:g}{(slot.IsCoOp ? " · CO-OP" : "")}",
                new Vector2(rect.X + 150, rect.Y + 36), ColorPalette.Muted, .56f, rect.Width - 224);
        }

        var selectedSlot = _saveSlots.FirstOrDefault(slot => slot.Slot == _selectedSaveSlot);
        var canConfirm = _saveSlotWriteMode || selectedSlot is { IsOccupied: true, Error: null };
        var selectedLabel = SaveSlotLabel(_selectedSaveSlot);
        var confirmLabel = _saveSlotWriteMode
            ? selectedSlot is { IsOccupied: true } ? $"OVERWRITE SLOT {_selectedSaveSlot}" : $"SAVE TO SLOT {_selectedSaveSlot}"
            : "LOAD";
        var confirmButton = _saveSlotWriteMode ? _saveSlotWriteConfirmButton : _saveSlotConfirmButton;
        var deleteButton = _saveSlotWriteMode ? _saveSlotWriteDeleteButton : _saveSlotDeleteButton;
        DrawButton(batch, p, confirmButton, confirmLabel, canConfirm,
            _saveSlotWriteMode && selectedSlot is { IsOccupied: true } ? ColorPalette.Orange : ColorPalette.Cyan, primary: true);
        var canDelete = selectedSlot is { IsOccupied: true };
        if (!_saveSlotWriteMode)
        {
            if (PlatformCapabilities.OnlineCoOp)
                DrawButton(batch, p, _saveSlotHostButton, "HOST CO-OP",
                    selectedSlot is { IsOccupied: true, Error: null }, ColorPalette.Violet);
            DrawButton(batch, p, _saveSlotDuplicateButton, "DUPLICATE",
                selectedSlot is { IsOccupied: true, Error: null }, ColorPalette.Cobalt);
        }
        DrawButton(batch, p, deleteButton,
            _saveSlotDeleteArmed ? $"CONFIRM DELETE {selectedLabel}" : $"DELETE {selectedLabel}",
            canDelete, _saveSlotDeleteArmed ? ColorPalette.Coral : ColorPalette.Orange);
        DrawListNavigation(batch, p, _saveSlotPage, pageCount, _saveSlotDeleteArmed);
        DrawMenuStatus(batch, _persistenceStatus, _saveStatusIsError ? ColorPalette.Coral : ColorPalette.Muted);
    }

    private static string SaveSlotLabel(int slot) =>
        slot == SaveSlotRepository.AutosaveSlot ? "AUTOSAVE" : $"SLOT {slot}";

    private void DrawRunHistory(SpriteBatch batch, PrimitiveRenderer p)
    {
        if (_runHistoryCareerOpen)
        {
            DrawCareerProgress(batch, p);
            return;
        }
        if (_runHistoryDetailOpen)
        {
            DrawRunHistoryDetail(batch, p);
            return;
        }
        DrawMenuFrame(batch, p, ColorPalette.Gold);
        DrawHeading(batch, "History", PageHeadingBand());
        DrawButton(batch, p, _runHistoryCareerButton, "ACHIEVEMENTS", true, ColorPalette.Cyan);

        var pageCount = Math.Max(1, (_runHistory.Count + _saveSlotRows.Length - 1) / _saveSlotRows.Length);
        var pageEntries = _runHistory.Skip(_runHistoryPage * _saveSlotRows.Length).Take(_saveSlotRows.Length).ToArray();
        if (pageEntries.Length == 0)
        {
            var notice = new Rectangle(330, 220, 620, 80);
            p.FillRect(batch, notice, ColorPalette.PanelAlt);
            p.DrawRect(batch, notice, ColorPalette.CardOutline, 1);
            DrawText(batch, "NO COMPLETED RUNS YET", notice.Center.ToVector2(), ColorPalette.Navy, 0.82f, true);
        }
        for (var index = 0; index < pageEntries.Length; index++)
        {
            var rect = _saveSlotRows[index];
            var entry = pageEntries[index];
            var selected = entry.RunId == SelectedRunHistoryId;
            var accent = entry.Victory ? ColorPalette.Green : ColorPalette.Coral;
            p.FillRect(batch, rect, selected ? ColorPalette.Panel : ColorPalette.PanelAlt);
            p.DrawRect(batch, rect, selected ? ColorPalette.Cobalt : ColorPalette.CardOutline, selected ? 3 : 1);
            p.FillRect(batch, new Rectangle(rect.X, rect.Y, 8, rect.Height), accent);
            DrawText(batch, entry.Victory ? "SECURED" : "BREACHED", new Vector2(rect.X + 22, rect.Center.Y - 10), accent, .66f);

            var progress = entry.IsEndless && entry.CurrentWave > GameConstants.CampaignWaveCount
                ? $"ENDLESS {entry.CurrentWave}"
                : $"WAVE {entry.CurrentWave}/{RecordedCampaignTotal(entry)}";
            var district = _maps.FirstOrDefault(map => map.Id.Equals(entry.MapId, StringComparison.OrdinalIgnoreCase));
            if (district.PathStyle is { } style)
                MapEnvironmentRenderer.Emblem(batch, p, new Vector2(rect.Right - 36, rect.Center.Y), style, 15);
            DrawFittedText(batch, $"{entry.MapName}  ·  {entry.DifficultyName}  ·  {entry.ChallengeName}",
                new Vector2(rect.X + 150, rect.Y + 9), ColorPalette.Paper, .72f, rect.Width - 224);
            var localTime = entry.CompletedAtUtc.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(entry.CompletedAtUtc, DateTimeKind.Utc).ToLocalTime()
                : entry.CompletedAtUtc.ToLocalTime();
            DrawFittedText(batch,
                $"{progress} · {localTime:g}{(entry.IsCoOp ? " · CO-OP" : "")}",
                new Vector2(rect.X + 150, rect.Y + 36), ColorPalette.Muted, .56f, rect.Width - 224);
        }

        if (pageEntries.Length > 0)
        {
            DrawButton(batch, p, _runHistoryViewButton, "DETAILS",
                SelectedRunHistoryEntry is not null, ColorPalette.Cobalt);
            DrawButton(batch, p, _runHistoryDeleteButton,
                _runHistoryDeleteArmed ? "CONFIRM DELETE" : "DELETE",
                SelectedRunHistoryEntry is not null, _runHistoryDeleteArmed ? ColorPalette.Coral : ColorPalette.Orange);
        }
        DrawListNavigation(batch, p, _runHistoryPage, pageCount, _runHistoryDeleteArmed);
        DrawMenuStatus(batch, _runHistoryStatus, ColorPalette.Muted);
    }

    private void DrawListNavigation(SpriteBatch batch, PrimitiveRenderer p, int page, int pageCount, bool deleting)
    {
        if (pageCount > 1)
        {
            var pageCenter = (_saveSlotRows[^1].Bottom + _saveSlotConfirmButton.Top) * .5f;
            DrawText(batch, $"PAGE {page + 1}/{pageCount}", new Vector2(640, pageCenter), ColorPalette.Muted, .56f, true);
            DrawButton(batch, p, _saveSlotPreviousButton, "<", page > 0, ColorPalette.Cyan);
            DrawButton(batch, p, _saveSlotNextButton, ">", page + 1 < pageCount, ColorPalette.Cyan);
        }
        DrawButton(batch, p, _saveSlotBackButton, deleting ? "CANCEL  ·  ESC" : "BACK", true, ColorPalette.Violet);
        if (deleting) DrawKeyboardFocus(batch, p, _saveSlotBackButton);
    }

    private static string CareerRunLabel(RunHistoryEntry? entry, Func<RunHistoryEntry, string> value) => entry is null
        ? "-"
        : $"{value(entry)}  |  {entry.MapName.ToUpperInvariant()}  |  {entry.DifficultyName.ToUpperInvariant()}";

    private static int RecordedCampaignTotal(RunHistoryEntry entry)
    {
        if (entry.IsEndless && entry.CurrentWave > entry.TotalWaves)
            return GameConstants.CampaignWaveCount;
        return entry.TotalWaves > 0 ? entry.TotalWaves : GameConstants.CampaignWaveCount;
    }

    private void OpenRunHistoryDetail(RunHistoryEntry run)
    {
        _runHistoryDeleteArmed = false;
        _runHistoryDetailOpen = true;
        _historyTowerIndex = 0;
        _historyTowers = run.Towers.OrderByDescending(tower => tower.ContributionDamage)
            .ThenBy(tower => tower.DisplayName).Take(10).ToArray();
    }

    private static Rectangle HistoryTowerRow(int index) => new(50, 233 + index * 31, 738, 30);

    private void DrawHistoryContributions(SpriteBatch batch, PrimitiveRenderer p, RunHistoryEntry entry)
    {
        var panel = new Rectangle(40, 170, 758, 460);
        p.FillRect(batch, panel, ColorPalette.PanelAlt);
        p.DrawRect(batch, panel, ColorPalette.CardOutline, 1);
        DrawText(batch, "TOWER CONTRIBUTION", new Vector2(54, 182), ColorPalette.Paper, .68f);
        p.FillRect(batch, new Rectangle(54, 205, 730, 2), ColorPalette.Cyan);
        if (_historyTowers.Length == 0)
        {
            var summary = entry.TopTowerName == "NONE" ? "NO TOWER CONTRIBUTION RECORDED"
                : $"SUMMARY ONLY  |  TOP {entry.TopTowerName.ToUpperInvariant()}  |  {entry.TopTowerContribution:0} IMPACT";
            DrawFittedText(batch, summary, new Vector2(56, 250), ColorPalette.Muted, .60f, 720);
            return;
        }

        DrawText(batch, "UNIT", new Vector2(62, 212), ColorPalette.Muted, .54f);
        DrawTextRight(batch, "DAMAGE", new Vector2(354, 212), ColorPalette.Muted, .54f);
        DrawTextRight(batch, "ASSIST", new Vector2(490, 212), ColorPalette.Muted, .54f);
        DrawTextRight(batch, "KILLS", new Vector2(604, 212), ColorPalette.Muted, .54f);
        DrawTextRight(batch, "IMPACT / CREDIT", new Vector2(772, 212), ColorPalette.Muted, .54f);
        for (var index = 0; index < _historyTowers.Length; index++)
        {
            var tower = _historyTowers[index];
            var row = HistoryTowerRow(index);
            var y = row.Y + 7;
            var accent = NightGridArt.TowerAccent(tower.TowerId);
            if (_historyTowerIndex == index)
            {
                p.FillRect(batch, row, ColorPalette.Surface(accent, .15f));
                p.FillRect(batch, new Rectangle(row.X, row.Y, 4, row.Height), accent);
            }
            else if ((index & 1) == 1) p.FillRect(batch, row, ColorPalette.Panel);
            if (row.Contains(_hudPointer.ToPoint())) p.DrawRect(batch, row, ColorPalette.Paper, 1);
            DrawFittedText(batch, CurrentTowerDisplayName(tower.TowerId, tower.DisplayName).ToUpperInvariant(),
                new Vector2(62, y), ColorPalette.Paper, .62f, 162);
            DrawTextRight(batch, tower.Damage.ToString("N0"), new Vector2(354, y), ColorPalette.Cobalt, .62f);
            DrawTextRight(batch, tower.AssistDamageEquivalent.ToString("N0"), new Vector2(490, y), ColorPalette.Violet, .62f);
            DrawTextRight(batch, tower.Kills.ToString("N0"), new Vector2(604, y), ColorPalette.Paper, .62f);
            DrawTextRight(batch, tower.ImpactPerCredit.ToString("N1"), new Vector2(772, y), ColorPalette.AmberText, .62f);
        }

        var selected = _historyTowers[_historyTowerIndex];
        var color = NightGridArt.TowerAccent(selected.TowerId);
        p.FillRect(batch, new Rectangle(50, 553, 738, 66), ColorPalette.Panel);
        p.FillRect(batch, new Rectangle(50, 553, 738, 2), color);
        NightGridArt.Tower(batch, p, new Vector2(78, 587), 16, selected.TowerId, groundEffects: false);
        DrawFittedText(batch, CurrentTowerDisplayName(selected.TowerId, selected.DisplayName),
            new Vector2(106, 578), ColorPalette.Paper, .70f, 130);
        DrawSummaryMetric(batch, "BUILT", selected.Purchases.ToString(), 252, 570, ColorPalette.Paper);
        DrawSummaryMetric(batch, "UPGRADES", selected.Upgrades.ToString(), 339, 570, ColorPalette.Paper);
        DrawSummaryMetric(batch, "SOLD", selected.Sales.ToString(), 460, 570, ColorPalette.Paper);
        DrawSummaryMetric(batch, "PROTOCOLS", selected.ProtocolActivations.ToString(), 550, 570, ColorPalette.GreenText);
        DrawSummaryMetric(batch, "CONTROL", $"{selected.ControlSeconds:0.0}s", 669, 570, ColorPalette.Cyan);
    }

    private void DrawRunHistoryDetail(SpriteBatch batch, PrimitiveRenderer p)
    {
        DrawMenuFrame(batch, p, ColorPalette.Gold);
        var entry = SelectedRunHistoryEntry;
        if (entry is null)
        {
            _runHistoryDetailOpen = false;
            return;
        }

        var localTime = entry.CompletedAtUtc.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(entry.CompletedAtUtc, DateTimeKind.Utc).ToLocalTime()
            : entry.CompletedAtUtc.ToLocalTime();
        var identity = $"{entry.MapName.ToUpperInvariant()}  |  {entry.DifficultyName.ToUpperInvariant()}  |  {entry.ChallengeName.ToUpperInvariant()}  |  {(entry.IsCoOp ? "CO-OP" : "SOLO")}  |  {localTime:g}";
        DrawHeading(batch, "Run details", PageHeadingBand(CenteredTextTop(identity, 76, .60f, 1120)), 1.34f,
            lowerBoundary: "Run identity");
        DrawFittedCenteredText(batch,
            identity,
            new Vector2(640, 76), ColorPalette.Muted, 0.60f, 1120);

        const int cardY = 94;
        DrawResultStatCard(batch, p, new Rectangle(50, cardY, 224, 58), "RESULT", entry.Victory ? "SECURED" : "BREACHED",
            entry.Victory ? ColorPalette.Green : ColorPalette.Coral);
        var entryInEndless = entry.IsEndless && entry.CurrentWave > GameConstants.CampaignWaveCount;
        DrawResultStatCard(batch, p, new Rectangle(289, cardY, 224, 58), entryInEndless ? "ENDLESS" : "WAVE",
            entryInEndless ? entry.CurrentWave.ToString() : $"{entry.CurrentWave}/{RecordedCampaignTotal(entry)}", ColorPalette.Cyan);
        DrawResultStatCard(batch, p, new Rectangle(528, cardY, 224, 58), "LIVES", $"{entry.Lives}/{entry.StartingLives}", ColorPalette.Coral);
        DrawResultStatCard(batch, p, new Rectangle(767, cardY, 224, 58), "KILLS", entry.Kills.ToString(), ColorPalette.Green);
        DrawResultStatCard(batch, p, new Rectangle(1006, cardY, 224, 58), "LEAKS", entry.Leaks.ToString(), ColorPalette.Orange);

        var earnedMedals = CareerProgression.MedalsFor(entry);
        if (earnedMedals.Count > 0)
            DrawFittedCenteredText(batch, $"MEDALS  {string.Join(" · ", earnedMedals.Select(medal => medal.DisplayName.ToUpperInvariant()))}",
                new Vector2(640, 160), ColorPalette.AmberText, 0.52f, 1160);

        DrawHistoryContributions(batch, p, entry);

        var analysisPanel = new Rectangle(818, 170, 422, 460);
        p.FillRect(batch, analysisPanel, ColorPalette.PanelAlt);
        p.DrawRect(batch, analysisPanel, ColorPalette.CardOutline, 1);
        DrawText(batch, "RUN ANALYSIS", new Vector2(analysisPanel.X + 14, analysisPanel.Y + 12), ColorPalette.Navy, 0.68f);
        p.FillRect(batch, new Rectangle(analysisPanel.X + 14, analysisPanel.Y + 35, analysisPanel.Width - 28, 2), ColorPalette.Gold);
        var elapsed = FormatRunDuration(entry.DefenseSeconds);
        DrawSummaryMetric(batch, "CREDITS LEFT", entry.CreditsRemaining.ToString(), 834, 213, ColorPalette.Cyan);
        DrawSummaryMetric(batch, "EARNED", entry.CreditsEarned.ToString(), 1038, 213, ColorPalette.Gold);
        DrawSummaryMetric(batch, "SPENT", entry.CreditsSpent.ToString(), 834, 253, ColorPalette.Ink);
        DrawSummaryMetric(batch, "SALE RETURN", entry.SaleCreditsRecovered.ToString(), 1038, 253, ColorPalette.Orange);
        DrawSummaryMetric(batch, "EARLY BONUS", entry.EarlyCallCredits.ToString(), 834, 293, ColorPalette.GreenText);
        DrawSummaryMetric(batch, "DEFENSE TIME", elapsed, 1038, 293, ColorPalette.Cobalt);

        var defensesY = 333;
        if (entry.FinalLayout is { } layout)
        {
            var towerCount = layout.Towers.Count;
            DrawText(batch, "FINAL DEFENSE", new Vector2(834, 333), ColorPalette.Muted, .54f);
            DrawFittedText(batch, $"{towerCount} {(towerCount == 1 ? "TOWER" : "TOWERS")}  |  {layout.Towers.Count(tower => tower.IsApex)} APEX",
                new Vector2(964, 333), ColorPalette.Cobalt, .54f, 260);
            defensesY = 358;
        }

        DrawText(batch, "DEFENSES", new Vector2(834, defensesY), ColorPalette.Navy, 0.58f);
        p.FillRect(batch, new Rectangle(834, defensesY + 22, 390, 2), ColorPalette.Violet);
        var devicesEnabled = _challenges.FirstOrDefault(challenge =>
            challenge.Id.Equals(entry.ChallengeId, StringComparison.OrdinalIgnoreCase))?.TacticalSystemsEnabled ?? true;
        DrawDefenseMetrics(batch, new Point(834, defensesY + 35), new Point(204, 54), devicesEnabled,
            ("PROTOCOLS", entry.ProtocolActivations.ToString(), ColorPalette.Violet, true),
            ("DIRECT PLATES", entry.PlateDirectPurchases.ToString(), ColorPalette.Coral, entry.PlateDirectPurchases != 0),
            ("PLATES · TRIGGERS", $"{entry.PlateDeployments} · {entry.PlateTriggers}", ColorPalette.Coral, entry.PlateDeployments != 0 || entry.PlateTriggers != 0),
            ("PLATE HITS · KILLS", $"{entry.PlateHits} · {entry.PlateKills}", ColorPalette.Coral, entry.PlateHits != 0 || entry.PlateKills != 0),
            ("PLATE DAMAGE", entry.PlateDamage.ToString("0"), ColorPalette.Coral, entry.PlateDamage != 0),
            ("FORGED CHARGES", entry.ForgedCharges.ToString(), ColorPalette.GreenText, entry.ForgedCharges != 0),
            ("FORGES BUILT", entry.ForgePurchases.ToString(), ColorPalette.GreenText, entry.ForgePurchases != 0),
            ("FORGE UPGRADES", entry.ForgeUpgrades.ToString(), ColorPalette.GreenText, entry.ForgeUpgrades != 0));

        DrawButton(batch, p, _runHistoryLayoutButton,
            entry.FinalLayout is null ? "LAYOUT UNAVAILABLE" : "VIEW FINAL LAYOUT",
            entry.FinalLayout is not null, ColorPalette.Cyan);
        DrawButton(batch, p, _runHistoryDetailBackButton, "BACK TO HISTORY", true, ColorPalette.Violet);
    }

    private static string FormatRunDuration(float seconds)
    {
        var duration = TimeSpan.FromSeconds(MathF.Max(0, seconds));
        return duration.TotalHours >= 1
            ? $"{(int)duration.TotalHours}:{duration.Minutes:00}:{duration.Seconds:00}"
            : $"{duration.Minutes:00}:{duration.Seconds:00}";
    }

    private void DrawCoOpMenu(SpriteBatch batch, PrimitiveRenderer p)
    {
        DrawMenuFrame(batch, p);
        DrawHeading(batch, "Co-op", PageHeadingBand());

        DrawButton(batch, p, _hostCoOpButton, "HOST", true, ColorPalette.Cyan, primary: true);

        DrawText(batch, "HOST ADDRESS", new Vector2(500, 302), _editingJoinCode ? ColorPalette.Muted : ColorPalette.Cobalt, .61f);
        DrawTextRight(batch, "Default port 28741", new Vector2(780, 302), ColorPalette.Muted, .61f);
        p.FillRect(batch, _joinHostField, ColorPalette.PanelAlt);
        p.DrawRect(batch, _joinHostField, !_editingJoinCode ? ColorPalette.Cobalt : ColorPalette.CardOutline, 2);
        var address = VisibleHostAddress();
        var placeholder = string.IsNullOrEmpty(address);
        var x = _joinHostField.X + 16;
        DrawText(batch, placeholder ? "203.0.113.10  or  friend.example" : address,
            new Vector2(x, _joinHostField.Center.Y - 11), placeholder ? ColorPalette.Muted : ColorPalette.Paper, HostTextScale);
        if (!_editingJoinCode)
        {
            var end = x + (int)MathF.Ceiling(_font.MeasureString(address).X * HostTextScale * GameConstants.FontDrawScale);
            p.FillRect(batch, new Rectangle(end + (placeholder ? -5 : 2), _joinHostField.Center.Y - 9, 2, 18), ColorPalette.Paper);
        }

        DrawText(batch, "JOIN CODE", new Vector2(500, 371), _editingJoinCode ? ColorPalette.Cobalt : ColorPalette.Muted, .61f);
        p.FillRect(batch, _joinCodeField, ColorPalette.PanelAlt);
        p.DrawRect(batch, _joinCodeField, _editingJoinCode ? ColorPalette.Cobalt : _joinCodeInput.Length == 6 ? ColorPalette.Green : ColorPalette.CardOutline, 2);
        for (var i = 0; i < 6; i++)
        {
            var point = new Vector2(580 + i * 24, _joinCodeField.Center.Y);
            if (i < _joinCodeInput.Length)
                DrawText(batch, _joinCodeInput[i].ToString(), point, ColorPalette.Paper, .94f, true);
            else
                p.Line(batch, point + new Vector2(-7, 9), point + new Vector2(7, 9), ColorPalette.Muted, 2);
        }
        if (_editingJoinCode)
            p.FillRect(batch, new Rectangle(568 + _joinCodeInput.Length * 24, _joinCodeField.Center.Y - 10, 2, 20), ColorPalette.Paper);

        DrawButton(batch, p, _joinCoOpButton, "JOIN", CanJoinOnline, ColorPalette.Cyan, primary: CanJoinOnline);
        DrawButton(batch, p, _backButton, "BACK", true, ColorPalette.Violet);
        if (_coOpMenuSelection != 1 || CanJoinOnline)
            DrawKeyboardFocus(batch, p, CoOpMenuActionRectangle(_coOpMenuSelection));
        DrawText(batch, "Two players. Shared defenses.", new Vector2(640, 590), ColorPalette.Muted, 0.56f, true);
        DrawFittedCenteredText(batch, "Internet hosting requires TCP port 28741 forwarding.",
            new Vector2(640, 672), ColorPalette.Gold, .58f, 900);
    }

    private void DrawCoOpLobby(SpriteBatch batch, PrimitiveRenderer p)
    {
        DrawMenuFrame(batch, p);
        DrawMenuPanel(batch, p, new Rectangle(390, 150, 500, 330), ColorPalette.Cyan);
        var hasCode = !string.IsNullOrEmpty(CoOpLobbyCode);
        var detail = ConnectionLines(440);
        var top = (hasCode ? 417 : 370) - (detail.Length - 1) * 11;
        var headingBottom = hasCode ? CenteredTextTop("JOIN CODE", 260, .62f)
            : CenteredTextTop(detail[0], top, ConnectionScale);
        DrawHeading(batch, CoOpLobbyTitle, new Rectangle(414, 152, 452, headingBottom - 152), 1.25f,
            lowerBoundary: string.IsNullOrEmpty(CoOpLobbyCode) ? "Connection detail" : "Join code label");
        if (!string.IsNullOrEmpty(CoOpLobbyCode))
        {
            DrawText(batch, "JOIN CODE", new Vector2(640, 260), ColorPalette.Muted, 0.62f, true);
            p.FillRect(batch, _coOpLobbyCodeButton, ColorPalette.PanelAlt);
            p.DrawRect(batch, _coOpLobbyCodeButton, ColorPalette.Cobalt, 2);
            DrawText(batch, CoOpLobbyCode, new Vector2(640, 302), ColorPalette.Cobalt, 1.55f, true);
            DrawText(batch, _coOpLobbyCopyStatus, new Vector2(640, 348),
                _coOpLobbyCopyStatus == "COPIED" ? ColorPalette.GreenText : ColorPalette.Muted, .56f, true);
        }
        DrawConnectionDetail(batch, detail, top);
        DrawButton(batch, p, _backButton, "CANCEL", true, ColorPalette.Coral);
    }

    private void DrawCoOpReconnectOverlay(SpriteBatch batch, PrimitiveRenderer p)
    {
        p.FillRect(batch, new Rectangle(0, 0, GameConstants.LogicalWidth, GameConstants.LogicalHeight), ColorPalette.WithAlpha(ColorPalette.Navy, 205));
        var panel = new Rectangle(370, 204, 540, 292);
        DrawMenuPanel(batch, p, panel, _coOpPeerConnected ? ColorPalette.Cyan : ColorPalette.Coral);
        var detail = ConnectionLines(panel.Width - 48);
        var top = 313 - (detail.Length - 1) * 11;
        var detailTop = CenteredTextTop(detail[0], top, ConnectionScale);
        DrawHeading(batch, CoOpLobbyTitle, new Rectangle(panel.X + 24, panel.Top + 2, panel.Width - 48,
            detailTop - panel.Top - 2), 1.15f,
            lowerBoundary: "Connection detail");
        DrawConnectionDetail(batch, detail, top);
        if (!string.IsNullOrEmpty(CoOpLobbyCode))
        {
            DrawText(batch, "REJOIN CODE", new Vector2(640, 360), ColorPalette.Muted, 0.50f, true);
            p.FillRect(batch, _coOpReconnectCodeButton, ColorPalette.PanelAlt);
            p.DrawRect(batch, _coOpReconnectCodeButton, ColorPalette.Cobalt, 2);
            DrawText(batch, CoOpLobbyCode, new Vector2(640, 393), ColorPalette.Cobalt, 1.2f, true);
            DrawText(batch, _coOpLobbyCopyStatus, new Vector2(640, 432),
                _coOpLobbyCopyStatus == "COPIED" ? ColorPalette.GreenText : ColorPalette.Muted, .56f, true);
        }
        DrawText(batch, "Match paused. Press Esc to leave.", new Vector2(640, 466), ColorPalette.Coral, .62f, true);
    }

    private void DrawMenuPanel(SpriteBatch batch, PrimitiveRenderer p, Rectangle panel, Color accent)
    {
        p.FillRect(batch, new Rectangle(panel.X + 4, panel.Y + 5, panel.Width, panel.Height), ColorPalette.Canvas);
        CommandSurfaceArt.Surface(batch, p, panel, accent, _settings.ReducedEffects ? 0 : _visualTimeSeconds);
        p.DrawRect(batch, panel, ColorPalette.CardOutline);
        p.Brackets(batch, panel, accent * .6f, 16);
        p.Line(batch, new Vector2(panel.X + 18, panel.Y + 1), new Vector2(panel.Right - 18, panel.Y + 1), ColorPalette.Circuit);
    }

    private void DrawMenuFrame(SpriteBatch batch, PrimitiveRenderer p, Color? mood = null)
    {
        DefenseTerminalArt.Background(batch, p, _settings.ReducedEffects ? 0 : _visualTimeSeconds, false);
        var frame = MenuFrameBounds;
        DrawMenuPanel(batch, p, frame, mood ?? ColorPalette.Cyan);
        CommandSurfaceArt.Infrastructure(batch, p, frame, mood ?? ColorPalette.Cyan, _settings.ReducedEffects ? 0 : _visualTimeSeconds);
    }

    private void DrawResultOverlay(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session, bool victory)
    {
        var accent = victory ? ColorPalette.Green : ColorPalette.Coral;
        p.FillRect(batch, new Rectangle(0, 0, GameConstants.LogicalWidth, GameConstants.LogicalHeight), ColorPalette.WithAlpha(ColorPalette.Navy, 226));
        DrawMenuPanel(batch, p, new Rectangle(260, 64, 760, 584), accent);

        DrawHeading(batch, victory ? "Victory" : "Defeat", new Rectangle(458, 66, 364, 106), 1.55f,
            lowerBoundary: "Run statistics");
        DrawResultStatCard(batch, p, new Rectangle(296, 172, 158, 58), session.IsEndlessMode ? "ENDLESS" : "WAVE",
            session.IsEndlessMode ? session.CurrentWave.ToString() : $"{session.CurrentWave}/{session.TotalWaves}", ColorPalette.Cyan);
        DrawResultStatCard(batch, p, new Rectangle(472, 172, 158, 58), "LIVES", $"{session.Economy.Lives}/{session.Economy.StartingLives}", ColorPalette.Coral);
        DrawResultStatCard(batch, p, new Rectangle(648, 172, 158, 58), "KILLS", session.Economy.TotalKills.ToString(), ColorPalette.Green);
        DrawResultStatCard(batch, p, new Rectangle(824, 172, 158, 58), "LEAKS", session.Economy.EscapedEnemies.ToString(), ColorPalette.Orange);

        if (_resultDetails)
        {
            DrawTowerContribution(batch, p, session.Statistics, new Rectangle(296, 250, 410, 298));
            DrawRunSummary(batch, p, session, new Rectangle(724, 250, 258, 298));
        }
        else
        {
            DrawResultDistrict(batch, p, session, new Rectangle(316, 284, 330, 224), victory);
            DrawOutcomeEmblem(batch, p, new Vector2(820, 348), session.Map.Definition.PathVisual.Style, victory);
            DrawDisplayText(batch, session.Map.Definition.DisplayName, new Vector2(820, 428), ColorPalette.Paper, 1.05f, true);
            DrawText(batch, FormatRunDuration(session.Statistics.SimulatedSeconds), new Vector2(820, 464), ColorPalette.Muted, .8f, true);
        }
        DrawButton(batch, p, ResultDetailsBounds, _resultDetails ? "OVERVIEW" : "STATISTICS", true, ColorPalette.CardOutline);

        if (victory)
        {
            DrawButton(batch, p, _resultContinueButton, "ENDLESS", true, ColorPalette.Cyan, primary: true);
            DrawButton(batch, p, _resultRestartButton,
                _restartArmed ? "CONFIRM RESTART" : session.IsCoOp ? "RESTART CO-OP" : "RESTART", true,
                _restartArmed ? ColorPalette.Coral : ColorPalette.Cobalt);
            DrawButton(batch, p, _resultMenuButton, "MENU", true, ColorPalette.Violet);
        }
        else
        {
            DrawButton(batch, p, _defeatFieldButton, "VIEW FIELD", true, ColorPalette.Cyan);
            DrawButton(batch, p, _defeatRetryButton, RetryActionLabel,
                _retryCheckpointWave.HasValue, ColorPalette.Cyan, primary: true);
            DrawButton(batch, p, _defeatRestartButton,
                _restartArmed ? "CONFIRM RESTART" : session.IsCoOp ? "RESTART CO-OP" : "RESTART", true,
                _restartArmed ? ColorPalette.Coral : ColorPalette.Cobalt);
            DrawButton(batch, p, _defeatMenuButton, "MENU", true, ColorPalette.Violet);
        }
        if (_restartArmed)
            DrawFittedCenteredText(batch, RestartPreservationLabel, new Vector2(640, 562), ColorPalette.Coral, 0.42f, 620);
        DrawKeyboardFocus(batch, p, ResultOptionRectangle(_resultMenuSelection, victory));
    }

    private void DrawDefeatFieldControls(SpriteBatch batch, PrimitiveRenderer p)
    {
        var label = new Rectangle(450, 9, 170, 38);
        p.FillRect(batch, label, ColorPalette.Coral);
        p.DrawRect(batch, label, ColorPalette.Ink, 2);
        DrawText(batch, "DEFEATED FIELD", new Vector2(label.Center.X, label.Center.Y), ColorPalette.Paper, 0.58f, true);
        DrawButton(batch, p, _fieldResultsButton, "VIEW RESULTS", true, ColorPalette.Cobalt);
    }

    private void DrawRunHistoryFieldControls(SpriteBatch batch, PrimitiveRenderer p)
    {
        var label = new Rectangle(432, 9, 188, 38);
        p.FillRect(batch, label, ColorPalette.PanelAlt);
        p.DrawRect(batch, label, ColorPalette.CardOutline, 1);
        DrawText(batch, "FINAL LAYOUT", new Vector2(label.Center.X, label.Center.Y), ColorPalette.Paper, 0.54f, true);
        DrawButton(batch, p, _fieldResultsButton, "BACK TO HISTORY", true, ColorPalette.Violet);
    }

    private void DrawResultStatCard(SpriteBatch batch, PrimitiveRenderer p, Rectangle rect, string label, string value, Color accent)
    {
        p.FillRect(batch, rect, ColorPalette.PanelAlt);
        p.FillRect(batch, new Rectangle(rect.X, rect.Y, 4, rect.Height), accent);
        DrawText(batch, label, new Vector2(rect.X + 16, rect.Y + 9), ColorPalette.Muted, 0.52f);
        DrawText(batch, value, new Vector2(rect.X + 16, rect.Y + 28), ColorPalette.Ink, 0.88f);
    }

    private void DrawTowerContribution(SpriteBatch batch, PrimitiveRenderer p, RunStatistics stats, Rectangle rect)
    {
        p.FillRect(batch, rect, ColorPalette.PanelAlt);
        DrawText(batch, "TOWER CONTRIBUTION", new Vector2(rect.X + 14, rect.Y + 12), ColorPalette.Navy, 0.72f);
        p.FillRect(batch, new Rectangle(rect.X + 14, rect.Y + 36, rect.Width - 28, 2), ColorPalette.Cyan);

        var leaders = stats.TowerLeaders.Take(4).ToArray();
        if (leaders.Length == 0)
        {
            DrawText(batch, "No tower damage recorded.", new Vector2(rect.X + 14, rect.Y + 62), ColorPalette.Muted, 0.65f);
            return;
        }

        var maximum = MathF.Max(1, leaders[0].ContributionDamage);
        for (var index = 0; index < leaders.Length; index++)
        {
            var tower = leaders[index];
            var y = rect.Y + 54 + index * 53 + (index > 0 ? 16 : 0);
            var color = NightGridArt.TowerAccent(tower.TowerId);
            DrawFittedText(batch, CurrentTowerDisplayName(tower.TowerId, tower.DisplayName).ToUpperInvariant(),
                new Vector2(rect.X + 14, y), ColorPalette.Paper, 0.58f, (rect.Width - 28) * .4f);
            var contribution = tower.AssistDamageEquivalent > 0
                ? $"{tower.Damage:N0} DAMAGE +{tower.AssistDamageEquivalent:N0} ASSIST"
                : $"{tower.Damage:N0} DAMAGE   {tower.Kills:N0} KILLS";
            DrawTextRight(batch, Ellipsize(contribution, .54f, (rect.Width - 28) * .60f),
                new Vector2(rect.Right - 14, y + 1), ColorPalette.Muted, .54f);
            var bar = new Rectangle(rect.X + 14, y + 23, rect.Width - 28, 7);
            p.FillRect(batch, bar, ColorPalette.Disabled);
            p.FillRect(batch, new Rectangle(bar.X, bar.Y, Math.Max(2, (int)(bar.Width * tower.ContributionDamage / maximum)), bar.Height), color);
            if (index == 0)
                DrawText(batch, $"{tower.DamagePerCredit:N1} IMPACT / CREDIT", new Vector2(bar.X, bar.Bottom + 4),
                    ColorPalette.BalancedAccentText(color, ColorPalette.PanelAlt), .54f);
        }
    }

    private string CurrentTowerDisplayName(string towerId, string recordedName) =>
        _towerDisplayNames.TryGetValue(towerId, out var displayName) ? displayName : recordedName;

    private void DrawRunSummary(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session, Rectangle rect)
    {
        p.FillRect(batch, rect, ColorPalette.PanelAlt);
        DrawText(batch, "RUN ANALYSIS", new Vector2(rect.X + 14, rect.Y + 12), ColorPalette.Navy, 0.72f);
        p.FillRect(batch, new Rectangle(rect.X + 14, rect.Y + 36, rect.Width - 28, 2), ColorPalette.Gold);

        var economy = session.Economy;
        var stats = session.Statistics;
        var elapsed = FormatRunDuration(stats.SimulatedSeconds);
        var left = rect.X + 14;
        var right = rect.X + 134;
        DrawSummaryMetric(batch, "CREDITS EARNED", economy.TotalCreditsEarned.ToString(), left, rect.Y + 53, ColorPalette.Gold);
        DrawSummaryMetric(batch, "CREDITS SPENT", economy.TotalCreditsSpent.ToString(), right, rect.Y + 53, ColorPalette.Ink);
        DrawSummaryMetric(batch, "EARLY BONUS", economy.EarlyStartCreditsEarned.ToString(), left, rect.Y + 101, ColorPalette.GreenText);
        DrawSummaryMetric(batch, "SALE RETURN", economy.SaleCreditsRecovered.ToString(), right, rect.Y + 101, ColorPalette.Orange);
        DrawDefenseMetrics(batch, new Point(left, rect.Y + 149), new Point(right - left, 48), session.TacticalSystemsEnabled,
            ("PROTOCOLS", stats.ProtocolActivations.ToString(), ColorPalette.Violet, true),
            ("PLATES", stats.EmergencyDeployments.ToString(), ColorPalette.Coral, stats.EmergencyDeployments != 0),
            ("PLATE DAMAGE", stats.EmergencyDamage.ToString("0"), ColorPalette.Coral, stats.EmergencyDamage != 0),
            ("FORGED", stats.GeneratedCharges.ToString(), ColorPalette.GreenText, stats.GeneratedCharges != 0));
        p.FillRect(batch, new Rectangle(rect.X + 14, rect.Bottom - 49, rect.Width - 28, 1), ColorPalette.Divider);
        DrawText(batch, $"DEFENSE TIME  {elapsed}", new Vector2(rect.X + 14, rect.Bottom - 31), ColorPalette.Cobalt, .64f);
    }

    private void DrawDefenseMetrics(SpriteBatch batch, Point origin, Point spacing, bool devicesEnabled,
        params ReadOnlySpan<(string Label, string Value, Color Color, bool ShowWithoutDevices)> metrics)
    {
        var index = 0;
        foreach (var metric in metrics)
        {
            if (!devicesEnabled && !metric.ShowWithoutDevices) continue;
            DrawSummaryMetric(batch, metric.Label, metric.Value, origin.X + index % 2 * spacing.X,
                origin.Y + index / 2 * spacing.Y, metric.Color);
            index++;
        }
    }

    private void DrawSummaryMetric(SpriteBatch batch, string label, string value, int x, int y, Color valueColor)
    {
        DrawText(batch, label, new Vector2(x, y), ColorPalette.Muted, .54f);
        DrawText(batch, value, new Vector2(x, y + 16),
            ColorPalette.BalancedAccentText(ColorPalette.Text(valueColor), ColorPalette.PanelAlt), .66f);
    }

    private void DrawPauseOverlay(SpriteBatch batch, PrimitiveRenderer p, MaximalBastion.GameSession session)
    {
        p.FillRect(batch, new Rectangle(0, 0, GameConstants.LogicalWidth, GameConstants.LogicalHeight), ColorPalette.WithAlpha(ColorPalette.Navy, 220));
        DrawMenuPanel(batch, p, PausePanelBounds, ColorPalette.Muted);
        var gameTime = PauseGameTimeLabel(session);
        DrawHeading(batch, "Paused", new Rectangle(444, 135, 392,
            CenteredTextTop(gameTime, PauseGameTimeBounds.Center.Y, .60f, 360) - 135),
            lowerBoundary: "Game time");
        DrawFittedCenteredText(batch,
            gameTime,
            PauseGameTimeBounds.Center.ToVector2(), ColorPalette.Muted, .60f, 360);

        DrawButton(batch, p, PauseResumeBounds, "RESUME", true, ColorPalette.Gold, primary: true);
        DrawButton(batch, p, PauseSettingsBounds, "SETTINGS", true, ColorPalette.Muted);
        DrawButton(batch, p, PauseSaveBounds, "SAVE", session.CanSaveCheckpoint, ColorPalette.Green);
        DrawButton(batch, p, PauseLoadBounds, "LOAD", _saveAvailable, ColorPalette.Cobalt);
        DrawButton(batch, p, PauseRestartBounds, _restartArmed ? "CONFIRM RESTART" : "RESTART", true,
            ColorPalette.Coral);
        DrawButton(batch, p, PauseMainMenuBounds, "MAIN MENU", true, ColorPalette.Violet);

        if (_restartArmed)
            DrawFittedCenteredText(batch, RestartPreservationLabel, PauseRestartConfirmationBounds.Center.ToVector2(),
                ColorPalette.Coral, 0.48f, 360);
    }

    private static int MapSelectionOrder(string mapId) => mapId.ToLowerInvariant() switch
    {
        "foundry_loop" => 0,
        "crosswind_basin" => 1,
        "prism_circuit" => 2,
        "relay_divide" => 3,
        _ => int.MaxValue
    };

    private void DrawSandboxButton(SpriteBatch batch, PrimitiveRenderer p, Rectangle rect, string text, bool enabled,
        Color fillColor, string? hotkey = null) =>
        DrawButton(batch, p, rect, text, enabled, fillColor, ContrastAwareButtonTextColor(fillColor), hotkey);

    private void DrawButton(SpriteBatch batch, PrimitiveRenderer p, Rectangle rect, string text, bool enabled,
        Color fillColor, Color? textColor = null, string? hotkey = null, bool primary = false, bool statusActive = false,
        ButtonSymbol symbol = ButtonSymbol.None, bool centerHotkeyVertically = false, bool selected = false)
    {
        if (string.IsNullOrEmpty(text)) return;
        var hovered = enabled && rect.Contains(_hudPointer.ToPoint());
        var actionColor = fillColor == ColorPalette.Cyan ? ColorPalette.Muted : fillColor;
        var accent = enabled || statusActive ? Color.Lerp(actionColor, ColorPalette.Muted, .22f) : ColorPalette.Disabled;
        var goldAction = enabled && primary && rect.Height >= 40 && fillColor == ColorPalette.Gold;
        var background = goldAction ? ColorPalette.Surface(fillColor, hovered ? .24f : .14f)
            : selected ? ColorPalette.Surface(fillColor, .22f)
            : ColorPalette.Surface(accent, hovered ? HoverSurfaceTint : SecondarySurfaceTint);
        p.FillRect(batch, new Rectangle(rect.X + 2, rect.Y + ButtonShadowDepth, rect.Width, rect.Height), ColorPalette.Canvas);
        p.FillRect(batch, rect, background);
        var outline = selected ? fillColor : hovered ? accent : Color.Lerp(ColorPalette.CardOutline, accent, .30f);
        p.DrawRect(batch, rect, outline, selected ? 2 : 1);
        if (goldAction)
            p.FillRect(batch, new Rectangle(rect.X, rect.Y + 4, 5, rect.Height - 8), ColorPalette.Gold);
        else if (!selected)
            p.FillRect(batch, new Rectangle(rect.X, rect.Y + 3, hovered ? 3 : 2, rect.Height - 6),
                accent * (hovered ? 1 : .65f));
        if (hovered)
        {
            p.Brackets(batch, rect, accent, 6);
            var sweep = _settings.ReducedEffects ? 0 : (int)(_visualTimeSeconds * 45) % Math.Max(1, rect.Width - 8);
            p.FillRect(batch, new Rectangle(rect.X + 4 + sweep, rect.Bottom - 3, 4, 1), ColorPalette.Paper);
            if (_hudPressed) p.FillRect(batch, rect, accent * .14f);
        }
        var scale = goldAction ? .83f : primary && rect.Height >= 40 ? ControlTextScale * 1.1f : ControlTextScale;
        var measured = _font.MeasureString(text).X * scale * GameConstants.FontDrawScale;
        var showHotkeyBadge = _settings.ShowHotkeyBadges && !string.IsNullOrWhiteSpace(hotkey);
        var height = HotkeyHeight(rect, centerHotkeyVertically);
        var badgeAllowance = showHotkeyBadge
            ? Math.Max(height, MathF.Ceiling(_font.MeasureString(hotkey!).X * HotkeyScale(height)) + 5)
            : 0;
        const int symbolWidth = 10;
        const int symbolGap = 6;
        var symbolAllowance = symbol == ButtonSymbol.None ? 0 : symbolGap + symbolWidth;
        var textWidth = rect.Width - (rect.Width < 96 ? 8 : 12) - badgeAllowance - symbolAllowance;
        if (measured > textWidth) scale *= textWidth / measured;
        scale = MathF.Max(0.36f, scale);
        var foreground = enabled || statusActive ? ColorPalette.Text(textColor ?? ColorPalette.Paper) : ColorPalette.Muted;
        var labelCenter = rect.Center.X - (symbolAllowance + badgeAllowance) * .5f;
        DrawText(batch, text, new Vector2(labelCenter, rect.Center.Y), foreground, scale, true);
        if (symbol != ButtonSymbol.None)
        {
            var width = _font.MeasureString(text).X * scale * GameConstants.FontDrawScale;
            var symbolX = labelCenter + width * .5f + symbolGap + symbolWidth * .5f;
            DrawButtonSymbol(batch, p, symbol, new Vector2(symbolX, rect.Center.Y), foreground);
        }
        if (showHotkeyBadge) DrawHotkeyBadge(batch, p, rect, hotkey!, enabled, centerHotkeyVertically);
    }

    private const int TacticalKeycapSize = 14;

    private static int HotkeyHeight(Rectangle button, bool centerVertically) =>
        centerVertically ? TacticalKeycapSize : button.Height >= 38 ? 15 : 12;

    private static float HotkeyScale(int height) => (height - 5) * .054f * GameConstants.FontDrawScale;

    private void DrawHotkeyBadge(SpriteBatch batch, PrimitiveRenderer p, Rectangle button, string hotkey,
        bool enabled, bool centerVertically = false)
    {
        var label = hotkey.ToUpperInvariant();
        var height = HotkeyHeight(button, centerVertically);
        var scale = HotkeyScale(height);
        var measuredWidth = _font.MeasureString(label).X * scale;
        var width = Math.Max(height, (int)MathF.Ceiling(measuredWidth) + 5);
        var top = centerVertically ? button.Y + (button.Height - height) / 2 : button.Y + 3;
        var badge = new Rectangle(button.Right - width - 3, top, width, height);
        var fill = enabled ? ColorPalette.Navy : ColorPalette.Muted;
        var foreground = enabled ? ColorPalette.Paper : ColorPalette.PanelAlt;
        p.FillRect(batch, badge, fill);
        p.DrawRect(batch, badge, foreground, 1);
        var center = new Vector2(badge.X + width * .5f, badge.Y + height * .5f);
        if (label.Length == 1)
        {
#if BLAZORGL
            var glyph = _font.Glyphs[label[0]];
#else
            var glyph = _font.Glyphs[_font.Characters.IndexOf(label[0])];
#endif
            var bounds = glyph.BoundsInTexture;
            batch.Draw(_font.Texture, center, bounds, foreground, 0, new Vector2(bounds.Width, bounds.Height) * .5f,
                scale, SpriteEffects.None, 0);
        }
        else
        {
            var ink = TextInkExtents(_font, label);
            var origin = new Vector2(_font.MeasureString(label).X * .5f, (ink.X + ink.Y) * .5f);
            batch.DrawString(_font, label, center, foreground, 0, origin, scale, SpriteEffects.None, 0);
        }
    }

    private string DescribeSpecial(TowerInstance tower)
    {
        var level = tower.Level;
        return tower.Definition.Behavior.ToLowerInvariant() switch
        {
            "slow_projectile" => $"AoE {level.SplashRadius:0}; slow {EnemyInstance.EffectiveSlowFraction(level.SlowPercent):P0}",
            "burn_projectile" => $"Burn {level.BurnDamagePerSecond:0.#}/s",
            "armor_projectile" => $"Pierce {level.ArmorPierce:0.#}",
            "chain" => $"Chain {level.ChainCount} targets",
            "splash_projectile" => level.SplashTargetLimit > 0
                ? $"Splash {level.SplashRadius:0}; cap {level.SplashTargetLimit}"
                : $"Splash {level.SplashRadius:0} px",
            "beam" => $"Expose +{level.ExposePercent:P0} all incoming damage",
            _ when level.RicochetRange > 0 => $"Ricochet {level.RicochetDamageMultiplier:P0}; reach {level.RicochetRange:0}",
            _ => "Reliable direct fire"
        };
    }

    private void DrawText(SpriteBatch batch, string text, Vector2 position, Color color, float scale, bool centered = false, bool preserveInk = false)
    {
        if (!preserveInk) color = ColorPalette.Text(color);
        var origin = centered ? _font.MeasureString(text) * 0.5f : Vector2.Zero;
        batch.DrawString(_font, text, position, color, 0, origin, scale * GameConstants.FontDrawScale, SpriteEffects.None, 0);
    }

    private void DrawFittedText(SpriteBatch batch, string text, Vector2 position, Color color, float scale, float maximumWidth)
    {
        var measuredWidth = _font.MeasureString(text).X * scale * GameConstants.FontDrawScale;
        if (measuredWidth > maximumWidth)
            scale *= maximumWidth / measuredWidth;
        scale = MathF.Max(0.36f, scale);
        DrawText(batch, Ellipsize(text, scale, maximumWidth), position, color, scale);
    }

    private void DrawFittedCenteredText(SpriteBatch batch, string text, Vector2 position, Color color, float scale, float maximumWidth, bool preserveInk = false)
    {
        (text, scale) = FitCenteredText(text, scale, maximumWidth);
        DrawText(batch, text, position, color, scale, true, preserveInk);
    }

    private (string Text, float Scale) FitCenteredText(string text, float scale, float maximumWidth)
    {
        var measuredWidth = _font.MeasureString(text).X * scale * GameConstants.FontDrawScale;
        if (measuredWidth > maximumWidth)
            scale *= maximumWidth / measuredWidth;
        scale = MathF.Max(0.30f, scale);
        return (Ellipsize(text, scale, maximumWidth), scale);
    }

    private void DrawWrappedText(SpriteBatch batch, string text, Rectangle bounds, Color color, float scale, int maximumLines)
    {
        if (string.IsNullOrWhiteSpace(text) || maximumLines <= 0 || bounds.Width <= 0) return;
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lines = new List<string>();
        var line = "";
        var wordIndex = 0;
        for (; wordIndex < words.Length; wordIndex++)
        {
            var candidate = line.Length == 0 ? words[wordIndex] : $"{line} {words[wordIndex]}";
            if (_font.MeasureString(candidate).X * scale * GameConstants.FontDrawScale <= bounds.Width)
            {
                line = candidate;
                continue;
            }
            if (line.Length == 0)
            {
                lines.Add(Ellipsize(candidate, scale, bounds.Width));
                line = "";
            }
            else
            {
                lines.Add(line);
                line = words[wordIndex];
            }
            if (lines.Count >= maximumLines) break;
        }
        if (lines.Count < maximumLines && line.Length > 0) lines.Add(line);
        var truncated = wordIndex < words.Length;
        if (truncated && lines.Count > 0)
            lines[^1] = Ellipsize(lines[^1] + "...", scale, bounds.Width);
        var lineHeight = MathF.Max(12, _font.LineSpacing * scale * GameConstants.FontDrawScale * 1.05f);
        for (var index = 0; index < lines.Count && index < maximumLines; index++)
        {
            if (bounds.Y + index * lineHeight >= bounds.Bottom) break;
            DrawText(batch, lines[index], new Vector2(bounds.X, bounds.Y + index * lineHeight), color, scale);
        }
    }

    private string Ellipsize(string text, float scale, float maximumWidth)
    {
        if (_font.MeasureString(text).X * scale * GameConstants.FontDrawScale <= maximumWidth) return text;
        const string suffix = "...";
        var low = 0;
        var high = text.Length;
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            var candidate = text[..middle].TrimEnd() + suffix;
            if (_font.MeasureString(candidate).X * scale * GameConstants.FontDrawScale <= maximumWidth) low = middle;
            else high = middle - 1;
        }
        return text[..low].TrimEnd() + suffix;
    }

    private void DrawTextRight(SpriteBatch batch, string text, Vector2 position, Color color, float scale)
    {
        color = ColorPalette.Text(color);
        var size = _font.MeasureString(text);
        batch.DrawString(_font, text, position, color, 0, new Vector2(size.X, 0), scale * GameConstants.FontDrawScale, SpriteEffects.None, 0);
    }
}
