using UnityEngine;

// Serialized as ints: add new values at the end only.
public enum EnemyMovement { Chase, Orbit, Kite, ZigZag, Swoop, Flock, Stagger }
public enum EnemyAttack { Contact, Aura, Ranged }

// Authoring asset for one enemy type. New enemies are new assets, not new code.
[CreateAssetMenu(fileName = "Enemy", menuName = "Vampire Disco/Enemy")]
public class EnemySO : ScriptableObject
{
  public const float PixelsPerUnit = 32f;

  [Header("Identity")]
  public string id;
  public string displayName;
  [TextArea] public string description; // Collection text
  [Tooltip("Collection picture. Empty = the prefab's sprite.")]
  public Sprite icon;
  [Tooltip("Pooled per asset. Needs an Enemy component, a Collider2D and a SpriteRenderer.")]
  public Enemy prefab;

  [Header("Stats (GDD §3.5)")]
  public float hp = 10f;
  [Tooltip("Per hit; for Aura this is damage per second.")]
  public float damage = 5f;
  [Tooltip("Pixels per second.")]
  public float speedPx = 40f;
  public float xp = 1f;
  public int firstWave = 1;
  public bool isBoss;
  [Range(0f, 1f)] public float knockbackResistance;

  [Header("Movement")]
  public EnemyMovement movement = EnemyMovement.Chase;
  [Tooltip("ZigZag: how far the path swings to each side of the straight line, pixels.")]
  public float zigZagAmplitudePx = 12f;
  [Tooltip("ZigZag: seconds for one full swing to one side and back to the other.")]
  public float zigZagPeriod = 0.6f;
  [Tooltip("Orbit: distance kept from the player, units. Swoop: horizontal radius of the ellipse.")]
  public float orbitRadius = 4f;
  [Tooltip("Kite: distance kept from the player, units.")]
  public float preferredRange = 6f;
  [Tooltip("Swoop: vertical radius of the ellipse as a fraction of orbitRadius.")]
  [Range(0.2f, 1f)] public float swoopEllipseRatio = 0.6f;
  [Tooltip("Swoop: seconds spent circling before each dive.")]
  public float swoopCircleTime = 2.5f;
  [Tooltip("Swoop: dive speed as a multiple of the normal speed.")]
  public float swoopDiveSpeedMultiplier = 2f;
  [Tooltip("Swoop: how far the dive carries on past the point where the player was, units.")]
  public float swoopDiveOvershoot = 2f;
  [Tooltip("Flock: enemies of the same type within this distance form a herd, units. Capped so the neighbour scan stays cheap.")]
  [Range(0.5f, 4f)] public float flockRadius = 2f;
  [Tooltip("Flock: distance kept from each herd mate, units.")]
  public float flockSpacing = 1f;
  [Tooltip("Flock: pull toward the herd's centre.")]
  public float cohesionWeight = 0.4f;
  [Tooltip("Flock: pull toward the herd's average heading.")]
  public float alignmentWeight = 0.5f;
  [Tooltip("Flock: push away from mates closer than the spacing.")]
  public float spacingWeight = 1f;
  [Tooltip("Stagger: largest swerve from the line to the player, degrees. Under 90 so it always closes in.")]
  [Range(0f, 80f)] public float staggerAngle = 50f;
  [Tooltip("Stagger: how fast the swerve drifts from side to side, noise steps per second.")]
  public float staggerFrequency = 0.8f;

  [Header("Attack")]
  public EnemyAttack attack = EnemyAttack.Contact;
  [Tooltip("Aura radius or ranged firing distance, units. Contact ignores it.")]
  public float attackRange = 1.5f;
  [Tooltip("Seconds between hits (Contact), aura ticks or shots.")]
  public float attackCooldown = 1f;
  public EnemyProjectile projectile;
  [Tooltip("Projectile speed, pixels per second.")]
  public float projectileSpeedPx = 160f;

  [Header("Secondary shot")]
  [Tooltip("Fired on its own cooldown on top of the main attack, e.g. the spider web (GDD §3.7). Empty = none.")]
  public EnemyProjectile secondaryShot;
  [Tooltip("Per hit; 0 for a shot that only applies its effect.")]
  public float secondaryDamage;
  [Tooltip("Fires while the player is within this distance, units.")]
  public float secondaryRange = 5f;
  public float secondaryCooldown = 3.5f;
  [Tooltip("Pixels per second.")]
  public float secondarySpeedPx = 150f;

  public float SpeedUnits => speedPx / PixelsPerUnit;
  public float ProjectileSpeedUnits => projectileSpeedPx / PixelsPerUnit;
  public float SecondarySpeedUnits => secondarySpeedPx / PixelsPerUnit;

  protected virtual void OnValidate()
  {
    hp = Mathf.Max(1f, hp);
    damage = Mathf.Max(0f, damage);
    speedPx = Mathf.Max(0f, speedPx);
    xp = Mathf.Max(0f, xp);
    firstWave = Mathf.Max(1, firstWave);
    zigZagAmplitudePx = Mathf.Max(0f, zigZagAmplitudePx);
    zigZagPeriod = Mathf.Max(0.1f, zigZagPeriod);
    orbitRadius = Mathf.Max(0.5f, orbitRadius);
    swoopEllipseRatio = Mathf.Clamp(swoopEllipseRatio, 0.2f, 1f);
    swoopCircleTime = Mathf.Max(0.1f, swoopCircleTime);
    swoopDiveSpeedMultiplier = Mathf.Max(1f, swoopDiveSpeedMultiplier);
    swoopDiveOvershoot = Mathf.Max(0f, swoopDiveOvershoot);
    flockRadius = Mathf.Clamp(flockRadius, 0.5f, 4f);
    flockSpacing = Mathf.Clamp(flockSpacing, 0f, flockRadius);
    cohesionWeight = Mathf.Max(0f, cohesionWeight);
    alignmentWeight = Mathf.Max(0f, alignmentWeight);
    spacingWeight = Mathf.Max(0f, spacingWeight);
    staggerAngle = Mathf.Clamp(staggerAngle, 0f, 80f);
    staggerFrequency = Mathf.Max(0f, staggerFrequency);
    attackCooldown = Mathf.Max(0.05f, attackCooldown);
    attackRange = Mathf.Max(0f, attackRange);
    secondaryDamage = Mathf.Max(0f, secondaryDamage);
    secondaryRange = Mathf.Max(0f, secondaryRange);
    secondaryCooldown = Mathf.Max(0.05f, secondaryCooldown);
    secondarySpeedPx = Mathf.Max(1f, secondarySpeedPx);
    if (attack == EnemyAttack.Ranged && projectile == null)
      Debug.LogWarning($"Enemy '{id}' attacks at range but has no projectile prefab.", this);
  }
}
