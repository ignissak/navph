// Store interfaces of the Score (#36) and Settings (#38) issues, backed by the save file.

public class SaveScoreStore : IScoreStore
{
  public int BestScore => SaveService.Data.bestScore;

  // Written at once: it happens once per run and must survive a crash right after.
  public void SaveBest(int score)
  {
    if (score <= SaveService.Data.bestScore) return;
    SaveService.Data.bestScore = score;
    SaveService.Save();
  }
}

public interface ISettingsStore
{
  SettingsData Load();
  void Save(SettingsData settings);
}

public class SaveSettingsStore : ISettingsStore
{
  // A copy, so the screen can edit it without touching the save until Save().
  public SettingsData Load() => SaveService.Data.settings.Clone();

  // Debounced: a slider calls this on every change.
  public void Save(SettingsData settings)
  {
    if (settings == null) return;
    SettingsData copy = settings.Clone();
    copy.Sanitize();
    SaveService.Data.settings = copy;
    SaveService.MarkDirty();
  }
}
