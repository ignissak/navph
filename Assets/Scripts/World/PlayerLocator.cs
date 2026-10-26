using UnityEngine;

// Finds the player at runtime, for objects that exist before the player is spawned.
public static class PlayerLocator
{
    public const string PlayerTag = "Player";

    public static Transform Find()
    {
        var go = GameObject.FindGameObjectWithTag(PlayerTag);
        return go != null ? go.transform : null;
    }
}
