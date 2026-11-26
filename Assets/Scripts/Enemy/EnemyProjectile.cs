using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Straight-flying shot from a ranged enemy, and the base of other shot kinds. Pooled by EnemyManager.
// The Broom can shatter it or reflect it back at enemies.
public class EnemyProjectile : MonoBehaviour, IHostileProjectile
{
  const float PlayerRadius = 0.35f;

  [SerializeField] float hitRadius = 0.15f;
  [SerializeField] float lifetime = 4f;

  readonly List<Target> overlaps = new List<Target>();

  [Header("Slow on hit")]
  [Tooltip("Player speed multiplier while slowed; 1 = no slow.")]
  [SerializeField, Range(0.1f, 1f)] float slowMultiplier = 1f;
  [Tooltip("Seconds; 0 = no slow.")]
  [SerializeField] float slowDuration;

  IObjectPool<EnemyProjectile> pool;
  PlayerStats target;
  Transform targetTransform;
  Collider2D targetBody;
  PlayerMovement targetMovement;
  Vector2 velocity;
  float damage;
  float age;

  // Set by Reflect: the shot now hits enemies instead of the player.
  bool reflected;
  DamageInfo reflectedHit;
  LayerMask enemyMask;

  public Vector2 Position => transform.position;
  public float Radius => hitRadius;

  void OnEnable() => HostileProjectiles.Register(this);
  void OnDisable() => HostileProjectiles.Unregister(this);

  protected float Age => age;

  public virtual void Launch(IObjectPool<EnemyProjectile> pool, Vector2 origin, Vector2 direction, float speed,
    float damage, PlayerStats target, Transform targetTransform, PlayerMovement targetMovement)
  {
    this.pool = pool;
    this.target = target;
    this.targetTransform = targetTransform;
    this.targetMovement = targetMovement;
    targetBody = target != null ? target.GetComponent<Collider2D>() : null;
    this.damage = damage;
    velocity = direction.normalized * speed;
    age = 0f;
    reflected = false;
    transform.position = new Vector3(origin.x, origin.y, transform.position.z);
  }

  public void Shatter() => Release();

  public virtual void Reflect(Vector2 direction, in DamageInfo hit, LayerMask enemyMask)
  {
    // A reflected shot can't be swept again.
    HostileProjectiles.Unregister(this);
    reflected = true;
    reflectedHit = hit;
    this.enemyMask = enemyMask;
    velocity = direction.normalized * velocity.magnitude;
    age = 0f;
  }

  void Update()
  {
    float dt = Time.deltaTime;
    if (dt <= 0f) return; // paused

    age += dt;
    if (reflected) UpdateReflected(dt);
    else UpdateFlight(dt);
  }

  // Flies straight until it hits the player or runs out of time. LobbedProjectile flies an arc instead.
  protected virtual void UpdateFlight(float dt)
  {
    Vector2 pos = Move(dt);
    if (TryHitPlayer(pos)) return;
    if (age >= lifetime) Release();
  }

  void UpdateReflected(float dt)
  {
    Vector2 pos = Move(dt);
    if (TargetingService.Query(pos, hitRadius, enemyMask, overlaps, onScreenOnly: false) > 0)
    {
      DamageResolver.Apply(overlaps[0].collider, reflectedHit, pos);
      Release();
      return;
    }
    if (age >= lifetime) Release();
  }

  Vector2 Move(float dt)
  {
    Vector2 pos = (Vector2)transform.position + velocity * dt;
    transform.position = new Vector3(pos.x, pos.y, transform.position.z);
    return pos;
  }

  // Hits and removes the shot when the player is within reach of `pos`.
  protected bool TryHitPlayer(Vector2 pos)
  {
    if (targetBody == null || targetTransform == null || target.IsDead) return false;
    float reach = hitRadius + PlayerRadius;
    if (((Vector2)targetTransform.position - pos).sqrMagnitude > reach * reach) return false;

    if (damage > 0f) DamageResolver.Apply(targetBody, new DamageInfo(damage, DamageKind.PlayerHit, false, 0f, gameObject), pos);
    if (slowDuration > 0f && targetMovement != null) targetMovement.ApplySlow(slowMultiplier, slowDuration);
    Release();
    return true;
  }

  internal void Release()
  {
    if (pool != null) pool.Release(this);
    else Destroy(gameObject);
  }
}
