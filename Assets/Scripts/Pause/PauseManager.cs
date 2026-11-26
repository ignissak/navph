using System;
using System.Collections.Generic;
using UnityEngine;

public static class PauseManager
{
  static readonly HashSet<object> activeSources = new HashSet<object>();

  public static bool IsPaused => activeSources.Count > 0;

  public static event Action Paused;
  public static event Action Resumed;

  public static bool IsPausedBy(object source) => activeSources.Contains(source);

  // Domain reload is off: drop the previous Play session's sources and listeners.
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics()
  {
    activeSources.Clear();
    Paused = null;
    Resumed = null;
  }

  // Drops every source, e.g. when leaving a run, so no stale pause carries over.
  public static void ResumeAll()
  {
    bool wasPaused = IsPaused;
    activeSources.Clear();
    Time.timeScale = 1f;
    if (wasPaused) Resumed?.Invoke();
  }

  public static void Pause(object source)
  {
    if (source == null) throw new ArgumentNullException(nameof(source));
    if (!activeSources.Add(source)) return; // already paused

    if (activeSources.Count == 1)
    {
      Time.timeScale = 0f;
      Paused?.Invoke();
    }
  }

  // Drops every source at once. The run state calls it before a restart so no
  // destroyed screen can leave the next run frozen.
  public static void ResetAll()
  {
    bool wasPaused = IsPaused;
    activeSources.Clear();
    Time.timeScale = 1f;
    if (wasPaused) Resumed?.Invoke();
  }

  // Domain reload is off: drop the previous Play session's sources and listeners.
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics()
  {
    activeSources.Clear();
    Paused = null;
    Resumed = null;
    Time.timeScale = 1f;
  }

  public static void Resume(object source)
  {
    if (source == null) throw new ArgumentNullException(nameof(source));
    if (!activeSources.Remove(source)) return; // wasn't paused by this source  

    if (activeSources.Count == 0)
    {
      Time.timeScale = 1f;
      Resumed?.Invoke();
    }
  }
}