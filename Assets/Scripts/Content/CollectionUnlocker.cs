using UnityEngine;

// Feeds CollectionProgress from a run (GDD §5.2): items when they enter a slot, enemies and bosses when they are killed.
[RequireComponent(typeof(PlayerInventory))]
public class CollectionUnlocker : MonoBehaviour
{
    [Tooltip("Empty = EnemyManager.Instance.")]
    [SerializeField] EnemyManager enemies;

    PlayerInventory inventory;

    // Start, not OnEnable: the EnemyManager sets its Instance in its own Awake.
    void Start()
    {
        inventory = GetComponent<PlayerInventory>();
        inventory.SlotChanged += OnSlotChanged;
        for (int i = 0; i < inventory.SlotCount(SlotKind.Active); i++) OnSlotChanged(SlotKind.Active, i);
        for (int i = 0; i < inventory.SlotCount(SlotKind.Passive); i++) OnSlotChanged(SlotKind.Passive, i);

        if (enemies == null) enemies = EnemyManager.Instance;
        if (enemies != null) enemies.EnemyDied += OnEnemyDied;
    }

    void OnDestroy()
    {
        if (inventory != null) inventory.SlotChanged -= OnSlotChanged;
        if (enemies != null) enemies.EnemyDied -= OnEnemyDied;
    }

    void OnSlotChanged(SlotKind kind, int slot)
    {
        if (kind == SlotKind.Active)
        {
            Weapon weapon = inventory.GetWeapon(slot);
            if (weapon != null && weapon.data != null) CollectionProgress.Unlock(weapon.data.id);
        }
        else
        {
            PassiveItem item = inventory.GetPassive(slot);
            if (item != null && item.Data != null) CollectionProgress.Unlock(item.Data.id);
        }
    }

    void OnEnemyDied(Enemy enemy)
    {
        if (enemy != null && enemy.Data != null) CollectionProgress.Unlock(enemy.Data.id);
    }
}
