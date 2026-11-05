using UnityEngine;

// TODO(damage issue #5): minimal subset of the shared damage pipeline -- kind, combo flag
// and knockback, enough for crits (glass bottle, #16). Still missing from #5: boss combo
// x3, the DamageDealt event and the IDamageable `in` signature.
public interface IDamageable
{
    void TakeDamage(DamageInfo info);
}

public enum DamageKind
{
    Normal,
    Crit,
    PlayerHit,
    Heal
}

public readonly struct DamageInfo
{
    public readonly float Amount;
    public readonly GameObject Source;
    public readonly DamageKind Kind;
    public readonly bool IsCombo;
    public readonly float Knockback;

    // Derived, not stored, so a "crit" with the wrong Kind cannot exist.
    public bool IsCrit => Kind == DamageKind.Crit;

    public DamageInfo(float amount, GameObject source = null)
        : this(amount, DamageKind.Normal, false, 0f, source) { }

    public DamageInfo(float amount, DamageKind kind, bool isCombo, float knockback, GameObject source = null)
    {
        Amount = amount;
        Kind = kind;
        IsCombo = isCombo;
        Knockback = knockback;
        Source = source;
    }

    // Keeps every other field: PlayerStats re-reports the hit after armor with it.
    public DamageInfo WithAmount(float amount) => new DamageInfo(amount, Kind, IsCombo, Knockback, Source);
}
