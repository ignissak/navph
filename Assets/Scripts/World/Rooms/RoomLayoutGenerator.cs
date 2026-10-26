using System.Collections.Generic;

// Places furniture like a real bar would: tables and stools along the walls, a dance floor with a DJ booth,
// a counter with bottles, a jukebox and barrels, toilets and sinks in rows, plants in the corners. Then
// free-standing islands and corner nooks for movement. Every layout is checked, a failing one is rolled
// again with the next seed.
public static class RoomLayoutGenerator
{
    const int Attempts = 7;   // the last one has no free-standing furniture

    public static RoomLayout Build(RoomRect r, RoomType type, List<Opening> openings, RoomSettings s)
    {
        RoomLayout last = null;
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            last = Generate(r, type, openings, s, attempt, attempt < Attempts - 1);
            if (last.Violations(s).Count == 0) break;
        }
        return last;
    }

    static RoomLayout Generate(RoomRect r, RoomType type, List<Opening> openings, RoomSettings s, int attempt, bool freeStanding)
    {
        var layout = new RoomLayout(r.cellW * s.cellTiles, r.cellH * s.cellTiles, type, openings, s)
        {
            attempt = attempt,
            freeStanding = freeStanding
        };
        var rng = new RoomRandom(RoomRandom.Hash(r.cellX, r.cellY, s.worldSeed + 977 * attempt + 13));

        switch (type)
        {
            case RoomType.DanceFloor: BuildDance(layout, ref rng, s); break;
            case RoomType.Bar: BuildBar(layout, ref rng, s); break;
            default: BuildRestroom(layout, ref rng, s); break;
        }
        if (type != RoomType.Restroom) AddPlants(layout, ref rng);
        if (freeStanding && type != RoomType.Restroom) AddFreeStanding(layout, ref rng, s);
        if (type == RoomType.Restroom) AddBoostSpot(layout);
        return layout;
    }

    static Side Opposite(Side side) =>
        side == Side.Left ? Side.Right : side == Side.Right ? Side.Left : side == Side.Bottom ? Side.Top : Side.Bottom;

    // The side with the fewest door tiles in its first rows among the allowed ones; ties go to the longer side
    // when asked, otherwise to a random one.
    static Side ChooseSide(RoomLayout L, ref RoomRandom rng, RoomSettings s, bool preferLong, params Side[] excluded)
    {
        var sides = new[] { Side.Left, Side.Right, Side.Bottom, Side.Top };
        int bestPenalty = int.MaxValue, bestLength = -1;
        var best = new List<Side>(4);
        foreach (var side in sides)
        {
            if (System.Array.IndexOf(excluded, side) >= 0) continue;
            int penalty = 0, len = L.AxisLength(side);
            for (int a = 0; a < len; a++)
                for (int d = 0; d < s.bandDepth; d++)
                {
                    L.Tile(side, a, d, out int x, out int y);
                    if (L.InRoom(x, y) && L.band[x, y]) penalty++;
                }
            if (penalty < bestPenalty || (penalty == bestPenalty && preferLong && len > bestLength))
            {
                bestPenalty = penalty; bestLength = len;
                best.Clear();
                best.Add(side);
            }
            else if (penalty == bestPenalty && (!preferLong || len == bestLength))
                best.Add(side);
        }
        return best.Count > 0 ? best[rng.Range(0, best.Count)] : Side.Left;
    }

    static void Add(RoomLayout L, PropKind kind, int x, int y, bool solid, int variant = 0) =>
        L.Add(new Prop { kind = kind, x = x, y = y, w = 1, h = 1, solid = solid, variant = variant });

    // A table with a stool in front of it every 3 tiles along a wall.
    static void AddTableRow(RoomLayout L, ref RoomRandom rng, Side side)
    {
        int len = L.AxisLength(side);
        for (int a = 3; a <= len - 4; a += 3)
        {
            L.Tile(side, a, 0, out int tx, out int ty);
            L.Tile(side, a, 1, out int sx, out int sy);
            if (!L.Free(tx, ty) || !L.Free(sx, sy)) continue;
            Add(L, PropKind.Table, tx, ty, true, rng.Range(0, 4));
            Add(L, PropKind.Stool, sx, sy, true, rng.Range(0, 4));
        }
    }

    // A plant in some of the four corners of the room.
    static void AddPlants(RoomLayout L, ref RoomRandom rng)
    {
        int[,] corners = { { 1, 1 }, { 1, L.height - 1 }, { L.width - 1, 1 }, { L.width - 1, L.height - 1 } };
        for (int i = 0; i < 4; i++)
            if (rng.Chance(0.7f) && L.Free(corners[i, 0], corners[i, 1]))
                Add(L, PropKind.Plant, corners[i, 0], corners[i, 1], true);
    }

    static void BuildDance(RoomLayout L, ref RoomRandom rng, RoomSettings s)
    {
        Side first = ChooseSide(L, ref rng, s, false);
        AddTableRow(L, ref rng, first);

        // A big room gets tables along the opposite wall too.
        bool big = L.width >= 3 * s.cellTiles && L.height >= 3 * s.cellTiles;   // at least 3 cells in both directions
        Side second = Opposite(first);
        if (big) AddTableRow(L, ref rng, second);

        // The DJ booth stands against a wall without tables, with a speaker at each end. The dance floor
        // matters more, so the booth is only built when the floor still fits next to it.
        bool booth = false;
        Side djSide = big ? ChooseSide(L, ref rng, s, true, first, second) : ChooseSide(L, ref rng, s, true, first);
        int len = L.AxisLength(djSide), mid = len / 2;

        // The dance floor keeps a walkway to every wall, and two more tiles on the table and booth sides.
        int m = s.danceMargin;
        int Margin(Side side, bool withBooth) => m + (side == first || (big && side == second) || (withBooth && side == djSide) ? 2 : 0);
        bool FloorFits(bool withBooth) =>
            L.width - 1 - Margin(Side.Left, withBooth) - Margin(Side.Right, withBooth) >= 3 &&
            L.height - 1 - Margin(Side.Bottom, withBooth) - Margin(Side.Top, withBooth) >= 3;

        if (len >= 10 && FloorFits(true))
        {
            bool fits = true;
            for (int a = mid - 2; a <= mid + 2 && fits; a++)
            {
                L.Tile(djSide, a, 0, out int x, out int y);
                fits = L.Free(x, y);
            }
            if (fits)
            {
                for (int i = -1; i <= 1; i++)
                {
                    L.Tile(djSide, mid + i, 0, out int x, out int y);
                    Add(L, PropKind.DjBooth, x, y, true, i + 1);
                }
                foreach (int a in new[] { mid - 2, mid + 2 })
                {
                    L.Tile(djSide, a, 0, out int x, out int y);
                    Add(L, PropKind.Speaker, x, y, true);
                }
                booth = true;
            }
        }

        int minX = 1 + Margin(Side.Left, booth), maxX = L.width - 1 - Margin(Side.Right, booth);
        int minY = 1 + Margin(Side.Bottom, booth), maxY = L.height - 1 - Margin(Side.Top, booth);
        // The floor takes at most about half of the room, the rest is space for tables and chairs.
        int target = (int)(0.55f * L.width * L.height);
        while ((maxX - minX + 1) * (maxY - minY + 1) > target)
        {
            int fw = maxX - minX + 1, fh = maxY - minY + 1;
            if (fw >= fh && fw > 5) { minX++; maxX--; }
            else if (fh > 5) { minY++; maxY--; }
            else break;
        }

        if (maxX - minX + 1 >= 3 && maxY - minY + 1 >= 3)
        {
            L.Add(new Prop { kind = PropKind.DanceFloor, x = minX, y = minY, w = maxX - minX + 1, h = maxY - minY + 1 });
            // a disco ball over the middle of the floor
            L.Add(new Prop { kind = PropKind.DiscoBall, x = (minX + maxX) / 2, y = (minY + maxY) / 2, w = 1, h = 1 });
        }
    }

    static void BuildBar(RoomLayout L, ref RoomRandom rng, RoomSettings s)
    {
        Side side = ChooseSide(L, ref rng, s, true);
        int len = L.AxisLength(side);

        // Longest counter that fits with 3 tiles free at both ends, shorter if doors are in the way.
        for (int n = System.Math.Min(len - 6, 24); n >= 4; n -= 2)
        {
            int start = rng.Range(3, len - n - 3 + 1);
            if (!CounterFits(L, side, start, n)) continue;

            for (int i = 0; i < n; i++)
            {
                L.Tile(side, start + i, 0, out int x, out int y);
                int piece = i == 0 ? 0 : i == n - 1 ? 2 : 1;
                Add(L, PropKind.Counter, x, y, true, piece);
                if (rng.Chance(s.bottleChance)) Add(L, PropKind.Bottle, x, y, false, rng.Range(0, 3));
                if (i % 2 == 0)
                {
                    L.Tile(side, start + i, 1, out int sx, out int sy);
                    Add(L, PropKind.Stool, sx, sy, true, rng.Range(0, 4));
                }
            }
            // a barrel at each end of the counter
            foreach (int a in new[] { start - 1, start + n })
            {
                L.Tile(side, a, 0, out int bx, out int by);
                if (L.Free(bx, by)) Add(L, PropKind.Barrel, bx, by, true);
            }
            break;
        }

        // A jukebox on another wall, tables along the wall opposite the counter when the room is deep
        // enough, and a rug in the middle.
        Side juke = ChooseSide(L, ref rng, s, false, side);
        L.Tile(juke, L.AxisLength(juke) / 3, 0, out int jx, out int jy);
        if (L.Free(jx, jy)) Add(L, PropKind.Jukebox, jx, jy, true);

        int depth = side == Side.Left || side == Side.Right ? L.width : L.height;
        if (depth >= 3 * s.cellTiles) AddTableRow(L, ref rng, Opposite(side));
        AddRug(L, ref rng, s);
    }

    // A 3 x 3 rug in the middle of a bar room, when nothing stands there.
    static void AddRug(RoomLayout L, ref RoomRandom rng, RoomSettings s)
    {
        if (L.width < 3 * s.cellTiles || L.height < 3 * s.cellTiles || !rng.Chance(0.6f)) return;
        int x = L.width / 2 - 1, y = L.height / 2 - 1;
        for (int dx = 0; dx < 3; dx++)
            for (int dy = 0; dy < 3; dy++)
                if (L.occupied[x + dx, y + dy]) return;
        L.Add(new Prop { kind = PropKind.Rug, x = x, y = y, w = 3, h = 3 });
    }

    static bool CounterFits(RoomLayout L, Side side, int start, int n)
    {
        for (int i = 0; i < n; i++)
            for (int d = 0; d < 2; d++)
            {
                L.Tile(side, start + i, d, out int x, out int y);
                if (!L.Free(x, y)) return false;
            }
        return true;
    }

    static void BuildRestroom(RoomLayout L, ref RoomRandom rng, RoomSettings s)
    {
        // Built the way a real washroom is: toilet cubicles along one wall, sinks with a mirror and hand
        // dryers along the opposite wall, urinals along a third wall, bins and a mop bucket by the fourth.
        // Each reroll starts the rows one tile further along, so a layout that traps a corner has other options.
        // The last attempt has no stall panels and no extras.
        int shift = L.attempt % 3;
        Side stalls = ChooseSide(L, ref rng, s, true);
        AddStalls(L, ref rng, stalls, shift, L.freeStanding);

        Side sinks = Opposite(stalls);
        AddRow(L, ref rng, sinks, PropKind.Sink, shift % 2);
        int sinkLen = L.AxisLength(sinks);
        foreach (int a in new[] { 1, sinkLen - 2 })      // a hand dryer at each end of the sink row
        {
            L.Tile(sinks, a, 0, out int dx, out int dy);
            if (L.Free(dx, dy)) Add(L, PropKind.Dryer, dx, dy, true);
        }

        Side urinals = ChooseSide(L, ref rng, s, false, stalls, sinks);
        AddRow(L, ref rng, urinals, PropKind.Urinal, (shift + 1) % 2);

        // Bins and the mop bucket go to the wall that is left, or to the corners when it has doors in the way.
        Side last = Side.Left;
        foreach (var side in new[] { Side.Left, Side.Right, Side.Bottom, Side.Top })
            if (side != stalls && side != sinks && side != urinals) last = side;
        bool extras = L.freeStanding;
        int len = L.AxisLength(last);
        foreach (int a in new[] { 3, len - 4 })
        {
            L.Tile(last, a, 0, out int bx, out int by);
            if (extras && L.Free(bx, by) && !NearSolid(L, bx, by, 1)) Add(L, PropKind.Bin, bx, by, true);      // not beside other fixtures, that would close a pocket
        }
        // A washing island in the middle: a short row of sinks with free space around it.
        int icx = L.width / 2, icy = L.height / 2, count = L.width >= 20 ? 3 : 2, ifirst = icx - count + 1;
        bool islandFits = L.freeStanding;
        for (int i = 0; i < count && islandFits; i++)
            islandFits = CanPlaceAt(L, ifirst + i * 2, icy, s);
        if (islandFits)
        {
            int group = L.NewGroup();
            for (int i = 0; i < count; i++)
                L.Add(new Prop { kind = PropKind.Sink, x = ifirst + i * 2, y = icy, w = 1, h = 1, solid = true, variant = rng.Range(0, 4), group = group });
        }

        int[,] corners = { { 1, 1 }, { 1, L.height - 1 }, { L.width - 1, 1 }, { L.width - 1, L.height - 1 } };
        for (int i = 0; i < 4; i++)
            if (L.Free(corners[i, 0], corners[i, 1]) && !NearSolid(L, corners[i, 0], corners[i, 1], 1))
            {
                Add(L, PropKind.MopBucket, corners[i, 0], corners[i, 1], true);
                break;
            }
    }

    // Toilet cubicles: a partition panel, a toilet, a free tile, and so on, closed by a last panel. The panels
    // are two tiles deep and the front stays open, so every cubicle can be reached.
    static void AddStalls(RoomLayout L, ref RoomRandom rng, Side side, int shift, bool panels)
    {
        int len = L.AxisLength(side);
        // panels between cubicles run across the wall: horizontal on the left and right walls, vertical otherwise
        int panelVariant = side == Side.Left || side == Side.Right ? 0 : 1;
        int lastPanel = -1;
        for (int a = 2 + shift; a + 3 <= len - 2; a += 3)
        {
            L.Tile(side, a, 0, out int px0, out int py0);
            L.Tile(side, a, 1, out int px1, out int py1);
            L.Tile(side, a + 1, 0, out int tx, out int ty);
            L.Tile(side, a + 2, 0, out int fx, out int fy);
            L.Tile(side, a + 2, 1, out int gx, out int gy);
            if (!(L.Free(px0, py0) && L.Free(px1, py1) && L.Free(tx, ty) && L.Free(fx, fy) && L.Free(gx, gy))) continue;
            if (panels)
            {
                Add(L, PropKind.Partition, px0, py0, true, panelVariant);
                Add(L, PropKind.Partition, px1, py1, true, panelVariant);
            }
            Add(L, PropKind.Toilet, tx, ty, true, rng.Range(0, 4));
            lastPanel = a + 3;
        }
        if (lastPanel < 0 || !panels) return;
        L.Tile(side, lastPanel, 0, out int cx0, out int cy0);
        L.Tile(side, lastPanel, 1, out int cx1, out int cy1);
        if (L.Free(cx0, cy0) && L.Free(cx1, cy1))
        {
            Add(L, PropKind.Partition, cx0, cy0, true, panelVariant);
            Add(L, PropKind.Partition, cx1, cy1, true, panelVariant);
        }
    }

    // A row of the same fixture along a wall, one every second tile.
    static void AddRow(RoomLayout L, ref RoomRandom rng, Side side, PropKind kind, int shift)
    {
        int len = L.AxisLength(side);
        for (int a = 2 + shift; a <= len - 3; a += 2)
        {
            L.Tile(side, a, 0, out int x, out int y);
            if (L.Free(x, y)) Add(L, kind, x, y, true, rng.Range(0, 4));
        }
    }

    // The spot where a boost will be placed later: free tile closest to the room's centre with room around it.
    static void AddBoostSpot(RoomLayout L)
    {
        int cx = L.width / 2, cy = L.height / 2, bx = -1, by = -1, bestScore = int.MaxValue;
        for (int x = 1; x < L.width; x++)
            for (int y = 1; y < L.height; y++)
            {
                if (!L.Free(x, y) || NearSolid(L, x, y, 2)) continue;
                int score = System.Math.Abs(x - cx) + System.Math.Abs(y - cy);
                if (score < bestScore) { bestScore = score; bx = x; by = y; }
            }
        if (bx < 0)
            for (int x = 1; x < L.width; x++)
                for (int y = 1; y < L.height; y++)
                {
                    if (!L.Free(x, y)) continue;
                    int score = System.Math.Abs(x - cx) + System.Math.Abs(y - cy);
                    if (score < bestScore) { bestScore = score; bx = x; by = y; }
                }
        if (bx >= 0) L.Add(new Prop { kind = PropKind.BoostSpot, x = bx, y = by, w = 1, h = 1 });
    }

    static bool NearSolid(RoomLayout L, int x, int y, int distance)
    {
        for (int dx = -distance; dx <= distance; dx++)
            for (int dy = -distance; dy <= distance; dy++)
                if (L.InRoom(x + dx, y + dy) && L.solid[x + dx, y + dy]) return true;
        return false;
    }

    static bool NearOccupied(RoomLayout L, int x, int y, int distance)
    {
        for (int dx = -distance; dx <= distance; dx++)
            for (int dy = -distance; dy <= distance; dy++)
                if (L.InRoom(x + dx, y + dy) && L.occupied[x + dx, y + dy]) return true;
        return false;
    }

    // Single tables to run laps around and L-shaped groups to hide behind and bait enemies into.
    // The bigger the room, the more of them. Nothing stands on the dance floor.
    static void AddFreeStanding(RoomLayout L, ref RoomRandom rng, RoomSettings s)
    {
        int edge = 1 + s.walkway;                     // keep a walkway to the walls
        int minX = edge, maxX = L.width - 1 - s.walkway, minY = edge, maxY = L.height - 1 - s.walkway;
        if (maxX - minX < 2 || maxY - minY < 2) return;

        int area = L.width * L.height;
        AddSeating(L, ref rng, s);

        if (L.width < 4 * s.cellTiles && L.height < 4 * s.cellTiles) return;   // nooks need a big room
        int nooks = rng.Range(0, System.Math.Min(s.maxNooks, 1 + area / 500) + 1);
        int[,] arms = { { 1, 1 }, { -1, 1 }, { 1, -1 }, { -1, -1 } };
        for (int i = 0; i < nooks; i++)
            for (int tries = 0; tries < 25; tries++)
            {
                int x = rng.Range(minX + 1, maxX), y = rng.Range(minY + 1, maxY);
                int o = rng.Range(0, 4);
                int[] tx = { x, x + arms[o, 0], x };
                int[] ty = { y, y, y + arms[o, 1] };
                bool ok = true;
                for (int t = 0; t < 3 && ok; t++)
                    ok = tx[t] >= minX && tx[t] <= maxX && ty[t] >= minY && ty[t] <= maxY && CanPlaceAt(L, tx[t], ty[t], s);
                if (!ok) continue;
                int group = L.NewGroup();
                for (int t = 0; t < 3; t++)
                    L.Add(new Prop { kind = PropKind.Table, x = tx[t], y = ty[t], w = 1, h = 1, solid = true, variant = rng.Range(0, 4), group = group });
                break;
            }
    }

    // Tables with chairs, placed by dart throwing: a random spot is tried, and the table with its chairs is
    // kept only if the whole group fits with free space around it and does not stand on the dance floor.
    // Groups lie two to four chairs around a table, along either axis. The number of throws grows with the
    // area of the room, so a big room fills up and a small one is not crowded. Every group is its own
    // clearance group, so a lane of free tiles stays between any two tables.
    static void AddSeating(RoomLayout L, ref RoomRandom rng, RoomSettings s)
    {
        int lane = s.walkway;                                // free lane to the walls
        int throws = L.width * L.height / 3;
        int placed = 0;
        for (int i = 0; i < throws && placed < s.maxIslands; i++)
        {
            int x = rng.Range(lane + 1, L.width - lane), y = rng.Range(lane + 1, L.height - lane);
            bool horizontal = rng.Chance(0.5f), four = rng.Chance(0.25f);
            int dx = horizontal ? 1 : 0, dy = horizontal ? 0 : 1;

            // table first, then the chair tiles: left and right of it, plus above and below for four chairs
            var chairX = new List<int> { x - dx, x + dx };
            var chairY = new List<int> { y - dy, y + dy };
            if (four) { chairX.Add(x + dy); chairY.Add(y + dx); chairX.Add(x - dy); chairY.Add(y - dx); }

            if (!CanPlaceAt(L, x, y, s)) continue;
            bool fits = true;
            for (int c = 0; c < chairX.Count && fits; c++)
                fits = L.Free(chairX[c], chairY[c]) && !L.NearDanceFloor(chairX[c], chairY[c], 1)
                       && !NearSolid(L, chairX[c], chairY[c], s.islandGap) && !NearOccupied(L, chairX[c], chairY[c], s.islandGap);
            if (!fits) continue;

            int group = L.NewGroup();      // the table and its chairs are one island, solid together
            L.Add(new Prop { kind = PropKind.Table, x = x, y = y, w = 1, h = 1, solid = true, variant = rng.Range(0, 4), group = group });
            for (int c = 0; c < chairX.Count; c++)
                L.Add(new Prop { kind = PropKind.Stool, x = chairX[c], y = chairY[c], w = 1, h = 1, solid = true, variant = rng.Range(0, 4), group = group });
            placed++;
        }
    }

    static bool CanPlaceAt(RoomLayout L, int x, int y, RoomSettings s) =>
        L.Free(x, y) && !L.NearDanceFloor(x, y, 1) && !NearSolid(L, x, y, s.islandGap) && !NearOccupied(L, x, y, 1);
}
