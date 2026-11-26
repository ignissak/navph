using System;
using System.Collections.Generic;
using UnityEngine;

// The feedback sounds that are not a weapon shot (GDD §9).
public enum SfxCue
{
  LevelUp,
  Crit,
  GemPickup,
  PlayerHit,
  BossSpawn,
}

// One cue: its clip, how loud, how important and how often it may repeat.
[Serializable]
public struct SfxCueEntry
{
  public SfxCue cue;
  public AudioClip clip;
  [Range(0f, 1f)] public float volume;
  [Tooltip("Higher wins when every voice is busy.")]
  public int priority;
  [Tooltip("The same cue is not played again within this many seconds.")]
  public float minInterval;
  [Tooltip("Plays even while the game is paused (the level-up sound starts as the choice screen pauses).")]
  public bool ignorePause;
}

// The shot sound of one weapon. Each shot takes the next step of the music's scale, starting at StartStep.
[Serializable]
public struct WeaponSfxEntry
{
  public WeaponDataSO weapon;
  public AudioClip clip;
  [Range(0f, 1f)] public float volume;
  public int startStep;
  public float minInterval;
}

// All sound-effect tuning in one asset (GDD §9, issue #41). The scale is the one of the music.
[CreateAssetMenu(fileName = "SfxConfig", menuName = "Vampire Disco/SFX config")]
public class SfxConfigSO : ScriptableObject
{
  [Header("Voices")]
  [Tooltip("How many sounds may play at once. 300 enemies must never mean 300 sources.")]
  [Range(4, 64)] public int maxVoices = 24;

  [Header("Pitch (key of the music: A minor pentatonic)")]
  [Tooltip("Semitones above the clip's own pitch. A, C, D, E, G, then A an octave up.")]
  public int[] scale = { 0, 3, 5, 7, 10, 12 };
  [Tooltip("Gem pickups within this many seconds of each other climb the scale instead of stacking.")]
  public float gemChainWindow = 0.6f;

  [Header("Sounds")]
  public List<SfxCueEntry> cues = new List<SfxCueEntry>();
  public List<WeaponSfxEntry> weapons = new List<WeaponSfxEntry>();

  public bool TryGetCue(SfxCue cue, out SfxCueEntry entry)
  {
    for (int i = 0; i < cues.Count; i++)
      if (cues[i].cue == cue) { entry = cues[i]; return true; }
    entry = default;
    return false;
  }

  public bool TryGetWeapon(WeaponDataSO weapon, out WeaponSfxEntry entry)
  {
    for (int i = 0; i < weapons.Count; i++)
      if (weapons[i].weapon == weapon) { entry = weapons[i]; return true; }
    entry = default;
    return false;
  }

  // Pitch multiplier for a number of semitones: 2^(n/12).
  public static float Pitch(int semitones) => Mathf.Pow(2f, semitones / 12f);

  void OnValidate()
  {
    maxVoices = Mathf.Clamp(maxVoices, 4, 64);
    gemChainWindow = Mathf.Max(0.05f, gemChainWindow);
    if (scale == null || scale.Length == 0) scale = new[] { 0 };
  }
}
