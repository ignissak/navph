using UnityEngine;
using UnityEngine.Pool;

// Broom: sweeps an arc in front of the player every `interval`, damaging every enemy
// and destroying every enemy shot the broom passes over. Level fields: `area` = arc
// width (degrees), `count` = sweeps, `duration` = seconds per swing, `knockback` = push
// force. `speed` is unused. Extra sweeps are spread evenly around the player, so the
// second one goes backwards. No random crits: only combo shots crit, with the combo multiplier.
public class BroomWeapon : Weapon
{
    [SerializeField] BroomSweep sweepPrefab;
    [SerializeField] LayerMask enemyMask;
    [Tooltip("Distance from the player to the end of the bristles, units.")]
    [SerializeField] float reach = 1.75f;
    [Tooltip("From this level on, swept enemy shots fly back at enemies instead of breaking.")]
    [SerializeField] int reflectFromLevel = 6;
    [Tooltip("Sweeps created up front. Covers two sweeps plus a combo overlapping them.")]
    [SerializeField] int prewarmCount = 4;

    ObjectPool<BroomSweep> pool;
    IFacing facing;
    Transform facingOwner;
    bool clockwise;
    bool loggedMissingPrefab;

    ObjectPool<BroomSweep> Pool => pool ??= new ObjectPool<BroomSweep>(
        CreateSweep,
        sweep => sweep.gameObject.SetActive(true),
        sweep => sweep.gameObject.SetActive(false),
        sweep => { if (sweep != null) Destroy(sweep.gameObject); },
        collectionCheck: false,
        defaultCapacity: 4);

    public bool ReflectsProjectiles => Level >= reflectFromLevel;

    void Awake()
    {
        if (sweepPrefab == null) return;
        var warm = new BroomSweep[Mathf.Max(0, prewarmCount)];
        for (int i = 0; i < warm.Length; i++) warm[i] = Pool.Get();
        for (int i = 0; i < warm.Length; i++) Pool.Release(warm[i]);
    }

    void OnDestroy() => pool?.Clear();

    BroomSweep CreateSweep()
    {
        // Not parented to the player: the sweep follows its owner itself.
        BroomSweep sweep = Instantiate(sweepPrefab);
        sweep.gameObject.SetActive(false);
        return sweep;
    }

    // A combo sweep is a crit for every enemy it hits.
    public static DamageInfo ResolveHit(float damage, float damageMultiplier, bool isCombo,
        float knockback, GameObject source)
    {
        return new DamageInfo(damage * damageMultiplier, isCombo ? DamageKind.Crit : DamageKind.Normal,
            isCombo, knockback, source);
    }

    // Centre direction of sweep `index` of `count`: the first faces forward, the rest are
    // spread evenly around the player.
    public static Vector2 SweepDirection(Vector2 forward, int index, int count)
    {
        if (count <= 1 || index == 0) return forward;
        float angle = index * 360f / count * Mathf.Deg2Rad;
        float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
        return new Vector2(forward.x * cos - forward.y * sin, forward.x * sin + forward.y * cos);
    }

    protected override void Fire(in WeaponStats stats, float damageMultiplier)
    {
        if (sweepPrefab == null)
        {
            if (!loggedMissingPrefab)
            {
                loggedMissingPrefab = true;
                Debug.LogError($"BroomWeapon '{name}' has no sweep prefab.", this);
            }
            return;
        }

        Transform center = Owner != null ? Owner : transform;
        DamageInfo hit = ResolveHit(stats.damage, damageMultiplier, IsComboShot, stats.knockback, center.gameObject);
        Vector2 forward = Forward(center);
        float arc = Mathf.Clamp(stats.area, 0f, 360f);
        bool reflect = ReflectsProjectiles;
        // Back and forth, like a real broom.
        clockwise = !clockwise;

        int sweeps = Mathf.Max(1, stats.count);
        for (int i = 0; i < sweeps; i++)
            Pool.Get().Play(Pool, center, SweepDirection(forward, i, sweeps), arc, reach,
                stats.duration, clockwise, hit, enemyMask, reflect);
    }

    Vector2 Forward(Transform center)
    {
        if (facingOwner != center)
        {
            facingOwner = center;
            facing = center.GetComponent<IFacing>();
        }
        Vector2 dir = facing != null ? facing.Facing : Vector2.right;
        return dir.sqrMagnitude > 0f ? dir.normalized : Vector2.right;
    }
}
