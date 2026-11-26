using System;
using System.Collections.Generic;
using UnityEngine;

public enum HpGrowthMode { Linear, Compound }

// One line of the roster: which enemy may appear, from which wave to which, and how often.
[Serializable]
public struct RosterEntry
{
  public EnemySO enemy;
  public int minWave;
  [Tooltip("0 means never retires.")]
  public int maxWave;
  public float weight;
}

[Serializable]
public struct BossWave
{
  public int wave;
  public EnemySO boss;
}

// All wave tuning in one asset (GDD §3.6, §3.8). Balance changes are data changes.
[CreateAssetMenu(fileName = "WaveConfig", menuName = "Vampire Disco/Wave config")]
public class WaveConfigSO : ScriptableObject
{
  [Header("Timing")]
  public float waveDuration = 30f;
  public int totalWaves = 30;

  [Header("Regular enemies")]
  [Tooltip("Regular enemies in wave 1; each next wave adds Count Per Wave.")]
  public int baseCount = 10;
  public int countPerWave = 3;
  [Tooltip("0.08 means +8 % HP per wave.")]
  public float hpGrowthPerWave = 0.08f;
  [Tooltip("GDD §3.8: linear, 1 + g(n-1). Compound: (1+g)^(n-1).")]
  public HpGrowthMode hpGrowth = HpGrowthMode.Linear;

  [Tooltip("0.04 means +4 % damage per wave (GDD §3.8).")]
  public float damageGrowthPerWave = 0.04f;

  [Header("Spawning")]
  [Tooltip("Spawns come in batches this many seconds apart.")]
  public float spawnInterval = 0.5f;
  public int maxAlive = 300;
  [Tooltip("Units outside the camera's corner that enemies appear at.")]
  public float spawnMargin = 2f;

  [Header("Roster")]
  public List<RosterEntry> roster = new List<RosterEntry>();

  [Header("Bosses")]
  public List<BossWave> bossWaves = new List<BossWave>();
  [Range(0f, 1f)] public float bossSpawnRateMultiplier = 0.3f;
  [Tooltip("A boss alive longer than this gets stronger (GDD §3.8).")]
  public float enrageAfter = 45f;
  [Tooltip("...and again every this many seconds.")]
  public float enrageEvery = 30f;
  [Tooltip("Speed and damage bonus per enrage step.")]
  public float enrageBonus = 0.25f;

  void OnValidate()
  {
    waveDuration = Mathf.Max(1f, waveDuration);
    totalWaves = Mathf.Max(1, totalWaves);
    baseCount = Mathf.Max(0, baseCount);
    countPerWave = Mathf.Max(0, countPerWave);
    hpGrowthPerWave = Mathf.Max(0f, hpGrowthPerWave);
    damageGrowthPerWave = Mathf.Max(0f, damageGrowthPerWave);
    enrageAfter = Mathf.Max(0f, enrageAfter);
    enrageEvery = Mathf.Max(1f, enrageEvery);
    enrageBonus = Mathf.Max(0f, enrageBonus);
    spawnInterval = Mathf.Max(0.05f, spawnInterval);
    maxAlive = Mathf.Max(300, maxAlive); // GDD §4.2: the game must hold 300 at once
    spawnMargin = Mathf.Max(0f, spawnMargin);

    for (int i = 0; i < roster.Count; i++)
    {
      RosterEntry e = roster[i];
      e.minWave = Mathf.Clamp(e.minWave, 1, totalWaves);
      if (e.maxWave != 0) e.maxWave = Mathf.Max(e.maxWave, e.minWave);
      e.weight = Mathf.Max(0f, e.weight);
      roster[i] = e;
    }
    for (int i = 0; i < bossWaves.Count; i++)
    {
      BossWave b = bossWaves[i];
      b.wave = Mathf.Clamp(b.wave, 1, totalWaves);
      bossWaves[i] = b;
    }
  }

  // The boss that spawns at the start of this wave, or null.
  public EnemySO BossFor(int wave)
  {
    for (int i = 0; i < bossWaves.Count; i++)
      if (bossWaves[i].wave == wave) return bossWaves[i].boss;
    return null;
  }

  public bool HasBossOnFinalWave => BossFor(totalWaves) != null;
}
