using System.Collections.Generic;

// Splits one block into rooms with a seeded recursive split. A block only depends on its own
// coordinates and the world seed, so it looks the same every time and in any order of visiting.
public static class BlockGenerator
{
    // Rounds towards minus infinity, so cell -1 belongs to block -1 and not to block 0.
    public static int FloorDiv(int a, int b)
    {
        int q = a / b;
        return a % b != 0 && (a < 0) != (b < 0) ? q - 1 : q;
    }

    public static List<RoomRect> Generate(int blockX, int blockY, RoomSettings s)
    {
        var rng = new RoomRandom(RoomRandom.Hash(blockX, blockY, s.worldSeed));
        var rooms = new List<RoomRect>(10);
        var block = new RoomRect(blockX * s.blockCells, blockY * s.blockCells, s.blockCells, s.blockCells);
        Split(block, s, ref rng, rooms);
        return rooms;
    }

    // Average of two random cuts: favours cuts near the middle, so fewer thin 2-cell slices.
    static int BalancedCut(ref RoomRandom rng, int min, int size)
    {
        int a = rng.Range(min, size - min + 1), b = rng.Range(min, size - min + 1);
        return (a + b + 1) / 2;
    }

    static void Split(RoomRect r, RoomSettings s, ref RoomRandom rng, List<RoomRect> output)
    {
        int min = s.minRoomCells;
        bool canCutX = r.cellW >= 2 * min;
        bool canCutY = r.cellH >= 2 * min;
        if (!canCutX && !canCutY) { output.Add(r); return; }

        int longest = r.cellW > r.cellH ? r.cellW : r.cellH;
        float stopChance = r.cellW == s.blockCells && r.cellH == s.blockCells ? s.hallChance
            : longest >= 5 ? s.stopChanceBig
            : s.stopChanceMedium;
        if (rng.Chance(stopChance)) { output.Add(r); return; }

        // Cut across the longer side; a square is cut either way.
        bool cutX;
        if (canCutX && canCutY)
            cutX = r.cellW > r.cellH * 1.25f ? true : r.cellH > r.cellW * 1.25f ? false : rng.Chance(0.5f);
        else
            cutX = canCutX;

        if (cutX)
        {
            int cut = BalancedCut(ref rng, min, r.cellW);
            Split(new RoomRect(r.cellX, r.cellY, cut, r.cellH), s, ref rng, output);
            Split(new RoomRect(r.cellX + cut, r.cellY, r.cellW - cut, r.cellH), s, ref rng, output);
        }
        else
        {
            int cut = BalancedCut(ref rng, min, r.cellH);
            Split(new RoomRect(r.cellX, r.cellY, r.cellW, cut), s, ref rng, output);
            Split(new RoomRect(r.cellX, r.cellY + cut, r.cellW, r.cellH - cut), s, ref rng, output);
        }
    }
}
