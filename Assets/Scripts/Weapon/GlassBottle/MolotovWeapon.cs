using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Molotov (Glass Bottle + Mocktail, GDD §6, §8): throws bottles like Glass Bottle, but a bottle that
// hits sets the floor on fire instead of leaving glass. `spreadDelay` seconds after a fire catches, it
// spreads like fire to neighbouring spots: one step towards each of up to `spreadCount` of the nearest
// enemies within reach that are not burning yet. Fire needs fuel, so with no enemy near it does not
// spread. A new fire spreads on in turn, `bounces` times in all, and never onto a spot already burning.
// Level fields as Glass Bottle, plus `radius` = fire radius (units, not scaled by the range passive),
// `duration` = fire lifetime and `bounces` = times the fire spreads on. A fire tick deals
// `glassTickShare` of the bottle's damage; the fire of a combo shot crits on every tick.
public class MolotovWeapon : GlassBottleWeapon
{
    [SerializeField] FireZone firePrefab;
    [Tooltip("Seconds after a fire catches before it spreads.")]
    [Min(0f)] [SerializeField] float spreadDelay = 0.6f;
    [Tooltip("New fires one fire spreads to at most.")]
    [Min(0)] [SerializeField] int spreadCount = 2;
    [Tooltip("How far a fire looks for enemies to spread towards, in fire diameters.")]
    [Min(0f)] [SerializeField] float spreadReach = 2.5f;
    [Tooltip("Distance of a new fire from the one it spread from, in fire diameters.")]
    [Min(0.1f)] [SerializeField] float spreadStep = 0.9f;
    [Tooltip("Fires burning at once at most, so a big crowd cannot flood the screen.")]
    [Min(1)] [SerializeField] int maxFires = 40;
    [Tooltip("Fires created up front: 3 bottles, each spreading twice.")]
    [SerializeField] int firePrewarm = 12;

    static readonly Func<Target, float> NearestFirst = t => -t.sqrDistance;

    readonly List<FireZone> burning = new List<FireZone>();
    readonly List<Target> candidates = new List<Target>();
    readonly List<Target> fuel = new List<Target>();
    readonly List<Target> picked = new List<Target>();
    ObjectPool<FireZone> firePool;
    Action<Vector2, GlassDrop> landed;
    Action<FireZone> spread;
    bool loggedMissingFire;

    ObjectPool<FireZone> FirePool => firePool ??= new ObjectPool<FireZone>(
        CreateFire,
        fire =>
        {
            fire.gameObject.SetActive(true);
            burning.Add(fire);
        },
        fire =>
        {
            burning.Remove(fire);
            fire.gameObject.SetActive(false);
        },
        fire => { if (fire != null) Destroy(fire.gameObject); },
        collectionCheck: false,
        defaultCapacity: 12);

    protected override Action<Vector2, GlassDrop> GlassLanded => landed ??= Landed;

    protected override void Awake()
    {
        base.Awake();
        spread = Spread;
        if (firePrefab != null) Prewarm(FirePool, firePrewarm);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        firePool?.Clear();
    }

    FireZone CreateFire()
    {
        // Not parented to the player: the fire stays where it caught.
        FireZone fire = Instantiate(firePrefab);
        fire.gameObject.SetActive(false);
        return fire;
    }

    void Landed(Vector2 at, GlassDrop drop)
    {
        // A bottle can break after its weapon is gone (end of run, scene change).
        if (this == null) return;
        WeaponStats stats = CurrentStats;
        Ignite(at, drop.Tick, stats.radius, drop.Duration, stats.bounces);
    }

    void Ignite(Vector2 at, in DamageInfo tick, float radius, float duration, int spreadsLeft)
    {
        if (radius <= 0f || duration <= 0f || burning.Count >= maxFires) return;
        if (firePrefab == null)
        {
            if (!loggedMissingFire)
            {
                loggedMissingFire = true;
                Debug.LogError($"MolotovWeapon '{name}' has no fire prefab.", this);
            }
            return;
        }
        FirePool.Get().Play(FirePool, at, tick, radius, duration, spreadsLeft, spreadDelay, spread, enemyMask);
    }

    void Spread(FireZone from)
    {
        if (this == null) return;

        Vector2 at = from.Position;
        float diameter = from.Radius * 2f;
        TargetingService.Query(at, diameter * spreadReach, enemyMask, candidates, onScreenOnly: false);
        fuel.Clear();
        for (int i = 0; i < candidates.Count; i++)
            if (!IsBurning(candidates[i].collider.bounds.center)) fuel.Add(candidates[i]);
        TargetingService.TopN(fuel, spreadCount, NearestFirst, picked);

        for (int i = 0; i < picked.Count; i++)
        {
            Vector2 toward = (Vector2)picked[i].collider.bounds.center - at;
            if (toward.sqrMagnitude < 0.0001f) continue;
            Vector2 spot = at + toward.normalized * (diameter * spreadStep);
            // Two enemies the same way would light the same spot twice.
            if (IsBurning(spot)) continue;
            Ignite(spot, from.Tick, from.Radius, from.Duration, from.SpreadsLeft - 1);
        }
    }

    bool IsBurning(Vector2 point)
    {
        for (int i = 0; i < burning.Count; i++)
        {
            FireZone fire = burning[i];
            if ((point - fire.Position).sqrMagnitude < fire.Radius * fire.Radius) return true;
        }
        return false;
    }
}
