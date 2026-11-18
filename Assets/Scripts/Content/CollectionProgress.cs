using System;
using System.Collections.Generic;
using UnityEngine;

// Which Collection entries the player has met (GDD §5.2): an item unlocks the first
// time it is taken in a run, an enemy the first time it is killed. Keyed by content id.
// Kept for this session only; saving it between sessions is the Save system's job.
//TO DO: Save sytem and saved collection progression
public static class CollectionProgress
{
    static readonly HashSet<string> unlocked = new HashSet<string>();

    public static event Action<string> Unlocked;

    public static int UnlockedCount => unlocked.Count;

    // Domain reload is off: every Play session starts like a fresh launch.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        unlocked.Clear();
        Unlocked = null;
    }

    public static bool IsUnlocked(string id) => !string.IsNullOrEmpty(id) && unlocked.Contains(id);

    // False when the id is empty or already unlocked.
    public static bool Unlock(string id)
    {
        if (string.IsNullOrEmpty(id) || !unlocked.Add(id)) return false;
        Unlocked?.Invoke(id);
        return true;
    }
}
