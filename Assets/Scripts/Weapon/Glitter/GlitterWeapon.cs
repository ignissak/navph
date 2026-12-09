using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Glitter (Trblietky, GDD §6.8): throws a glitter cloud at each of the `count` farthest
// on-screen enemies within throw range. A cloud lands where its enemy stood at the throw,
// stays there and damages every enemy inside it once per tick (GlitterCloud). Fewer enemies
// than `count` means fewer clouds -- never two at the same enemy.
// Level fields: `damage` = per tick, `area` = throw range (units, scaled by the range
// passive), `radius` = cloud radius (units), `count` = clouds, `duration` = cloud lifetime,
// `speed` = throw speed (units/s). `knockback` is unused: it would push enemies out of the
// cloud. No random crits; a combo cloud crits on every tick with the combo multiplier.
public class GlitterWeapon : Weapon
{
    [SerializeField] GlitterThrow throwPrefab;
    [SerializeField] GlitterCloud cloudPrefab;
    [SerializeField] protected LayerMask enemyMask;
    [Tooltip("Units past the screen edge an enemy may be and still be picked.")]
    [SerializeField] float screenMargin = 0.5f;
    [Tooltip("Where the throw leaves the player, relative to the owner.")]
    [SerializeField] Vector2 throwOrigin = new Vector2(0f, 0.4f);
    [Tooltip("Throws created up front: 2 clouds per volley plus a combo volley.")]
    [SerializeField] int throwPrewarmCount = 4;
    [Tooltip("Clouds created up front: 2 clouds x 3 s of cloud at a 2.5 s interval, plus a combo volley.")]
    [SerializeField] int cloudPrewarmCount = 6;

    static readonly Func<Target, float> FarthestFirst = t => t.sqrDistance;

    readonly List<Target> candidates = new List<Target>();
    readonly List<Target> picked = new List<Target>();
    ObjectPool<GlitterThrow> throwPool;
    ObjectPool<GlitterCloud> cloudPool;
    bool loggedMissingPrefab;

    protected ObjectPool<GlitterThrow> ThrowPool => throwPool ??= new ObjectPool<GlitterThrow>(
        CreateThrow,
        t => t.gameObject.SetActive(true),
        t => t.gameObject.SetActive(false),
        t => { if (t != null) Destroy(t.gameObject); },
        collectionCheck: false,
        defaultCapacity: 4);

    protected ObjectPool<GlitterCloud> CloudPool => cloudPool ??= new ObjectPool<GlitterCloud>(
        CreateCloud,
        cloud => cloud.gameObject.SetActive(true),
        cloud => cloud.gameObject.SetActive(false),
        cloud => { if (cloud != null) Destroy(cloud.gameObject); },
        collectionCheck: false,
        defaultCapacity: 6);

    protected virtual void Awake()
    {
        if (throwPrefab != null) Prewarm(ThrowPool, throwPrewarmCount);
        if (cloudPrefab != null) Prewarm(CloudPool, cloudPrewarmCount);
    }

    protected virtual void OnDestroy()
    {
        throwPool?.Clear();
        cloudPool?.Clear();
    }

    protected static void Prewarm<T>(ObjectPool<T> pool, int count) where T : class
    {
        var warm = new T[Mathf.Max(0, count)];
        for (int i = 0; i < warm.Length; i++) warm[i] = pool.Get();
        for (int i = 0; i < warm.Length; i++) pool.Release(warm[i]);
    }

    GlitterThrow CreateThrow()
    {
        // Not parented to the player: a throw must not move with them.
        GlitterThrow t = Instantiate(throwPrefab);
        t.gameObject.SetActive(false);
        return t;
    }

    GlitterCloud CreateCloud()
    {
        // Not parented to the player either: the cloud stays where it landed.
        GlitterCloud cloud = Instantiate(cloudPrefab);
        cloud.gameObject.SetActive(false);
        return cloud;
    }

    // Called when a thrown cloud's time is up. Null = the cloud just fades (Glitter).
    protected virtual Action<Vector2, GlitterDrop> CloudExpired => null;

    // One cloud per target: up to max(1, count) distinct candidates, farthest first.
    public static void SelectTargets(List<Target> candidates, int count, List<Target> results)
    {
        TargetingService.TopN(candidates, Mathf.Max(1, count), FarthestFirst, results);
    }

    // One tick of a cloud. `damageMultiplier` is the one Fire() received: 1 for auto-fire,
    // the combo multiplier for TryFireCombo, which makes every tick of that cloud a crit.
    public static DamageInfo ResolveTick(float damage, float damageMultiplier, bool isCombo, GameObject source)
    {
        return new DamageInfo(damage * damageMultiplier, isCombo ? DamageKind.Crit : DamageKind.Normal,
            isCombo, 0f, source);
    }

    protected override void Fire(in WeaponStats stats, float damageMultiplier)
    {
        if (throwPrefab == null || cloudPrefab == null)
        {
            // Once only, not on every shot.
            if (!loggedMissingPrefab)
            {
                loggedMissingPrefab = true;
                Debug.LogError($"GlitterWeapon '{name}' needs a throw and a cloud prefab.", this);
            }
            return;
        }

        Transform owner = Owner != null ? Owner : transform;
        Vector2 origin = owner.position;
        TargetingService.Query(origin, stats.area, enemyMask, candidates, true, screenMargin);
        SelectTargets(candidates, stats.count, picked);
        if (picked.Count == 0) return;

        bool combo = IsComboShot;
        // Taken at the throw, so a level-up while the glitter flies does not change the cloud.
        var cloud = new GlitterDrop(CloudPool, ResolveTick(stats.damage, damageMultiplier, combo, owner.gameObject),
            stats.radius, stats.duration, combo, CloudExpired);
        Vector2 from = origin + throwOrigin;
        for (int i = 0; i < picked.Count; i++)
        {
            // Aimed at where the enemy is now; the cloud does not follow it.
            Vector2 landing = picked[i].collider.bounds.center;
            ThrowPool.Get().Launch(ThrowPool, from, landing, stats.speed, cloud, enemyMask);
        }
    }
}
