using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Builds the BarRoomsTest scene, its settings and tile set from the sheets in Assets/Sprites/World.
// Besides the sheets copied from the old game it draws the club's own tiles in code (walls, floors,
// disco floor, DJ booth and other props) in the GDD palette. This is placeholder art.
public static class BarRoomsSceneBuilder
{
    const string SpriteDir = "Assets/Sprites/World";
    const string DataDir = "Assets/Data/Club";
    const string SettingsPath = DataDir + "/RoomSettings.asset";
    const string TileSetPath = DataDir + "/ClubTileSet.asset";
    const string UnlitPath = DataDir + "/NeonUnlit.mat";
    const string ScenePath = "Assets/Scenes/BarRoomsTest.unity";
    const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
    const int PixelsPerUnit = 32;
    const int Cell = 32;

    [MenuItem("Tools/Build Bar Rooms Test Scene")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(DataDir))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            AssetDatabase.CreateFolder("Assets/Data", "Club");
        }

        var settings = LoadOrCreate<RoomSettings>(SettingsPath);
        var tiles = LoadOrCreate<ClubTileSet>(TileSetPath);

        // Sheets are numbered row by row from the top left, the same as in the contact sheets.
        var barTiles = SliceGrid("Bar_tiles", 3, 6);
        SliceGrid("walls", 13, 1);
        var floor = SliceGrid("floor", 3, 11);
        var bottles = SliceGrid("bottles", 1, 4);
        var toilets = SliceGrid("toaleta", 4, 1);
        SliceGrid("disco_floor_BW", 4, 1);
        var tables = SliceGrid("table", 4, 1);
        var stools = SliceGrid("bar_stool", 4, 1);
        SliceGrid("disco_floor", 1, 1);
        SliceGrid("disco_floor_2", 4, 1);

        // The club's own art, drawn in code.
        DrawFloorSheet($"{SpriteDir}/club_floors.png");
        DrawWallSheet($"{SpriteDir}/club_walls.png");
        DrawDiscoFloor($"{SpriteDir}/club_disco_floor.png", 0);
        DrawDiscoFloor($"{SpriteDir}/club_disco_floor_b.png", 1);
        DrawProps($"{SpriteDir}/club_props.png");

        tiles.roomFloors = SliceGrid("club_floors", 3, 1).ToArray();
        tiles.wallPieces = SliceGrid("club_walls", ClubTileSet.WallPiecesPerStyle, 3, Cell, Cell, SheetPad).ToArray();
        tiles.discoFloor = SliceGrid("club_disco_floor", 1, 1, 2 * Cell, 2 * Cell)[0];
        tiles.discoFloorB = SliceGrid("club_disco_floor_b", 1, 1, 2 * Cell, 2 * Cell)[0];
        tiles.props = SliceGrid("club_props", 14, 1).ToArray();
        tiles.discoBall = SliceGrid("disco_ball", 4, 1).ToArray();
        tiles.unlit = LoadOrCreateUnlit();
        tiles.rug = floor.GetRange(0, 9).ToArray();
        tiles.tables = tables.ToArray();
        tiles.stools = stools.ToArray();
        tiles.toilets = toilets.ToArray();
        tiles.bottles = new[] { bottles[0], bottles[1], bottles[2] };
        tiles.counterRing = barTiles.GetRange(0, 9).ToArray();
        EditorUtility.SetDirty(tiles);
        AssetDatabase.SaveAssets();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(0x12, 0x08, 0x1F, 0xFF);   // GDD 5.3 dark base
        cam.transparencySortMode = TransparencySortMode.CustomAxis;  // furniture and the player overlap by height
        cam.transparencySortAxis = new Vector3(0f, 1f, 0f);
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        camGo.AddComponent<UniversalAdditionalCameraData>();
        var ppc = camGo.AddComponent<PixelPerfectCamera>();
        ppc.assetsPPU = PixelsPerUnit;
        ppc.refResolutionX = 1920;
        ppc.refResolutionY = 1080;
        ppc.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture;
        camGo.AddComponent<CameraFollow>();

        var lightGo = new GameObject("Global Light 2D");
        var globalLight = lightGo.AddComponent<Light2D>();
        globalLight.lightType = Light2D.LightType.Global;
        globalLight.intensity = 0.45f;                       // a dark club, the coloured lights do the work
        globalLight.color = new Color(0.55f, 0.5f, 0.85f);

        var world = new ClubWorld(settings);
        var start = world.FindSpawnTile(world.RoomAtCell(0, 0));
        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath));
        player.transform.position = new Vector3(start.x + 0.5f, start.y + 0.5f, 0f);
        player.GetComponent<PlayerStatsInventoryLink>().enabled = false;   // needs the item-choice screen
        camGo.transform.position = new Vector3(start.x + 0.5f, start.y + 0.5f, -10f);

        var streamerGo = new GameObject("Club Streamer");
        var streamer = streamerGo.AddComponent<ClubStreamer>();
        var so = new SerializedObject(streamer);
        so.FindProperty("settings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<RoomSettings>(SettingsPath);
        so.FindProperty("tiles").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ClubTileSet>(TileSetPath);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("BarRoomsSceneBuilder: built " + ScenePath);
    }

    // ---- drawing helpers: a canvas of pixels, y counts from the top

    class Canvas
    {
        public readonly int width, height;
        public readonly Color32[] pixels;

        public Canvas(int width, int height)
        {
            this.width = width;
            this.height = height;
            pixels = new Color32[width * height];
        }

        public void Set(int x, int y, Color32 c)
        {
            if (x >= 0 && y >= 0 && x < width && y < height) pixels[(height - 1 - y) * width + x] = c;
        }

        public Color32 Get(int x, int y) => pixels[(height - 1 - y) * width + x];

        public void Fill(int x, int y, int w, int h, Color32 c)
        {
            for (int j = y; j < y + h; j++)
                for (int i = x; i < x + w; i++) Set(i, j, c);
        }

        public void Disc(int cx, int cy, int r, Color32 c)
        {
            for (int j = cy - r; j <= cy + r; j++)
                for (int i = cx - r; i <= cx + r; i++)
                    if ((i - cx) * (i - cx) + (j - cy) * (j - cy) <= r * r) Set(i, j, c);
        }

        public void Ring(int cx, int cy, int r, Color32 c)
        {
            for (int j = cy - r; j <= cy + r; j++)
                for (int i = cx - r; i <= cx + r; i++)
                {
                    int d = (i - cx) * (i - cx) + (j - cy) * (j - cy);
                    if (d <= r * r && d > (r - 1) * (r - 1)) Set(i, j, c);
                }
        }

        public void Ellipse(int cx, int cy, int rx, int ry, Color32 c)
        {
            for (int j = cy - ry; j <= cy + ry; j++)
                for (int i = cx - rx; i <= cx + rx; i++)
                {
                    float dx = (i - cx) / (float)rx, dy = (j - cy) / (float)ry;
                    if (dx * dx + dy * dy <= 1f) Set(i, j, c);
                }
        }

        public void Save(string path)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }
    }

    static Color32 Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

    static Color32 Lighten(Color32 c, int by) =>
        new Color32((byte)Mathf.Min(255, c.r + by), (byte)Mathf.Min(255, c.g + by), (byte)Mathf.Min(255, c.b + by), 255);

    static Color32 Darken(Color32 c, int by) =>
        new Color32((byte)Mathf.Max(0, c.r - by), (byte)Mathf.Max(0, c.g - by), (byte)Mathf.Max(0, c.b - by), 255);

    // ---- walls: three rows (dance floor, bar, restroom), 16 pieces each. The piece number says which
    // neighbours are walls too (north 1, east 2, south 4, west 8, added up), so walls join up in every direction.

    class WallStyle
    {
        public Color32 cap, neon, face, joint, shadow, post;
        public int pattern;   // 0 bricks, 1 wood planks, 2 square tiles
    }

    // Pieces sit in a sheet with a margin of SheetPad pixels that repeats the edge of each piece. When the view is scaled,
    // the graphics card may sample a texel beyond the edge of a piece; with the neighbour's pixels there, a coloured line
    // of the next style would flicker along the edge (the bar walls got a cyan line from the restroom row below them).
    const int SheetPad = 2;

    static void Extrude(Canvas cv, int ox, int oy)
    {
        for (int k = 1; k <= SheetPad; k++)
            for (int i = 0; i < Cell; i++)
            {
                cv.Set(ox - k, oy + i, cv.Get(ox, oy + i));
                cv.Set(ox + Cell - 1 + k, oy + i, cv.Get(ox + Cell - 1, oy + i));
            }
        for (int k = 1; k <= SheetPad; k++)
            for (int i = -SheetPad; i < Cell + SheetPad; i++)
            {
                cv.Set(ox + i, oy - k, cv.Get(ox + i, oy));
                cv.Set(ox + i, oy + Cell - 1 + k, cv.Get(ox + i, oy + Cell - 1));
            }
    }

    static void DrawWallSheet(string path)
    {
        var styles = new[]
        {
            new WallStyle { cap = Hex(0x6B3AB0), neon = Hex(0xFF2E93), face = Hex(0x2A124C), joint = Hex(0x3E1D70), shadow = Hex(0x12081F), post = Hex(0xA86BF0), pattern = 0 },
            new WallStyle { cap = Hex(0x9A6A4A), neon = Hex(0xFFB347), face = Hex(0x4A2A22), joint = Hex(0x5E382C), shadow = Hex(0x1E100C), post = Hex(0xD9A066), pattern = 1 },
            new WallStyle { cap = Hex(0xE8F7FC), neon = Hex(0x19D3F3), face = Hex(0xB4D3E2), joint = Hex(0x8AAEC0), shadow = Hex(0x5C7C8C), post = Hex(0xFFFFFF), pattern = 2 },
        };
        int pieces = ClubTileSet.WallPiecesPerStyle, pitch = Cell + 2 * SheetPad;
        var cv = new Canvas(pieces * pitch, 3 * pitch);
        for (int s = 0; s < 3; s++)
            for (int mask = 0; mask < pieces; mask++)
            {
                int ox = mask * pitch + SheetPad, oy = s * pitch + SheetPad;
                DrawWallTile(cv, ox, oy, styles[s], mask);
                Extrude(cv, ox, oy);
            }
        cv.Save(path);
    }

    // A wall tile seen from above at a slight angle. Sides without a wall neighbour get a lit edge, so the wall
    // is closed there. Where nothing continues to the south the front face of the wall shows below the top.
    static void DrawWallTile(Canvas cv, int ox, int oy, WallStyle st, int mask)
    {
        bool north = (mask & 1) != 0, east = (mask & 2) != 0, south = (mask & 4) != 0, west = (mask & 8) != 0;
        var top = Lighten(st.face, 22);
        var topLine = Lighten(st.face, 12);
        int faceFrom = south ? Cell : 18;
        for (int y = 0; y < Cell; y++)
            for (int x = 0; x < Cell; x++)
            {
                Color32 c;
                if (y >= faceFrom)
                {
                    int fy = y - faceFrom - 2;
                    if (y < faceFrom + 2) c = st.neon;                  // lit lower edge of the top
                    else if (y >= Cell - 2) c = st.shadow;              // shadow at the foot
                    else
                    {
                        c = st.face;
                        bool mark;
                        if (st.pattern == 0)                            // bricks
                            mark = fy % 6 == 5 || (x + (fy / 6 % 2 == 0 ? 0 : 8)) % 16 == 0;
                        else if (st.pattern == 1)                       // vertical planks
                            mark = x % 8 == 0;
                        else                                            // square tiles
                            mark = fy % 8 == 7 || x % 8 == 7;
                        if (mark) c = st.joint;
                    }
                    if ((!west && x < 4) || (!east && x >= Cell - 4)) c = st.post;   // posts at the loose ends of the front face
                }
                else
                {
                    c = x % 16 == 0 || y % 16 == 0 ? topLine : top;                   // the top surface
                    if (!north) c = y < 2 ? st.neon : y < 4 ? st.cap : c;
                    if (!west && x < 4) c = x < 2 ? st.neon : st.cap;
                    if (!east && x >= Cell - 4) c = x >= Cell - 2 ? st.neon : st.cap;
                }
                cv.Set(ox + x, oy + y, c);
            }
    }

    // ---- base floors: 0 dance-floor room (dark grid), 1 bar (wood planks), 2 restroom (tiles)
    static void DrawFloorSheet(string path)
    {
        var cv = new Canvas(3 * Cell, Cell);
        for (int y = 0; y < Cell; y++)
            for (int x = 0; x < Cell; x++)
            {
                // all floors share the dark violet palette of the club, the lights give them colour
                Color32 dance = Hex(0x1A0C3C);
                if (x % 16 == 0 || y % 16 == 0) dance = Hex(0x2A1466);
                else if (x % 16 == 8 && y % 16 == 8) dance = Hex(0x361C80);

                int band = y / 8;
                Color32 bar = band % 2 == 0 ? Hex(0x4A253C) : Hex(0x422035);
                if (y % 8 == 7 || (x + (band % 2 == 0 ? 0 : 16)) % 32 == 0) bar = Hex(0x241020);
                else if ((x * 7 + y * 13) % 11 == 0) bar = Hex(0x3A1C30);

                bool check = ((x / 16) + (y / 16)) % 2 == 0;
                Color32 rest = check ? Hex(0xC9E2EE) : Hex(0xB4D3E2);
                if (x % 16 == 0 || y % 16 == 0) rest = Hex(0x8AAEC0);

                cv.Set(x, y, dance);
                cv.Set(Cell + x, y, bar);
                cv.Set(2 * Cell + x, y, rest);
            }
        cv.Save(path);
    }

    // ---- the classic disco floor: a 2 x 2 pattern of glossy pink, cyan, gold and violet tiles.
    // Pattern 1 has the colours moved one place on; fading it over pattern 0 makes the colours travel.
    static void DrawDiscoFloor(string path, int pattern)
    {
        int size = 2 * Cell;
        var cv = new Canvas(size, size);
        var colors = new[] { Hex(0xFF2E93), Hex(0x19D3F3), Hex(0xFFC94D), Hex(0x7B2FF7) };
        var gap = Hex(0x12081F);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color32 c = colors[((y / Cell) * 2 + x / Cell + pattern) % 4];
                int lx = x % Cell, ly = y % Cell;
                Color32 px;
                if (lx == 0 || ly == 0) px = gap;                                                    // dark joint between tiles
                else if (lx == 1 || ly == 1) px = Lighten(c, 70);                                    // lit top left edge
                else if (lx == Cell - 1 || ly == Cell - 1) px = Darken(c, 90);                       // shaded bottom right edge
                else if (lx + ly < 12 && lx > 3 && ly > 3) px = Lighten(c, 45);                      // glossy highlight
                else if ((lx + ly) % 9 == 0 && lx > 6 && ly > 6) px = Lighten(c, 20);                // faint sparkle lines
                else px = c;
                cv.Set(x, y, px);
            }
        cv.Save(path);
    }

    // ---- props, one tile each: 0 speaker, 1 jukebox, 2 barrel, 3 sink with mirror, 4 plant,
    // 5 DJ booth left end, 6 DJ booth middle, 7 DJ booth right end
    static void DrawProps(string path)
    {
        var cv = new Canvas(14 * Cell, Cell);
        var shadow = Hex(0x12081F);

        // 0 speaker
        int o = 0;
        cv.Fill(o + 7, 3, 18, 27, Hex(0x2E2E3A));
        cv.Fill(o + 8, 4, 16, 25, Hex(0x1A1A22));
        cv.Disc(o + 16, 20, 7, Hex(0xFF2E93));
        cv.Disc(o + 16, 20, 6, Hex(0x2A2A34));
        cv.Disc(o + 16, 20, 4, Hex(0x101016));
        cv.Disc(o + 16, 20, 1, Hex(0x60606E));
        cv.Disc(o + 16, 10, 3, Hex(0x19D3F3));
        cv.Disc(o + 16, 10, 2, Hex(0x2A2A34));
        cv.Fill(o + 7, 30, 18, 2, shadow);

        // 1 jukebox
        o = Cell;
        cv.Fill(o + 6, 10, 20, 20, Hex(0x5A1E5E));
        cv.Disc(o + 16, 12, 10, Hex(0x5A1E5E));
        cv.Ring(o + 16, 12, 8, Hex(0x19D3F3));
        cv.Disc(o + 16, 12, 6, Hex(0x2A0F3A));
        cv.Fill(o + 12, 9, 8, 6, Hex(0xFFC94D));
        cv.Fill(o + 8, 19, 16, 2, Hex(0xFF2E93));
        cv.Fill(o + 8, 22, 16, 2, Hex(0xFFC94D));
        cv.Fill(o + 9, 25, 14, 4, Hex(0x1A0F24));
        for (int x = 10; x < 23; x += 3) cv.Fill(o + x, 26, 1, 2, Hex(0x60406A));
        cv.Fill(o + 6, 30, 20, 2, shadow);

        // 2 barrel
        o = 2 * Cell;
        cv.Fill(o + 7, 9, 18, 20, Hex(0x6B3F24));
        for (int x = 9; x < 24; x += 4) cv.Fill(o + x, 9, 1, 20, Hex(0x4A2A18));
        cv.Ellipse(o + 16, 9, 9, 3, Hex(0x8A5732));
        cv.Ellipse(o + 16, 9, 7, 2, Hex(0x5A3320));
        cv.Fill(o + 7, 13, 18, 2, Hex(0x9A9AA8));
        cv.Fill(o + 7, 23, 18, 2, Hex(0x9A9AA8));
        cv.Ellipse(o + 16, 29, 9, 3, Hex(0x4A2A18));
        cv.Fill(o + 7, 30, 18, 2, shadow);

        // 3 sink with a mirror above
        o = 3 * Cell;
        cv.Fill(o + 7, 1, 18, 11, Hex(0xFFFFFF));
        cv.Fill(o + 8, 2, 16, 9, Hex(0xB9E6F2));
        for (int i = 0; i < 6; i++) cv.Set(o + 10 + i * 2, 9 - i, Hex(0xE8FBFF));
        cv.Fill(o + 4, 17, 24, 12, Hex(0xE8F0F4));
        cv.Fill(o + 4, 27, 24, 2, Hex(0xA9B8C0));
        cv.Ellipse(o + 16, 21, 9, 4, Hex(0xA9C8D8));
        cv.Ellipse(o + 16, 21, 7, 3, Hex(0x6E94A8));
        cv.Fill(o + 15, 12, 2, 7, Hex(0xC8C8D4));
        cv.Fill(o + 13, 12, 6, 2, Hex(0xC8C8D4));
        cv.Fill(o + 4, 30, 24, 2, shadow);

        // 4 plant
        o = 4 * Cell;
        var leaf = Hex(0x2E8B4A);
        var leaf2 = Hex(0x3CA85C);
        cv.Disc(o + 11, 15, 5, leaf);
        cv.Disc(o + 21, 15, 5, leaf);
        cv.Disc(o + 16, 9, 6, leaf2);
        cv.Disc(o + 16, 16, 6, leaf);
        cv.Disc(o + 14, 12, 3, leaf2);
        cv.Disc(o + 19, 18, 2, leaf2);
        cv.Fill(o + 10, 22, 12, 8, Hex(0xB05A3C));
        cv.Fill(o + 9, 22, 14, 2, Hex(0xC8704C));
        cv.Fill(o + 10, 30, 12, 2, shadow);

        // 5, 6, 7 DJ booth: dark table with a neon edge, two decks in the middle, a laptop at the left end
        for (int piece = 0; piece < 3; piece++)
        {
            o = (5 + piece) * Cell;
            int x0 = piece == 0 ? 6 : 0, x1 = piece == 2 ? 26 : Cell;
            cv.Fill(o + x0, 9, x1 - x0, 21, Hex(0x1A0F2E));
            cv.Fill(o + x0, 9, x1 - x0, 2, Hex(0x7B2FF7));
            cv.Fill(o + x0, 26, x1 - x0, 2, Hex(0x19D3F3));
            cv.Fill(o + x0, 28, x1 - x0, 2, Hex(0xFF2E93));
            if (piece == 1)
            {
                cv.Disc(o + 9, 18, 6, Hex(0x2A2A34));
                cv.Disc(o + 9, 18, 5, Hex(0x0C0C10));
                cv.Ring(o + 9, 18, 3, Hex(0x30303A));
                cv.Disc(o + 9, 18, 1, Hex(0xFF2E93));
                cv.Disc(o + 23, 18, 6, Hex(0x2A2A34));
                cv.Disc(o + 23, 18, 5, Hex(0x0C0C10));
                cv.Ring(o + 23, 18, 3, Hex(0x30303A));
                cv.Disc(o + 23, 18, 1, Hex(0x19D3F3));
                cv.Fill(o + 14, 13, 4, 10, Hex(0x3A3A4A));
                for (int i = 0; i < 3; i++) cv.Set(o + 15 + i % 2, 14 + i * 3, Hex(i == 1 ? 0xFFC94D : 0xFF2E93));
            }
            else if (piece == 0)
            {
                cv.Fill(o + 10, 13, 14, 9, Hex(0x60606E));
                cv.Fill(o + 11, 14, 12, 7, Hex(0x19D3F3));
                cv.Fill(o + 14, 22, 6, 2, Hex(0x40404E));
            }
            else
            {
                cv.Fill(o + 6, 14, 7, 8, Hex(0x2A2A34));
                cv.Fill(o + 8, 12, 3, 2, Hex(0xFFC94D));
                cv.Disc(o + 20, 18, 4, Hex(0x2A2A34));
                cv.Disc(o + 20, 18, 1, Hex(0xFF2E93));
            }
        }

        // 8 stall panel running left to right (a thin light panel with a bright top edge and a shadow below)
        o = 8 * Cell;
        cv.Fill(o + 0, 13, Cell, 2, Hex(0xE8F7FC));
        cv.Fill(o + 0, 15, Cell, 6, Hex(0xA9C8D8));
        cv.Fill(o + 0, 21, Cell, 2, Hex(0x6E94A8));
        cv.Fill(o + 0, 23, Cell, 2, Hex(0x2C4452));
        cv.Fill(o + 0, 12, 2, 13, Hex(0xC8C8D4));                  // metal bracket at the wall end
        cv.Fill(o + Cell - 2, 12, 2, 13, Hex(0xC8C8D4));

        // 9 stall panel running bottom to top
        o = 9 * Cell;
        cv.Fill(o + 13, 2, 2, 28, Hex(0xE8F7FC));
        cv.Fill(o + 15, 2, 6, 28, Hex(0xA9C8D8));
        cv.Fill(o + 21, 2, 2, 28, Hex(0x6E94A8));
        cv.Fill(o + 13, 28, 10, 2, Hex(0xC8C8D4));                 // bracket at the wall end
        cv.Fill(o + 13, 30, 10, 2, shadow);

        // 10 urinal: white wall-mounted bowl with a flush pipe above it
        o = 10 * Cell;
        cv.Fill(o + 9, 3, 14, 24, Hex(0xE8F0F4));
        cv.Fill(o + 15, 3, 2, 6, Hex(0xC8C8D4));                   // pipe
        cv.Ellipse(o + 16, 17, 6, 8, Hex(0xC9D6DE));
        cv.Ellipse(o + 16, 18, 4, 6, Hex(0x7A98A8));
        cv.Fill(o + 14, 24, 4, 2, Hex(0xA9B8C0));                  // drain
        cv.Fill(o + 9, 27, 14, 2, Hex(0xA9B8C0));
        cv.Fill(o + 9, 30, 14, 2, shadow);

        // 11 hand dryer: grey metal box with a nozzle and a green light
        o = 11 * Cell;
        cv.Fill(o + 7, 6, 18, 17, Hex(0xB8B8C4));
        cv.Fill(o + 7, 6, 18, 2, Hex(0xE0E0EA));
        cv.Fill(o + 7, 21, 18, 2, Hex(0x80808E));
        cv.Fill(o + 12, 23, 8, 5, Hex(0x40404E));                  // nozzle
        cv.Fill(o + 14, 28, 4, 1, Hex(0x20202A));
        cv.Disc(o + 21, 11, 1, Hex(0x3CD070));
        cv.Fill(o + 7, 30, 18, 2, shadow);

        // 12 bin: steel cylinder with a lid
        o = 12 * Cell;
        cv.Fill(o + 9, 12, 14, 16, Hex(0x9A9AA8));
        cv.Fill(o + 9, 12, 3, 16, Hex(0xC8C8D4));
        cv.Fill(o + 20, 12, 3, 16, Hex(0x6A6A78));
        cv.Ellipse(o + 16, 12, 8, 3, Hex(0x40404E));
        cv.Ellipse(o + 16, 11, 7, 2, Hex(0x5A5A68));
        cv.Ellipse(o + 16, 28, 7, 2, Hex(0x6A6A78));
        cv.Fill(o + 8, 30, 16, 2, shadow);

        // 13 mop bucket: yellow bucket on wheels with a mop leaning in it
        o = 13 * Cell;
        for (int y = 15; y < 27; y++)
            cv.Fill(o + 8 + (y - 15) / 4, y, 16 - 2 * ((y - 15) / 4), 1, Hex(0xFFC94D));
        cv.Fill(o + 9, 15, 14, 2, Hex(0xFFE08A));
        cv.Ellipse(o + 16, 15, 7, 2, Hex(0x8A6A20));
        cv.Disc(o + 11, 28, 1, Hex(0x20202A));
        cv.Disc(o + 21, 28, 1, Hex(0x20202A));
        for (int i = 0; i < 13; i++) cv.Set(o + 22 - i / 3, 3 + i, Hex(0x8A5732));    // the handle
        cv.Fill(o + 17, 13, 7, 3, Hex(0xC8C8D4));                  // the mop head
        cv.Save(path);
    }

    static Material LoadOrCreateUnlit()
    {
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(UnlitPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, UnlitPath);
        }
        mat.shader = shader;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    // Imports a sheet of 32 px cells as pixel-art sprites, one sprite per cell, numbered row by row from the top.
    // Sprites that already exist keep their ids, so scenes that use them keep working.
    static List<Sprite> SliceGrid(string name, int cols, int rows, int cellW = Cell, int cellH = Cell, int pad = 0)
    {
        string path = $"{SpriteDir}/{name}.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;   // required for Tiled draw mode
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();

        var oldIds = new Dictionary<string, GUID>();
        foreach (var old in provider.GetSpriteRects()) oldIds[old.name] = old.spriteID;

        var rects = new SpriteRect[cols * rows];
        for (int i = 0; i < rects.Length; i++)
        {
            int col = i % cols, row = i / cols;
            string spriteName = $"{name}_{i}";
            rects[i] = new SpriteRect
            {
                name = spriteName,
                rect = new Rect(col * (cellW + 2 * pad) + pad, (rows - 1 - row) * (cellH + 2 * pad) + pad, cellW, cellH),
                pivot = new Vector2(0.5f, 0.5f),
                alignment = SpriteAlignment.Center,
                spriteID = oldIds.TryGetValue(spriteName, out var id) ? id : GUID.Generate()
            };
        }
        provider.SetSpriteRects(rects);
        provider.Apply();
        importer.SaveAndReimport();

        var sprites = new List<Sprite>();
        foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
            if (obj is Sprite s) sprites.Add(s);
        sprites.Sort((a, b) => IndexOf(a.name).CompareTo(IndexOf(b.name)));
        return sprites;
    }

    static int IndexOf(string spriteName) => int.Parse(spriteName.Substring(spriteName.LastIndexOf('_') + 1));
}
