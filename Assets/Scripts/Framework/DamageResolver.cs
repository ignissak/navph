using UnityEngine;

// The one place a hit becomes damage and knockback. Effects keep their own
// hit-once bookkeeping; that is per-effect state, not shared policy.
public static class DamageResolver
{
  // Combo multipliers (GDD §3.3). Weapons apply the normal one themselves (the combo system
  // passes ComboMultiplier to Weapon.TryFireCombo); a boss gets the rest here.
  public const float ComboMultiplier = 2f;
  public const float BossComboMultiplier = 3f;

  // GDD Q3 is decided: bosses also take plain hits, so this stays off.
  // On, a boss only takes combo hits.
  public static bool BossesNeedCombo;

  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics() => BossesNeedCombo = false;

  // Plain hit: Kind = Normal, no combo.
  public static bool Apply(Collider2D target, float damage, Vector2 from, float knockback)
  {
    return Apply(target, new DamageInfo(damage, DamageKind.Normal, false, knockback), from);
  }

  // Crit and combo multipliers are already in info.Amount (the weapon applies them);
  // only the boss combo bonus is added here. Returns false when nothing was hit.
  public static bool Apply(Collider2D target, in DamageInfo info, Vector2 from)
  {
    if (target == null) return false;

    IDamageable damageable = target.GetComponent<IDamageable>();
    if (damageable == null) return false;

    DamageInfo hit = info;
    if (damageable is IBossTarget boss && boss.IsBoss)
    {
      if (BossesNeedCombo && !info.IsCombo) return false;
      if (info.IsCombo) hit = info.WithAmount(info.Amount * (BossComboMultiplier / ComboMultiplier));
    }
    damageable.TakeDamage(hit);

    // The player reports its own number after armor.
    if (!(damageable is PlayerStats))
      DamageEvents.Raise(target.transform.position, hit.Amount, hit.IsCombo ? DamageKind.Crit : hit.Kind);

    if (hit.Knockback != 0f && target.TryGetComponent(out IKnockbackable knockbackable))
    {
      Vector2 offset = (Vector2)target.transform.position - from;
      // A target exactly on the origin would get a zero direction and no push.
      Vector2 direction = offset.sqrMagnitude > 0f ? offset.normalized : Vector2.right;
      knockbackable.ApplyKnockback(direction, hit.Knockback);
    }
    return true;
  }
}
