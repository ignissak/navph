using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// One Ricochet CD. Flies out like the CD; every time it hits an enemy it turns to the nearest
// enemy it has not hit yet within `range`, up to `bounces` times. After the last bounce, with
// no one left in range, or past `range` without a hit, it flies back to the owner's current
// position. Each enemy is hit once on the way out (bounces included) and once on the way back.
public class RicochetCDProjectile : MonoBehaviour
{
  enum Leg { Out, Bounce, Back }

  [Tooltip("Hit detection radius, units.")]
  [SerializeField] float hitRadius = 0.4f;
  [Tooltip("Distance to the owner that counts as caught.")]
  [SerializeField] float catchDistance = 0.3f;
  [Tooltip("Safety cap so a CD whose owner is gone cannot fly forever.")]
  [SerializeField] float maxLifetime = 8f;

  readonly HashSet<Collider2D> hitThisLeg = new HashSet<Collider2D>();
  readonly List<Target> overlaps = new List<Target>();

  IObjectPool<RicochetCDProjectile> pool;
  Transform owner;
  Vector2 direction;
  DamageInfo hit;
  float speed;
  float range;
  int bouncesLeft;
  LayerMask enemyMask;
  float screenMargin;

  bool flying;
  Leg leg;
  Transform bounceTarget;
  float travelled;
  float age;

  public void Launch(IObjectPool<RicochetCDProjectile> pool, Transform owner, Vector2 origin, Vector2 direction,
    in DamageInfo hit, float speed, float range, int bounces, LayerMask enemyMask, float screenMargin)
  {
    this.pool = pool;
    this.owner = owner;
    this.direction = direction.normalized;
    this.hit = hit;
    // Floored: an unauthored 0 would never finish the outbound leg.
    this.speed = Mathf.Max(speed, 0.01f);
    this.range = Mathf.Max(range, 0.01f);
    bouncesLeft = Mathf.Max(bounces, 0);
    this.enemyMask = enemyMask;
    this.screenMargin = screenMargin;

    transform.position = new Vector3(origin.x, origin.y, transform.position.z);
    transform.localScale = new Vector3(0.5f, 0.5f, 1f); // same size as the CD
    flying = true;
    leg = Leg.Out;
    bounceTarget = null;
    travelled = 0f;
    age = 0f;
    hitThisLeg.Clear();
  }

  void Update()
  {
    float dt = Time.deltaTime;
    if (!flying || dt <= 0f) return; // paused

    age += dt;
    Vector2 position = transform.position;
    float step = speed * dt;

    switch (leg)
    {
      case Leg.Out:
        position += direction * step;
        travelled += step;
        if (travelled >= range) StartBack();
        break;

      case Leg.Bounce:
        // The target died or was pooled on the way: pick another or give up.
        if (!IsAlive(bounceTarget) && !PickBounceTarget(position)) StartBack();
        else position = Vector2.MoveTowards(position, bounceTarget.position, step);
        break;

      default:
        // The owner's live position, not where the CD was thrown from.
        Vector2 target = owner != null ? (Vector2)owner.position : position;
        position = Vector2.MoveTowards(position, target, step);
        if (owner == null || (position - target).sqrMagnitude <= catchDistance * catchDistance)
        {
          Finish();
          return;
        }
        break;
    }

    transform.position = new Vector3(position.x, position.y, transform.position.z);
    bool hitSomeone = HitOverlaps(position);

    if (hitSomeone && leg != Leg.Back)
    {
      if (bouncesLeft > 0 && PickBounceTarget(position))
      {
        bouncesLeft--;
        leg = Leg.Bounce;
      }
      else StartBack();
    }

    if (age >= maxLifetime) Finish();
  }

  // Nearest on-screen enemy within range that this leg has not hit yet.
  bool PickBounceTarget(Vector2 position)
  {
    bounceTarget = null;
    TargetingService.Query(position, range, enemyMask, overlaps, true, screenMargin);
    float best = float.MaxValue;
    for (int i = 0; i < overlaps.Count; i++)
    {
      Target t = overlaps[i];
      if (hitThisLeg.Contains(t.collider) || t.sqrDistance >= best) continue;
      best = t.sqrDistance;
      bounceTarget = t.transform;
    }
    return bounceTarget != null;
  }

  // True when at least one enemy was hit for the first time this leg.
  bool HitOverlaps(Vector2 position)
  {
    bool any = false;
    TargetingService.Query(position, hitRadius, enemyMask, overlaps, onScreenOnly: false);
    for (int i = 0; i < overlaps.Count; i++)
    {
      Collider2D target = overlaps[i].collider;
      if (!hitThisLeg.Add(target)) continue;
      DamageResolver.Apply(target, hit, position);
      any = true;
    }
    return any;
  }

  void StartBack()
  {
    leg = Leg.Back;
    bounceTarget = null;
    hitThisLeg.Clear(); // new leg: everyone can be hit once more
  }

  static bool IsAlive(Transform t) => t != null && t.gameObject.activeInHierarchy;

  void Finish()
  {
    if (!flying) return;
    flying = false;
    if (pool != null) pool.Release(this);
    else Destroy(gameObject);
  }
}
