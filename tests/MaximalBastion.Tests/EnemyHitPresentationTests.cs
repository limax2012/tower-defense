using MaximalBastion.Combat;
using MaximalBastion.Data;
using MaximalBastion.Enemies;
using MaximalBastion.Multiplayer;
using MaximalBastion.Rendering;

namespace MaximalBastion.Tests;

internal static class EnemyHitPresentationTests
{
    public static void Run()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        PulseTiming();
        RapidHealthHits(content);
        ShieldAndHealthDamage(content);
        ImmortalTargetAndTimerDecay(content);
        RestoredHitAge(content);
        PausedPresentationAndReadIsolation(content);
        SessionReplacement(content);
    }

    private static void PulseTiming()
    {
        foreach (var age in new[] { float.NaN, float.NegativeInfinity, float.PositiveInfinity, -.01f, .12f, 1f })
            Check.Equal(0f, EnemyHitPresentation.Pulse(age), "inactive or invalid hit ages produce no body response");
        Check.Equal(0f, EnemyHitPresentation.Pulse(0), "the body response starts without a discontinuous flash");
        Check.Nearly(.5f, EnemyHitPresentation.Pulse(.0125f), "the body response reaches half strength midway through onset");
        Check.Nearly(1, EnemyHitPresentation.Pulse(.025f), "the body response peaks after its short onset");
        Check.Nearly(.42045f, EnemyHitPresentation.Pulse(.0725f), "the body response fades below half strength midway through release");
        for (var sample = 0; sample <= 120; sample++)
        {
            var pulse = EnemyHitPresentation.Pulse(sample / 1000f);
            Check.True(float.IsFinite(pulse) && pulse >= 0 && pulse <= 1,
                "the complete hit envelope stays finite and bounded");
        }
    }

    private static void RapidHealthHits(GameContent content)
    {
        var (singleSession, single) = CreateEnemy(content);
        var (rapidSession, rapid) = CreateEnemy(content);
        var singleTimeline = new EnemyVisualTimeline();
        var rapidTimeline = new EnemyVisualTimeline();
        singleTimeline.Observe(singleSession, 0);
        rapidTimeline.Observe(rapidSession, 0);
        Hit(singleSession, single, 1);
        Hit(rapidSession, rapid, 1);
        singleTimeline.Observe(singleSession, .1f);
        rapidTimeline.Observe(rapidSession, .1f);

        for (var hit = 0; hit < 9; hit++)
        {
            var time = .105f + hit * .01f;
            Hit(rapidSession, rapid, 1);
            singleTimeline.Observe(singleSession, time);
            rapidTimeline.Observe(rapidSession, time);
            var expected = singleTimeline.Feedback(single, time).HealthHit;
            var actual = rapidTimeline.Feedback(rapid, time).HealthHit;
            Check.Nearly(expected, actual, "rapid damage shares the current response without restarting or stacking it");
            if (hit == 2)
                Check.Nearly(1, actual, "rapid hits cannot keep the body response trapped in its onset");
        }
        Check.Nearly(single.Health - 9, rapid.Health, "presentation coalescing preserves every health-damage application");
        rapidTimeline.Observe(rapidSession, .225f);
        Check.Equal(0f, rapidTimeline.Feedback(rapid, .225f).HealthHit,
            "coalesced hits leave no queued or extended response after the original duration");

        Hit(rapidSession, rapid, 1);
        rapidTimeline.Observe(rapidSession, .24f);
        Check.Equal(0f, rapidTimeline.Feedback(rapid, .24f).HealthHit,
            "a later health hit starts a fresh onset");
        Check.Nearly(.5f, rapidTimeline.Feedback(rapid, .2525f).HealthHit,
            "a later response rises independently after the previous response expires");
    }

    private static void ShieldAndHealthDamage(GameContent content)
    {
        var (session, enemy) = CreateEnemy(content, "t4_aegis");
        enemy.GrantShield(100, 100);
        var initialHealth = enemy.Health;
        var timeline = new EnemyVisualTimeline();
        timeline.Observe(session, 0);
        Hit(session, enemy, 10, ignoreShield: false);
        timeline.Observe(session, .1f);
        Check.Nearly(initialHealth, enemy.Health, "a shield-only impact preserves health");
        Check.Nearly(1, timeline.Feedback(enemy, .1f).ShieldImpact,
            "shield-only damage retains its existing shield response");
        Check.Equal(0f, timeline.Feedback(enemy, .125f).HealthHit,
            "shield-only damage does not illuminate body armor");

        Hit(session, enemy, enemy.Shield + 5, ignoreShield: false);
        timeline.Observe(session, .2f);
        Check.Nearly(initialHealth - 5, enemy.Health, "shield overflow applies the remaining damage to health");
        Check.Nearly(1, timeline.Feedback(enemy, .2f).ShieldBreak,
            "a health hit that depletes a shield preserves the shield-break response");
        Check.Nearly(1, timeline.Feedback(enemy, .225f).HealthHit,
            "damage that reaches health also produces the bounded body response");
    }

    private static void RestoredHitAge(GameContent content)
    {
        var (session, enemy) = CreateEnemy(content);
        Hit(session, enemy, 1);
        enemy.TickRuntimeTimers(.05f);
        var before = SessionChecksum.Compute(session, 0);
        var timeline = new EnemyVisualTimeline();
        timeline.Observe(session, 4);
        Check.Nearly(EnemyHitPresentation.Pulse(.05f), timeline.Feedback(enemy, 4).HealthHit,
            "a newly observed recent hit resumes at its existing age");
        Check.Equal(before, SessionChecksum.Compute(session, 0),
            "restoring a body response does not consume or modify gameplay damage timers");

        enemy.TickRuntimeTimers(.1f);
        var expiredTimeline = new EnemyVisualTimeline();
        expiredTimeline.Observe(session, 8);
        Check.Equal(0f, expiredTimeline.Feedback(enemy, 8).HealthHit,
            "a damaged enemy with an expired hit age does not flash when first observed");
        var (freshSession, fresh) = CreateEnemy(content);
        var freshTimeline = new EnemyVisualTimeline();
        freshTimeline.Observe(freshSession, 8);
        Check.Equal(0f, freshTimeline.Feedback(fresh, 8).HealthHit,
            "an untouched enemy's zero damage timer does not create a body response");
    }

    private static void ImmortalTargetAndTimerDecay(GameContent content)
    {
        var session = new GameSession(content, "foundry_loop", "normal", "sandbox_lab");
        Check.True(session.SpawnSandboxTargets("t3_brute", 1, 1, "Standard", true),
            "the hit-feedback fixture creates an immortal Sandbox target");
        var enemy = session.Enemies.Single();
        var timeline = new EnemyVisualTimeline();
        timeline.Observe(session, 0);
        Hit(session, enemy, 10);
        timeline.Observe(session, 0);
        session.Update(.025f);
        timeline.Observe(session, session.Statistics.SimulatedSeconds);
        Check.Nearly(enemy.MaxHealth, enemy.Health, "an immortal target retains full health after damage");
        Check.Nearly(1, timeline.Feedback(enemy, session.Statistics.SimulatedSeconds).HealthHit,
            "an immortal target still shows a real health-directed impact");

        for (var step = 0; step < 8; step++)
        {
            session.Update(.025f);
            var time = session.Statistics.SimulatedSeconds;
            timeline.Observe(session, time);
            if (time >= .12f)
                Check.Equal(0f, timeline.Feedback(enemy, time).HealthHit,
                    "normal simulation-driven damage-timer decay cannot create another body response");
        }
        Hit(session, enemy, 10);
        timeline.Observe(session, session.Statistics.SimulatedSeconds);
        session.Update(.0125f);
        timeline.Observe(session, session.Statistics.SimulatedSeconds);
        Check.Nearly(.5f, timeline.Feedback(enemy, session.Statistics.SimulatedSeconds).HealthHit,
            "a refreshed damage timer starts a later response on an immortal target");
    }

    private static void PausedPresentationAndReadIsolation(GameContent content)
    {
        var (session, enemy) = CreateEnemy(content);
        var timeline = new EnemyVisualTimeline();
        timeline.Observe(session, 0);
        Hit(session, enemy, 1);
        timeline.Observe(session, .1f);
        timeline.Observe(session, .1125f);
        var before = SessionChecksum.Compute(session, 0);
        var held = timeline.Feedback(enemy, .1125f).HealthHit;
        Check.Nearly(.5f, held, "the pause check begins during a visible onset");
        for (var frame = 0; frame < 12; frame++)
        {
            timeline.Observe(session, .11f, detailedMaterials: false);
            Check.Nearly(held, timeline.Feedback(enemy, .11f).HealthHit,
                "paused or slightly rewound presentation time cannot restart or advance a response");
        }
        Check.Equal(0f, timeline.Feedback(enemy, 10).HealthHit, "an expired response reads as inactive");
        Check.Nearly(held, timeline.Feedback(enemy, .1125f).HealthHit,
            "a future feedback query cannot consume or advance the retained presentation state");
        Check.Equal(before, SessionChecksum.Compute(session, 0),
            "observing and reading hit feedback cannot change synchronized gameplay state");
    }

    private static void SessionReplacement(GameContent content)
    {
        var (session, enemy) = CreateEnemy(content);
        var timeline = new EnemyVisualTimeline();
        timeline.Observe(session, 0);
        Hit(session, enemy, 1);
        timeline.Observe(session, .1f);
        Check.Nearly(1, timeline.Feedback(enemy, .125f).HealthHit,
            "the replaced session has an active body response");
        var (replacement, fresh) = CreateEnemy(content);
        Check.Equal(enemy.Id, fresh.Id, "the replacement exercises reused enemy identifiers");
        timeline.Observe(replacement, 0);
        Check.Equal(1, timeline.Count, "a replacement session rebuilds a bounded enemy presentation cache");
        Check.Equal(0f, timeline.Feedback(fresh, .025f).HealthHit,
            "reused enemy identifiers do not inherit the previous session's hit response");
    }

    private static (GameSession Session, EnemyInstance Enemy) CreateEnemy(GameContent content,
        string enemyId = "t3_brute")
    {
        var session = new GameSession(content, "foundry_loop", "normal", "standard");
        session.SpawnEnemy(enemyId, 1, 1);
        return (session, session.Enemies.Single());
    }

    private static void Hit(GameSession session, EnemyInstance enemy, float damage, bool ignoreShield = true) =>
        session.DamageResolver.Apply(enemy, new DamagePayload
        {
            Damage = damage, ArmorPierce = 1000, IgnoreShield = ignoreShield
        });
}
