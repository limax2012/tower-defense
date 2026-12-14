using Microsoft.Xna.Framework;

namespace MaximalBastion.Rendering;

/// <summary>A short surface-light pulse measured in local presentation seconds.</summary>
internal static class EnemyHitPresentation
{
    internal const float DurationSeconds = .12f;
    internal const float RiseSeconds = .025f;

    internal static float Pulse(float elapsedSeconds)
    {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0 || elapsedSeconds >= DurationSeconds)
            return 0;
        if (elapsedSeconds < RiseSeconds)
            return MathHelper.SmoothStep(0, 1, elapsedSeconds / RiseSeconds);
        return MathF.Pow(1 - (elapsedSeconds - RiseSeconds) / (DurationSeconds - RiseSeconds), 1.25f);
    }
}
