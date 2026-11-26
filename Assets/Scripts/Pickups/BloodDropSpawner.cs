using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Drops blood on free floor near the player now and then; touching one heals a share of max HP (#43).
public class BloodDropSpawner : MonoBehaviour
{
  [SerializeField] BloodDrop prefab;
  [Tooltip("Optional. Found by the Player tag when empty.")]
  [SerializeField] PlayerStats player;

  [Header("Healing")]
  [Tooltip("Share of max HP one drop heals. 0.15 = 15 %.")]
  [Range(0f, 1f)]
  [SerializeField] float healShare = 0.15f;
  [Tooltip("Units from the player at which a drop is picked up.")]
  [SerializeField] float pickupRadius = 0.5f;

  [Header("Spawning")]
  [Tooltip("Seconds between drops.")]
  [SerializeField] float spawnInterval = 30f;
  [Tooltip("Drops on the map at once. No new drop while this many are out.")]
  [SerializeField] int maxActive = 3;
  [Tooltip("A drop lands this many units or more from the player.")]
  [SerializeField] float minDistance = 4f;
  [Tooltip("A drop lands this many units or less from the player.")]
  [SerializeField] float maxDistance = 12f;
  [Tooltip("A drop left this far behind is recycled.")]
  [SerializeField] float despawnDistance = 30f;

  [Header("Placement")]
  [Tooltip("Spots that overlap a collider on these layers are rejected.")]
  [SerializeField] LayerMask obstacleMask = 1;
  [SerializeField] float obstacleRadius = 0.3f;
  [SerializeField] int placementTries = 8;

  readonly List<BloodDrop> drops = new List<BloodDrop>(8);
  ObjectPool<BloodDrop> pool;
  Transform playerTransform;
  float timer;

  void OnValidate()
  {
    pickupRadius = Mathf.Max(0.05f, pickupRadius);
    spawnInterval = Mathf.Max(0.1f, spawnInterval);
    maxActive = Mathf.Max(1, maxActive);
    minDistance = Mathf.Max(0f, minDistance);
    maxDistance = Mathf.Max(minDistance, maxDistance);
    despawnDistance = Mathf.Max(maxDistance, despawnDistance);
    obstacleRadius = Mathf.Max(0f, obstacleRadius);
    placementTries = Mathf.Max(1, placementTries);
  }

  void Awake()
  {
    if (prefab == null)
    {
      Debug.LogError("BloodDropSpawner: no blood drop prefab assigned.", this);
      return;
    }
    pool = new ObjectPool<BloodDrop>(
      () => { var d = Instantiate(prefab, transform); d.gameObject.SetActive(false); return d; },
      d => d.gameObject.SetActive(true),
      d => d.gameObject.SetActive(false),
      d => { if (d != null) Destroy(d.gameObject); },
      collectionCheck: false, defaultCapacity: maxActive, maxSize: maxActive);

    // Warm-up: every drop that can be out at once exists from the start.
    for (int i = 0; i < maxActive; i++) drops.Add(pool.Get());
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
    TickDrops(playerPos);

    timer += dt;
    if (timer < spawnInterval) return;
    timer -= spawnInterval; // keep the remainder so drops do not drift
    if (drops.Count < maxActive && TryPlace(playerPos, out Vector2 where)) Spawn(where);
  }

  void Spawn(Vector2 where)
  {
    BloodDrop drop = pool.Get();
    drop.Place(where);
    drops.Add(drop);
  }

  void TickDrops(Vector2 playerPos)
  {
    bool hurt = player.CurrentHp < player.MaxHp;
    float pickupSqr = pickupRadius * pickupRadius;
    float despawnSqr = despawnDistance * despawnDistance;

    for (int i = drops.Count - 1; i >= 0; i--)
    {
      BloodDrop drop = drops[i];
      float sqr = ((Vector2)drop.transform.position - playerPos).sqrMagnitude;

      // At full HP the drop stays on the floor, so its heal is never wasted.
      if (hurt && sqr <= pickupSqr)
      {
        player.Heal(player.MaxHp * healShare);
        Remove(i);
        hurt = player.CurrentHp < player.MaxHp;
        continue;
      }
      if (sqr > despawnSqr) Remove(i);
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

  // A random spot in the ring around the player that is not inside a wall or furniture.
  bool TryPlace(Vector2 playerPos, out Vector2 where)
  {
    for (int i = 0; i < placementTries; i++)
    {
      Vector2 dir = Random.insideUnitCircle;
      if (dir.sqrMagnitude < 0.0001f) continue;
      Vector2 p = playerPos + dir.normalized * Random.Range(minDistance, maxDistance);
      if (obstacleMask.value != 0 && Physics2D.OverlapCircle(p, obstacleRadius, obstacleMask) != null) continue;
      where = p;
      return true;
    }
    where = default;
    return false;
  }
}
