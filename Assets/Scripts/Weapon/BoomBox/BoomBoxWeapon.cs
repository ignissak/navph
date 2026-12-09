using UnityEngine;
using UnityEngine.Pool;

// Boom Box: a radial pulse around the player every `interval` that damages and pushes
// back every enemy it reaches. Level fields: `area` = pulse radius (units), `duration` =
// seconds for the ring to reach it, `knockback` = push force. `count` and `speed` are
// unused. No random crits: only combo shots crit, with the combo multiplier.
public class BoomBoxWeapon : Weapon
{
    [SerializeField] protected BoomBoxPulse pulsePrefab;
    [SerializeField] protected LayerMask enemyMask;
    [Tooltip("Pulses created up front. Two cover a combo pulse overlapping an auto one.")]
    [SerializeField] int prewarmCount = 2;

    ObjectPool<BoomBoxPulse> pool;
    bool loggedMissingPrefab;

    protected ObjectPool<BoomBoxPulse> Pool => pool ??= new ObjectPool<BoomBoxPulse>(
        CreatePulse,
        pulse => pulse.gameObject.SetActive(true),
        ReleasePulse,
        pulse => { if (pulse != null) Destroy(pulse.gameObject); },
        collectionCheck: false,
        defaultCapacity: 2);

    // A ring still playing when the weapon is destroyed (replaced by its evolution) finishes into
    // a cleared pool nobody uses again: destroyed then, rather than kept hidden for the rest of the run.
    void ReleasePulse(BoomBoxPulse pulse)
    {
        if (this == null) Destroy(pulse.gameObject);
        else pulse.gameObject.SetActive(false);
    }

    protected virtual void Awake()
    {
        if (pulsePrefab == null) return;
        var warm = new BoomBoxPulse[Mathf.Max(0, prewarmCount)];
        for (int i = 0; i < warm.Length; i++) warm[i] = Pool.Get();
        for (int i = 0; i < warm.Length; i++) Pool.Release(warm[i]);
    }

    protected virtual void OnDestroy() => pool?.Clear();

    BoomBoxPulse CreatePulse()
    {
        // Not parented to the player: the pulse follows its owner itself.
        BoomBoxPulse pulse = Instantiate(pulsePrefab);
        pulse.gameObject.SetActive(false);
        return pulse;
    }

    // `damageMultiplier` is the one Fire() received: 1 for auto-fire, the combo
    // multiplier for TryFireCombo. A combo pulse is a crit for every enemy it hits.
    public static DamageInfo ResolveHit(float damage, float damageMultiplier, bool isCombo,
        float knockback, GameObject source)
    {
        return new DamageInfo(damage * damageMultiplier, isCombo ? DamageKind.Crit : DamageKind.Normal,
            isCombo, knockback, source);
    }

    protected override void Fire(in WeaponStats stats, float damageMultiplier)
    {
        if (pulsePrefab == null)
        {
            if (!loggedMissingPrefab)
            {
                loggedMissingPrefab = true;
                Debug.LogError($"BoomBoxWeapon '{name}' has no pulse prefab.", this);
            }
            return;
        }

        Transform center = Owner != null ? Owner : transform;
        DamageInfo hit = ResolveHit(stats.damage, damageMultiplier, IsComboShot, stats.knockback, center.gameObject);
        Pool.Get().Play(Pool, center, hit, stats.area, stats.duration, enemyMask);
    }
}
