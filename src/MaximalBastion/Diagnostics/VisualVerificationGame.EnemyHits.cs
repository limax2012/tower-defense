using System.Runtime.InteropServices;
using MaximalBastion.Combat;
using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Enemies;
using MaximalBastion.Multiplayer;
using MaximalBastion.Rendering;
using MaximalBastion.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.Diagnostics;

public sealed partial class VisualVerificationGame
{
    private void VerifyEnemyHitPresentation(GameContent content, SpriteFont font,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var samples = AreaReviewFamilies.SelectMany(id => EnemyRoster.RanksFor(id)
            .Select(rank => EnemyRankSample(content, id, rank.ToString()))).ToArray();
        Require(samples.Length == 11, "Hit presentation covers all eleven supported family and rank combinations.", assertions);
        foreach (var sample in samples)
        {
            var checksum = SessionChecksum.Compute(sample.Session, 0);
            var baseline = EnemyHitPixels(sample.Enemy, 0);
            var peak = EnemyHitPixels(sample.Enemy, 1);
            var returned = EnemyHitPixels(sample.Enemy, 0);
            var armor = 0;
            var brightened = 0;
            var recesses = 0;
            var retainedRecesses = 0;
            var darkPixels = 0;
            var retainedDarkPixels = 0;
            var coloredCore = 0;
            var retainedCoreHue = 0;
            var coreRadius = EnemyModelArt.CoreRadius(sample.Enemy) * 1.8f;
            for (var index = 0; index < baseline.Length; index++)
            {
                var before = baseline[index]; var after = peak[index];
                if (before.A < 240) continue;
                if (before.G >= 48 && Math.Abs(before.R - before.G) <= 28 && before.B < before.G + 60)
                {
                    armor++;
                    if (after.R > before.R + 3 && after.G > before.G + 3) brightened++;
                }
                if ((before == ColorPalette.EnemyRecess || before == ColorPalette.EnemyChassis) &&
                    IsUniformEnemyHitMaterial(baseline, index))
                {
                    recesses++;
                    if (before == after) retainedRecesses++;
                }
                if (before.R <= 40 && before.G <= 40 && before.B <= 45)
                {
                    darkPixels++;
                    if (after.R <= 64 && after.G <= 64 && after.B <= 64) retainedDarkPixels++;
                }
                var offset = new Vector2(index % 384 + .5f - 192, index / 384 + .5f - 192);
                if (offset.LengthSquared() <= coreRadius * coreRadius && before.R > before.G * 1.4f && before.B > before.G * 1.2f)
                {
                    coloredCore++;
                    if (after.R > after.G * 1.25f && after.B > after.G * 1.1f) retainedCoreHue++;
                }
            }
            var label = $"{sample.Enemy.Definition.Id} {sample.Enemy.Rank}";
            Require(baseline.SequenceEqual(returned), $"{label}: ending the hit pulse restores the exact baseline pixels.", assertions);
            Require(armor > 20 && brightened >= armor * .25f,
                $"{label}: health damage brightens substantial armor coverage ({brightened}/{armor} opaque armor pixels).", assertions);
            if (recesses > 0)
                Require(retainedRecesses == recesses,
                    $"{label}: solid chassis and recess interiors remain exact ({retainedRecesses}/{recesses} unchanged pixels).", assertions);
            Require(darkPixels > 5 && retainedDarkPixels == darkPixels,
                $"{label}: dark edges retain contrast at the peak ({retainedDarkPixels}/{darkPixels} pixels remain below channel intensity 65).", assertions);
            Require(coloredCore > 3 && retainedCoreHue == coloredCore,
                $"{label}: the reactor retains its magenta hue throughout the pulse.", assertions);
            var native = EnemyHitPixels(sample.Enemy, 0, 1);
            var nativePeak = EnemyHitPixels(sample.Enemy, 1, 1);
            Require(native.Where((color, index) => color != nativePeak[index]).Count() >= 4,
                $"{label}: the hit response remains visible at native gameplay size.", assertions);
            AssertEnemyHitLimbCoverage(sample.Enemy, baseline, peak, assertions);
            Require(checksum == SessionChecksum.Compute(sample.Session, 0),
                $"{label}: material sampling preserves synchronized gameplay state.", assertions);
        }
        scenes.Add(CaptureEnemyHitRoster(samples, font));
        AssertEnemyHitTimeline(content, assertions);
        CaptureEnemyHitLane(content, font, assertions, scenes);
    }

    private static bool IsUniformEnemyHitMaterial(Color[] pixels, int index)
    {
        var x = index % 384; var y = index / 384;
        if (x < 1 || x >= 383 || y < 1 || y >= 383) return false;
        // Uniform interiors exclude antialiased overlaps that happen to match a palette entry.
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
            if (pixels[index + dy * 384 + dx] != pixels[index]) return false;
        return true;
    }

    private Color[] EnemyHitPixels(EnemyInstance enemy, float hit, float scale = 3)
    {
        using var target = new RenderTarget2D(GraphicsDevice, 384, 384, false,
            SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        GraphicsDevice.SetRenderTarget(target);
        GraphicsDevice.Clear(Color.Transparent);
        DrawEnemyHitBody(enemy, new Vector2(192), scale, hit);
        GraphicsDevice.SetRenderTarget(null);
        var pixels = new Color[384 * 384];
        target.GetData(pixels);
        return pixels;
    }

    private void DrawEnemyHitBody(EnemyInstance enemy, Vector2 center, float scale, float hit)
    {
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            null, null, null, Matrix.CreateScale(scale) * Matrix.CreateTranslation(center.X, center.Y, 0));
        EnemyModelArt.Draw(_batch, _primitives, enemy, Vector2.Zero, -MathHelper.PiOver2, .43f, true,
            hit: hit, atRest: true, castShadows: false);
        _batch.End();
    }

    private static void AssertEnemyHitLimbCoverage(EnemyInstance enemy, Color[] baseline, Color[] peak,
        ICollection<string> assertions)
    {
        var slots = EnemyLocomotion.ContactSlots(enemy);
        var label = $"{enemy.Definition.Id} {enemy.Rank}";
        if (slots.Length > 0)
        {
            foreach (var (side, leg) in slots)
            {
                var pose = EnemyLocomotion.RestPose(enemy, Vector2.Zero, -MathHelper.PiOver2, side, leg).Pose;
                var center = (pose.Knee + pose.Foot) * .5f;
                Require(ChangedNear(center, 5) >= 3,
                    $"{label}: exposed leg {side}/{leg} participates in the surface hit response.", assertions);
            }
        }
        else
        {
            var radius = EnemyModelArt.BodyRadius(enemy);
            foreach (var side in new[] { -1, 1 })
            {
                var changed = 0;
                for (var index = 0; index < baseline.Length; index++)
                {
                    var x = (index % 384 + .5f - 192) / 3;
                    if (x * side > radius * .34f && baseline[index].A > 240 && baseline[index] != peak[index]) changed++;
                }
                Require(changed >= 3, $"{label}: the {side} lateral assembly participates in the hit response.", assertions);
            }
        }

        int ChangedNear(Vector2 center, float radius)
        {
            var changed = 0;
            var pixelCenter = new Vector2(192) + center * 3;
            for (var y = Math.Max(0, (int)(pixelCenter.Y - radius * 3)); y < Math.Min(384, pixelCenter.Y + radius * 3); y++)
            for (var x = Math.Max(0, (int)(pixelCenter.X - radius * 3)); x < Math.Min(384, pixelCenter.X + radius * 3); x++)
            {
                var index = y * 384 + x;
                if (baseline[index].A > 240 && baseline[index] != peak[index]) changed++;
            }
            return changed;
        }
    }

    private VisualVerificationScene CaptureEnemyHitRoster(IReadOnlyList<StatusReviewEnemy> samples, SpriteFont font)
    {
        using var target = new RenderTarget2D(GraphicsDevice, 1600, 1290, false,
            SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        GraphicsDevice.SetRenderTarget(target);
        GraphicsDevice.Clear(ColorPalette.Ink);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
        StatusLabel(font, "HEALTH HIT RESPONSE / COMPLETE ROSTER", new Vector2(24, 18), .95f);
        StatusLabel(font, "BASELINE LEFT / PEAK RIGHT / TWO-TIMES DETAIL + NATIVE GAMEPLAY SIZE", new Vector2(24, 58), .61f);
        for (var index = 0; index < samples.Count; index++)
        {
            var x = index % 4 * 400 + 8; var y = 100 + index / 4 * 388;
            _primitives.FillRect(_batch, new Rectangle(x, y, 384, 374), ColorPalette.Panel);
            StatusLabel(font, samples[index].Label, new Vector2(x + 15, y + 12), .63f);
            StatusLabel(font, "BASELINE / 2X", new Vector2(x + 35, y + 233), .5f);
            StatusLabel(font, "PEAK / 2X", new Vector2(x + 228, y + 233), .5f);
            StatusLabel(font, "1X", new Vector2(x + 86, y + 350), .48f);
            StatusLabel(font, "1X", new Vector2(x + 273, y + 350), .48f);
        }
        _batch.End();
        for (var index = 0; index < samples.Count; index++)
        {
            var x = index % 4 * 400 + 8; var y = 100 + index / 4 * 388;
            DrawEnemyHitBody(samples[index].Enemy, new Vector2(x + 96, y + 137), 2, 0);
            DrawEnemyHitBody(samples[index].Enemy, new Vector2(x + 280, y + 137), 2, 1);
            DrawEnemyHitBody(samples[index].Enemy, new Vector2(x + 96, y + 304), 1, 0);
            DrawEnemyHitBody(samples[index].Enemy, new Vector2(x + 280, y + 304), 1, 1);
        }
        GraphicsDevice.SetRenderTarget(null);
        return SaveTierScene(target, "enemy-hit-feedback-roster.png");
    }

    private static void AssertEnemyHitTimeline(GameContent content, ICollection<string> assertions)
    {
        var sample = EnemyRankSample(content, "t1_crawler", "Standard");
        var timeline = new EnemyVisualTimeline();
        timeline.Observe(sample.Session, 0, false);
        sample.Session.DamageResolver.Apply(sample.Enemy, new DamagePayload { Damage = 5, IgnoreShield = true, ArmorPierce = 100 });
        timeline.Observe(sample.Session, .1f, false);
        var peak = timeline.Feedback(sample.Enemy, .125f).HealthHit;
        var full = EnemyModelArt.ApplyHit(ColorPalette.EnemyArmor, peak, reduced: false);
        var quiet = EnemyModelArt.ApplyHit(ColorPalette.EnemyArmor, 1, reduced: true);
        Require(timeline.Feedback(sample.Enemy, .1f).HealthHit == 0 &&
                timeline.Feedback(sample.Enemy, .1125f).HealthHit is > .45f and < .55f &&
                full.G - ColorPalette.EnemyArmor.G is >= 50 and <= 65 && quiet.G < full.G,
            "Armor brightens gradually to a bounded highlight with a lower peak in Reduced Effects.", assertions);
        Require(timeline.Feedback(sample.Enemy, .126f).HealthHit > .95f && timeline.Feedback(sample.Enemy, .23f).HealthHit == 0,
            "Actual health damage produces a brief surface pulse that reaches its peak and expires within 120 ms.", assertions);
        var shielded = EnemyRankSample(content, "t4_aegis", "Standard");
        var shieldTimeline = new EnemyVisualTimeline();
        shieldTimeline.Observe(shielded.Session, 0, false);
        var health = shielded.Enemy.Health;
        shielded.Session.DamageResolver.Apply(shielded.Enemy, new DamagePayload { Damage = 1 });
        shieldTimeline.Observe(shielded.Session, .1f, false);
        var shieldFeedback = shieldTimeline.Feedback(shielded.Enemy, .126f);
        Require(shielded.Enemy.Health == health && shieldFeedback.HealthHit == 0 && shieldFeedback.ShieldImpact > 0 &&
                shieldTimeline.Feedback(shielded.Enemy, .1f).HealthHit == 0,
            "Shield-only damage retains shield impact feedback without triggering a health surface flash.", assertions);
    }

    private void CaptureEnemyHitLane(GameContent content, SpriteFont font,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        var candidates = new List<Vector2>();
        foreach (var region in session.Map.BuildableRegions)
        for (var y = region.Top + 24; y < region.Bottom - 16; y += 24)
        for (var x = region.Left + 24; x < region.Right - 16; x += 24)
            candidates.Add(new Vector2(x, y));
        candidates = candidates.OrderBy(point => Vector2.DistanceSquared(point, new Vector2(460, 340))).ToList();
        foreach (var tower in new[] { "needle_turret", "needle_turret", "arc_relay" })
            Require(candidates.Any(point => session.TryPlaceTower(tower, point)),
                $"Health hit lane places a legal {tower}.", assertions);
        session.CancelPlacement();
        for (var tick = 0; tick < 270; tick++) session.Update(1f / 60);
        for (var index = 0; index < 15; index++)
        {
            session.SpawnEnemy(AreaReviewFamilies[index % 5], 160, .45f, index >= 10 ? "Elite" : "Standard");
            session.Enemies[^1].SetSandboxPathDistance(260 + index * 39, session.Map.Path);
        }
        var ui = new UIManager(font);
        ConfigureUi(ui, content);
        ui.HandleGameplayInput(Pointer(0, 0), session);
        var previousRenderer = _renderer;
        try
        {
            _renderer = new GameRenderer { ReducedEffects = false };
            using (var baseline = RenderScene(ui, GameState.Playing, session)) { }
            foreach (var enemy in session.Enemies)
                session.DamageResolver.Apply(enemy, new DamagePayload { Damage = 5, ArmorPierce = 100, IgnoreShield = true });
            using (var onset = RenderScene(ui, GameState.Playing, session)) { }
            for (var tick = 0; tick < 2; tick++) { session.Update(1f / 60); ui.AdvanceVisualTime(1f / 60); }
            var checksum = SessionChecksum.Compute(session, 0);
            using (var scene = RenderScene(ui, GameState.Playing, session))
            using (var native = DownsampleEnemyLaneScene(scene))
                scenes.Add(SaveTierScene(native, "enemy-hit-feedback-crowded-lane.png"));
            Require(checksum == SessionChecksum.Compute(session, 0),
                "Crowded health hit rendering preserves authoritative state.", assertions);
            if (Environment.GetEnvironmentVariable("MAXIMAL_BASTION_ENEMY_HIT_ANIMATION") != "1") return;
            var ffmpeg = Environment.GetEnvironmentVariable("MAXIMAL_BASTION_FFMPEG") ?? "ffmpeg";
            using var encoder = new ReplayVideoEncoder(ffmpeg, Path.Combine(_outputDirectory, "enemy-hit-feedback-gameplay.mp4"), 1280, 720, 60);
            var pixels = new Color[1280 * 720];
            for (var frame = 0; frame < 240; frame++)
            {
                session.Update(1f / 60); ui.AdvanceVisualTime(1f / 60);
                checksum = SessionChecksum.Compute(session, frame);
                using var scene = RenderScene(ui, GameState.Playing, session);
                using var native = DownsampleEnemyLaneScene(scene);
                Require(checksum == SessionChecksum.Compute(session, frame),
                    $"Health hit gameplay frame {frame}: rendering preserves synchronized state.", assertions);
                native.GetData(pixels);
                encoder.WriteFrame(MemoryMarshal.AsBytes(pixels.AsSpan()));
            }
            encoder.Complete();
        }
        finally { _renderer = previousRenderer; }
    }
}
