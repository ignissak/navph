using UnityEngine;

// Authoring asset for a boss: the enemy stats plus its telegraphed special attack (GDD §3.5, §4.1).
// Spawned by the wave system like any boss; the prefab needs a Boss component.
[CreateAssetMenu(fileName = "Boss", menuName = "Vampire Disco/Boss")]
public class BossSO : EnemySO
{
  [Header("Special attack")]
  [Tooltip("Shot fired along the held aim, e.g. the DJ's beat. Empty = none.")]
  public EnemyProjectile special;
  [Tooltip("Per hit.")]
  public float specialDamage = 12f;
  [Tooltip("Starts while the player is within this distance, units.")]
  public float specialRange = 7f;
  [Tooltip("Seconds from the end of one special attack to the start of the next.")]
  public float specialCooldown = 5f;
  [Tooltip("Seconds the aim follows the player.")]
  public float specialAimTime = 0.8f;
  [Tooltip("Seconds the aim holds still before the shot, so the player can step out of the line.")]
  public float specialLockTime = 0.4f;
  [Tooltip("Seconds the boss stays in place after the shot.")]
  public float specialRecovery = 0.5f;
  [Tooltip("Pixels per second.")]
  public float specialSpeedPx = 192f;
  [Tooltip("Shots per special. The first aims at the player, the others land to either side of it.")]
  public int specialShots = 1;
  [Tooltip("Gap between neighbouring shots across the aim, pixels.")]
  public float specialSpreadPx = 48f;

  public float SpecialSpeedUnits => specialSpeedPx / PixelsPerUnit;
  public float SpecialSpreadUnits => specialSpreadPx / PixelsPerUnit;

  protected override void OnValidate()
  {
    base.OnValidate();
    isBoss = true;
    specialDamage = Mathf.Max(0f, specialDamage);
    specialRange = Mathf.Max(0f, specialRange);
    specialCooldown = Mathf.Max(0.05f, specialCooldown);
    specialAimTime = Mathf.Max(0f, specialAimTime);
    specialLockTime = Mathf.Max(0f, specialLockTime);
    specialRecovery = Mathf.Max(0f, specialRecovery);
    specialSpeedPx = Mathf.Max(1f, specialSpeedPx);
    specialShots = Mathf.Max(1, specialShots);
    specialSpreadPx = Mathf.Max(0f, specialSpreadPx);
  }
}
