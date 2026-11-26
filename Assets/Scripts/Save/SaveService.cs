using System.IO;
using UnityEngine;

// The game's one save: Application.persistentDataPath/save.json, the same on Windows, macOS and Linux.
// Loads on first use. Save() writes now; MarkDirty() writes after a short pause, so dragging
// a volume slider doesn't write the file every frame. Pending changes are written on quit.
public static class SaveService
{
  public const string FileName = "save.json";
  public const float AutosaveDelay = 1f; // seconds, unscaled

  static SaveData data;
  static bool dirty;
  static float saveAt;
  static SaveRunner runner;

  public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

  public static SaveData Data
  {
    get
    {
      if (data == null) Load();
      return data;
    }
  }

  public static bool IsDirty => dirty;

  // Domain reload is off: every Play session reads the file again.
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetStatics()
  {
    data = null;
    dirty = false;
    runner = null;
  }

  public static void Load()
  {
    data = SaveFile.Read(FilePath, out string source);
    dirty = false;
    if (source == "backup") Debug.LogWarning("SaveService: the save file was broken, loaded the backup.");
  }

  public static void Save()
  {
    dirty = false;
    SaveFile.Write(FilePath, Data);
  }

  public static void MarkDirty()
  {
    dirty = true;
    saveAt = Time.unscaledTime + AutosaveDelay;
    EnsureRunner();
  }

  public static void Flush()
  {
    if (dirty) Save();
  }

  static void Tick()
  {
    if (dirty && Time.unscaledTime >= saveAt) Save();
  }

  static void EnsureRunner()
  {
    if (runner != null || !Application.isPlaying) return;
    var go = new GameObject("Save Service");
    Object.DontDestroyOnLoad(go);
    go.hideFlags = HideFlags.HideInHierarchy;
    runner = go.AddComponent<SaveRunner>();
  }

  // Gives the static service an Update and the quit callbacks.
  sealed class SaveRunner : MonoBehaviour
  {
    void Update() => Tick();

    // Mobile and some desktops suspend instead of quitting.
    void OnApplicationPause(bool paused)
    {
      if (paused) Flush();
    }

    void OnApplicationQuit() => Flush();
  }
}
