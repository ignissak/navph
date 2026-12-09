using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Owns every active enemy, enemy shot and XP gem. One Update walks them all.
// The wave system (#9) spawns through Spawn(); nothing else creates enemies.
public class EnemyManager : MonoBehaviour
{
  const int BucketCount = 1024; // power of two: the hash is masked, not divided

  public static EnemyManager Instance { get; private set; }

  [Tooltip("Optional. Found by the Player tag when empty.")]
  [SerializeField] Transform player;
  [SerializeField] XpGem gemPrefab;

  [Header("Separation")]
  [Tooltip("Cell size of the neighbour grid, units. About two body radii.")]
  [SerializeField] float cellSize = 1f;
  [Tooltip("Units/s of push at full overlap.")]
  [SerializeField] float separationSpeed = 2.5f;

  [Header("XP gems")]
  [SerializeField] float gemPickupRadius = 0.5f;
  [SerializeField] float gemMagnetSpeed = 9f;
  [Tooltip("XP of a strong (red) gem.")]
  [SerializeField] float strongGemXp = 20f;
  [Tooltip("Chance a kill drops a strong gem instead of its own. 0.04 = 4 %.")]
  [Range(0f, 1f)]
  [SerializeField] float strongGemChance = 0.04f;
  [Tooltip("Strong gems a boss always drops on top of its own gem: at least, at most.")]
  [SerializeField] int bossStrongGemsMin = 1;
  [SerializeField] int bossStrongGemsMax = 3;
  [Tooltip("Units a boss's strong gems scatter around where it died.")]
  [SerializeField] float bossGemScatter = 0.8f;

  readonly List<Enemy> active = new List<Enemy>(512);
  readonly List<XpGem> gems = new List<XpGem>(256);
  readonly List<EnemyProjectile> shots = new List<EnemyProjectile>(64); // in flight
  readonly Dictionary<EnemySO, ObjectPool<Enemy>> enemyPools = new Dictionary<EnemySO, ObjectPool<Enemy>>();
  readonly Dictionary<EnemyProjectile, ObjectPool<EnemyProjectile>> shotPools =
    new Dictionary<EnemyProjectile, ObjectPool<EnemyProjectile>>();
  ObjectPool<XpGem> gemPool;

  // Neighbour grid as linked lists in flat arrays: no allocation per frame.
  readonly int[] bucketHead = new int[BucketCount];
  int[] nextInBucket = new int[512];
  // Per active index, filled by BuildGrid: the cell and the position at the start of the frame.
  int[] cellX = new int[512];
  int[] cellY = new int[512];
  Vector2[] gridPos = new Vector2[512];

  PlayerStats playerStats;
  PlayerMovement playerMovement;

  public int ActiveCount => active.Count;
  public int GemCount => gems.Count;
  public IReadOnlyList<Enemy> Active => active;

  // Fires once per kill, before the enemy returns to its pool. Score (#36) listens here.
  public event Action<Enemy> EnemyDied;
  public event Action<float> GemCollected;   // XP value of a gem the player just picked up

  // Domain reload is off: drop the previous Play session's instance.
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics() => Instance = null;

  void OnValidate()
  {
    // A tiny cell makes the Flock scan visit huge numbers of cells, zero would never end.
    cellSize = Mathf.Max(0.25f, cellSize);
    strongGemXp = Mathf.Max(0f, strongGemXp);
    bossStrongGemsMin = Mathf.Max(0, bossStrongGemsMin);
    bossStrongGemsMax = Mathf.Max(bossStrongGemsMin, bossStrongGemsMax);
    bossGemScatter = Mathf.Max(0f, bossGemScatter);
  }

  void Awake()
  {
    Instance = this;
    if (gemPrefab != null)
      gemPool = new ObjectPool<XpGem>(
        () => { var g = Instantiate(gemPrefab, transform); g.gameObject.SetActive(false); return g; },
        g => g.gameObject.SetActive(true),
        g => g.gameObject.SetActive(false),
        g => { if (g != null) Destroy(g.gameObject); },
        collectionCheck: false, defaultCapacity: 64);
  }

  void OnDestroy()
  {
    if (Instance == this) Instance = null;
  }

  public void SetPlayer(Transform target)
  {
    player = target;
    playerStats = target != null ? target.GetComponent<PlayerStats>() : null;
    playerMovement = target != null ? target.GetComponent<PlayerMovement>() : null;
  }

  bool ResolvePlayer()
  {
    if (player == null) SetPlayer(PlayerLocator.Find());
    else if (playerStats == null) SetPlayer(player);
    return player != null;
  }

  // ---- spawning

  public Enemy Spawn(EnemySO data, Vector2 position, float hpMultiplier = 1f, float damageMultiplier = 1f)
  {
    if (data == null || data.prefab == null)
    {
      Debug.LogError("EnemyManager.Spawn: enemy asset or its prefab is missing.", this);
      return null;
    }
    ResolvePlayer();

    if (!enemyPools.TryGetValue(data, out var pool))
    {
      pool = CreateEnemyPool(data);
      enemyPools.Add(data, pool);
    }

    Enemy enemy = pool.Get();
    enemy.transform.position = new Vector3(position.x, position.y, enemy.transform.position.z);
    enemy.Init(data, hpMultiplier, this, playerStats, damageMultiplier);
    enemy.ActiveIndex = active.Count;
    active.Add(enemy);
    return enemy;
  }

  ObjectPool<Enemy> CreateEnemyPool(EnemySO data)
  {
    ObjectPool<Enemy> pool = null;
    pool = new ObjectPool<Enemy>(
      () =>
      {
        Enemy e = Instantiate(data.prefab, transform);
        e.Pool = pool;
        e.Died += OnEnemyDied;
        e.gameObject.SetActive(false);
        return e;
      },
      e => e.gameObject.SetActive(true),
      e => e.gameObject.SetActive(false),
      e => { if (e != null) Destroy(e.gameObject); },
      collectionCheck: false, defaultCapacity: 64);
    return pool;
  }

  void OnEnemyDied(Enemy enemy)
  {
    Vector2 where = enemy.transform.position;
    float xp = enemy.Data.xp;
    bool boss = enemy.IsBoss;
    EnemyDied?.Invoke(enemy);
    Despawn(enemy);

    if (boss)
    {
      DropGem(where, xp);
      int count = UnityEngine.Random.Range(bossStrongGemsMin, bossStrongGemsMax + 1);
      for (int i = 0; i < count; i++)
        DropGem(where + UnityEngine.Random.insideUnitCircle * bossGemScatter, strongGemXp, true);
    }
    // An enemy worth no XP never rolls a strong gem.
    else if (xp > 0f && UnityEngine.Random.value < strongGemChance) DropGem(where, strongGemXp, true);
    else DropGem(where, xp);
  }

  // Returns the enemy to its pool without a drop (used by ClearAll and the wave system).
  public void Despawn(Enemy enemy)
  {
    int i = enemy.ActiveIndex;
    if (i < 0 || i >= active.Count || active[i] != enemy) return;

    // Swap-remove keeps removal O(1); the moved enemy gets its new index.
    Enemy last = active[active.Count - 1];
    active[i] = last;
    last.ActiveIndex = i;
    active.RemoveAt(active.Count - 1);
    enemy.ActiveIndex = -1;
    enemy.Pool.Release(enemy);
  }

  // Also used by test scenes to scatter gems without killing anything.
  public void DropGem(Vector2 position, float xp, bool strong = false)
  {
    if (gemPool == null || xp <= 0f) return;
    XpGem gem = gemPool.Get();
    gem.Setup(position, xp, strong);
    gems.Add(gem);
  }

  public void ClearAll()
  {
    for (int i = active.Count - 1; i >= 0; i--) Despawn(active[i]);
    for (int i = gems.Count - 1; i >= 0; i--) gemPool.Release(gems[i]);
    gems.Clear();
    // Releasing removes the shot from the list (pool callback), so walk it backwards.
    for (int i = shots.Count - 1; i >= 0; i--) shots[i].Release();
  }

  // ---- enemy shots

  // `deflectable` false keeps the shot off HostileProjectiles, so the Broom can neither
  // shatter nor reflect it. Bosses fire such shots.
  public EnemyProjectile FireProjectile(EnemyProjectile prefab, Vector2 origin, Vector2 direction, float damage, float speed,
    bool deflectable = true)
  {
    if (!shotPools.TryGetValue(prefab, out var pool))
    {
      pool = new ObjectPool<EnemyProjectile>(
        () => { var p = Instantiate(prefab, transform); p.gameObject.SetActive(false); return p; },
        p => p.gameObject.SetActive(true),
        p => { shots.Remove(p); p.gameObject.SetActive(false); },
        p => { if (p != null) Destroy(p.gameObject); },
        collectionCheck: false, defaultCapacity: 16);
      shotPools.Add(prefab, pool);
    }
    EnemyProjectile shot = pool.Get();
    shots.Add(shot);
    shot.Launch(pool, origin, direction, speed, damage, playerStats, player, playerMovement);
    if (!deflectable) HostileProjectiles.Unregister(shot);
    return shot;
  }

  // ---- frame loop

  void Update()
  {
    float dt = Time.deltaTime;
    if (dt <= 0f) return; // paused
    if (!ResolvePlayer()) return;

    Vector2 playerPos = player.position;
    BuildGrid();

    for (int i = active.Count - 1; i >= 0; i--)
    {
      Enemy e = active[i];
      Vector2 flock = e.Data.movement == EnemyMovement.Flock ? Flock(i, e) : Vector2.zero;
      e.Step(dt, playerPos, Separation(i, e), flock);
    }

    TickGems(dt, playerPos);
  }

  void BuildGrid()
  {
    Array.Fill(bucketHead, -1);
    if (nextInBucket.Length < active.Count)
    {
      int size = Mathf.NextPowerOfTwo(active.Count);
      nextInBucket = new int[size];
      cellX = new int[size];
      cellY = new int[size];
      gridPos = new Vector2[size];
    }
    for (int i = 0; i < active.Count; i++)
    {
      Vector2 p = active[i].transform.position;
      int cx = Mathf.FloorToInt(p.x / cellSize);
      int cy = Mathf.FloorToInt(p.y / cellSize);
      cellX[i] = cx;
      cellY[i] = cy;
      gridPos[i] = p;
      int b = Bucket(cx, cy);
      nextInBucket[i] = bucketHead[b];
      bucketHead[b] = i;
    }
  }

  static int Bucket(int cx, int cy) => ((cx * 73856093) ^ (cy * 19349663)) & (BucketCount - 1);

  Vector2 Separation(int index, Enemy e)
  {
    Vector2 p = e.transform.position;
    int cx = Mathf.FloorToInt(p.x / cellSize);
    int cy = Mathf.FloorToInt(p.y / cellSize);
    Vector2 push = Vector2.zero;

    for (int dx = -1; dx <= 1; dx++)
      for (int dy = -1; dy <= 1; dy++)
        for (int j = bucketHead[Bucket(cx + dx, cy + dy)]; j >= 0; j = nextInBucket[j])
        {
          if (j == index) continue;
          Enemy other = active[j];
          Vector2 away = p - (Vector2)other.transform.position;
          float reach = e.BodyRadius + other.BodyRadius;
          float sqr = away.sqrMagnitude;
          if (sqr >= reach * reach) continue; // also drops false neighbours from hash collisions

          if (sqr < 0.0001f)
          {
            // Exactly stacked: any fixed direction separates them, picked by index so the pair splits.
            away = (index & 1) == 0 ? Vector2.right : Vector2.left;
            sqr = 1f;
          }
          float d = Mathf.Sqrt(sqr);
          push += away / d * ((reach - d) / reach);
        }

    return push * separationSpeed;
  }

  // Boids steering among herd mates (same EnemySO within flockRadius): cohesion toward their
  // centre, alignment with their heading and spacing away from those too close. Unitless;
  // Enemy adds it to the direction to the player.
  Vector2 Flock(int index, Enemy e)
  {
    EnemySO data = e.Data;
    Vector2 p = gridPos[index];
    int cx = cellX[index];
    int cy = cellY[index];
    int reach = Mathf.CeilToInt(data.flockRadius / cellSize);
    float radiusSqr = data.flockRadius * data.flockRadius;
    float spacing = data.flockSpacing;

    Vector2 centre = Vector2.zero, heading = Vector2.zero, apart = Vector2.zero;
    int mates = 0;

    for (int dx = -reach; dx <= reach; dx++)
      for (int dy = -reach; dy <= reach; dy++)
      {
        int x = cx + dx, y = cy + dy;
        for (int j = bucketHead[Bucket(x, y)]; j >= 0; j = nextInBucket[j])
        {
          // Only enemies really in this cell: a hash collision must not count anyone twice.
          if (j == index || cellX[j] != x || cellY[j] != y) continue;
          Enemy other = active[j];
          if (other.Data != data) continue;

          Vector2 offset = gridPos[j] - p;
          float sqr = offset.sqrMagnitude;
          if (sqr > radiusSqr) continue;

          mates++;
          centre += offset;
          heading += other.Heading;
          if (sqr < spacing * spacing && sqr > 0.0001f) // exact stacks are left to Separation
          {
            float d = Mathf.Sqrt(sqr);
            apart -= offset / d * (1f - d / spacing);
          }
        }
      }

    if (mates == 0) return Vector2.zero;
    return centre / (mates * data.flockRadius) * data.cohesionWeight
      + heading / mates * data.alignmentWeight
      + apart * data.spacingWeight;
  }

  void TickGems(float dt, Vector2 playerPos)
  {
    if (gems.Count == 0 || playerStats == null) return;
    float magnet = playerStats.MagnetRadius;

    for (int i = gems.Count - 1; i >= 0; i--)
    {
      XpGem gem = gems[i];
      Vector2 pos = gem.transform.position;
      Vector2 to = playerPos - pos;
      float sqr = to.sqrMagnitude;

      if (sqr <= gemPickupRadius * gemPickupRadius)
      {
        playerStats.AddXp(gem.Value);
        GemCollected?.Invoke(gem.Value);
        gems.RemoveAt(i);
        gemPool.Release(gem);
        continue;
      }
      if (sqr <= magnet * magnet)
      {
        // Speeds up as it closes in, so a gem never hovers just out of reach.
        float speed = gemMagnetSpeed * (1f + magnet / Mathf.Max(0.1f, Mathf.Sqrt(sqr)));
        pos += to.normalized * (speed * dt);
        gem.transform.position = new Vector3(pos.x, pos.y, gem.transform.position.z);
      }
    }
  }
}
