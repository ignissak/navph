using UnityEngine;

// The one place a hit becomes damage and knockback. Effects keep their own
// hit-once bookkeeping; that is per-effect state, not shared policy.
public static class DamageResolver
{
  // Plain hit: Kind = Normal, no combo.
  public static bool Apply(Collider2D target, float damage, Vector2 from, float knockback)
  {
    return Apply(target, new DamageInfo(damage, DamageKind.Normal, false, knockback), from);
  }

  // `info` is passed to the target unchanged: crit and combo multipliers are already
  // in info.Amount (the weapon applies them; TryFireCombo supplies the combo one).
  // TODO(#5): boss x3 combo and the DamageDealt event belong here.
  public static bool Apply(Collider2D target, in DamageInfo info, Vector2 from)
  {
    if (target == null) return false;

    IDamageable damageable = target.GetComponent<IDamageable>();
    if (damageable == null) return false;
    damageable.TakeDamage(info);

    if (info.Knockback != 0f && target.TryGetComponent(out IKnockbackable knockbackable))
    {
      Vector2 offset = (Vector2)target.transform.position - from;
      // A target exactly on the origin would get a zero direction and no push.
      Vector2 direction = offset.sqrMagnitude > 0f ? offset.normalized : Vector2.right;
      knockbackable.ApplyKnockback(direction, info.Knockback);
    }
    return true;
  }
}
