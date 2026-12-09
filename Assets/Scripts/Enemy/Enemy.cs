using System;
using UnityEngine;
using UnityEngine.Pool;

// One enemy instance. It does not move itself: EnemyManager calls Step() once per frame
// for every active enemy, so 300 enemies cost one Update, not 300.
public class Enemy : MonoBehaviour, IDamageable, IKnockbackable, IBossTarget, IKillable
{
  public const string LayerName = "Enemy";
  const float PlayerRadius = 0.35f;
  const float KnockbackSpeedPerForce = 10f; // units/s of initial push per unit of force
  const float KnockbackDecay = 8f;          // per second
  const float KnockbackOverrideSpeed = 2f;  // at this push speed the walk is fully overridden
  const float FlashTime = 0.08f;

  [Tooltip("Half the sprite's width, units. Used for contact range and separation.")]
  [SerializeField] float bodyRadius = 0.4f;
  [Tooltip("Optional. Aura enemies: child sprite drawn 1 unit across, scaled to the aura's diameter.")]
  [SerializeField] Transform auraVisual;

  public EnemySO Data { get; private set; }
  public float Hp { get; private set; }
  public float MaxHp { get; private set; }
  public bool IsDead { get; private set; }
  public bool IsBoss => Data != null && Data.isBoss;
  public float BodyRadius => bodyRadius;

  // Fires exactly once per life; the manager drops the XP gem and returns the enemy to its pool.
  public event Action<Enemy> Died;

  // Died for code that cannot see Enemy (weapons).
  Action killed;
  event Action IKillable.Killed { add => killed += value; remove => killed -= value; }

  // Current and max HP after every change; the boss bar listens.
  public event Action<float, float> HpChanged;

  internal IObjectPool<Enemy> Pool;
  internal int ActiveIndex = -1;

  // Direction of the last walk step; herd mates align with it
  internal Vector2 Heading { get; private set; }

  SpriteRenderer sprite;
  SpriteFlash flash;
  EnemyManager manager;
  PlayerStats playerStats;
  Collider2D playerBody;
  float damageMultiplier = 1f; // wave scaling, set at spawn
  float enrageMultiplier = 1f; // boss enrage, set by the wave manager
  Vector2 knockback;
  float flashTimer;
  float attackTimer;
  float secondaryTimer;
  SwoopMotion swoop;
  ZigZagMotion zigZag;
  StaggerMotion stagger;

  protected EnemyManager Manager => manager;
  protected SpriteRenderer Sprite => sprite;
  protected Collider2D PlayerBody => playerBody;

  protected virtual void Awake()
  {
    sprite = GetComponent<SpriteRenderer>();
    flash = new SpriteFlash(sprite);
    int layer = LayerMask.NameToLayer(LayerName);
    if (layer >= 0) gameObject.layer = layer;
  }

  // Called by the manager each time the enemy leaves the pool.
  public void Init(EnemySO data, float hpMultiplier, EnemyManager owner, PlayerStats stats, float damageMultiplier = 1f)
  {
    this.damageMultiplier = Mathf.Max(0f, damageMultiplier);
    Data = data;
    manager = owner;
    playerStats = stats;
    playerBody = stats != null ? stats.GetComponent<Collider2D>() : null;
    MaxHp = data.hp * Mathf.Max(0.01f, hpMultiplier);
    // The radius lives only in the asset, so the circle always matches the damage range.
    if (auraVisual != null) auraVisual.localScale = Vector3.one * (data.attackRange * 2f);
    ResetForSpawn();
  }

  // Boss enrage (GDD §3.8): +bonus speed and damage per step. Always computed from the asset, never stacked into a field.
  public void SetEnrage(int steps, float bonusPerStep) => enrageMultiplier = 1f + bonusPerStep * Mathf.Max(0, steps);

  // A hit never drops below 1; zero stays zero (a shot that only applies an effect).
  public float DamageMultiplier => damageMultiplier;
  public float EnrageMultiplier => enrageMultiplier;

  public float HitDamage(float baseDamage)
  {
    if (baseDamage <= 0f) return 0f;
    return Mathf.Max(1f, Mathf.Floor(baseDamage * damageMultiplier * enrageMultiplier));
  }

  public void ResetForSpawn()
  {
    enrageMultiplier = 1f;
    Hp = MaxHp;
    IsDead = false;
    knockback = Vector2.zero;
    Heading = Vector2.zero;
    flashTimer = 0f;
    attackTimer = Data != null ? Data.attackCooldown : 0f;
    if (Data != null)
    {
      // group spawned together does not shoot in sync
      secondaryTimer = Data.secondaryCooldown * UnityEngine.Random.Range(0.5f, 1f);
      swoop.Reset(Data);
      zigZag.Reset(Data);
      stagger.Reset();
      OnSpawn();
    }
    flash.Set(false);
  }

  // The enemy is the source, so the run can tell what killed the player.
  DamageInfo PlayerHit(float amount) => new DamageInfo(amount, DamageKind.PlayerHit, false, 0f, gameObject);

  public virtual void TakeDamage(DamageInfo info)
  {
    if (IsDead || info.Amount <= 0f) return;
    Hp -= info.Amount;
    HpChanged?.Invoke(Mathf.Max(0f, Hp), MaxHp);
    flashTimer = FlashTime;
    flash.Set(true);
    if (Hp <= 0f) Die();
  }


  public void ApplyKnockback(Vector2 direction, float force)
  {
    if (IsDead || Data == null) return;
    knockback += direction * (force * KnockbackSpeedPerForce * (1f - Data.knockbackResistance));
  }

  void Die()
  {
    if (IsDead) return;
    IsDead = true;
    // Before Died: its listeners return the enemy to the pool.
    killed?.Invoke();
    Died?.Invoke(this);
  }

  // `separation` is a velocity (units/s) pushing away from crowded neighbours.
  // `flock` is the herd steering for Flock enemies, zero for the rest.
  internal void Step(float dt, Vector2 playerPos, Vector2 separation, Vector2 flock)
  {
    Vector2 pos = transform.position;
    Vector2 toPlayer = playerPos - pos;
    float dist = toPlayer.magnitude;
    Vector2 dir = dist > 0.0001f ? toPlayer / dist : Vector2.zero;

    // Kostlivčí poklad (GDD §8): a non-boss melee enemy goes for an allied skeleton close to
    // it. Shooters keep to the player, since their shots can only hit the player.
    bool lured = !IsBoss && Data.attack != EnemyAttack.Ranged;
    AllySkeleton ally = lured ? AllySkeleton.Nearest(pos) : null;
    Vector2 chaseDir = dir;
    float chaseDist = dist;
    if (ally != null)
    {
      Vector2 toAlly = ally.Position - pos;
      chaseDist = toAlly.magnitude;
      chaseDir = chaseDist > 0.0001f ? toAlly / chaseDist : Vector2.zero;
    }

    Heading = IsHolding ? Vector2.zero : MoveDirection(chaseDir, chaseDist, dt, flock);
    Vector2 walk = Heading * (Data.SpeedUnits * enrageMultiplier);

    // Knockback beats the walk: while a hit still pushes hard, the enemy cannot walk against it.
    float push = knockback.magnitude;
    if (push > 0.01f)
    {
      walk *= 1f - Mathf.Clamp01(push / KnockbackOverrideSpeed);
      knockback *= Mathf.Exp(-KnockbackDecay * dt);
    }
    else knockback = Vector2.zero;

    pos += (walk + separation + knockback) * dt;
    transform.position = new Vector3(pos.x, pos.y, transform.position.z);

    // Sprites are drawn facing right; mirror for left (§5.1). Facing follows the walk, not the push.
    // Zig-zag legs swing sideways every half period, and a kiting enemy backs off and throws
    // at the player, so both face the player's side instead; the dead zone keeps them steady
    // when the player is straight above or below.
    bool facePlayer = Data.movement == EnemyMovement.ZigZag || Data.movement == EnemyMovement.Kite;
    float faceX = facePlayer ? (Mathf.Abs(chaseDir.x) > 0.1f ? chaseDir.x : 0f) : walk.x;
    if (sprite != null && Mathf.Abs(faceX) > 0.01f) sprite.flipX = faceX < 0f;

    if (flashTimer > 0f)
    {
      flashTimer -= dt;
      if (flashTimer <= 0f) flash.Set(false);
    }

    Attack(dt, pos, dir, dist, ally, chaseDist);
  }

  Vector2 MoveDirection(Vector2 dir, float dist, float dt, Vector2 flock)
  {
    switch (Data.movement)
    {
      case EnemyMovement.Flock:
        {
          // (dancing zombie, GDD §3.7): head for the player, steered by the herd.
          Vector2 v = dir + flock;
          return v.sqrMagnitude > 0.0001f ? v.normalized : dir;
        }

      case EnemyMovement.ZigZag:
        return zigZag.Step(Data, dir, dt);

      case EnemyMovement.Orbit:
        {
          // Close in until the orbit radius, then circle around the player.
          Vector2 tangent = new Vector2(-dir.y, dir.x);
          float radial = Mathf.Clamp((dist - Data.orbitRadius) / Data.orbitRadius, -1f, 1f);
          Vector2 v = dir * radial + tangent * 0.8f;
          return v.sqrMagnitude > 0.0001f ? v.normalized : tangent;
        }

      case EnemyMovement.Kite:
        if (dist > Data.preferredRange) return dir;
        if (dist < Data.preferredRange * 0.75f) return -dir;
        return Vector2.zero;

      case EnemyMovement.Swoop:
        return swoop.Step(Data, dir, dist, dt);

      case EnemyMovement.Stagger:
        return stagger.Step(Data, dir, dt);

      default:
        return dir;
    }
  }

  // `ally` is the skeleton the enemy goes for (null = none), `allyDist` the distance to it.
  // Contact and aura hit the player and that skeleton, whichever are in reach; shots and boss
  // attacks always go at the player.
  void Attack(float dt, Vector2 pos, Vector2 dir, float dist, AllySkeleton ally, float allyDist)
  {
    if (playerStats == null || playerBody == null || playerStats.IsDead) return;
    SecondaryShot(dt, pos, dir, dist);
    AttackStep(dt, pos, dir, dist);
    attackTimer -= dt;
    if (attackTimer > 0f) return;

    switch (Data.attack)
    {
      case EnemyAttack.Contact:
        {
          bool hitsPlayer = dist <= bodyRadius + PlayerRadius;
          bool hitsAlly = ally != null && allyDist <= bodyRadius + ally.Radius;
          if (!hitsPlayer && !hitsAlly) return;
          attackTimer = Data.attackCooldown;
          // Computed per hit from the asset, never written back, so damage cannot compound.
          DamageInfo hit = PlayerHit(HitDamage(Data.damage));
          if (hitsPlayer) DamageResolver.Apply(playerBody, hit, pos);
          if (hitsAlly) DamageResolver.Apply(ally.Body, hit, pos);
          break;
        }

      case EnemyAttack.Aura:
        {
          bool hitsPlayer = dist <= Data.attackRange;
          bool hitsAlly = ally != null && allyDist <= Data.attackRange;
          if (!hitsPlayer && !hitsAlly) return;
          attackTimer = Data.attackCooldown;
          // Damage per second
          DamageInfo hit = PlayerHit(Data.damage * damageMultiplier * enrageMultiplier * Data.attackCooldown);
          if (hitsPlayer) DamageResolver.Apply(playerBody, hit, pos);
          if (hitsAlly) DamageResolver.Apply(ally.Body, hit, pos);
          break;
        }

      case EnemyAttack.Ranged:
        if (dist > Data.attackRange || Data.projectile == null) return;
        attackTimer = Data.attackCooldown;
        manager.FireProjectile(Data.projectile, pos, dir, HitDamage(Data.damage), Data.ProjectileSpeedUnits, !IsBoss);
        break;
    }
  }

  // Waits at zero while the player is out of range, so it fires as soon as they come close.
  void SecondaryShot(float dt, Vector2 pos, Vector2 dir, float dist)
  {
    if (Data.secondaryShot == null) return;
    secondaryTimer = Mathf.Max(0f, secondaryTimer - dt);
    if (secondaryTimer > 0f || dist > Data.secondaryRange) return;
    secondaryTimer = Data.secondaryCooldown;
    manager.FireProjectile(Data.secondaryShot, pos, dir, HitDamage(Data.secondaryDamage), Data.SecondarySpeedUnits, !IsBoss);
  }

  // Hooks for enemies with more behaviour, e.g. Boss.
  // Called on every spawn, after the base state is reset.
  protected virtual void OnSpawn() { }

  // True while the enemy stands still on purpose (winding up an attack). Knockback still moves it.
  protected virtual bool IsHolding => false;

  // Each frame the player is alive, after movement and facing.
  protected virtual void AttackStep(float dt, Vector2 pos, Vector2 dir, float dist) { }

  // Restarts the normal attack's cooldown, so a special that just hit is not followed by a contact hit.
  protected void RestartAttackCooldown() => attackTimer = Data.attackCooldown;
}
