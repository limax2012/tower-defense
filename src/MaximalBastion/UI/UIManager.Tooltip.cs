using MaximalBastion.Core;
using MaximalBastion.Rendering;
using MaximalBastion.Towers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.UI;

public sealed partial class UIManager
{
    private const float TooltipDelay = .6f;
    private const float TooltipFadeDuration = .1f;
    private const float TooltipScale = .64f;
    private const int TooltipPadding = 9;
    private readonly record struct HoverTip(string Text, float Opacity, int? IntelCenterY);
    private Rectangle _tooltipTarget;
    private string _tooltipDescription = "";
    private Point _tooltipCursor;
    private int? _intelNoteY;
    private float _tooltipHoverSeconds;
    private HoverTip? _outgoingTip;
    private float _tooltipFadeRemaining;
    private (Rectangle Bounds, string Text)? _intelHover;

    // Register the visible cell, but wait for its note before highlighting a passing cursor.
    private bool HoverIntel(Rectangle bounds, string text)
    {
        if (Tutorial is not null || !bounds.Contains(_hudPointer.ToPoint())) return false;
        _intelHover = (bounds, text);
        return _tooltipTarget == bounds && _tooltipDescription == text && HoveredTip is { Opacity: > 0 };
    }

    private bool HoverTowerStat(TowerInstance tower, string label, Rectangle bounds)
    {
        if (_hoveredUpgradePreview is { } preview &&
            DebuffInfo.ForStat(preview, label) is { } added && DebuffInfo.ForStat(tower.Level, label) is null)
        {
            var button = _specializationAButton.Contains(_hudPointer.ToPoint())
                ? _specializationAButton : _specializationBButton;
            return HoverIntel(button, $"This upgrade adds {added.Name} to regular hits. {added.Detail}");
        }
        if (!bounds.Contains(_hudPointer.ToPoint())) return false;
        if (label == "PIERCE" && tower.Level.ArmorPierce > 0)
            return HoverIntel(bounds, "Pierce bypasses some armor for this shot. The armor stays intact.");
        return DebuffInfo.ForStat(tower.Level, label) is { } effect && HoverIntel(bounds, effect.Description);
    }

    internal string TooltipText => VisibleTip?.Text ?? "";
    internal Rectangle? TooltipBounds => VisibleTip is { } tip
        ? PlaceTooltip(tip) : null;
    internal Rectangle? PlacementTooltipBounds { get; private set; }

    private static float TooltipOpacity(float progress) => progress * (2f - progress);

    private HoverTip? HoveredTip
    {
        get
        {
            if (_tooltipHoverSeconds < TooltipDelay || _tooltipDescription.Length == 0) return null;
            var progress = MathHelper.Clamp((_tooltipHoverSeconds - TooltipDelay) / TooltipFadeDuration, 0f, 1f);
            return new HoverTip(_tooltipDescription, TooltipOpacity(progress), _intelNoteY);
        }
    }

    private HoverTip? VisibleTip => _outgoingTip is { } tip
        ? tip with { Opacity = tip.Opacity * TooltipOpacity(_tooltipFadeRemaining / TooltipFadeDuration) }
        : HoveredTip;

    private void AdvanceTooltip(float elapsedSeconds)
    {
        if (_tooltipTarget != Rectangle.Empty)
            _tooltipHoverSeconds = MathF.Min(TooltipDelay + TooltipFadeDuration, _tooltipHoverSeconds + elapsedSeconds);
        if (_outgoingTip.HasValue)
        {
            _tooltipFadeRemaining = MathF.Max(0, _tooltipFadeRemaining - elapsedSeconds);
            if (_tooltipFadeRemaining == 0) _outgoingTip = null;
        }
    }

    private void SetTooltipHover(Rectangle option, string description)
    {
        if (!option.Contains(_hudPointer.ToPoint()))
        {
            option = Rectangle.Empty;
            description = "";
        }
        if (option != _tooltipTarget)
        {
            if (HoveredTip is { Opacity: > 0 } previous)
            {
                _outgoingTip = previous;
                _tooltipFadeRemaining = TooltipFadeDuration;
            }
            _tooltipHoverSeconds = 0;
        }
        _tooltipTarget = option;
        _tooltipDescription = description;
        _intelNoteY = _intelHover?.Bounds == option ? option.Center.Y : null;
        if (_hudPointer.X >= 0 && _hudPointer.Y >= 0) _tooltipCursor = _hudPointer.ToPoint();
    }

    private void ResetTooltip()
    {
        _intelHover = null;
        _intelNoteY = null;
        _tooltipTarget = Rectangle.Empty;
        _tooltipDescription = "";
        _tooltipHoverSeconds = 0;
        _outgoingTip = null;
        _tooltipFadeRemaining = 0;
    }

    private Rectangle PlaceTooltip(HoverTip tip)
    {
        var area = MenuFrameBounds;
        area.Inflate(-6, -6);
        var textWidth = _font.MeasureString(tip.Text).X * TooltipScale * GameConstants.FontDrawScale;
        var width = (int)MathF.Ceiling(textWidth) + 2 * TooltipPadding;
        if (tip.IntelCenterY is { } centerY)
        {
            // Keep adjacent upgrade choices and live effect timers visible.
            var right = GameConstants.SidebarX - 6;
            width = Math.Min(width, right - area.Left);
            return new Rectangle(right - width, Math.Clamp(centerY - 12, area.Top, area.Bottom - 24), width, 24);
        }
        return PositionCursorTooltip(_tooltipCursor, area, width, 24, new Point(12, 16), 10);
    }

    private static Rectangle PositionCursorTooltip(Point cursor, Rectangle area, int width, int height, Point offset, int aboveGap)
    {
        width = Math.Min(width, area.Width);
        var x = cursor.X + offset.X;
        var y = cursor.Y + offset.Y;
        if (x + width > area.Right) x = cursor.X - offset.X - width;
        if (y + height > area.Bottom) y = cursor.Y - aboveGap - height;
        return new Rectangle(Math.Clamp(x, area.Left, area.Right - width),
            Math.Clamp(y, area.Top, area.Bottom - height), width, height);
    }

    private void DrawPlacementTooltip(SpriteBatch batch, PrimitiveRenderer p, GameSession session)
    {
        if (!GameSession.IsInteractiveBattlefieldPosition(_hudPointer)) return;
        var canvas = new Rectangle(0, GameConstants.TopBarHeight, GameConstants.SidebarX,
            GameConstants.LogicalHeight - GameConstants.TopBarHeight);
        var pointer = _hudPointer.ToPoint();
        var (message, accent) = PlacementStatus(session);
        var placement = session.ValidPlacementPosition;
        var nodeRows = placement is { } position && session.PlacementTowerId is { } towerId &&
                       !session.Content.Towers[towerId].Behavior.Equals("aura", StringComparison.OrdinalIgnoreCase)
            ? session.Map.GetPowerNodes(position).Select(node =>
                (Text: $"{node.DisplayName.ToUpperInvariant()} · {TowerInfo.PowerNodeBonus(node)}", node.NodeColor)).ToArray()
            : [];
        const float nodeScale = .54f;
        var textWidth = _font.MeasureString(message).X * TooltipScale;
        foreach (var row in nodeRows)
            textWidth = MathF.Max(textWidth, _font.MeasureString(row.Text).X * nodeScale);
        canvas.Inflate(-3, -3);
        var anchor = placement?.ToPoint() ?? pointer;
        var rect = PositionCursorTooltip(anchor, canvas, (int)MathF.Ceiling(textWidth * GameConstants.FontDrawScale) + 2 * TooltipPadding,
            24 + nodeRows.Length * 16, new Point(22, 20), 20);
        PlacementTooltipBounds = rect;
        p.FillRect(batch, rect, ColorPalette.Navy);
        p.DrawRect(batch, rect, accent);
        DrawFittedCenteredText(batch, message, new Vector2(rect.Center.X, rect.Top + 12), ColorPalette.Paper,
            TooltipScale, rect.Width - 2 * TooltipPadding);
        for (var i = 0; i < nodeRows.Length; i++)
        {
            var row = nodeRows[i];
            DrawFittedCenteredText(batch, row.Text, new Vector2(rect.Center.X, rect.Top + 28 + 16 * i),
                ColorPalette.ReadableAccent(row.NodeColor, ColorPalette.Navy), nodeScale, rect.Width - 2 * TooltipPadding);
        }
    }

    internal static (string Text, Color Accent) PlacementStatus(GameSession session)
    {
        var onField = GameSession.IsInteractiveBattlefieldPosition(session.PlacementPosition);
        var plate = session.TacticalPlacement == TacticalPlacementKind.PulsePlate;
        if (!onField) return (plate ? "Choose a road segment" : "Choose a build pad", ColorPalette.Muted);
        var outsideZone = plate ? "NOT ON ROAD" : "OUTSIDE BUILD ZONE";
        var cost = session.PlacementTowerId is { } towerId
            ? session.Content.Towers[towerId].PurchaseCost : session.Content.Tactics.Generator.PurchaseCost;
        var blocked = session.PlacementFailure switch
        {
            PlacementFailure.InsufficientCredits => Shortfall(cost),
            PlacementFailure.NoDefenseAvailable => session.Waves.IsActive
                ? Shortfall(session.CurrentEmergencyDirectPurchaseCost) : "OUT OF STORED PLATES",
            PlacementFailure.DefenseCapacityReached => "PLATE FIELD FULL",
            PlacementFailure.GeneratorAlreadyBuilt => "FORGE ALREADY BUILT",
            PlacementFailure.TowerUnavailable or PlacementFailure.UnknownTower => "TOWER UNAVAILABLE",
            PlacementFailure.TacticalSystemsDisabled => "RESERVES DISABLED",
            PlacementFailure.IdentityCapacityReached => "DEPLOYMENT LIMIT",
            PlacementFailure.OutsideBuildableRegion or PlacementFailure.MustBeOnPath => outsideZone,
            PlacementFailure.BlocksPath => "TOO CLOSE TO ROAD",
            PlacementFailure.OverlapsTower => "SPACE OCCUPIED",
            PlacementFailure.TooCloseToEdge => "TOO CLOSE TO EDGE",
            PlacementFailure.TooCloseToPathEndpoint => "TOO CLOSE TO ENTRY OR EXIT",
            PlacementFailure.OverlapsDefense => "NO ROOM FOR PLATE",
            _ => null
        };
        if (blocked is not null || !session.HasPlacementPreview)
            return (blocked ?? outsideZone, ColorPalette.Coral);
        if (plate)
        {
            var action = session.IsSandbox ? "PLACE PLATE" : session.EmergencyInventory > 0
                ? "PLACE STORED PLATE" : $"BUY 1 PLATE FOR {session.CurrentEmergencyDirectPurchaseCost}";
            return (action, ColorPalette.Green);
        }
        return (session.IsSandbox ? "BUILD" : $"BUILD · {cost} CREDITS", ColorPalette.Green);

        string? Shortfall(int price)
        {
            var missing = price - session.Economy.Credits;
            if (missing <= 0) return null;
            return missing == 1 ? "1 CREDIT SHORT" : $"{missing} CREDITS SHORT";
        }
    }

    private void DrawHoverTooltip(SpriteBatch batch, PrimitiveRenderer p)
    {
        if (VisibleTip is not { } tip) return;
        var rect = PlaceTooltip(tip);
        var opacity = tip.Opacity;
        p.FillRect(batch, new Rectangle(rect.X + 1, rect.Y + 2, rect.Width, rect.Height), ColorPalette.Canvas * (.65f * opacity));
        p.FillRect(batch, rect, ColorPalette.Navy * opacity);
        p.DrawRect(batch, rect, ColorPalette.CardOutline * opacity);
        DrawFittedCenteredText(batch, tip.Text, rect.Center.ToVector2(), ColorPalette.Paper * opacity,
            TooltipScale, rect.Width - 2 * TooltipPadding);
    }
}
