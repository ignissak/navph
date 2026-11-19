using System.Collections.Generic;
using UnityEngine;

// Disco Ball: every `interval` the player lights up for `duration` seconds, casting light
// beams that are evenly spaced and rotate around them. While lit, every `tickInterval`
// each enemy a beam touched since the last tick takes `damage` once, however many beams
// crossed it. Level fields: `area` = beam length (units), `count` = beams, `speed` =
// rotation (degrees/s). `knockback` is unused. No random crits: a combo lights the beams
// at once and every tick of that activation crits with the combo multiplier.
public class DiscoBallWeapon : Weapon
{
    [Tooltip("Beam origin and visuals. Hits are measured from its position.")]
    [SerializeField] DiscoBallBeams beams;
    [SerializeField] LayerMask enemyMask;
    [Tooltip("Angular width of one beam, degrees.")]
    [SerializeField] float beamSpread = 10f;
    [Tooltip("Seconds between damage ticks while the beams are lit. Interval passives (Energy drink) shorten it.")]
    [SerializeField] float tickInterval = 0.25f;

    readonly List<Target> overlaps = new List<Target>();

    // Direction of the first beam, degrees counter-clockwise from +x.
    float angle;
    // Degrees the beams turned since the last tick.
    float sweptSinceTick;
    float activeLeft;
    float tickLeft;
    float activeMultiplier = 1f;
    bool activeCombo;

    public bool IsActive => activeLeft > 0f;

    // Floored, never 0: an unauthored 0 would tick every single frame.
    // Energy drink shortens the ticks too (GDD §8, Energy drink).
    float TickInterval => Mathf.Max(tickInterval * Modifiers.intervalMult, 0.01f);

    Vector2 Center
    {
        get
        {
            if (beams != null) return beams.transform.position;
            return Owner != null ? Owner.position : transform.position;
        }
    }

    // A combo tick is a crit for every enemy it hits.
    public static DamageInfo ResolveHit(float damage, float damageMultiplier, bool isCombo,
        float knockback, GameObject source)
    {
        return new DamageInfo(damage * damageMultiplier, isCombo ? DamageKind.Crit : DamageKind.Normal,
            isCombo, knockback, source);
    }

    // True when a circle of `radius` at `offset` from the centre touched a beam that now points
    // at `beamAngle` and turned counter-clockwise through `sweptBack` degrees to get there.
    public static bool InBeam(Vector2 offset, float radius, float length, float beamAngle,
        float sweptBack, float halfSpread)
    {
        float dist = offset.magnitude;
        if (dist > length + radius) return false;
        if (dist <= radius) return true;

        // The target's half-width seen from the centre, so its edge counts, not just its middle.
        float pad = halfSpread + Mathf.Asin(Mathf.Clamp01(radius / dist)) * Mathf.Rad2Deg;
        float targetAngle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
        // How far the target lies behind the beam, along the rotation: 0-360.
        float behind = Mathf.Repeat(beamAngle - targetAngle, 360f);
        return behind <= sweptBack + pad || behind >= 360f - pad;
    }

    // Lights the beams for `duration` and deals the first tick right away.
    protected override void Fire(in WeaponStats stats, float damageMultiplier)
    {
        activeLeft = Mathf.Max(stats.duration, 0f);
        activeMultiplier = damageMultiplier;
        activeCombo = IsComboShot;
        if (activeCombo && beams != null) beams.Flash();

        sweptSinceTick = 0f;
        tickLeft = TickInterval;
        DamageTick(stats);
    }

    protected override void OnTick(float dt)
    {
        WeaponStats stats = CurrentStats;
        if (IsActive)
        {
            float step = Mathf.Max(stats.speed, 0f) * dt;
            angle = Mathf.Repeat(angle + step, 360f);
            sweptSinceTick += step;

            tickLeft -= dt;
            if (tickLeft <= 0f)
            {
                // Floored at 0 so a lag spike yields one tick, never a burst.
                tickLeft = Mathf.Max(tickLeft + TickInterval, 0f);
                DamageTick(stats);
            }
            activeLeft -= dt;
        }
        if (beams != null) beams.Draw(angle, stats.count, stats.area, beamSpread, IsActive, dt);
    }

    void DamageTick(in WeaponStats stats)
    {
        // Everything a beam crossed since the last tick, so a long frame skips no one.
        float swept = Mathf.Min(sweptSinceTick, 360f);
        sweptSinceTick = 0f;

        int count = stats.count;
        float length = stats.area;
        if (count <= 0 || length <= 0f) return;

        Vector2 center = Center;
        GameObject source = Owner != null ? Owner.gameObject : gameObject;
        DamageInfo hit = ResolveHit(stats.damage, activeMultiplier, activeCombo, stats.knockback, source);
        float halfSpread = beamSpread * 0.5f;
        float gap = 360f / count;

        // Not limited to the screen: the beams hit whatever they reach.
        TargetingService.Query(center, length, enemyMask, overlaps, onScreenOnly: false);
        for (int i = 0; i < overlaps.Count; i++)
        {
            Collider2D target = overlaps[i].collider;
            Vector2 offset = (Vector2)target.transform.position - center;
            float radius = target.bounds.extents.x;
            for (int b = 0; b < count; b++)
            {
                if (!InBeam(offset, radius, length, angle + b * gap, swept, halfSpread)) continue;
                DamageResolver.Apply(target, hit, center);
                break;
            }
        }
    }
}
