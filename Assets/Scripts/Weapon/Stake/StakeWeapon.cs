using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Parketový kolík (GDD §6.1), the weapon every run starts with: a short stab toward the
// nearest enemy in reach, or where the player faces when none is. The hitbox is a line
// from the player, `area` long and `width` wide; it hits the first `count` enemies along
// it, nearest first, each once per stab. Level fields: `area` = reach (units, scaled by
// the range passive), `count` = enemies pierced, `duration` = seconds the stab is shown,
// `knockback` = push force. `speed` is unused. No random crits: only combo shots crit.
public class StakeWeapon : Weapon
{
    [SerializeField] StakeStab stabPrefab;
    [SerializeField] protected LayerMask enemyMask;
    [Tooltip("Hitbox width, units.")]
    [SerializeField] float width = 0.5f;
    [Tooltip("Where the stab leaves the player, relative to the owner (about the hands; the owner's pivot is at the feet).")]
    [SerializeField] Vector2 stabOrigin = new Vector2(0f, 0.8f);
    [Tooltip("Stabs created up front. Two cover a combo stab overlapping an auto one.")]
    [SerializeField] int prewarmCount = 2;

    readonly List<Target> candidates = new List<Target>();
    readonly List<(float along, Collider2D collider)> onLine = new List<(float, Collider2D)>();

    ObjectPool<StakeStab> pool;
    IFacing facing;
    Transform facingOwner;
    bool loggedMissingPrefab;

    ObjectPool<StakeStab> Pool => pool ??= new ObjectPool<StakeStab>(
        CreateStab,
        stab => stab.gameObject.SetActive(true),
        stab => stab.gameObject.SetActive(false),
        stab => { if (stab != null) Destroy(stab.gameObject); },
        collectionCheck: false,
        defaultCapacity: 2);

    protected virtual void Awake()
    {
        if (stabPrefab == null) return;
        var warm = new StakeStab[Mathf.Max(0, prewarmCount)];
        for (int i = 0; i < warm.Length; i++) warm[i] = Pool.Get();
        for (int i = 0; i < warm.Length; i++) Pool.Release(warm[i]);
    }

    protected virtual void OnDestroy() => pool?.Clear();

    StakeStab CreateStab()
    {
        // Not parented to the player: the stab follows its owner itself.
        StakeStab stab = Instantiate(stabPrefab);
        stab.gameObject.SetActive(false);
        return stab;
    }

    // A combo stab is a crit for every enemy it hits.
    public static DamageInfo ResolveHit(float damage, float damageMultiplier, bool isCombo,
        float knockback, GameObject source)
    {
        return new DamageInfo(damage * damageMultiplier, isCombo ? DamageKind.Crit : DamageKind.Normal,
            isCombo, knockback, source);
    }

    // Distance along the stab when a body of `bodyRadius` at `point` touches the line from
    // `origin` along `dir` (normalized), `reach` long and `halfWidth` to each side; else -1.
    public static float AlongStab(Vector2 origin, Vector2 dir, float reach, float halfWidth,
        Vector2 point, float bodyRadius)
    {
        Vector2 offset = point - origin;
        float along = Vector2.Dot(offset, dir);
        if (along < -bodyRadius || along > reach + bodyRadius) return -1f;
        float side = Mathf.Abs(offset.x * dir.y - offset.y * dir.x);
        if (side > halfWidth + bodyRadius) return -1f;
        return Mathf.Max(0f, along);
    }

    protected override void Fire(in WeaponStats stats, float damageMultiplier)
    {
        Transform owner = Owner != null ? Owner : transform;
        Vector2 origin = (Vector2)owner.position + stabOrigin;
        float reach = Mathf.Max(0f, stats.area);
        Vector2 dir = Aim(owner, origin, reach);

        CollectOnLine(origin, dir, reach);
        DamageInfo hit = ResolveHit(stats.damage, damageMultiplier, IsComboShot, stats.knockback, owner.gameObject);
        int pierce = Mathf.Min(Mathf.Max(1, stats.count), onLine.Count);
        Collider2D first = pierce > 0 ? onLine[0].collider : null;
        // Read before the hit: a killed enemy may be disabled or moved by its pool.
        Vector2 firstAt = first != null ? (Vector2)first.bounds.center : origin;
        for (int i = 0; i < pierce; i++) DamageResolver.Apply(onLine[i].collider, hit, origin);
        onLine.Clear();
        if (first != null) OnFirstHit(first, firstAt, dir, stats, hit);

        PlayStab(owner, dir, reach, stats.duration, IsComboShot);
    }

    // Toward the nearest enemy in reach, else where the player faces.
    Vector2 Aim(Transform owner, Vector2 origin, float reach)
    {
        TargetingService.Query(origin, reach, enemyMask, candidates, onScreenOnly: false);
        if (TargetingService.Nearest(candidates, out Target target))
        {
            Vector2 toTarget = (Vector2)target.collider.bounds.center - origin;
            if (toTarget.sqrMagnitude > 0.0001f) return toTarget.normalized;
        }
        return Facing(owner);
    }

    // Every enemy the line touches, nearest first. Each collider once.
    void CollectOnLine(Vector2 origin, Vector2 dir, float reach)
    {
        onLine.Clear();
        float halfWidth = width * 0.5f;
        // A circle around the middle of the line covers the whole hitbox.
        Vector2 middle = origin + dir * (reach * 0.5f);
        TargetingService.Query(middle, reach * 0.5f + halfWidth, enemyMask, candidates, onScreenOnly: false);
        for (int i = 0; i < candidates.Count; i++)
        {
            Collider2D c = candidates[i].collider;
            Bounds b = c.bounds;
            float along = AlongStab(origin, dir, reach, halfWidth, b.center, Mathf.Min(b.extents.x, b.extents.y));
            if (along < 0f || Contains(c)) continue;
            onLine.Add((along, c));
        }
        onLine.Sort((a, b) => a.along.CompareTo(b.along));
    }

    bool Contains(Collider2D c)
    {
        for (int i = 0; i < onLine.Count; i++) if (onLine[i].collider == c) return true;
        return false;
    }

    Vector2 Facing(Transform owner)
    {
        if (facingOwner != owner)
        {
            facingOwner = owner;
            facing = owner.GetComponent<IFacing>();
        }
        Vector2 dir = facing != null ? facing.Facing : Vector2.right;
        return dir.sqrMagnitude > 0f ? dir.normalized : Vector2.right;
    }

    void PlayStab(Transform owner, Vector2 dir, float reach, float duration, bool combo)
    {
        if (stabPrefab == null)
        {
            if (!loggedMissingPrefab)
            {
                loggedMissingPrefab = true;
                Debug.LogError($"StakeWeapon '{name}' has no stab prefab.", this);
            }
            return;
        }
        Pool.Get().Play(Pool, owner, stabOrigin, dir, reach, duration, combo);
    }

    // Runs after the stab dealt its damage, with the nearest enemy it hit and where it was before the hit.
    protected virtual void OnFirstHit(Collider2D target, Vector2 at, Vector2 dir, in WeaponStats stats,
        in DamageInfo hit) { }
}
