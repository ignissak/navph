using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Drops blood on free floor around the view now and then; picking one up heals a share of max HP (#43).
public class BloodDropSpawner : MonoBehaviour
{
  // Keeps a drop inside the view far enough from the edge that it shows whole.
  const float EdgeInset = 0.5f;

  [SerializeField] BloodDrop prefab;
  [SerializeField] BloodDropConfigSO config;
  [Tooltip("Optional. Found by the Player tag when empty.")]
  [SerializeField] PlayerStats player;

  readonly List<BloodDrop> drops = new List<BloodDrop>(8);
  ObjectPool<BloodDrop> pool;
  Transform playerTransform;
  float timer;

  void Awake()
  {
    if (prefab == null || config == null)
    {
      Debug.LogError("BloodDropSpawner: assign the blood drop prefab and a BloodDropConfig.", this);
      return;
    }
    int max = Mathf.Max(1, config.maxActive);
    pool = new ObjectPool<BloodDrop>(
      () => { var d = Instantiate(prefab, transform); d.gameObject.SetActive(false); return d; },
      d => d.gameObject.SetActive(true),
      d => d.gameObject.SetActive(false),
      d => { if (d != null) Destroy(d.gameObject); },
      collectionCheck: false, defaultCapacity: max, maxSize: max);

    // Warm-up: every drop that can be out at once exists from the start.
    for (int i = 0; i < max; i++) drops.Add(pool.Get());
    for (int i = 0; i < drops.Count; i++) pool.Release(drops[i]);
    drops.Clear();
  }

  bool ResolvePlayer()
  {
    if (player == null)
    {
      Transform found = PlayerLocator.Find();
      if (found != null) player = found.GetComponent<PlayerStats>();
    }
    if (player != null && playerTransform == null) playerTransform = player.transform;
    return player != null;
  }

  void Update()
  {
    float dt = Time.deltaTime;
    if (dt <= 0f || pool == null) return; // paused
    if (!ResolvePlayer() || player.IsDead) return;

    Vector2 playerPos = playerTransform.position;
    TickDrops(dt, playerPos);

    timer += dt;
    if (timer < config.spawnInterval) return;
    timer -= config.spawnInterval; // keep the remainder so drops do not drift
    if (drops.Count < config.maxActive && TryPlace(playerPos, out Vector2 where)) Spawn(where);
  }

  void Spawn(Vector2 where)
  {
    BloodDrop drop = pool.Get();
    drop.Place(where);
    drops.Add(drop);
  }

  // Same pickup as an XP gem: inside the player's magnet radius the drop flies in, so the Magnet passive
  // widens it too. The player's pivot is at the feet, so a drop is never reached just by walking over it.
  void TickDrops(float dt, Vector2 playerPos)
  {
    if (drops.Count == 0) return;
    // At full HP drops stay on the floor, so their heal is never wasted.
    bool hurt = player.CurrentHp < player.MaxHp;
    float magnet = player.MagnetRadius;
    float pickupSqr = config.pickupRadius * config.pickupRadius;
    float despawnSqr = config.despawnDistance * config.despawnDistance;

    for (int i = drops.Count - 1; i >= 0; i--)
    {
      BloodDrop drop = drops[i];
      Vector2 pos = drop.transform.position;
      Vector2 to = playerPos - pos;
      float sqr = to.sqrMagnitude;

      if (sqr > despawnSqr)
      {
        Remove(i);
        continue;
      }
      if (!hurt) continue;
      if (sqr <= pickupSqr)
      {
        player.Heal(player.MaxHp * config.healShare);
        Remove(i);
        hurt = player.CurrentHp < player.MaxHp;
        continue;
      }
      if (sqr <= magnet * magnet)
      {
        // Speeds up as it closes in, so a drop never hovers just out of reach.
        float speed = config.magnetSpeed * (1f + magnet / Mathf.Max(0.1f, Mathf.Sqrt(sqr)));
        drop.Place(pos + to.normalized * (speed * dt));
      }
    }
  }

  // Swap-remove: order does not matter and the list never shifts.
  void Remove(int i)
  {
    BloodDrop drop = drops[i];
    int last = drops.Count - 1;
    drops[i] = drops[last];
    drops.RemoveAt(last);
    pool.Release(drop);
  }

  // Mostly just past the edge of the view, so the player walks into it; now and then inside the view.
  // Spots inside a wall or furniture are rejected.
  bool TryPlace(Vector2 playerPos, out Vector2 where)
  {
    where = default;
    // Without a camera there is no view edge to place around.
    if (Camera.main == null) return false;

    Rect view = ScreenBounds.World;
    bool onScreen = Random.value < config.onScreenChance;
    float nearSqr = config.minPlayerDistance * config.minPlayerDistance;

    for (int i = 0; i < config.placementTries; i++)
    {
      Vector2 p = onScreen ? InsideView(view) : OutsideView(view);
      if (onScreen && (p - playerPos).sqrMagnitude < nearSqr) continue;
      if (config.obstacleMask.value != 0
          && Physics2D.OverlapCircle(p, config.obstacleRadius, config.obstacleMask) != null) continue;
      where = p;
      return true;
    }
    return false;
  }

  static Vector2 InsideView(Rect view) => new Vector2(
    Random.Range(view.xMin + EdgeInset, view.xMax - EdgeInset),
    Random.Range(view.yMin + EdgeInset, view.yMax - EdgeInset));

  // A point on the view's rectangle grown by a random depth, spread evenly along its perimeter.
  Vector2 OutsideView(Rect view)
  {
    float d = Random.Range(config.offScreenMin, config.offScreenMax);
    float xMin = view.xMin - d, yMin = view.yMin - d;
    float w = view.width + 2f * d, h = view.height + 2f * d;
    float t = Random.value * 2f * (w + h);
    if (t < w) return new Vector2(xMin + t, yMin);
    t -= w;
    if (t < w) return new Vector2(xMin + t, yMin + h);
    t -= w;
    if (t < h) return new Vector2(xMin, yMin + t);
    return new Vector2(xMin + w, yMin + t - h);
  }
}
