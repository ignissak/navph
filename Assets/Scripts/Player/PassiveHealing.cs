using UnityEngine;

// The healing passives (GDD §2.2: HP only come back through items). Mocktail heals a share
// of max HP on every level-up and starts its speed boost; Glow stick regenerates HP steadily.
// The regen heals in whole steps, so its green number shows now and then instead of every frame.
[RequireComponent(typeof(PlayerInventory), typeof(PlayerStats))]
public class PassiveHealing : MonoBehaviour
{
    [Tooltip("HP the Glow stick heals at once; it banks the regen until there is this much.")]
    [SerializeField] float regenStep = 1f;

    PlayerInventory inventory;
    PlayerStats stats;
    float regenBank;

    void Awake()
    {
        inventory = GetComponent<PlayerInventory>();
        stats = GetComponent<PlayerStats>();
    }

    void OnEnable() => stats.LeveledUp += OnLeveledUp;
    void OnDisable() => stats.LeveledUp -= OnLeveledUp;

    void OnLeveledUp(int level)
    {
        MocktailItem mocktail = Owned<MocktailItem>();
        if (mocktail == null || stats.IsDead) return;
        stats.Heal(stats.MaxHp * mocktail.HealShare);
        mocktail.StartBoost();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || stats.IsDead) return; // paused or dead

        float rate = 0f;
        for (int i = 0; i < inventory.SlotCount(SlotKind.Passive); i++)
        {
            PassiveItem item = inventory.GetPassive(i);
            if (item != null && item.Data is GlowStickSO glow) rate = glow.RegenAt(item.Level);
        }
        // Nothing banks at full HP, so a hit right after a long full stretch isn't healed at once.
        if (rate <= 0f || stats.CurrentHp >= stats.MaxHp)
        {
            regenBank = 0f;
            return;
        }
        float step = Mathf.Max(0.01f, regenStep);
        regenBank += rate * dt;
        if (regenBank < step) return;
        regenBank -= step;
        stats.Heal(step);
    }

    T Owned<T>() where T : PassiveItem
    {
        for (int i = 0; i < inventory.SlotCount(SlotKind.Passive); i++)
            if (inventory.GetPassive(i) is T item) return item;
        return null;
    }
}
