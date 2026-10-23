using System;

// One owned passive item. Plain C#: owned by PlayerInventory, no scene object.
public class PassiveItem
{
    public PassiveItemSO Data { get; }
    public int Level { get; private set; } = 1;

    public event Action<int> LevelChanged;

    public PassiveItem(PassiveItemSO data)
    {
        Data = data;
    }

    public bool CanLevelUp => Data != null && Level < Data.MaxLevel;

    // No-op at max level.
    public bool LevelUp()
    {
        if (!CanLevelUp) return false;
        Level++;
        LevelChanged?.Invoke(Level);
        return true;
    }

    public virtual void Contribute(ref WeaponModifiers weapon, ref PlayerModifiers player)
    {
        if (Data == null || Data.MaxLevel == 0) return;
        Data.LevelAt(Level).AddTo(ref weapon, ref player);
    }

    // Per-frame hook for stateful items. Returns true when the item's contribution
    // changed, so the inventory recomputes modifiers only then.
    public virtual bool Tick(float dt, bool isMoving) => false;
}
