using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Supernova (Glitter + Glow stick, GDD §6, §8): throws glitter clouds like Glitter. When a cloud's
// time is up it explodes: every enemy inside it takes `blastDamageMultiplier` x the cloud's tick and
// is pushed away by `knockback`. Then `splitCount` smaller clouds scatter from it, evenly spread, to
// the edge of where it stood. They tick like the big cloud, are `splitScale` of its size and lifetime,
// and do not explode again. A combo cloud's blast and smaller clouds crit like its ticks.
// Level fields as Glitter, plus `knockback` = blast push.
public class SupernovaWeapon : GlitterWeapon
{
    [SerializeField] SupernovaBlast blastPrefab;
    [Tooltip("Blast damage as a multiple of the cloud's tick damage.")]
    [Min(0f)] [SerializeField] float blastDamageMultiplier = 5f;
    [Tooltip("Smaller clouds a cloud splits into.")]
    [Min(0)] [SerializeField] int splitCount = 3;
    [Tooltip("Radius and lifetime of a smaller cloud as a share of the big one.")]
    [Range(0.1f, 1f)] [SerializeField] float splitScale = 0.5f;
    [Tooltip("Blasts created up front: 2 clouds per volley.")]
    [SerializeField] int blastPrewarm = 2;

    readonly List<Target> blastTargets = new List<Target>();
    ObjectPool<SupernovaBlast> blastPool;
    Action<Vector2, GlitterDrop> explode;
    bool loggedMissingBlast;

    ObjectPool<SupernovaBlast> BlastPool => blastPool ??= new ObjectPool<SupernovaBlast>(
        CreateBlast,
        blast => blast.gameObject.SetActive(true),
        blast => blast.gameObject.SetActive(false),
        blast => { if (blast != null) Destroy(blast.gameObject); },
        collectionCheck: false,
        defaultCapacity: 2);

    protected override Action<Vector2, GlitterDrop> CloudExpired => explode ??= Explode;

    protected override void Awake()
    {
        base.Awake();
        if (blastPrefab != null) Prewarm(BlastPool, blastPrewarm);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        blastPool?.Clear();
    }

    SupernovaBlast CreateBlast()
    {
        // Not parented to the player: the blast stays where the cloud was.
        SupernovaBlast blast = Instantiate(blastPrefab);
        blast.gameObject.SetActive(false);
        return blast;
    }

    void Explode(Vector2 at, GlitterDrop cloud)
    {
        // A cloud can outlive its weapon (end of run, scene change).
        if (this == null) return;

        WeaponStats stats = CurrentStats;
        DamageInfo tick = cloud.Tick;
        var blast = new DamageInfo(tick.Amount * blastDamageMultiplier, tick.Kind, tick.IsCombo, stats.knockback,
            tick.Source);
        TargetingService.Query(at, cloud.Radius, enemyMask, blastTargets, onScreenOnly: false);
        for (int i = 0; i < blastTargets.Count; i++) DamageResolver.Apply(blastTargets[i].collider, blast, at);
        PlayBlast(at, cloud.Radius, cloud.Combo);

        // No callback: the smaller clouds just fade.
        var small = new GlitterDrop(cloud.Pool, tick, cloud.Radius * splitScale, cloud.Duration * splitScale,
            cloud.Combo);
        if (!small.IsValid || splitCount <= 0) return;
        // Random turn, so the clouds do not always scatter the same way.
        float start = UnityEngine.Random.value * Mathf.PI * 2f;
        for (int i = 0; i < splitCount; i++)
        {
            float angle = start + i * Mathf.PI * 2f / splitCount;
            Vector2 landing = at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * cloud.Radius;
            ThrowPool.Get().Launch(ThrowPool, at, landing, stats.speed, small, enemyMask);
        }
    }

    void PlayBlast(Vector2 at, float radius, bool combo)
    {
        if (blastPrefab == null)
        {
            if (!loggedMissingBlast)
            {
                loggedMissingBlast = true;
                Debug.LogError($"SupernovaWeapon '{name}' has no blast prefab.", this);
            }
            return;
        }
        BlastPool.Get().Play(BlastPool, at, radius, combo);
    }
}
