using UnityEngine;

// Endless floor made of a fixed pool of square chunks laid out in a (2r+1) x (2r+1) window
// around the player. When the player crosses a chunk border, chunks that left the window
// are moved to the free positions on the other side, so the chunk count never changes.
// What a chunk looks like depends only on its coordinates and the world seed.
public class InfiniteFloor : MonoBehaviour
{
    const int FloorSortingOrder = -100;
    const int PropSortingOrder = -50;

    [SerializeField] Transform target;
    [SerializeField] Sprite[] floorVariants;      // one tile each, repeated across the chunk
    [SerializeField] Sprite[] propSprites;        // decorative only, props have no colliders
    [SerializeField] Color floorTint = Color.white;
    [SerializeField] int tilesPerChunk = 32;
    [SerializeField] float tilePixels = 32f;
    [SerializeField] float pixelsPerUnit = 32f;
    [SerializeField, Min(1)] int windowRadius = 1;
    [SerializeField, Range(0, 12)] int propsPerChunk = 6;
    [SerializeField] int worldSeed = 1337;

    Chunk[] chunks;
    bool[] placed;                                // scratch for Reassign, reused every call
    float chunkSize;
    Vector2Int currentChunk;
    bool hasChunk;
    float nextSearchTime;

    public int ChunkCount => chunks != null ? chunks.Length : 0;
    public float ChunkSize => chunkSize;
    public Vector2Int CurrentChunk => currentChunk;

    class Chunk
    {
        public Transform root;
        public SpriteRenderer floor;
        public SpriteRenderer[] props;
        public Vector2Int coord;
        public bool hasCoord;
    }

    void Awake()
    {
        chunkSize = tilesPerChunk * tilePixels / pixelsPerUnit;
        int side = 2 * windowRadius + 1;
        chunks = new Chunk[side * side];
        placed = new bool[chunks.Length];
        for (int i = 0; i < chunks.Length; i++)
            chunks[i] = CreateChunk(i);
    }

    void Start()
    {
        var cam = Camera.main;
        if (cam == null) return;
        // The nearest edge of the window is at least windowRadius * chunkSize away from the player.
        float halfView = Mathf.Max(cam.orthographicSize, cam.orthographicSize * cam.aspect);
        if (windowRadius * chunkSize < halfView)
            Debug.LogWarning("InfiniteFloor: window is smaller than the view, gaps will show. Raise Window Radius or Tiles Per Chunk.", this);
    }

    void LateUpdate()
    {
        if (target == null && !TryFindTarget()) return;

        Vector2Int coord = WorldToChunk(target.position, chunkSize);
        if (hasChunk && coord == currentChunk) return;

        currentChunk = coord;
        hasChunk = true;
        Reassign(coord);
    }

    bool TryFindTarget()
    {
        if (Time.unscaledTime < nextSearchTime) return false;
        nextSearchTime = Time.unscaledTime + 0.5f;
        target = PlayerLocator.Find();
        return target != null;
    }

    public static Vector2Int WorldToChunk(Vector2 pos, float size) =>
        new Vector2Int(Mathf.FloorToInt(pos.x / size), Mathf.FloorToInt(pos.y / size));

    // Same coordinates and seed always give the same value, in any order of visiting.
    public static uint ChunkHash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)seed;
            h = (h ^ (uint)x) * 0x9E3779B1u;
            h = (h ^ (h >> 15) ^ (uint)y) * 0x85EBCA6Bu;
            h ^= h >> 13;
            h *= 0xC2B2AE35u;
            return h ^ (h >> 16);
        }
    }

    static uint NextRandom(ref uint state)
    {
        unchecked
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }
    }

    Chunk CreateChunk(int index)
    {
        var rootGo = new GameObject($"Chunk {index}");
        rootGo.transform.SetParent(transform, false);

        var floorGo = new GameObject("Floor");
        floorGo.transform.SetParent(rootGo.transform, false);
        var floor = floorGo.AddComponent<SpriteRenderer>();
        floor.drawMode = SpriteDrawMode.Tiled;
        floor.size = new Vector2(chunkSize, chunkSize);
        floor.sortingOrder = FloorSortingOrder;
        floor.color = floorTint;

        var props = new SpriteRenderer[propSprites != null && propSprites.Length > 0 ? propsPerChunk : 0];
        for (int i = 0; i < props.Length; i++)
        {
            var propGo = new GameObject($"Prop {i}");
            propGo.transform.SetParent(rootGo.transform, false);
            props[i] = propGo.AddComponent<SpriteRenderer>();
            props[i].sortingOrder = PropSortingOrder;
        }

        rootGo.SetActive(false);
        return new Chunk { root = rootGo.transform, floor = floor, props = props };
    }

    // Puts every chunk of the window on a coordinate. Chunks already on a wanted coordinate stay
    // as they are, the rest are moved to the wanted coordinates that nobody holds yet.
    void Reassign(Vector2Int center)
    {
        int side = 2 * windowRadius + 1;
        System.Array.Clear(placed, 0, placed.Length);

        // Pass 1: mark wanted coordinates that are already held by a chunk.
        for (int i = 0; i < chunks.Length; i++)
        {
            var c = chunks[i];
            if (!c.hasCoord) continue;
            int dx = c.coord.x - center.x + windowRadius;
            int dy = c.coord.y - center.y + windowRadius;
            if (dx >= 0 && dx < side && dy >= 0 && dy < side)
                placed[dy * side + dx] = true;
        }

        // Pass 2: hand each chunk that left the window the next free wanted coordinate.
        int slot = 0;
        for (int i = 0; i < chunks.Length; i++)
        {
            var c = chunks[i];
            if (c.hasCoord)
            {
                int dx = c.coord.x - center.x + windowRadius;
                int dy = c.coord.y - center.y + windowRadius;
                if (dx >= 0 && dx < side && dy >= 0 && dy < side) continue;
            }

            while (placed[slot]) slot++;
            placed[slot] = true;
            Place(c, new Vector2Int(center.x - windowRadius + slot % side, center.y - windowRadius + slot / side));
        }
    }

    void Place(Chunk chunk, Vector2Int coord)
    {
        chunk.coord = coord;
        chunk.hasCoord = true;
        chunk.root.name = $"Chunk {coord.x},{coord.y}";
        chunk.root.position = new Vector3((coord.x + 0.5f) * chunkSize, (coord.y + 0.5f) * chunkSize, 0f);

        uint state = ChunkHash(coord.x, coord.y, worldSeed);
        if (state == 0) state = 1;                // xorshift gets stuck on zero

        if (floorVariants != null && floorVariants.Length > 0)
            chunk.floor.sprite = floorVariants[NextRandom(ref state) % (uint)floorVariants.Length];

        float half = chunkSize * 0.5f;
        float margin = 1f;
        for (int i = 0; i < chunk.props.Length; i++)
        {
            float px = Mathf.Lerp(-half + margin, half - margin, (NextRandom(ref state) & 0xFFFF) / 65535f);
            float py = Mathf.Lerp(-half + margin, half - margin, (NextRandom(ref state) & 0xFFFF) / 65535f);
            // Snap to the pixel grid so props stay sharp under the pixel-perfect camera.
            px = Mathf.Round(px * pixelsPerUnit) / pixelsPerUnit;
            py = Mathf.Round(py * pixelsPerUnit) / pixelsPerUnit;
            chunk.props[i].sprite = propSprites[NextRandom(ref state) % (uint)propSprites.Length];
            chunk.props[i].transform.localPosition = new Vector3(px, py, 0f);
        }

        chunk.root.gameObject.SetActive(true);
    }
}
