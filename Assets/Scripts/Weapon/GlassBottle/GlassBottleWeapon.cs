using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Glass bottle: throws one homing bottle at each of the `count` nearest on-screen
// enemies within `area` (range, units). Fewer enemies than `count` means fewer
// bottles -- never two at the same enemy. Each bottle rolls its own crit. A bottle that
// hits leaves glass on the floor for `duration` seconds (GDD §6.3), see GlassZone.
public class GlassBottleWeapon : Weapon
{
    [SerializeField] GlassBottleProjectile projectilePrefab;
    [Tooltip("Glass left on the floor where a bottle hits an enemy.")]
    [SerializeField] GlassZone glassPrefab;
    [SerializeField] protected LayerMask enemyMask;
    [Tooltip("Units past the screen edge an enemy may be and still be picked.")]
    [SerializeField] float screenMargin = 0.5f;
    [Tooltip("Damage multiplier of a random crit. Combo shots use the combo multiplier instead.")]
    [SerializeField] float critMultiplier = 2f;
    [Tooltip("0 = different crit rolls every run. Any other value makes them repeatable.")]
    [SerializeField] int critSeed;
    [Tooltip("Share of the shot's damage that each glass tick deals (0.25 = 25 %).")]
    [SerializeField] float glassTickShare = 0.25f;
    [Tooltip("Bottles created up front so the first volleys do not instantiate.")]
    [SerializeField] int prewarmCount = 6;
    [Tooltip("Glass pieces created up front: 3 targets x 3 s of glass at the fastest interval.")]
    [SerializeField] int glassPrewarmCount = 12;

    static readonly Func<Target, float> NearestFirst = t => -t.sqrDistance;

    readonly List<Target> candidates = new List<Target>();
    readonly List<Target> picked = new List<Target>();
    ObjectPool<GlassBottleProjectile> pool;
    ObjectPool<GlassZone> glassPool;
    System.Random rng;
    bool loggedMissingPrefab;

    // Base chance from the asset plus this level's upgrade bonus.
    public float CritChance =>
        data != null ? Mathf.Clamp01(data.critChance + data.LevelAt(Level).critBonus) : 0f;

    ObjectPool<GlassBottleProjectile> Pool => pool ??= new ObjectPool<GlassBottleProjectile>(
        CreateProjectile,
        bottle => bottle.gameObject.SetActive(true),
        bottle => bottle.gameObject.SetActive(false),
        bottle => { if (bottle != null) Destroy(bottle.gameObject); },
        collectionCheck: false,
        defaultCapacity: 8);

    ObjectPool<GlassZone> GlassPool => glassPool ??= new ObjectPool<GlassZone>(
        CreateGlass,
        glass => glass.gameObject.SetActive(true),
        glass => glass.gameObject.SetActive(false),
        glass => { if (glass != null) Destroy(glass.gameObject); },
        collectionCheck: false,
        defaultCapacity: 12);

    System.Random Rng => rng ??= critSeed != 0 ? new System.Random(critSeed) : new System.Random();

    protected virtual void Awake()
    {
        if (projectilePrefab != null) Prewarm(Pool, prewarmCount);
        if (glassPrefab != null) Prewarm(GlassPool, glassPrewarmCount);
        else if (GlassLanded == null) Debug.LogWarning($"GlassBottleWeapon '{name}' has no glass prefab; bottles leave no glass.", this);
    }

    protected virtual void OnDestroy()
    {
        pool?.Clear();
        glassPool?.Clear();
    }

    protected static void Prewarm<T>(ObjectPool<T> pool, int count) where T : class
    {
        var warm = new T[Mathf.Max(0, count)];
        for (int i = 0; i < warm.Length; i++) warm[i] = pool.Get();
        for (int i = 0; i < warm.Length; i++) pool.Release(warm[i]);
    }

    GlassBottleProjectile CreateProjectile()
    {
        // Not parented to the player: a thrown bottle must not move with them.
        GlassBottleProjectile bottle = Instantiate(projectilePrefab);
        bottle.gameObject.SetActive(false);
        return bottle;
    }

    GlassZone CreateGlass()
    {
        // Not parented to the player either: the glass stays where the bottle broke.
        GlassZone glass = Instantiate(glassPrefab);
        glass.gameObject.SetActive(false);
        return glass;
    }

    // Called where a bottle broke, instead of dropping glass. Null = glass (Glass Bottle).
    protected virtual Action<Vector2, GlassDrop> GlassLanded => null;

    // One bottle per target: up to max(1, count) distinct candidates, nearest first.
    public static void SelectTargets(List<Target> candidates, int count, List<Target> results)
    {
        TargetingService.TopN(candidates, Mathf.Max(1, count), NearestFirst, results);
    }

    protected override void Fire(in WeaponStats stats, float damageMultiplier)
    {
        if (projectilePrefab == null)
        {
            // Once only: at one shot per 1.2 s a per-shot error would flood the console.
            if (!loggedMissingPrefab)
            {
                loggedMissingPrefab = true;
                Debug.LogError($"GlassBottleWeapon '{name}' has no projectile prefab.", this);
            }
            return;
        }

        Transform thrower = Owner != null ? Owner : transform;
        Vector2 origin = thrower.position;
        TargetingService.Query(origin, stats.area, enemyMask, candidates, true, screenMargin);
        SelectTargets(candidates, stats.count, picked);
        if (picked.Count == 0) return;

        float critChance = CritChance;
        bool combo = IsComboShot;
        // The same glass for the whole volley; it rolls no crits of its own.
        Action<Vector2, GlassDrop> landed = GlassLanded;
        GlassDrop glass = glassPrefab != null || landed != null
            ? new GlassDrop(glassPrefab != null ? GlassPool : null, BottleHit.ResolveGlassTick(stats.damage,
                damageMultiplier, combo, glassTickShare, thrower.gameObject), stats.duration, landed)
            : default;
        for (int i = 0; i < picked.Count; i++)
        {
            DamageInfo hit = BottleHit.Resolve(stats.damage, damageMultiplier, combo,
                critChance, critMultiplier, (float)Rng.NextDouble(), stats.knockback, thrower.gameObject);

            GlassBottleProjectile bottle = Pool.Get();
            bottle.Launch(Pool, picked[i].collider, origin, hit, glass, stats.speed, enemyMask);
        }
    }
}
