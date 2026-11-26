using System;
using UnityEngine;

// The final result of every hit, for damage numbers and anything else that reacts to hits.
// Raised once per hit: by DamageResolver for enemies, by PlayerStats for the player
// (after armor, so the number matches the HP lost).
public static class DamageEvents
{
  public static event Action<Vector2, float, DamageKind> DamageDealt; // position, final amount, kind

  // Domain reload is off: drop the previous Play session's listeners.
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics() => DamageDealt = null;

  public static void Raise(Vector2 position, float amount, DamageKind kind)
  {
    if (amount > 0f) DamageDealt?.Invoke(position, amount, kind);
  }
}

// A damage target that can be a boss. DamageResolver gives combo hits on bosses ×3 instead of ×2.
public interface IBossTarget
{
  bool IsBoss { get; }
}
