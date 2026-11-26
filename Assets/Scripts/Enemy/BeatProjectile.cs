using UnityEngine;
using UnityEngine.Pool;

// The DJ's beat (GDD §3.5): a straight shot that faces where it flies and pulses to the music.
// Only the look pulses; the hit radius stays fixed, so the aim line shows the real danger zone.
public class BeatProjectile : EnemyProjectile
{
  [Tooltip("Pulses per second.")]
  [SerializeField] float pulseRate = 4f;
  [Tooltip("Scale swing of a pulse; 0.2 = 20 % bigger and smaller.")]
  [SerializeField, Range(0f, 0.5f)] float pulseAmount = 0.2f;

  void OnValidate() => pulseRate = Mathf.Max(0f, pulseRate);

  public override void Launch(IObjectPool<EnemyProjectile> pool, Vector2 origin, Vector2 direction, float speed,
    float damage, PlayerStats target, Transform targetTransform, PlayerMovement targetMovement)
  {
    base.Launch(pool, origin, direction, speed, damage, target, targetTransform, targetMovement);
    Face(direction);
    transform.localScale = Vector3.one;
  }

  public override void Reflect(Vector2 direction, in DamageInfo hit, LayerMask enemyMask)
  {
    base.Reflect(direction, hit, enemyMask);
    Face(direction);
  }

  protected override void UpdateFlight(float dt)
  {
    float scale = 1f + pulseAmount * Mathf.Sin(Age * pulseRate * 2f * Mathf.PI);
    transform.localScale = new Vector3(scale, scale, 1f);
    base.UpdateFlight(dt);
  }

  void Face(Vector2 direction) =>
    transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
}
