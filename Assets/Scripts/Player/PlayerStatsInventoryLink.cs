using UnityEngine;

public class PlayerStatsInventoryLink : MonoBehaviour
{
    [SerializeField] PlayerStats stats;
    [SerializeField] PlayerInventory inventory;
    [SerializeField] ItemChoiceController itemChoice;

    void Reset()
    {
        stats = GetComponent<PlayerStats>();
        inventory = GetComponent<PlayerInventory>();
    }

    void OnEnable()
    {
        if (stats == null || inventory == null)
        {
            Debug.LogError("PlayerStatsInventoryLink: assign PlayerStats and PlayerInventory.", this);
            return;
        }

        // The choice screen is optional: scenes without one still get passive bonuses on the player.
        if (itemChoice != null) stats.LeveledUp += itemChoice.OnLeveledUp;
        inventory.ModifiersChanged += ApplyModifiers;
        ApplyModifiers(); // passives may already be owned
    }

    void OnDisable()
    {
        if (stats != null && itemChoice != null) stats.LeveledUp -= itemChoice.OnLeveledUp;
        if (inventory != null) inventory.ModifiersChanged -= ApplyModifiers;
    }

    void ApplyModifiers()
    {
        PlayerModifiers mods = inventory.PlayerModifiers;
        stats.Armor = Mathf.RoundToInt(mods.armor);
        stats.XpGainMultiplier = mods.xpGainMult;
        stats.MagnetMultiplier = mods.magnetMult;
    }
}
