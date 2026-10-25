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