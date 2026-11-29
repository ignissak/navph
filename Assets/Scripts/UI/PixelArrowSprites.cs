using UnityEngine;

// Pixel-art arrow for the combo prompt, pointing up. Silkscreen has no arrow glyphs, so the
// arrow is drawn into a point-filtered 11x11 texture: the 9x9 shape plus a 1 px outline.
public static class PixelArrowSprites
{
    public const int Size = 11;

    static readonly string[] Mask =
    {
        "....#....",
        "...###...",
        "..#####..",
        ".#######.",
        "#########",
        "...###...",
        "...###...",
        "...###...",
        "...###...",
    };

    static Sprite fill, outline;

    // == null rather than ??=, so a sprite destroyed with the previous Play session is rebuilt.
    public static Sprite Fill { get { if (fill == null) fill = Build(false); return fill; } }
    public static Sprite Outline { get { if (outline == null) outline = Build(true); return outline; } }

    // Z rotation that turns the up arrow into `direction`.
    public static float Rotation(Direction direction) => direction switch
    {
        Direction.Left => 90f,
        Direction.Down => 180f,
        Direction.Right => -90f,
        _ => 0f
    };

    // x, y in mask space (0..8), y = 0 is the top row.
    static bool In(int x, int y) => x >= 0 && y >= 0 && x < 9 && y < 9 && Mask[y][x] == '#';

    static Sprite Build(bool asOutline)
    {
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = asOutline ? "ComboArrowOutline" : "ComboArrowFill"
        };
        var pixels = new Color32[Size * Size];
        for (int ty = 0; ty < Size; ty++)
        for (int tx = 0; tx < Size; tx++)
        {
            int mx = tx - 1;
            int my = Size - 2 - ty; // texture y = 0 is the bottom
            bool on = In(mx, my);
            for (int dy = -1; asOutline && !on && dy <= 1; dy++)
            for (int dx = -1; !on && dx <= 1; dx++)
                on = In(mx + dx, my + dy);
            pixels[ty * Size + tx] = on ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }
}
