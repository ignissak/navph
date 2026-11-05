using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Glass bottle: throws one homing bottle at each of the `count` nearest on-screen
// enemies within `area` (range, units). Fewer enemies than `count` means fewer
// bottles -- never two at the same enemy. Each bottle rolls its own crit.
public class GlassBottleWeapon : Weapon
{
    [SerializeField] GlassBottleProjectile projectilePrefab;
    [SerializeField] LayerMask enemyMask;
    [Tooltip("Units past the screen edge an enemy may be and still be picked.")]
    [SerializeField] float screenMargin = 0.5f;
    [Tooltip("Damage multiplier of a random crit. Combo shots use the combo multiplier instead.")]
    [SerializeField] float critMultiplier = 2f;
    [Tooltip("0 = different crit rolls every run. Any other value makes them repeatable.")]
    [SerializeField] int critSeed;
    [Tooltip("Bottles created up front so the first volleys do not instantiate.")]
    [SerializeField] int prewarmCount = 6;

    static readonly Func<Target, float> NearestFirst = t => -t.sqrDistance;

    readonly List<Target> candidates = new List<Target>();
    readonly List<Target> picked = new List<Target>();
    ObjectPool<GlassBottleProjectile> pool;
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

    System.Random Rng => rng ??= critSeed != 0 ? new System.Random(critSeed) : new System.Random();

    void Awake()
    {
        if (projectilePrefab == null) return;
        var warm = new GlassBottleProjectile[Mathf.Max(0, prewarmCount)];
        for (int i = 0; i < warm.Length; i++) warm[i] = Pool.Get();
        for (int i = 0; i < warm.Length; i++) Pool.Release(warm[i]);
    }

    void OnDestroy() => pool?.Clear();

    GlassBottleProjectile CreateProjectile()
    {
        // Not parented to the player: a thrown bottle must not move with them.
        GlassBottleProjectile bottle = Instantiate(projectilePrefab);
        bottle.gameObject.SetActive(false);
        return bottle;
    }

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
        for (int i = 0; i < picked.Count; i++)
        {
            DamageInfo hit = BottleHit.Resolve(stats.damage, damageMultiplier, combo,
                critChance, critMultiplier, (float)Rng.NextDouble(), stats.knockback, thrower.gameObject);

            GlassBottleProjectile bottle = Pool.Get();
            bottle.Launch(Pool, picked[i].collider, origin, hit, stats.speed, enemyMask);
        }
    }
}
