// Which Collection entries the player has met (GDD §5.2): an item unlocks the first
// time it is taken in a run, an enemy the first time it is killed. Keyed by content id.
// Kept in the save file (GDD §10.1), so the Collection survives a restart of the game.
public static class CollectionProgress
{
    public static bool IsUnlocked(string id) => !string.IsNullOrEmpty(id) && SaveService.Data.IsUnlocked(id);

    // False when the id is empty or already unlocked.
    public static bool Unlock(string id)
    {
        if (!SaveService.Data.Unlock(id)) return false;
        SaveService.MarkDirty();
        return true;
    }
}
