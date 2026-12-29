using MaximalBastion.Combat;
using MaximalBastion.Effects;
using MaximalBastion.Enemies;
using MaximalBastion.Core;
using MaximalBastion.Towers;
using Microsoft.Xna.Framework;

namespace MaximalBastion.Rendering;

/// <summary>
/// Produces a smooth view of the next fraction of a deterministic
/// simulation tick. Presented values never mutate simulation state, enter snapshots,
/// or contribute to checksums.
/// </summary>
public readonly struct PresentationFrame
{
    private readonly GameSession _session;

    public float LeadSeconds { get; }
    public float TimeSeconds => _session.Statistics.SimulatedSeconds + LeadSeconds;

    private PresentationFrame(GameSession session, float leadSeconds)
    {
        _session = session;
        LeadSeconds = leadSeconds;
    }

    public static PresentationFrame Create(GameSession session, float gameLeadSeconds)
    {
        var lead = session.IsVictory || session.IsDefeat
            ? 0
            : Math.Clamp(gameLeadSeconds, 0, SimulationClock.StepSeconds);
        return new PresentationFrame(session, lead);
    }

    public Vector2 EnemyPosition(EnemyInstance enemy) => EnemyPositionAt(enemy, LeadSeconds);

    private Vector2 EnemyPositionAt(EnemyInstance enemy, float lead)
    {
        if (enemy.IsDead || enemy.HasEscaped) return enemy.Position;
        var distance = enemy.DistanceAlongPath + enemy.CurrentSpeed * lead;
        var position = lead <= 0 ? enemy.Position :
            _session.Map.Path.GetPosition(Math.Clamp(distance, 0, _session.Map.Path.TotalLength));
        var path = EnemyLocomotionPath.For(_session.Map);
        return position + path.VisualPosition(distance, EnemyLocomotion.MotionRadius(enemy), EnemyLocomotion.UsesTracks(enemy), EnemyLocomotion.UsesHeavyTracks(enemy)) - path.Position(distance);
    }

    public Vector2 ProjectilePosition(ProjectileInstance projectile) => ProjectilePosition(projectile, out _, out _);

    internal Vector2 ProjectilePosition(ProjectileInstance projectile, out Vector2 forward, out EnemyInstance? recipient)
    {
        recipient = projectile.Target is { IsDead: false, HasEscaped: false } ? projectile.Target : null;
        var homing = projectile.Kind == ProjectileKind.Homing && recipient is not null;
        var destination = homing ? recipient!.Position : projectile.AimPoint;
        var delta = destination - projectile.Position;
        forward = delta;
        if (projectile.IsExpired || projectile.Speed <= 0) return projectile.Position;
        var distance = delta.Length();
        var remaining = MathF.Max(0, distance - projectile.Speed * LeadSeconds);
        var position = LeadSeconds == 0 ? projectile.Position :
            distance < .001f ? destination : destination - delta * (remaining / distance);

        // Resolve contact and draw order during the final approach.
        const float approach = .18f;
        var fraction = 1 - remaining / (approach * projectile.Speed);
        if (fraction <= 0) return position;
        var end = homing ? EnemyPosition(recipient!) : PredictedSplashCenter(projectile, distance, out recipient);
        var offset = end - destination;
        if (distance > .001f)
            forward = delta / distance + offset * (6 * fraction * (1 - fraction) / (approach * projectile.Speed));
        return position + offset * MathHelper.SmoothStep(0, 1, fraction);
    }

    private Vector2 PredictedSplashCenter(ProjectileInstance projectile, float distance, out EnemyInstance? nearest)
    {
        nearest = null;
        var aim = projectile.AimPoint;
        if (projectile.Kind != ProjectileKind.ImpactPoint || projectile.SplashRadius <= 0) return aim;
        // Enemies move before projectiles. Estimate the closest eligible body at the
        // landing tick, including turns. An empty blast still lands on the ground.
        const float tick = DeterministicSessionRunner.FixedStepSeconds;
        var arrival = MathF.Ceiling(distance / (projectile.Speed * tick)) * tick;
        var best = projectile.SplashRadius * projectile.SplashRadius;
        var path = _session.Map.Path;
        foreach (var enemy in _session.Enemies)
        {
            if (enemy.IsDead || enemy.HasEscaped) continue;
            var advance = enemy.CurrentSpeed * arrival;
            var limit = projectile.SplashRadius + advance;
            if (Vector2.DistanceSquared(enemy.Position, aim) > limit * limit) continue;
            var along = enemy.DistanceAlongPath + advance;
            if (along >= path.TotalLength) continue;
            var gap = Vector2.DistanceSquared(path.GetPosition(along), aim);
            if (gap > best || gap == best && nearest is not null && enemy.Id >= nearest.Id) continue;
            best = gap;
            nearest = enemy;
        }
        // Mortars lead at launch. The nearest body sets draw order only, even if it changes mid-flight.
        if (nearest is null || projectile.Appearance.Resolve(_session, projectile.Payload.SourceTowerId).TowerId == "siege_mortar")
            return aim;
        return EnemyPositionAt(nearest, arrival);
    }

    public float EffectRemaining(EffectInstance effect) => MathF.Max(0, effect.Remaining - LeadSeconds);

    public Vector2 RicochetDestination(EffectInstance effect) => EffectTargetPosition(effect);

    public Vector2 EffectTargetPosition(EffectInstance effect) => EffectEnemyPosition(effect.TargetEnemy, effect.End);

    public Vector2 EffectSourcePosition(EffectInstance effect) => EffectEnemyPosition(effect.SourceEnemy, effect.Start);

    private Vector2 EffectEnemyPosition(EnemyInstance? target, Vector2 fallback)
    {
        if (target is null) return fallback;
        if (!target.IsDead && !target.HasEscaped) return EnemyPosition(target);

        // Retain the last displayed center when the target leaves active combat.
        var path = EnemyLocomotionPath.For(_session.Map);
        var distance = target.DistanceAlongPath;
        return target.Position + path.VisualPosition(distance, EnemyLocomotion.MotionRadius(target),
            EnemyLocomotion.UsesTracks(target), EnemyLocomotion.UsesHeavyTracks(target)) - path.Position(distance);
    }

    public float TowerScale(TowerInstance tower) => tower.VisualScaleAt(LeadSeconds);
}
