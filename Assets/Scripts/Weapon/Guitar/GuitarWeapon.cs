using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Guitar: chain lightning. Strikes the nearest on-screen enemy within `targetRange`, then
// jumps to the nearest enemy not yet hit within jump range of the last one, `count` times
// or until no enemy is in reach. Each enemy is hit at most once per chain, and every jump
// deals `jumpFalloff` less than the previous link. Level fields: `area` = jump range
// (units), `count` = jumps after the first hit. The range passive scales both ranges.
// `duration`, `speed` and `knockback` are unused. No random crits: only combo shots crit.
public class GuitarWeapon : Weapon
{
    [SerializeField] GuitarBolt boltPrefab;
    [SerializeField] protected LayerMask enemyMask;
    [Tooltip("Range to the first target, units. Scaled by the range passive.")]
    [SerializeField] float targetRange = 5f;
    [Tooltip("Units past the screen edge the first target may be and still be picked.")]
    [SerializeField] float screenMargin = 0.5f;
    [Tooltip("Damage lost per jump, compounding (0.15 = each link deals 85 % of the previous).")]
    [Range(0f, 1f)] [SerializeField] protected float jumpFalloff = 0.15f;
    [Tooltip("Where the bolt leaves the player, relative to the owner.")]
    [SerializeField] Vector2 boltOrigin = new Vector2(0f, 0.6f);
    [Tooltip("Bolts created up front. Two cover a combo bolt overlapping an auto one.")]
    [SerializeField] int prewarmCount = 2;

    readonly List<Target> candidates = new List<Target>();
    readonly HashSet<Collider2D> hitThisChain = new HashSet<Collider2D>();
    readonly List<Vector3> chain = new List<Vector3>();

    // [0] = bolt origin at the player, [1..] = each enemy hit, in chain order.
    protected IReadOnlyList<Vector3> Chain => chain;

    ObjectPool<GuitarBolt> pool;
    bool loggedMissingPrefab;

    ObjectPool<GuitarBolt> Pool => pool ??= new ObjectPool<GuitarBolt>(
        CreateBolt,
        bolt => bolt.gameObject.SetActive(true),
        bolt => bolt.gameObject.SetActive(false),
        bolt => { if (bolt != null) Destroy(bolt.gameObject); },
        collectionCheck: false,
        defaultCapacity: 2);

    protected virtual void Awake()
    {
        if (boltPrefab == null) return;
        var warm = new GuitarBolt[Mathf.Max(0, prewarmCount)];
        for (int i = 0; i < warm.Length; i++) warm[i] = Pool.Get();
        for (int i = 0; i < warm.Length; i++) Pool.Release(warm[i]);
    }

    protected virtual void OnDestroy() => pool?.Clear();

    GuitarBolt CreateBolt()
    {
        // Not parented to the player: the bolt stays where it struck.
        GuitarBolt bolt = Instantiate(boltPrefab);
        bolt.gameObject.SetActive(false);
        return bolt;
    }

    // Damage of the `jump`-th link (0 = first hit): falls off by `falloff` per jump.
    public static float JumpDamage(float damage, int jump, float falloff)
    {
        return damage * Mathf.Pow(1f - Mathf.Clamp01(falloff), Mathf.Max(jump, 0));
    }

    // `damageMultiplier` is the one Fire() received: 1 for auto-fire, the combo
    // multiplier for TryFireCombo. A combo chain is a crit for every enemy it hits.
    public static DamageInfo ResolveHit(float damage, float damageMultiplier, bool isCombo,
        float knockback, GameObject source)
    {
        return new DamageInfo(damage * damageMultiplier, isCombo ? DamageKind.Crit : DamageKind.Normal,
            isCombo, knockback, source);
    }

    protected override void Fire(in WeaponStats stats, float damageMultiplier)
    {
        Transform owner = Owner != null ? Owner : transform;
        Vector2 origin = owner.position;
        float firstRange = targetRange * Modifiers.areaMult;

        TargetingService.Query(origin, firstRange, enemyMask, candidates, true, screenMargin);
        if (!TargetingService.Nearest(candidates, out Target target)) return;

        GameObject source = owner.gameObject;
        bool combo = IsComboShot;
        float jumpRange = stats.area;
        int jumps = stats.count;

        hitThisChain.Clear();
        chain.Clear();
        chain.Add(owner.position + (Vector3)boltOrigin);

        for (int link = 0; ; link++)
        {
            Collider2D hit = target.collider;
            hitThisChain.Add(hit);
            // Read before the hit: a killed enemy may be disabled or moved by its pool.
            Vector2 at = hit.bounds.center;
            chain.Add(at);

            float damage = JumpDamage(stats.damage, link, jumpFalloff);
            DamageInfo info = ResolveHit(damage, damageMultiplier, combo, stats.knockback, source);
            DamageResolver.Apply(hit, info, at);

            if (link >= jumps || !NextTarget(at, jumpRange, out target)) break;
        }

        hitThisChain.Clear();
        OnChainDone(stats, damageMultiplier, combo, source);
        PlayBolt(combo);
    }

    // Nearest enemy within `range` of `from` that this chain has not hit yet.
    // Not limited to the screen: a jump goes wherever the last enemy was.
    bool NextTarget(Vector2 from, float range, out Target next)
    {
        next = default;
        TargetingService.Query(from, range, enemyMask, candidates, onScreenOnly: false);
        float bestSqr = float.MaxValue;
        bool found = false;
        for (int i = 0; i < candidates.Count; i++)
        {
            Target t = candidates[i];
            if (t.sqrDistance >= bestSqr || hitThisChain.Contains(t.collider)) continue;
            bestSqr = t.sqrDistance;
            next = t;
            found = true;
        }
        return found;
    }

    void PlayBolt(bool combo)
    {
        if (boltPrefab == null)
        {
            if (!loggedMissingPrefab)
            {
                loggedMissingPrefab = true;
                Debug.LogError($"GuitarWeapon '{name}' has no bolt prefab.", this);
            }
            return;
        }
        Pool.Get().Play(Pool, chain, combo);
    }

    // Runs once the whole chain has dealt its damage, before the bolt plays.
    protected virtual void OnChainDone(in WeaponStats stats, float damageMultiplier, bool combo,
        GameObject source) { }
}
