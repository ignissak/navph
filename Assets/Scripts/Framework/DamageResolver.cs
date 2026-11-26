using UnityEngine;

// The one place a hit becomes damage and knockback. Effects keep their own
// hit-once bookkeeping; that is per-effect state, not shared policy.
public static class DamageResolver
{
  // GDD §3.1: a combo hit deals x2, or x3 to a boss. The combo system fires weapons with
  // ComboMultiplier; Apply adds the rest for a boss.
  public const float ComboMultiplier = 2f;
  public const float BossComboMultiplier = 3f;

  // Plain hit: Kind = Normal, no combo.
  public static bool Apply(Collider2D target, float damage, Vector2 from, float knockback)
  {
    return Apply(target, new DamageInfo(damage, DamageKind.Normal, false, knockback), from);
  }

  // Crit and combo multipliers are already in info.Amount (the weapon applies them;
  // TryFireCombo supplies the combo one). Only a combo hit on a boss is scaled up here.
  // TODO(#5): the DamageDealt event belongs here.
  public static bool Apply(Collider2D target, in DamageInfo info, Vector2 from)
  {
    if (target == null) return false;

    IDamageable damageable = target.GetComponent<IDamageable>();
    if (damageable == null) return false;
    bool bossCombo = info.IsCombo && damageable is IBossTarget boss && boss.IsBoss;
    damageable.TakeDamage(bossCombo ? info.WithAmount(info.Amount * (BossComboMultiplier / ComboMultiplier)) : info);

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
