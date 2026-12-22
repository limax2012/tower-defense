using MaximalBastion.Combat;
using MaximalBastion.Data;
using MaximalBastion.Effects;
using MaximalBastion.Enemies;
using MaximalBastion.Multiplayer;
using MaximalBastion.Rendering;
using MaximalBastion.Towers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.Diagnostics;

public sealed partial class VisualVerificationGame
{
    private void AssertAttackImpactCoverage(GameContent content, SpriteFont font, SpriteFont display,
        ICollection<string> assertions, ICollection<VisualVerificationScene> scenes)
    {
        var previousReduced = _renderer.ReducedEffects;
        var damaging = content.Towers.Values.Where(tower => tower.Behavior != "aura").ToArray();
        var areaBranches = new[] { "frost_spire", "ember_coil", "breaker_cannon", "siege_mortar" };
        try
        {
            foreach (var reduced in new[] { false, true })
            {
                _renderer.ReducedEffects = reduced;
                var mode = reduced ? "reduced" : "full";
                foreach (var definition in damaging)
                {
                    var fixtures = Enumerable.Range(1, 4).Select(stage =>
                        CreateImpactBurstFixture(content, definition.Id, stage, assertions)).ToArray();
                    foreach (var fixture in fixtures) AssertLiveImpact(fixture, assertions);
                    scenes.Add(CaptureBurstPhases(fixtures, font, $"{definition.DisplayName.ToUpperInvariant()} / CONTACT TIERS",
                        $"attack-impact-{definition.Id}-{mode}.png", assertions));
                }
                foreach (var id in areaBranches)
                {
                    var fixtures = new[] { 3, 4 }.Select(stage =>
                        CreateImpactBurstFixture(content, id, stage, assertions, specializationIndex: 1)).ToArray();
                    foreach (var fixture in fixtures) AssertLiveImpact(fixture, assertions);
                    scenes.Add(CaptureBurstPhases(fixtures, font, $"{content.Towers[id].DisplayName.ToUpperInvariant()} / ALTERNATE BRANCH",
                        $"attack-impact-{id}-alternate-{mode}.png", assertions));
                }
            }

            foreach (var id in areaBranches)
            for (var stage = 1; stage <= 4; stage++)
            for (var branch = 0; branch < (stage >= 3 ? 2 : 1); branch++)
                AssertAuthoredSplashRecipients(content, id, stage, branch, assertions);
            AssertChainImpactEndpoints(content, assertions);
            AssertImpactLightFalloff(assertions);
            AssertSplashRasterCoverage(content, assertions);
            AssertCarrierImpactVisibility(content, assertions, scenes);
            foreach (var speed in new[] { 1, 2 })
                scenes.Add(CaptureImpactCadence(content, damaging, font, speed, assertions));

            foreach (var radius in new[] { 6f, 12f })
            {
                var previous = 0f;
                for (var stage = 1; stage <= 4; stage++)
                {
                    var current = TowerAttackArt.ContactRadius(radius, Math.Min(stage, 3), stage == 4);
                    Require(current > previous && current <= 14,
                        $"Contact radius {radius:0}: stage {stage} grows visibly while remaining within a compact fourteen-pixel radius.", assertions);
                    previous = current;
                }
            }
        }
        finally { _renderer.ReducedEffects = previousReduced; }
    }

    private void AssertImpactLightFalloff(ICollection<string> assertions)
    {
        const int size = 192;
        var center = new Vector2(size / 2f);
        var pixels = new Color[size * size];
        using var target = new RenderTarget2D(GraphicsDevice, size, size, false,
            SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        foreach (var radius in new[] { 14.4f, 28f, 58.5f, 83.1f })
        foreach (var age in new[] { .10f, .25f, .45f, .70f })
        {
            GraphicsDevice.SetRenderTarget(target);
            GraphicsDevice.Clear(Color.Transparent);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
            ImpactBurstArt.DrawBlastLight(_batch, _primitives, "frost_spire", center, Color.White, radius, 1 - age);
            _batch.End();
            GraphicsDevice.SetRenderTarget(null);
            target.GetData(pixels);
            var peak = pixels[size / 2 * size + size / 2].A;
            var quarter = pixels[size / 2 * size + size / 2 + (int)(radius * .25f)].A;
            var half = pixels[size / 2 * size + size / 2 + (int)(radius * .5f)].A;
            var outside = 0;
            for (var i = 0; i < pixels.Length; i++)
            {
                var point = new Vector2(i % size + .5f, i / size + .5f);
                if (Vector2.DistanceSquared(point, center) >= radius * radius)
                    outside = Math.Max(outside, Math.Max(pixels[i].A, pixels[i].R));
            }
            if (age <= .45f)
                Require(peak >= 75 && quarter >= peak * .36f && half >= peak * .12f,
                    $"Splash light at radius {radius} and age {age} remains visible beyond the core (peak {peak}, quarter {quarter}, halfway {half}).", assertions);
            Require(peak is > 3 and < 180 && quarter <= peak * .68f && half <= peak * .30f && outside == 0,
                $"Splash light at radius {radius} and age {age} thins rapidly within its area (peak {peak}, quarter {quarter}, halfway {half}, outside {outside}).", assertions);
        }
    }

    private VisualVerificationScene CaptureImpactCadence(GameContent content, TowerDefinition[] weapons,
        SpriteFont font, int speed, ICollection<string> assertions)
    {
        const float step = DeterministicSessionRunner.FixedStepSeconds;
        const int width = 172, height = 128, gap = 6, left = 164, top = 78, frames = 4;
        var beacon = CreateImpactBurstFixture(content, "signal_beacon", 3, assertions, awaitContact: false).Session;
        beacon.SetSpeed(speed);
        var emittedAttack = false;
        for (var tick = 0; tick < 30; tick++)
        {
            beacon.Update(step);
            emittedAttack |= beacon.Projectiles.Projectiles.Count > 0 ||
                             beacon.Effects.Effects.Any(effect => effect.Purpose == EffectPurpose.Combat);
        }
        Require(!emittedAttack, $"Signal Beacon at {speed}x stays support-only with a live enemy nearby.", assertions);

        var previousRenderer = _renderer;
        var contactRegion = new Rectangle(width / 2 - 20, height / 2 - 20, 40, 40);
        using var cell = new RenderTarget2D(GraphicsDevice, width, height, false,
            SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        using var board = new RenderTarget2D(GraphicsDevice, left + frames * 2 * (width + gap), top + weapons.Length * (height + gap),
            false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        try
        {
            GraphicsDevice.SetRenderTarget(board);
            GraphicsDevice.Clear(ColorPalette.Canvas);
            _batch.Begin();
            MechanicalReviewLabel(font, $"TIER 3 / {speed}X SPEED / CONSECUTIVE FRAMES AT 60 FPS", new Vector2(18, 12), .86f);
            for (var column = 0; column < frames * 2; column++)
                MechanicalReviewLabel(font, $"{(column < frames ? "FULL" : "REDUCED")} / +{column % frames}F",
                    new Vector2(left + column * (width + gap), 50), .58f);
            for (var row = 0; row < weapons.Length; row++)
                MechanicalReviewLabel(font, weapons[row].DisplayName, new Vector2(18, top + row * (height + gap) + 54), .62f);
            _batch.End();
            GraphicsDevice.SetRenderTarget(null);

            foreach (var reduced in new[] { false, true })
            {
                var needle = DirectLight("needle_turret", reduced);
                var ember = DirectLight("ember_coil", reduced);
                Require(ember >= needle * .55f && ember >= (reduced ? 4 : 18),
                    $"Tier 1 Ember remains visible through Burn at {speed}x with {(reduced ? "reduced" : "full")} effects (Ember {ember:F1}, Needle {needle:F1}).", assertions);
                CheckShardVolley(reduced);
                CheckArcStrike(reduced);
            }
            for (var row = 0; row < weapons.Length; row++)
            {
                var id = weapons[row].Id;
                var (session, hit, focus) = FirstHit(id, 3);
                var renderers = new[] { new GameRenderer(), new GameRenderer { ReducedEffects = true } };
                for (var frame = 0; frame < frames; frame++)
                {
                    if (frame > 0) session.Update(step);
                    var checksum = SessionChecksum.Compute(session, frame);
                    for (var mode = 0; mode < renderers.Length; mode++)
                    {
                        _renderer = renderers[mode];
                        var baseline = frame < 2 ? RenderAttackOcclusionCell(cell, session, focus, false) : null;
                        var impact = RenderAttackOcclusionCell(cell, session, focus, true);
                        if (baseline is not null)
                        {
                            var changed = NativeAttackChanges(baseline, impact, width, contactRegion);
                            Require(_renderer.LastEnemyContactCount == 1 && changed > 3,
                                $"{id} at {speed}x has a visible hit on frame {frame} with {(mode == 0 ? "full" : "reduced")} effects.", assertions);
                            var white = NewWhiteCoverage(baseline, impact, contactRegion);
                            Require(white < (id == "watchtower" ? .05f : .02f),
                                $"{id} at {speed}x limits near-white highlights on frame {frame} (mode {mode}, {white:P1} of the target).", assertions);
                            if (mode == 0 && hit.Kind != EffectKind.Splash)
                            {
                                var reflected = Math.Min(LaneLight(baseline, impact, -15), LaneLight(baseline, impact, 15));
                                Require(reflected >= 8,
                                    $"{id} at {speed}x lights both sides of the hull on frame {frame} (lift {reflected:F1}).", assertions);
                            }
                            if (frame == 0)
                            {
                                // Sample both sides off the firing axis, clear of the Brute's armor and meters.
                                var offset = hit.Kind == EffectKind.Splash ? Math.Max(24, (int)hit.Radius) : 30;
                                var spill = Math.Min(LaneLight(baseline, impact, -offset), LaneLight(baseline, impact, offset));
                                Require(spill < (mode == 0 && hit.Kind != EffectKind.Splash ? 12 : 4),
                                    $"{id} at {speed}x avoids a broad wash around the hit (mode {mode}, lift {spill:F1}).", assertions);
                                var edge = offset + 20;
                                var outside = Math.Max(LaneLight(baseline, impact, -edge), LaneLight(baseline, impact, edge));
                                Require(outside < 2, $"{id} at {speed}x leaves the lane clear at {edge} pixels (mode {mode}, lift {outside:F1}).", assertions);
                                var lift = BodyLight(baseline, impact);
                                Require(lift >= (mode == 0 ? 20 : 8) && lift < 100,
                                    $"{id} at {speed}x brightens the target at contact (mode {mode}, lift {lift:F1}).", assertions);
                            }
                            if (id == "watchtower" && speed == 2 && frame == 1 && mode == 0)
                            {
                                var reflection = BodyLight(baseline, impact);
                                Require(reflection >= 10,
                                    $"Watchtower retains a readable reflection on the second 2x frame (lift {reflection:F1}).", assertions);
                            }
                            if (id == "breaker_cannon" && speed == 2 && frame == 1 && mode == 0)
                            {
                                var core = contactRegion;
                                var inset = 20 - (int)(hit.Radius * .35f);
                                core.Inflate(-inset, -inset);
                                Require(changed - NativeAttackChanges(baseline, impact, width, core) > 3,
                                    "Breaker pressure spreads beyond the puncture after the first 2x flash.", assertions);
                            }
                        }
                        GraphicsDevice.SetRenderTarget(board);
                        _batch.Begin();
                        _batch.Draw(cell, new Vector2(left + (mode * frames + frame) * (width + gap), top + row * (height + gap)), Color.White);
                        _batch.End();
                        GraphicsDevice.SetRenderTarget(null);
                    }
                    Require(SessionChecksum.Compute(session, frame) == checksum,
                        $"{id} at {speed}x preserves the combat checksum across both renders of frame {frame}.", assertions);
                }
            }
            return SaveTierScene(board, $"attack-impact-cadence-{speed}x.png");
        }
        finally { _renderer = previousRenderer; }

        (GameSession Session, EffectInstance Hit, Vector2 Focus) FirstHit(string id, int stage, bool chain = false)
        {
            var session = CreateImpactBurstFixture(content, id, stage, assertions, awaitContact: false).Session;
            if (chain)
            {
                Require(session.SpawnSandboxTargets("t3_brute", 1, 20, "Standard", true),
                    $"{id} has a second recipient within chaining range.", assertions);
                session.Enemies[1].SetSandboxPathDistance(session.Enemies[0].DistanceAlongPath - 84, session.Map.Path);
            }
            session.SetSpeed(speed);
            // Contact can occur on either simulation step of a double-speed frame.
            EffectInstance? hit = null;
            var contactTicks = 0;
            void ObserveContact(GameSession current)
            {
                hit ??= current.Effects.Effects.FirstOrDefault(effect => effect.Appearance.TowerId == id &&
                    effect.Purpose == EffectPurpose.Combat && effect.Kind is EffectKind.Impact or EffectKind.Splash or EffectKind.Beam);
                if (hit is not null) contactTicks++;
            }
            for (var frame = 0; frame < 120 && hit is null; frame++) session.Update(step, ObserveContact);
            Require(hit?.TargetEnemy is not null && contactTicks >= 1 && contactTicks <= speed &&
                    session.Effects.Effects.Contains(hit) && MathF.Abs(hit.Duration - hit.Remaining - contactTicks * step) < .0001f,
                $"{id} at {speed}x reaches a live recipient on the first displayable contact frame.", assertions);
            return (session, hit!, PresentationFrame.Create(session, 0).EffectTargetPosition(hit!));
        }

        void CheckArcStrike(bool reduced)
        {
            var (session, hit, _) = FirstHit("arc_relay", 1, chain: true);
            for (var tick = (int)MathF.Round((hit.Duration - hit.Remaining) / step); tick < 8; tick++)
                session.StepFixed();
            var beams = session.Effects.Effects.Where(e => e.Kind == EffectKind.Beam).ToArray();
            Require(beams.Length == 2 && beams[1].SourceEnemy == beams[0].TargetEnemy,
                $"Arc Relay at {speed}x retains the strike and its chain through tick eight.", assertions);
            _renderer = new GameRenderer { ReducedEffects = reduced };
            var frame = PresentationFrame.Create(session, 0);
            foreach (var beam in beams)
            {
                // Measure the channel halfway between recipients, clear of both contact flashes.
                var middle = Vector2.Lerp(frame.EffectSourcePosition(beam), frame.EffectTargetPosition(beam), .5f);
                var baseline = RenderAttackOcclusionCell(cell, session, middle, false);
                var lift = BodyLight(baseline, RenderAttackOcclusionCell(cell, session, middle, true));
                Require(lift >= 8,
                    $"Arc Relay at {speed}x keeps its {(beam.SourceEnemy is null ? "strike" : "chain")} bright at 133 ms with {(reduced ? "reduced" : "full")} effects (lift {lift:F1}).", assertions);
            }
        }

        void CheckShardVolley(bool reduced)
        {
            var (session, hit, focus) = FirstHit("shard_fan", 4);
            var pellets = session.Effects.Effects.Where(e => e.Kind == EffectKind.Impact &&
                e.Appearance.TowerId == "shard_fan" && e.TargetEnemy == hit.TargetEnemy &&
                e.Remaining == hit.Remaining).ToArray();
            Require(pellets.Length > 1, "A single enemy receives several Shard Fan pellets together.", assertions);
            _renderer = new GameRenderer { ReducedEffects = reduced };
            var baseline = RenderAttackOcclusionCell(cell, session, focus, false);
            var volley = RenderAttackOcclusionCell(cell, session, focus, true);
            Require(_renderer.LastEnemyContactCount == 1, "The volley makes one contact on the hull.", assertions);
            // Isolate one pellet without changing the damage or hit reaction on the enemy.
            foreach (var pellet in pellets.Skip(1)) pellet.Remaining = 0;
            var single = RenderAttackOcclusionCell(cell, session, focus, true);
            var singleLift = BodyLight(baseline, single);
            var volleyLift = BodyLight(baseline, volley);
            Require(singleLift > 1 && volleyLift > singleLift * 1.2f,
                $"Shard Fan at {speed}x concentrates heat on one target with {(reduced ? "reduced" : "full")} effects (one pellet {singleLift:F1}, volley {volleyLift:F1}).", assertions);
        }

        float DirectLight(string id, bool reduced)
        {
            var (session, _, focus) = FirstHit(id, 1);
            _renderer = new GameRenderer { ReducedEffects = reduced };
            var baseline = RenderAttackOcclusionCell(cell, session, focus, false);
            if (id == "ember_coil")
                Require(session.Enemies[0].StatusEffects.IsBurning && _renderer.LastEnemyAuraRegionCount == 1,
                    $"Tier 1 Ember's baseline includes its Burn cloud at {speed}x.", assertions);
            return BodyLight(baseline, RenderAttackOcclusionCell(cell, session, focus, true));
        }

        static float NewWhiteCoverage(Color[] before, Color[] after, Rectangle region)
        {
            static bool IsWhite(Color pixel) => pixel.R >= 210 && pixel.G >= 210 && pixel.B >= 210;
            var count = 0;
            for (var y = region.Top; y < region.Bottom; y++)
            for (var x = region.Left; x < region.Right; x++)
            {
                var index = y * width + x;
                if (IsWhite(after[index]) && !IsWhite(before[index])) count++;
            }
            return count / (float)(region.Width * region.Height);
        }

        static float BodyLight(Color[] before, Color[] after)
        {
            var total = 0f;
            for (var y = -10; y < 10; y++)
            for (var x = -10; x < 10; x++)
            {
                var index = (height / 2 + y) * width + width / 2 + x;
                var a = before[index];
                var b = after[index];
                total += MathF.Max(0, .2126f * (b.R - a.R) + .7152f * (b.G - a.G) + .0722f * (b.B - a.B));
            }
            return total / 400;
        }

        static float LaneLight(Color[] before, Color[] after, int offset)
        {
            var total = 0;
            for (var y = 6; y < 12; y++)
            for (var x = -3; x < 3; x++)
            {
                var index = (height / 2 + y) * width + width / 2 + offset + x;
                var a = before[index];
                var b = after[index];
                total += Math.Max(b.R - a.R, Math.Max(b.G - a.G, b.B - a.B));
            }
            return total / 36f;
        }
    }

    private static void AssertLiveImpact(BurstFixture fixture, ICollection<string> assertions)
    {
        var session = fixture.Session;
        var tower = session.Towers[0];
        var contact = fixture.Contact!;
        var expected = AttackAppearance.FromTower(tower);
        Require(contact.Appearance == expected && contact.Purpose == EffectPurpose.Combat,
            $"{fixture.Label}: the actual hit retains its family and firing tier.", assertions);
        if (fixture.Shot is { } shot)
        {
            var area = shot.SplashRadius > 0 || shot.Kind == ProjectileKind.ImpactPoint;
            Require(contact.Kind == (area ? EffectKind.Splash : EffectKind.Impact),
                $"{fixture.Label}: live projectile contact distinguishes a damage area from a single-target hit.", assertions);
            if (area)
                Require(MathF.Abs(contact.Radius - shot.SplashRadius) < .001f && contact.Start == shot.Position &&
                        contact.TargetEnemy is not null && session.Enemies.Contains(contact.TargetEnemy),
                    $"{fixture.Label}: the splash retains its actual projectile radius and fixed impact center.", assertions);
            else
                Require(contact.TargetEnemy == shot.Target,
                    $"{fixture.Label}: the compact contact belongs to the struck enemy.", assertions);
            Require(shot.SplashTargetLimit == tower.Level.SplashTargetLimit,
                $"{fixture.Label}: projectile effects preserve the authored damage target limit.", assertions);
        }
        else
            Require(contact.Kind == EffectKind.Beam && contact.TargetEnemy is not null,
                $"{fixture.Label}: immediate weapon feedback identifies the actual beam recipient.", assertions);

        if (contact.TargetEnemy is { } enemy)
        {
            var distance = enemy.DistanceAlongPath;
            var original = PresentationFrame.Create(session, 0).EffectTargetPosition(contact);
            enemy.SetSandboxPathDistance(distance + 18, session.Map.Path);
            var checksum = SessionChecksum.Compute(session, 0);
            var frame = PresentationFrame.Create(session, .008f);
            var actual = frame.EffectTargetPosition(contact);
            Require(Vector2.DistanceSquared(actual, frame.EnemyPosition(enemy)) < .001f &&
                    Vector2.DistanceSquared(actual, original) > 16,
                $"{fixture.Label}: contact feedback follows its recipient's presented position as the enemy moves.", assertions);
            Require(checksum == SessionChecksum.Compute(session, 0),
                $"{fixture.Label}: contact attachment sampling preserves synchronized state.", assertions);
            enemy.SetSandboxPathDistance(distance, session.Map.Path);
        }
    }

    private static void AssertAuthoredSplashRecipients(GameContent content, string id, int stage, int branch,
        ICollection<string> assertions, bool carriersBeyondCap = false)
    {
        var session = CreateBurstSession(content, id, stage, assertions, branch);
        var tower = session.Towers[0];
        if (tower.Level.SplashRadius <= 0) return;
        var carrierIndex = carriersBeyondCap ? tower.Level.SplashTargetLimit : 1;
        var targetCount = Math.Max(12, carrierIndex + 2);
        Require(carrierIndex > 0 && session.SpawnSandboxTargets("t3_brute", carrierIndex, 20, "Standard", true) &&
                session.SpawnSandboxTargets("t3_brute", 1, 20, "Standard", true, EnemySignalRole.Disruptor),
            $"{id} stage {stage} branch {branch}: splash coverage includes ordinary enemies and a durable signal carrier.", assertions);
        var remainingOrdinary = targetCount - carrierIndex - 2;
        if (remainingOrdinary > 0)
            Require(session.SpawnSandboxTargets("t3_brute", remainingOrdinary, 20, "Standard", true),
                $"{id}: splash coverage fills the nearby recipient pool.", assertions);
        Require(session.SpawnSandboxTargets("t3_brute", 1, 20, "Standard", true, EnemySignalRole.Jammer),
            $"{id}: splash coverage includes an out-of-range signal carrier.", assertions);
        var opening = session.Map.Path.Project(new Vector2(250, 110)).DistanceAlongPath;
        foreach (var enemy in session.Enemies) enemy.SetSandboxPathDistance(opening, session.Map.Path);
        TowerBehaviorRegistry.Create(tower.Definition.Behavior).Attack(new TowerInstanceContext
            { Session = session, Tower = tower, Target = session.Enemies[0] });
        var projectile = session.Projectiles.Projectiles.Single();
        var impactDistance = session.Map.Path.Project(projectile.AimPoint).DistanceAlongPath;
        for (var index = 0; index < session.Enemies.Count; index++)
        {
            var offset = index == session.Enemies.Count - 1 ? projectile.SplashRadius + 16 : index * 1.5f;
            session.Enemies[index].SetSandboxPathDistance(impactDistance + offset, session.Map.Path);
        }
        session.Projectiles.Update(10, session);
        var expected = session.Enemies.Where(enemy =>
                Vector2.DistanceSquared(enemy.Position, projectile.Position) <= projectile.SplashRadius * projectile.SplashRadius)
            .OrderBy(enemy => Vector2.DistanceSquared(enemy.Position, projectile.Position)).ThenBy(enemy => enemy.Id);
        var eligible = projectile.SplashTargetLimit > 0 ? expected.Take(projectile.SplashTargetLimit) : expected;
        var actual = session.Enemies.Where(enemy => enemy.DamagePauseTimer > 0).Select(enemy => enemy.Id).ToHashSet();
        Require(actual.SetEquals(eligible.Select(enemy => enemy.Id)) && actual.Count > 0 &&
                !actual.Contains(session.Enemies[^1].Id),
            $"{id} stage {stage} branch {branch}: actual damage reaches only eligible nearby recipients within the authored cap.", assertions);
        var splash = session.Effects.Effects.Single(effect => effect.Kind == EffectKind.Splash);
        var expectedTarget = eligible.FirstOrDefault();
        Require(splash.TargetEnemy == expectedTarget && session.Effects.Effects.Count == 1,
            $"{id} stage {stage} branch {branch}: the splash follows the nearest damaged recipient within the cap.", assertions);
        Require(MathF.Abs(splash.Radius - projectile.SplashRadius) < .001f &&
                splash.Start == projectile.Position &&
                MathF.Abs(projectile.SplashRadius - tower.Level.SplashRadius) < .001f &&
                projectile.SplashTargetLimit == tower.Level.SplashTargetLimit,
            $"{id} stage {stage} branch {branch}: effect geometry, projectile and effective doctrine/Apex damage radius agree.", assertions);
        if (!carriersBeyondCap && tower.Level.SplashTargetLimit > 0)
            AssertAuthoredSplashRecipients(content, id, stage, branch, assertions, carriersBeyondCap: true);
    }

    private static void AssertChainImpactEndpoints(GameContent content, ICollection<string> assertions)
    {
        foreach (var id in new[] { "arc_relay", "prism_beam" })
        for (var branch = 0; branch < 2; branch++)
        {
            var session = CreateBurstSession(content, id, 4, assertions, branch);
            var tower = session.Towers[0];
            Require(session.SpawnSandboxTargets("t3_brute", 8, 20, "Standard", true),
                $"{id}: chain contact review creates real nearby recipients.", assertions);
            var opening = session.Map.Path.Project(new Vector2(250, 110)).DistanceAlongPath;
            for (var index = 0; index < session.Enemies.Count; index++)
                session.Enemies[index].SetSandboxPathDistance(opening + index * 8, session.Map.Path);
            TowerBehaviorRegistry.Create(tower.Definition.Behavior).Attack(new TowerInstanceContext
                { Session = session, Tower = tower, Target = session.Enemies[0] });
            var beams = session.Effects.Effects.Where(effect => effect.Kind == EffectKind.Beam).ToArray();
            var expectedCount = 1 + Math.Min(session.Enemies.Count - 1,
                tower.Level.ChainDamage > 0 ? tower.Level.ChainCount : 0);
            Require(beams.Length == expectedCount && beams.All(beam => beam.TargetEnemy is not null &&
                    beam.End == beam.TargetEnemy.Position && beam.Appearance == AttackAppearance.FromTower(tower)) &&
                    beams.Select(beam => beam.TargetEnemy!.Id).Distinct().Count() == beams.Length,
                $"{id} branch {branch}: every real primary and chain endpoint identifies a distinct struck enemy and its firing tier.", assertions);
            Require(session.Effects.Effects.All(effect => effect.Kind != EffectKind.Flash),
                $"{id} branch {branch}: beam contacts add no duplicate oversized generic flash.", assertions);
            Require(beams[0].SourceEnemy is null && beams.Skip(1).Select((beam, index) =>
                    beam.SourceEnemy == beams[index].TargetEnemy).All(matches => matches),
                $"{id} branch {branch}: every chained segment is attached to the preceding struck enemy.", assertions);
            if (beams.Length < 2) continue;
            var middle = beams[0].TargetEnemy!;
            var before = PresentationFrame.Create(session, 0).EffectTargetPosition(beams[0]);
            middle.SetSandboxPathDistance(middle.DistanceAlongPath + 18, session.Map.Path);
            var checksum = SessionChecksum.Compute(session, 0);
            var presentation = PresentationFrame.Create(session, .008f);
            var incomingEnd = presentation.EffectTargetPosition(beams[0]);
            var outgoingStart = presentation.EffectSourcePosition(beams[1]);
            Require(Vector2.DistanceSquared(incomingEnd, outgoingStart) < .001f &&
                    Vector2.DistanceSquared(incomingEnd, presentation.EnemyPosition(middle)) < .001f &&
                    Vector2.DistanceSquared(incomingEnd, before) > 16,
                $"{id} branch {branch}: moving a shared recipient keeps incoming and outgoing visual links joined on its body.", assertions);
            Require(checksum == SessionChecksum.Compute(session, 0),
                $"{id} branch {branch}: sampling both ends of a moving chain preserves synchronized state.", assertions);
        }
    }

    private void AssertCarrierImpactVisibility(GameContent content, ICollection<string> assertions,
        ICollection<VisualVerificationScene> scenes)
    {
        var previousRenderer = _renderer;
        const int width = 320;
        const int height = 240;
        using var target = new RenderTarget2D(GraphicsDevice, width, height, false,
            SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        try
        {
            foreach (var reduced in new[] { false, true })
            foreach (var id in new[] { "needle_turret", "shard_fan", "watchtower", "arc_relay", "prism_beam",
                         "ember_coil", "frost_spire", "siege_mortar", "breaker_cannon" })
            foreach (var role in new[] { EnemySignalRole.None, EnemySignalRole.Disruptor })
            {
                _renderer = new GameRenderer { ReducedEffects = reduced, HideEnemyHud = true };
                var session = CreateBurstSession(content, id, id == "breaker_cannon" ? 3 : 2, assertions);
                Require(session.SpawnSandboxTargets("t4_aegis", 1, 20, "Standard", true, role),
                    $"{id}: hit visibility review creates an actual {role} target.", assertions);
                var enemy = session.Enemies[0];
                enemy.AbsorbShield(enemy.Shield);
                enemy.SetSandboxPathDistance(session.Map.Path.Project(new Vector2(250, 110)).DistanceAlongPath,
                    session.Map.Path);
                TowerBehaviorRegistry.Create(session.Towers[0].Definition.Behavior).Attack(new TowerInstanceContext
                    { Session = session, Tower = session.Towers[0], Target = enemy });
                session.Projectiles.Update(10, session);
                var contacts = session.Effects.Effects.Where(effect => effect.Appearance.TowerId == id &&
                    (effect.TargetEnemy == enemy || role == EnemySignalRole.None && effect.Kind == EffectKind.Splash &&
                        Vector2.DistanceSquared(effect.Start, enemy.Position) <= effect.Radius * effect.Radius)).ToArray();
                Require(contacts.Length > 0,
                    $"{id}: a real attack identifies its {role} hit recipient.", assertions);
                foreach (var effect in session.Effects.Effects) effect.Remaining = effect.Duration * .65f;
                var lifetimes = session.Effects.Effects.Select(effect => effect.Remaining).ToArray();
                var focus = PresentationFrame.Create(session, 0).EnemyPosition(enemy);
                var checksum = SessionChecksum.Compute(session, 0);
                SetEffects(false);
                var without = RenderNative();
                SetEffects(true);
                var mode = reduced ? "reduced" : "full";
                var with = RenderNative(!reduced ? $"attack-contact-{id}-{role.ToString().ToLowerInvariant()}.png" : null);
                Require(ChangedInBody(without, with, 10) > 3,
                    $"{id} / {role} / {mode}: actual contact remains visible on the enemy body at native gameplay size.", assertions);
                Require(_renderer.LastEnemyContactCount == 1,
                    $"{id} / {role} / {mode}: body-layer hit feedback emits one compact contact on its recipient.", assertions);
                if (!reduced && role == EnemySignalRole.None && contacts[0].Kind == EffectKind.Impact)
                {
                    var hit = contacts[0];
                    var radius = TowerAttackArt.ContactRadius(hit.Radius, hit.Appearance.Level, hit.Appearance.IsApex);
                    var outerPixels = VisibleBeyondContact(without, with, radius);
                    Require(outerPixels >= 3,
                        $"{id}: direct hits remain visible around the compact contact at native size ({outerPixels} pixels).", assertions);
                }
                Require(checksum == SessionChecksum.Compute(session, 0),
                    $"{id} / {role}: contact visibility sampling preserves synchronized state.", assertions);
                if (role == EnemySignalRole.None) continue;

                Require(session.SpawnSandboxTargets("t4_aegis", 1, 20, "Standard", true, EnemySignalRole.Jammer),
                    $"{id}: overlapping contact review creates a complete foreground carrier.", assertions);
                var front = session.Enemies[^1];
                front.AbsorbShield(front.Shield);
                front.SetSandboxPathDistance(enemy.DistanceAlongPath + 6, session.Map.Path);
                checksum = SessionChecksum.Compute(session, 0);
                SetEffects(false);
                var coveredWithout = RenderNative();
                SetEffects(true);
                var coveredWith = RenderNative(!reduced ? $"attack-contact-{id}-carrier-occluded.png" : null);
                Require(ChangedInBody(coveredWithout, coveredWith, 5) == 0,
                    $"{id} / {mode}: the complete foreground carrier occludes a rear carrier's body-mounted hit without floating contact overlays.", assertions);
                Require(checksum == SessionChecksum.Compute(session, 0),
                    $"{id} / {mode}: carrier contact occlusion preserves synchronized state.", assertions);

                void SetEffects(bool visible)
                {
                    for (var index = 0; index < lifetimes.Length; index++)
                        session.Effects.Effects[index].Remaining = visible ? lifetimes[index] : 0;
                }

                Color[] RenderNative(string? fileName = null)
                {
                    GraphicsDevice.SetRenderTarget(target);
                    GraphicsDevice.Clear(ColorPalette.Canvas);
                    _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                        null, null, null, Matrix.CreateTranslation(width / 2f - focus.X, height / 2f - focus.Y, 0));
                    _renderer.DrawCombatShowcase(_batch, _primitives, session);
                    _batch.End();
                    GraphicsDevice.SetRenderTarget(null);
                    if (fileName is not null) scenes.Add(SaveTierScene(target, fileName));
                    var pixels = new Color[width * height];
                    target.GetData(pixels);
                    return pixels;
                }
            }
        }
        finally { _renderer = previousRenderer; }

        static int VisibleBeyondContact(Color[] before, Color[] after, float radius)
        {
            const int reach = 32;
            var inner = (radius + 1) * (radius + 1);
            var visible = 0;
            for (var y = -reach; y < reach; y++)
            for (var x = -reach; x < reach; x++)
            {
                var distanceSquared = new Vector2(x + .5f, y + .5f).LengthSquared();
                if (distanceSquared <= inner || distanceSquared > reach * reach) continue;
                var index = (height / 2 + y) * width + width / 2 + x;
                var a = before[index];
                var b = after[index];
                if (Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B))) >= 16)
                    visible++;
            }
            return visible;
        }

        static int ChangedInBody(Color[] before, Color[] after, int halfWidth)
        {
            var changed = 0;
            for (var y = height / 2 - halfWidth; y < height / 2 + halfWidth; y++)
            for (var x = width / 2 - halfWidth; x < width / 2 + halfWidth; x++)
                if (before[y * width + x] != after[y * width + x]) changed++;
            return changed;
        }
    }

    private void AssertSplashRasterCoverage(GameContent content, ICollection<string> assertions)
    {
        var variants = new[]
        {
            ("frost_spire", 1, 0), ("frost_spire", 4, 1),
            ("ember_coil", 2, 0), ("ember_coil", 4, 0),
            ("breaker_cannon", 3, 0), ("breaker_cannon", 4, 1),
            ("siege_mortar", 1, 0), ("siege_mortar", 4, 1)
        };
        const int size = 320;
        var center = new Vector2(size / 2f);
        using var target = new RenderTarget2D(GraphicsDevice, size, size, false,
            SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        var pixels = new Color[size * size];
        foreach (var (id, stage, branch) in variants)
        {
            var session = CreateBurstSession(content, id, stage, assertions, branch);
            var tower = session.Towers[0];
            var radius = tower.Level.SplashRadius;
            Require(radius > 0 && radius < size / 2 - 8,
                $"{id} stage {stage}: authored splash fits the isolated native-scale review canvas.", assertions);
            foreach (var reduced in new[] { false, true })
            {
                var checksum = SessionChecksum.Compute(session, 0);
                var mode = reduced ? "Reduced" : "Full";
                var onset = Measure(radius, .90f);
                var crest = Measure(radius, .78f);
                var coverage = Measure(radius);
                var trailing = Measure(radius, .28f);
                var compact = Measure(radius * .65f);
                Require(onset.Exterior == 0 && trailing.Exterior == 0 && coverage.Spread > onset.Spread,
                    $"{id} stage {stage} ({mode}): the burst travels outward within the splash (spread {onset.Spread:F1} to {coverage.Spread:F1}, exterior {onset.Exterior}/{trailing.Exterior}).", assertions);
                Require(coverage.Exterior == 0 && coverage.Reach >= radius * .55f && coverage.Directions >= 3,
                    $"{id} stage {stage} ({mode}): the splash spreads around the impact and stays near the damage area.", assertions);
                Require(crest.Exterior == 0 && crest.OuterMean < 50 && crest.OuterBrightFraction < .08f,
                    $"{id} stage {stage} ({mode}): the initial flash stays translucent around its center (outer mean {crest.OuterMean:F1}, bright {crest.OuterBrightFraction:P1}, exterior {crest.Exterior}).", assertions);
                if (id == "frost_spire")
                    Require(crest.OuterBrightFraction == 0 && coverage.OuterBrightFraction == 0 && coverage.OuterMean > 4,
                        $"{id} stage {stage} ({mode}): mist spreads without bright outer fragments.", assertions);
                if (id == "breaker_cannon")
                    Require(coverage.BrightReach > .80f * radius && coverage.FrontSectors >= 9,
                        $"{id} stage {stage} ({mode}): the pressure front spans the outer splash ({coverage.BrightReach:F1} of {radius:F1}, {coverage.FrontSectors}/12 sectors).", assertions);
                Require(coverage.OuterMean < 50 && coverage.OuterBrightFraction < .08f,
                    $"{id} stage {stage} ({mode}): the outer plume remains low-intensity and sparse instead of covering the area with a bright plate.", assertions);
                Require(coverage.Spread > compact.Spread * 1.15f,
                    $"{id} stage {stage} ({mode}): increasing the splash radius increases the visible spread.", assertions);
                Require(checksum == SessionChecksum.Compute(session, 0),
                    $"{id} stage {stage}: measuring splash coverage preserves synchronized state.", assertions);

                (float Reach, float Spread, int Directions, int Exterior, float OuterMean, float OuterBrightFraction, float BrightReach, int FrontSectors)
                    Measure(float drawRadius, float progress = .5f)
                {
                    GraphicsDevice.SetRenderTarget(target);
                    GraphicsDevice.Clear(Color.Black);
                    _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
                    TowerAttackArt.DrawSplash(_batch, _primitives, id, center, tower.Definition.Visual.PrimaryColor,
                        drawRadius, progress, reduced, tower.LevelIndex + 1, tower.IsApex);
                    _batch.End();
                    GraphicsDevice.SetRenderTarget(null);
                    target.GetData(pixels);
                    var directions = new bool[4];
                    var front = new bool[12];
                    var exterior = 0;
                    var totalBrightness = 0;
                    var outerSamples = 0;
                    var brightOuterSamples = 0;
                    var outerEnergy = 0f;
                    var squaredSpread = 0f;
                    var reach = 0f;
                    var brightReach = 0f;
                    var frost = id == "frost_spire" && progress == .5f && drawRadius == radius;
                    var bands = new (int Energy, int Count)[3];
                    for (var index = 0; index < pixels.Length; index++)
                    {
                        var pixel = pixels[index];
                        var brightness = Math.Max(pixel.R, Math.Max(pixel.G, pixel.B));
                        var offset = new Vector2(index % size + .5f, index / size + .5f) - center;
                        var distance = offset.Length();
                        if (frost && distance < .9f * drawRadius)
                        {
                            ref var band = ref bands[(int)(distance / (.30f * drawRadius))];
                            band.Energy += brightness;
                            band.Count++;
                        }
                        if (distance >= drawRadius * .3f && distance <= drawRadius)
                        {
                            outerSamples++;
                            outerEnergy += brightness;
                            if (brightness >= 180) brightOuterSamples++;
                        }
                        if (brightness < 4) continue;
                        // Weight moving effects more heavily than faint reflected light.
                        totalBrightness += brightness;
                        squaredSpread += brightness * distance * distance;
                        reach = MathF.Max(reach, distance);
                        if (brightness >= 128) brightReach = MathF.Max(brightReach, distance);
                        if (id == "breaker_cannon" && brightness >= 96 && distance >= drawRadius * .75f)
                        {
                            var angle = MathF.Atan2(offset.Y, offset.X) + MathHelper.Pi;
                            front[(int)(angle * front.Length / MathHelper.TwoPi) % front.Length] = true;
                        }
                        if (distance > drawRadius + 2) exterior++;
                        if (distance < drawRadius * .45f) continue;
                        var quadrant = (offset.X >= 0 ? 1 : 0) + (offset.Y >= 0 ? 2 : 0);
                        directions[quadrant] = true;
                    }
                    if (frost)
                    {
                        var light = bands.Select(band => band.Energy / (float)band.Count).ToArray();
                        Require(light[0] > light[1] * 1.4f && light[1] > light[2] * 1.4f && light[2] > 1,
                            $"Frost stage {stage} ({mode}): mist thins with distance from the hit ({light[0]:F1}, {light[1]:F1}, {light[2]:F1}).", assertions);
                    }
                    return (reach, MathF.Sqrt(squaredSpread / Math.Max(1, totalBrightness)), directions.Count(value => value),
                        exterior, outerEnergy / Math.Max(1, outerSamples),
                        brightOuterSamples / (float)Math.Max(1, outerSamples), brightReach, front.Count(value => value));
                }
            }
        }
    }
}
