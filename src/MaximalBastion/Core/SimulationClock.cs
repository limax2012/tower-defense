namespace MaximalBastion.Core;

/// <summary>Local frame scheduling only. Whole ticks drive gameplay, the fraction drives drawing.</summary>
internal struct SimulationClock
{
    public const int TicksPerSecond = 60;
    public const float StepSeconds = 1f / TicksPerSecond;
    private double _fraction;

    public readonly float RemainderSeconds => (float)(_fraction / TicksPerSecond);

    public int Accumulate(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0) return 0;
        var ticks = _fraction + seconds * TicksPerSecond;
        // Allow for floating-point roundoff when a frame ends exactly on a tick.
        var whole = (int)Math.Floor(ticks + 1e-9);
        _fraction = Math.Max(0, ticks - whole);
        return whole;
    }
}
