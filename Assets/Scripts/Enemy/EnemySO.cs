using UnityEngine;

public enum EnemyMovement { Chase, Orbit, Kite, ZigZag }
public enum EnemyAttack { Contact, Aura, Ranged }

// Authoring asset for one enemy type (GDD §3.5). New enemies are new assets, not new code.
[CreateAssetMenu(fileName = "Enemy", menuName = "Vampire Disco/Enemy")]
public class EnemySO : ScriptableObject
{
  public const float PixelsPerUnit = 32f;

  [Header("Identity")]
  public string id;
  public string displayName;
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
  [Tooltip("ZigZag: how far the path swings away from the straight line, degrees.")]
  public float zigZagAngle = 45f;
  [Tooltip("ZigZag: swings per second.")]
  public float zigZagFrequency = 0.8f;
  [Tooltip("Orbit: distance kept from the player, units.")]
  public float orbitRadius = 4f;
  [Tooltip("Kite: distance kept from the player, units.")]
  public float preferredRange = 6f;

  [Header("Attack")]
  public EnemyAttack attack = EnemyAttack.Contact;
  [Tooltip("Aura radius or ranged firing distance, units. Contact ignores it.")]
  public float attackRange = 1.5f;
  [Tooltip("Seconds between hits (Contact), aura ticks or shots.")]
  public float attackCooldown = 1f;
  public EnemyProjectile projectile;
  [Tooltip("Projectile speed, pixels per second.")]
  public float projectileSpeedPx = 160f;

  public float SpeedUnits => speedPx / PixelsPerUnit;
  public float ProjectileSpeedUnits => projectileSpeedPx / PixelsPerUnit;

  void OnValidate()
  {
    hp = Mathf.Max(1f, hp);
    damage = Mathf.Max(0f, damage);
    speedPx = Mathf.Max(0f, speedPx);
    xp = Mathf.Max(0f, xp);
    firstWave = Mathf.Max(1, firstWave);
    attackCooldown = Mathf.Max(0.05f, attackCooldown);
    attackRange = Mathf.Max(0f, attackRange);
    if (attack == EnemyAttack.Ranged && projectile == null)
      Debug.LogWarning($"Enemy '{id}' attacks at range but has no projectile prefab.", this);
  }
}
