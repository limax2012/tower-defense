using MaximalBastion.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.UI;

public sealed partial class UIManager
{
    private enum ButtonSymbol { None, Lock, Check }

    internal const string ApexUnlockTooltipText = "Unlocked after wave 20.";
    private Rectangle _lockedApexButton;

    private static void DrawButtonSymbol(SpriteBatch batch, PrimitiveRenderer p, ButtonSymbol symbol, Vector2 center, Color color)
    {
        if (symbol == ButtonSymbol.Check)
        {
            p.MapSelectionCheck(batch, new Rectangle((int)center.X - 8, (int)center.Y - 8, 16, 16), color);
            return;
        }
        var x = (int)MathF.Round(center.X);
        var y = (int)MathF.Round(center.Y);
        p.DrawRect(batch, new Rectangle(x - 4, y - 1, 9, 7), color);
        p.Line(batch, new Vector2(x - 2, y - 1), new Vector2(x - 2, y - 5), color);
        p.Line(batch, new Vector2(x - 2, y - 5), new Vector2(x + 2, y - 5), color);
        p.Line(batch, new Vector2(x + 2, y - 5), new Vector2(x + 2, y - 1), color);
        p.FillRect(batch, new Rectangle(x, y + 1, 1, 2), color);
    }
}
