using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Combos (#33): the player types an equipped weapon's comboSequence whenever that weapon's
// combo is ready, and the weapon fires its crit (Weapon.TryFireCombo: x2, x3 on bosses
// through DamageResolver). The combo then cools down. A wrong arrow or running out of time
// only resets the input. ComboTracker does the matching; this reads the Combo action map
// (arrow keys, or flicks of the gamepad's right stick) and keeps the tracker's slots in sync
// with the inventory.
public class ComboController : MonoBehaviour
{
    [SerializeField] PlayerInventory inventory;
    [Tooltip("Seconds to finish a combo after its first arrow (GDD §3.3: 1.5 s).")]
    [SerializeField] float inputTime = 1.5f;
    [Tooltip("Right stick: how far a flick must go to count as an arrow.")]
    [SerializeField, Range(0f, 1f)] float stickPressThreshold = 0.7f;
    [Tooltip("Right stick: how far back it must come before the next flick counts.")]
    [SerializeField, Range(0f, 1f)] float stickReleaseThreshold = 0.35f;

    public ComboTracker Tracker { get; } = new ComboTracker();

    // Indexed by Direction.
    readonly InputAction[] arrowActions = new InputAction[4];
    InputAction stickAction;
    InputActionMap map;
    bool stickArmed = true;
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
    void OnActionTriggered(InputAction.CallbackContext context)
    {
        if (!context.performed) return;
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
            stickAction = map.FindAction("Stick");
            if (stickAction != null && System.Array.IndexOf(arrowActions, null) < 0) return;
        }
        Debug.LogError("ComboController: Combo action map or one of its actions (Up, Down, Left, Right, Stick) not found.", this);
        map = null;
        stickAction = null;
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
        if (stickAction != null && stickAction.actionMap == null)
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
        if (stickAction == null) return;

        for (int i = 0; i < pressed.Count; i++) Submit(pressed[i]);
        pressed.Clear();
        if (ReadStickFlick(stickAction.ReadValue<Vector2>(), out Direction flick)) Submit(flick);
    }

    void Submit(Direction arrow)
    {
        int slot = Tracker.Submit(arrow);
        if (slot >= 0 && weapons[slot] != null) weapons[slot].TryFireCombo(DamageResolver.ComboMultiplier);
    }

    // GDD §3.2: one flick of the right stick is one arrow, along its dominant axis.
    // The stick must come back near the centre before the next flick counts.
    bool ReadStickFlick(Vector2 value, out Direction arrow)
    {
        arrow = default;
        float magnitude = value.magnitude;
        if (!stickArmed)
        {
            if (magnitude < stickReleaseThreshold) stickArmed = true;
            return false;
        }
        if (magnitude < stickPressThreshold) return false;

        stickArmed = false;
        arrow = Mathf.Abs(value.x) > Mathf.Abs(value.y)
            ? (value.x > 0f ? Direction.Right : Direction.Left)
            : (value.y > 0f ? Direction.Up : Direction.Down);
        return true;
    }
}
