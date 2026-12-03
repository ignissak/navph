using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Ricochet CD, the CD's evolution with XP Boost (GDD §6). Throws like the CD: `count` CDs
// `throwDelay` apart at the nearest on-screen enemies within `area`. Each CD then bounces
// from enemy to enemy `bounces` times before it flies back. See RicochetCDProjectile.
public class RicochetCDWeapon : Weapon
{
  [SerializeField] RicochetCDProjectile projectilePrefab;
  [SerializeField] LayerMask enemyMask;
  [Tooltip("Units past the screen edge an enemy may be and still be picked.")]
  [SerializeField] float screenMargin = 0.5f;
  [Tooltip("Seconds between CDs of one throw when count > 1.")]
  [SerializeField] float throwDelay = 0.2f;

  static readonly Func<Target, float> NearestFirst = t => -t.sqrDistance;

  readonly List<Target> candidates = new List<Target>();
  readonly List<Target> picked = new List<Target>();
  readonly List<Transform> queued = new List<Transform>();
  ObjectPool<RicochetCDProjectile> pool;
  WeaponStats queuedStats;
  DamageInfo queuedHit;
  float throwTimer;

  void Awake()
  {
    pool = new ObjectPool<RicochetCDProjectile>(
      CreateProjectile,
      cd => cd.gameObject.SetActive(true),
      cd => cd.gameObject.SetActive(false),
      cd => { if (cd != null) Destroy(cd.gameObject); },
      collectionCheck: false,
      defaultCapacity: 4);
  }

  void OnDestroy() => pool?.Clear();

  RicochetCDProjectile CreateProjectile()
  {
    // Not parented to the player: a thrown CD must not move with them.
    RicochetCDProjectile cd = Instantiate(projectilePrefab);
    cd.gameObject.SetActive(false);
    return cd;
  }

  protected override void Fire(in WeaponStats stats, float damageMultiplier)
  {
    if (projectilePrefab == null)
    {
      Debug.LogError($"RicochetCDWeapon '{name}' has no projectile prefab.", this);
      return;
    }

    Vector2 origin = Owner.position;
    TargetingService.Query(origin, stats.area, enemyMask, candidates, true, screenMargin);
    int count = Mathf.Max(1, stats.count);
    TargetingService.TopN(candidates, count, NearestFirst, picked);
    if (picked.Count == 0) return;

    queued.Clear();
    for (int i = 0; i < count; i++) queued.Add(picked[i % picked.Count].transform);
    queuedStats = stats;
    // Same rule as the CD: a combo CD is a crit on every enemy it hits, bounces included.
    queuedHit = CDWeapon.ResolveHit(stats.damage, damageMultiplier, IsComboShot, stats.knockback, Owner.gameObject);
    throwTimer = 0f;
    ThrowNext();
  }

  protected override void OnTick(float dt)
  {
    if (queued.Count == 0) return;
    throwTimer -= dt;
    while (throwTimer <= 0f && queued.Count > 0) ThrowNext();
  }

  void ThrowNext()
  {
    Transform target = queued[0];
    queued.RemoveAt(0);
    throwTimer += throwDelay;

    Vector2 origin = Owner.position;
    Vector2 aim;
    if (target != null && target.gameObject.activeInHierarchy) aim = target.position;
    else
    {
      TargetingService.Query(origin, queuedStats.area, enemyMask, candidates, true, screenMargin);
      if (!TargetingService.Nearest(candidates, out Target nearest)) return;
      aim = nearest.transform.position;
    }

    Vector2 direction = aim - origin;
    if (direction.sqrMagnitude < 0.0001f) direction = Vector2.right;

    RicochetCDProjectile cd = pool.Get();
    cd.Launch(pool, Owner, origin, direction, queuedHit, queuedStats.speed, queuedStats.area,
      queuedStats.bounces, enemyMask, screenMargin);
  }
}
