using System.Collections.Generic;
using UnityEngine;

// Disco Ball: hovers over the player and casts light beams, evenly spaced and always
// rotating. Always on: `interval` is the damage tick, not a cooldown. Every tick, each
// enemy a beam touched since the last tick takes `damage` once, however many beams
// crossed it. Level fields: `area` = beam length (units), `count` = beams, `speed` =
// rotation (degrees/s). `duration` and `knockback` are unused. No random crits: only
// combo ticks crit, with the combo multiplier.
public class DiscoBallWeapon : Weapon
{
    [Tooltip("Beam origin and visuals. Hits are measured from its position.")]
    [SerializeField] DiscoBallBeams beams;
    [SerializeField] LayerMask enemyMask;
    [Tooltip("Angular width of one beam, degrees.")]
    [SerializeField] float beamSpread = 10f;

    readonly List<Target> overlaps = new List<Target>();

    // Direction of the first beam, degrees counter-clockwise from +x.
    float angle;
    // Degrees the beams turned since the last tick.
    float sweptSinceTick;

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

    // True when a circle of `radius` at `offset` from the ball touched a beam that now points
    // at `beamAngle` and turned counter-clockwise through `sweptBack` degrees to get there.
    public static bool InBeam(Vector2 offset, float radius, float length, float beamAngle,
        float sweptBack, float halfSpread)
    {
        float dist = offset.magnitude;
        if (dist > length + radius) return false;
        if (dist <= radius) return true;

        // The target's half-width seen from the ball, so its edge counts, not just its middle.
        float pad = halfSpread + Mathf.Asin(Mathf.Clamp01(radius / dist)) * Mathf.Rad2Deg;
        float targetAngle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
        // How far the target lies behind the beam, along the rotation: 0-360.
        float behind = Mathf.Repeat(beamAngle - targetAngle, 360f);
        return behind <= sweptBack + pad || behind >= 360f - pad;
    }

    protected override void OnTick(float dt)
    {
        WeaponStats stats = CurrentStats;
        float step = Mathf.Max(stats.speed, 0f) * dt;
        angle = Mathf.Repeat(angle + step, 360f);
        sweptSinceTick += step;
        if (beams != null) beams.Draw(angle, stats.count, stats.area, beamSpread, dt);
    }

    protected override void Fire(in WeaponStats stats, float damageMultiplier)
    {
        // Everything a beam crossed since the last tick, so a long frame skips no one.
        float swept = Mathf.Min(sweptSinceTick, 360f);
        sweptSinceTick = 0f;
        if (IsComboShot && beams != null) beams.Flash();

        int count = stats.count;
        float length = stats.area;
        if (count <= 0 || length <= 0f) return;

        Vector2 center = Center;
        GameObject source = Owner != null ? Owner.gameObject : gameObject;
        DamageInfo hit = ResolveHit(stats.damage, damageMultiplier, IsComboShot, stats.knockback, source);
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
