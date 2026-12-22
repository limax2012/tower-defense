using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MaximalBastion.Rendering;

public sealed partial class PrimitiveRenderer
{
    private readonly Texture2D _breakerShapes;
    private const int WaveSize = 198;
    private static readonly Rectangle WaveSource = new(0, 0, WaveSize, WaveSize);

    internal void BreakerWave(SpriteBatch batch, Vector2 center, float radius, float rotation, Color tint)
    {
        batch.Draw(_breakerShapes, center, WaveSource, tint, rotation, new Vector2(WaveSize * .5f),
            radius / (WaveSize * .5f), SpriteEffects.None, 0);
    }

    private static Texture2D CreateBreakerShapes(GraphicsDevice device)
    {
        const int height = WaveSize + FragmentSize + 2;
        var atlas = new Color[WaveSize * height];
        for (var y = 0; y < WaveSize; y++)
        for (var x = 0; x < WaveSize; x++)
        {
            var point = new Vector2(x + .5f, y + .5f) / (WaveSize * .5f) - Vector2.One;
            var radius = point.Length();
            if (radius >= 1 || radius <= .38f) continue;

            // A narrow compression front with a softer wake on its inner side.
            // Uneven breaks and shorter secondary ridges interrupt the silhouette.
            var angle = MathF.Atan2(point.Y, point.X);
            var facet = MathF.Abs(MathF.Sin(angle * 6 + .42f * MathF.Sin(angle * 5)));
            var depth = .958f - .038f * facet + .017f * MathF.Sin(angle * 3) - radius;
            var gaps = Smooth(-.92f, -.13f, MathF.Cos(angle * 7 + 1.25f * MathF.Sin(angle * 3)));
            var crest = Bell(depth, .026f) * (.13f + .87f * gaps);
            var wake = Bell(depth, depth > 0 ? .145f : .044f) * (.13f + .18f * gaps);
            var echo = .42f * Bell(depth - .128f - .045f * facet, .021f) * (1 - gaps);
            atlas[y * WaveSize + x] = Color.White * MathF.Min(1, crest + wake + echo);
        }
        FillArmorFragments(atlas, WaveSize);
        var texture = new Texture2D(device, WaveSize, height);
        texture.SetData(atlas);
        return texture;
    }

    private const int FragmentSize = 64;
    private static Rectangle FragmentSource(int variant) =>
        new(1 + variant * (FragmentSize + 2), WaveSize + 1, FragmentSize, FragmentSize);

    internal void ArmorFragment(SpriteBatch batch, Vector2 center, float length, float width,
        float rotation, int variant, Color tint)
    {
        batch.Draw(_breakerShapes, center, FragmentSource(variant), tint, rotation, new Vector2(FragmentSize * .5f),
            new Vector2(length, width) / FragmentSize, SpriteEffects.None, 0);
    }

    private static void FillArmorFragments(Color[] atlas, int stride)
    {
        // A broad metal face and torn edges with differently spaced points.
        Chip(0, [new(3, 13), new(25, 18), new(40, 2), new(38, 21), new(62, 11),
            new(48, 34), new(59, 44), new(35, 42), new(15, 62), new(4, 38), new(16, 35)]);
        Chip(1, [new(3, 25), new(24, 17), new(22, 4), new(34, 14), new(61, 2),
            new(47, 34), new(62, 32), new(39, 56), new(26, 43), new(6, 61), new(14, 35)]);
        Chip(2, [new(2, 4), new(25, 17), new(38, 6), new(37, 24), new(61, 14),
            new(55, 33), new(62, 55), new(41, 46), new(35, 61), new(10, 39), new(22, 37)]);

        void Chip(int variant, ReadOnlySpan<Vector2> outline)
        {
            var source = FragmentSource(variant);
            for (var y = 0; y < FragmentSize; y++)
            for (var x = 0; x < FragmentSize; x++)
            {
                var point = new Vector2(x + .5f, y + .5f);
                if (!Inside(outline, point)) continue;
                var shade = !Inside(outline, point - new Vector2(5, 7)) ? 1f :
                    !Inside(outline, point + new Vector2(3, 4)) ? .43f : .71f;
                atlas[(source.Y + y) * stride + source.X + x] = new Color(shade, shade, shade);
            }
        }

        static bool Inside(ReadOnlySpan<Vector2> outline, Vector2 point)
        {
            var inside = false;
            var a = outline[^1];
            foreach (var b in outline)
            {
                if ((a.Y > point.Y) != (b.Y > point.Y) &&
                    point.X < a.X + (point.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y))
                    inside = !inside;
                a = b;
            }
            return inside;
        }
    }
}
