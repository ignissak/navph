using System;
using UnityEngine;

public class PlayerStats : MonoBehaviour, IDamageable
{
    public const int StartingLevel = 1;

    [SerializeField] float maxHp = 100f;
    [SerializeField] int armor;                    // Armor passive: +1 per level (max 3)
    [SerializeField] float xpGainMultiplier = 1f;  // XP passive: +5 % per level (max +25 %)

    [SerializeField] float magnetRadius = 1.5f;    // XP gem pull distance, units; Magnet passive scales it
    float magnetMultiplier = 1f;

    public float MaxHp => maxHp;
    public float MagnetRadius => magnetRadius * magnetMultiplier;

    // Set from passive items by PlayerStatsInventoryLink.
    public float MagnetMultiplier
    {
        get => magnetMultiplier;
        set => magnetMultiplier = Mathf.Max(0f, value);
    }
    public float CurrentHp { get; private set; }
    public bool IsDead { get; private set; }

    public int Level { get; private set; } = StartingLevel;
    public float CurrentXp { get; private set; }   // XP inside the current level, not cumulative
    public int XpToNextLevel => XpForNextLevel(Level);

    // Set from passive items by PlayerStatsInventoryLink.
    public int Armor
    {
        get => armor;
        set => armor = Mathf.Max(0, value);
    }

    public float XpGainMultiplier
    {
        get => xpGainMultiplier;
        set => xpGainMultiplier = Mathf.Max(0f, value);
    }

    public event Action<DamageInfo> Damaged;       // Amount is the final damage after armor
    public event Action<float> Healed;             // actual HP restored
    public event Action<float, float> HpChanged;   // current, max
    public event Action<float, int> XpChanged;     // current, needed for next level
    public event Action<int> LeveledUp;            // new level; fires once per level gained
    public event Action Died;                      // fires exactly once

    void Awake() => ResetStats();

    // Awake doesn't run in EditMode tests, so they call this directly.
    public void ResetStats()
    {
        CurrentHp = maxHp;
        IsDead = false;
        Level = StartingLevel;
        CurrentXp = 0f;
        HpChanged?.Invoke(CurrentHp, maxHp);
        XpChanged?.Invoke(CurrentXp, XpToNextLevel);
    }

    public static int XpForNextLevel(int level) => 8 + 6 * level;

    public static float ApplyArmor(float rawDamage, int armor) => Mathf.Max(1f, rawDamage - armor);

    public void TakeDamage(DamageInfo info)
    {
        if (IsDead || info.Amount <= 0f) return;

        float damage = ApplyArmor(info.Amount, armor);
        CurrentHp = Mathf.Max(0f, CurrentHp - damage);
        // Set before raising events so a re-entrant hit from a handler can't fire Died twice.
        bool justDied = CurrentHp <= 0f;
        if (justDied) IsDead = true;

        Damaged?.Invoke(info.WithAmount(damage));
        DamageEvents.Raise(transform.position, damage, DamageKind.PlayerHit);
        HpChanged?.Invoke(CurrentHp, maxHp);
        if (justDied) Died?.Invoke();
    }

    // Regen only comes from items (GDD §2.2), which call this.
    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f) return;

        float healed = Mathf.Min(amount, maxHp - CurrentHp);
        if (healed <= 0f) return;

        CurrentHp += healed;
        Healed?.Invoke(healed);
        DamageEvents.Raise(transform.position, healed, DamageKind.Heal);
        HpChanged?.Invoke(CurrentHp, maxHp);
    }

    // XP gems pass their base value; the XP passive multiplier applies here.
    // Overflow carries over and one gain can grant several levels.
    public void AddXp(float baseAmount)
    {
        if (IsDead || baseAmount <= 0f) return;

        CurrentXp += baseAmount * xpGainMultiplier;
        while (CurrentXp >= XpToNextLevel)
        {
            CurrentXp -= XpToNextLevel;
            Level++;
            // PlayerStatsInventoryLink queues one 3-card choice per LeveledUp.
            LeveledUp?.Invoke(Level);
        }
        XpChanged?.Invoke(CurrentXp, XpToNextLevel);
    }
}
