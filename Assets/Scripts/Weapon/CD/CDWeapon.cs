using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// CD: thrown boomerang. Throws `count` CDs one after another, `throwDelay` apart,
// at the nearest on-screen enemies within `area` (range, units). With fewer
// enemies than CDs the targets repeat. See CDProjectile for flight.
public class CDWeapon : Weapon
{
  [SerializeField] CDProjectile projectilePrefab;
  [SerializeField] LayerMask enemyMask;
  [Tooltip("Units past the screen edge an enemy may be and still be picked.")]
  [SerializeField] float screenMargin = 0.5f;
  [Tooltip("Seconds between CDs of one throw when count > 1.")]
  [SerializeField] float throwDelay = 0.2f;

  static readonly Func<Target, float> NearestFirst = t => -t.sqrDistance;

  readonly List<Target> candidates = new List<Target>();
  readonly List<Target> picked = new List<Target>();
  readonly List<Transform> queued = new List<Transform>();
  ObjectPool<CDProjectile> pool;
  WeaponStats queuedStats;
  DamageInfo queuedHit;
  float throwTimer;

  void Awake()
  {
    pool = new ObjectPool<CDProjectile>(
      CreateProjectile,
      cd => cd.gameObject.SetActive(true),
      cd => cd.gameObject.SetActive(false),
      cd => { if (cd != null) Destroy(cd.gameObject); },
      collectionCheck: false,
      defaultCapacity: 4);
  }

  void OnDestroy() => pool?.Clear();

  CDProjectile CreateProjectile()
  {
    // Not parented to the player: a thrown CD must not move with them.
    CDProjectile cd = Instantiate(projectilePrefab);
    cd.gameObject.SetActive(false);
    return cd;
  }

  // `damageMultiplier` is the one Fire() received: 1 for auto-fire, the combo
  // multiplier for TryFireCombo. A combo CD is a crit for every enemy it hits.
  public static DamageInfo ResolveHit(float damage, float damageMultiplier, bool isCombo,
    float knockback, GameObject source)
  {
    return new DamageInfo(damage * damageMultiplier, isCombo ? DamageKind.Crit : DamageKind.Normal,
      isCombo, knockback, source);
  }

  protected override void Fire(in WeaponStats stats, float damageMultiplier)
  {
    if (projectilePrefab == null)
    {
      Debug.LogError($"CDWeapon '{name}' has no projectile prefab.", this);
      return;
    }

    Vector2 origin = Owner.position;
    TargetingService.Query(origin, stats.area, enemyMask, candidates, true, screenMargin);
    int count = Mathf.Max(1, stats.count);
    TargetingService.TopN(candidates, count, NearestFirst, picked);
    if (picked.Count == 0) return;

    // A new shot replaces CDs still waiting from the previous one.
    queued.Clear();
    for (int i = 0; i < count; i++) queued.Add(picked[i % picked.Count].transform);
    queuedStats = stats;
    // Resolved now: IsComboShot is only set during Fire(), not for the staggered throws.
    queuedHit = ResolveHit(stats.damage, damageMultiplier, IsComboShot, stats.knockback, Owner.gameObject);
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

    // Aim from where the player is now; the target may have moved or died
    // during the delay, then fall back to whoever is nearest.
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
    if (direction.sqrMagnitude < 0.0001f) direction = Vector2.right; // enemy on top of the player

    CDProjectile cd = pool.Get();
    cd.Launch(pool, Owner, origin, direction, queuedHit, queuedStats.speed, queuedStats.area, enemyMask);
  }
}
