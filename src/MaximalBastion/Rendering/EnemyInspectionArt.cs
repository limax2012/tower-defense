using MaximalBastion.Enemies;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.Rendering;

/// <summary>Shared plate details for the inspected unit and its Intel rows.</summary>
internal static class EnemyInspectionArt
{
    internal static void Draw(SpriteBatch batch, PrimitiveRenderer p, GameSession session, EnemyInstance enemy,
        Vector2 position, float radius)
    {
        var states = EnemyConditionPresentation.Compose(enemy);
        if (states.Has(EnemyCondition.Burn))
            Mark(batch, p, EnemyCondition.Burn, position + new Vector2(-radius * .72f, -radius * .42f), ColorPalette.Burn);
        if (states.Has(EnemyCondition.Slow))
            Mark(batch, p, EnemyCondition.Slow, position + new Vector2(0, radius * .82f), ColorPalette.Slow);
        if (states.Has(EnemyCondition.ArmorBreak))
            Mark(batch, p, EnemyCondition.ArmorBreak, position + new Vector2(radius * .67f, radius * .38f), ColorPalette.ArmorBreak);
        if (states.Has(EnemyCondition.Exposed))
            Mark(batch, p, EnemyCondition.Exposed, position,
                EnemyConditionPresentation.ExposeAccent(session, enemy), EnemyModelArt.CoreRadius(enemy) + 1);
        var range = EnemySignalArt.SupportRangeRadius(session, enemy);
        if (range <= 0) return;
        var accent = EnemySignalGlyphRenderer.Accent(enemy.SignalRole);
        for (var i = 0; i < 12; i++)
        {
            var angle = MathHelper.TwoPi * i / 12;
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            var rim = enemy.Position + direction * range;
            p.Line(batch, rim - direction * 5, rim, ColorPalette.Ink, 3);
            p.Line(batch, rim - direction * 5, rim, accent, 1.5f);
        }
    }

    internal static void Mark(SpriteBatch batch, PrimitiveRenderer p, EnemyCondition condition,
        Vector2 center, Color color, float extent = 4)
    {
        void Stroke(float x, float y, float u, float v)
        {
            var a = center + new Vector2(x, y);
            var b = center + new Vector2(u, v);
            p.Line(batch, a, b, ColorPalette.Ink, 3);
            p.Line(batch, a, b, color, 1.5f);
        }

        switch (condition)
        {
            case EnemyCondition.Burn:
                Stroke(-2, 2, 0, -2);
                Stroke(1, 3, 3, 0);
                Stroke(1, -3, 2, -5);
                break;
            case EnemyCondition.Slow:
                Stroke(-6, -1, -4, 1);
                Stroke(-2, 2, 2, 2);
                Stroke(4, 1, 6, -1);
                break;
            case EnemyCondition.ArmorBreak:
                Stroke(2, -5, -2, 0);
                Stroke(-2, 0, 2, 0);
                Stroke(2, 0, -2, 5);
                break;
            case EnemyCondition.Exposed:
                for (var sign = -1; sign <= 1; sign += 2)
                {
                    Stroke(-2, sign * (extent - 2), 0, sign * extent);
                    Stroke(0, sign * extent, 2, sign * (extent - 2));
                    Stroke(sign * (extent - 1), 0, sign * (extent + 2), 0);
                }
                break;
            case EnemyCondition.Stun:
                Stroke(-4, -4, 0, 0);
                Stroke(4, -4, 0, 0);
                Stroke(0, 0, 0, 4);
                break;
            case EnemyCondition.Regeneration:
                Stroke(-4, 0, 4, 0);
                Stroke(0, -4, 0, 4);
                break;
            case EnemyCondition.Acceleration:
                Stroke(-4, 2, 0, -2);
                Stroke(0, -2, 4, 2);
                break;
        }
    }
}
