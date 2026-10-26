using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Builds the club around the player. A fixed pool of block views is moved to the blocks around the
// player; leaving blocks are recycled, so the number of objects stays constant however far one walks.
public class ClubStreamer : MonoBehaviour
{
    const int FloorOrder = -100;
    const int DanceFloorOrder = -99;
    const int RugOrder = -80;
    const int WallOrder = -50;
    const int PropOrder = 10;       // same as the player, sorted by height with the camera's custom axis
    const int HangingOrder = 40;    // the disco ball hangs above everything

    static readonly Color[] Neon =
    {
        new Color(1f, 0.18f, 0.58f),    // pink   #FF2E93
        new Color(0.1f, 0.83f, 0.95f),  // cyan   #19D3F3
        new Color(0.48f, 0.18f, 0.97f), // violet #7B2FF7
        new Color(1f, 0.79f, 0.3f)      // gold   #FFC94D
    };

    [SerializeField] RoomSettings settings;
    [SerializeField] ClubTileSet tiles;
    [SerializeField] Transform target;

    ClubWorld world;
    BlockView[] views;
    readonly Queue<BlockView> pending = new Queue<BlockView>();
    Vector2Int currentBlock;
    bool hasBlock;
    float nextSearchTime;

    public ClubWorld World => world;
    public int ViewCount => views != null ? views.Length : 0;
    public Vector2Int CurrentBlock => currentBlock;

    public int BuiltBlockCount
    {
        get
        {
            int n = 0;
            if (views != null)
                foreach (var v in views) if (v.hasCoord && !v.needsBuild) n++;
            return n;
        }
    }

    public bool IsBuilt(Vector2 pos)
    {
        int t = settings.BlockTiles;
        var block = new Vector2Int(BlockGenerator.FloorDiv(Mathf.FloorToInt(pos.x), t), BlockGenerator.FloorDiv(Mathf.FloorToInt(pos.y), t));
        foreach (var v in views)
            if (v.hasCoord && v.coord == block && !v.needsBuild) return true;
        return false;
    }

    public RoomRect RoomAt(Vector2 pos) => world.RoomAtTile(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.y));

    class Slot
    {
        public GameObject go;
        public SpriteRenderer sr;
        public BoxCollider2D col;
        public Material lit;     // the material the slot starts with, restored when the slot is reused
        public float phase;      // glow animation offset of a dance floor
    }

    // Slots are created once and reused, so building a block does not allocate objects.
    class SlotPool
    {
        readonly Transform parent;
        readonly string name;
        readonly List<Slot> used = new List<Slot>();
        readonly List<Slot> free = new List<Slot>();

        public SlotPool(Transform parent, string name)
        {
            this.parent = parent;
            this.name = name;
        }

        public Slot Get(int order)
        {
            Slot slot;
            if (free.Count > 0)
            {
                slot = free[free.Count - 1];
                free.RemoveAt(free.Count - 1);
            }
            else
            {
                slot = new Slot { go = new GameObject(name) };
                slot.go.transform.SetParent(parent, false);
                slot.sr = slot.go.AddComponent<SpriteRenderer>();
                slot.col = slot.go.AddComponent<BoxCollider2D>();
                slot.lit = slot.sr.sharedMaterial;
            }
            slot.go.SetActive(true);
            slot.sr.drawMode = SpriteDrawMode.Simple;
            slot.go.transform.localScale = Vector3.one;
            slot.sr.sharedMaterial = slot.lit;
            slot.sr.color = Color.white;
            slot.sr.flipX = false;
            slot.sr.flipY = false;
            slot.sr.sortingOrder = order;
            slot.col.enabled = false;
            used.Add(slot);
            return slot;
        }

        public void ReleaseAll()
        {
            foreach (var slot in used)
            {
                slot.go.SetActive(false);
                free.Add(slot);
            }
            used.Clear();
        }
    }

    // A coloured 2D light. Dance floor lights slowly drift between two neon colours.
    class LightSlot
    {
        public Light2D light;
        public Color a, b;
        public float phase;
        public bool drift;
    }

    class BlockView
    {
        public Transform root;
        public SlotPool floors, walls, props;
        public readonly List<Slot> balls = new List<Slot>();
        public readonly List<Slot> glowFloors = new List<Slot>();
        public readonly List<LightSlot> usedLights = new List<LightSlot>();
        public readonly List<LightSlot> freeLights = new List<LightSlot>();
        public Vector2Int coord;
        public bool hasCoord, needsBuild;
    }

    void Awake()
    {
        world = new ClubWorld(settings);
        int side = 2 * settings.blockRadius + 1;
        views = new BlockView[side * side];
        for (int i = 0; i < views.Length; i++)
        {
            var root = new GameObject($"Block {i}").transform;
            root.SetParent(transform, false);
            root.gameObject.SetActive(false);
            views[i] = new BlockView
            {
                root = root,
                floors = new SlotPool(root, "Floor"),
                walls = new SlotPool(root, "Wall"),
                props = new SlotPool(root, "Prop")
            };
        }
    }

    void LateUpdate()
    {
        if (target == null && !TryFindTarget()) return;

        int blockTiles = settings.BlockTiles;
        var block = new Vector2Int(
            BlockGenerator.FloorDiv(Mathf.FloorToInt(target.position.x), blockTiles),
            BlockGenerator.FloorDiv(Mathf.FloorToInt(target.position.y), blockTiles));

        if (!hasBlock || block != currentBlock)
        {
            bool first = !hasBlock;
            currentBlock = block;
            hasBlock = true;
            Reassign(block);
            if (first)
                while (pending.Count > 0) BuildPending();   // the first view must not have holes
        }
        else if (pending.Count > 0)
            BuildPending();                                  // one block per frame afterwards

        Animate();
    }

    // The glow of the dance floors, the disco ball frames and the slow colour drift of the lights.
    // Everything moves slowly and smoothly, nothing flashes.
    void Animate()
    {
        float time = Time.time;
        int frame = tiles.discoBall != null && tiles.discoBall.Length > 0 ? (int)(time * 3f) % tiles.discoBall.Length : 0;
        foreach (var v in views)
        {
            if (!v.hasCoord || v.needsBuild) continue;
            if (tiles.discoBall != null && tiles.discoBall.Length > 0)
                foreach (var ball in v.balls) ball.sr.sprite = tiles.discoBall[frame];
            foreach (var floor in v.glowFloors)
                floor.sr.color = new Color(1f, 1f, 1f, 0.14f + 0.12f * Mathf.Sin(time * 0.9f + floor.phase));   // fades the second pattern in and out, the first stays dominant
            foreach (var l in v.usedLights)
                if (l.drift) l.light.color = Color.Lerp(l.a, l.b, 0.5f + 0.5f * Mathf.Sin(time * 0.6f + l.phase));
        }
    }

    bool TryFindTarget()
    {
        if (Time.unscaledTime < nextSearchTime) return false;
        nextSearchTime = Time.unscaledTime + 0.5f;
        target = PlayerLocator.Find();
        return target != null;
    }

    // Gives every block of the window a view. Views already on a wanted block stay, the rest are moved.
    void Reassign(Vector2Int center)
    {
        int r = settings.blockRadius;
        var wanted = new List<Vector2Int>();
        for (int dx = -r; dx <= r; dx++)
            for (int dy = -r; dy <= r; dy++)
                wanted.Add(new Vector2Int(center.x + dx, center.y + dy));
        wanted.Sort((a, b) => (a - center).sqrMagnitude.CompareTo((b - center).sqrMagnitude));   // nearest first

        var used = new bool[views.Length];
        var missing = new List<Vector2Int>();
        foreach (var coord in wanted)
        {
            bool found = false;
            for (int i = 0; i < views.Length && !found; i++)
                if (views[i].hasCoord && views[i].coord == coord) { used[i] = true; found = true; }
            if (!found) missing.Add(coord);
        }

        int next = 0;
        foreach (var coord in missing)
        {
            while (used[next]) next++;
            used[next] = true;
            var view = views[next];
            view.coord = coord;
            view.hasCoord = true;
            view.needsBuild = true;
            view.root.gameObject.SetActive(false);
            pending.Enqueue(view);
        }
    }

    void BuildPending()
    {
        var view = pending.Dequeue();
        if (!view.needsBuild) return;
        Build(view);
        view.needsBuild = false;
        view.root.gameObject.SetActive(true);
    }

    void Build(BlockView view)
    {
        view.root.name = $"Block {view.coord.x},{view.coord.y}";
        view.floors.ReleaseAll();
        view.walls.ReleaseAll();
        view.props.ReleaseAll();
        view.balls.Clear();
        view.glowFloors.Clear();
        foreach (var l in view.usedLights) { l.light.gameObject.SetActive(false); view.freeLights.Add(l); }
        view.usedLights.Clear();

        foreach (var room in world.BlockRooms(view.coord.x, view.coord.y))
        {
            var type = world.TypeOf(room);
            var openings = world.OpeningsOf(room);
            var layout = RoomLayoutGenerator.Build(room, type, openings, settings);
            float t = settings.cellTiles;
            float ox = room.cellX * t, oy = room.cellY * t;

            var floor = view.floors.Get(FloorOrder);
            MakeTiled(floor, tiles.roomFloors[(int)type], new Vector2(layout.width, layout.height),
                new Vector3(ox + layout.width * 0.5f, oy + layout.height * 0.5f, 0f));

            BuildWalls(view, layout, type, room, ox, oy);
            foreach (var p in layout.props) BuildProp(view, layout, p, ox, oy, room);
            if (settings.useLights) BuildLights(view, layout, room, ox, oy);
        }
    }

    // Switching a recycled slot between plain and tiled drawing can change its scale, so it is set back to 1.
    static void MakeTiled(Slot slot, Sprite sprite, Vector2 size, Vector3 position)
    {
        slot.sr.sprite = sprite;
        slot.sr.drawMode = SpriteDrawMode.Tiled;
        slot.sr.size = size;
        slot.go.transform.localScale = Vector3.one;
        slot.go.transform.position = position;
    }

    // Every join is a wall with a door. The wall of a join stands on the left or bottom edge of the room
    // above or to the right, in the look of that room.
    void BuildWalls(BlockView view, RoomLayout layout, RoomType style, RoomRect room, float ox, float oy)
    {
        int t = settings.cellTiles;
        foreach (var o in layout.openings)
        {
            if (!o.isDoor || (o.side != Side.Left && o.side != Side.Bottom)) continue;
            // the corner tile belongs to the bottom wall, the left wall starts one tile above it
            int from = o.side == Side.Left ? Mathf.Max(o.from, 1) : o.from;
            AddWall(view, style, o.side, from, o.doorFrom - 1, room.cellX * t, room.cellY * t);
            AddWall(view, style, o.side, o.doorTo + 1, o.to, room.cellX * t, room.cellY * t);
        }
    }

    // One sprite per tile. Each one looks at its four neighbours and picks the piece that connects to them,
    // so corners, ends and T-junctions come out right. One collider covers the whole segment.
    void AddWall(BlockView view, RoomType style, Side side, int from, int to, int roomX, int roomY)
    {
        int len = to - from + 1;
        if (len <= 0 || tiles.wallPieces == null || tiles.wallPieces.Length < ClubTileSet.WallPiecesPerStyle) return;
        bool vertical = side == Side.Left;

        for (int i = 0; i < len; i++)
        {
            int wx = vertical ? roomX : roomX + from + i;
            int wy = vertical ? roomY + from + i : roomY;
            int mask = (world.IsWallTile(wx, wy + 1) ? 1 : 0) | (world.IsWallTile(wx + 1, wy) ? 2 : 0)
                     | (world.IsWallTile(wx, wy - 1) ? 4 : 0) | (world.IsWallTile(wx - 1, wy) ? 8 : 0);
            // A wall has two sides but one look: the bar wins over the restroom, which wins over the dance floor,
            // so the wall of a bar is brown from both sides and never shows a neighbour's neon.
            var other = world.TypeOf(world.RoomAtTile(vertical ? wx - 1 : wx, vertical ? wy : wy - 1));
            var piece = view.walls.Get(WallOrder);
            piece.sr.sprite = tiles.WallPiece(WallLook(style, other), mask);
            piece.go.transform.position = new Vector3(wx + 0.5f, wy + 0.5f, 0f);
        }

        var body = view.walls.Get(WallOrder);
        body.sr.sprite = null;
        Vector2 size = vertical ? new Vector2(1f, len) : new Vector2(len, 1f);
        body.go.transform.position = vertical
            ? new Vector3(roomX + 0.5f, roomY + from + len * 0.5f, 0f)
            : new Vector3(roomX + from + len * 0.5f, roomY + 0.5f, 0f);
        body.col.size = size;
        body.col.offset = Vector2.zero;
        body.col.enabled = true;
    }

    static RoomType WallLook(RoomType a, RoomType b)
    {
        if (a == RoomType.Bar || b == RoomType.Bar) return RoomType.Bar;
        if (a == RoomType.Restroom || b == RoomType.Restroom) return RoomType.Restroom;
        return RoomType.DanceFloor;
    }

    void BuildProp(BlockView view, RoomLayout layout, Prop p, float ox, float oy, RoomRect room)
    {
        float cx = ox + p.x + 0.5f, cy = oy + p.y + 0.5f;
        var box = new Vector2(1f, 0.8f);
        var boxOffset = new Vector2(0f, -0.1f);
        switch (p.kind)
        {
            case PropKind.DanceFloor:
            {
                // Two patterns on top of each other, both self-lit so they glow in the dark club. The second
                // one fades in and out slowly, so the colours of the tiles seem to travel.
                var size = new Vector2(p.w, p.h);
                var centre = new Vector3(ox + p.x + p.w * 0.5f, oy + p.y + p.h * 0.5f, 0f);
                var a = view.floors.Get(DanceFloorOrder);
                MakeTiled(a, tiles.discoFloor, size, centre);
                if (tiles.unlit != null) a.sr.sharedMaterial = tiles.unlit;
                var b = view.floors.Get(DanceFloorOrder + 1);
                MakeTiled(b, tiles.discoFloorB, size, centre);
                if (tiles.unlit != null) b.sr.sharedMaterial = tiles.unlit;
                b.phase = (room.cellX * 7 + room.cellY * 13) * 0.37f;
                view.glowFloors.Add(b);
                break;
            }
            case PropKind.DiscoBall:
            {
                var s = view.props.Get(HangingOrder);
                s.sr.sprite = tiles.discoBall != null && tiles.discoBall.Length > 0 ? tiles.discoBall[0] : null;
                if (tiles.unlit != null) s.sr.sharedMaterial = tiles.unlit;
                s.go.transform.position = new Vector3(cx, cy + 1.3f, 0f);
                view.balls.Add(s);
                break;
            }
            case PropKind.Rug:
                for (int i = 0; i < 9 && tiles.rug != null && tiles.rug.Length >= 9; i++)
                {
                    var piece = view.floors.Get(RugOrder);
                    piece.sr.sprite = tiles.rug[i];
                    piece.go.transform.position = new Vector3(ox + p.x + i % 3 + 0.5f, oy + p.y + p.h - 1 - i / 3 + 0.5f, 0f);
                }
                break;
            case PropKind.Table: Place(view, Pick(tiles.tables, p.variant), cx, cy, PropOrder, true, box, boxOffset); break;
            case PropKind.Stool: Place(view, Pick(tiles.stools, p.variant), cx, cy, PropOrder, true, new Vector2(0.6f, 0.5f), new Vector2(0f, -0.15f)); break;
            case PropKind.Toilet: Place(view, Pick(tiles.toilets, p.variant), cx, cy, PropOrder, true, box, boxOffset); break;
            case PropKind.Bottle: Place(view, Pick(tiles.bottles, p.variant), cx, cy + 0.12f, PropOrder + 1, false, Vector2.zero, Vector2.zero); break;
            case PropKind.Speaker: Place(view, Pick(tiles.props, 0), cx, cy, PropOrder, true, Vector2.one, Vector2.zero); break;
            case PropKind.Jukebox: Place(view, Pick(tiles.props, 1), cx, cy, PropOrder, true, Vector2.one, Vector2.zero); break;
            case PropKind.Barrel: Place(view, Pick(tiles.props, 2), cx, cy, PropOrder, true, box, boxOffset); break;
            case PropKind.Sink: Place(view, Pick(tiles.props, 3), cx, cy, PropOrder, true, Vector2.one, Vector2.zero); break;
            case PropKind.Plant: Place(view, Pick(tiles.props, 4), cx, cy, PropOrder, true, box, boxOffset); break;
            case PropKind.Partition:
                Place(view, Pick(tiles.props, 8 + Mathf.Clamp(p.variant, 0, 1)), cx, cy, PropOrder, true,
                    p.variant == 0 ? new Vector2(1f, 0.3f) : new Vector2(0.3f, 1f), Vector2.zero);
                break;
            case PropKind.Urinal: Place(view, Pick(tiles.props, 10), cx, cy, PropOrder, true, Vector2.one, Vector2.zero); break;
            case PropKind.Dryer: Place(view, Pick(tiles.props, 11), cx, cy, PropOrder, true, Vector2.one, Vector2.zero); break;
            case PropKind.Bin: Place(view, Pick(tiles.props, 12), cx, cy, PropOrder, true, box, boxOffset); break;
            case PropKind.MopBucket: Place(view, Pick(tiles.props, 13), cx, cy, PropOrder, true, box, boxOffset); break;
            case PropKind.DjBooth: Place(view, Pick(tiles.props, 5 + Mathf.Clamp(p.variant, 0, 2)), cx, cy, PropOrder, true, Vector2.one, Vector2.zero); break;
            case PropKind.Counter:
                Place(view, tiles.CounterPiece(WallSideOf(layout, p), p.variant), cx, cy, PropOrder, true, Vector2.one, Vector2.zero);
                break;
        }
    }

    // Coloured lights make the club: two drifting neon lights over every dance floor, a warm light over
    // the counter of a bar, a cool light in a restroom.
    void BuildLights(BlockView view, RoomLayout layout, RoomRect room, float ox, float oy)
    {
        var rng = new RoomRandom(RoomRandom.Hash(room.cellX, room.cellY, settings.worldSeed + 31));
        float counterX = 0f, counterY = 0f;
        int counterTiles = 0;
        foreach (var p in layout.props)
        {
            if (layout.type == RoomType.DanceFloor && p.kind == PropKind.DanceFloor)
            {
                float radius = Mathf.Max(p.w, p.h) * 0.6f + 3f;
                int ca = rng.Range(0, Neon.Length), cb = (ca + 1 + rng.Range(0, Neon.Length - 1)) % Neon.Length;
                AddLight(view, ox + p.x + p.w * 0.25f, oy + p.y + p.h * 0.5f, radius, 1.1f, Neon[ca], Neon[cb], rng.Value() * 6.28f);
                AddLight(view, ox + p.x + p.w * 0.75f, oy + p.y + p.h * 0.5f, radius, 1.1f, Neon[cb], Neon[ca], rng.Value() * 6.28f);
            }
            else if (p.kind == PropKind.Counter)
            {
                counterX += ox + p.x + 0.5f;
                counterY += oy + p.y + 0.5f;
                counterTiles++;
            }
        }

        if (counterTiles > 0)       // a warm light over the middle of the counter
        {
            var warm = new Color(1f, 0.62f, 0.35f);
            AddLight(view, counterX / counterTiles, counterY / counterTiles, 9f, 1.0f, warm, warm, 0f);
        }
        else if (layout.type == RoomType.Restroom)      // a cool light in the middle of a restroom
        {
            var cool = new Color(0.7f, 1f, 1f);
            AddLight(view, ox + layout.width * 0.5f, oy + layout.height * 0.5f, Mathf.Max(layout.width, layout.height) * 0.7f, 1.0f, cool, cool, 0f);
        }
    }

    void AddLight(BlockView view, float x, float y, float radius, float intensity, Color a, Color b, float phase)
    {
        LightSlot slot;
        if (view.freeLights.Count > 0)
        {
            slot = view.freeLights[view.freeLights.Count - 1];
            view.freeLights.RemoveAt(view.freeLights.Count - 1);
        }
        else
        {
            var go = new GameObject("Light");
            go.transform.SetParent(view.root, false);
            slot = new LightSlot { light = go.AddComponent<Light2D>() };
            slot.light.lightType = Light2D.LightType.Point;
        }
        slot.light.gameObject.SetActive(true);
        slot.light.transform.position = new Vector3(x, y, 0f);
        slot.light.pointLightInnerRadius = 0f;
        slot.light.pointLightOuterRadius = radius;
        slot.light.intensity = intensity;
        slot.light.color = a;
        slot.a = a;
        slot.b = b;
        slot.phase = phase;
        slot.drift = a != b;
        view.usedLights.Add(slot);
    }

    // The wall a counter piece stands against, read back from its position in the room.
    static Side WallSideOf(RoomLayout layout, Prop p)
    {
        if (p.x == 1) return Side.Left;
        if (p.x == layout.width - 1) return Side.Right;
        if (p.y == 1) return Side.Bottom;
        return Side.Top;
    }

    static Sprite Pick(Sprite[] sprites, int variant) =>
        sprites != null && sprites.Length > 0 ? sprites[Mathf.Abs(variant) % sprites.Length] : null;

    void Place(BlockView view, Sprite sprite, float x, float y, int order, bool solid, Vector2 colliderSize, Vector2 colliderOffset)
    {
        var slot = view.props.Get(order);
        slot.sr.sprite = sprite;
        slot.go.transform.position = new Vector3(x, y, 0f);
        if (solid)
        {
            slot.col.size = colliderSize;
            slot.col.offset = colliderOffset;
            slot.col.enabled = true;
        }
    }
}
