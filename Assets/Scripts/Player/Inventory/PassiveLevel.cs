using System;
using UnityEngine;

// What a passive gives at one level. Values are totals at that level, not deltas
// over the previous one: Armor level 3 authors armor = 3, not 1.
// Bonuses stack additively across items: two +10 % range items give +20 %.
[Serializable]
public struct PassiveLevel
{
    [Header("Weapon modifiers")]
    [Tooltip("+0.02 = +2 % damage.")]
    public float damageBonus;
    [Tooltip("-0.05 = 5 % shorter interval.")]
    public float intervalBonus;
    [Tooltip("+0.1 = +10 % range / area.")]
    public float areaBonus;
    public int countBonus;

    [Header("Player stats")]
    [Tooltip("+0.05 = +5 % XP.")]
    public float xpGainBonus;
    [Tooltip("Flat damage reduction per hit.")]
    public float armor;
    public float moveSpeedBonus;
    public float magnetBonus;

    [TextArea] public string upgradeText; // card copy when this level is offered

    public void AddTo(ref WeaponModifiers weapon, ref PlayerModifiers player)
    {
        weapon.damageMult += damageBonus;
        weapon.intervalMult += intervalBonus;
        weapon.areaMult += areaBonus;
        weapon.countBonus += countBonus;

        player.xpGainMult += xpGainBonus;
        player.armor += armor;
        player.moveSpeedMult += moveSpeedBonus;
        player.magnetMult += magnetBonus;
    }
}
