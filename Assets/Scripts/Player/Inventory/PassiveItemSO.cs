using UnityEngine;

// Authoring asset for one passive item. Index 0 of `levels` is level 1.
[CreateAssetMenu(fileName = "PassiveItem", menuName = "Vampire Disco/Passive Item")]
public class PassiveItemSO : ScriptableObject
{
    [Header("Identity")]
    public string id;
    public string displayName;
    [TextArea] public string description; // card text when offered as a new item
    public Sprite icon;

    [Header("Levels")]
    [Tooltip("Index 0 is level 1. Length is the max level.")]
    public PassiveLevel[] levels = new PassiveLevel[1];

    public int MaxLevel => levels != null ? levels.Length : 0;

    public PassiveLevel LevelAt(int level)
    {
        if (levels == null || levels.Length == 0) return default;
        return levels[Mathf.Clamp(level - 1, 0, levels.Length - 1)];
    }

    // Runtime state for one owned copy. Overridden by items with behaviour beyond
    // static per-level numbers (Dance shoes).
    public virtual PassiveItem CreateItem() => new PassiveItem(this);

    protected virtual void OnValidate()
    {
        if (MaxLevel == 0)
            Debug.LogWarning($"Passive '{id}' has no levels; it can never be offered.", this);
    }
}
