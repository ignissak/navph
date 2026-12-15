using System.Collections.Generic;
using UnityEngine;

// Pixel-art key caps and gamepad buttons for the control hints. Like PixelArrowSprites they are
// drawn into point-filtered textures: the fonts have no button glyphs and there is no controller art.
// One mask character is one texel; '.' is transparent.
public static class KeyGlyphs
{
    public const int Size = 13; // round gamepad buttons, D-pad and sticks

    public enum Face { North, South, West, East }

    static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    static readonly Color32 Rim = new Color32(0x0A, 0x06, 0x10, 0xFF);
    static readonly Color32 Body = new Color32(0x2E, 0x2A, 0x38, 0xFF);
    static readonly Color32 Light = new Color32(0xE8, 0xE2, 0xF0, 0xFF);
    static readonly Color32 Shade = new Color32(0x9C, 0x8E, 0xAC, 0xFF);
    public static readonly Color KeyInk = new Color32(0x12, 0x08, 0x1F, 0xFF);

    static readonly string[] Circle =
    {
        "....ooooo....",
        "..oo#####oo..",
        ".o#########o.",
        ".o#########o.",
        "o###########o",
        "o###########o",
        "o###########o",
        "o###########o",
        "o###########o",
        ".o#########o.",
        ".o#########o.",
        "..oo#####oo..",
        "....ooooo....",
    };

    static readonly string[] Plus =
    {
        "....ooooo....",
        "....o###o....",
        "....o###o....",
        "....o###o....",
        "ooooo###ooooo",
        "o###########o",
        "o###########o",
        "o###########o",
        "ooooo###ooooo",
        "....o###o....",
        "....o###o....",
        "....o###o....",
        "....ooooo....",
    };

    // 5x7 letters.
    static readonly Dictionary<char, string[]> Letters = new Dictionary<char, string[]>
    {
        ['A'] = new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
        ['B'] = new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." },
        ['X'] = new[] { "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#" },
        ['Y'] = new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." },
        ['L'] = new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" },
        ['R'] = new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" },
        ['1'] = new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." },
    };

    // 7x7 PlayStation symbols.
    static readonly string[] Triangle = { ".......", "...#...", "..#.#..", "..#.#..", ".#...#.", ".#...#.", "#######" };
    static readonly string[] Ring = { "..###..", ".#...#.", "#.....#", "#.....#", "#.....#", ".#...#.", "..###.." };
    static readonly string[] Cross = { "#.....#", ".#...#.", "..#.#..", "...#...", "..#.#..", ".#...#.", "#.....#" };
    static readonly string[] Square = { "#######", "#.....#", "#.....#", "#.....#", "#.....#", "#.....#", "#######" };
    static readonly string[] Lines = { "#######", ".......", "#######", ".......", "#######" };

    static readonly Color32[] XboxColors =
    {
        new Color32(0xF2, 0xC2, 0x32, 0xFF), // Y
        new Color32(0x5D, 0xC2, 0x1E, 0xFF), // A
        new Color32(0x2D, 0x8C, 0xF0, 0xFF), // X
        new Color32(0xE5, 0x3A, 0x3A, 0xFF), // B
    };
    static readonly char[] XboxLetters = { 'Y', 'A', 'X', 'B' };

    static readonly Color32[] PlayStationColors =
    {
        new Color32(0x3E, 0xC9, 0xA7, 0xFF), // Triangle
        new Color32(0x7E, 0xA8, 0xF8, 0xFF), // Cross
        new Color32(0xE5, 0x8C, 0xC8, 0xFF), // Square
        new Color32(0xF0, 0x56, 0x6C, 0xFF), // Circle
    };
    static readonly string[][] PlayStationSymbols = { Triangle, Cross, Square, Ring };

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    // Light keyboard key, 9-sliced: 2 texel rim, the bottom 2 rows shaded like a key's front edge.
    public static Sprite KeyCap => Get("KeyCap", () =>
    {
        char[][] g = RoundRect(9, 9);
        for (int x = 1; x < 8; x++) g[6][x] = g[7][x] = 's';
        return Bake("KeyCap", g, new Vector4(2, 3, 2, 2), ('o', Rim), ('#', Light), ('s', Shade));
    });

    public static Sprite Button(Face face, bool playStation)
    {
        int i = (int)face;
        return Get($"Face{face}{playStation}", () =>
        {
            char[][] g = Grid(Circle);
            if (playStation) Stamp(g, PlayStationSymbols[i], 3, 3, 's');
            else Stamp(g, Letters[XboxLetters[i]], 4, 3, 's');
            Color32 symbol = playStation ? PlayStationColors[i] : XboxColors[i];
            return Bake($"Face{face}", g, Vector4.zero, ('o', Rim), ('#', Body), ('s', symbol));
        });
    }

    public static Sprite Shoulder(bool right, bool playStation) => Get($"Shoulder{right}{playStation}", () =>
    {
        char[][] g = RoundRect(17, 11);
        Stamp(g, Letters[right ? 'R' : 'L'], 3, 2, 's');
        Stamp(g, Letters[playStation ? '1' : 'B'], 9, 2, 's');
        return Bake("Shoulder", g, Vector4.zero, ('o', Rim), ('#', Body), ('s', Light));
    });

    public static Sprite Menu => Get("Menu", () =>
    {
        char[][] g = Grid(Circle);
        Stamp(g, Lines, 3, 4, 's');
        return Bake("Menu", g, Vector4.zero, ('o', Rim), ('#', Body), ('s', Light));
    });

    public static Sprite DPad => Get("DPad", () =>
    {
        char[][] g = Grid(Plus);
        return Bake("DPad", g, Vector4.zero, ('o', Rim), ('#', Shade));
    });

    public static Sprite Stick(bool right) => Get($"Stick{right}", () =>
    {
        char[][] g = Grid(Circle);
        Stamp(g, Letters[right ? 'R' : 'L'], 4, 3, 's');
        return Bake("Stick", g, Vector4.zero, ('o', Rim), ('#', Shade), ('s', Rim));
    });

    // == null rather than TryGetValue alone, so a sprite destroyed with the previous Play session is rebuilt.
    static Sprite Get(string id, System.Func<Sprite> build)
    {
        if (cache.TryGetValue(id, out Sprite sprite) && sprite != null) return sprite;
        return cache[id] = build();
    }

    static char[][] Grid(string[] mask)
    {
        var g = new char[mask.Length][];
        for (int y = 0; y < mask.Length; y++) g[y] = mask[y].ToCharArray();
        return g;
    }

    static char[][] RoundRect(int w, int h)
    {
        var g = new char[h][];
        for (int y = 0; y < h; y++)
        {
            g[y] = new char[w];
            for (int x = 0; x < w; x++)
            {
                bool edgeX = x == 0 || x == w - 1, edgeY = y == 0 || y == h - 1;
                g[y][x] = edgeX && edgeY ? '.' : edgeX || edgeY ? 'o' : '#';
            }
        }
        return g;
    }

    static void Stamp(char[][] g, string[] mask, int left, int top, char c)
    {
        for (int y = 0; y < mask.Length; y++)
        for (int x = 0; x < mask[y].Length; x++)
            if (mask[y][x] == '#') g[top + y][left + x] = c;
    }

    // Row 0 of the grid is the top; texture row 0 is the bottom.
    static Sprite Bake(string name, char[][] g, Vector4 border, params (char key, Color32 color)[] palette)
    {
        int h = g.Length, w = g[0].Length;
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = name
        };
        var pixels = new Color32[w * h];
        for (int ty = 0; ty < h; ty++)
        for (int tx = 0; tx < w; tx++)
        {
            char c = g[h - 1 - ty][tx];
            Color32 color = Clear;
            foreach ((char key, Color32 value) in palette)
                if (key == c) color = value;
            pixels[ty * w + tx] = color;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
    }
}
