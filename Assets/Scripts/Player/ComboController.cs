using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Combos (#33): the player types an equipped weapon's comboSequence whenever that weapon's
// combo is ready, and the weapon fires its crit (Weapon.TryFireCombo: x2, x3 on bosses
// through DamageResolver). The combo then cools down. A wrong arrow or running out of time
// only resets the input. ComboTracker does the matching; this reads the Combo action map
// (arrow keys, or the gamepad's face buttons: Y/Triangle up, A/Cross down, X/Square left,
// B/Circle right) and keeps the tracker's slots in sync with the inventory.
public class ComboController : MonoBehaviour
{
    [SerializeField] PlayerInventory inventory;
    [Tooltip("Seconds to finish a combo after its first arrow (GDD §3.3: 1.5 s).")]
    [SerializeField] float inputTime = 1.5f;

    public ComboTracker Tracker { get; } = new ComboTracker();

    // Indexed by Direction.
    readonly InputAction[] arrowActions = new InputAction[4];
    InputActionMap map;
    // Arrow presses since the last Update, in the order they happened.
    readonly List<Direction> pressed = new List<Direction>(4);

    Weapon[] weapons = new Weapon[0];

    void Awake()
    {
        ApplySettings();
        if (inventory == null) inventory = GetComponent<PlayerInventory>();
        if (inventory == null) inventory = FindAnyObjectByType<PlayerInventory>();
        if (inventory == null)
        {
            Debug.LogError("ComboController: no PlayerInventory assigned or found.", this);
            enabled = false;
            return;
        }
        weapons = new Weapon[inventory.SlotCount(SlotKind.Active)];
        ResolveActions();
    }

    void OnValidate() => ApplySettings();

    void ApplySettings() => Tracker.InputTime = inputTime;

    void OnEnable()
    {
        if (inventory == null) return;
        inventory.SlotChanged += OnSlotChanged;
        for (int i = 0; i < weapons.Length; i++) Bind(i);
        HookActions();
    }

    void OnDisable()
    {
        if (inventory != null) inventory.SlotChanged -= OnSlotChanged;
        UnhookActions();
        Tracker.ResetInput();
    }

    void HookActions()
    {
        if (map == null) return;
        map.actionTriggered += OnActionTriggered;
        map.Enable();
    }

    void UnhookActions()
    {
        if (map == null) return;
        map.actionTriggered -= OnActionTriggered;
        map.Disable();
        pressed.Clear();
    }

    // Queued rather than polled, so arrows pressed within one frame keep their order.
    // A press made while paused is dropped here too: A/Cross also confirms a menu that may
    // unpause before Update runs.
    void OnActionTriggered(InputAction.CallbackContext context)
    {
        if (!context.performed || PauseManager.IsPaused) return;
        int index = System.Array.IndexOf(arrowActions, context.action);
        if (index >= 0) pressed.Add((Direction)index);
    }

    void ResolveActions()
    {
        map = InputSystem.actions != null ? InputSystem.actions.FindActionMap("Combo") : null;
        if (map != null)
        {
            for (int i = 0; i < arrowActions.Length; i++)
                arrowActions[i] = map.FindAction(((Direction)i).ToString());
            if (System.Array.IndexOf(arrowActions, null) < 0) return;
        }
        Debug.LogError("ComboController: Combo action map or one of its actions (Up, Down, Left, Right) not found.", this);
        map = null;
    }

    void OnSlotChanged(SlotKind kind, int index)
    {
        if (kind == SlotKind.Active && index >= 0 && index < weapons.Length) Bind(index);
    }

    // Also raised on level-ups; the combo only resets when the weapon itself changes.
    void Bind(int slot)
    {
        Weapon weapon = inventory.GetWeapon(slot);
        if (weapons[slot] == weapon) return;
        weapons[slot] = weapon;
        if (weapon != null && weapon.data != null)
            Tracker.SetSequence(slot, weapon.data.comboSequence, weapon.data.comboCooldown);
        else
            Tracker.SetSequence(slot, null, 0f);
    }

    void Update()
    {
        // Same as PlayerMovement: the project-wide actions can be replaced after Awake
        // in the first Play session, leaving the old actions without a map.
        if (map != null && arrowActions[0].actionMap == null)
        {
            // The old map belongs to the replaced asset: only drop the listener.
            map.actionTriggered -= OnActionTriggered;
            ResolveActions();
            HookActions();
        }

        // Actions still fire at timeScale 0 (#3), so arrows typed while paused are dropped here.
        if (PauseManager.IsPaused)
        {
            pressed.Clear();
            return;
        }

        Tracker.Tick(Time.deltaTime);
        for (int i = 0; i < pressed.Count; i++) Submit(pressed[i]);
        pressed.Clear();
    }

    void Submit(Direction arrow)
    {
        int slot = Tracker.Submit(arrow);
        if (slot >= 0 && weapons[slot] != null) weapons[slot].TryFireCombo(DamageResolver.ComboMultiplier);
    }
}
