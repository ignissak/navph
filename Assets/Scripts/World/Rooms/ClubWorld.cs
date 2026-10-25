using UnityEngine;
using System.Collections.Generic;

// The whole endless club as a pure function of the settings: which room is at a cell, what type it is,
// and how it joins its neighbours. Nothing here is a Unity object, so it is cheap to test.
public class ClubWorld
{
    readonly RoomSettings s;
    readonly Dictionary<long, List<RoomRect>> blocks = new Dictionary<long, List<RoomRect>>();

    public ClubWorld(RoomSettings settings) => s = settings;

    public RoomSettings Settings => s;

    static long BlockKey(int bx, int by) => ((long)bx << 32) | (uint)by;

    public List<RoomRect> BlockRooms(int bx, int by)
    {
        long key = BlockKey(bx, by);
        if (!blocks.TryGetValue(key, out var rooms))
            blocks[key] = rooms = BlockGenerator.Generate(bx, by, s);
        return rooms;
    }

    public RoomRect RoomAtCell(int cx, int cy)
    {
        var rooms = BlockRooms(BlockGenerator.FloorDiv(cx, s.blockCells), BlockGenerator.FloorDiv(cy, s.blockCells));
        for (int i = 0; i < rooms.Count; i++)
            if (rooms[i].ContainsCell(cx, cy)) return rooms[i];
        throw new System.InvalidOperationException($"No room at cell {cx},{cy}");
    }

    // Dance floors need some space, restrooms stay small, a bar fits anywhere. Chosen by weight.
    public RoomType TypeOf(RoomRect r)
    {
        float dance = r.Area >= s.danceMinArea ? s.weightDance : 0f;
        float bar = s.weightBar;
        float restroom = r.Area >= s.restroomMinArea && r.Area <= s.restroomMaxArea ? s.weightRestroom : 0f;

        var rng = new RoomRandom(RoomRandom.Hash(r.cellX, r.cellY, s.worldSeed ^ 0x7001));
        float pick = rng.Value() * (dance + bar + restroom);
        if (pick < dance) return RoomType.DanceFloor;
        if (pick < dance + bar) return RoomType.Bar;
        return RoomType.Restroom;
    }

    public RoomRect RoomAtTile(int tx, int ty) =>
        RoomAtCell(BlockGenerator.FloorDiv(tx, s.cellTiles), BlockGenerator.FloorDiv(ty, s.cellTiles));

    // A walkable tile near the middle of a room with some space around it, for placing the player.
    public Vector2Int FindSpawnTile(RoomRect r)
    {
        var layout = RoomLayoutGenerator.Build(r, TypeOf(r), OpeningsOf(r), s);
        int cx = layout.width / 2, cy = layout.height / 2, bx = cx, by = cy, best = int.MaxValue;
        for (int x = 1; x < layout.width; x++)
            for (int y = 1; y < layout.height; y++)
            {
                if (!layout.Walkable(x, y) || layout.band[x, y]) continue;
                bool clear = true;
                for (int dx = -2; dx <= 2 && clear; dx++)
                    for (int dy = -2; dy <= 2 && clear; dy++)
                        if (layout.InRoom(x + dx, y + dy) && layout.solid[x + dx, y + dy]) clear = false;
                int score = System.Math.Abs(x - cx) + System.Math.Abs(y - cy);
                if (clear && score < best) { best = score; bx = x; by = y; }
            }
        return new Vector2Int(r.cellX * s.cellTiles + bx, r.cellY * s.cellTiles + by);
    }

    readonly Dictionary<long, List<Opening>> openingCache = new Dictionary<long, List<Opening>>();

    List<Opening> CachedOpenings(RoomRect r)
    {
        long key = ((long)r.cellX << 32) | (uint)r.cellY;
        if (!openingCache.TryGetValue(key, out var list)) openingCache[key] = list = OpeningsOf(r);
        return list;
    }

    // Is there a wall on this world tile? Walls stand on the left and bottom edge of a room, except at doors.
    public bool IsWallTile(int tx, int ty)
    {
        var r = RoomAtTile(tx, ty);
        int lx = tx - r.cellX * s.cellTiles, ly = ty - r.cellY * s.cellTiles;
        foreach (var o in CachedOpenings(r))
        {
            if (!o.isDoor) continue;
            if (o.side == Side.Left && lx == 0 && ly >= o.from && ly <= o.to && (ly < o.doorFrom || ly > o.doorTo)) return true;
            if (o.side == Side.Bottom && ly == 0 && lx >= o.from && lx <= o.to && (lx < o.doorFrom || lx > o.doorTo)) return true;
        }
        return false;
    }

    // Every stretch of the room's four sides with the neighbour it touches. Both rooms of a pair
    // get the same decision, door position included, because it comes from a hash of the pair.
    public List<Opening> OpeningsOf(RoomRect r)
    {
        var list = new List<Opening>(8);
        ScanSide(r, Side.Left, list);
        ScanSide(r, Side.Right, list);
        ScanSide(r, Side.Bottom, list);
        ScanSide(r, Side.Top, list);
        return list;
    }

    static void NeighborCell(RoomRect r, Side side, int i, out int cx, out int cy)
    {
        switch (side)
        {
            case Side.Left: cx = r.cellX - 1; cy = r.cellY + i; break;
            case Side.Right: cx = r.cellX + r.cellW; cy = r.cellY + i; break;
            case Side.Bottom: cx = r.cellX + i; cy = r.cellY - 1; break;
            default: cx = r.cellX + i; cy = r.cellY + r.cellH; break;
        }
    }

    void ScanSide(RoomRect r, Side side, List<Opening> list)
    {
        bool vertical = side == Side.Left || side == Side.Right;
        int len = vertical ? r.cellH : r.cellW;
        int i = 0;
        while (i < len)
        {
            NeighborCell(r, side, i, out int cx, out int cy);
            RoomRect n = RoomAtCell(cx, cy);
            int j = i + 1;
            while (j < len)
            {
                NeighborCell(r, side, j, out int nx, out int ny);
                if (!RoomAtCell(nx, ny).SameAs(n)) break;
                j++;
            }
            list.Add(MakeOpening(r, n, side, i, j));
            i = j;
        }
    }

    Opening MakeOpening(RoomRect r, RoomRect n, Side side, int cellFrom, int cellTo)
    {
        int t = s.cellTiles;
        var o = new Opening { side = side, from = cellFrom * t, to = cellTo * t - 1 };
        int length = (cellTo - cellFrom) * t;

        // The pair is hashed in a fixed order so both rooms see the same value.
        bool rFirst = r.cellX != n.cellX ? r.cellX < n.cellX : r.cellY < n.cellY;
        RoomRect a = rFirst ? r : n, b = rFirst ? n : r;
        uint h = RoomRandom.Hash(a.cellX, a.cellY, (int)RoomRandom.Hash(b.cellX, b.cellY, s.worldSeed));
        var rng = new RoomRandom(h);

        // Both kinds have a pass window of doorWidth tiles. A door is a wall with a gap there. An open
        // edge has no wall, but furniture along it must leave the window free, so it can always be crossed.
        bool door = rng.Chance(s.doorChance) && length >= s.minDoorSegment;
        int width = System.Math.Min(s.doorWidth, length);
        int offset;
        if (door) offset = 1 + rng.Range(0, System.Math.Max(1, length - width - 1));   // one tile of wall on both ends
        else offset = length <= width + 2 ? (length - width) / 2 : rng.Range(0, length - width + 1);
        o.isDoor = door;
        o.doorFrom = o.from + offset;
        o.doorTo = o.doorFrom + width - 1;
        return o;
    }
}
