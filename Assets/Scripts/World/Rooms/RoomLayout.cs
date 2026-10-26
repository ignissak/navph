using System.Collections.Generic;

// The furniture of one room on a tile grid. x grows to the right, y grows up, both start at the
// room's lower left tile. Row y=0 and column x=0 belong to the room's own walls.
public class RoomLayout
{
    public readonly int width, height;
    public readonly RoomType type;
    public readonly List<Opening> openings;
    public readonly List<Prop> props = new List<Prop>(48);
    public readonly bool[,] band;        // free depth in front of doors and open edges
    public readonly bool[,] solid;       // furniture that blocks movement
    public readonly bool[,] occupied;    // any furniture or decoration
    public readonly int[,] solidGroup;   // group of the solid prop on a tile, -1 if none
    public int attempt;
    public bool freeStanding;
    int nextGroup = 1;

    public RoomLayout(int width, int height, RoomType type, List<Opening> openings, RoomSettings s)
    {
        this.width = width;
        this.height = height;
        this.type = type;
        this.openings = openings;
        band = new bool[width, height];
        solid = new bool[width, height];
        occupied = new bool[width, height];
        solidGroup = new int[width, height];
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                solidGroup[x, y] = -1;
        MarkBands(s);
    }

    public int NewGroup() => nextGroup++;

    // Is the tile on the dance floor or within `distance` tiles of it?
    public bool NearDanceFloor(int x, int y, int distance)
    {
        foreach (var p in props)
            if (p.kind == PropKind.DanceFloor && x >= p.x - distance && x < p.x + p.w + distance && y >= p.y - distance && y < p.y + p.h + distance) return true;
        return false;
    }

    public bool OnDanceFloor(int x, int y)
    {
        foreach (var p in props)
            if (p.kind == PropKind.DanceFloor && x >= p.x && x < p.x + p.w && y >= p.y && y < p.y + p.h) return true;
        return false;
    }

    public int AxisLength(Side side) => side == Side.Left || side == Side.Right ? height : width;

    // Tile at a position along a side and a depth into the room. Depth 0 touches the wall.
    public void Tile(Side side, int along, int depth, out int x, out int y)
    {
        switch (side)
        {
            case Side.Left: x = 1 + depth; y = along; break;
            case Side.Right: x = width - 1 - depth; y = along; break;
            case Side.Bottom: x = along; y = 1 + depth; break;
            default: x = along; y = height - 1 - depth; break;
        }
    }

    public bool InRoom(int x, int y) => x >= 0 && y >= 0 && x < width && y < height;

    public bool Reserved(int x, int y) => x == 0 || y == 0 || band[x, y];

    public bool Free(int x, int y) => InRoom(x, y) && !Reserved(x, y) && !occupied[x, y];

    void MarkBands(RoomSettings s)
    {
        foreach (var o in openings)
        {
            int from = o.doorFrom - 1;     // the pass window of a door or an open edge, with a tile of margin
            int to = o.doorTo + 1;
            for (int along = from; along <= to; along++)
                for (int depth = 0; depth < s.bandDepth; depth++)
                {
                    Tile(o.side, along, depth, out int x, out int y);
                    if (InRoom(x, y)) band[x, y] = true;
                }
        }
    }

    // Wall tiles of this room: its left and bottom edge where the join with the neighbour is a door.
    public bool IsWall(int x, int y)
    {
        foreach (var o in openings)
        {
            if (!o.isDoor) continue;
            if (o.side == Side.Left && x == 0 && y >= o.from && y <= o.to && (y < o.doorFrom || y > o.doorTo)) return true;
            if (o.side == Side.Bottom && y == 0 && x >= o.from && x <= o.to && (x < o.doorFrom || x > o.doorTo)) return true;
        }
        return false;
    }

    public bool Walkable(int x, int y) => InRoom(x, y) && !solid[x, y] && !IsWall(x, y);

    public void Add(Prop p)
    {
        props.Add(p);
        for (int x = p.x; x < p.x + p.w; x++)
            for (int y = p.y; y < p.y + p.h; y++)
            {
                if (!InRoom(x, y)) continue;
                if (p.kind != PropKind.DanceFloor && p.kind != PropKind.BoostSpot && p.kind != PropKind.Rug && p.kind != PropKind.DiscoBall) occupied[x, y] = true;
                if (p.solid) { solid[x, y] = true; solidGroup[x, y] = p.group; }
            }
    }

    // Anything that breaks the rules of the design. Empty means the room is fine.
    public List<string> Violations(RoomSettings s)
    {
        var v = new List<string>();

        foreach (var p in props)
            if (p.solid)
                for (int x = p.x; x < p.x + p.w; x++)
                    for (int y = p.y; y < p.y + p.h; y++)
                        if (!InRoom(x, y) || Reserved(x, y)) v.Add($"solid {p.kind} on reserved tile {x},{y}");

        // Free-standing groups keep islandGap free tiles to every other solid group.
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                int g = solidGroup[x, y];
                if (g <= 0) continue;
                for (int dx = -s.islandGap; dx <= s.islandGap; dx++)
                    for (int dy = -s.islandGap; dy <= s.islandGap; dy++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (InRoom(nx, ny) && solidGroup[nx, ny] >= 0 && solidGroup[nx, ny] != g)
                            v.Add($"group {g} too close to group {solidGroup[nx, ny]} at {x},{y}");
                    }
            }

        // Everything walkable is one connected area that includes every opening.
        int total = 0, startX = -1, startY = -1;
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                if (Walkable(x, y)) { total++; if (startX < 0) { startX = x; startY = y; } }
        if (total > 0)
        {
            var seen = new bool[width, height];
            var stack = new Stack<int>();
            stack.Push(startX * height + startY);
            seen[startX, startY] = true;
            int reached = 0;
            while (stack.Count > 0)
            {
                int cur = stack.Pop();
                int cx = cur / height, cy = cur % height;
                reached++;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = cy + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (Walkable(nx, ny) && !seen[nx, ny]) { seen[nx, ny] = true; stack.Push(nx * height + ny); }
                }
            }
            if (reached != total)
            {
                string where = "";
                for (int x = 0; x < width && where == ""; x++)
                    for (int y = 0; y < height && where == ""; y++)
                        if (Walkable(x, y) && !seen[x, y]) where = $" first at {x},{y}";
                v.Add($"{total - reached} walkable tiles are cut off{where} (room {width}x{height})");
            }

            foreach (var o in openings)
            {
                int along = (o.doorFrom + o.doorTo) / 2;
                Tile(o.side, along, 0, out int x, out int y);
                if (!InRoom(x, y) || !seen[x, y]) v.Add($"opening on {o.side} at {along} is not reachable");
            }
        }

        int boost = 0;
        foreach (var p in props)
            if (p.kind == PropKind.BoostSpot) boost++;
        if (type == RoomType.Restroom && boost != 1) v.Add($"restroom has {boost} boost spots");
        if (type != RoomType.Restroom && boost != 0) v.Add("boost spot outside a restroom");

        return v;
    }
}
