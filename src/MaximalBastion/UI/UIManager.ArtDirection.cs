using System.Globalization;
using MaximalBastion.Data;
using MaximalBastion.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.UI;

public sealed partial class UIManager
{
    private static float AchievementProgressFraction(string progress)
    {
        var values = progress.Split('/');
        return values.Length == 2 &&
               double.TryParse(values[0], NumberStyles.Number, CultureInfo.CurrentCulture, out var current) &&
               double.TryParse(values[1], NumberStyles.Number, CultureInfo.CurrentCulture, out var target) && target > 0
            ? (float)Math.Clamp(current / target, 0, 1)
            : 0;
    }

    private static void DrawAchievementProgress(SpriteBatch b, PrimitiveRenderer p, Rectangle rail, float progress, Color accent)
    {
        p.FillRect(b, rail, ColorPalette.Metal);
        if (progress > 0)
            p.FillRect(b, new Rectangle(rail.X, rail.Y, Math.Max(2, (int)(rail.Width * progress)), rail.Height), accent * .8f);
    }

    private static void DrawCompletionInsignia(SpriteBatch b, PrimitiveRenderer p, Vector2 center, float size, bool complete, Color accent,
        bool showPending = true)
    {
        const float rotation = -MathHelper.PiOver2;
        p.DrawPolygon(b, center + new Vector2(0, 2), size, 6, false, ColorPalette.Canvas, rotation);
        p.DrawPolygon(b, center, size, 6, false, complete ? ColorPalette.Surface(accent, .14f) : ColorPalette.PanelAlt, rotation);
        p.DrawPolygonOutline(b, center, size, 6, false, complete ? accent * .75f : ColorPalette.CardOutline, rotation, 1);
        if (complete)
        {
            p.Line(b, center + new Vector2(-.42f, 0) * size, center + new Vector2(-.08f, .3f) * size, accent, 2);
            p.Line(b, center + new Vector2(-.08f, .3f) * size, center + new Vector2(.46f, -.35f) * size, accent, 2);
        }
        else if (showPending)
            p.DrawPolygonOutline(b, center, size * .34f, 4, false, ColorPalette.Muted * .6f, 0, 1);
    }

    private static void DrawMedal(SpriteBatch b, PrimitiveRenderer p, Vector2 center, string id, bool earned)
    {
        var rim = earned ? ColorPalette.Gold : ColorPalette.CardOutline;
        var mark = earned ? ColorPalette.AmberText : ColorPalette.Muted;
        var turn = -MathHelper.PiOver2;
        p.DrawPolygon(b, center, 19, 6, false, ColorPalette.Canvas, turn);
        p.DrawPolygonOutline(b, center, 19, 6, false, rim, turn, 2);
        void Stroke(float x, float y, float endX, float endY) =>
            p.Line(b, center + new Vector2(x, y), center + new Vector2(endX, endY), mark, 2);
        void Contact(float x, float y) => p.Circle(b, center + new Vector2(x, y), 2.5f, mark);
        switch (id)
        {
            case "plate_ace":
            case "forge_fed":
                NightGridArt.Tower(b, p, center, 12, id == "plate_ace" ? "pulse_plate" : "charge_forge",
                    groundEffects: false, lights: earned, opacity: earned ? 1 : .76f);
                break;
            case "protocol_chain":
            case "allied_hold":
                p.Ring(b, center + new Vector2(-4, 2), 6, mark);
                p.Ring(b, center + new Vector2(4, -2), 6, mark);
                break;
            case "lean_grid":
            case "minimal_grid":
            case "specialist":
            case "full_spectrum":
                var cells = id switch { "lean_grid" => 3, "minimal_grid" => 2, "specialist" => 4, _ => 8 };
                for (var i = 0; i < cells; i++)
                {
                    var a = turn + i * MathHelper.TwoPi / cells;
                    Contact(8 * MathF.Cos(a), 8 * MathF.Sin(a));
                }
                Contact(0, 0);
                break;
            case "early_command":
            case "rapid_response":
                p.Ring(b, center, 10, mark);
                Stroke(0, -6, 0, 0);
                Stroke(0, 0, 5, 2);
                break;
            case "war_chest":
                for (var y = -5; y <= 5; y += 5) Stroke(-7, y, 7, y);
                break;
            case "deep_endless":
            case "endless_75":
            case "century_hold":
                var rows = id switch { "deep_endless" => 1, "endless_75" => 2, _ => 3 };
                for (var i = 0; i < rows; i++)
                {
                    var y = (1 - rows + i * 2) * 3;
                    Stroke(-8, y + 3, 0, y - 3);
                    Stroke(0, y - 3, 8, y + 3);
                }
                break;
            case "apex_line":
            case "mastery":
            case "bastion_mastery":
                p.DrawPolygonOutline(b, center, 10, 3, false, mark, turn, 2);
                Contact(0, 0);
                break;
            case "tactical_triad":
                Contact(0, -7);
                Contact(-7, 5);
                Contact(7, 5);
                break;
            case "no_retreat":
                Stroke(-8, -8, 8, -8);
                Stroke(0, -4, 0, 10);
                Stroke(-7, 3, 0, -4);
                Stroke(0, -4, 7, 3);
                break;
            case "bare_metal":
                p.DrawRect(b, new Rectangle((int)center.X - 8, (int)center.Y - 8, 16, 16), mark, 2);
                Stroke(-4, 4, 4, -4);
                break;
            case "pure_defense":
                p.DrawPolygonOutline(b, center, 10, 4, false, mark, 0, 2);
                Contact(0, 0);
                break;
            case "last_stand":
                Stroke(0, -8, 0, 2);
                Contact(0, 8);
                break;
            default:
                Stroke(-8, -7, 8, -7);
                Stroke(-8, -7, -8, 3);
                Stroke(8, -7, 8, 3);
                Stroke(-8, 3, 0, 10);
                Stroke(0, 10, 8, 3);
                if (id.Contains("bastion", StringComparison.Ordinal)) Contact(0, 0);
                break;
        }
        if (earned)
            DrawCompletionInsignia(b, p, center + new Vector2(14, 10), 9, true, ColorPalette.Green);
    }

    private static void DrawResultDistrict(SpriteBatch b, PrimitiveRenderer p, GameSession session, Rectangle bounds, bool victory)
    {
        var map = session.Map.Definition;
        var colors = ColorPalette.Environment(map.PathVisual.Style);
        var outcome = victory ? ColorPalette.Green : ColorPalette.Coral;
        var width = Math.Max(1, map.LogicalSize.Width);
        var height = Math.Max(1, map.LogicalSize.Height);
        Vector2 Project(Vector2 point) => new(bounds.Left + point.X / width * bounds.Width,
            bounds.Top + point.Y / height * bounds.Height);
        p.Glow(b, bounds.Center.ToVector2(), bounds.Width * .57f, colors.Accent, .15f);
        foreach (var region in map.BuildableRegions)
        {
            var topLeft = Project(new Vector2(region.X, region.Y));
            var bottomRight = Project(new Vector2(region.X + region.Width, region.Y + region.Height));
            var deck = new Rectangle((int)topLeft.X, (int)topLeft.Y,
                Math.Max(1, (int)(bottomRight.X - topLeft.X)), Math.Max(1, (int)(bottomRight.Y - topLeft.Y)));
            p.FillRect(b, deck, colors.Structure * .65f);
            p.Line(b, topLeft, new Vector2(bottomRight.X, topLeft.Y), colors.Edge * .42f);
        }
        for (var i = 1; i < map.Path.Count; i++)
        {
            var start = Project(map.Path[i - 1].ToVector2());
            var end = Project(map.Path[i].ToVector2());
            p.Line(b, start, end, ColorPalette.Canvas, 7);
            p.Line(b, start, end, colors.Accent * .67f, 2);
        }
        foreach (var tower in session.Towers)
        {
            var at = Project(tower.Position);
            var accent = NightGridArt.TowerAccent(tower.Definition.Id);
            p.DrawPolygon(b, at, 5, 6, false, ColorPalette.Canvas, MathHelper.PiOver2);
            p.DrawPolygon(b, at, 3.5f, 6, false, accent, MathHelper.PiOver2);
            if (tower.IsApex) p.Circle(b, at, 1.5f, ColorPalette.Paper);
        }
        if (map.Path.Count == 0) return;
        var entry = Project(map.Path[0].ToVector2());
        var goal = Project(map.Path[^1].ToVector2());
        p.Circle(b, entry, 3, colors.Accent);
        p.Glow(b, goal, 25, outcome, .55f);
        DrawCompletionInsignia(b, p, goal, 10, victory, outcome, showPending: false);
        if (!victory)
        {
            p.Line(b, goal + new Vector2(-3, -3), goal + new Vector2(3, 3), outcome, 2);
            p.Line(b, goal + new Vector2(-3, 3), goal + new Vector2(3, -3), outcome, 2);
        }
    }

    private static void DrawOutcomeEmblem(SpriteBatch b, PrimitiveRenderer p, Vector2 center, string district, bool victory)
    {
        var accent = victory ? ColorPalette.Green : ColorPalette.Coral;
        p.Glow(b, center, 78, accent, .28f);
        p.DrawPolygon(b, center, 44, 6, false, ColorPalette.Canvas, MathHelper.PiOver2);
        p.DrawPolygonOutline(b, center, 44, 6, false, accent * .55f, MathHelper.PiOver2, 1);
        p.DrawPolygonOutline(b, center, 38, 6, false, accent, MathHelper.PiOver2, 2);
        if (victory)
        {
            MapEnvironmentRenderer.Emblem(b, p, center, district, 17);
        }
        else
        {
            foreach (var side in new[] { -1, 1 })
            {
                var foot = center + new Vector2(side * 17, 16);
                var shoulder = center + new Vector2(side * 17, -16);
                p.Line(b, foot, shoulder, ColorPalette.Muted, 5);
                p.Line(b, shoulder, shoulder - Vector2.UnitX * (side * 9), ColorPalette.Muted, 5);
                p.Line(b, foot, foot - Vector2.UnitX * (side * 9), ColorPalette.Muted, 5);
            }
            var bend = center + new Vector2(-5, -1);
            p.Line(b, center + new Vector2(5, -19), bend, accent, 3);
            p.Line(b, bend, center * 2 - bend, accent, 3);
            p.Line(b, center * 2 - bend, center + new Vector2(-5, 19), accent, 3);
        }
        p.Line(b, center + new Vector2(-74, 0), center + new Vector2(-49, 0), accent * .55f);
        p.Line(b, center + new Vector2(49, 0), center + new Vector2(74, 0), accent * .55f);
    }
}
