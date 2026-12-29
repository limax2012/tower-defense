using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.Rendering;

/// <summary>Contact flashes, weapon-specific fragments and area detonations.</summary>
public static class ImpactBurstArt
{
    // The pulse shares the fragments' depth so the recipient catches the light.
    internal static void DrawBlastLight(SpriteBatch batch, PrimitiveRenderer p, string towerId, Vector2 position,
        Color accent, float radius, float progress)
    {
        if (progress <= 0 || radius <= 0) return;
        var age = 1 - MathHelper.Clamp(progress, 0, 1);
        var extent = radius * MathHelper.Lerp(.83f, 1, Spread(age));
        var light = towerId == "ember_coil" ? ColorPalette.EmberFlame : accent;
        var power = towerId switch
        {
            "frost_spire" => .60f,
            "siege_mortar" => .54f,
            "breaker_cannon" => .76f,
            _ => .66f
        };
        p.Glow(batch, position, extent, light, power * Illumination(age, .10f, .82f));
    }

    public static void DrawArea(SpriteBatch batch, PrimitiveRenderer p, string towerId, Vector2 position,
        Color accent, float radius, float progress, bool reducedEffects, int stage, Vector2? impactPoint = null)
    {
        if (progress <= 0 || radius <= 0) return;
        var age = 1 - MathHelper.Clamp(progress, 0, 1);
        var fire = towerId == "ember_coil";
        var mortar = towerId == "siege_mortar";
        var breaker = towerId == "breaker_cannon";
        // The mortar wave stays at the landing point while the separate contact flash follows the armor.
        var origin = impactPoint ?? position;
        if (mortar) position = origin;
        var hot = Highlight(accent, fire);
        var strike = new Strike(batch, p, position, accent, hot, age, reducedEffects, stage);
        var phase = Seed(origin);
        if (!reducedEffects)
            DrawBlastLight(batch, p, towerId, position, accent, radius, progress);
        if (towerId == "frost_spire")
        {
            strike.ColdFront(radius, phase);
            return;
        }

        var size = Math.Clamp(radius * .105f, 1.65f, 5.4f) * (.84f + stage * .05f);
        var flash = Flash(age, .10f, reducedEffects ? .30f : .47f);
        if (mortar && !reducedEffects)
        {
            strike.Concussion(radius, phase);
            strike.PressureWave(radius, phase, size);
        }
        if (fire && !reducedEffects)
            strike.Ignite(radius, phase, .10f);
        if (breaker)
            strike.KineticWave(radius, phase);
        if (flash > 0)
        {
            if (breaker)
            {
                // The shell shears the plating at the origin of the pressure front.
                var cut = MathF.Min(radius * .94f, 22);
                strike.Glint(position, phase, cut * 1.90f, 4 + size * .55f, flash);
                strike.Glint(position, phase + 1.21f, cut * 1.53f, 3 + size * .45f, flash * .90f);
            }
            p.ArmorPolygon(batch, position, size * 1.65f, 6, hot * (.60f * flash), phase);
        }
        if (breaker) return;
        for (var i = 0; i < 3; i++)
        {
            var ray = Axis(phase + i * 2.13f);
            var burn = Cutoff(age, .72f + i * .07f, .29f);
            if (burn <= 0) continue;
            var from = position + ray * (1 + age * 3);
            p.Line(batch, from, from + ray * size * 1.22f, accent * (burn * .74f), 1.3f);
        }

        var count = reducedEffects ? 6 : (mortar ? 10 : 7) + stage;
        for (var i = 0; i < count; i++)
        {
            var v = Variation(i, phase);
            var angle = fire ? CinderAngle(phase, i, count) : phase + i * 2.399963f + .34f * v;
            var ray = Axis(angle);
            var life = .56f + .42f * Variation((fire ? 3 * i : i) + 13, phase);
            var strength = Cutoff(age, life, .25f) * (mortar ? .76f : 1);
            if (strength <= 0) continue;

            // A fragment keeps its shape in flight. Vary the exit speed and travel distance
            // independently, leaving room for the rotating outer edge inside the damage area.
            var travel = age / life;
            var distance = MathHelper.Lerp(.16f + v * .08f, .72f + .16f * Variation(i + 5, phase),
                travel * (1.45f - .45f * travel));
            var center = position + ray * (radius * distance);
            var width = size * (.64f + .52f * v);
            var spin = (i % 2 == 0 ? 1 : -1) * (1.8f + 3.7f * Variation(i + 7, phase));
            var tilt = angle + (reducedEffects ? 0 : age * spin);

            if (fire)
            {
                strike.Cinder(center, ray, travel, width * .76f, strength);
            }
            else if (mortar && i % 3 == 0)
                strike.Plate(center, tilt, width, strength);
            else
            {
                var length = width * (1.05f + v);
                strike.Streak(center - ray * length, center, width * .43f, strength);
            }
        }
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
        float time, bool reducedEffects, int stage, int pelletCount = 1)
    {
        if (progress <= 0) return;
        var age = 1 - MathHelper.Clamp(progress, 0, 1);
        var directed = direction.LengthSquared() > .0001f;
        var angle = directed ? MathF.Atan2(direction.Y, direction.X) : -.65f;
        var hot = Highlight(accent, towerId == "ember_coil");
        var strike = new Strike(batch, p, position, accent, hot, age, reducedEffects, stage);
        if (towerId == "shard_fan")
        {
            strike.ShardContact(angle, radius, pelletCount);
            return;
        }
        if (towerId == "frost_spire")
        {
            strike.FrostContact(radius);
            return;
        }
        var reach = ContactReach(towerId, stage) * (reducedEffects ? .76f : 1);
        var width = 1.65f + .4f * stage;

        // Effects age on the emitting tick. At 60 Hz the first 2x sample can already
        // be 33 ms into a 120 ms contact. Leave the core bright through that sample.
        // Keep a 24 ms onset across the different contact and beam lifetimes.
        var rise = towerId switch
        {
            "arc_relay" => .125f,
            "prism_beam" => .16f,
            _ => directed ? .20f : .10f
        };
        var flash = Flash(age, rise, .72f);
        if (!reducedEffects && directed)
        {
            strike.ContactLight(towerId, angle, rise);
            if (towerId == "ember_coil")
                strike.Ignite(reach, Seed(position), rise);
        }
        var core = Flash(age, rise, .78f) * (towerId == "watchtower" ? .48f : 1);
        if (core > 0)
        {
            p.ArmorPolygon(batch, position, 1.4f + radius * .32f, 6, accent * (.80f * core), angle);
            p.ArmorPolygon(batch, position, 1 + radius * .22f, 6, hot * (.86f * core), angle);
        }

        // Only the struck hull sheds chips.
        if (towerId == "breaker_cannon")
        {
            strike.HullChips(angle, radius);
            return;
        }
        if (!directed) return;
        switch (towerId)
        {
            case "needle_turret":
                // Let the fine dart glint outlast its glow for the second 2x frame.
                strike.Pierce(angle, reach, width, Flash(age, rise, .84f), lance: false);
                break;
            case "watchtower":
                strike.Pierce(angle, reach, width, Flash(age, rise, .93f), lance: true);
                break;
            case "ember_coil":
                strike.ScatterCinders(angle, reach, width, flash);
                break;
            case "arc_relay":
                strike.Discharge(angle, reach, TowerAttackArt.ArcWidth(stage), time);
                break;
            case "prism_beam":
                strike.Refract(angle, reach, width, flash);
                break;
        }
    }

    private readonly record struct Strike(SpriteBatch Batch, PrimitiveRenderer P, Vector2 Origin,
        Color Accent, Color Hot, float Age, bool Reduced, int Stage)
    {
        public void ContactLight(string id, float angle, float rise)
        {
            // Longitudinal reflections follow the incoming shot. Prism splits across it.
            var (along, across, power) = id switch
            {
                "needle_turret" => (43f, 33f, .57f),
                "watchtower" => (48f, 34f, .37f),
                "breaker_cannon" => (43f, 37f, .62f),
                "ember_coil" => (42f, 37f, .67f),
                "arc_relay" => (36f, 34f, .56f),
                "prism_beam" => (30f, 38f, .44f),
                _ => (28f, 28f, .45f)
            };
            var extent = new Vector2(along, across) * (.97f + .025f * Stage) * MathHelper.Lerp(.88f, 1, Spread(Age));
            // The hot leading flash stays distinct from the persistent red Burn cloud.
            var light = id == "ember_coil" ? Color.Lerp(Accent, ColorPalette.EmberCore, .38f) : Accent;
            P.Glow(Batch, Origin, extent, light, power * Illumination(Age, rise), angle);
        }

        public void ShardContact(float angle, float radius, int pellets)
        {
            var cuts = Math.Clamp(pellets, 1, 8);
            var heat = MathF.Log2(cuts) / 3;
            var flash = Flash(Age, .18f, .87f);
            var size = (2.2f + radius * .27f) * (.86f + heat * .47f);
            if (!Reduced)
            {
                var glow = 24 + Stage + heat * 9;
                P.Glow(Batch, Origin, glow, Accent, Illumination(Age, .18f) * (.51f + heat * .26f));
                P.Glow(Batch, Origin, size * 2.6f, Hot, flash * (.33f + heat * .28f));
            }
            if (flash <= 0) return;
            var core = Color.Lerp(Hot, ColorPalette.EmberCore, heat);
            if (cuts > 1)
            {
                // Space the cuts across the armor. Only the incoming direction seeds their
                // variation, so they follow a moving target without sliding on its hull.
                var forward = Axis(angle);
                var across = new Vector2(-forward.Y, forward.X);
                var span = MathF.Min(radius + 1, (cuts - 1) * 2.1f);
                var phase = angle * 9.7f;
                for (var i = 0; i < cuts; i++)
                {
                    var offset = 2f * i / (cuts - 1) - 1;
                    var along = Variation(i * 4, phase) - .5f;
                    var at = Origin + across * (offset * span) + forward * (along * size);
                    var tilt = angle + (i % 2 == 0 ? 1 : -1) * (.13f + .35f * Variation(i * 3, phase));
                    var length = size * (1.70f + .87f * Variation(i * 7, phase));
                    var width = (3.4f - .18f * cuts) * (.84f + .32f * Variation(i * 2, phase));
                    P.LightShard(Batch, at, length, width, tilt, Accent * flash);
                    P.LightShard(Batch, at, length * .85f, width * .50f, tilt, core * flash);
                }
                return;
            }
            P.LightShard(Batch, Origin, size * 2.6f, size * 1.6f, angle, Accent * flash);
            P.LightShard(Batch, Origin, size * 1.7f, size, angle, core * flash);
            var axis = Axis(angle) * size;
            P.Line(Batch, Origin - axis, Origin + axis, core * flash, 1 + heat);
        }

        public void Ignite(float radius, float phase, float rise)
        {
            var flame = Flash(Age, rise, .76f);
            if (flame <= 0) return;
            var heat = Color.Lerp(ColorPalette.EmberFlame, ColorPalette.EmberShot, Age);
            for (var i = 0; i < 4; i++)
            {
                var v = Variation(i * 4, phase);
                var ray = Axis(CinderAngle(phase, i, 4));
                var at = Origin + ray * (radius * (.09f + Age * (.44f + v * .15f)));
                P.EnergyEnvelope(Batch, at, radius * (.30f + .13f * v), heat,
                    phase + i * 17, flame * .42f, 7);
            }
            P.Glow(Batch, Origin, radius * .36f, ColorPalette.EmberCore, flame * .66f);
        }

        public void Concussion(float radius, float phase)
        {
            // Dust rolls out behind the pressure front, opening up the center as it dissipates.
            var cloud = Flash(Age, .22f, .74f);
            if (cloud <= 0) return;
            var expansion = 1 - (1 - Age) * (1 - Age);
            for (var i = 0; i < 5; i++)
            {
                var v = Variation(i * 4, phase);
                var ray = Axis(phase + i * 2.399963f);
                var distance = radius * (.12f + expansion * (.29f + .15f * v));
                var size = radius * (.32f + .10f * v) * (.82f + .18f * expansion);
                P.EnergyEnvelope(Batch, Origin + ray * distance, size, Accent,
                    phase + i * 17, cloud * .46f, 6);
            }
        }

        public void PressureWave(float radius, float phase, float size)
        {
            // Staggered, beveled shock fronts break apart as the casing comes through.
            var wave = .43f * Flash(Age, .10f, .51f);
            if (wave <= 0) return;
            for (var i = 0; i < 6; i++)
            {
                var angle = phase + i * MathHelper.Pi / 3 + .32f * Variation(i, phase);
                var direction = Axis(angle);
                var side = new Vector2(-direction.Y, direction.X);
                var distance = radius * (.22f + 1.27f * Age) * (.8f + .2f * Variation(i * 4, phase));
                var center = Origin + direction * distance;
                var half = side * (distance * (.24f + .18f * Variation(i * 3, phase)));
                P.ArmorLine(Batch, center - half, center + half, Accent * wave, size * .88f);
                var rim = center + direction * (size * .32f);
                P.ArmorLine(Batch, rim - half, rim + half, Hot * wave, size * .38f);
            }
        }

        public void Glint(Vector2 center, float angle, float length, float width, float strength)
        {
            P.LightShard(Batch, center, length, width, angle, Accent * (.72f * strength));
            P.LightShard(Batch, center, length * .82f, width * .44f, angle, Hot * (.78f * strength));
        }

        public void Pierce(float angle, float reach, float width, float flash, bool lance)
        {
            var forward = Axis(angle);
            if (flash > 0)
            {
                // Center the dart's flash on the recipient. Only the lance projects through it.
                if (lance)
                {
                    var exit = Origin + forward * (reach * (.22f + .44f * Age));
                    if (!Reduced)
                        P.Glow(Batch, exit, new Vector2(reach * .66f, reach * .32f), Accent, flash * .27f, angle);
                    Glint(exit, angle, reach * 1.48f, width * 1.35f, flash * .52f);
                    Glint(Origin, angle + MathHelper.PiOver2, reach * (.74f + .32f * Age), width, flash * .54f);
                }
                else
                    Glint(Origin + forward * (reach * .18f * Age), angle, reach * 1.44f, width * 1.45f, flash);
            }

            var count = Reduced ? 2 : lance ? 6 : 3;
            for (var i = 0; i < count; i++)
            {
                var v = Variation(i * 4, angle);
                var strength = Cutoff(Age, .62f + .35f * Variation(i * 3 + 1, angle), .30f);
                if (strength <= 0) continue;
                var slope = .12f + v * (lance ? .52f : 1.12f);
                var ray = Axis(angle + (i % 2 == 0 ? slope : -slope));
                var tip = Origin + ray * (reach * (.24f + Age * (.52f + .42f * v)));
                var length = reach * (lance ? .30f : .24f) * (.7f + Variation(i * 3, angle) * .6f);
                P.Line(Batch, tip - ray * length, tip, (i % 2 == 0 ? Hot : Accent) * ((lance ? .66f : .80f) * strength),
                    width * (lance ? .50f : .55f));
            }
        }

        public void ScatterCinders(float angle, float reach, float width, float flash)
        {
            var count = Reduced ? 3 : 5 + Stage;
            for (var i = 0; i < count; i++)
            {
                var v = Variation(i * 3, angle);
                var life = .60f + .39f * Variation(i * 4 + 5, angle);
                var strength = Cutoff(Age, life, .28f);
                if (strength <= 0) continue;
                var along = Age / life;
                var heading = CinderAngle(angle, i, count);
                var ray = Axis(heading);
                var center = Origin + ray * (reach * (.29f + along * (.45f + .33f * v)));
                var size = width * (.88f + v * .58f) * 1.14f;
                // With the flame suppressed, short sparks mark ignition through the Burn cloud.
                if (flash > 0 && Reduced)
                {
                    var length = reach * (.46f + .22f * v) * (1 - .64f * along);
                    Glint(center - ray * (length * .5f), heading, length, size, flash);
                }
                Cinder(center, ray, along, size, strength);
            }
        }

        public void Discharge(float angle, float reach, float width, float time)
        {
            // Leave gaps between forks so a chain's connecting filament stays visible.
            var jolt = TowerAttackArt.ArcJolt(time, Reduced);
            var count = Reduced ? 2 : 3;
            for (var i = 0; i < count; i++)
            {
                var strength = Cutoff(Age, .72f + .24f * Variation(i * 4, angle), .30f);
                if (strength <= 0) continue;
                strength *= .86f - .29f * Age;
                var snap = TowerAttackArt.ArcNoise(jolt, i + 73);
                var ray = Axis(angle + i * MathHelper.TwoPi / count + .82f + .47f * snap);
                var bolt = ray * (reach * (.64f + .14f * TowerAttackArt.ArcNoise(jolt / 2, i + 81)));
                var kink = new Vector2(-bolt.Y, bolt.X) * MathF.CopySign(.17f, snap);
                var a = Origin + bolt * .48f + kink;
                var b = Origin + bolt * .55f - kink * .44f;
                if (!Reduced)
                    P.Glow(Batch, a, width * 3, Accent, strength * .24f);
                Streak(Origin, a, width * .83f, strength);
                Streak(a, b, width * .70f, strength);
                Streak(b, Origin + bolt, width * .50f, strength);
            }
        }

        public void Refract(float angle, float reach, float width, float flash)
        {
            var cut = angle + MathHelper.PiOver2;
            var side = Axis(cut);
            if (flash > 0)
            {
                Glint(Origin, cut, reach * 2, width * 1.96f, flash);
                if (!Reduced)
                    Glint(Origin, cut + .65f, reach, width * .92f, flash * .82f);
            }
            var forward = Axis(angle);
            for (var i = 0; i < (Reduced ? 2 : 4); i++)
            {
                var strength = Cutoff(Age, .94f - i * .10f, .28f);
                if (strength <= 0) continue;
                var sign = i % 2 == 0 ? 1 : -1;
                var offset = side * (sign * reach * (.21f + Age * (i < 2 ? .71f : .42f)));
                var at = Origin + offset + forward * ((i < 2 ? 1 : -1) * (2 + 10 * Age));
                var length = width * (i < 2 ? 3.8f : 2.7f);
                if (!Reduced && i < 2)
                    P.Glow(Batch, at, length * 1.45f, Accent, strength * .40f);
                Glint(at, cut, length, width, strength);
            }
        }

        public void FrostContact(float radius)
        {
            var flash = Flash(Age, .13f, .92f);
            if (flash <= 0) return;
            var ice = 2.65f + radius * .29f;
            var charge = ColorPalette.FrostCharge;
            var core = Color.Lerp(charge, ColorPalette.FrostHighlight, .68f);
            // The core compresses into a brief lateral flare as it releases the mist.
            var width = ice * (2.7f + 3.5f * Spread(Age));
            if (!Reduced)
                P.Glow(Batch, Origin, new Vector2(width * .76f, ice * 1.8f), charge, .45f * flash, -.19f);
            P.ArmorPolygon(Batch, Origin, ice * (1 - .65f * Age), 6, charge * flash, Age * .7f);
            P.LightShard(Batch, Origin, width, ice * (1.42f - Age), -.19f, charge * flash);
            P.LightShard(Batch, Origin, width * .74f, ice * .46f, -.19f, core * flash);
            P.LightShard(Batch, Origin, ice * (3.1f - 1.6f * Age), ice * .82f,
                MathHelper.PiOver2 - .19f, core * (.92f * flash));
        }

        public void ColdFront(float radius, float phase)
        {
            var mist = Flash(Age, .14f, .96f);
            if (mist <= 0) return;
            var expansion = 1 - MathF.Pow(1 - Age, 3);
            var reach = radius * (.30f + .70f * expansion);
            var color = Color.Lerp(ColorPalette.FrostCharge, Accent, .24f + Age * .65f);
            P.EnergyEnvelope(Batch, Origin, reach, color, phase, mist * (Reduced ? .52f : .62f),
                PrimitiveRenderer.ColdMist);
        }

        public void KineticWave(float radius, float phase)
        {
            var strength = Cutoff(Age, .86f, .41f);
            if (strength <= 0) return;
            var remaining = MathF.Max(0, 1 - Age / .77f);
            var front = radius * (1 - .80f * remaining * remaining);
            P.BreakerWave(Batch, Origin, front, phase, Accent * (strength * (Reduced ? .71f : .83f)));
        }

        public void HullChips(float angle, float radius)
        {
            var travel = 1 - (1 - Age) * (1 - Age);
            for (var i = 0; i < (Reduced ? 1 : 2); i++)
            {
                var v = Variation(i * 5, angle);
                var strength = Cutoff(Age, .84f + .14f * v, .34f);
                if (strength <= 0) continue;
                var sign = i == 0 ? 1 : -1;
                var heading = angle + i * 2.57f - (.38f + v * .52f);
                var at = Origin + Axis(heading) * ((20 + radius * .55f) * (.29f + .71f * travel));
                var size = (i == 0 ? 6.6f : 4.5f) * (.94f + Stage * .05f);
                var tilt = heading + (Reduced ? 0 : sign * Age * (1.42f + v * 1.36f));
                P.ArmorFragment(Batch, at, size * 2.25f, size * 1.93f, tilt, (Stage + i) % 3, Hot * strength);
            }
        }

        public void Plate(Vector2 center, float angle, float size, float strength)
        {
            var edge = Axis(angle);
            var lip = center + new Vector2(-edge.Y, edge.X) * (size * .43f);
            var bevel = edge * (size * .68f);
            if (!Reduced)
                P.Glow(Batch, lip, size * 1.9f, Accent, strength * .32f);
            P.ArmorPlate(Batch, center, size * 1.7f, size, angle, Color.Lerp(ColorPalette.Metal, Accent, .63f) * strength);
            P.ArmorLine(Batch, lip - bevel, lip + bevel, Hot * strength, MathF.Max(1, size * .30f));
        }

        public void Cinder(Vector2 center, Vector2 ray, float travel, float size, float strength)
        {
            var angle = MathF.Atan2(ray.Y, ray.X);
            var heat = Color.Lerp(ColorPalette.EmberCore, ColorPalette.EmberFlame, travel);
            if (!Reduced)
                P.Glow(Batch, center, size * 2.15f, ColorPalette.EmberFlame, strength * .34f);
            P.LightShard(Batch, center - ray * (size * .58f), size * 2.36f, size, angle, ColorPalette.EmberShot * strength);
            P.ArmorPolygon(Batch, center, size * .48f, 3, heat * strength, angle);
        }

        public void Streak(Vector2 start, Vector2 end, float width, float strength)
        {
            P.Line(Batch, start, end, Accent * (.78f * strength), width);
            P.Line(Batch, start, end, Hot * (.72f * strength), MathF.Max(.85f, width * .44f));
        }
    }

    private static Color Highlight(Color accent, bool fire) => fire
        ? ColorPalette.EmberCore
        : Color.Lerp(accent, ColorPalette.Paper, .36f);

    private static float Spread(float age)
    {
        var remaining = MathF.Max(0, 1 - age / .45f);
        return 1 - remaining * remaining;
    }

    // A brief peak bridges the first two display samples, including fast-forward.
    private static float Illumination(float age, float rise, float end = 1) =>
        MathHelper.SmoothStep(0, 1, age / (rise * .65f)) * Cutoff(age, end, end - rise * 1.9f);

    private static float Flash(float age, float rise, float end) =>
        MathHelper.SmoothStep(0, 1, age / rise) * Cutoff(age, end, end - rise);

    private static float Cutoff(float age, float end, float duration) =>
        MathHelper.SmoothStep(0, 1, (end - age) / duration);

    private static Vector2 Axis(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));
    private static float CinderAngle(float phase, int index, int count) =>
        phase + (index + .30f * Variation(index * 4, phase)) * MathHelper.TwoPi / count;
    private static float Seed(Vector2 position) => position.X * .037f + position.Y * .053f;
    private static float Variation(int index, float phase) => .5f + .5f * MathF.Sin(index * 5.713f + phase);
}
