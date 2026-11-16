using System;
using System.Collections.Generic;
using UnityEngine;

// Everything kept between runs (GDD §10.1), stored as JSON by SaveService.
// Fields missing from an older file keep the defaults below; unknown fields are ignored.
[Serializable]
public class SaveData
{
  public const int CurrentVersion = 1;

  public int version = CurrentVersion;
  public int bestScore;
  public SettingsData settings = new SettingsData();
  [Tooltip("Ids of unlocked Collection entries (GDD §6, §10.1). The Collection screen is #37.")]
  public List<string> unlockedItems = new List<string>();

  public bool IsUnlocked(string id) => unlockedItems.Contains(id);

  // Returns true if the id was new.
  public bool Unlock(string id)
  {
    if (string.IsNullOrEmpty(id) || unlockedItems.Contains(id)) return false;
    unlockedItems.Add(id);
    return true;
  }

  // Brings a loaded file up to date and replaces values a hand-edited file could break.
  public void Sanitize()
  {
    // Version 1 is the first one: nothing to migrate yet. A future version 2 converts here.
    if (version < CurrentVersion) version = CurrentVersion;
    bestScore = Mathf.Max(0, bestScore);
    if (settings == null) settings = new SettingsData();
    settings.Sanitize();
    if (unlockedItems == null) unlockedItems = new List<string>();
    unlockedItems.RemoveAll(string.IsNullOrEmpty);
  }
}

// The options of the Settings screen (GDD §6.1, §9). The screen itself is #38.
[Serializable]
public class SettingsData
{
  [Range(0f, 1f)] public float musicVolume = 0.8f;
  [Range(0f, 1f)] public float sfxVolume = 0.8f;
  public FullScreenMode windowMode = FullScreenMode.FullScreenWindow;
  public bool reduceFlashing;

  public SettingsData Clone() => (SettingsData)MemberwiseClone();

  public void Sanitize()
  {
    musicVolume = Clamp01(musicVolume);
    sfxVolume = Clamp01(sfxVolume);
    if (!Enum.IsDefined(typeof(FullScreenMode), windowMode)) windowMode = FullScreenMode.FullScreenWindow;
  }

  // NaN from a broken file would pass Mathf.Clamp01.
  static float Clamp01(float v) => float.IsNaN(v) ? 0.8f : Mathf.Clamp01(v);
}
