using Microsoft.Xna.Framework;

namespace MaximalBastion.Rendering;

public static partial class EnemyModelArt
{
    internal static Color ApplyHit(Color original, float pulse, bool reduced)
    {
        var amount = float.IsFinite(pulse) ? Math.Clamp(pulse, 0, 1) * (reduced ? .33f : .42f) : 0;
        return amount <= 0 ? original : Color.Lerp(original, ColorPalette.EnemyHitHighlight, amount);
    }
}
