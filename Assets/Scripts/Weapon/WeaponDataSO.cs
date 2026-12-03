using UnityEngine;

// Authoring asset for one weapon: identity plus a hand-tuned stat block per level.
// Index 0 is level 1 -- use LevelAt() rather than indexing.
[CreateAssetMenu(fileName = "WeaponData", menuName = "Vampire Disco/Weapon")]
public class WeaponDataSO : ScriptableObject
{
    public const int DefaultLevelCount = 5;
    public const int MinComboLength = 3;  
    public const int MaxComboLength = 4;

    [Header("Identity")]
    public string id;
    public string displayName;
    [TextArea] public string description; // card text when offered as a new weapon
    public Sprite icon;

    [Header("Prefab")]
    [Tooltip("Instantiated under the player at equip time. Needs a Weapon component.")]
    public GameObject weaponPrefab;

    [Header("Levels")]
    [Tooltip("Index 0 is level 1. Length is the max level: base + one entry per GDD upgrade.")]
    public WeaponLevel[] levels = new WeaponLevel[DefaultLevelCount];

    [Header("Crit")]
    [Tooltip("Chance (0-1) that a shot is a critical hit. Only weapons that roll crits read it.")]
    [Range(0f, 1f)] public float critChance;

    [Header("Combo")]
    [Tooltip("Arrow sequence that triggers this weapon's combo crit (3-4 arrows).")]
    public Direction[] comboSequence = new Direction[0];
    [Tooltip("Seconds the combo is unavailable after it crits.")]
    [Min(0f)] public float comboCooldown = 5f;

    [Header("Evolution")]
    [Tooltip("Weapon this one turns into at max level while the player owns evolutionPassive (GDD §6). Empty = no evolution.")]
    public WeaponDataSO evolution;
    [Tooltip("Passive item the player must own for the evolution.")]
    public PassiveItemSO evolutionPassive;

    public int MaxLevel => levels != null ? levels.Length : 0;
    public bool HasEvolution => evolution != null && evolutionPassive != null;

    // Clamps rather than throwing: an out-of-range level is an authoring gap, and a
    // weapon firing with the nearest valid stats is easier to spot than an exception.
    public WeaponLevel LevelAt(int level)
    {
        if (levels == null || levels.Length == 0) return default;
        return levels[Mathf.Clamp(level - 1, 0, levels.Length - 1)];
    }

    void OnValidate()
    {
        if (MaxLevel == 0)
            Debug.LogWarning($"Weapon '{id}' has no levels; it can never be equipped.", this);
        for (int i = 0; i < MaxLevel; i++)
            if (levels[i].interval <= 0f)
                Debug.LogWarning($"Weapon '{id}' level {i + 1} has interval <= 0.", this);

        int comboLength = comboSequence != null ? comboSequence.Length : 0;
        if (comboLength < MinComboLength || comboLength > MaxComboLength)
            Debug.LogWarning(
                $"Weapon '{id}' combo sequence has {comboLength} arrow(s); it needs {MinComboLength}-{MaxComboLength}.", this);

        if ((evolution != null) != (evolutionPassive != null))
            Debug.LogWarning($"Weapon '{id}' needs both an evolution and its passive item, or neither.", this);
        if (evolution == this)
            Debug.LogWarning($"Weapon '{id}' evolves into itself.", this);
    }
}
