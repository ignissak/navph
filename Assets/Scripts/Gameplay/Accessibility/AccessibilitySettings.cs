using System;
using UnityEngine;

// "Reduce flashing" (GDD §5.3). Every strobing effect reads it: when on, nothing flickers faster
// than 3 Hz, pulses are softer and there are no full-screen flashes. Set by SettingsService
// from the saved settings; it lives here so weapons (VampireDisco.Combat) can read it too.
public static class AccessibilitySettings
{
  public const float MaxFlickerHz = 3f;
  // How strong a flash or pulse may be while reduce flashing is on, 0..1 of the normal one.
  public const float ReducedFlashStrength = 0.35f;

  static bool reduceFlashing;

  public static bool ReduceFlashing
  {
    get => reduceFlashing;
    set
    {
      if (reduceFlashing == value) return;
      reduceFlashing = value;
      Changed?.Invoke();
    }
  }

  // 1, or ReducedFlashStrength while reduce flashing is on. Multiply a flash's intensity by it.
  public static float FlashStrength => reduceFlashing ? ReducedFlashStrength : 1f;

  public static event Action Changed;

  // Domain reload is off: drop the previous Play session's value and listeners.
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics()
  {
    reduceFlashing = false;
    Changed = null;
  }
}
