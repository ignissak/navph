using UnityEngine;

// Which sprite plays which role in the club. Filled by the scene builder from the tile sheets.
[CreateAssetMenu(menuName = "Club/Tile Set", fileName = "ClubTileSet")]
public class ClubTileSet : ScriptableObject
{
    public const int WallPiecesPerStyle = 16;

    public Sprite[] roomFloors;     // base floor per room type: dance floor room, bar, restroom

    public Sprite discoFloor;       // 2 x 2 coloured disco tiles, repeated over the dance floor
    public Sprite discoFloorB;      // the same tiles with the colours moved on, faded in and out over the first
    public Sprite[] discoBall;      // frames of the disco ball
    public Material unlit;          // for everything that glows: the disco ball and the dance floor

    // Wall pieces for each room type in turn (dance floor, bar, restroom), 16 pieces each. The piece is chosen
    // by which neighbours are walls too: north = 1, east = 2, south = 4, west = 8 (added up), so walls connect.
    public Sprite[] wallPieces;

    public Sprite[] props;          // 0 speaker, 1 jukebox, 2 barrel, 3 sink, 4 plant, 5-7 DJ booth left, middle, right,
                                    // 8 horizontal and 9 vertical stall panel, 10 urinal, 11 hand dryer, 12 bin, 13 mop bucket
    public Sprite[] rug;            // 3 x 3 pieces of a rug, row by row from the top left
    public Sprite[] tables;
    public Sprite[] stools;
    public Sprite[] toilets;
    public Sprite[] bottles;
    public Sprite[] counterRing;    // the 9 pieces of the counter ring, row by row from the top left

    // The wall of a room has the look of that room.
    public Sprite WallPiece(RoomType style, int neighbourMask)
    {
        int index = (int)style * WallPiecesPerStyle + neighbourMask;
        return wallPieces != null && index < wallPieces.Length ? wallPieces[index] : null;
    }

    // Piece of the counter ring for a tile of a counter along a wall. position: 0 first, 1 middle, 2 last
    // (in the direction of growing x or y). The ring's bottom row shows the front of the counter.
    public Sprite CounterPiece(Side wall, int position)
    {
        if (counterRing == null || counterRing.Length < 9) return null;
        int index;
        switch (wall)
        {
            case Side.Bottom: index = position; break;              // top row of the ring, seen from behind
            case Side.Top: index = 6 + position; break;            // bottom row, the front faces the room
            case Side.Left: index = position == 0 ? 6 : position == 1 ? 3 : 0; break;
            default: index = position == 0 ? 8 : position == 1 ? 5 : 2; break;
        }
        return counterRing[index];
    }
}
