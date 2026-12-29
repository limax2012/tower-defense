using System.Text.Json;
using System.Text.Json.Serialization;
using MaximalBastion.Core;
using MaximalBastion.Analytics;
using MaximalBastion.Data;
using MaximalBastion.Enemies;
using MaximalBastion.Persistence;
using MaximalBastion.Towers;
using MaximalBastion.UI;
using MaximalBastion.Waves;
using Microsoft.Xna.Framework;

namespace MaximalBastion.Mobile;

/// <summary>Local presentation adapter. All gameplay mutations use the shared session and command processor.</summary>
public sealed class MobileSessionController
{
    public const int ProtocolVersion = 1;
    public const int MaximumRequestCharacters = 16_384;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private readonly GameContent _content;
    private readonly SaveSlotRepository _saves;
    private readonly RunHistoryRepository _history;
    private readonly UserSettingsRepository _settingsStore;
    private readonly Dictionary<long, string> _receipts = new();
    private readonly Queue<long> _receiptOrder = new();
    private long _requestFloor;
    private readonly WaveCheckpointFlow _checkpoints;
    private readonly Action<GameSession> _afterStep;
    private DefenseTutorial? _tutorial;
    private string? _recordedResult;

    public MobileSessionController(GameContent content, string persistenceRoot)
    {
        _content = content;
        _saves = new SaveSlotRepository(persistenceRoot);
        _history = new RunHistoryRepository(persistenceRoot);
        _settingsStore = new UserSettingsRepository(persistenceRoot);
        Settings = _settingsStore.Load();
        _checkpoints = new WaveCheckpointFlow(WriteAutosave, saveOpening: true);
        _afterStep = session => _checkpoints.AfterStep(session, Settings);
    }

    public GameSession? Session { get; private set; }
    internal Vector2? TutorialTarget => _tutorial?.FieldTarget;
    public UserSettings Settings { get; private set; }
    public bool Paused { get; private set; }
    public bool Suspended { get; private set; }
    public bool InspectingHistory { get; private set; }
    public string? Notice { get; private set; }
    public event Action<GameSession?>? SessionChanged;

    public void Update(double elapsedSeconds)
    {
        if (Session is not { } session || Suspended || InspectingHistory || Paused || session.IsVictory || session.IsDefeat) return;
        if (_tutorial is not null)
        {
            _tutorial.Update(elapsedSeconds);
            return;
        }
        session.Update(elapsedSeconds, _afterStep);
        if (session.IsVictory || session.IsDefeat) PersistProgress();
    }

    public void SetSuspended(bool suspended)
    {
        if (Suspended == suspended) return;
        Suspended = suspended;
        if (suspended)
        {
            Paused = Session is not null;
            PersistProgress(refreshCheckpoint: true);
            Flush();
        }
    }

    public string GetStateJson() => JsonSerializer.Serialize(new
    {
        type = "state", protocol = ProtocolVersion, state = State()
    }, JsonOptions);

    public string HandleRequest(string json)
    {
        long requestId = 0;
        try
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > MaximumRequestCharacters)
                throw new ArgumentException("Request exceeds the local bridge limit.");
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
            var request = document.RootElement;
            requestId = request.GetProperty("id").GetInt64();
            if (requestId <= 0) throw new ArgumentException("A positive request id is required.");
            if (_receipts.TryGetValue(requestId, out var receipt)) return receipt;
            if (requestId <= _requestFloor) throw new ArgumentException("This request has expired.");
            if (request.GetProperty("protocol").GetInt32() != ProtocolVersion)
                throw new ArgumentException("The mobile interface and bundled engine have different bridge versions.");
            var action = Text(request, "action");
            var data = request.TryGetProperty("data", out var payload) ? payload : default;
            if (action is not ("catalog" or "newRun" or "load" or "saves" or "history" or "settings" or "inspect"))
            {
                if (Session is not null && Text(request, "runId") != Session.RunId)
                    throw new InvalidOperationException("The run changed. Please repeat the action.");
            }
            if (_tutorial is not null && action is ("save" or "load" or "duplicateSave" or "deleteSave" or "inspect"))
                throw new InvalidOperationException("Leave the tutorial to manage saved defenses.");
            object? result = action switch
            {
                "catalog" => Catalog(),
                "tutorial" => StartTutorial(),
                "newRun" => NewRun(data),
                "load" => Load(Integer(data, "slot")),
                "retryWave" => RetryWave(),
                "restartWave" => RestartWave(),
                "saves" => _saves.GetSlots(),
                "save" => Save(Integer(data, "slot", -1)),
                "duplicateSave" => Duplicate(Integer(data, "slot")),
                "deleteSave" => DeleteSave(Integer(data, "slot")),
                "history" => _history.GetEntries(),
                "career" => CareerProgression.Analyze(_history.GetEntries()),
                "inspect" => Inspect(Text(data, "runId")),
                "menu" => MainMenu(),
                "pause" => Pause(Boolean(data, "paused")),
                "suspend" => Suspend(Boolean(data, "suspended")),
                "beginPlacement" => BeginPlacement(data),
                "pointer" => Pointer(data),
                "cancel" => Cancel(),
                "command" => Command(data),
                "settings" => ConfigureSettings(data),
                "sandbox" => Sandbox(data),
                _ => throw new ArgumentException("Unknown mobile action.")
            };
            var response = JsonSerializer.Serialize(new
            {
                type = "reply", protocol = ProtocolVersion, id = requestId, ok = true, result, state = State()
            }, JsonOptions);
            Remember(requestId, response);
            return response;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException or
            KeyNotFoundException or IOException or UnauthorizedAccessException or FormatException or OverflowException)
        {
            var response = JsonSerializer.Serialize(new
            {
                type = "reply", protocol = ProtocolVersion, id = requestId, ok = false,
                error = exception.Message, state = State()
            }, JsonOptions);
            if (requestId > 0 && requestId > _requestFloor) Remember(requestId, response);
            return response;
        }
    }

    private void Remember(long id, string response)
    {
        _receipts[id] = response;
        _receiptOrder.Enqueue(id);
        while (_receiptOrder.Count > 128)
        {
            var expired = _receiptOrder.Dequeue();
            _receipts.Remove(expired);
            _requestFloor = Math.Max(_requestFloor, expired);
        }
    }

    private object Catalog() => new
    {
        towers = _content.Towers.Values.OrderBy(tower => tower.PurchaseCost).Select(tower => new
        {
            tower.Id, tower.DisplayName, tower.Role, tower.PurchaseCost,
            visual = new { tower.Visual.Shape, tower.Visual.Primary, tower.Visual.Accent },
            stats = TowerInfo.ComparisonStats(tower, tower.Levels[0]),
            protocol = new { tower.Protocol.DisplayName, tower.Protocol.Summary,
                tower.Protocol.DurationSeconds, tower.Protocol.CooldownSeconds,
                auto = TowerInfo.ProtocolAutoTriggerSummary(tower.Protocol) },
            doctrines = tower.Tier2Doctrines.Select(choice => new
            {
                choice.Id, choice.DisplayName, choice.Summary, cost = choice.UpgradeCost,
                stats = TowerInfo.ComparisonStats(tower, tower.Levels[0], tower.Levels[1].WithDoctrine(choice))
            }),
            specializations = tower.Specializations.Select(choice => new
            {
                choice.Id, choice.DisplayName, choice.Summary, cost = choice.UpgradeCost,
                stats = TowerInfo.ComparisonStats(tower, choice.Level)
            }),
            apex = tower.Apex
        }),
        maps = _content.Maps.Values.Select(map => new
        {
            map.Id, map.DisplayName, map.Description, map.Path, map.PathVisual.Accent, map.StartingCredits,
            waves = _content.WaveSets[map.WaveSet].Waves
        }),
        difficulties = _content.Difficulties.Values.Select(difficulty => new
        {
            difficulty.Id, difficulty.DisplayName, Description = UIManager.FormatFieldSeparators(difficulty.Description), difficulty.ModifierSummary
        }),
        challenges = _content.Challenges.Values.Select(challenge => new
        {
            challenge.Id, challenge.DisplayName, challenge.Description, challenge.IsSandbox,
            rules = ChallengeRules(challenge)
        }),
        enemies = _content.Enemies.Values,
        enemyRanks = _content.Enemies.Values.ToDictionary(enemy => enemy.Id,
            enemy => EnemyRoster.RanksFor(enemy.Id).Select(rank => rank.ToString()).ToArray()),
        signals = Enum.GetValues<EnemySignalRole>().Where(role => role != EnemySignalRole.None).Select(role => new
        {
            id = role.ToString(), displayName = EnemySignalRoleNames.DisplayName(role)
        }),
        tactics = _content.Tactics,
        settings = Settings,
        capabilities = new { checkpointSaves = true, offline = true }
    };

    private static IReadOnlyList<string> ChallengeRules(ChallengeDefinition challenge)
    {
        var rules = new List<string>();
        if (challenge.StartingCreditsMultiplier != 1f)
            rules.Add($"START CREDITS x{challenge.StartingCreditsMultiplier:0.00}");
        if (challenge.IsSandbox)
        {
            rules.AddRange(
            [
                "UNLIMITED CREDITS + LIVES",
                "FIXED OR IMMORTAL TARGETS",
                "ALL RANKS + SELECTABLE SIGNAL ROLES",
                "WAVE SIGNALS OPTIONAL; OFF BY DEFAULT",
                "RESET TOWER DATA + PROTOCOLS"
            ]);
        }
        else if (challenge.CounterPressureEnabled)
        {
            rules.AddRange(
            [
                "W2 ACCELERATE · W3 REPAIR · W4 SHIELD",
                "W5 SUPPRESSOR WEAKENS EVERY TOWER IN RANGE",
                "ELITE + BOSS PRECISION DISRUPTION"
            ]);
        }
        return rules;
    }

    private object State()
    {
        var session = Session;
        if (session is null) return new { screen = "menu", notice = Notice, settings = Settings };
        var wave = session.Waves.ActiveWave ?? session.Waves.NextWave;
        var showAnnouncement = _tutorial is null && session.HasVisibleAnnouncement;
        return new
        {
            screen = InspectingHistory ? "inspect" : session.IsDefeat ? "defeat" : session.IsVictory ? "victory" : "playing",
            tutorial = _tutorial?.Guide,
            session.RunId, session.Map.Definition.DisplayName, mapId = session.Map.Definition.Id,
            session.DifficultyId, session.ChallengeId, session.IsSandbox, session.IsEndlessMode,
            session.CurrentWave, session.TotalWaves, credits = session.Economy.Credits, lives = session.Economy.Lives,
            session.Economy.StartingLives, session.EnemiesRemaining,
            canStartWave = session.CanStartWave && (_tutorial is null || _tutorial.Step == TutorialStep.StartWave),
            canSaveCheckpoint = _tutorial is null && session.CanSaveCheckpoint, session.IntermissionRemaining, session.Speed,
            canRetryWave = !InspectingHistory && _checkpoints.ForRetry(session) is not null,
            canRestartWave = CanRequestRestart && _checkpoints.ForRestart(session) is not null,
            waveButtonLabel = _tutorial?.Step == TutorialStep.Complete ? "COMPLETE" :
                UIManager.WaveButtonLabel(session, _tutorial is null && Settings.AutoStartWaves, Settings.AutoStartDelaySeconds),
            waveActive = session.Waves.IsActive, paused = Paused, suspended = Suspended,
            mutable = CanMutate, notice = Notice, settings = Settings,
            selected = SelectedTower(session),
            generator = Generator(session),
            placement = new
            {
                towerId = session.PlacementTowerId, kind = session.TacticalPlacement.ToString(),
                active = session.PlacementTowerId is not null || session.TacticalPlacement != TacticalPlacementKind.None,
                session.HasPlacementPreview, x = session.PlacementPreviewPosition.X, y = session.PlacementPreviewPosition.Y,
                failure = session.PlacementFailure.ToString(),
                nodes = session.Map.GetPowerNodes(session.PlacementPreviewPosition).Select(node => new { node.DisplayName }),
                stats = session.TacticalPlacement switch
                {
                    TacticalPlacementKind.PulsePlate => TacticalInfo.PlateStats(_content.Tactics.EmergencyDefense,
                        session.Generator?.Level.DefenseDamageBonus ?? 0),
                    TacticalPlacementKind.ChargeForge => TacticalInfo.ForgeStats(_content.Tactics.Generator.Levels[0]),
                    _ when session.PlacementTowerId is { } id => TowerInfo.PlacementStats(session, _content.Towers[id]),
                    _ => null
                },
                description = session.TacticalPlacement switch
                {
                    TacticalPlacementKind.PulsePlate when session.IsSandbox => "Reset Test clears plates.",
                    TacticalPlacementKind.PulsePlate => TacticalInfo.PlatePurchaseExplanation + "\n" + TacticalInfo.PlateForgeExplanation,
                    TacticalPlacementKind.ChargeForge => TacticalInfo.ForgeProductionExplanation,
                    _ => null
                }
            },
            availableTowers = _content.Towers.Keys.Where(session.IsTowerAvailable),
            tactical = new
            {
                session.TacticalSystemsEnabled, session.PulsePlatesEnabled, session.ProtocolsEnabled, session.SellingEnabled,
                session.EmergencyInventory, session.CurrentEmergencyDirectPurchaseCost, session.CanDirectPurchaseEmergencyDefense,
                session.CanBeginPulsePlatePlacement, session.CanUseForgeControl,
                plateLabel = UIManager.PulsePlateButtonLabel(session),
                plateCount = session.EmergencyDefenses.Count, plateCapacity = _content.Tactics.EmergencyDefense.MaximumActive,
                session.OverdriveCooldownRemaining, session.AutoOverdriveTowerId, session.ApexUpgradesUnlocked
            },
            wave = wave is null ? null : new
            {
                intel = WaveIntel.Analyze(wave, _content.Enemies),
                groups = wave.Groups.Select(group => new
                {
                    group.EnemyId, group.Rank, group.Count, group.SpawnInterval, group.DelayBefore,
                    breach = EnemyInfo.Breach(_content.Enemies[group.EnemyId], group.Rank)
                }),
                healthScale = wave.HealthMultiplier * session.Difficulty.EnemyHealthMultiplier,
                speedScale = wave.SpeedMultiplier * session.Difficulty.EnemySpeedMultiplier
            },
            AnnouncementTitle = showAnnouncement ? UIManager.FormatFieldSeparators(session.AnnouncementTitle) : null,
            AnnouncementSubtitle = showAnnouncement ? UIManager.FormatFieldSeparators(session.AnnouncementSubtitle) : null,
            AnnouncementRemaining = showAnnouncement ? session.AnnouncementRemaining : 0,
            sandbox = new { session.SandboxWaveActive, session.SandboxWaveSignalsEnabled },
            result = session.IsDefeat || session.IsVictory ? RunHistoryEntry.FromSession(session) : null
        };
    }

    private object? SelectedTower(GameSession session)
    {
        if (session.SelectedTower is not { } tower) return null;
        var upgrades = new List<object>();
        if (tower.RequiresDoctrine)
            foreach (var choice in tower.Definition.Tier2Doctrines)
                AddUpgrade("ChooseDoctrine", choice.Id, choice.DisplayName, choice.Summary, choice.UpgradeCost,
                    tower.Definition.Levels[1].WithDoctrine(choice));
        else if (tower.RequiresSpecialization)
            foreach (var choice in tower.Definition.Specializations)
                AddUpgrade("SpecializeTower", choice.Id, choice.DisplayName, choice.Summary, choice.UpgradeCost,
                    choice.Level.WithDoctrine(tower.Doctrine));
        else if (tower.CanUpgrade)
            AddUpgrade("UpgradeTower", "", "Upgrade", "Improve this tower's current role.", tower.UpgradeCost,
                tower.Definition.Levels[tower.LevelIndex + 1].WithDoctrine(tower.Doctrine));
        else if (!tower.IsApex && tower.LevelIndex >= tower.Definition.Levels.Count - 1)
            AddUpgrade("UpgradeTower", "apex", "Apex", "Permanent promotion with independent automatic Protocol activation.",
                tower.ApexUpgradeCost, tower.ApexPreviewLevel, session.ApexUpgradesUnlocked);
        return new
        {
            tower.Id, definitionId = tower.Definition.Id, tower.Definition.DisplayName, tower.Definition.Role,
            progression = TowerInfo.ProgressionLabel(tower), tower.IsApex, tower.IsSupport, tower.IsSandboxDisabled,
            tower.IsDisrupted, tower.DisruptionRemaining, tower.IsSuppressed, tower.SuppressionRemaining,
            targetMode = tower.TargetMode.ToString(), targetModes = session.AvailableTargetModes.Select(mode => mode.ToString()),
            stats = Stats(session, tower), upgrades, tower.SellValue, tower.InvestedCredits,
            tower.LifetimeDamage, tower.LifetimeKills, tower.LifetimeControlSeconds, tower.LifetimeSupportDamageEquivalent,
            nodes = session.Map.GetPowerNodes(tower.Position).Select(node => new { node.DisplayName }),
            buffs = TowerInfo.ActiveBoostSources(session.GetSupportBuff(tower), session.Map.GetPowerNodes(tower.Position)),
            protocol = new
            {
                tower.Protocol.DisplayName, tower.Protocol.Summary, tower.OverdriveRemaining,
                cooldown = Math.Max(session.OverdriveCooldownRemaining, tower.ApexProtocolCooldownRemaining),
                ready = session.ProtocolsEnabled && !tower.IsOverdriven && session.OverdriveCooldownRemaining <= 0 &&
                    tower.ApexProtocolCooldownRemaining <= 0,
                armed = session.AutoOverdriveTowerId == tower.Id,
                self = tower.IsApex,
                auto = TowerInfo.ProtocolAutoTriggerSummary(tower.Protocol)
            }
        };

        void AddUpgrade(string command, string id, string name, string summary, int cost, TowerLevelDefinition preview,
            bool unlocked = true) => upgrades.Add(new
        {
            command, id, name, summary, cost, unlocked,
            affordable = session.Economy.CanAfford(cost), stats = Stats(session, tower, preview)
        });
    }

    private static IReadOnlyList<TowerStatDisplay> Stats(GameSession session, TowerInstance tower, TowerLevelDefinition? preview = null) =>
        TowerInfo.ComparisonStats(tower.Definition, tower.Level, preview, session.GetSupportBuff(tower),
            session.Map.GetPowerBuff(tower.Position), tower.IsOverdriven ? tower.Protocol : null,
            session.GetSignalDamageMultiplier(tower), session.GetSignalRateMultiplier(tower));

    private object? Generator(GameSession session) => session.Generator is not { } generator ? null : new
    {
        selected = session.SelectedGenerator is not null, level = generator.LevelIndex + 1,
        generator.ProductionRemaining, generator.Level.Capacity, generator.Level.ProductionSeconds,
        generator.CanUpgrade, generator.UpgradeCost, generator.SellValue,
        description = TacticalInfo.ForgeProductionExplanation,
        stats = session.SelectedGenerator is null ? null : TacticalInfo.ForgeStats(generator.Level),
        upgrade = session.SelectedGenerator is not null && !InspectingHistory && generator.CanUpgrade ? new
        {
            name = $"Plate Forge · Level {generator.LevelIndex + 2}", summary = TacticalInfo.ForgeProductionExplanation,
            command = "UpgradeGenerator", cost = generator.UpgradeCost, unlocked = true,
            stats = TacticalInfo.ForgeStats(generator.Level, preview: generator.Definition.Levels[generator.LevelIndex + 1])
        } : null
    };

    private bool CanMutate => Session is { IsVictory: false, IsDefeat: false } && !Paused && !Suspended && !InspectingHistory;

    private GameSession MutableSession()
    {
        if (!CanMutate) throw new InvalidOperationException("Resume the match before changing the battlefield.");
        return Session!;
    }

    private bool StartTutorial()
    {
        if (Suspended || (Session is not null && _tutorial is null))
            throw new InvalidOperationException("Start the tutorial from the main menu.");
        var tutorial = new DefenseTutorial(_content, TutorialKind.Touch);
        Assign(tutorial.Session, tutorial: tutorial);
        return true;
    }

    private bool NewRun(JsonElement data)
    {
        var map = Text(data, "mapId");
        var difficulty = Text(data, "difficultyId");
        var challenge = Text(data, "challengeId");
        if (!_content.Maps.ContainsKey(map) || !_content.Difficulties.ContainsKey(difficulty) || !_content.Challenges.ContainsKey(challenge))
            throw new ArgumentException("Select an authored map, difficulty, and mode.");
        var session = new GameSession(_content, map, difficulty, challenge);
        Assign(session);
        if (!session.IsSandbox) _checkpoints.BeginRun(session);
        return true;
    }

    private bool Load(int slot)
    {
        var session = _saves.Load(_content, slot);
        Assign(session, loadedCheckpoint: true);
        Paused = true;
        return true;
    }

    private bool CanRequestRestart => Paused && !Suspended && !InspectingHistory;

    private bool RestartWave()
    {
        if (!CanRequestRestart || Session is not { } session || _checkpoints.RestartWave(_content, session) is not { } restored)
            throw new InvalidOperationException("No checkpoint is available for this wave.");
        Assign(restored, loadedCheckpoint: true);
        return true;
    }

    private bool RetryWave()
    {
        if (Suspended || InspectingHistory || _checkpoints.ForRetry(Session) is not { } checkpoint)
            throw new InvalidOperationException("No checkpoint is available for this wave.");
        Assign(WaveCheckpointFlow.RestoreRetry(_content, checkpoint), loadedCheckpoint: true);
        return true;
    }

    private void Assign(GameSession session, bool loadedCheckpoint = false, DefenseTutorial? tutorial = null)
    {
        Session = session;
        _tutorial = tutorial;
        Paused = false;
        InspectingHistory = false;
        _checkpoints.Reset(loadedCheckpoint ? session : null);
        _recordedResult = null;
        Notice = null;
        SessionChanged?.Invoke(session);
    }

    private bool Inspect(string runId)
    {
        var entry = _history.GetEntries().FirstOrDefault(entry => entry.RunId == runId)
            ?? throw new ArgumentException("The history entry is unavailable.");
        Assign(entry.CreateInspectionSession(_content));
        InspectingHistory = true;
        Paused = true;
        return true;
    }

    private bool MainMenu()
    {
        PersistProgress(refreshCheckpoint: true);
        Session = null;
        _tutorial = null;
        InspectingHistory = false;
        Paused = false;
        _checkpoints.Reset();
        SessionChanged?.Invoke(null);
        return true;
    }

    private bool Pause(bool paused)
    {
        Paused = paused;
        return true;
    }

    private bool Suspend(bool suspended) { SetSuspended(suspended); return true; }

    private bool BeginPlacement(JsonElement data)
    {
        var session = MutableSession();
        var kind = Text(data, "kind");
        var towerId = Text(data, "towerId");
        if (_tutorial is not null && (_tutorial.Step, kind, towerId) is not
            ((TutorialStep.ChooseNeedle, "tower", DefenseTutorial.NeedleId) or
             (TutorialStep.ChooseFan, "tower", DefenseTutorial.FanId) or
             (TutorialStep.ChoosePlate, "plate", _)))
            throw new InvalidOperationException("Choose the defense shown in the tutorial.");
        if (_tutorial is not null) session.HandleWorldInput(default);
        switch (kind)
        {
            case "tower":
                if (!_content.Towers.ContainsKey(towerId)) throw new ArgumentException("Unknown tower.");
                session.BeginPlacement(towerId);
                break;
            case "plate": session.BeginEmergencyPlacement(); break;
            case "forge": session.BeginGeneratorPlacement(); break;
            default: throw new ArgumentException("Unknown placement type.");
        }
        return true;
    }

    private object Pointer(JsonElement data)
    {
        var session = Session ?? throw new InvalidOperationException("No active run.");
        var point = new Vector2(Number(data, "x"), Number(data, "y"));
        if (point.X < 0 || point.X > GameConstants.MapWidth || point.Y < 0 || point.Y > GameConstants.LogicalHeight)
            throw new ArgumentException("The pointer is outside the battlefield.");
        var commit = Boolean(data, "commit");
        var placing = session.PlacementTowerId is not null || session.TacticalPlacement != TacticalPlacementKind.None;
        if (placing && commit) MutableSession();
        if (_tutorial is not null)
        {
            if (!CanMutate || _tutorial.FieldTarget is not { } target) return false;
            if (!_tutorial.PointsAtTarget(point, 52))
            {
                // A missed touch clears the previous preview so it cannot be confirmed by accident.
                if (placing) session.HandleWorldInput(default);
                return false;
            }
            point = target;
        }
        else if (!placing && commit)
        {
            var radius = Math.Clamp(Number(data, "radius", 24), 22, 100);
            var nearby = session.Towers.Where(tower => Vector2.DistanceSquared(tower.Position, point) <= radius * radius)
                .OrderBy(tower => Vector2.DistanceSquared(tower.Position, point)).ThenBy(tower => tower.Id).ToArray();
            var selectedId = Integer(data, "towerId");
            if (nearby.Length > 1 && selectedId == 0)
                return new { candidates = nearby.Select(tower => new { tower.Id, tower.Definition.DisplayName,
                    x = tower.Position.X, y = tower.Position.Y, progression = TowerInfo.ProgressionLabel(tower) }) };
            if (nearby.FirstOrDefault(tower => selectedId == 0 || tower.Id == selectedId) is { } selected)
                point = selected.Position;
            else if (session.Generator is { } generator && Vector2.DistanceSquared(generator.Position, point) <= radius * radius)
                point = generator.Position;
        }
        var input = default(InputSnapshot) with
        {
            MousePosition = point, LeftPressed = commit, IsMouseOverLogicalCanvas = true
        };
        if (InspectingHistory || Paused || session.IsVictory || session.IsDefeat)
            session.HandleInspectionInput(input);
        else
            session.HandleWorldInput(input);
        if (placing && commit && session.PlacementFailure != PlacementFailure.None)
            throw new InvalidOperationException(session.PlacementFailure.ToString());
        return true;
    }

    private bool Cancel()
    {
        if (_tutorial is not null && (!CanMutate ||
            Session is { PlacementTowerId: null, TacticalPlacement: TacticalPlacementKind.None }))
            return false;
        Session?.CancelPlacement();
        Session?.HandleWorldInput(default(InputSnapshot) with { EscapePressed = true });
        return true;
    }

    private bool Command(JsonElement data)
    {
        var session = Session ?? throw new InvalidOperationException("No active run.");
        var command = data.Deserialize<GameCommand>(JsonOptions) ?? throw new ArgumentException("Missing command.");
        if (_tutorial is not null && !AllowsTutorialCommand(_tutorial.Step, command, session.SelectedTower))
            throw new InvalidOperationException("Follow the current tutorial step.");
        if (command.Type == GameCommandType.ContinueEndless)
        {
            if (!session.IsVictory || InspectingHistory) throw new InvalidOperationException("Complete the campaign first.");
            Paused = false;
        }
        else MutableSession();
        var result = GameCommandProcessor.Apply(session, command);
        if (!result.Accepted) throw new InvalidOperationException(result.Reason);
        if (command.Type == GameCommandType.ContinueEndless) _checkpoints.Capture(session);
        return true;
    }

    private static bool AllowsTutorialCommand(TutorialStep step, GameCommand command, TowerInstance? selected) =>
        (step, command.Type) switch
        {
            (TutorialStep.Doctrine, GameCommandType.ChooseDoctrine) or
            (TutorialStep.Specialization, GameCommandType.SpecializeTower) or
            (TutorialStep.Protocol, GameCommandType.OverdriveTower) => command.EntityId == selected?.Id,
            (TutorialStep.StartWave, GameCommandType.StartWave) => true,
            (TutorialStep.Approach or TutorialStep.Defend, GameCommandType.SetSpeed) => true,
            _ => false
        };

    private int Save(int slot)
    {
        if (Session is null || InspectingHistory) throw new InvalidOperationException("No active run to save.");
        if (slot < 0) slot = _saves.FindFirstEmptySlot() ?? throw new InvalidOperationException("No save slots available.");
        _saves.Save(Session, slot);
        Flush();
        return slot;
    }

    private int Duplicate(int slot) { var result = _saves.Duplicate(slot); Flush(); return result; }
    private bool DeleteSave(int slot) { var result = _saves.Delete(slot); Flush(); return result; }

    private UserSettings ConfigureSettings(JsonElement data)
    {
        if (data.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return Settings;
        Settings = data.Deserialize<UserSettings>(JsonOptions) ?? throw new ArgumentException("Missing settings.");
        Settings.Normalize();
        _settingsStore.Save(Settings);
        Flush();
        return Settings;
    }

    private bool Sandbox(JsonElement data)
    {
        var session = MutableSession();
        if (!session.IsSandbox) throw new InvalidOperationException("Open Sandbox Lab to use these controls.");
        var accepted = Text(data, "operation") switch
        {
            "spawn" => session.SpawnSandboxTargets(Text(data, "enemyId"), Integer(data, "count", 1),
                Number(data, "health", 1), Text(data, "rank", "Standard"), Boolean(data, "immortal"),
                Enum.Parse<EnemySignalRole>(Text(data, "signalRole", "None"), true)),
            "wave" => session.StartSandboxWave(Integer(data, "wave", 1)),
            "signals" => session.ToggleSandboxWaveSignals(),
            "reset" => Reset(),
            "clear" => Clear(),
            "toggle" => session.ToggleSandboxTower(Integer(data, "towerId")),
            "protocol" => session.TestSandboxProtocol(Integer(data, "towerId")),
            _ => throw new ArgumentException("Unknown Sandbox operation.")
        };
        if (!accepted) throw new InvalidOperationException("The Sandbox action is unavailable for these values.");
        return true;
        bool Reset() { session.ResetSandboxExperiment(); return true; }
        bool Clear() { session.ClearSandboxTowers(); return true; }
    }

    private void WriteAutosave(SaveGameData data)
    {
        try
        {
            _saves.WriteAutosave(data);
            Flush();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
        {
            Notice = $"Progress could not be saved: {exception.Message}";
        }
    }

    private void PersistProgress(bool refreshCheckpoint = false)
    {
        if (Session is not { } session || InspectingHistory || _tutorial is not null) return;
        try
        {
            if (refreshCheckpoint) _checkpoints.Capture(session, refresh: true);
            if (!session.IsSandbox && (session.IsVictory || session.IsDefeat))
            {
                var key = $"{session.RunId}:{session.CurrentWave}:{session.IsVictory}";
                if (_recordedResult == key) return;
                _history.Upsert(RunHistoryEntry.FromSession(session));
                _recordedResult = key;
                Flush();
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
        {
            Notice = $"Progress could not be saved: {exception.Message}";
        }
    }

    private void Flush()
    {
        try { PlatformServices.FlushPersistentFiles(); }
        catch (Exception exception) { Notice = $"Device storage is unavailable: {exception.Message}"; }
    }

    private static string Text(JsonElement value, string name, string fallback = "") =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property)
            ? property.GetString() ?? fallback : fallback;
    private static int Integer(JsonElement value, string name, int fallback = 0) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) ? property.GetInt32() : fallback;
    private static bool Boolean(JsonElement value, string name) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) && property.GetBoolean();
    private static float Number(JsonElement value, string name, float fallback = 0)
    {
        var number = value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property)
            ? property.GetSingle() : fallback;
        if (!float.IsFinite(number)) throw new ArgumentException("Coordinates and values must be finite.");
        return number;
    }
}
