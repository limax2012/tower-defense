using Microsoft.Xna.Framework;

namespace MaximalBastion.Rendering;

public static partial class EnemyModelArt
{
    internal static Color ApplyHit(Color original, float pulse)
    {
        var amount = float.IsFinite(pulse) ? Math.Clamp(pulse, 0, 1) * .33f : 0;
        return amount <= 0 ? original : Color.Lerp(original, ColorPalette.EnemyHitHighlight, amount);
    }
}
