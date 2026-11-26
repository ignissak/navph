using System.Collections.Generic;
using UnityEngine;

// Drives the item choice flow (GDD §3.7):
//  - run start: equip the starting weapon, pause, offer distinct random weapons,
//    equip the pick at level 1
//  - level-up: one card selection per pending level; the game stays paused until
//    the last one is picked (pause issue #3)
public class ItemChoiceController : MonoBehaviour
{
    [SerializeField] PlayerInventory inventory;
    [SerializeField] ItemChoiceScreen screen;
    [Tooltip("Source of the weapon and passive pools (GDD §9.1). Empty = the inventory keeps its own lists.")]
    [SerializeField] ContentDatabase content;
    [SerializeField] int cardCount = 3;
    [Tooltip("Fixed seed for reproducible rolls; 0 = random each run.")]
    [SerializeField] int seed;

    System.Random rng;
    List<ItemChoice> current;
    int pendingLevelUps;
    bool open;
    bool startPickOpen;

    public int PendingLevelUps => pendingLevelUps;

    void Awake()
    {
        rng = seed != 0 ? new System.Random(seed) : new System.Random();
        if (inventory == null) inventory = FindAnyObjectByType<PlayerInventory>();
        if (screen == null) screen = GetComponent<ItemChoiceScreen>();
        if (inventory == null || screen == null)
            Debug.LogError("ItemChoiceController: needs a PlayerInventory and an ItemChoiceScreen.", this);
        else if (content != null)
            inventory.SetPools(content.Weapons, content.Passives);
    }

    void Start()
    {
        if (inventory == null || screen == null) return;
        if (inventory.startingWeapon != null) inventory.Equip(inventory.startingWeapon);
        List<ItemChoice> offer = inventory.RollStartingWeapons(inventory.startingOfferCount, rng);
        if (offer.Count == 0)
        {
            Debug.LogWarning("ItemChoiceController: weapon pool is empty; no run-start pick.", this);
            return;
        }
        startPickOpen = true;
        Open("Choose your weapon", offer);
    }

    void OnValidate()
    {
        if (content != null && inventory != null) inventory.WarnIfPoolTooSmall(content.Weapons, this);
    }

    // Subscribe to the player's level-up event (player stats issue #4).
    public void OnLeveledUp(int newLevel) => QueueLevelUps(1);

    // One gain can grant several levels; each one gets its own selection.
    public void QueueLevelUps(int count)
    {
        if (count <= 0) return;
        pendingLevelUps += count;
        if (!open) ShowNextLevelUp();
    }

    void ShowNextLevelUp()
    {
        if (pendingLevelUps <= 0)
        {
            Close();
            return;
        }

        List<ItemChoice> roll = inventory.RollChoices(cardCount, rng);
        if (roll.Count == 0)
        {
            // Everything owned and maxed: nothing to choose for the remaining levels.
            pendingLevelUps = 0;
            Close();
            return;
        }
        Open("Level up!", roll);
    }

    void Open(string heading, List<ItemChoice> choices)
    {
        current = choices;
        open = true;
        PauseManager.Pause(this);
        screen.Show(heading, choices, OnPicked);
    }

    void OnPicked(int index)
    {
        inventory.Take(current[index]);
        if (startPickOpen) startPickOpen = false;
        else pendingLevelUps--;
        ShowNextLevelUp();
    }

    void Close()
    {
        open = false;
        current = null;
        screen.Hide();
        PauseManager.Resume(this);
    }

    void OnDestroy()
    {
        // Never leave the game frozen by a destroyed source.
        PauseManager.Resume(this);
    }
}
