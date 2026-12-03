using System.Collections.Generic;
using UnityEngine;

// Mirror Ball (Zrkadlová guľa), the Disco Ball's evolution with Dance Shoes (GDD §6). Like the
// Disco Ball it lights up for `duration` every `interval` and turns its beams around the player,
// but each beam is a long ray that reflects off the screen edges `bounces` times. While lit, every
// `tickInterval` each enemy a beam crossed since the last tick takes `damage` once.
// Level fields: `area` = beam length along its path (units), `count` = beams, `speed` = rotation
// (degrees/s), `bounces` = reflections per beam. A combo lights it at once and every tick crits.
public class MirrorBallWeapon : Weapon
{
    [Tooltip("Beam origin and visuals. Hits are measured from its position.")]
    [SerializeField] MirrorBallBeams beams;
    [SerializeField] LayerMask enemyMask;
    [Tooltip("Width of one beam, units.")]
    [SerializeField] float beamWidth = 0.5f;
    [Tooltip("Seconds between damage ticks while the beams are lit.")]
    [SerializeField] float tickInterval = 0.25f;
    [Tooltip("Degrees between the beam positions checked for one tick, so a turning beam skips no one.")]
    [SerializeField] float sweepStep = 3f;

    const int MaxSweepSamples = 30;

    readonly List<Target> overlaps = new List<Target>();
    readonly List<Vector2> path = new List<Vector2>();
    readonly HashSet<Collider2D> hitThisTick = new HashSet<Collider2D>();

    float angle;
    float sweptSinceTick;
    float activeLeft;
    float tickLeft;
    float activeMultiplier = 1f;
    bool activeCombo;

    public bool IsActive => activeLeft > 0f;
    public float BeamWidth => beamWidth;
    float TickInterval => Mathf.Max(tickInterval, 0.01f);

    Vector2 Center
    {
        get
        {
            if (beams != null) return beams.transform.position;
            return Owner != null ? Owner.position : transform.position;
        }
    }

    // Follows one beam from `origin` at `degrees` for `length` units, reflecting off the edges of
    // `bounds` at most `bounces` times. `points` gets the corners: origin, each reflection, the tip.
    public static void TracePath(Vector2 origin, float degrees, float length, int bounces, Rect bounds, List<Vector2> points)
    {
        points.Clear();
        points.Add(origin);
        float rad = degrees * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        Vector2 p = origin;
        float left = length;

        for (int bounce = 0; left > 0f; bounce++)
        {
            float tx = dir.x > 0f ? (bounds.xMax - p.x) / dir.x : dir.x < 0f ? (bounds.xMin - p.x) / dir.x : float.PositiveInfinity;
            float ty = dir.y > 0f ? (bounds.yMax - p.y) / dir.y : dir.y < 0f ? (bounds.yMin - p.y) / dir.y : float.PositiveInfinity;
            // Outside the bounds (no camera yet, or the player left the view): no wall to reflect off.
            if (tx < 0f || ty < 0f) { tx = float.PositiveInfinity; ty = float.PositiveInfinity; }
            float t = Mathf.Min(tx, ty);

            if (t >= left || bounce >= bounces)
            {
                p += dir * Mathf.Min(left, t);
                points.Add(p);
                return;
            }

            p += dir * t;
            points.Add(p);
            left -= t;
            // A corner flips both.
            if (tx <= ty) dir.x = -dir.x;
            if (ty <= tx) dir.y = -dir.y;
        }
    }

    public static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSqr = ab.sqrMagnitude;
        float t = lengthSqr > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / lengthSqr) : 0f;
        return Vector2.Distance(point, a + ab * t);
    }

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
                tickLeft = Mathf.Max(tickLeft + TickInterval, 0f);
                DamageTick(stats);
            }
            activeLeft -= dt;
        }
        if (beams != null)
            beams.Draw(angle, stats.count, stats.area, stats.bounces, ScreenBounds.World, beamWidth, IsActive, dt);
    }

    void DamageTick(in WeaponStats stats)
    {
        float swept = Mathf.Min(sweptSinceTick, 360f);
        sweptSinceTick = 0f;

        int count = stats.count;
        float length = stats.area;
        if (count <= 0 || length <= 0f) return;

        Vector2 center = Center;
        Rect bounds = ScreenBounds.World;
        GameObject source = Owner != null ? Owner.gameObject : gameObject;
        DamageInfo hit = DiscoBallWeapon.ResolveHit(stats.damage, activeMultiplier, activeCombo, stats.knockback, source);

        // Everything on screen; without a camera, everything the straight beams can reach.
        bool hasView = bounds.width < 1e8f;
        Vector2 queryCenter = hasView ? bounds.center : center;
        float queryRadius = hasView ? bounds.size.magnitude * 0.5f : length;
        TargetingService.Query(queryCenter, queryRadius, enemyMask, overlaps, onScreenOnly: hasView);
        if (overlaps.Count == 0) return;

        hitThisTick.Clear();
        float halfWidth = beamWidth * 0.5f;
        float gap = 360f / count;
        // The beam positions since the last tick, newest last: a fast turn checks several.
        int samples = Mathf.Clamp(Mathf.CeilToInt(swept / Mathf.Max(sweepStep, 0.1f)), 1, MaxSweepSamples);

        for (int s = 0; s < samples; s++)
        {
            float sampleAngle = angle - swept * (samples - 1 - s) / samples;
            for (int b = 0; b < count; b++)
            {
                TracePath(center, sampleAngle + b * gap, length, stats.bounces, bounds, path);
                for (int i = 0; i < overlaps.Count; i++)
                {
                    Collider2D target = overlaps[i].collider;
                    if (hitThisTick.Contains(target)) continue;
                    Vector2 position = target.transform.position;
                    float reach = halfWidth + target.bounds.extents.x;
                    for (int k = 1; k < path.Count; k++)
                    {
                        if (DistanceToSegment(position, path[k - 1], path[k]) > reach) continue;
                        hitThisTick.Add(target);
                        DamageResolver.Apply(target, hit, path[k - 1]);
                        break;
                    }
                }
            }
        }
    }
}
