using UnityEngine;

// TODO(damage issue): minimal placeholders until the shared damage pipeline lands.
// Replace with the real IDamageable/DamageInfo from that issue (crit flag, knockback,
// damage type...) and keep PlayerStats implementing IDamageable. PlayerStats only needs Amount.
public interface IDamageable
{
    void TakeDamage(DamageInfo info);
}

public readonly struct DamageInfo
{
    public readonly float Amount;
    public readonly GameObject Source;

    public DamageInfo(float amount, GameObject source = null)
    {
        Amount = amount;
        Source = source;
    }

    public DamageInfo WithAmount(float amount) => new DamageInfo(amount, Source);
}
