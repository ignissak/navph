using UnityEngine;

// A weapon's final numbers for one activation: level block x player modifiers.
// The single place modifiers are applied.
public struct WeaponStats
{
    public float damage;
    public float interval;
    public float area;
    public float radius;
    public int count;
    public int bounces;
    public float duration;
    public float delay;
    public float lifetime;
    public float tickInterval;
    public float speed;
    public float knockback;

    public static WeaponStats Resolve(in WeaponLevel level, in WeaponModifiers mods)
    {
        return new WeaponStats
        {
            damage = level.damage * mods.damageMult,
            // Floored, never 0: an all-zero WeaponLevel (author forgot the interval) or
            // a runaway interval passive would otherwise fire every single frame.
            interval = Mathf.Max(0.01f, level.interval * mods.intervalMult),
            area = level.area * mods.areaMult,
            // The range passive scales reach (`area`), not the size of a cloud or zone (GDD §7.2).
            radius = level.radius,
            duration = level.duration,
            delay = Mathf.Max(0f, level.delay),
            lifetime = level.lifetime,
            tickInterval = level.tickInterval,
            speed = level.speed,
            // Knockback is a feel constant, not a power stat.
            knockback = level.knockback,
            // Clamped at 0, not 1: weapons that ignore `count` author it as 0.
            count = Mathf.Max(0, level.count + mods.countBonus),
            bounces = Mathf.Max(0, level.bounces)
        };
    }
}
