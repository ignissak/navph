using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// One thrown CD: flies `range` units along a direction fixed at throw time,
// then flies back to the owner's current position. Pierces; each enemy is hit
// at most once per leg (out, back).
public class CDProjectile : MonoBehaviour
{
  [Tooltip("Hit detection radius, units.")]
  [SerializeField] float hitRadius = 0.4f;
  [Tooltip("Distance to the owner that counts as caught.")]
  [SerializeField] float catchDistance = 0.3f;
  [Tooltip("Safety cap so a CD whose owner is gone cannot fly forever.")]
  [SerializeField] float maxLifetime = 6f;

  readonly HashSet<Collider2D> hitThisLeg = new HashSet<Collider2D>();
  readonly List<Target> overlaps = new List<Target>();

  IObjectPool<CDProjectile> pool;
  Transform owner;
  Vector2 direction;
  float damage;
  float knockback;
  float speed;
  float range;
  LayerMask enemyMask;

  bool flying;
  bool returning;
  float travelled;
  float age;

  public void Launch(IObjectPool<CDProjectile> pool, Transform owner, Vector2 origin, Vector2 direction,
    float damage, float knockback, float speed, float range, LayerMask enemyMask)
  {
    this.pool = pool;
    this.owner = owner;
    this.direction = direction.normalized;
    this.damage = damage;
    this.knockback = knockback;
    // Floored: an unauthored 0 would never finish the outbound leg.
    this.speed = Mathf.Max(speed, 0.01f);
    this.range = Mathf.Max(range, 0.01f);
    this.enemyMask = enemyMask;

    transform.position = new Vector3(origin.x, origin.y, transform.position.z);
    transform.localScale = new Vector3(0.5f, 0.5f, 1f);
    flying = true;
    returning = false;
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

    if (!returning)
    {
      position += direction * step;
      travelled += step;
      if (travelled >= range)
      {
        returning = true;
        hitThisLeg.Clear(); // new leg: everyone can be hit once more
      }
    }
    else
    {
      // The owner's live position, not where the CD was thrown from.
      Vector2 target = owner != null ? (Vector2)owner.position : position;
      position = Vector2.MoveTowards(position, target, step);
      if (owner == null || (position - target).sqrMagnitude <= catchDistance * catchDistance)
      {
        Finish();
        return;
      }
    }

    transform.position = new Vector3(position.x, position.y, transform.position.z);
    HitOverlaps(position);

    if (age >= maxLifetime) Finish();
  }

  void HitOverlaps(Vector2 position)
  {
    // Not limited to the screen: a CD past the edge still hits what it touches.
    TargetingService.Query(position, hitRadius, enemyMask, overlaps, onScreenOnly: false);
    for (int i = 0; i < overlaps.Count; i++)
    {
      Collider2D hit = overlaps[i].collider;
      if (hitThisLeg.Add(hit)) DamageResolver.Apply(hit, damage, position, knockback);
    }
  }

  void Finish()
  {
    if (!flying) return;
    flying = false;
    if (pool != null) pool.Release(this);
    else Destroy(gameObject);
  }
}
