using System.Collections.Generic;
using UnityEngine;

// An enemy shot that player weapons can destroy or send back (Broom).
public interface IHostileProjectile
{
  Vector2 Position { get; }
  float Radius { get; }
  // Removes the shot.
  void Shatter();
  // Turns the shot around: it flies along `direction` and deals `hit` to the first enemy it touches.
  void Reflect(Vector2 direction, in DamageInfo hit, LayerMask enemyMask);
}

// Every live enemy shot that player weapons may destroy or reflect. Shots register while
// active (boss shots are taken off again); they have no colliders, so this list is how
// weapons find them.
public static class HostileProjectiles
{
  static readonly List<IHostileProjectile> active = new List<IHostileProjectile>(64);

  public static IReadOnlyList<IHostileProjectile> Active => active;

  // Domain reload is off: drop the previous Play session's shots.
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics() => active.Clear();

  public static void Register(IHostileProjectile shot)
  {
    if (shot != null && !active.Contains(shot)) active.Add(shot);
  }

  public static void Unregister(IHostileProjectile shot) => active.Remove(shot);
}
