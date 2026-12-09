using System;
using UnityEngine;

// One level's stat block for a weapon. Deliberately generic: `area` and `count`
// mean different things per weapon (radius vs sweep width; targets vs projectiles),
// and each Weapon subclass documents its reading.
[Serializable]
public struct WeaponLevel
{
    public float damage;
    [Tooltip("Seconds between shots.")]
    public float interval;
    [Tooltip("Range / radius / width in px.")]
    public float area;
    [Tooltip("Size of what a shot leaves behind (cloud, zone), units. Not scaled by the range passive.")]
    public float radius;
    public int count;
    [Tooltip("Times a shot bounces on (Ricochet CD: enemy to enemy, Mirror Ball: off the screen edges). 0 for weapons that do not bounce.")]
    public int bounces;
    public float duration;
    [Tooltip("Seconds before a shot's delayed effect goes off (Stake Bomb: the stuck stake explodes). 0 for weapons without one.")]
    public float delay;
    [Tooltip("Seconds what a shot leaves behind stays (Sound System: speaker). 0 for weapons that leave nothing lasting.")]
    public float lifetime;
    [Tooltip("Seconds between ticks of what a shot leaves behind (Sound System: speaker pulses). 0 for weapons without such ticks.")]
    public float tickInterval;
    public float speed;
    public float knockback;
    [Tooltip("Added to WeaponDataSO.critChance at this level (0.05 = +5 %). 0 for weapons without a crit upgrade.")]
    [Range(0f, 1f)] public float critBonus;

    [TextArea] public string upgradeText; // copy for the level-up card UI
}
