using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Stake Bomb (Parketový kolík + Parochňa, GDD §6): the Stake's stab, and the stake sticks in the
// nearest enemy it hits and explodes `delay` seconds later. Level fields as Stake, plus `delay` =
// fuse (s), `radius` = explosion radius (units, not scaled by the range passive) and `knockback`,
// which also pushes away from the blast. The blast deals the stab's hit, so a combo stab's blast
// is a crit too. If the enemy dies first, the stake explodes on time where it died.
public class StakeBombWeapon : StakeWeapon
{
    [SerializeField] StuckStake stuckPrefab;
    [SerializeField] PyroBlast blastPrefab;
    [Tooltip("Stakes and blasts created up front. A 1 s fuse at the fastest interval keeps two stakes in at once.")]
    [SerializeField] int bombPrewarm = 3;

    struct Fuse
    {
        public StuckStake stake;
        public float timeLeft;
        public DamageInfo hit;
        public float radius;
    }

    readonly List<Fuse> fuses = new List<Fuse>();
    readonly List<Target> blastTargets = new List<Target>();

    ObjectPool<StuckStake> stuckPool;
    ObjectPool<PyroBlast> blastPool;
    bool loggedMissingStuck;
    bool loggedMissingBlast;

    ObjectPool<StuckStake> StuckPool => stuckPool ??= new ObjectPool<StuckStake>(
        () => CreateInactive(stuckPrefab),
        stake => stake.gameObject.SetActive(true),
        stake => stake.gameObject.SetActive(false),
        stake => { if (stake != null) Destroy(stake.gameObject); },
        collectionCheck: false,
        defaultCapacity: 3);

    ObjectPool<PyroBlast> BlastPool => blastPool ??= new ObjectPool<PyroBlast>(
        () => CreateInactive(blastPrefab),
        blast => blast.gameObject.SetActive(true),
        blast => blast.gameObject.SetActive(false),
        blast => { if (blast != null) Destroy(blast.gameObject); },
        collectionCheck: false,
        defaultCapacity: 3);

    protected override void Awake()
    {
        base.Awake();
        int count = Mathf.Max(0, bombPrewarm);
        if (stuckPrefab != null)
        {
            var warm = new StuckStake[count];
            for (int i = 0; i < count; i++) warm[i] = StuckPool.Get();
            for (int i = 0; i < count; i++) StuckPool.Release(warm[i]);
        }
        if (blastPrefab != null)
        {
            var warm = new PyroBlast[count];
            for (int i = 0; i < count; i++) warm[i] = BlastPool.Get();
            for (int i = 0; i < count; i++) BlastPool.Release(warm[i]);
        }
    }

    protected override void OnDestroy()
    {
        // Back to the pool first, so Clear destroys the stakes still stuck in enemies too.
        // Null on scene unload, when the stakes may be destroyed before the weapon.
        for (int i = 0; i < fuses.Count; i++) if (fuses[i].stake != null) fuses[i].stake.Release();
        fuses.Clear();
        base.OnDestroy();
        stuckPool?.Clear();
        blastPool?.Clear();
    }

    // Not parented to the player: stakes ride their enemy, blasts stay where they went off.
    static T CreateInactive<T>(T prefab) where T : Component
    {
        T instance = Instantiate(prefab);
        instance.gameObject.SetActive(false);
        return instance;
    }

    protected override void OnFirstHit(Collider2D target, Vector2 at, Vector2 dir, in WeaponStats stats,
        in DamageInfo hit)
    {
        if (stuckPrefab == null)
        {
            if (!loggedMissingStuck)
            {
                loggedMissingStuck = true;
                Debug.LogError($"StakeBombWeapon '{name}' has no stuck stake prefab.", this);
            }
            return;
        }

        StuckStake stake = StuckPool.Get();
        stake.Stick(StuckPool, target, at, dir, IsComboShot);
        fuses.Add(new Fuse { stake = stake, timeLeft = stats.delay, hit = hit, radius = stats.radius });
    }

    // Weapon.Tick does not run while paused, so the fuses wait too.
    protected override void OnTick(float dt)
    {
        for (int i = fuses.Count - 1; i >= 0; i--)
        {
            Fuse fuse = fuses[i];
            fuse.timeLeft -= dt;
            if (fuse.timeLeft > 0f)
            {
                fuses[i] = fuse;
                continue;
            }
            fuses.RemoveAt(i);
            Explode(fuse);
        }
    }

    void Explode(in Fuse fuse)
    {
        Vector2 at = fuse.stake.Position;
        fuse.stake.Release();
        if (fuse.radius <= 0f) return;

        TargetingService.Query(at, fuse.radius, enemyMask, blastTargets, onScreenOnly: false);
        for (int i = 0; i < blastTargets.Count; i++) DamageResolver.Apply(blastTargets[i].collider, fuse.hit, at);
        blastTargets.Clear();
        PlayBlast(at, fuse.radius, fuse.hit.IsCombo);
    }

    void PlayBlast(Vector2 at, float radius, bool combo)
    {
        if (blastPrefab == null)
        {
            if (!loggedMissingBlast)
            {
                loggedMissingBlast = true;
                Debug.LogError($"StakeBombWeapon '{name}' has no blast prefab.", this);
            }
            return;
        }
        BlastPool.Get().Play(BlastPool, at, radius, combo);
    }
}
