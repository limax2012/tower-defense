using MaximalBastion.Core;
using MaximalBastion.Enemies;
using MaximalBastion.Persistence;
using MaximalBastion.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.UI;

public sealed partial class UIManager
{
    private GameSession? _enemyIntelSession;
    private EnemyInstance? _selectedEnemyIntel;
    private Matrix _intelTransform = Matrix.Identity;

    internal EnemyInstance? SelectedEnemyIntelTarget(GameSession session)
    {
        if (!ReferenceEquals(_enemyIntelSession, session) ||
            _selectedEnemyIntel is { } selected && (selected.IsDead || selected.HasEscaped ||
                !session.Enemies.Contains(selected) || session.PlacementTowerId is not null ||
                session.TacticalPlacement != TacticalPlacementKind.None || session.SelectedTower is not null ||
                session.SelectedGenerator is not null))
            _selectedEnemyIntel = null;
        _enemyIntelSession = session;
        return _selectedEnemyIntel;
    }

    internal EnemyInstance? EnemyIntelTarget(GameSession session, Vector2 pointer) =>
        SelectedEnemyIntelTarget(session) ?? FindEnemyIntelTarget(session, pointer);

    private void SelectEnemyIntel(GameSession session, Vector2 pointer)
    {
        var previous = SelectedEnemyIntelTarget(session);
        _enemyIntelSession = session;
        _selectedEnemyIntel = null;
        // Existing structures retain their click targets wherever artwork overlaps the route.
        if (session.Generator is { } generator && Vector2.DistanceSquared(generator.Position, pointer) <=
            MathF.Pow(generator.Definition.Visual.Radius + 5, 2)) return;
        foreach (var tower in session.Towers)
            if (Vector2.DistanceSquared(tower.Position, pointer) <= MathF.Pow(tower.Definition.Visual.Radius + 4, 2)) return;
        _selectedEnemyIntel = FindEnemyIntelTarget(session, pointer, previous);
    }

    internal static EnemyInstance? FindEnemyIntelTarget(GameSession session, Vector2 pointer,
        EnemyInstance? previous = null)
    {
        if (session.PlacementTowerId is not null || session.TacticalPlacement != TacticalPlacementKind.None ||
            pointer.X < 0 || pointer.X >= GameConstants.MapWidth ||
            pointer.Y < GameConstants.TopBarHeight || pointer.Y >= GameConstants.LogicalHeight) return null;
        EnemyInstance? nearest = null;
        EnemyInstance? first = null, next = null;
        var repeated = false;
        var bestDistance = float.MaxValue;
        var presentation = PresentationFrame.Create(session, 0);
        foreach (var enemy in session.Enemies)
        {
            if (enemy.IsDead || enemy.HasEscaped) continue;
            var distance = Vector2.DistanceSquared(pointer, presentation.EnemyPosition(enemy));
            var reach = EnemyModelArt.BodyRadius(enemy) + 3;
            if (distance > reach * reach) continue;
            if (distance < bestDistance)
            {
                nearest = enemy;
                bestDistance = distance;
            }
            if (previous is null) continue;
            repeated |= enemy == previous;
            if (first is null || enemy.Id < first.Id) first = enemy;
            if (enemy.Id > previous.Id && (next is null || enemy.Id < next.Id)) next = enemy;
        }
        return repeated ? next ?? first : nearest;
    }

    private void DrawEnemySelection(SpriteBatch batch, PrimitiveRenderer p, GameSession session)
    {
        if (_targetPickerOpen) return;
        var selected = SelectedEnemyIntelTarget(session);
        var enemy = selected ?? FindEnemyIntelTarget(session, _hudPointer);
        if (enemy is null) return;
        var position = PresentationFrame.Create(session, 0).EnemyPosition(enemy);
        var radius = EnemyModelArt.BodyRadius(enemy);
        var color = selected is null ? ColorPalette.Paper * .65f : ColorPalette.Gold;
        var arm = selected is null ? 4 : 6;
        var reach = MathF.Max(radius + 9, EnemyHudPresentation.MeterWidth(enemy) * .5f + arm + 2);
        DrawFieldBrackets(batch, p, position, reach, color, arm, 1);
        EnemyInspectionArt.Draw(batch, p, session, enemy, position, radius);
    }

    private void DrawEnemyIntel(SpriteBatch batch, PrimitiveRenderer p, GameSession session, EnemyInstance enemy)
    {
        _targetButton = _upgradeButton = _sellButton = _specializationAButton = _specializationBButton = Rectangle.Empty;
        _sandboxToggleTowerButton = _sandboxRemoveTowerButton = Rectangle.Empty;
        var card = new Rectangle(972, 474, 296, 238);
        p.FillRect(batch, card, ColorPalette.PanelAlt);
        p.Line(batch, new Vector2(980, 478), new Vector2(1260, 478), ColorPalette.Hostile * .6f, 1);
        var center = new Vector2(1005, 508);
        DrawEnemyIntelModel(batch, p, enemy, center, _intelTransform);
        DrawDisplayValue(batch, enemy.Definition.DisplayName, new Vector2(1036, 492), ColorPalette.Paper, .76f, 220);
        var roleSuffix = enemy.SignalRole == EnemySignalRole.None ? "" : $" · {EnemySignalRoleNames.DisplayName(enemy.SignalRole).ToUpperInvariant()}";
        DrawFittedText(batch, $"{enemy.Rank.ToString().ToUpperInvariant()}{roleSuffix}",
            new Vector2(1036, 515), ColorPalette.Muted, .57f, 220);
        DrawFittedText(batch, $"HEALTH  {enemy.Health:0} / {enemy.MaxHealth:0}",
            new Vector2(980, 535), ColorPalette.Paper, .66f, 274);
        var pinned = _selectedEnemyIntel == enemy;
        var lesson = pinned ? Tutorial?.Step : null;
        if (lesson is TutorialStep.ReadArmor or TutorialStep.SelectBreaker or TutorialStep.CompareArmor)
        {
            var width = _font.MeasureString($"ARMOR {enemy.EffectiveArmor:0.#}").X * .56f * GameConstants.FontDrawScale;
            DrawIntelHighlight(batch, p, new Rectangle(975, 554, (int)MathF.Ceiling(width) + 9, 17));
        }
        DrawFittedText(batch, $"ARMOR {enemy.EffectiveArmor:0.#}    SHIELD {enemy.Shield:0.#}    SPEED {enemy.CurrentSpeed:0}",
            new Vector2(980, 555), ColorPalette.Muted, .56f, 274);
        DrawFittedText(batch, EnemyInfo.Breach(enemy).Summary,
            new Vector2(980, 574), ColorPalette.Hostile, .55f, 156);
        if (FindEnemyIntelTarget(session, PresentationFrame.Create(session, 0).EnemyPosition(enemy), enemy)
            is { } alternate && alternate != enemy)
            DrawFittedText(batch, "CLICK UNIT TO CYCLE", new Vector2(1140, 574), ColorPalette.Gold, .53f, 120);
        Span<EnemyCondition> active = stackalloc EnemyCondition[8];
        var count = EnemyConditionPresentation.CopyActive(enemy, active, exclude: EnemyCondition.Shield);
        if (count > 0)
            p.Line(batch, new Vector2(980, 595), new Vector2(1260, 595), ColorPalette.Divider, 1);
        for (var index = 0; index < count; index++)
        {
            var condition = active[index];
            var accent = condition == EnemyCondition.Exposed ? EnemyConditionPresentation.ExposeAccent(session, enemy) :
                EnemyConditionPresentation.Accent(condition);
            var (x, y, scale, detailY) = EnemyConditionRow(index, count);
            var showDebuffs = pinned && _campaignHint?.Id == CampaignHintId.Conditions &&
                condition is EnemyCondition.Stun or EnemyCondition.Slow or EnemyCondition.Burn
                    or EnemyCondition.ArmorBreak or EnemyCondition.Exposed;
            if (showDebuffs || lesson == TutorialStep.CompareArmor && condition == EnemyCondition.ArmorBreak)
            {
                var height = count > 6 ? 25 : count > 4 ? 32 : 38;
                DrawIntelHighlight(batch, p, new Rectangle(x - 5, y - 2, 141, height));
            }
            var heading = condition == EnemyCondition.Acceleration && enemy.BossPhaseActive
                ? enemy.FormationSpeedMultiplier > 1.001f ? "OVERDRIVE + SIGNAL" : "OVERDRIVE"
                : EnemyConditionPresentation.Name(condition);
            EnemyInspectionArt.Mark(batch, p, condition, new Vector2(x + 6, y + 7), accent);
            DrawFittedText(batch, heading, new Vector2(x + 16, y), accent, scale, 118);
            DrawFittedText(batch, EnemyConditionPresentation.Detail(enemy, condition), new Vector2(x, detailY),
                ColorPalette.Paper, scale, 134);
        }
    }

    internal static (int X, int Y, float Scale, int DetailY) EnemyConditionRow(int index, int count)
    {
        var compact = count > 6;
        var y = (compact ? 597 : 600) + index / 2 * (compact ? 25 : count > 4 ? 33 : 43);
        return (980 + index % 2 * 142, y, compact ? .52f : count > 4 ? .56f : .62f,
            y + (compact ? 11 : count > 4 ? 14 : 17));
    }

    internal static void DrawEnemyIntelModel(SpriteBatch batch, PrimitiveRenderer p, EnemyInstance enemy,
        Vector2 center, Matrix transform)
    {
        // Uniformly fit the complete resting model, including contacts and armor, into the header.
        batch.End();
        var device = batch.GraphicsDevice;
        var blend = device.BlendState;
        var sampler = device.SamplerStates[0];
        var depth = device.DepthStencilState;
        var rasterizer = device.RasterizerState;
        var portraitScale = .70f;
        if (enemy.Definition.Id == "t5_regenerator" && (enemy.IsElite || enemy.IsBoss))
        {
            var halfLength = 0f;
            foreach (var vertex in EnemyModelContours.Shapes[EnemyModelContours.ArmorOutlineId(enemy)])
                halfLength = MathF.Max(halfLength, MathF.Abs(vertex.X));
            // End caps and their bevels share the fixed portrait pocket with the elongated hull.
            halfLength = halfLength * EnemyModelArt.BodyRadius(enemy) + 2;
            portraitScale = MathF.Min(portraitScale, (enemy.IsBoss ? 24.5f : 23f) / halfLength);
        }
        var portraitTransform = Matrix.CreateScale(portraitScale) * Matrix.CreateTranslation(center.X, center.Y, 0) * transform;
        batch.Begin(SpriteSortMode.Deferred, blend, sampler, depth, rasterizer, null, portraitTransform);
        try
        {
            EnemyModelArt.Draw(batch, p, enemy, Vector2.Zero, -MathHelper.PiOver2, 0, true,
                atRest: true, castShadows: false);
        }
        finally
        {
            batch.End();
            batch.Begin(SpriteSortMode.Deferred, blend, sampler, depth, rasterizer, null, transform);
        }
    }
}
