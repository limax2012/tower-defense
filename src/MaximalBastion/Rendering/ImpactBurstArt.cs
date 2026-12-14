using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.Rendering;

/// <summary>Contact flashes, fragmented pressure and weapon-specific impact materials.</summary>
public static class ImpactBurstArt
{
    public static void DrawArea(SpriteBatch batch, PrimitiveRenderer p, string towerId, Vector2 position,
        Color accent, float radius, float progress, bool reducedEffects, int stage)
    {
        var fade = MathHelper.Clamp(progress, 0, 1);
        if (fade <= 0 || radius <= 0) return;
        var phase = Seed(position);
        var frost = towerId == "frost_spire";
        var fire = towerId == "ember_coil";
        var mortar = towerId == "siege_mortar";
        var hot = fire ? ColorPalette.EmberCore : Color.Lerp(accent, ColorPalette.Paper, .82f);
        var light = Light(frost ? ColorPalette.FrostAura : accent);
        var flash = fade * fade * fade;
        var spread = radius * (1 - .52f * flash);
        var power = .78f + .055f * stage;

        // An initial flash breaks into drifting pockets of light with clear gaps between them.
        if (!reducedEffects)
        {
            p.Glow(batch, position, radius, light, flash * power * (mortar ? 1f : .76f));
            p.Glow(batch, position, radius * .46f, Light(hot), flash * .64f);
            var pockets = mortar ? 6 : fire ? 5 : 3;
            for (var i = 0; i < pockets; i++)
            {
                var v = Variation(i * 3, phase);
                var radial = Axis(phase + i * 2.399963f);
                var at = position + radial * spread * (.2f + .32f * v);
                var size = radius * (.19f + .14f * v);
                if (fire) at.Y -= radius * .12f * (1 - fade);
                var heat = fade * power * (mortar || fire ? .77f : .42f);
                p.EnergyEnvelope(batch, at, size, light, phase + i * 17 - fade * 3, heat, fire ? 7 : 6);
                p.Glow(batch, at, size, light, heat * .92f);
            }
        }

        var count = reducedEffects ? 5 : (mortar ? 9 : 6) + stage;
        var width = Math.Clamp(radius * .087f, 1.6f, 4.5f) * (.5f + .58f * fade) * power;
        var strength = fade * (1.6f - .6f * fade);
        for (var i = 0; i < count; i++)
        {
            var v = Variation(i * 3, phase);
            var angle = phase + i * 2.399963f + .38f * v;
            var ray = Axis(angle);
            var end = spread * (.61f + .36f * v);
            var start = end * (1 - fade * (frost ? .78f : .68f));
            var thickness = width * (.64f + .6f * Variation(i * 5, phase));
            if (frost)
            {
                Flare(batch, p, position, angle, start, end, thickness, accent, hot, strength);
                if (!reducedEffects)
                {
                    var hinge = position + ray * (start + (end - start) * .45f);
                    var twig = (end - start) * .4f;
                    p.LightShard(batch, hinge + Axis(angle + .8f) * twig * .5f,
                        twig, thickness * .5f, angle + .8f, hot * strength);
                }
            }
            else if (fire)
            {
                var tip = position + ray * end;
                var root = position + ray * start + Vector2.UnitY * (end - start) * .32f;
                var trail = tip - root;
                Flare(batch, p, root, MathF.Atan2(trail.Y, trail.X), 0, trail.Length(),
                    thickness * 1.15f, ColorPalette.EmberFlame, hot, strength);
                if (!reducedEffects)
                {
                    p.Glow(batch, root + trail * .6f, thickness * 2, light, strength * .8f);
                    p.LightShard(batch, tip, thickness * 1.2f, thickness * .54f, angle, hot * strength);
                }
            }
            else
            {
                Flare(batch, p, position, angle, start, end, thickness * 1.35f, accent, hot, strength);
                if (reducedEffects) continue;
                if (mortar)
                {
                    var at = position + ray * end;
                    p.Glow(batch, at - ray * thickness, thickness * 2.1f, light, strength * .63f);
                    if (i % 2 == 0)
                        p.LightShard(batch, at - ray * thickness, thickness * 1.7f, thickness * .55f,
                            angle + MathHelper.PiOver2, hot * strength);
                }
                else
                    p.ArmorPlate(batch, position + ray * end, thickness * 1.4f, thickness,
                        angle + fade * 4, accent * strength);
            }
        }
        Flare(batch, p, position, phase, -radius * .37f, radius * .37f,
            width * 2, accent, hot, fade * fade);
    }

    public static void DrawDetonation(SpriteBatch batch, PrimitiveRenderer p, Vector2 position,
        Vector2 direction, Color accent, float radius, float progress, bool reducedEffects,
        int stage = 1, int texture = 5, float opacity = 1)
    {
        var fade = MathHelper.Clamp(progress, 0, 1);
        if (fade <= 0) return;
        var age = 1 - fade;
        var extent = MathF.Max(4, radius);
        var expansion = 1 - MathF.Pow(fade, 3);
        var phase = Seed(position);
        var angle = direction.LengthSquared() > .0001f ? MathF.Atan2(direction.Y, direction.X) : phase;
        var hot = Color.Lerp(accent, ColorPalette.Paper, .78f);
        accent *= opacity;
        hot *= opacity;
        var flash = fade * fade;
        var body = fade * (.72f + .28f * fade);
        var lobes = reducedEffects ? 3 : 4 + stage / 2;
        var filledTexture = texture == 2 ? 7 : 6;

        // Overlapping density pockets give the burst an irregular, open silhouette.
        for (var index = 0; index < lobes; index++)
        {
            var radial = Axis(angle + index * 2.399963f);
            var variation = Variation(index, phase);
            var at = position + radial * extent * (.15f + expansion * (.23f + variation * .19f));
            var size = extent * (.22f + variation * .14f) * (.70f + expansion * .30f);
            p.EnergyEnvelope(batch, at, MathF.Max(3.5f, size), accent,
                phase + index * 17 + age * 3, body * (reducedEffects ? .78f : 1.10f), filledTexture);
            p.Glow(batch, at - radial * size * .13f, MathF.Max(4, size * 1.3f),
                accent, body * .50f);
        }
        p.Glow(batch, position, MathF.Max(5, extent * (.29f + expansion * .10f)), accent, flash * .65f);
        p.Glow(batch, position, MathF.Max(3, extent * .17f), hot, flash * .78f);

        var count = reducedEffects ? 4 + stage : 7 + stage * 2;
        for (var index = 0; index < count; index++)
        {
            var variation = Variation(index + 8, phase);
            var radial = Axis(angle + index * 2.399963f + variation * .37f);
            var distance = extent * (.20f + expansion * (.34f + variation * .46f));
            var length = MathF.Min(distance, (2 + extent * (.045f + variation * .07f)) * (.45f + fade * .55f));
            var at = position + radial * distance;
            var tail = at - radial * length;
            var width = MathF.Max(.7f, (extent * .025f + .45f) * (.65f + variation * .55f));
            p.Line(batch, tail, at, accent * (fade * (.65f + variation * .30f)), width);
            p.Line(batch, Vector2.Lerp(tail, at, .55f), at, hot * (fade * .9f), MathF.Max(.55f, width * .45f));
            if (!reducedEffects && index % 3 == 0)
                p.Glow(batch, at, width * 3.8f, accent, fade * .5f);
        }
        var coreSize = MathF.Max(1.4f, extent * .075f) * flash;
        var coreAxis = Axis(angle + .4f);
        p.Line(batch, position - coreAxis * coreSize, position + coreAxis * coreSize * .75f,
            hot * flash, MathF.Max(.7f, coreSize * .65f));
    }

    internal static float ContactReach(string towerId, int stage) => towerId switch
    {
        "watchtower" => 31 + stage * 6,
        "breaker_cannon" => 26 + stage * 4,
        "prism_beam" => 27 + stage * 3,
        "arc_relay" => 19 + stage * 3,
        "ember_coil" => 23 + stage * 3,
        _ => 21 + stage * 2
    };

    public static void DrawContact(SpriteBatch batch, PrimitiveRenderer p, string towerId,
        Vector2 position, Vector2 direction, Color accent, float radius, float progress,
        float time, bool reducedEffects, int stage)
    {
        var fade = MathHelper.Clamp(progress, 0, 1);
        if (fade <= 0) return;
        var directed = direction.LengthSquared() > .0001f;
        var angle = directed ? MathF.Atan2(direction.Y, direction.X) : -.65f;
        var hot = Color.Lerp(accent, ColorPalette.Paper, .84f);
        var flash = fade * fade * (3 - 2 * fade);
        var spark = 1 - (1 - fade) * (1 - fade);
        var extent = Math.Clamp(radius, 3.5f, 14);
        var reach = ContactReach(towerId, stage);
        var distance = (reach + extent * .5f) * (1 - .34f * fade * fade) * (reducedEffects ? .62f : 1);
        var width = (2.15f + .38f * stage) * (.56f + .44f * fade);

        // Only the hot spot and ejected armor follow a moving splash recipient.
        if (!reducedEffects)
        {
            var spill = directed ? reach * .66f + extent : extent * 1.5f;
            p.Glow(batch, position, spill, Light(accent), flash * .84f);
            p.Glow(batch, position, extent + 3, Light(hot), flash * .65f);
        }
        p.DrawPolygon(batch, position, (2 + extent * .26f) * spark, 4, false, hot * spark, angle);
        if (!directed && towerId != "breaker_cannon") return;

        switch (towerId)
        {
            case "needle_turret":
            case "watchtower":
            {
                var lance = towerId == "watchtower";
                Flare(batch, p, position, angle, -distance * (lance ? .58f : .32f), distance,
                    width * (lance ? 1.55f : 1), accent, hot, spark);
                if (lance)
                    Flare(batch, p, position, angle + MathHelper.PiOver2, -distance * .38f, distance * .38f,
                        width, accent, hot, flash);
                var count = reducedEffects ? 2 : lance ? 6 : 3;
                for (var i = 0; i < count; i++)
                {
                    var v = Variation(i * 3, angle);
                    var ray = angle + (i % 2 == 0 ? 1 : -1) * (.23f + v * (lance ? .6f : 1.1f));
                    var end = distance * (.55f + .39f * Variation(i * 5, angle));
                    var length = end * (.2f + .58f * fade);
                    p.LightShard(batch, position + Axis(ray) * (end - length * .5f), length,
                        width * .55f, ray, (i % 2 == 0 ? hot : accent) * spark);
                }
                break;
            }
            case "shard_fan":
            case "breaker_cannon":
            {
                var breaker = towerId == "breaker_cannon";
                var count = reducedEffects ? 3 : breaker ? (directed ? 6 + stage : 5) : 4;
                for (var i = 0; i < count; i++)
                {
                    var v = Variation(i * 3, angle);
                    var ray = angle + i * 2.399963f + v * .44f;
                    var end = distance * (.69f + .31f * v);
                    var start = end * (1 - (directed ? .86f : .42f) * fade);
                    var thickness = width * (breaker && directed ? 1.38f : 1.12f) * (.68f + v * .6f);
                    Flare(batch, p, position, ray, start, end, thickness, accent, hot, spark);
                    if (breaker && !reducedEffects && i % 2 == 0)
                    {
                        var at = position + Axis(ray) * end;
                        p.ArmorPlate(batch, at, thickness * 1.45f, thickness, ray + 4 * fade, accent * spark);
                        p.Glow(batch, at, thickness * 2.5f, Light(accent), spark * .86f);
                    }
                }
                break;
            }
            case "ember_coil":
                for (var i = 0; i < (reducedEffects ? 3 : 5 + stage); i++)
                {
                    var v = Variation(i * 3, angle);
                    var ray = angle + (v - .5f) * 3.9f;
                    var end = distance * (.58f + .42f * Variation(i * 5, angle));
                    var origin = position - Vector2.UnitY * (1 - fade) * (1 - fade) * 11;
                    if (!reducedEffects && i % 2 == 0)
                        p.EnergyEnvelope(batch, origin + Axis(ray) * end * .54f, width * 3.4f,
                            Light(ColorPalette.EmberFlame), ray + fade * 2, spark * .88f, 7);
                    Flare(batch, p, origin, ray, end * (1 - fade), end, width * 1.25f,
                        ColorPalette.EmberFlame, ColorPalette.EmberCore, spark);
                }
                break;
            case "arc_relay":
                for (var i = 0; i < (reducedEffects ? 2 : 2 + (stage + 1) / 2); i++)
                {
                    var ray = angle + i * 2.399963f;
                    var radial = Axis(ray);
                    var cross = new Vector2(-radial.Y, radial.X);
                    var length = distance * (.68f + .32f * Variation(i * 4, angle));
                    var kink = cross * length * (reducedEffects ? .12f : .15f + .07f * MathF.Sin(time * 48 + i));
                    var a = position + radial * length * .49f + kink;
                    var b = position + radial * length * .55f - kink * .4f;
                    var end = position + radial * length;
                    p.Line(batch, position, a, accent * spark, width * 1.18f);
                    p.Line(batch, a, b, accent * spark, width);
                    p.Line(batch, b, end, accent * spark, width * .78f);
                    p.Line(batch, position, a, hot * spark, width * .58f);
                    p.Line(batch, a, b, hot * spark, width * .49f);
                    p.Line(batch, b, end, hot * spark, width * .38f);
                    if (!reducedEffects)
                        p.Line(batch, a, a + radial * length * .25f + kink, hot * spark, .8f);
                }
                break;
            case "prism_beam":
                var cut = angle + MathHelper.PiOver2;
                Flare(batch, p, position, cut, -distance, distance, width * 1.75f, accent, hot, spark);
                if (!reducedEffects)
                {
                    Flare(batch, p, position, cut - .43f, -distance * .67f, distance * .67f,
                        width * .95f, accent, hot, spark);
                    for (var i = 0; i < 4; i++)
                    {
                        var ray = angle + (i % 2 == 0 ? 1 : -1) * (.68f + i * .16f);
                        var at = position + Axis(ray) * distance * (.53f + .1f * i);
                        p.LightShard(batch, at, width * 2.5f, width, cut, (i < 2 ? hot : accent) * spark);
                    }
                }
                break;
        }
    }

    // With premultiplied alpha, light adds to the hull underneath without painting over its seams.
    private static Color Light(Color color) => ColorPalette.WithAlpha(color, 0);

    private static void Flare(SpriteBatch batch, PrimitiveRenderer p, Vector2 origin, float angle,
        float start, float end, float width, Color accent, Color hot, float strength)
    {
        var axis = Axis(angle);
        var length = end - start;
        var center = origin + axis * ((start + end) * .5f);
        p.LightShard(batch, center, length, width, angle, accent * strength);
        p.LightShard(batch, center, length * .82f, width * .46f, angle, hot * strength);
    }

    private static Vector2 Axis(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));
    private static float Seed(Vector2 position) => position.X * .037f + position.Y * .053f;
    private static float Variation(int index, float phase) => .5f + .5f * MathF.Sin(index * 5.713f + phase);
}
