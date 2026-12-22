using MaximalBastion.Data;

namespace MaximalBastion.Persistence;

/// <summary>Owns the current defense's between-wave checkpoint, independently of its manual save slots.</summary>
internal sealed class WaveCheckpointFlow(Action<SaveGameData> writeAutosave, bool saveOpening = false)
{
    private SaveGameData? _checkpoint;

    // Wave one can be replanned before the first clear, even on platforms that
    // leave the rolling autosave untouched until a wave has been completed.
    public void BeginRun(GameSession session)
    {
        Reset(session.IsSandbox ? null : session);
        if (saveOpening && _checkpoint is not null) writeAutosave(_checkpoint);
    }

    // A loaded slot is already a complete checkpoint. Keep it available for retry
    // without replacing a rolling save from a different defense.
    public void Reset(GameSession? loaded = null) => _checkpoint = loaded?.CaptureSaveGame();

    public void AfterStep(GameSession session, UserSettings settings)
    {
        if (!session.CanSaveCheckpoint) return;
        Capture(session);
        if (session.CurrentWave > 0)
            session.TryAutoStartNextWave(settings.AutoStartWaves, settings.AutoStartDelaySeconds);
    }

    public void Capture(GameSession session, bool refresh = false)
    {
        if (!session.CanSaveCheckpoint) return;
        var sameWave = _checkpoint?.RunId == session.RunId && _checkpoint.Waves.CurrentWaveNumber == session.CurrentWave;
        if (!refresh && (sameWave || (!saveOpening && session.CurrentWave == 0))) return;
        var data = session.CaptureSaveGame();
        if (sameWave && SaveSlotRepository.SameCheckpoint(_checkpoint!, data)) return;

        // Retain a retry point even when the device cannot persist it. A failed
        // background write must not turn into an I/O attempt on every tick.
        _checkpoint = data;
        writeAutosave(data);
    }

    public SaveGameData? ForRetry(GameSession? failed) =>
        failed is not null && _checkpoint is not null && SaveGameStore.IsRetryCheckpointFor(_checkpoint, failed)
            ? _checkpoint
            : null;

    public SaveGameData? ForRestart(GameSession? session) =>
        session is { CanRestartWave: true } && _checkpoint is not null &&
        SaveGameStore.IsPrecedingCheckpoint(_checkpoint, session) ? _checkpoint : null;

    public GameSession? RestartWave(GameContent content, GameSession session)
    {
        if (ForRestart(session) is not { } checkpoint) return null;
        var restored = RestoreRetry(content, checkpoint);
        restored.SetSpeed(session.Speed);
        return restored;
    }

    public static GameSession RestoreRetry(GameContent content, SaveGameData checkpoint)
    {
        var restored = GameSession.RestoreSaveGame(content, checkpoint);
        restored.AwaitingRetryStart = true;
        return restored;
    }
}
