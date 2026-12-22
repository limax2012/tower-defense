using Microsoft.Xna.Framework;

namespace MaximalBastion.Core;

public enum GameCommandType
{
    PlaceTower,
    UpgradeTower,
    ChooseDoctrine,
    SpecializeTower,
    OverdriveTower,
    ToggleAutoProtocol,
    SellTower,
    SetTargetMode,
    DeployEmergencyDefense,
    PlaceGenerator,
    UpgradeGenerator,
    SellGenerator,
    StartWave,
    ContinueEndless,
    SetSpeed
}

public sealed record GameCommand
{
    public long Sequence { get; init; }
    public long ClientRequestId { get; init; }
    public GameCommandType Type { get; init; }
    public string TowerDefinitionId { get; init; } = "";
    public string SpecializationId { get; init; } = "";
    public string DoctrineId { get; init; } = "";
    public int EntityId { get; init; }
    public float X { get; init; }
    public float Y { get; init; }
    public TargetMode TargetMode { get; init; }
    public float Speed { get; init; } = 1f;
    public Vector2 Position => new(X, Y);
}

public readonly record struct GameCommandResult(bool Accepted, string Reason)
{
    public static GameCommandResult Success => new(true, "Accepted");
    public static GameCommandResult Reject(string reason) => new(false, reason);
}

public static class GameCommandValidator
{
    public static bool IsStructurallyValid(GameCommand? command)
    {
        if (command is null || !Enum.IsDefined(command.Type) ||
            command.EntityId < 0 || command.TowerDefinitionId is null || command.TowerDefinitionId.Length > 128 ||
            command.SpecializationId is null || command.SpecializationId.Length > 128 ||
            command.DoctrineId is null || command.DoctrineId.Length > 128 ||
            !float.IsFinite(command.X) || !float.IsFinite(command.Y) || !Enum.IsDefined(command.TargetMode) ||
            !float.IsFinite(command.Speed) || command.Speed <= 0)
            return false;

        return command.Type switch
        {
            GameCommandType.PlaceTower => !string.IsNullOrWhiteSpace(command.TowerDefinitionId),
            GameCommandType.UpgradeTower or GameCommandType.OverdriveTower or GameCommandType.ToggleAutoProtocol or
                GameCommandType.SellTower or GameCommandType.SetTargetMode => command.EntityId > 0,
            GameCommandType.ChooseDoctrine => command.EntityId > 0 && !string.IsNullOrWhiteSpace(command.DoctrineId),
            GameCommandType.SpecializeTower => command.EntityId > 0 && !string.IsNullOrWhiteSpace(command.SpecializationId),
            GameCommandType.SetSpeed => command.Speed is 1f or 2f,
            GameCommandType.DeployEmergencyDefense or GameCommandType.PlaceGenerator or
                GameCommandType.UpgradeGenerator or GameCommandType.SellGenerator or GameCommandType.StartWave or
                GameCommandType.ContinueEndless => true,
            _ => false
        };
    }
}

public static class GameCommandProcessor
{
    public static GameCommandResult Apply(GameSession session, GameCommand command)
    {
        if (!GameCommandValidator.IsStructurallyValid(command)) return GameCommandResult.Reject("Malformed command");
        var accepted = command.Type switch
        {
            GameCommandType.PlaceTower => session.TryPlaceTower(command.TowerDefinitionId, command.Position, selectPlaced: false),
            GameCommandType.UpgradeTower => session.TryUpgradeTower(command.EntityId),
            GameCommandType.ChooseDoctrine => session.TryChooseTowerDoctrine(command.EntityId, command.DoctrineId),
            GameCommandType.SpecializeTower => session.TrySpecializeTower(command.EntityId, command.SpecializationId),
            GameCommandType.OverdriveTower => session.TryOverdriveTower(command.EntityId),
            GameCommandType.ToggleAutoProtocol => session.TryToggleAutoProtocol(command.EntityId),
            GameCommandType.SellTower => session.TrySellTower(command.EntityId),
            GameCommandType.SetTargetMode => session.TrySetTargetMode(command.EntityId, command.TargetMode),
            GameCommandType.DeployEmergencyDefense => session.TryDeployEmergencyDefense(command.Position),
            GameCommandType.PlaceGenerator => session.TryPlaceGenerator(command.Position, selectPlaced: false),
            GameCommandType.UpgradeGenerator => session.TryUpgradeGenerator(),
            GameCommandType.SellGenerator => session.TrySellGenerator(),
            GameCommandType.StartWave => session.StartNextWave(),
            GameCommandType.ContinueEndless => session.BeginEndlessMode(),
            GameCommandType.SetSpeed => SetSpeed(session, command.Speed),
            _ => false
        };
        return accepted ? GameCommandResult.Success : GameCommandResult.Reject("Command rejected by game rules");
    }

    private static bool SetSpeed(GameSession session, float speed)
    {
        session.SetSpeed(speed);
        return true;
    }
}
