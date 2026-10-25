public enum RoomType { DanceFloor, Bar, Restroom }

public enum Side { Left, Right, Bottom, Top }

public enum PropKind { Table, Stool, Counter, Bottle, Toilet, DanceFloor, BoostSpot, Rug, DiscoBall, DjBooth, Speaker, Jukebox, Barrel, Sink, Plant, Partition, Urinal, Dryer, Bin, MopBucket }

// A room is a rectangle of whole cells. Cell coordinates are world coordinates (can be negative).
public struct RoomRect
{
    public int cellX, cellY, cellW, cellH;

    public RoomRect(int cellX, int cellY, int cellW, int cellH)
    {
        this.cellX = cellX;
        this.cellY = cellY;
        this.cellW = cellW;
        this.cellH = cellH;
    }

    public int Area => cellW * cellH;

    public bool ContainsCell(int cx, int cy) =>
        cx >= cellX && cx < cellX + cellW && cy >= cellY && cy < cellY + cellH;

    public bool SameAs(RoomRect o) => cellX == o.cellX && cellY == o.cellY;
}

// One stretch of a room side that touches one neighbour room. Tile numbers are room-local and inclusive.
// doorFrom..doorTo is the pass window: the gap in the wall of a door, or the lane kept free on an open edge.
// A door has a wall along the stretch, otherwise the stretch is open floor.
public struct Opening
{
    public Side side;
    public int from, to;
    public bool isDoor;
    public int doorFrom, doorTo;
}

// Furniture or decoration on one room tile (or a rectangle of tiles). Coordinates are room-local tiles.
public struct Prop
{
    public PropKind kind;
    public int x, y, w, h;
    public bool solid;
    public int variant;
    public int group;   // 0 = along a wall, above 0 = free-standing island or nook
}
