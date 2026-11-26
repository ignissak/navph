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

  [Header("Hit")]
  [Tooltip("Push on the player, same force scale as weapon knockback; 0 = none.")]
  [SerializeField] float knockback;
  [Tooltip("Flies on through the player instead of stopping. It still hits only once.")]
  [SerializeField] bool piercing;

  IObjectPool<EnemyProjectile> pool;
  PlayerStats target;
  Transform targetTransform;
  Collider2D targetBody;
  PlayerMovement targetMovement;
  Vector2 velocity;
  float damage;
  float age;
  bool hitPlayer;

  // Set by Reflect: the shot now hits enemies instead of the player.
  bool reflected;
  DamageInfo reflectedHit;
  LayerMask enemyMask;

  public Vector2 Position => transform.position;
  public float Radius => hitRadius;
  public float Lifetime => lifetime;

  void OnEnable() => HostileProjectiles.Register(this);
  void OnDisable() => HostileProjectiles.Unregister(this);

  protected float Age => age;
  protected float Damage => damage;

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
    hitPlayer = false;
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

  // Flies straight until it hits the player (or through them when piercing) or runs out of time.
  // LobbedProjectile flies an arc instead.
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

  // Hits the player once when they are within reach of `pos`; true when that removed the shot.
  protected bool TryHitPlayer(Vector2 pos)
  {
    if (hitPlayer || targetBody == null || targetTransform == null || target.IsDead) return false;
    Vector2 playerPos = targetTransform.position;
    float reach = hitRadius + PlayerRadius;
    if ((playerPos - pos).sqrMagnitude > reach * reach) return false;

    hitPlayer = true;
    // Pushed along the flight, so a grazing hit still shoves the player forward, not sideways.
    Vector2 from = velocity.sqrMagnitude > 0f ? playerPos - velocity.normalized : pos;
    if (damage > 0f || knockback > 0f)
      DamageResolver.Apply(targetBody, new DamageInfo(damage, DamageKind.PlayerHit, false, knockback, gameObject), from);
    if (slowDuration > 0f && targetMovement != null) targetMovement.ApplySlow(slowMultiplier, slowDuration);
    if (piercing) return false;
    Release();
    return true;
  }

  internal void Release()
  {
    if (pool != null) pool.Release(this);
    else Destroy(gameObject);
  }
}
