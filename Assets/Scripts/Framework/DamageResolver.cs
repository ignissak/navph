using UnityEngine;

// The one place a hit becomes damage and knockback. Effects keep their own
// hit-once bookkeeping; that is per-effect state, not shared policy.
public static class DamageResolver
{
  public static bool Apply(Collider2D target, float damage, Vector2 from, float knockback)
  {
    if (target == null) return false;

    IDamageable damageable = target.GetComponent<IDamageable>();
    if (damageable == null) return false;
    damageable.TakeDamage(new DamageInfo(damage));

    if (knockback != 0f && target.TryGetComponent(out IKnockbackable knockbackable))
    {
      Vector2 offset = (Vector2)target.transform.position - from;
      // A target exactly on the origin would get a zero direction and no push.
      Vector2 direction = offset.sqrMagnitude > 0f ? offset.normalized : Vector2.right;
      knockbackable.ApplyKnockback(direction, knockback);
    }
    return true;
  }
}
