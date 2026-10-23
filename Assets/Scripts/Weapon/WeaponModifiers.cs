using System;

// Global player-side scaling applied on top of a weapon's level block.
// Every field is neutral by default, so this is a no-op until passive items exist.
[Serializable]
public struct WeaponModifiers
{
    public float damageMult;
    public float intervalMult;
    public float areaMult;
    public int countBonus;

    public static WeaponModifiers Default => new WeaponModifiers
    {
        damageMult = 1f,
        intervalMult = 1f,
        areaMult = 1f,
        countBonus = 0
    };
}
