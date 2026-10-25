using System.Collections.Generic;

// Places furniture like a real bar would: tables and stools along the walls, a dance floor in the middle,
// a counter with bottles and stools, toilets in a row. Then free-standing islands and corner nooks
// for movement. Every layout is checked, a failing one is rolled again with the next seed.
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
        if (freeStanding && type != RoomType.Restroom) AddFreeStanding(layout, ref rng, s);
        if (type == RoomType.Restroom) AddBoostSpot(layout);
        return layout;
    }

    static Side Opposite(Side side) =>
        side == Side.Left ? Side.Right : side == Side.Right ? Side.Left : side == Side.Bottom ? Side.Top : Side.Bottom;

    // The side with the fewest door or open-edge tiles in its first rows; ties go to the longer side
    // when asked, otherwise to a random one.
    static Side ChooseSide(RoomLayout L, ref RoomRandom rng, RoomSettings s, bool preferLong)
    {
        var sides = new[] { Side.Left, Side.Right, Side.Bottom, Side.Top };
        int bestPenalty = int.MaxValue, bestLength = -1;
        var best = new List<Side>(4);
        foreach (var side in sides)
        {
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
        return best[rng.Range(0, best.Count)];
    }

    // A table with a stool in front of it every 3 tiles along a wall.
    static void AddTableRow(RoomLayout L, ref RoomRandom rng, Side side)
    {
        int len = L.AxisLength(side);
        for (int a = 3; a <= len - 4; a += 3)
        {
            L.Tile(side, a, 0, out int tx, out int ty);
            L.Tile(side, a, 1, out int sx, out int sy);
            if (!L.Free(tx, ty) || !L.Free(sx, sy)) continue;
            L.Add(new Prop { kind = PropKind.Table, x = tx, y = ty, w = 1, h = 1, solid = true, variant = rng.Range(0, 4) });
            L.Add(new Prop { kind = PropKind.Stool, x = sx, y = sy, w = 1, h = 1, variant = rng.Range(0, 4) });
        }
    }

    static void BuildDance(RoomLayout L, ref RoomRandom rng, RoomSettings s)
    {
        Side first = ChooseSide(L, ref rng, s, false);
        AddTableRow(L, ref rng, first);

        // A big room gets tables along the opposite wall too.
        bool big = L.width * L.height >= 9 * s.cellTiles * s.cellTiles;   // 3 x 3 cells or more
        Side second = Opposite(first);
        if (big) AddTableRow(L, ref rng, second);

        // The dance floor keeps a walkway to every wall, and two more tiles on the table sides.
        int m = s.danceMargin;
        int Margin(Side side) => m + (side == first || (big && side == second) ? 2 : 0);
        int minX = 1 + Margin(Side.Left), maxX = L.width - 1 - Margin(Side.Right);
        int minY = 1 + Margin(Side.Bottom), maxY = L.height - 1 - Margin(Side.Top);
        if (maxX - minX + 1 >= 3 && maxY - minY + 1 >= 3)
            {
                L.Add(new Prop { kind = PropKind.DanceFloor, x = minX, y = minY, w = maxX - minX + 1, h = maxY - minY + 1 });
                // a disco ball over the middle and a neon sign over the top edge of the floor
                L.Add(new Prop { kind = PropKind.DiscoBall, x = (minX + maxX) / 2, y = (minY + maxY) / 2, w = 1, h = 1 });
                L.Add(new Prop { kind = PropKind.Sign, x = (minX + maxX) / 2, y = maxY + 1, w = 1, h = 1, variant = 1 });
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
                if (i == n / 2) L.Add(new Prop { kind = PropKind.Sign, x = x, y = y, w = 1, h = 1, variant = 0 });
                L.Add(new Prop { kind = PropKind.Counter, x = x, y = y, w = 1, h = 1, solid = true, variant = piece });
                if (rng.Chance(s.bottleChance))
                    L.Add(new Prop { kind = PropKind.Bottle, x = x, y = y, w = 1, h = 1, variant = rng.Range(0, 3) });
                if (i % 2 == 0)
                {
                    L.Tile(side, start + i, 1, out int sx, out int sy);
                    L.Add(new Prop { kind = PropKind.Stool, x = sx, y = sy, w = 1, h = 1, variant = rng.Range(0, 4) });
                }
            }
            break;
        }

        // Tables along the wall opposite the counter when the room is deep enough, and a rug in the middle.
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
        // A row of toilets on a wall, and on the opposite wall too when the room is wide enough.
        Side side = ChooseSide(L, ref rng, s, false);
        AddToiletRow(L, ref rng, side);
        L.Tile(side, L.AxisLength(side) / 2, 0, out int wx, out int wy);
        L.Add(new Prop { kind = PropKind.Sign, x = wx, y = wy, w = 1, h = 1, variant = 2 });   // WC
        int across = side == Side.Left || side == Side.Right ? L.width : L.height;
        if (across >= 2 * s.cellTiles) AddToiletRow(L, ref rng, Opposite(side));
    }

    static void AddToiletRow(RoomLayout L, ref RoomRandom rng, Side side)
    {
        int len = L.AxisLength(side);
        for (int a = 2; a <= len - 3; a += 2)
        {
            L.Tile(side, a, 0, out int x, out int y);
            if (!L.Free(x, y)) continue;
            L.Add(new Prop { kind = PropKind.Toilet, x = x, y = y, w = 1, h = 1, solid = true, variant = rng.Range(0, 4) });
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
        int islands = L.type == RoomType.Bar ? rng.Range(2, 3 + area / 200) : rng.Range(area / 250, area / 90 + 1);
        islands = System.Math.Min(islands, s.maxIslands);
        for (int i = 0; i < islands; i++)
            for (int tries = 0; tries < 25; tries++)
            {
                int x = rng.Range(minX, maxX + 1), y = rng.Range(minY, maxY + 1);
                if (!CanPlaceAt(L, x, y, s)) continue;
                L.Add(new Prop { kind = PropKind.Table, x = x, y = y, w = 1, h = 1, solid = true, variant = rng.Range(0, 4), group = L.NewGroup() });
                break;
            }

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

    static bool CanPlaceAt(RoomLayout L, int x, int y, RoomSettings s) =>
        L.Free(x, y) && !L.OnDanceFloor(x, y) && !NearSolid(L, x, y, s.islandGap) && !NearOccupied(L, x, y, 1);
}
