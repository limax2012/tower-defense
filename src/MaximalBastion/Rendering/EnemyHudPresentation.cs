using MaximalBastion.Core;
using MaximalBastion.Enemies;
using Microsoft.Xna.Framework;

namespace MaximalBastion.Rendering;

internal sealed record EnemyHudStrip(EnemyInstance Enemy, EnemyCondition[] Conditions, Vector2[] Centers,
    Vector2 OwnerAnchor, Vector2 LeaderEnd, Vector2 Anchor, Vector2 Outward, int Rail, int Side,
    bool IsLegible, int LeaderCrossings)
{
    internal Vector2 TrackEdge => OwnerAnchor;
    internal Vector2[] OwnerHull { get; init; } = [];
}

/// <summary>Allocation-free bounds and viewport clamping for enemy durability meters.</summary>
internal static class EnemyHudPresentation
{
    internal const float GlyphRadius = 3.4f;

    internal static Vector4 VisibleBounds(EnemyInstance enemy, Vector2 position, float heading)
    {
        var forward = new Vector2(MathF.Cos(heading), MathF.Sin(heading));
        var side = new Vector2(-forward.Y, forward.X);
        var radius = EnemyModelArt.BodyRadius(enemy) + (enemy.Shield > 0 ? 3.5f : 0);
        var padding = enemy.Shield > 0 ? 1.45f : 0;
        var minimum = new Vector2(float.PositiveInfinity);
        var maximum = new Vector2(float.NegativeInfinity);
        var vertices = EnemyModelContours.Shapes[EnemyModelContours.ShapeId(enemy)];
        foreach (var vertex in vertices)
        {
            var point = position + (forward * vertex.X + side * vertex.Y) * radius;
            minimum = Vector2.Min(minimum, point);
            maximum = Vector2.Max(maximum, point);
        }
        return new Vector4(minimum.X - padding, minimum.Y - padding, maximum.X + padding, maximum.Y + padding);
    }

    internal static Vector2 ClampMeterOrigin(Vector2 origin, float width, float above, float below,
        Rectangle? viewport = null)
    {
        var bounds = viewport ?? new Rectangle(0, GameConstants.TopBarHeight,
            GameConstants.SidebarX, GameConstants.LogicalHeight - GameConstants.TopBarHeight);
        return new Vector2(
            Math.Clamp(origin.X, bounds.Left + width * .5f + 3, bounds.Right - width * .5f - 3),
            Math.Clamp(origin.Y, bounds.Top + above + 2, bounds.Bottom - below - 2));
    }

    internal static (Rectangle Health, Rectangle Shield) MeterFrames(EnemyInstance enemy,
        Vector2 position, float radius, Rectangle? viewport = null)
    {
        var width = Math.Max(8, (int)MathF.Round(radius * (enemy.IsBoss ? 2f : 1.65f)));
        // One clamped anchor preserves the gap between both frames at viewport edges.
        var healthCenter = ClampMeterOrigin(position - new Vector2(0, radius + 4), width,
            enemy.Shield > 0 ? 6.5f : 2, 2, viewport);
        var left = (int)MathF.Round(healthCenter.X - width * .5f);
        var health = new Rectangle(left, (int)MathF.Round(healthCenter.Y - 2), width, 4);
        var shield = new Rectangle(left, health.Top - 4, width, 3);
        return (health, shield);
    }
}

internal readonly record struct EnemyMeter(EnemyInstance Owner, Vector2 Position, Rectangle Health, Rectangle Shield)
{
    internal Rectangle Bounds => Shield.IsEmpty ? Health : Rectangle.Union(Health, Shield);
}

/// <summary>Reserves reactor space and places health and shield as one screen-facing unit.</summary>
internal sealed class EnemyMeterLayout
{
    private const float RecenterDelaySeconds = .20f;
    private const int MinimumWidth = 14;
    private readonly record struct Slot(int OffsetX, int OffsetY, int Width, bool Pinned, float RecenterAfter);

    private readonly List<EnemyMeter> _meters = [];
    private readonly List<int> _widths = [];
    private readonly List<Rectangle> _reserved = [];
    private Dictionary<EnemyInstance, Slot> _previous = [];
    private Dictionary<EnemyInstance, Slot> _current = [];
    private float _time;
    private Rectangle _field;

    internal IReadOnlyList<EnemyMeter> Meters => _meters;

    internal void Begin(Rectangle field, float timeSeconds)
    {
        field.Inflate(-2, -1);
        (_previous, _current) = (_current, _previous);
        _current.Clear();
        if (field != _field || timeSeconds + RecenterDelaySeconds < _time) _previous.Clear();
        _time = timeSeconds;
        _field = field;
        _meters.Clear();
        _widths.Clear();
        _reserved.Clear();
    }

    internal void Add(EnemyInstance enemy, Vector2 position, float heading, Rectangle viewport)
    {
        var visible = EnemyHudPresentation.VisibleBounds(enemy, position, heading);
        if (visible.Z < viewport.Left || visible.X >= viewport.Right ||
            visible.W < viewport.Top || visible.Y >= viewport.Bottom) return;
        var radius = EnemyModelArt.BodyRadius(enemy);
        var frames = EnemyHudPresentation.MeterFrames(enemy, position, radius, viewport);
        _meters.Add(new(enemy, position, frames.Health, enemy.Shield > 0 ? frames.Shield : Rectangle.Empty));
        var extent = (int)MathF.Ceiling(EnemyModelArt.CoreRadius(enemy)) + 1;
        _reserved.Add(new Rectangle((int)MathF.Round(position.X) - extent,
            (int)MathF.Round(position.Y) - extent, extent * 2, extent * 2));
    }

    internal void Arrange(EnemyInstance? pinned)
    {
        // Pack horizontal queues symmetrically before staggering closely spaced bodies.
        for (var i = 0; i < _meters.Count; i++)
        {
            var meter = _meters[i];
            var width = meter.Health.Width;
            for (var j = 0; meter.Owner != pinned && j < _meters.Count; j++)
            {
                if (i == j) continue;
                var other = _meters[j];
                if (Math.Abs(other.Health.Top - meter.Health.Top) >= 5) continue;
                var gap = Math.Abs(other.Health.Center.X - meter.Health.Center.X);
                if (gap * 2 < meter.Health.Width + other.Health.Width + 2)
                    width = Math.Min(width, Math.Max(MinimumWidth, gap - 2));
            }
            _widths.Add(width);
            // The first half of the list contains reactors. The second holds one claim per meter.
            _reserved.Add(Rectangle.Empty);
        }
        for (var i = 0; i < _meters.Count; i++)
            if (_meters[i].Owner == pinned) Reserve(i, pinned: true);

        // Keep valid owner-relative positions before displaced neighbors look for openings.
        for (var i = 0; i < _meters.Count; i++)
        {
            var meter = _meters[i];
            if (meter.Owner == pinned || !_previous.TryGetValue(meter.Owner, out var prior) || prior.Pinned)
                continue;
            var held = Follow(meter, prior, _widths[i]);
            if (Fits(held.Bounds)) Claim(i, held);
        }
        for (var i = 0; i < _meters.Count; i++)
            if (_meters[i].Owner != pinned) Reserve(i, pinned: false);
    }

    private void Reserve(int index, bool pinned)
    {
        var meter = _meters[index];
        var width = _widths[index];
        var x = meter.Health.Center.X;
        var y = meter.Health.Top;
        if (pinned) y = Math.Max(_field.Top + y - meter.Bounds.Top, y - 6);

        var prior = _previous.GetValueOrDefault(meter.Owner);
        if (prior.Pinned != pinned) prior = default;
        var claim = _meters.Count + index;
        var protectedSlot = !_reserved[claim].IsEmpty;
        _reserved[claim] = Rectangle.Empty;
        var held = Follow(meter, prior, width);
        var desired = Move(meter, x, y, width);
        var recenterAfter = _time + RecenterDelaySeconds;
        EnemyMeter placed;
        if (protectedSlot || (prior.Width > 0 && Fits(held.Bounds)))
        {
            // A brief opening between moving neighbors must not trigger a round trip.
            if (held.Health != desired.Health && width >= prior.Width &&
                Fits(desired.Bounds, prior.OffsetX == 0 ? 0 : 5))
                recenterAfter = prior.RecenterAfter;
            placed = _time >= recenterAfter ? desired : held;
        }
        else
        {
            placed = Place(meter, width, pinned, x, y, prior);
        }
        _current[meter.Owner] = new(placed.Health.Center.X - meter.Health.Center.X,
            placed.Health.Top - meter.Health.Top, placed.Health.Width, pinned, recenterAfter);
        _meters[index] = placed;
        Claim(index, placed);
    }

    private void Claim(int index, EnemyMeter meter)
    {
        var padded = meter.Bounds;
        padded.Inflate(1, 1);
        _reserved[_meters.Count + index] = padded;
    }

    private static EnemyMeter Follow(EnemyMeter meter, Slot prior, int width) =>
        Move(meter, meter.Health.Center.X + prior.OffsetX, meter.Health.Top + prior.OffsetY, Math.Min(prior.Width, width));

    private bool Fits(Rectangle bounds, int padding = 0)
    {
        if (!_field.Contains(bounds)) return false;
        if (padding > 0) bounds.Inflate(padding, padding);
        foreach (var occupied in _reserved)
            if (bounds.Intersects(occupied)) return false;
        return true;
    }

    private EnemyMeter Place(EnemyMeter meter, int width, bool pinned, int x, int y, Slot prior)
    {
        var radius = EnemyModelArt.BodyRadius(meter.Owner);
        var step = meter.Bounds.Height + 1;
        var sideY = (int)MathF.Round(meter.Position.Y) - 2;
        if (prior.Width > 0)
        {
            // If the old row is blocked, try a nearby row in the same column before switching sides.
            var column = x + prior.OffsetX;
            var previousY = meter.Health.Top + prior.OffsetY;
            width = Math.Min(width, prior.Width);
            if (!pinned && width > MinimumWidth && TrySlot(column, previousY, MinimumWidth, out var shorter))
                return shorter;
            var limit = radius + 10;
            for (var delta = 1; delta <= 12; delta++)
            {
                if (previousY - delta >= sideY - limit && TrySlot(column, previousY - delta, width, out var nearby) ||
                    previousY + delta <= sideY + limit && TrySlot(column, previousY + delta, width, out nearby))
                    return nearby;
            }
        }
        if (TrySlot(x, y, width, out var placed)) return placed;
        if (!pinned && width > 20)
        {
            width = 20;
            if (TrySlot(x, y, width, out placed)) return placed;
        }
        // At an entrance the anchor may already be a full body width inside the map.
        if (Math.Abs(meter.Position.X - x) > 1)
        {
            for (var row = 1; row <= 5; row++)
                if (TrySlot(x, y + row * step, width, out placed) || TrySlot(x, y - row * step, width, out placed))
                    return placed;
        }
        var flank = (int)MathF.Round(radius * .78f) + width / 2 + 2;
        // A vertical queue can put the next unit's reactor directly behind the bar.
        for (var row = 0; row < 5; row++)
        {
            if (TrySlot(x, y - (row + 1) * step, width, out placed)) return placed;
            for (var side = 1; side >= -1; side -= 2)
                if (TrySlot(x + side * flank, sideY - row * step, width, out placed) ||
                    row > 0 && TrySlot(x + side * flank, sideY + row * step, width, out placed)) return placed;
        }
        // A large stationary stack may also fill the first pair of side columns.
        for (var row = 0; row < 6; row++)
        {
            var below = sideY + (int)radius + 4;
            if (TrySlot(x, below + row * step, width, out placed)) return placed;
            for (var side = 1; side >= -1; side -= 2)
            {
                var column = x + side * (flank + width + 2);
                if (TrySlot(column, sideY - row * step, width, out placed) ||
                    row > 0 && TrySlot(column, sideY + row * step, width, out placed)) return placed;
            }
        }
        // Keep a visible local frame even if a clipped viewport has no available slots.
        return Move(meter, x, y, width);

        bool TrySlot(int center, int top, int size, out EnemyMeter candidate)
        {
            candidate = Move(meter, center, top, size);
            return Fits(candidate.Bounds);
        }
    }

    private static EnemyMeter Move(EnemyMeter meter, int center, int top, int width)
    {
        var left = center - width / 2;
        var shield = meter.Shield.IsEmpty ? Rectangle.Empty :
            new Rectangle(left, top - (meter.Health.Top - meter.Shield.Top), width, meter.Shield.Height);
        return meter with { Health = new Rectangle(left, top, width, meter.Health.Height), Shield = shield };
    }
}
