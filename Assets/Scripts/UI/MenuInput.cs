using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.LowLevel;

// Menu input for keyboard and gamepad in one place. The gamepad steers with the D-pad or
// either stick, and a held direction repeats. Directions are read only while a screen asks
// for them, so a stick already held when a screen opens (walking into a level-up) does
// nothing until it is let go. Also tracks the device used last for the key hints; the gamepad
// is only read while it is that device (see TrackDevice).
public static class MenuInput
{
    const float StickPress = 0.5f;
    const float StickRelease = 0.35f;
    const float AxisBias = 1.3f;     // the held axis wins until the other one is clearly stronger
    const float RepeatDelay = 0.4f;  // unscaled seconds: menus run while paused
    const float RepeatRate = 0.12f;
    const float MouseMove = 16f; // squared pixels per update that count as using the mouse

    enum Nav { None, Up, Down, Left, Right }

    static int navFrame = -1;
    static Nav held;
    static Nav pressed;
    static bool blocked;
    static float nextRepeat;
    static bool? usingGamepad;
    static bool padWasActive;
    static bool deskWasActive;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        navFrame = -1;
        held = pressed = Nav.None;
        usingGamepad = null;
        padWasActive = deskWasActive = false;
        InputSystem.onAfterUpdate -= TrackDevice;
        InputSystem.onAfterUpdate += TrackDevice;
    }

    public static bool Up => Key(Keyboard.current?.upArrowKey, Keyboard.current?.wKey) || Pad(Nav.Up);
    public static bool Down => Key(Keyboard.current?.downArrowKey, Keyboard.current?.sKey) || Pad(Nav.Down);
    public static bool Left => Key(Keyboard.current?.leftArrowKey, Keyboard.current?.aKey) || Pad(Nav.Left);
    public static bool Right => Key(Keyboard.current?.rightArrowKey, Keyboard.current?.dKey) || Pad(Nav.Right);

    public static bool Submit
    {
        get
        {
            Keyboard kb = Keyboard.current;
            return (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                || Button(Gamepad.current?.buttonSouth);
        }
    }

    public static bool Cancel => Key(Keyboard.current?.escapeKey, Keyboard.current?.backspaceKey) || Button(Gamepad.current?.buttonEast);
    public static bool Pause => Key(Keyboard.current?.escapeKey) || Button(Gamepad.current?.startButton);

    public static bool PreviousTab
    {
        get
        {
            Keyboard kb = Keyboard.current;
            return (kb != null && (kb.qKey.wasPressedThisFrame || (kb.tabKey.wasPressedThisFrame && kb.shiftKey.isPressed)))
                || Button(Gamepad.current?.leftShoulder);
        }
    }

    public static bool NextTab
    {
        get
        {
            Keyboard kb = Keyboard.current;
            return (kb != null && (kb.eKey.wasPressedThisFrame || (kb.tabKey.wasPressedThisFrame && !kb.shiftKey.isPressed)))
                || Button(Gamepad.current?.rightShoulder);
        }
    }

    public static bool UsingGamepad => usingGamepad ?? (usingGamepad = Gamepad.current != null).Value;
    public static bool PlayStation => Gamepad.current is DualShockGamepad;

    static bool Key(KeyControl a, KeyControl b = null) =>
        (a != null && a.wasPressedThisFrame) || (b != null && b.wasPressedThisFrame);

    static bool Button(ButtonControl button) =>
        button != null && button.wasPressedThisFrame;

    static bool Pad(Nav nav)
    {
        TickNav();
        return pressed == nav;
    }

    static void TickNav()
    {
        if (navFrame == Time.frameCount) return;
        bool resumed = navFrame != Time.frameCount - 1;
        navFrame = Time.frameCount;
        pressed = Nav.None;

        Gamepad pad = UsingGamepad ? Gamepad.current : null;
        Nav nav = pad != null ? Read(pad) : Nav.None;
        // No screen read the pad last frame: whatever is held now was meant for something else.
        if (resumed)
        {
            held = nav;
            blocked = nav != Nav.None;
            return;
        }

        float now = Time.unscaledTime;
        if (nav != held)
        {
            held = nav;
            blocked = false;
            if (nav == Nav.None) return;
            pressed = nav;
            nextRepeat = now + RepeatDelay;
        }
        else if (nav != Nav.None && !blocked && now >= nextRepeat)
        {
            pressed = nav;
            nextRepeat = now + RepeatRate;
        }
    }

    static Nav Read(Gamepad pad)
    {
        Vector2 v = pad.dpad.ReadValue();
        if (v == Vector2.zero)
        {
            Vector2 left = pad.leftStick.ReadValue();
            Vector2 right = pad.rightStick.ReadValue();
            v = left.sqrMagnitude >= right.sqrMagnitude ? left : right;
            if (v.magnitude < (held == Nav.None ? StickPress : StickRelease)) return Nav.None;
        }

        float x = Mathf.Abs(v.x), y = Mathf.Abs(v.y);
        bool horizontal = held == Nav.Left || held == Nav.Right ? x * AxisBias >= y
            : held == Nav.Up || held == Nav.Down ? x > y * AxisBias
            : x > y;
        return horizontal ? (v.x > 0f ? Nav.Right : Nav.Left) : (v.y > 0f ? Nav.Up : Nav.Down);
    }

    // Switches only on a fresh press, never on a held one. A pad that drops out without the OS
    // removing it keeps its last state, say a stick held right; judged by what is held, it would
    // keep the game on the gamepad forever and the keyboard could never take over.
    static void TrackDevice()
    {
        // Editor updates in Play mode see the editor's copy of the device state.
        if (InputState.currentUpdateType == InputUpdateType.Editor) return;

        Gamepad pad = Gamepad.current;
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        bool padActive = pad != null && PadActive(pad);
        bool deskActive = (kb != null && kb.anyKey.isPressed)
            || (mouse != null && (mouse.leftButton.isPressed || mouse.delta.ReadValue().sqrMagnitude > MouseMove));

        if (padActive && !padWasActive) usingGamepad = true;
        if (deskActive && !deskWasActive) usingGamepad = false;
        padWasActive = padActive;
        deskWasActive = deskActive;
    }

    static bool PadActive(Gamepad pad) =>
        pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonWest.isPressed || pad.buttonNorth.isPressed
        || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed || pad.startButton.isPressed || pad.selectButton.isPressed
        || pad.dpad.ReadValue() != Vector2.zero
        || pad.leftStick.ReadValue().sqrMagnitude > StickPress * StickPress
        || pad.rightStick.ReadValue().sqrMagnitude > StickPress * StickPress;
}
