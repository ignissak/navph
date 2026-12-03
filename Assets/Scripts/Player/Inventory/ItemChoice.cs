using UnityEngine;

// One card on the start-of-run or level-up screen: a new item, an upgrade of an
// owned one, or a weapon evolution. Exactly one of Weapon / Passive is set; for an
// evolution Weapon is the evolved weapon and EvolvesFrom the owned one it replaces.
public readonly struct ItemChoice
{
    public readonly WeaponDataSO Weapon;
    public readonly PassiveItemSO Passive;
    public readonly WeaponDataSO EvolvesFrom;
    public readonly int CurrentLevel; // 0 = not owned

    public ItemChoice(WeaponDataSO weapon, int currentLevel)
    {
        Weapon = weapon;
        Passive = null;
        EvolvesFrom = null;
        CurrentLevel = currentLevel;
    }

    public ItemChoice(PassiveItemSO passive, int currentLevel)
    {
        Weapon = null;
        Passive = passive;
        EvolvesFrom = null;
        CurrentLevel = currentLevel;
    }

    ItemChoice(WeaponDataSO from)
    {
        Weapon = from.evolution;
        Passive = null;
        EvolvesFrom = from;
        CurrentLevel = 0;
    }

    public static ItemChoice Evolution(WeaponDataSO from) => new ItemChoice(from);

    public SlotKind Kind => Weapon != null ? SlotKind.Active : SlotKind.Passive;
    public bool IsEvolution => EvolvesFrom != null;
    public bool IsNew => CurrentLevel == 0;
    public int NextLevel => CurrentLevel + 1;
    public Object Item => Weapon != null ? Weapon : Passive;

    public string DisplayName => Weapon != null ? Weapon.displayName : Passive != null ? Passive.displayName : "";
    public Sprite Icon => Weapon != null ? Weapon.icon : Passive != null ? Passive.icon : null;

    // New item: its description. Upgrade: the next level's upgrade text.
    public string Description
    {
        get
        {
            if (Weapon != null) return IsNew ? Weapon.description : Weapon.LevelAt(NextLevel).upgradeText;
            if (Passive != null) return IsNew ? Passive.description : Passive.LevelAt(NextLevel).upgradeText;
            return "";
        }
    }
}
