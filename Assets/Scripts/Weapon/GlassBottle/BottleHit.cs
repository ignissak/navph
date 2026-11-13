using UnityEngine;

// Turns one glass bottle hit, or one tick of its glass, into a DamageInfo.
public static class BottleHit
{
    // `damageMultiplier` is the one Fire() received: 1 for auto-fire, the combo
    // multiplier for TryFireCombo. `roll01` is a uniform roll in [0, 1).
    //  - combo:  always a crit, amount = damage x damageMultiplier (no extra crit x2 on top)
    //  - else:   crit when roll01 < critChance, amount x critMultiplier
    public static DamageInfo Resolve(float baseDamage, float damageMultiplier, bool isCombo,
        float critChance, float critMultiplier, float roll01, float knockback, GameObject source)
    {
        float damage = baseDamage * damageMultiplier;
        if (isCombo)
            return new DamageInfo(damage, DamageKind.Crit, true, knockback, source);
        if (roll01 < critChance)
            return new DamageInfo(damage * critMultiplier, DamageKind.Crit, false, knockback, source);
        return new DamageInfo(damage, DamageKind.Normal, false, knockback, source);
    }

    // One tick of the glass a bottle leaves on the floor: `tickShare` of the shot's damage,
    // no knockback (it would push enemies out of the glass). No random crits; the glass of
    // a combo shot crits on every tick with the combo multiplier.
    public static DamageInfo ResolveGlassTick(float baseDamage, float damageMultiplier, bool isCombo,
        float tickShare, GameObject source)
    {
        float damage = baseDamage * damageMultiplier * tickShare;
        return new DamageInfo(damage, isCombo ? DamageKind.Crit : DamageKind.Normal, isCombo, 0f, source);
    }
}
