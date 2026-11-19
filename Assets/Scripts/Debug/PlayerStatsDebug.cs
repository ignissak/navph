using UnityEngine;
using UnityEngine.InputSystem;

// Debug cheats, editor and development builds only. The class stays empty in release builds
// so scenes that hold it don't get a missing-script reference.
// H = hit for 10, J = heal 10, K = +5 XP, O = +40 XP (double level-up), U = +1 armor.
[RequireComponent(typeof(PlayerStats))]
public class PlayerStatsDebug : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    PlayerStats stats;

    void Awake() => stats = GetComponent<PlayerStats>();

    void OnEnable()
    {
        stats.Damaged += OnDamaged;
        stats.Healed += OnHealed;
        stats.LeveledUp += OnLeveledUp;
        stats.Died += OnDied;
    }

    void OnDisable()
    {
        stats.Damaged -= OnDamaged;
        stats.Healed -= OnHealed;
        stats.LeveledUp -= OnLeveledUp;
        stats.Died -= OnDied;
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.hKey.wasPressedThisFrame) stats.TakeDamage(new DamageInfo(10f, gameObject));
        if (kb.jKey.wasPressedThisFrame) stats.Heal(10f);
        if (kb.kKey.wasPressedThisFrame) stats.AddXp(5f);
        if (kb.oKey.wasPressedThisFrame) stats.AddXp(40f);
        if (kb.uKey.wasPressedThisFrame)
        {
            stats.Armor++;
            Debug.Log($"[Debug] Armor = {stats.Armor}");
        }
    }

    void OnDamaged(DamageInfo info) => Debug.Log($"[Debug] Damaged {info.Amount} -> HP {stats.CurrentHp}/{stats.MaxHp}");
    void OnHealed(float amount) => Debug.Log($"[Debug] Healed {amount} -> HP {stats.CurrentHp}/{stats.MaxHp}");
    void OnLeveledUp(int level) => Debug.Log($"[Debug] LeveledUp -> {level} (XP {stats.CurrentXp}/{stats.XpToNextLevel})");
    void OnDied() => Debug.Log("[Debug] Died");
#endif
}
