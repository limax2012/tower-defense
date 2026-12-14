using MaximalBastion.Combat;
using MaximalBastion.Core;
using MaximalBastion.Data;
using MaximalBastion.Effects;
using MaximalBastion.Enemies;
using MaximalBastion.Multiplayer;
using MaximalBastion.Rendering;
using MaximalBastion.Simulation;
using MaximalBastion.UI;
using Microsoft.Xna.Framework;

namespace MaximalBastion.Tests;

internal static class EnemyReadabilityTests
{
    public static void Run()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        ConditionComposition(content);
        AccelerationInspection(content);
        VisualTransitions(content);
        HoverInspection(content);
        SelectedInspection(content);
        CrowdedInspection(content);
        CrowdedMeters(content);
        MeterStrength(content);
        MeterStability(content);
        MeterOwnership(content);
        DebuffAuraComposition(content);
        VitalViewportBounds(content);
        SourceColoredExpose(content);
        ActiveBurnInspection(content);
    }

    private static void ActiveBurnInspection(GameContent content)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        var enemy = new EnemyInstance(1, new EnemyDefinition
        {
            Id = "burn_intel", MaxHealth = 1000, Armor = 12
        }, session.Map.Path, 1, 1);
        session.Enemies.Add(enemy);
        ApplyBurn(1, 30, 2, 0);
        ApplyBurn(2, 14, 3, 10);
        ApplyBurn(3, 20, 8, 0);
        var checksum = SessionChecksum.Compute(session, 0);
        Check.Equal($"{24f:0.#} DAMAGE/s · {8f:0.0}s",
            EnemyConditionPresentation.Detail(enemy, EnemyCondition.Burn),
            "burn Intel sums only the two contributing sources after armor and retains the full condition lifetime");
        Check.Equal(checksum, SessionChecksum.Compute(session, 0),
            "burn inspection cannot advance active or dormant tick phases");

        enemy.GrantShield(100, 100);
        Check.Equal($"{44f:0.#} DAMAGE/s · {8f:0.0}s",
            EnemyConditionPresentation.Detail(enemy, EnemyCondition.Burn),
            "burn Intel includes shield damage from the sources selected by armor alone");
        enemy.ApplyStatus(new StatusApplication
        {
            Type = StatusType.Exposed, Magnitude = .5f, Duration = 1
        });
        Check.True(enemy.GetActiveBurns().Select(status => status.SourceId).Order().SequenceEqual(new[] { 1, 2 }),
            "shields and Expose cannot change the two sources shown in burn Intel");
        Check.Equal($"{66f:0.#} DAMAGE/s · {8f:0.0}s",
            EnemyConditionPresentation.Detail(enemy, EnemyCondition.Burn),
            "burn Intel includes Expose in the selected sources' shield damage estimate");
        enemy.AbsorbShield(enemy.Shield);
        Check.Equal($"{46f:0.#} DAMAGE/s · {8f:0.0}s",
            EnemyConditionPresentation.Detail(enemy, EnemyCondition.Burn),
            "burn Intel includes Expose before armor when estimating the selected sources' health damage");
        enemy.StatusEffects.Update(2.1f);
        Check.Equal($"{14f:0.#} DAMAGE/s · {5.9f:0.0}s",
            EnemyConditionPresentation.Detail(enemy, EnemyCondition.Burn),
            "burn Intel follows surviving sources after an active source expires");

        void ApplyBurn(int sourceId, float magnitude, float duration, float pierce) =>
            enemy.ApplyStatus(new StatusApplication
            {
                Type = StatusType.Burn, SourceId = sourceId, Magnitude = magnitude,
                Duration = duration, ArmorPierce = pierce, TickInterval = .5f
            });
    }

    private static void DebuffAuraComposition(GameContent content)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        session.SpawnEnemy("t5_regenerator", 1, 1);
        var enemy = session.Enemies.Single();
        enemy.ApplyHealthDamage(40);
        enemy.TickRuntimeTimers(1.1f);
        enemy.GrantShield(20, 50);
        enemy.SetFormationSpeedMultiplier(1.2f);
        Span<EnemyCondition> zones = stackalloc EnemyCondition[EnemyDebuffAuraArt.MaximumRegions];
        Check.Equal(0, EnemyDebuffAuraArt.CopyDebuffs(enemy, zones), "shield, repair and speed buffs never create aura regions");
        enemy.ApplyStatus(new StatusApplication { Type = StatusType.Stun, Magnitude = 1, Duration = .55f });
        Check.Equal(0, EnemyDebuffAuraArt.CopyDebuffs(enemy, zones), "Stun stops the machine without adding a fog region");
        Check.True(enemy.StatusEffects.IsStunned && enemy.CurrentSpeed == 0 &&
            EnemyConditionPresentation.IsPresent(enemy, EnemyCondition.Stun),
            "Stun retains movement and Intel state independently of fog");
        var expected = 0;
        foreach (var status in Enum.GetValues<StatusType>())
        {
            enemy.ApplyStatus(new StatusApplication { Type = status, Magnitude = .3f, Duration = 5 });
            if (status != StatusType.Stun) expected++;
            Check.Equal(expected, EnemyDebuffAuraArt.CopyDebuffs(enemy, zones), "only sustained debuffs add fog regions");
        }
        var before = SessionChecksum.Compute(session, 0);
        enemy.ApplyStatus(new StatusApplication { Type = StatusType.Burn, Magnitude = 2, Duration = 5, SourceId = 99 });
        Check.Equal(4, EnemyDebuffAuraArt.CopyDebuffs(enemy, zones), "multiple source stacks share one debuff color zone");
        foreach (var condition in zones)
            Check.True(condition != EnemyCondition.Stun, "Stun cannot consume a region alongside all four sustained debuffs");
        before = SessionChecksum.Compute(session, 0);
        for (var sample = 0; sample < 1000; sample++) EnemyDebuffAuraArt.CopyDebuffs(enemy, zones);
        Check.Equal(before, SessionChecksum.Compute(session, 0), "aura reads cannot alter combat state");
        Check.Equal(0, EnemyDebuffAuraArt.CopyDebuffs(enemy, Span<EnemyCondition>.Empty), "empty destinations are safe");
        enemy.StatusEffects.Update(6);
        Check.Equal(0, EnemyDebuffAuraArt.CopyDebuffs(enemy, zones), "expired timed debuffs remove every aura region despite active buffs");
        enemy.ApplyStatus(new StatusApplication { Type = StatusType.Slow, Magnitude = .3f, Duration = 5 });
        enemy.ApplyHealthDamage(enemy.MaxHealth);
        Check.Equal(0, EnemyDebuffAuraArt.CopyDebuffs(enemy, zones), "dead enemies cannot retain an aura");
        for (var layer = 0; layer < 2; layer++)
        {
            var reference = new byte[PrimitiveRenderer.DebuffFogSize * PrimitiveRenderer.DebuffFogSize];
            for (var y = 0; y < PrimitiveRenderer.DebuffFogSize; y++)
            for (var x = 0; x < PrimitiveRenderer.DebuffFogSize; x++)
                reference[y * PrimitiveRenderer.DebuffFogSize + x] = PrimitiveRenderer.SampleDebuffFog(x, y, 1, layer).A;
            foreach (var precision in new[] { false, true })
            for (var mask = 1; mask <= 15; mask++)
            {
                var alphaLevels = new HashSet<byte>();
                for (var y = 0; y < PrimitiveRenderer.DebuffFogSize; y++)
                for (var x = 0; x < PrimitiveRenderer.DebuffFogSize; x++)
                {
                    var pixel = PrimitiveRenderer.SampleDebuffFog(x, y, mask, layer, precision);
                    alphaLevels.Add(pixel.A);
                    Check.Equal(reference[y * PrimitiveRenderer.DebuffFogSize + x], pixel.A,
                        "Every color combination and Expose source uses the identical density shape");
                    Check.True(pixel.A < 160, "fog remains translucent beneath the opacity multiplier");
                    if (x == 0 || y == 0 || x == PrimitiveRenderer.DebuffFogSize - 1 || y == PrimitiveRenderer.DebuffFogSize - 1)
                        Check.Equal((byte)0, pixel.A, "fog atlas edges stay transparent without rectangular seams");
                }
                Check.True(alphaLevels.Count > 60, "fog retains continuous soft density for every color assignment");
            }
        }
        AssertColor(new(.75f, 0), 3, ColorPalette.Burn, "Two colors split vertically, with Burn on the right");
        AssertColor(new(-.75f, 0), 3, ColorPalette.Slow, "Two colors split vertically, with Slow on the left");
        AssertColor(new(.65f, -.375f), 7, ColorPalette.Burn, "The first three-color sector is upper-right");
        AssertColor(new(0, .75f), 7, ColorPalette.Slow, "The second three-color sector is centered downward");
        AssertColor(new(-.65f, -.375f), 7, ColorPalette.ArmorBreak, "The third three-color sector is upper-left");
        AssertColor(new(.6f, -.6f), 15, ColorPalette.Burn, "Four colors start in the upper-right quadrant");
        AssertColor(new(.6f, .6f), 15, ColorPalette.Slow, "Four colors use the lower-right quadrant");
        AssertColor(new(-.6f, .6f), 15, ColorPalette.ArmorBreak, "Four colors use the lower-left quadrant");
        AssertColor(new(-.6f, -.6f), 15, ColorPalette.ExposeFog, "Four colors use the upper-left quadrant");

        static void AssertColor(Vector2 point, int mask, Color color, string description) =>
            Check.True(Vector3.Distance(PrimitiveRenderer.DebuffFogColor(point, mask), color.ToVector3()) < .001f, description);
    }

    private static void VitalViewportBounds(GameContent content)
    {
        foreach (var viewport in new[] { new Rectangle(0, 56, 960, 664), new Rectangle(21, 60, 278, 608), new Rectangle(981, 60, 278, 608) })
        foreach (var origin in new[] { new Vector2(-100), new Vector2(2000), viewport.Center.ToVector2() })
        {
            var center = EnemyHudPresentation.ClampMeterOrigin(origin, 90, 3, 7, viewport);
            Check.True(center.X - 45 >= viewport.Left + 3 && center.X + 45 <= viewport.Right - 3 &&
                center.Y - 3 >= viewport.Top + 2 && center.Y + 7 <= viewport.Bottom - 2,
                "meters respect gameplay and either independent menu feed viewport");
        }
    }

    private static void SourceColoredExpose(GameContent content)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        var prism = Place("prism_beam");
        var watchtower = Place("watchtower");
        session.SpawnEnemy("t3_brute", 1, 1);
        var enemy = session.Enemies.Single();
        enemy.ApplyStatus(new StatusApplication { Type = StatusType.Exposed, Duration = 3, Magnitude = .2f, SourceId = prism });
        Check.Equal(ColorPalette.Violet, EnemyConditionPresentation.ExposeAccent(session, enemy),
            "Prism's sustained weak-point incision retains its violet source language");
        enemy.ApplyStatus(new StatusApplication { Type = StatusType.Exposed, Duration = 3, Magnitude = .3f, SourceId = watchtower });
        Check.Equal(ColorPalette.PrecisionShot, EnemyConditionPresentation.ExposeAccent(session, enemy),
            "the strongest active Watchtower mark uses the actual precision source color");
        Check.True(session.TrySellTower(watchtower), "source fixture can sell its Watchtower");
        var checksum = SessionChecksum.Compute(session, 0);
        Check.Equal(ColorPalette.PrecisionShot, EnemyConditionPresentation.ExposeAccent(session, enemy),
            "existing attribution retains the color after its applying tower is sold");
        Check.Equal(checksum, SessionChecksum.Compute(session, 0), "source color lookup is read-only");
        enemy.ApplyStatus(new StatusApplication { Type = StatusType.Exposed, Duration = 3, Magnitude = .3f, SourceId = prism });
        Check.Equal(ColorPalette.Violet, EnemyConditionPresentation.ExposeAccent(session, enemy),
            "a refreshed mark follows the active status controller's current source");

        int Place(string definition)
        {
            foreach (var region in session.Map.BuildableRegions)
            for (var y = region.Top + 24; y < region.Bottom - 16; y += 24)
            for (var x = region.Left + 24; x < region.Right - 16; x += 24)
                if (session.TryPlaceTower(definition, new Vector2(x, y))) return session.SelectedTower!.Id;
            throw new InvalidOperationException($"Cannot place {definition} for the source-color fixture.");
        }
    }

    private static void ConditionComposition(GameContent content)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        session.SpawnEnemy("t5_regenerator", 1, 1);
        var enemy = session.Enemies.Single();
        enemy.ApplyHealthDamage(100);
        enemy.TickRuntimeTimers(1.1f);
        enemy.GrantShield(80, 160);
        enemy.SetFormationSpeedMultiplier(1.2f);
        foreach (var type in Enum.GetValues<StatusType>())
            enemy.ApplyStatus(new StatusApplication { Type = type, Duration = 4, Magnitude = type == StatusType.Burn ? 12 : .3f });
        var before = SessionChecksum.Compute(session, 0);
        var composition = EnemyConditionPresentation.Compose(enemy);
        Check.Equal(8, composition.ActiveCount, "all debuffs and innate or formation conditions remain inspectable");
        Span<EnemyCondition> details = stackalloc EnemyCondition[8];
        Check.Equal(8, EnemyConditionPresentation.CopyActive(enemy, details), "inspection exposes the complete active set");
        Check.Equal($"-{.3f:P0} SPEED · {4f:0.0}s", EnemyConditionPresentation.Detail(enemy, EnemyCondition.Slow),
            "Slow Intel puts the effective reduction before the stat and retains its timer");
        Check.Equal($"-{.3f:0.#} ARMOR · {4f:0.0}s", EnemyConditionPresentation.Detail(enemy, EnemyCondition.ArmorBreak),
            "Armor Break Intel puts the reduction before the stat and retains its timer");
        Check.Equal($"+{.3f:P0} DAMAGE TAKEN · {4f:0.0}s", EnemyConditionPresentation.Detail(enemy, EnemyCondition.Exposed),
            "Expose Intel puts the damage increase before the stat and retains its timer");
        foreach (var condition in details)
        {
            Check.True(composition.Has(condition), "inspection composition shares the complete active set");
            Check.True(!string.IsNullOrWhiteSpace(EnemyConditionPresentation.Detail(enemy, condition)),
                "each existing condition has useful inspection detail");
        }
        Span<EnemyCondition> limited = stackalloc EnemyCondition[1];
        Check.Equal(1, EnemyConditionPresentation.CopyActive(enemy, limited), "bounded inspection destinations are respected");
        Check.Equal(EnemyCondition.Stun, limited[0], "bounded inspection preserves tactical priority");
        Check.Equal(0, EnemyConditionPresentation.CopyActive(enemy, Span<EnemyCondition>.Empty), "empty inspection buffers are safe");
        Check.Equal(ColorPalette.EmberShot, EnemyConditionPresentation.Accent(EnemyCondition.Burn), "burn retains Ember red");
        Check.Equal(ColorPalette.BreakerShot, EnemyConditionPresentation.Accent(EnemyCondition.ArmorBreak), "fractures retain Breaker gold");
        Check.Equal(ColorPalette.ArcShot, EnemyConditionPresentation.Accent(EnemyCondition.Stun), "stun retains Arc electric blue");
        Check.Equal(ColorPalette.Violet, EnemyConditionPresentation.Accent(EnemyCondition.Exposed), "unattributed Expose uses the Prism source family");
        Check.Equal(before, SessionChecksum.Compute(session, 0), "all visual composition and detail queries leave gameplay unchanged");

        enemy.StatusEffects.Update(4.1f);
        enemy.AbsorbShield(enemy.Shield);
        enemy.SetFormationSpeedMultiplier(1);
        enemy.Regenerate(1000);
        Check.Equal(0, EnemyConditionPresentation.Compose(enemy).ActiveCount,
            "expired debuffs, shield depletion, full repair, and formation exit remove every inspected condition");
        enemy.ApplyStatus(new StatusApplication { Type = StatusType.Slow, Duration = 2, Magnitude = .3f });
        enemy.ApplyStatus(new StatusApplication { Type = StatusType.Burn, Duration = 2, Magnitude = 12 });
        composition = EnemyConditionPresentation.Compose(enemy);
        Check.Equal(2, composition.ActiveCount, "burn does not consume or conceal frost state");
    }

    private static void AccelerationInspection(GameContent content)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "standard");
        session.SpawnEnemy("t1_crawler", 1, 1);
        var supported = session.Enemies.Single();
        Check.True(!EnemyConditionPresentation.IsPresent(supported, EnemyCondition.Acceleration),
            "an enemy without speed boosts has no acceleration condition");
        supported.SetFormationSpeedMultiplier(1.2f);
        Inspect(supported, .2f, "formation-only");
        supported.ApplyStatus(new StatusApplication { Type = StatusType.Slow, Magnitude = .5f, Duration = 5 });
        supported.ApplyStatus(new StatusApplication { Type = StatusType.Stun, Magnitude = 1, Duration = 1 });
        Check.Nearly(0, supported.CurrentSpeed, "Stun still stops the accelerated enemy");
        Inspect(supported, .2f, "formation boost during Slow and Stun");
        supported.SetFormationSpeedMultiplier(1);
        Check.True(!EnemyConditionPresentation.IsPresent(supported, EnemyCondition.Acceleration),
            "leaving formation removes acceleration from an ordinary enemy");

        session.SpawnEnemy("t4_aegis", 1, 1, "Boss");
        var boss = session.Enemies[^1];
        var ordinaryBossSpeed = boss.CurrentSpeed;
        Check.True(!EnemyConditionPresentation.IsPresent(boss, EnemyCondition.Acceleration),
            "boss rank alone does not imply acceleration");
        boss.ApplyHealthDamage(boss.MaxHealth * .6f);
        Check.True(boss.BossPhaseActive, "the boss health threshold activates its speed boost");
        Check.Nearly(ordinaryBossSpeed * 1.28f, boss.CurrentSpeed, "boss Overdrive retains its movement multiplier");
        Inspect(boss, .28f, "boss-only");
        boss.SetFormationSpeedMultiplier(1.2f);
        Inspect(boss, .536f, "combined boss and formation");
        boss.SetFormationSpeedMultiplier(1);
        Inspect(boss, .28f, "boss after formation ends");

        void Inspect(EnemyInstance enemy, float bonus, string context)
        {
            var checksum = SessionChecksum.Compute(session, 0);
            var speed = enemy.CurrentSpeed;
            Check.True(EnemyConditionPresentation.Compose(enemy).Has(EnemyCondition.Acceleration),
                $"{context}: acceleration remains inspectable");
            Span<EnemyCondition> active = stackalloc EnemyCondition[8];
            var count = EnemyConditionPresentation.CopyActive(enemy, active);
            Check.Equal(1, active[..count].ToArray().Count(condition => condition == EnemyCondition.Acceleration),
                $"{context}: speed boosts share one condition row");
            Check.Equal("ACCELERATED", EnemyConditionPresentation.Name(EnemyCondition.Acceleration),
                $"{context}: speed boosts share the acceleration heading");
            Check.Equal(ColorPalette.AccelerationGem, EnemyConditionPresentation.Accent(EnemyCondition.Acceleration),
                $"{context}: the acceleration heading uses its grey gem color");
            Check.Equal($"+{bonus:P0} SPEED", EnemyConditionPresentation.Detail(enemy, EnemyCondition.Acceleration),
                $"{context}: Intel shows the combined positive boost without a timer");
            Check.Equal(speed, enemy.CurrentSpeed, $"{context}: inspection preserves movement speed");
            Check.Equal(checksum, SessionChecksum.Compute(session, 0), $"{context}: inspection preserves synchronized state");
        }
    }

    private static void VisualTransitions(GameContent content)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "standard");
        session.SpawnEnemy("t4_aegis", 1, 1, "Boss");
        var enemy = session.Enemies.Single();
        var timeline = new EnemyVisualTimeline();
        timeline.Observe(session, 0);
        Check.Nearly(0, timeline.Feedback(enemy, 0).OverdriveTransition, "spawn does not invent a boss transition");
        enemy.AbsorbShield(20);
        timeline.Observe(session, .1f);
        Check.Nearly(1, timeline.Feedback(enemy, .1f).ShieldImpact, "shield damage starts a local contour response");
        enemy.AbsorbShield(enemy.Shield);
        timeline.Observe(session, .2f);
        Check.Nearly(1, timeline.Feedback(enemy, .2f).ShieldBreak, "shield depletion starts a short breakup response");
        session.DamageResolver.Apply(enemy, new DamagePayload
        {
            Damage = enemy.MaxHealth * .6f, ArmorPierce = 1000, IgnoreShield = true
        });
        Check.True(enemy.BossPhaseActive, "the existing health threshold activates boss overdrive");
        var before = SessionChecksum.Compute(session, 0);
        timeline.Observe(session, .25f);
        var opening = timeline.Feedback(enemy, .25f);
        Check.Nearly(0, opening.OverdriveOpening, "newly observed overdrive begins at zero onset strength");
        Check.Nearly(1, opening.OverdriveTransition, "overdrive has one transition release");
        timeline.Observe(session, .425f);
        Check.Nearly(.5f, timeline.Feedback(enemy, .425f).OverdriveOpening, "the onset envelope eases continuously during the transition");
        timeline.Observe(session, 1);
        var settled = timeline.Feedback(enemy, 1);
        Check.Nearly(1, settled.OverdriveOpening, "the overdrive onset envelope reaches full strength");
        Check.Nearly(0, settled.OverdriveTransition, "overdrive release expires without a persistent halo");
        Check.Nearly(0, settled.ShieldBreak, "depletion fragments expire");
        Check.Equal(before, SessionChecksum.Compute(session, 0), "presentation timing never enters synchronized state");
        enemy.ApplyHealthDamage(enemy.MaxHealth);
        timeline.Observe(session, 1.1f);
        Check.Equal(0, timeline.Count, "resolved enemies leave no presentation-cache entries");
        var next = new GameSession(content, "foundry_loop", "normal", "standard");
        next.SpawnEnemy("t4_aegis", 1, 1, "Boss");
        timeline.Observe(next, 0);
        Check.Equal(1, timeline.Count, "a new session starts an independent bounded visual timeline");
        Check.Nearly(0, timeline.Feedback(next.Enemies.Single(), 0).ShieldImpact, "reused IDs inherit no shield-hit feedback");
    }

    private static void HoverInspection(GameContent content)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        session.SpawnEnemy("t2_runner", 1, 1);
        var enemy = session.Enemies.Single();
        enemy.SetSandboxPathDistance(150, session.Map.Path);
        var before = SessionChecksum.Compute(session, 0);
        Check.Equal(enemy, UIManager.FindEnemyIntelTarget(session, enemy.Position)!, "hover exposes an enemy in the existing intel panel");
        Check.True(UIManager.FindEnemyIntelTarget(session, new Vector2(1100, 300)) is null, "sidebar input never selects a battlefield enemy");
        Check.True(UIManager.FindEnemyIntelTarget(session, new Vector2(-1)) is null, "off-canvas input has no enemy target");
        Check.Equal(before, SessionChecksum.Compute(session, 0), "enemy inspection does not select or command synchronized entities");
        session.BeginPlacement("needle_turret");
        Check.True(UIManager.FindEnemyIntelTarget(session, enemy.Position) is null, "placement retains its existing intel priority");
        session.CancelPlacement();
        enemy.ApplyHealthDamage(enemy.MaxHealth);
        Check.True(UIManager.FindEnemyIntelTarget(session, enemy.Position) is null, "dead enemies cannot retain hover details");
    }

    private static void CrowdedInspection(GameContent content)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        var ui = new UIManager(null!);
        for (var i = 0; i < 3; i++)
        {
            session.SpawnEnemy("t3_brute", 1, 1);
            session.Enemies[^1].SetSandboxPathDistance(430, session.Map.Path);
        }
        var first = session.Enemies[0];
        var second = session.Enemies[1];
        second.GrantShield(40, 100);
        var input = default(InputSnapshot) with
        {
            MousePosition = PresentationFrame.Create(session, 0).EnemyPosition(first), LeftPressed = true,
            IsMouseOverLogicalCanvas = true, TextEntered = ""
        };
        var checksum = SessionChecksum.Compute(session, 0);
        foreach (var index in new[] { 0, 1, 2, 0, 1 })
        {
            if (ui.HandleGameplayInput(input, session) == UiAction.None) session.HandleWorldInput(input);
            Check.Equal(session.Enemies[index], ui.SelectedEnemyIntelTarget(session)!,
                "repeated clicks visit each overlapping body once before wrapping");
        }
        Check.Equal(checksum, SessionChecksum.Compute(session, 0), "cycling through a crowd is local presentation state");
        first.ApplyHealthDamage(first.MaxHealth);
        Check.Equal(second, ui.SelectedEnemyIntelTarget(session)!, "a neighbor dying cannot reassign the pin");
        second.ApplyHealthDamage(second.MaxHealth);
        Check.True(ui.SelectedEnemyIntelTarget(session) is null, "a lost target releases the pin without selecting its neighbor");
    }

    private static void CrowdedMeters(GameContent content)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        var viewport = new Rectangle(0, GameConstants.TopBarHeight, GameConstants.MapWidth,
            GameConstants.LogicalHeight - GameConstants.TopBarHeight);
        var layout = new EnemyMeterLayout();
        // A mixed horizontal wave queue and a vertical queue converging at a bend.
        Vector2[] positions = [new(345, 250), new(325, 250), new(305, 250), new(286, 250), new(266, 250),
            new(246, 250), new(352, 250), new(315, 250), new(277, 250), new(240, 250), new(203, 250),
            new(640, 381), new(640, 379), new(640, 386), new(640, 370), new(640, 351), new(640, 361),
            new(640, 342), new(640, 323), new(640, 357), new(640, 338), new(635, 386), new(617, 386),
            new(616, 386), new(640, 382), new(640, 380), new(820, 220)];
        for (var i = 0; i < positions.Length; i++)
            session.SpawnEnemy(i is >= 6 and <= 10 or >= 21 and <= 25 ? "t4_aegis" : "t3_brute", 1, 1);
        var checksum = SessionChecksum.Compute(session, 0);
        var pin = session.Enemies[6];
        foreach (var selected in new EnemyInstance?[] { null, pin })
        {
            Arrange(selected);
            var frames = layout.Meters.ToArray();
            Check.Equal(positions.Length, frames.Length, "every visible owner keeps its durability meter");
            for (var i = 0; i < frames.Length; i++)
            {
                var frame = frames[i];
                Check.True(viewport.Contains(frame.Bounds), "the paired meter stays on the battlefield");
                if (frame.Owner.Shield > 0)
                    Check.True(frame.Shield.Left == frame.Health.Left && frame.Shield.Width == frame.Health.Width &&
                        frame.Shield.Bottom < frame.Health.Top, "shield and health stay aligned after staggering");
                Check.Equal(EnemyHudPresentation.MeterFrames(frame.Owner, positions[i],
                    EnemyModelArt.BodyRadius(frame.Owner)).Health.Width, frame.Health.Width,
                    "crowding and selection preserve each meter's full width");
                for (var j = 0; j < i; j++)
                    Check.True(!frames[j].Bounds.Intersects(frame.Bounds), "crowd meters leave each neighbor legible");
                for (var j = 0; j < positions.Length; j++)
                    Check.True(!frame.Bounds.Contains(positions[j].ToPoint()), "meters leave all reactor centers visible");
            }
            Arrange(selected);
            Check.True(frames.SequenceEqual(layout.Meters), "identical scenes keep their meter placements");
        }
        Check.Equal(checksum, SessionChecksum.Compute(session, 0), "meter layout only reads the simulation");

        void Arrange(EnemyInstance? selected)
        {
            layout.Begin(viewport, 0);
            for (var index = 0; index < positions.Length; index++)
                layout.Add(session.Enemies[index], positions[index], 0, viewport);
            layout.Arrange(selected);
        }
    }

    private static void MeterStrength(GameContent content)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        static int Width(EnemyInstance enemy) => EnemyHudPresentation.MeterWidth(enemy);

        foreach (var family in content.Enemies.Keys)
        {
            var standard = new EnemyInstance(1, content.Enemies[family], session.Map.Path, 1, 1);
            var elite = new EnemyInstance(2, content.Enemies[family], session.Map.Path, 1, 1, "Elite");
            var boss = new EnemyInstance(3, content.Enemies[family], session.Map.Path, 1, 1, "Boss");
            var stronger = new EnemyInstance(4, content.Enemies[family], session.Map.Path, 2, 1);
            Check.True(Width(standard) < Width(stronger), "more starting health lengthens the track");
            Check.True(Width(standard) < Width(elite) && Width(elite) < Width(boss),
                "the same family's Elite and Boss ranks have successively longer tracks");
            foreach (var enemy in new[] { standard, elite, boss })
            {
                var width = Width(enemy);
                enemy.ApplyHealthDamage(enemy.MaxHealth * .8f);
                enemy.GrantShield(100, 500);
                Check.Equal(width, Width(enemy), "damage and shield grants leave the track unchanged");
                enemy.AbsorbShield(enemy.Shield);
                Check.Equal(width, Width(enemy), "breaking the shield leaves the track unchanged");
            }
        }
    }

    private static void MeterStability(GameContent content)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        session.SpawnEnemy("t3_brute", 1, 1);
        session.SpawnEnemy("t3_brute", 1, 1);
        var owner = session.Enemies[0];
        var neighbor = session.Enemies[1];
        var viewport = new Rectangle(0, GameConstants.TopBarHeight, GameConstants.MapWidth,
            GameConstants.LogicalHeight - GameConstants.TopBarHeight);
        var lane = new EnemyMeterLayout();
        var time = 0f;
        var center = new Vector2(400, 300);
        var defaultFrame = EnemyHudPresentation.MeterFrames(owner, center, EnemyModelArt.BodyRadius(owner)).Health;
        var touching = defaultFrame.Top - (int)MathF.Ceiling(EnemyModelArt.CoreRadius(neighbor)) - 1;
        var side = Place(lane, touching + 1);
        Check.True(side.Center.X != defaultFrame.Center.X, "a blocking reactor moves the meter into a side column");
        foreach (var delta in new[] { 0, 1, -1, 1, -2, -4 })
            Check.Equal(side, Place(lane, touching + delta), "small changes in headroom cannot flicker the bar across the hull");
        Check.Equal(defaultFrame, Place(new EnemyMeterLayout(), touching - 1),
            "separate presentation views do not share a previous side");
        time = .3f;
        Check.Equal(side, Place(lane, touching + 1), "a sustained obstruction keeps the previous side");
        for (var i = 1; i <= 6; i++)
        {
            time += .02f;
            Check.Equal(side, Place(lane, touching - 6), "brief openings do not move the meter back and forth");
        }
        for (var i = 0; i < 30; i++)
            Check.Equal(side, Place(lane, touching - 6), "redrawing a paused scene cannot expire the hold");
        time += .3f;
        Check.Equal(defaultFrame, Place(lane, touching - 6), "sustained clear space restores the centered meter");
        Place(lane, touching + 1);
        lane.Begin(viewport, time);
        lane.Arrange(null);
        Check.Equal(defaultFrame, Place(lane, touching - 1), "an absent owner loses its placement preference");

        owner.GrantShield(10, 100);
        var normal = ReturnOverhead(1, animate: true);
        Check.True(normal.Distinct().Count() >= 4 && normal[^1] == defaultFrame,
            "a clear return from the side has visible intermediate positions and ends overhead");
        Check.True(normal.SequenceEqual(ReturnOverhead(2, animate: true)),
            "double speed keeps the same visible travel time");
        Check.True(ReturnOverhead(1, animate: false).All(frame => frame == defaultFrame),
            "Reduced Effects places the bar directly after the clearance delay");

        Rectangle[] ReturnOverhead(float speed, bool animate)
        {
            var layout = new EnemyMeterLayout();
            time = 0;
            var start = Place(layout, touching + 1);
            Check.True(start.Center.X != defaultFrame.Center.X && start.Width == defaultFrame.Width,
                "a shielded side meter retains its width");
            var path = new Rectangle[8];
            for (var i = 0; i <= path.Length; i++)
            {
                time = .25f + i * .02f * speed;
                layout.Begin(viewport, time, speed);
                layout.Add(owner, center, 0, viewport);
                layout.Arrange(null, animate);
                var pair = layout.Meters[0];
                Check.True(pair.Health.Width == start.Width && pair.Shield.Width == start.Width &&
                    pair.Health.X == pair.Shield.X && pair.Health.Top - pair.Shield.Bottom == 1,
                    "health and shield travel as one pair");
                if (i == 0) continue;
                path[i - 1] = pair.Health;
                layout.Begin(viewport, time, speed);
                layout.Add(owner, center, 0, viewport);
                layout.Arrange(null, animate);
                Check.Equal(pair, layout.Meters[0], "a paused glide stays on the same pixel");
            }
            return path;
        }

        Rectangle Place(EnemyMeterLayout layout, int neighborY)
        {
            layout.Begin(viewport, time);
            layout.Add(owner, center, 0, viewport);
            layout.Add(neighbor, new Vector2(center.X, neighborY), 0, viewport);
            layout.Arrange(null);
            return layout.Meters[0].Health;
        }
    }

    private static void MeterOwnership(GameContent content)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        for (var i = 0; i < 2; i++)
        {
            session.SpawnEnemy("t3_brute", 1, 1);
            session.Enemies[^1].GrantShield(20, 100);
        }
        var viewport = new Rectangle(0, GameConstants.TopBarHeight, GameConstants.MapWidth,
            GameConstants.LogicalHeight - GameConstants.TopBarHeight);
        var layout = new EnemyMeterLayout();
        var offsets = new Dictionary<EnemyInstance, Point>();
        var checksum = SessionChecksum.Compute(session, 0);
        for (var frame = 0; frame < 60; frame++)
        {
            var center = new Vector2(400 + frame, 300 + frame * .5f);
            layout.Begin(viewport, frame / 60f);
            // Identical positions with alternating draw order expose slot exchanges.
            layout.Add(session.Enemies[frame % 2], center, 0, viewport);
            layout.Add(session.Enemies[1 - frame % 2], center, 0, viewport);
            layout.Arrange(null);
            Check.True(!layout.Meters[0].Bounds.Intersects(layout.Meters[1].Bounds),
                "held meters never share a slot");
            foreach (var meter in layout.Meters)
            {
                var natural = EnemyHudPresentation.MeterFrames(meter.Owner, center,
                    EnemyModelArt.BodyRadius(meter.Owner)).Health;
                var offset = meter.Health.Center - natural.Center;
                if (frame == 0) offsets.Add(meter.Owner, offset);
                Check.Equal(offsets[meter.Owner], offset, "each moving enemy keeps its own relative slot");
                Check.Equal(1, meter.Health.Top - meter.Shield.Bottom, "subpixel motion preserves the shield gap");
            }
        }
        var owner = session.Enemies[0];
        var blocker = session.Enemies[1];
        var held = layout.Meters.Single(meter => meter.Owner == owner);
        layout.Begin(viewport, 1);
        layout.Add(owner, held.Position, 0, viewport);
        layout.Add(blocker, held.Health.Center.ToVector2(), 0, viewport);
        layout.Arrange(null);
        Check.True(!layout.Meters[0].Bounds.Contains(held.Health.Center) &&
            !layout.Meters[0].Bounds.Intersects(layout.Meters[1].Bounds),
            "a reactor entering a held slot forces an immediate safe move");
        Check.Equal(checksum, SessionChecksum.Compute(session, 0), "meter reservations are local to the renderer");
    }

    private static void SelectedInspection(GameContent content)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        var ui = new UIManager(null!);
        session.SpawnEnemy("t2_runner", 1, 1);
        session.SpawnEnemy("t3_brute", 1, 1);
        var first = session.Enemies[0];
        var second = session.Enemies[1];
        first.SetSandboxPathDistance(150, session.Map.Path);
        second.SetSandboxPathDistance(280, session.Map.Path);
        var checksum = SessionChecksum.Compute(session, 0);
        Input(Presented(first), click: true);
        Check.Equal(first, ui.SelectedEnemyIntelTarget(session)!, "click pins a live enemy for inspection");
        Check.Equal(checksum, SessionChecksum.Compute(session, 0), "enemy selection is local UI state and cannot change simulation checksums");
        first.SetSandboxPathDistance(220, session.Map.Path);
        first.ApplyHealthDamage(1);
        Input(new Vector2(1100, 600));
        Check.Equal(first, ui.EnemyIntelTarget(session, new Vector2(1100, 600))!, "moving into Intel keeps the moving, damaged enemy selected");
        Input(Presented(second));
        Check.Equal(first, ui.EnemyIntelTarget(session, Presented(second))!, "hovering another enemy does not replace a pinned target");
        Input(Presented(second), click: true);
        Check.Equal(second, ui.SelectedEnemyIntelTarget(session)!, "clicking another enemy changes the pinned target");
        Input(new Vector2(1100, 600), click: true);
        Check.Equal(second, ui.SelectedEnemyIntelTarget(session)!, "clicking the Intel panel leaves selection intact");
        Input(new Vector2(1100, 600), right: true);
        Check.True(ui.SelectedEnemyIntelTarget(session) is null, "right click clears selection from anywhere");
        Input(Presented(first), click: true);
        Check.Equal(UiAction.None, Input(Vector2.Zero, escape: true), "Escape clears enemy selection before pausing");
        Check.True(ui.SelectedEnemyIntelTarget(session) is null, "Escape releases the pinned target");
        Check.Equal(UiAction.Pause, Input(Vector2.Zero, escape: true), "a subsequent Escape preserves the existing pause behavior");
        Input(Presented(first), click: true);
        Input(new Vector2(450, 350), click: true);
        Check.True(ui.SelectedEnemyIntelTarget(session) is null, "clicking empty battlefield clears selection");
        Input(Presented(first), click: true);
        session.BeginPlacement("needle_turret");
        Check.True(ui.SelectedEnemyIntelTarget(session) is null, "tower placement releases enemy inspection");
        Input(Presented(second), click: true);
        Check.True(ui.SelectedEnemyIntelTarget(session) is null, "placement clicks cannot select enemies");
        session.CancelPlacement();
        Input(Presented(first), click: true);
        session.BeginEmergencyPlacement();
        Check.True(ui.SelectedEnemyIntelTarget(session) is null, "tactical placement releases enemy inspection");
        session.CancelPlacement();
        Check.True(session.TryPlaceTower("needle_turret", new Vector2(270, 350)), "inspection fixture uses a legal tower foundation");
        var tower = session.SelectedTower!;
        session.CancelPlacement();
        Input(Presented(first), click: true);
        Check.Equal(first, ui.SelectedEnemyIntelTarget(session)!, "an enemy click replaces a selected tower");
        Check.True(session.SelectedTower is null, "enemy selection leaves no tower receiving hidden hotkey actions");
        Input(tower.Position, click: true);
        Check.True(ui.SelectedEnemyIntelTarget(session) is null && session.SelectedTower == tower,
            "clicking a tower clears enemy selection and preserves its existing controls");
        Input(Presented(first), click: true);
        first.ApplyHealthDamage(first.MaxHealth);
        Check.True(ui.SelectedEnemyIntelTarget(session) is null, "dead enemies release pinned inspection");
        Input(Presented(second), click: true);
        second.SetSandboxPathDistance(session.Map.Path.TotalLength, session.Map.Path);
        second.UpdateMovement(0, session.Map.Path);
        Check.True(ui.SelectedEnemyIntelTarget(session) is null, "escaped enemies release pinned inspection");
        session.SpawnEnemy("t2_runner", 1, 1);
        var third = session.Enemies.Last();
        third.SetSandboxPathDistance(150, session.Map.Path);
        Input(Presented(third), click: true);
        session.ResetSandboxExperiment();
        Check.True(ui.SelectedEnemyIntelTarget(session) is null, "removed sandbox targets cannot leave stale inspection");
        session.SpawnEnemy("t2_runner", 1, 1);
        var replacement = session.Enemies.Single();
        replacement.SetSandboxPathDistance(150, session.Map.Path);
        Input(Presented(replacement), click: true);
        var next = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        next.SpawnEnemy("t2_runner", 1, 1);
        Check.True(ui.SelectedEnemyIntelTarget(next) is null, "a new session cannot inherit enemy selection through reused IDs");

        Vector2 Presented(EnemyInstance enemy) => PresentationFrame.Create(session, 0).EnemyPosition(enemy);
        UiAction Input(Vector2 position, bool click = false, bool right = false, bool escape = false)
        {
            var input = default(InputSnapshot) with
            {
                MousePosition = position, LeftPressed = click, RightPressed = right,
                EscapePressed = escape, IsMouseOverLogicalCanvas = true, TextEntered = ""
            };
            var action = ui.HandleGameplayInput(input, session);
            if (action == UiAction.None) session.HandleWorldInput(input);
            return action;
        }
    }
}
