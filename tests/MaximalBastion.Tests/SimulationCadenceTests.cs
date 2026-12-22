using MaximalBastion.Combat;
using MaximalBastion.Data;
using MaximalBastion.Enemies;
using MaximalBastion.Multiplayer;
using MaximalBastion.Rendering;
using MaximalBastion.Towers;

namespace MaximalBastion.Tests;

internal static class SimulationCadenceTests
{
    private const int Hz = DeterministicSessionRunner.SimulationTicksPerSecond;

    public static void Run()
    {
        var content = new ContentLoader(Path.Combine(AppContext.BaseDirectory, "ContentData")).Load();
        var prism = Prism(content, 0, 1);
        Check.Equal(328, prism.Attacks, "Rapid Beam and Chain Beam attacks over 3,600 reference steps");
        var combat = Combat(content, 0, 1);
        foreach (var fps in new[] { 30, 60, 120, 144, -1 })
        {
            foreach (var speed in new[] { 1, 2 })
            {
                Check.Equal(prism, Prism(content, fps, speed), $"Prism at {fps} fps and {speed}x");
                Check.True(combat.SequenceEqual(Combat(content, fps, speed)), $"Combat at {fps} fps and {speed}x");
            }
            Check.True(combat.SequenceEqual(Combat(content, fps, 0)), $"Mid-wave speed changes at {fps} fps");
            Network(content, fps);
        }
        FrameBoundaries(content);
    }

    // Positive rates are steady. The irregular pattern adds up to exactly one wall second.
    private static IEnumerable<double> Seconds(int fps)
    {
        if (fps > 0)
        {
            for (var frame = 0; frame < fps; frame++) yield return 1d / fps;
            yield break;
        }
        for (var group = 0; group < 5; group++)
            foreach (var ms in new[] { 4, 7, 16, 33, 120, 9, 11 }) yield return ms / 1000d;
    }

    private static (int Attacks, float Health, string State) Prism(GameContent content, int fps, int speed)
    {
        var session = new GameSession(content);
        var prism = new TowerInstance(1, content.Towers["prism_beam"], session.Map.Path.GetPosition(0));
        Check.True(prism.TryChooseDoctrine("prism_frequency") && prism.TrySpecialize("spectrum_split"),
            "Rapid Beam and Chain Beam are both equipped");
        session.Towers.Add(prism);
        var target = new EnemyInstance(1, content.Enemies["t1_crawler"], session.Map.Path, 10_000, 0);
        session.Enemies.Add(target);
        var attacks = 0;
        session.TowerFired += _ => attacks++;
        session.SetSpeed(speed);
        if (fps == 0) new DeterministicSessionRunner(session).RunTicks(60 * Hz);
        else
            for (var second = 0; second < 60 / speed; second++)
                foreach (var frame in Seconds(fps)) session.Update(frame);
        session.SetSpeed(1);
        return (attacks, target.Health, SessionChecksum.Compute(session, 60 * Hz));
    }

    private sealed record Boundary(string State, int Attacks, int Spawns, int Impacts, int Credits,
        int Lives, float Health, float Contribution, int Charges, int Triggers, int Protocols);

    private static List<Boundary> Combat(GameContent content, int fps, int speed)
    {
        var session = new GameSession(content, "foundry_loop");
        var reference = new DeterministicSessionRunner(session);
        session.Economy.AddCredits(3000);
        int attacks = 0, spawns = 0, impacts = 0, ticks = 0;
        var boundaries = new List<Boundary>();
        session.TowerFired += _ => attacks++;
        session.EnemySpawned += _ => spawns++;
        session.WeaponImpacted += _ => impacts++;
        void Apply(GameCommand command) =>
            Check.True(GameCommandProcessor.Apply(session, command with { PlayerId = 1 }).Accepted, command.Type.ToString());
        Apply(new() { Type = GameCommandType.PlaceTower, TowerDefinitionId = "ember_coil", X = 45, Y = 200 });
        Apply(new() { Type = GameCommandType.PlaceTower, TowerDefinitionId = "frost_spire", X = 190, Y = 190 });
        Apply(new() { Type = GameCommandType.PlaceGenerator, X = 220, Y = 350 });
        Apply(new() { Type = GameCommandType.DeployEmergencyDefense, X = 90, Y = 104 });
        Apply(new() { Type = GameCommandType.StartWave });
        // Keep the wave live across a full production cycle while ordinary groups engage the defenses.
        session.SpawnEnemy("t5_regenerator", 100, .1f);
        var target = session.Enemies.Single();
        session.DamageResolver.Apply(target, new DamagePayload { Damage = 500 });
        for (var block = 0; block < 20; block++)
        {
            var rate = speed == 0 ? 1 + block % 2 : speed;
            Apply(new() { Type = GameCommandType.SetSpeed, Speed = rate });
            if (block == 1) Apply(new() { Type = GameCommandType.OverdriveTower, EntityId = 1 });
            if (block == 3) Apply(new() { Type = GameCommandType.ToggleAutoProtocol, EntityId = 2 });
            if (fps == 0) reference.RunTicks(2 * Hz);
            else
            {
                for (var second = 0; second < 2 / rate; second++)
                    foreach (var frame in Seconds(fps)) session.Update(frame, _ => ticks++);
                Check.Equal((block + 1) * 2 * Hz, ticks, "one transition callback per game step");
            }

            // Speed is transport metadata for this comparison, retained by the real co-op checksum.
            session.SetSpeed(1);
            var stats = session.Statistics;
            boundaries.Add(new(SessionChecksum.Compute(session, (block + 1) * 2 * Hz), attacks, spawns, impacts,
                session.Economy.Credits, session.Economy.Lives, target.Health, stats.Towers.Sum(x => x.ContributionDamage),
                stats.GeneratedCharges, stats.EmergencyTriggers, stats.ProtocolActivations));
        }
        Check.True(boundaries[^1] is { Attacks: > 0, Spawns: > 1, Impacts: > 0, Contribution: > 0,
            Charges: > 0, Triggers: > 0, Protocols: > 0 }, "the scenario exercised all combat systems");
        return boundaries;
    }

    private static void Network(GameContent content, int fps)
    {
        var session = new GameSession(content);
        session.ConfigureCoOp(1);
        var runner = new DeterministicSessionRunner(session);
        var applied = 0;
        session.WaveStarted += _ => applied++;
        void Schedule(int tick, GameCommand command) => Check.True(runner.Schedule(tick, command with
            { Sequence = tick + 1, PlayerId = 1 }), "schedule synchronized command");
        Schedule(0, new() { Type = GameCommandType.StartWave });
        Schedule(60, new() { Type = GameCommandType.SetSpeed, Speed = 2 });
        Schedule(120, new() { Type = GameCommandType.SetPaused, Paused = true });
        Schedule(180, new() { Type = GameCommandType.SetPaused, Paused = false });
        Schedule(240, new() { Type = GameCommandType.SetSpeed, Speed = 1 });
        for (var second = 0; second < 5; second++)
            foreach (var frame in Seconds(fps)) runner.Advance(frame);
        var expected = new GameSession(content);
        expected.ConfigureCoOp(2);
        expected.StartNextWave();
        new DeterministicSessionRunner(expected).RunTicks(360);
        Check.Equal(300L, runner.Tick, "one network tick per real 60th including pause");
        Check.Equal(1, applied, "a queued wave command is consumed once");
        Check.Equal(SessionChecksum.Compute(expected, 300), SessionChecksum.Compute(session, runner.Tick),
            "each double-speed network tick simulates two ordinary steps");
    }

    private static void FrameBoundaries(GameContent content)
    {
        var session = new GameSession(content);
        var ticks = 0;
        void Step(GameSession _) => ticks++;
        session.Update(1d / 120, Step);
        var before = SessionChecksum.Compute(session, 0);
        session.Update(double.NaN, Step);
        session.Update(double.PositiveInfinity, Step);
        session.Update(-1, Step);
        Check.Equal(0, ticks, "invalid samples and partial frames do not advance combat");
        Check.Equal(before, SessionChecksum.Compute(session, 0), "presentation time stays out of checksums");
        session.SetSpeed(2);
        session.Update(1d / 240, Step);
        Check.Equal(1, ticks, "changing speed preserves the accumulated half step");
        session.Update(1d / 240, Step);
        var presentation = PresentationFrame.Create(session, session.PresentationLeadSeconds);
        Check.True(Math.Abs(presentation.LeadSeconds - 1d / 120) < 1e-7, "presentation scales elapsed time only once");
        session.Update(100, Step);
        Check.Equal(31, ticks, "a long stall consumes at most a quarter second at double speed");
        session.Update(1d / 240, Step);
        Check.Equal(32, ticks, "no catch-up debt after a stall");
    }
}
