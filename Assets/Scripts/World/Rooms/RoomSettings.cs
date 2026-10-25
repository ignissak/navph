using UnityEngine;

// All numbers of the generated club in one place, so content can be tuned without code changes.
[CreateAssetMenu(menuName = "Club/Room Settings", fileName = "RoomSettings")]
public class RoomSettings : ScriptableObject
{
    [Header("World")]
    public int worldSeed = 2026;
    public int cellTiles = 5;            // one cell is 5 x 5 tiles
    public int blockCells = 6;           // one block is 6 x 6 cells
    public int minRoomCells = 2;         // a room side is 2 to blockCells cells

    [Header("Splitting a block into rooms")]
    [Range(0f, 1f)] public float hallChance = 0.10f;          // the whole block stays one big hall
    [Range(0f, 1f)] public float stopChanceBig = 0.4f;       // stop splitting a rectangle with a side of 5-6 cells
    [Range(0f, 1f)] public float stopChanceMedium = 0.7f;    // stop splitting a rectangle with a longest side of 4 cells

    [Header("Room types")]
    public float weightDance = 60f;
    public float weightBar = 32f;
    public float weightRestroom = 8f;
    public int danceMinArea = 6;         // smallest dance-floor room, in cells
    public int restroomMinArea = 9;      // a washroom needs space: 3 x 3 cells at least
    public int restroomMaxArea = 16;     // largest restroom, in cells

    [Header("Joins")]
    [Range(0f, 1f)] public float doorChance = 1f;      // every join is a wall with a door; lower values leave some joins open
    public int doorWidth = 3;
    public int minDoorSegment = 5;       // shorter shared edges stay open

    [Header("Furniture")]
    public int bandDepth = 3;            // free depth in front of doors and open edges
    public int walkway = 3;              // walkway width around fixtures and the dance floor
    public int danceMargin = 2;          // free tiles between the dance floor and a wall without tables
    public int islandGap = 2;            // free tiles around an island or nook
    public int maxIslands = 16;          // most table groups in one room
    public int maxNooks = 3;
    [Range(0f, 1f)] public float bottleChance = 0.6f;

    [Header("Streaming")]
    public int blockRadius = 1;          // blocks kept around the player (1 = 3 x 3)
    public bool useLights = true;        // coloured 2D lights over dance floors, bars and restrooms

    public int BlockTiles => blockCells * cellTiles;

    public static RoomSettings CreateDefault() => CreateInstance<RoomSettings>();
}
