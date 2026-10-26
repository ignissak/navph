using System;
using UnityEngine;

// Base for every weapon. Owns the auto-fire cooldown and stat resolution;
// subclasses implement Fire() and nothing else.
public abstract class Weapon : MonoBehaviour
{
    [Tooltip("Authoring asset. Normally assigned by PlayerInventory at equip time.")]
    public WeaponDataSO data;

    public int Level { get; private set; } = 1;
    public Transform Owner { get; private set; }

    // New level. Lets the HUD and card screen refresh without polling.
    public event Action<int> LevelChanged;

    IWeaponModifierSource modifierSource;
    float cooldownRemaining;

    public void Initialize(Transform owner, IWeaponModifierSource modifiers, int level = 1)
    {
        Owner = owner != null ? owner : transform;
        modifierSource = modifiers;
        Level = data != null && data.MaxLevel > 0 ? Mathf.Clamp(level, 1, data.MaxLevel) : 1;
        cooldownRemaining = 0f;
    }

    public bool CanLevelUp => data != null && Level < data.MaxLevel;

    // No-op at max level.
    public bool LevelUp()
    {
        if (!CanLevelUp) return false;
        Level++;
        LevelChanged?.Invoke(Level);
        return true;
    }

    public WeaponModifiers Modifiers =>
        modifierSource != null ? modifierSource.Modifiers : WeaponModifiers.Default;

    // Read on every shot, so a passive taken mid-run applies to the very next one.
    public WeaponStats CurrentStats =>
        data != null ? WeaponStats.Resolve(data.LevelAt(Level), Modifiers) : default;

    void Update() => Tick(Time.deltaTime);

    // Separated from Update() so tests can step it directly.
    public void Tick(float dt)
    {
        // A zero dt IS the pause signal (timeScale 0): nothing activates.
        if (dt <= 0f) return;
        if (data == null || data.MaxLevel == 0) return;

        OnTick(dt);

        if (cooldownRemaining > 0f) cooldownRemaining -= dt;
        if (cooldownRemaining > 0f) return;

        WeaponStats stats = CurrentStats;
        // Bank the overshoot so the fire rate is frame-rate independent. Floored at 0
        // so a long lag spike yields at most one extra shot, never a burst.
        cooldownRemaining = Mathf.Max(cooldownRemaining + stats.interval, 0f);
        Fire(stats, 1f);
    }

    protected abstract void Fire(in WeaponStats stats, float damageMultiplier);

    // Runs every unpaused frame before the cooldown check, for work that spans
    // frames after a shot (staggered throws). Never called while paused.
    protected virtual void OnTick(float dt) { }
}
