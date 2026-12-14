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

    internal static int MeterWidth(EnemyInstance enemy)
    {
        // Each doubling of starting HP adds 2.5 logical pixels. Cap the range for Endless.
        var rankWidth = enemy.IsBoss ? 40 : enemy.IsElite ? 21 : 18;
        var strength = 2.5f * MathF.Log2(enemy.MaxHealth / 64f);
        return rankWidth + (int)MathF.Round(Math.Clamp(strength, -1f, 14f));
    }

    internal static (Rectangle Health, Rectangle Shield) MeterFrames(EnemyInstance enemy,
        Vector2 position, float radius, Rectangle? viewport = null)
    {
        var width = MeterWidth(enemy);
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
    private const float RecenterDelaySeconds = .26f;
    private const float SlideSeconds = .14f;
    private const int MinimumSlideDistance = 8;
    private const int RedirectDistance = 20;

    private readonly record struct Slot(Point Target, float RecenterAfter, Vector2 Visible, float Remaining);

    private readonly List<EnemyMeter> _meters = [];
    private readonly List<Rectangle> _reserved = [];
    private Dictionary<EnemyInstance, Slot> _previous = [];
    private Dictionary<EnemyInstance, Slot> _current = [];
    private float _time;
    private float _elapsed;
    private Rectangle _field;

    internal IReadOnlyList<EnemyMeter> Meters => _meters;

    internal void Begin(Rectangle field, float timeSeconds, float speed = 1f)
    {
        field.Inflate(-2, -1);
        (_previous, _current) = (_current, _previous);
        _current.Clear();
        if (field != _field || timeSeconds + RecenterDelaySeconds < _time) _previous.Clear();
        _elapsed = MathF.Max(0, timeSeconds - _time) / speed;
        _time = timeSeconds;
        _field = field;
        _meters.Clear();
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

    internal void Arrange(EnemyInstance? pinned, bool animate = true)
    {
        // Reserve a destination per meter after the reactor bounds.
        for (var i = 0; i < _meters.Count; i++) _reserved.Add(Rectangle.Empty);
        for (var i = 0; i < _meters.Count; i++)
            if (_meters[i].Owner == pinned) Reserve(i, pinned: true);

        // Keep valid owner-relative positions before displaced neighbors look for openings.
        for (var i = 0; i < _meters.Count; i++)
        {
            var meter = _meters[i];
            if (meter.Owner == pinned || !_previous.TryGetValue(meter.Owner, out var prior)) continue;
            var held = Offset(meter, prior.Target);
            if (Fits(held.Bounds)) Claim(i, held);
        }
        for (var i = 0; i < _meters.Count; i++)
            if (_meters[i].Owner != pinned) Reserve(i, pinned: false);

        // Motion cannot take a neighbor's destination or influence the next frame's layout.
        if (animate && _elapsed < SlideSeconds)
            for (var i = 0; i < _meters.Count; i++) Slide(i);
    }

    private void Reserve(int index, bool pinned)
    {
        var meter = _meters[index];
        var x = meter.Health.Center.X;
        var y = meter.Health.Top;
        if (pinned) y = Math.Max(_field.Top + y - meter.Bounds.Top, y - 6);

        var returning = _previous.TryGetValue(meter.Owner, out var prior);
        var claim = _meters.Count + index;
        var protectedSlot = !_reserved[claim].IsEmpty;
        _reserved[claim] = Rectangle.Empty;
        var held = Offset(meter, prior.Target);
        var desired = Move(meter, x, y);
        var recenterAfter = _time + RecenterDelaySeconds;
        EnemyMeter placed;
        if (protectedSlot || (returning && Fits(held.Bounds)))
        {
            // A brief opening between moving neighbors must not trigger a round trip.
            if (held.Health != desired.Health && Fits(desired.Bounds, prior.Target.X == 0 ? 0 : 5))
                recenterAfter = prior.RecenterAfter;
            placed = _time >= recenterAfter ? desired : held;
        }
        else
        {
            placed = Place(meter, x, y, returning ? prior.Target : null);
        }
        var target = placed.Health.Location - meter.Health.Location;
        _current[meter.Owner] = new(target, recenterAfter, target.ToVector2(), 0);
        _meters[index] = placed;
        Claim(index, placed);
    }

    private void Claim(int index, EnemyMeter meter)
    {
        var padded = meter.Bounds;
        padded.Inflate(1, 1);
        _reserved[_meters.Count + index] = padded;
    }

    private void Slide(int index)
    {
        var meter = _meters[index];
        if (!_previous.TryGetValue(meter.Owner, out var prior)) return;
        var slot = _current[meter.Owner];
        var delta = prior.Visible - slot.Target.ToVector2();
        var distanceSquared = delta.LengthSquared();
        var remaining = prior.Remaining;
        if (remaining <= 0)
        {
            if (distanceSquared < MinimumSlideDistance * MinimumSlideDistance) return;
            remaining = SlideSeconds;
        }
        else if (prior.Target != slot.Target && distanceSquared > RedirectDistance * RedirectDistance)
        {
            remaining = SlideSeconds;
        }
        if (_elapsed >= remaining) return;

        var claim = _meters.Count + index;
        var destination = _reserved[claim];
        _reserved[claim] = Rectangle.Empty;
        // Skip obstructed steps so health and shield never pass over another bar or a reactor.
        for (var left = remaining - _elapsed; left > 0; left -= SlideSeconds / 8)
        {
            var step = delta * (left / remaining);
            var offset = new Point((int)MathF.Round(step.X), (int)MathF.Round(step.Y));
            if (offset == Point.Zero) break;
            var visible = Offset(meter, offset);
            if (!Fits(visible.Bounds)) continue;
            _meters[index] = visible;
            _current[meter.Owner] = slot with { Visible = slot.Target.ToVector2() + step, Remaining = left };
            Claim(index, visible);
            _reserved.Add(destination);
            return;
        }
        _reserved[claim] = destination;
    }

    private bool Fits(Rectangle bounds, int padding = 0)
    {
        if (!_field.Contains(bounds)) return false;
        if (padding > 0) bounds.Inflate(padding, padding);
        foreach (var occupied in _reserved)
            if (bounds.Intersects(occupied)) return false;
        return true;
    }

    private EnemyMeter Place(EnemyMeter meter, int x, int y, Point? prior)
    {
        var radius = EnemyModelArt.BodyRadius(meter.Owner);
        var step = meter.Bounds.Height + 1;
        var sideY = (int)MathF.Round(meter.Position.Y) - 2;
        if (prior is { } offset)
        {
            // Prefer a small step around a blocker to crossing the entire hull.
            var column = x + offset.X;
            var previousY = meter.Health.Top + offset.Y;
            // A crowded stack can force an outer column. Allow steps back from it without drifting farther out.
            var priorY = previousY - sideY;
            var reachSquared = MathF.Max((radius + 14) * (radius + 14), offset.X * offset.X + priorY * priorY);
            for (var d = 1; d <= 16; d++)
            {
                var dx = offset.X < 0 ? d : -d;
                if (Nearby(column, previousY - d, out var next) || Nearby(column, previousY + d, out next) ||
                    Nearby(column + dx, previousY, out next) || Nearby(column - dx, previousY, out next) ||
                    Nearby(column + dx, previousY - d, out next) || Nearby(column + dx, previousY + d, out next) ||
                    Nearby(column - dx, previousY - d, out next) || Nearby(column - dx, previousY + d, out next))
                    return next;
            }

            bool Nearby(int center, int top, out EnemyMeter next)
            {
                next = default;
                var dx = center - x;
                var dy = top - sideY;
                return dx * dx + dy * dy <= reachSquared && TrySlot(center, top, out next);
            }
        }
        if (TrySlot(x, y, out var placed)) return placed;
        // At an entrance the anchor may already be a full body width inside the map.
        if (Math.Abs(meter.Position.X - x) > 1)
        {
            for (var row = 1; row <= 5; row++)
                if (TrySlot(x, y + row * step, out placed) || TrySlot(x, y - row * step, out placed))
                    return placed;
        }
        var width = meter.Health.Width;
        var flank = (int)MathF.Round(radius * .78f) + width / 2 + 2;
        // A vertical queue can put the next unit's reactor directly behind the bar.
        for (var row = 0; row < 5; row++)
        {
            if (TrySlot(x, y - (row + 1) * step, out placed)) return placed;
            for (var side = 1; side >= -1; side -= 2)
                if (TrySlot(x + side * flank, sideY - row * step, out placed) ||
                    row > 0 && TrySlot(x + side * flank, sideY + row * step, out placed)) return placed;
        }
        // A large stationary stack may also fill the first pair of side columns.
        for (var row = 0; row < 6; row++)
        {
            var below = sideY + (int)radius + 4;
            if (TrySlot(x, below + row * step, out placed)) return placed;
            for (var side = 1; side >= -1; side -= 2)
            {
                var column = x + side * (flank + width + 2);
                if (TrySlot(column, sideY - row * step, out placed) ||
                    row > 0 && TrySlot(column, sideY + row * step, out placed)) return placed;
            }
        }
        // Keep a visible local frame even if a clipped viewport has no available slots.
        return Move(meter, x, y);

        bool TrySlot(int center, int top, out EnemyMeter candidate)
        {
            candidate = Move(meter, center, top);
            return Fits(candidate.Bounds);
        }
    }

    private static EnemyMeter Move(EnemyMeter meter, int center, int top) =>
        Offset(meter, new Point(center - meter.Health.Center.X, top - meter.Health.Top));

    private static EnemyMeter Offset(EnemyMeter meter, Point offset)
    {
        var health = meter.Health;
        var shield = meter.Shield;
        health.Offset(offset);
        if (!shield.IsEmpty) shield.Offset(offset);
        return meter with { Health = health, Shield = shield };
    }
}
