using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Pyro Show (Guitar + Energy Drink, GDD §6): the Guitar's chain lightning, and every enemy
// it jumps to explodes. Level fields as Guitar, plus `radius` = explosion radius (units, not
// scaled by the range passive) and `knockback` = push away from the blast. A blast deals its
// link's damage, so it falls off with the jumps like the bolt. Each enemy takes at most one
// blast per chain.
public class PyroShowWeapon : GuitarWeapon
{
    [SerializeField] PyroBlast blastPrefab;
    [Tooltip("Blasts created up front: one per link of a max-length chain.")]
    [SerializeField] int blastPrewarm = 6;

    readonly List<Target> blastTargets = new List<Target>();
    readonly HashSet<Collider2D> blasted = new HashSet<Collider2D>();

    ObjectPool<PyroBlast> blastPool;
    bool loggedMissingBlast;

    ObjectPool<PyroBlast> BlastPool => blastPool ??= new ObjectPool<PyroBlast>(
        CreateBlast,
        blast => blast.gameObject.SetActive(true),
        blast => blast.gameObject.SetActive(false),
        blast => { if (blast != null) Destroy(blast.gameObject); },
        collectionCheck: false,
        defaultCapacity: 6);

    protected override void Awake()
    {
        base.Awake();
        if (blastPrefab == null) return;
        var warm = new PyroBlast[Mathf.Max(0, blastPrewarm)];
        for (int i = 0; i < warm.Length; i++) warm[i] = BlastPool.Get();
        for (int i = 0; i < warm.Length; i++) BlastPool.Release(warm[i]);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        blastPool?.Clear();
    }

    PyroBlast CreateBlast()
    {
        // Not parented to the player: the blast stays where it went off.
        PyroBlast blast = Instantiate(blastPrefab);
        blast.gameObject.SetActive(false);
        return blast;
    }

    // After the chain, not per link: a blast killing the next enemy must not cut the chain short.
    protected override void OnChainDone(in WeaponStats stats, float damageMultiplier, bool combo,
        GameObject source)
    {
        float radius = stats.radius;
        if (radius <= 0f) return;

        IReadOnlyList<Vector3> chain = Chain;
        blasted.Clear();
        for (int i = 1; i < chain.Count; i++)
        {
            Vector2 at = chain[i];
            float damage = JumpDamage(stats.damage, i - 1, jumpFalloff);
            DamageInfo info = ResolveHit(damage, damageMultiplier, combo, stats.knockback, source);

            TargetingService.Query(at, radius, enemyMask, blastTargets, onScreenOnly: false);
            for (int t = 0; t < blastTargets.Count; t++)
            {
                Collider2D target = blastTargets[t].collider;
                if (blasted.Add(target)) DamageResolver.Apply(target, info, at);
            }
            PlayBlast(at, radius, combo);
        }
        blasted.Clear();
    }

    void PlayBlast(Vector2 at, float radius, bool combo)
    {
        if (blastPrefab == null)
        {
            if (!loggedMissingBlast)
            {
                loggedMissingBlast = true;
                Debug.LogError($"PyroShowWeapon '{name}' has no blast prefab.", this);
            }
            return;
        }
        BlastPool.Get().Play(BlastPool, at, radius, combo);
    }
}
