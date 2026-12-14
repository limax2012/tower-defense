namespace MaximalBastion.Rendering;

/// <summary>Shared presentation geometry for tower models and their weapon effects.</summary>
public static class TowerTierVisuals
{
    public static int Stage(int level, bool apex) => apex ? 4 : Math.Clamp(level, 1, 3);
    public static float MountScale(int stage) => stage switch { 1 => .89f, 2 => .99f, 3 => 1.06f, _ => 1.12f };

    public static float FrostRotorRadius(int stage) => stage switch { 1 => .32f, 2 => .40f, 3 => .46f, _ => .52f };
    public static float FrostCoolantOffset(int stage) => stage switch { 1 => .56f, 2 => .68f, 3 => .79f, _ => .91f };
    public static float FrostCoolantLength(int stage) => stage switch { 1 => .26f, 2 => .31f, 3 => .42f, _ => .50f };
    public static int FrostCoolantBanks(int stage) => stage == 1 ? 2 : 4;
    public static float MortarBankOffset(int stage) => stage switch { 1 => .46f, 2 => .64f, 3 => .78f, _ => .89f };
    public static float EmberChamberRadius(int stage) => stage switch { 1 => .44f, 2 => .55f, 3 => .63f, _ => .67f };
    public static float EmberNozzleLength(int stage) => stage switch { 1 => .88f, 2 => .96f, 3 => 1.04f, _ => 1.12f };
    public static float ShardCoreRadius(int stage) => stage switch { 1 => .25f, 2 => .31f, 3 => .37f, _ => .43f };
    public static float ShardVaneCenter(int stage) => stage switch { 1 => .62f, 2 => .73f, 3 => .82f, _ => .91f };
    public static float ShardVaneSize(int stage) => stage switch { 1 => .26f, 2 => .29f, 3 => .30f, _ => .34f };
    public static float ShardVaneSplit(int stage) => stage < 3 ? 0 : stage == 3 ? .32f : .38f;
    public static float ShardReceiverRadius(int stage) => ShardVaneCenter(stage) + (stage < 3 ? .035f : -.015f);

    public static float PrismBarrelLength(int level, bool apex) => Stage(level, apex) switch
    {
        1 => 1.10f,
        2 => 1.18f,
        3 => 1.28f,
        _ => 1.38f
    };

    public static float PrismApertureWidth(int level, bool apex) => Stage(level, apex) switch
    {
        1 => .20f,
        2 => .23f,
        3 => .26f,
        _ => .30f
    };
}
