using System;
using UnityEngine;

// What a hit carries through DamageResolver (#5): amount, kind, combo flag, knockback and source.
public interface IDamageable
{
    void TakeDamage(DamageInfo info);
}

// A damage target that dies once per life. Killed fires before its pool can reuse it, so effects that stay on it (Stake Bomb's stuck stake) can let go.
public interface IKillable
{
    bool IsDead { get; }
    event Action Killed;
}

public enum DamageKind
{
    Normal,
    Crit,
    Reduced,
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
    public bool IsReduced => Kind == DamageKind.Reduced;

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

    public DamageInfo WithKind(DamageKind kind) => new DamageInfo(Amount, kind, IsCombo, Knockback, Source);
}
