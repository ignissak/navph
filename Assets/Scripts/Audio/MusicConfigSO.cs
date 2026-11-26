using System;
using System.Collections.Generic;
using UnityEngine;

// One stem of the main theme. It is audible from FromWave until the run ends (or a boss takes over).
[Serializable]
public struct MusicLayer
{
  public string name;
  public AudioClip clip;
  [Tooltip("First wave in which this layer fades in.")]
  public int fromWave;
}

// The variation of the theme that plays while one particular boss is alive.
[Serializable]
public struct BossTheme
{
  public EnemySO boss;
  public AudioClip clip;
}

// All music tuning in one asset (GDD §9). Which wave adds which layer is a data change.
[CreateAssetMenu(fileName = "MusicConfig", menuName = "Vampire Disco/Music config")]
public class MusicConfigSO : ScriptableObject
{
  [Header("Tempo (GDD §9: 110-125 BPM)")]
  [Range(110f, 125f)] public float bpm = 120f;
  [Tooltip("Bars (4 beats each) in one loop. Every clip must be exactly this long.")]
  public int bars = 8;

  [Header("Main theme")]
  public List<MusicLayer> layers = new List<MusicLayer>();

  [Header("Boss themes")]
  public List<BossTheme> bossThemes = new List<BossTheme>();
  [Tooltip("Used when a boss has no theme of its own.")]
  public AudioClip fallbackBossTheme;

  [Header("Mixing")]
  [Tooltip("Seconds a layer needs to fade in or out.")]
  public float fadeSeconds = 2f;
  [Tooltip("Seconds of the crossfade between the main theme and a boss theme.")]
  public float bossFadeSeconds = 1.5f;
  [Range(0f, 1f)] public float masterVolume = 0.8f;
  [Tooltip("Menu and end screen: only the base layers, at this share of the volume.")]
  [Range(0f, 1f)] public float quietVolume = 0.5f;

  public float LoopSeconds => bars * 4f * 60f / bpm;

  // The theme of a boss, or the fallback.
  public AudioClip BossClip(EnemySO boss)
  {
    if (boss != null)
      for (int i = 0; i < bossThemes.Count; i++)
        if (bossThemes[i].boss == boss && bossThemes[i].clip != null) return bossThemes[i].clip;
    return fallbackBossTheme;
  }

  void OnValidate()
  {
    bpm = Mathf.Clamp(bpm, 110f, 125f);
    bars = Mathf.Max(1, bars);
    fadeSeconds = Mathf.Max(0.05f, fadeSeconds);
    bossFadeSeconds = Mathf.Max(0.05f, bossFadeSeconds);
    for (int i = 0; i < layers.Count; i++)
    {
      MusicLayer l = layers[i];
      l.fromWave = Mathf.Max(1, l.fromWave);
      layers[i] = l;
    }
  }
}
